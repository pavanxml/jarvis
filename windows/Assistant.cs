using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Jarvis
{
    internal sealed partial class Assistant : Form
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        readonly Listener listener=new Listener();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=85};
        SpeechRecognitionEngine engine;
        Microphone microphone;
        readonly SpeechFrames frames=new SpeechFrames();
        WakeMonitor wakeMonitor,regionalMonitor;
        void ClearWake()
        {
            if(wakeMonitor!=null)wakeMonitor.Clear();
            if(regionalMonitor!=null)regionalMonitor.Clear();
        }
        void StartMonitors(SpeechRecognitionEngine source,string path=null)
        {
            if(path!=null || SpeechCheck.HasDetector)
                wakeMonitor=new WakeMonitor((end,score)=>Post(()=>DetectWake(source,end,score)),path);
            if(System.IO.File.Exists(SpeechCheck.Regional))
                regionalMonitor=new WakeMonitor((end,score)=>Post(()=>DetectWake(source,end,score)),SpeechCheck.Regional);
        }
        int streamingScore;
        long lastStreamingWake=-30000;
        long barUntil,levelUntil;
        string barNote="";
        SpeechSynthesizer voice;
        Prompt currentPrompt;
        bool active, handsFree, talking, busy, speechInProgress, hotkeys;
        // Session only. Never acquire the microphone on application startup.
        bool continuousRequested, infoOpen, simulatedSession;
        string sampleCommand;
        bool testingVoice {get{return sampleCommand!=null;}}
        long retryAt;
        int failedStarts;
        bool greeting,liveInput;
        long echoUntil,audioCheck,lastLevel,startedListening,nextDeviceCheck;
        bool micMuted;
        int highestLevel;
        long silenceUntil, marksUntil, speechStarted;
        int generation;
        Target bound, detected, marked;
        List<Choice> choices;
        Markers overlay;
        Form reviewDialog;
        CodeStudio studio;
        CancellationTokenSource operation;
        public Assistant(bool shortcuts=true)
        {
            LayoutWindow();
            listener.Reset();
            try {
                voice=new SpeechSynthesizer();
                voice.Volume=100;
                voice.SetOutputToDefaultAudioDevice();
                voice.SpeakCompleted+=(s,e)=>Post(()=> {
                    if(s!=voice || !Object.ReferenceEquals(currentPrompt,e.Prompt)) return;
                    currentPrompt=null;
                    talking=false;
                    if(greeting) echoUntil=clock.ElapsedMilliseconds+950;
                    else silenceUntil=clock.ElapsedMilliseconds+500;
                    greeting=false;
                    if(e.Error!=null) Status("Audio unavailable","Check your default speakers, then choose Test voice.");
                    else Status(heading.Text,fullDetail);
                });
            } catch { speak.Checked=false; speak.Enabled=false; }
            tick.Tick+=(s,e)=>Pulse();
            tick.Start();
            Shown+=(s,e)=>{
                if(!shortcuts) return;
                hotkeys=RegisterHotKey(Handle,1,0x4003,74);
                if(!RegisterHotKey(Handle,2,0x4003,88)) hotkeys=false;
                if(!hotkeys) shortCuts.Text="Shortcut unavailable  ·  Use the button or Esc to stop";
            };
            FormClosing+=(s,e)=>{
                tick.Stop(); Stop();
                if(compact!=null) compact.Dispose();
                UnregisterHotKey(Handle,1); UnregisterHotKey(Handle,2);
                if(voice!=null) {voice.Dispose();voice=null;}
                tips.Dispose(); tick.Dispose();
            };
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x0312) {
                if(m.WParam.ToInt32()==2 && studio!=null) {studio.Cancel();Stop("Stopped with Ctrl + Alt + X.");return;}
                if(m.WParam.ToInt32()==2 && reviewDialog!=null) { reviewDialog.DialogResult=DialogResult.Cancel; return; }
                if(m.WParam.ToInt32()==2) Stop("Stopped with Ctrl + Alt + X.");
                else if(Enabled && !busy && !talking && !infoOpen && !testingVoice && !Reconnecting) Start(false);
                return;
            }
            base.WndProc(ref m);
        }
        void Post(Action action)
        {
            try{if(IsHandleCreated && !IsDisposed) BeginInvoke(action);} catch(InvalidOperationException){}
        }
        void ClearMarks()
        {
            if(overlay!=null) { overlay.Close(); overlay.Dispose(); overlay=null; }
            choices=null; marked=null;
        }
        void Release()
        {
            sampleCommand=null;
            CancelTranscription();
            var previous=engine; engine=null; active=false; speechInProgress=false;
            if(microphone!=null) {microphone.Dispose();microphone=null;}
            if(wakeMonitor!=null) {wakeMonitor.Dispose();wakeMonitor=null;}
            if(regionalMonitor!=null) {regionalMonitor.Dispose();regionalMonitor=null;}
            streamingScore=0;lastStreamingWake=-30000;
            frames.NewInput();barUntil=levelUntil=0;
            liveInput=false; orb.Level=0;
            if(previous!=null) {
                try {previous.RecognizeAsyncCancel();} catch(InvalidOperationException) {}
                previous.Dispose();
            }
            listener.Reset(); bound=null; detected=null;
        }
        void CancelWork()
        {
            generation++;
            if(operation!=null) { operation.Cancel(); operation=null; }
            busy=false; talking=false; greeting=false; echoUntil=0;
            currentPrompt=null;
            if(voice!=null) voice.SpeakAsyncCancelAll();
            ClearMarks();
            Release();
        }
        void Stop() { Stop("Listening stopped. Choose Enable Hey Jarvis to start again."); }
        void Stop(string reason)
        {
            continuousRequested=false; retryAt=0; failedStarts=0;
            CancelWork();
            Status("Microphone off",reason);
        }
        bool Reconnecting { get { return continuousRequested && retryAt!=0; } }
        void ScheduleReconnect()
        {
            Release();
            int seconds=Math.Min(30,1<<Math.Min(5,failedStarts));
            failedStarts=Math.Min(5,failedStarts+1);
            retryAt=clock.ElapsedMilliseconds+1000*seconds;
            Status("Reconnecting mic","Windows interrupted the audio input. Retrying in "+seconds+
                (seconds==1?" second.":" seconds.")+" Stop listening cancels retries.");
        }
        void InputLost(SpeechRecognitionEngine source)
        {
            if(source==null || source!=engine || !active) return;
            if(continuousRequested && handsFree && liveInput) ScheduleReconnect();
            else Stop("Audio input was interrupted. Enable listening to try again.");
        }
        void Reconnect(long now)
        {
            if(!Reconnecting || now<retryAt || infoOpen || talking || busy || active) return;
            retryAt=0;
            Start(true,null,simulatedSession);
        }
        void ShowInfo(Action show)
        {
            // Do not act on speech while the user reads a modal dialog.
            infoOpen=true;
            CancelWork();
            if(continuousRequested) Status("Listening paused","Listening resumes when you close this window.");
            else Status("Microphone off","Choose Enable Hey Jarvis to start listening.");
            try { show(); }
            finally {
                infoOpen=false;
                if(continuousRequested && !IsDisposed && !Disposing) {
                    retryAt=0;
                    Start(true,null,simulatedSession);
                }
            }
        }
        bool Accept(SpeechRecognitionEngine r) {
            return r==engine && active && !busy && (!talking||greeting) && clock.ElapsedMilliseconds>=silenceUntil;
        }
        void Start(bool continuous, System.IO.Stream sample=null,bool simulatedMic=false)
        {
            if(active) {
                CancelTranscription();
                ClearWake();
                streamingScore=0;frames.Reset();speechInProgress=false;
                Command.Waiting(engine,false);
                listener.Arm(clock.ElapsedMilliseconds); bound=Target.Capture();
                Status("I’m listening","Say your command.");
                return;
            }
            handsFree=continuous;
            // A deliberate new session must not inherit the previous command's
            // echo suppression period (especially quick hotkey retries).
            silenceUntil=0;
            echoUntil=0;
            try {
                var r=engine=Command.CreateRecognizer(continuous);
                r.SpeechDetected+=(s,e)=>Post(()=>{
                    if(!Accept(r)) return;
                    detected=Target.Capture(); speechStarted=clock.ElapsedMilliseconds; speechInProgress=true;
                });
                r.AudioLevelUpdated+=(s,e)=>{
                    if(r!=engine) return;
                    orb.Level=e.AudioLevel;
                    if(e.AudioLevel>0) Interlocked.Exchange(ref lastLevel,clock.ElapsedMilliseconds);
                    if(e.AudioLevel>highestLevel) Interlocked.Exchange(ref highestLevel,e.AudioLevel);
                };
                r.AudioSignalProblemOccurred+=(s,e)=>Post(()=>{
                    if(!Accept(r) || listener.Awake || !liveInput) return;
                    if(e.AudioSignalProblem==AudioSignalProblem.TooSoft)
                        Status("Voice is faint","Move closer to the microphone, then say “Hey Jarvis”.");
                    else if(e.AudioSignalProblem==AudioSignalProblem.TooNoisy)
                        Status("Background noise","Move closer or try a quieter spot.");
                });
                r.SpeechHypothesized+=(s,e)=>Post(()=>{
                    if(Accept(r) && listener.Awake && !greeting && speechStarted>=echoUntil) {
                        speechInProgress=true;
                        Status("I’m listening",(listener.Text+" "+e.Result.Text).Trim());
                    }
                });
                r.SpeechRecognitionRejected+=(s,e)=>Post(()=>FinalSpeech(r,e.Result,true));
                r.SpeechRecognized+=(s,e)=>Post(()=>FinalSpeech(r,e.Result,false));
                r.RecognizeCompleted+=(s,e)=>Post(()=>{
                    if(r!=engine) return;
                    if(sample!=null && e.Error==null) return;
                    InputLost(r);
                });
                if(sample!=null) r.SetInputToWaveStream(sample);
                else if(!simulatedMic) {
                    try {
                        microphone=new Microphone(data=>Post(()=>{if(engine==r) FeedMic(data);}),()=>Post(()=>InputLost(r)));
                    } catch {
                        // Some endpoints do not support mono PCM. Keep the original
                        // Windows device path available for those machines.
                        r.SetInputToDefaultAudioDevice();
                    }
                }
                liveInput=sample==null;
                startedListening=clock.ElapsedMilliseconds; audioCheck=nextDeviceCheck=0; highestLevel=0; micMuted=false;
                Interlocked.Exchange(ref lastLevel,startedListening);
                speechStarted=clock.ElapsedMilliseconds;
                active=true;
                if(continuous && (microphone!=null || testingVoice))StartMonitors(r);
                if(!continuous) { listener.Arm(clock.ElapsedMilliseconds); bound=Target.Capture(); }
                if(microphone==null && !simulatedMic) r.RecognizeAsync(RecognizeMode.Multiple);
                continuousRequested=continuous && liveInput && !testingVoice;
                simulatedSession=simulatedMic;
                retryAt=0;
                Status(continuous?"Say “Hey Jarvis”":"I’m listening",continuous?
                    (microphone!=null?"Auto gain on. Minimize to keep listening in other apps.":"Windows input. Minimize to keep listening in other apps."):"Say your command.");
            } catch(Exception ex) {
                var cause=ex.GetBaseException();
                if(continuousRequested && continuous && !(cause is UnauthorizedAccessException) &&
                    cause.HResult!=unchecked((int)0x80070005)) ScheduleReconnect();
                else {
                    Stop(); Status("Can’t start listening",ex.Message+" Check Windows microphone permissions and English speech.");
                }
            }
        }
        sealed class Segment {
            internal RecognitionResult Result;
            internal byte[] Pcm;
            internal Target Window;
            internal bool Rejected, Echo, NoWakeCues;
            internal int WakeScore;
        }
        void DetectWake(SpeechRecognitionEngine source,long end,int score)
        {
            var monitor=score==1?regionalMonitor:wakeMonitor;
            if(monitor==null || !Accept(source) || talking || listener.Awake || !handsFree) return;
            var history=monitor.Take(end);
            if(history==null) return;
            long now=clock.ElapsedMilliseconds;
            if(streamingScore>0) {
                if(now-lastStreamingWake<750) streamingScore=Math.Max(streamingScore,score);
                return;
            }
            // The name takes priority over unrelated room sounds still being
            // decoded. It does not authorize any action on its own.
            CancelTranscription();
            streamingScore=score;lastStreamingWake=now;
            frames.BeginWake(history);
            speechInProgress=true;detected=Target.Capture();speechStarted=now;
            Status("Heard “Hey Jarvis”","Finish your command, then pause.");
        }
        void FeedMic(short[] block)
        {
            long now=clock.ElapsedMilliseconds;
            if(wakeMonitor!=null || regionalMonitor!=null) {
                if(!active || busy || talking || listener.Awake || now<silenceUntil || now<echoUntil)
                    ClearWake();
                else {
                    if(wakeMonitor!=null)wakeMonitor.Push(block);
                    if(regionalMonitor!=null)regionalMonitor.Push(block);
                }
            }
            if(!active || busy || (talking && !greeting) || now<silenceUntil) {
                streamingScore=0;
                frames.Reset();speechInProgress=false;orb.Level=0;return;
            }
            var pcm=frames.Push(block);
            int level=orb.Level=frames.Level;
            if(level>0) Interlocked.Exchange(ref lastLevel,now);
            if(level>highestLevel) Interlocked.Exchange(ref highestLevel,level);
            if(level>=8) levelUntil=now+400;
            if(!speechInProgress && frames.InSpeech) {
                detected=Target.Capture(); speechStarted=now;barUntil=0;
                if(!talking && checking==null) Status("Hearing you…","Finish your sentence, then pause.");
            }
            speechInProgress=frames.InSpeech;
            if(!speechInProgress && pcm==null && heading.Text=="Hearing you…" && checking==null)
                Status(listener.Awake?"I’m listening":"Say “Hey Jarvis”",listener.Awake?"Say your command.":"Auto gain on. Listening for the wake phrase.");
            if(frames.TooLong || pending.Count>=4) {
                streamingScore=0;
                CancelTranscription();frames.Reset();speechInProgress=false;listener.Reset();
                Status("Background noise","Try one short command in a quieter spot.");
                return;
            }
            if(pcm==null) return;
            bool noCue=streamingScore==0 && !listener.Awake && wakeMonitor!=null && regionalMonitor!=null &&
                wakeMonitor.NoRecentCue && regionalMonitor.NoRecentCue;
            pending.Enqueue(new Segment{Pcm=pcm,Window=detected,Echo=greeting || speechStarted<echoUntil,
                WakeScore=streamingScore,NoWakeCues=noCue});
            if(streamingScore>0)ClearWake();
            streamingScore=0;
            if(checking==null) DrainSpeech(engine);
        }
        static void Classify(Segment part,bool awake,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            using(var rec=Command.CreateRecognizer(!awake))
            using(var stream=new System.IO.MemoryStream(part.Pcm,false)) {
                RecognitionResult rejected=null;
                rec.SpeechRecognitionRejected+=(s,e)=>rejected=e.Result;
                rec.SetInputToAudioStream(stream,new System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,
                    System.Speech.AudioFormat.AudioBitsPerSample.Sixteen,System.Speech.AudioFormat.AudioChannel.Mono));
                token.ThrowIfCancellationRequested();
                var recognized=rec.Recognize(TimeSpan.FromSeconds(4));
                part.Result=recognized??rejected;
                part.Rejected=recognized==null;
            }
        }
        readonly Queue<Segment> pending=new Queue<Segment>();
        CancellationTokenSource checking;
        void CancelTranscription()
        {
            pending.Clear();
            if(checking!=null) { checking.Cancel(); checking=null; }
        }
        void FinalSpeech(SpeechRecognitionEngine r,RecognitionResult result,bool rejected)
        {
            if(r!=engine) return;
            speechInProgress=false;
            if(!Accept(r) || speechStarted<silenceUntil) return;
            bool echo=greeting || speechStarted<echoUntil;
            // The spoken "Yes?" can overlap the next sentence. Ignore a short
            // echo, but recheck a real multiword reply instead of dropping it.
            if(echo && (result==null || result.Words.Count<2 && (rejected || result.Confidence<.45f))) return;
            if(pending.Count>=5) {
                CancelTranscription();
                listener.Retry(clock.ElapsedMilliseconds);
                Status("Please repeat","Say the whole command again.");
                return;
            }
            pending.Enqueue(new Segment{Result=result,Window=detected,Rejected=rejected,Echo=echo});
            if(checking==null) DrainSpeech(r);
        }
        async void DrainSpeech(SpeechRecognitionEngine r)
        {
            var current=checking=new CancellationTokenSource();
            var token=current.Token;
            try {
                while(pending.Count>0) {
                    var part=pending.Dequeue();
                    bool awake=listener.Awake;
                    if(part.Pcm!=null) {
                        Status("Checking your words","Recognizing speech on this PC.");
                        await Task.Run(()=>Classify(part,awake,token));
                        if(token.IsCancellationRequested || r!=engine || !active) return;
                    }
                    var result=part.Result;
                    string words=result==null?"":result.Text;
                    float confidence=result==null?0:result.Confidence;
                    bool missed=part.Rejected || result==null;
                    if(part.Echo) {
                        words=System.Text.RegularExpressions.Regex.Replace(words,@"(?i)^yes\b[ ,.!?]*","").Trim();
                        if(words.Length==0 && part.Pcm==null) continue;
                    }
                    // Avoid starting three more decoders for every desk or fan
                    // noise. Preserve the full fallback on voice cues, during
                    // startup, when a worker stalls or for a named request.
                    if(!awake && part.NoWakeCues && !SpeechCheck.PossibleRequest(words)) {
                        MissedWake();
                        continue;
                    }
                    bool recover=part.Pcm!=null && SpeechCheck.Installed &&
                        ((!awake && !Listener.HasWake(words)) || words.Length==0);
                    bool partialWake=!awake && !part.Echo && part.Pcm!=null && part.Pcm.Length>32000*2.5 &&
                        Listener.HasWake(words) && Command.Incomplete(Listener.StripWake(words));
                    string extra=null;
                    if(recover || partialWake || SpeechCheck.Needed(result,awake,missed)) {
                        Status("Checking your words","Recognizing your command on this PC.");
                        var firstCommand=Command.Parse(Listener.StripWake(words));
                        bool uncertainApp=firstCommand.Verb=="open" && !Command.Apps.Contains(firstCommand.Argument);
                        var regional=!awake && !part.Echo && (recover || partialWake || missed || uncertainApp) && part.Pcm!=null
                            ? Task.Run(()=>SpeechCheck.RegionalCheck(part.Pcm,token)) : null;
                        extra=await Task.Run(()=>SpeechCheck.Decode(recover||partialWake?null:result,token,part.Pcm));
                        string decision=regional==null?"":await regional;
                        if(token.IsCancellationRequested || r!=engine || !active) return;
                        if(part.Echo && extra!=null) {
                            extra=System.Text.RegularExpressions.Regex.Replace(extra,@"(?i)^yes\b[ ,.!?]*","").Trim();
                            if(extra.Length==0) {
                                Status(listener.Awake?"I’m listening":"Say “Hey Jarvis”",listener.Awake?"Say your command.":"Listening for the wake phrase.");
                                continue;
                            }
                        }
                        string resolved=recover?SpeechCheck.Recover(extra,awake):
                            SpeechCheck.Resolve(words,extra,awake,missed,confidence);
                        bool checkMusic=uncertainApp && SpeechCheck.MusicCandidate(decision) && resolved==words;
                        if(!awake && !part.Echo && part.Pcm!=null &&
                           (resolved==null || Listener.WakeOnly(resolved) ||
                             (partialWake && Command.Incomplete(Listener.StripWake(resolved))) ||
                             checkMusic)) {
                            var score=part.WakeScore;
                            if(score<800 && decision!="youtube")
                                score=Math.Max(score,await Task.Run(()=>SpeechCheck.WakeScore(part.Pcm,token)));
                            if(token.IsCancellationRequested || r!=engine || !active) return;
                            var backup=SpeechCheck.RegionalRecovery(decision,words,extra,missed,confidence,score)
                                ?? SpeechCheck.AcousticRecovery(score,words,extra,missed,confidence);
                            if(backup!=null && (resolved==null || !Listener.WakeOnly(backup))) resolved=backup;
                        }
                        if(resolved!=null) {
                            if(resolved!=words || missed || confidence<.57f) confidence=1f;
                            words=resolved; missed=false;
                        } else missed=true;
                    }
                    if(missed || (awake && confidence<.34f)) {
                        if(!awake && (Listener.CanRetryWake(result) ||
                            (Listener.HasWake(words) && confidence>=.42f))) {
                            // An ambiguous action can only ask for a new command.
                            listener.Hear("hey jarvis",.45f,clock.ElapsedMilliseconds);
                            Command.Waiting(r,false); bound=part.Window;
                            Status("I’m listening","Say your command.");
                        } else if(awake) {
                            // A separate PCM segment follows at least 1.28 s of
                            // quiet. A rejected noise burst must not erase a
                            // complete launch while it waits for the UI timer.
                            if(part.Pcm!=null && part.Rejected && listener.CanIgnoreNoise(words,extra)) {
                                Status("I’m listening",listener.Text);
                                continue;
                            }
                            listener.Retry(clock.ElapsedMilliseconds);
                            Status("Please repeat","I missed part of the command. Say it again.");
                        } else if(liveInput) MissedWake();
                        continue;
                    }
                    listener.Hear(words,confidence,clock.ElapsedMilliseconds);
                    if(listener.Awake) {
                        if(!awake) { bound=part.Window; Command.Waiting(r,false); }
                        Status("I’m listening",listener.Text.Length==0?"Say your command.":listener.Text);
                    } else {
                        if(handsFree) Command.Waiting(r,true);
                        if(liveInput) MissedWake();
                    }
                }
            } catch(Exception) {
                if(!token.IsCancellationRequested && r==engine) {
                    pending.Clear();listener.Retry(clock.ElapsedMilliseconds);
                    Status("Please repeat","I missed part of the command. Say it again.");
                }
            } finally {
                if(current==checking) checking=null;
                current.Dispose();
            }
        }
        void MissedWake()
        {
            if(busy || talking) return;
            Status("Missed wake word","I heard sound. Say “Hey Jarvis” clearly or press Ctrl + Alt + J for one command.");
        }
        void UpdateSignal(long now)
        {
            if(!liveInput || now<audioCheck) return;
            audioCheck=now+450;
            int level=Interlocked.Exchange(ref highestLevel,0);
            bool quiet=now-Interlocked.Read(ref lastLevel)>6900;
            if(now>=nextDeviceCheck && (quiet || micMuted || nextDeviceCheck==0)) {
                nextDeviceCheck=now+3000;
                var input=AudioStatus.Read(true);
                micMuted=input!=null && input.Silent;
            }
            if(level>0) micMuted=false;
            bool noSignal=quiet && Interlocked.Read(ref lastLevel)==startedListening;
            signal.Text=micMuted?"Mic muted":noSignal?"No mic signal":quiet?"Quiet":"Mic  "+level+"%";
            signal.ForeColor=micMuted || noSignal?Color.FromArgb(255,192,115):Accent;
            if(busy || talking || listener.Awake || checking!=null || speechInProgress) return;
            if(micMuted || noSignal) {
                string hint=micMuted?"Your Windows microphone is muted. Check Settings → System → Sound.":"No sound detected. Check Settings → System → Sound → Input, then turn listening off and on.";
                if(fullDetail!=hint) Status("Check microphone",hint);
            } else if(heading.Text=="Check microphone") {
                Status("Say “Hey Jarvis”","The microphone is picking up sound. Try “Hey Jarvis, can you hear me?”");
            }
        }
        void Pulse()
        {
            if(active || busy || talking) orb.Invalidate();
            long now=clock.ElapsedMilliseconds;
            Reconnect(now);
            if(active && failedStarts>0 && now-startedListening>10000) failedStarts=0;
            UpdateSignal(now);
            UpdateBar();
            if(overlay!=null && (now>marksUntil || !marked.Same(Target.Capture()))) ClearMarks();
            if(!active || busy || talking || checking!=null) return;
            if(speechInProgress && now-speechStarted>22000) {
                speechInProgress=false; listener.Reset();
                if(!handsFree) Release();
                else Command.Waiting(engine,true);
                Status("Try again","Use a shorter command.");
            }
            if(!testingVoice && listener.TakeGreeting(now,speechInProgress)) {
                Reply("I’m listening","What can I do for you?","Yes?",true);
                return;
            }
            // The PCM listener already waited for the longer pause in the
            // microphone buffer. Keep total end-of-command latency unchanged.
            var result=listener.Poll(now,speechInProgress,microphone!=null || testingVoice?SpeechFrames.SettleMs:1250);
            if(result==null) return;
            var target=bound;
            bound=null;
            if(testingVoice) {
                // The optional sample may never trigger a different action.
                if(!IsExpectedSample(sampleCommand,result)) {
                    Stop("Sample recognition failed. No action taken.");
                    WindowState=FormWindowState.Normal;
                    return;
                }
                continuousRequested=false;
                Release();
                WindowState=FormWindowState.Normal;
            } else if(!handsFree) Release();
            else Command.Waiting(engine,true);
            Execute(result,target);
        }
        internal static bool IsExpectedSample(string sample,Command result)
        {
            if(result==null)return false;
            if(sample=="open Word and write hello world" || sample=="open Notepad and type hello world")
                return result.Verb==Command.Parse(sample).Verb &&
                    String.Equals(result.Argument.TrimEnd('.').Trim('"','“','”'),"hello world",StringComparison.OrdinalIgnoreCase);
            if(sample=="play any song in YouTube")return result.Verb=="song";
            if(result.Verb!="open")return false;
            return (sample=="open YouTube" && Apps.Resolve(result.Argument)=="https://www.youtube.com/") ||
                (sample=="open File Explorer" && Apps.Resolve(result.Argument)==Apps.Resolve("file explorer")) ||
                (sample=="open Spotify" && Apps.Resolve(result.Argument)=="https://open.spotify.com/");
        }
        // User-initiated check from Commands. Send synthesized speech through
        // the same 40 ms frames as WinMM, without opening the real microphone.
        async void TestSample(string request)
        {
            if(active || continuousRequested || busy || talking || !speak.Checked) return;
            sampleCommand=request;
            Start(true,null,true);
            if(!active) return;
            var source=engine;
            Status("Sample voice test","Testing “Hey Jarvis, "+request+"” with a sample. Your microphone is off.");
            WindowState=FormWindowState.Minimized;
            try {
                byte[] data=await Task.Run(()=>{
                    using(var memory=new System.IO.MemoryStream())
                    using(var sampleVoice=new SpeechSynthesizer()) {
                        sampleVoice.SetOutputToAudioStream(memory,new System.Speech.AudioFormat.SpeechAudioFormatInfo(
                            16000,System.Speech.AudioFormat.AudioBitsPerSample.Sixteen,System.Speech.AudioFormat.AudioChannel.Mono));
                        sampleVoice.Speak("Hey Jarvis, "+request+".");
                        return memory.ToArray();
                    }
                });
                const int size=SpeechFrames.Samples*2;
                for(int offset=-size*12;offset<data.Length+size*(SpeechFrames.EndFrames+5);offset+=size) {
                    if(source!=engine || !testingVoice) return;
                    var frame=new short[SpeechFrames.Samples];
                    if(offset>=0 && offset<data.Length)Buffer.BlockCopy(data,offset,frame,0,Math.Min(size,data.Length-offset));
                    FeedMic(frame);
                    await Task.Delay(40);
                }
                for(int i=0;i<160 && source==engine && testingVoice;i++)await Task.Delay(100);
            } catch(Exception) { /* Report a failed check without performing an action. */ }
            if(source==engine && testingVoice) {
                Stop("Sample recognition failed. No action taken.");
                WindowState=FormWindowState.Normal;
            }
        }
        void Reply(string title,string detail,string spoken=null,bool acknowledge=false)
        {
            if(spoken!=null && speak.Checked && voice!=null) {
                greeting=acknowledge;
                talking=true; speechInProgress=false;
                try { currentPrompt=voice.SpeakAsync(spoken); }
                catch { greeting=false; talking=false; detail+=" Audio is unavailable."; }
            }
            Status(title,detail);
        }
        void ReplyOpened(Command command)
        {
            if(command.Verb=="song") {
                Reply("Opening…","YouTube music video","Opening a song on YouTube.");
                return;
            }
            if(command.Verb!="open") {
                Reply("Opening…","Search opened in your browser.","I opened your search.");
                return;
            }
            string app=command.Argument;
            if(app=="youtube" || app=="you tube") app="YouTube";
            if(app=="spotify")app="Spotify";
            if(app=="file explorer" || app=="explorer")app="File Explorer";
            Reply("Opening…",app,"Opening "+app+".");
        }
        void OpenStudio(string request)
        {
            WindowState=FormWindowState.Normal;Activate();
            ShowInfo(()=>{
                using(var page=new CodeStudio(request,words=>Reply("Code Studio",words,words))) {
                    studio=page;
                    try {page.Icon=Icon;page.ShowDialog(this);}
                    finally {studio=null;}
                }
            });
        }
        void ChooseProgram(string request)
        {
            WindowState=FormWindowState.Normal;Activate();
            InstalledProgram selection=null;
            ShowInfo(()=>{
                using(var page=new ProgramPicker(request)) {
                    page.Icon=Icon;
                    if(page.ShowDialog(this)==DialogResult.OK)selection=page.Selected;
                }
            });
            if(selection==null)return;
            try {
                selection.Open();
                Reply("Opening…",selection.Name,"Opening "+selection.Name+".");
            } catch(Exception) {Reply("Action stopped","Windows could not start that program.","I couldn’t open that program.");}
        }
        async void Execute(Command c,Target target)
        {
            int current=++generation;
            if(c.Verb!="number") ClearMarks();
            if(c.Verb=="stop") {Stop("Stopped by voice. Choose Enable Hey Jarvis to listen again.");return;}
            if(c.Verb=="hello") {Reply("I’m here","I can hear you.","Yes, I can hear you.");return;}
            if(c.Verb=="help") {WindowState=FormWindowState.Normal; Activate(); HelpWindow();return;}
            if(c.Verb=="code"){OpenStudio(c.Argument);return;}
            if(c.Verb=="programs" || (c.Verb=="open" && Apps.Resolve(c.Argument)==null)) {
                ChooseProgram(c.Argument);return;
            }
            if(c.Verb=="timeout" || c.Verb=="unknown") {
                Reply("Try again",c.Verb=="unknown"?"Try a phrase from Commands.":"No complete command heard.", "Please repeat the command.");return;
            }
            if(c.Verb=="cancel" || c.Verb=="hide") { Status("Cancelled","Ready for another command.");return; }
            if(c.Verb=="time" || c.Verb=="date") {
                string value=DateTime.Now.ToString(c.Verb=="time"?"h:mm tt":"dddd, MMMM d");
                Reply(value,"Local time on this computer.",value); return;
            }
            if(Input.IsMedia(c.Verb)) {
                try { Input.MediaKey(Handle,c.Verb); Status("Media control","Sent to Windows. Playback depends on the active media app."); }
                catch(Exception err) { Status("Media unavailable",err.Message); }
                return;
            }
            var source=operation=new CancellationTokenSource();
            var token=source.Token;
            busy=true; Status("Working…","Ctrl + Alt + X to stop.");
            try {
                if(c.Verb=="ask") {
                    Status("Thinking locally","Your question stays on this PC. Press Ctrl + Alt + X to stop.");
                    string answer=await Task.Run(()=>{
                        using(var ai=new LocalAi()) {
                            ai.Start(false,token);
                            return ai.Ask(c.Argument,token);
                        }
                    });
                    if(current==generation) Reply("Local AI",answer,answer);
                    return;
                }
                if(c.Verb=="open" || c.Verb=="search" || c.Verb=="youtube" || c.Verb=="song") {
                    await Task.Run(()=>{token.ThrowIfCancellationRequested(); Apps.Open(c);});
                    if(current==generation) ReplyOpened(c);
                    return;
                }
                if(c.IsDraft) {
                    if(c.Verb=="newWord")await Apps.NewWordDocument(c.Argument,token);
                    else await Task.Run(()=>Apps.NewNote(c.Argument,token));
                    if(current==generation) Reply("Draft typed",c.Verb=="newWord"?"Review your new Word document before saving.":"Review your note before saving.","Your draft is ready.");
                    return;
                }
                if(target==null) throw new InvalidOperationException("Focus a supported app before you speak.");
                target.Check();
                if(c.Verb=="numbers" || c.Verb=="click") {
                    var options=await Task.Run(()=>Choice.Find(target,c.Verb=="numbers"?null:c.Argument));
                    if(current!=generation) return;
                    target.Check();
                    if(options.Count==0) throw new InvalidOperationException(c.Verb=="click"?"I couldn’t find “"+c.Argument+"”. Try ‘show numbers’.":"I couldn’t find a supported control here.");
                    if(c.Verb=="numbers") {
                        choices=options; marked=target; marksUntil=clock.ElapsedMilliseconds+25000;
                        overlay=new Markers(choices); overlay.Show();
                        Reply("Choose a number","Say “Hey Jarvis, click number three” within 25 seconds."); return;
                    }
                    if(options.Count!=1) throw new InvalidOperationException("Several controls match. Say ‘show numbers’.");
                    await ActivateChoice(options[0],target,token);
                } else if(c.Verb=="number") {
                    int index=Int32.Parse(c.Argument)-1;
                    if(choices==null || index>=choices.Count || !target.Same(marked) || clock.ElapsedMilliseconds>marksUntil)
                        throw new InvalidOperationException("Say ‘show numbers’ on this window first.");
                    var chosen=choices[index];
                    ClearMarks();
                    await ActivateChoice(chosen,target,token);
                } else if(c.Verb=="type") {
                    await Task.Run(()=>Input.Type(target,c.Argument,token));
                } else if(c.Verb=="read") {
                    if(!speak.Checked) throw new InvalidOperationException("Enable spoken replies to hear selected text.");
                    string selection=await Task.Run(()=>target.Read());
                    if(current==generation) Reply("Reading selection","Ctrl + Alt + X to stop.",selection);
                    return;
                } else if(c.Verb=="guide" || c.Verb=="preview" || c.Verb=="task") {
                    if(!LocalAi.Present) throw new InvalidOperationException("JARVIS needs its local AI files.");
                    var mode=c.Verb=="task"?"background":c.Verb=="preview"?"dry-run":"guide";
                    ScreenAgent.Arguments(target.App,c.Argument,mode);
                    if(!ApproveGuide(target,c.Argument,mode)) return;
                    if(current!=generation) return;
                    Status(c.Verb=="task"?"Working in "+target.App:c.Verb=="preview"?"Previewing…":"Reading the window",
                        "Keep "+target.App+" in front. Press Ctrl + Alt + X to stop.");
                    string answer=await Task.Run(()=>ScreenAgent.Run(target,c.Argument,mode,token));
                    if(current==generation) Reply(c.Verb=="task"?"Task result":c.Verb=="preview"?"Preview":"Screen guide",answer,answer);
                    return;
                } else await Task.Run(()=>{token.ThrowIfCancellationRequested();Input.Navigate(target,c.Verb);});
                if(current==generation) Reply(c.Verb=="type"?"Draft typed":"Done",c.Verb=="type"?"Review your text. Nothing was sent.":"Command applied in "+target.App+".",c.Verb=="type"?"Your draft is ready.":"Done.");
            } catch(Exception error) {
                if(current==generation) {
                    string message=error is InvalidOperationException?error.Message:"That control isn’t available. Focus the app and try again.";
                    Reply("Action stopped",message,message);
                }
            } finally {
                if(current==generation) {
                    operation=null; busy=false; silenceUntil=clock.ElapsedMilliseconds+400;
                    Status(heading.Text,fullDetail);
                }
                source.Dispose();
            }
        }
        async Task ActivateChoice(Choice choice,Target target,CancellationToken token)
        {
            // Direct voice activation is limited to simple navigation. Review
            // other named controls even when the recognizer is confident.
            if(!Command.Navigation.Any(choice.Matches)
                && !Confirm(target,"Activate “"+choice.Name+"” in "+target.App+"?"))
                throw new InvalidOperationException("No control was activated.");
            await Task.Run(()=>{token.ThrowIfCancellationRequested(); choice.Invoke(target);});
        }
        bool Confirm(Target target,string question)
        {
            var answer=MessageBox.Show(this,question,"JARVIS  ·  Review action",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
            if(answer!=DialogResult.Yes) {Status("Cancelled","No action taken.");return false;}
            if(!target.Same(Target.Capture())) {
                SetForegroundWindow(target.Handle);
                target.Check();
            }
            return true;
        }
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Build-time smoke check of the shipped executable without opening
            // the microphone, registering shortcuts or controlling any app.
            if(args.Length==1 && args[0]=="--check") {
                try {
                    using(var engine=Command.CreateRecognizer())
                    using(var ui=new Assistant()) {
                        return engine.Grammars.Count>0 && !ui.active && ui.toggle.Enabled ? 0 : 1;
                    }
                } catch { return 1; }
            }
            bool first;
            using(var mutex=new Mutex(true,@"Local\JarvisWindowsVoice1",out first)) {
                if(!first) {MessageBox.Show("JARVIS is already open. Switch to it from the taskbar."); return 0;}
                Application.Run(new Assistant());
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }
}
