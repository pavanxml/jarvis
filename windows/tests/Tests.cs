using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace Jarvis
{
    internal sealed partial class Assistant
    {
        // Exercise the same callbacks as a device dropout without disconnecting
        // a physical device or turning on a real mic in the test process.
        public void CheckMicSession()
        {
            tick.Stop();
            Action<bool,string> check=(ok,name)=>{
                if(!ok) throw new Exception("Mic session: "+name);
                Console.WriteLine("PASS "+name);
            };
            try {
                ShowInfo(()=>{});
                check(!active && !Reconnecting,"opening help while off stays off");
                Start(true,null,true);
                var initial=engine;
                check(active && continuousRequested,"hands-free session started");
                listener.Hear("hey jarvis open",.95f,clock.ElapsedMilliseconds);
                InputLost(initial);
                check(!active && Reconnecting && !listener.Awake && toggle.Text=="Stop listening" &&
                    BarText(0)=="Reconnecting mic…","device loss clears partial action and offers stop");
                Reconnect(retryAt-1);
                check(!active,"retry waits for its deadline");
                Reconnect(retryAt);
                check(active && engine!=initial && handsFree && simulatedSession && !Reconnecting,"hands-free input resumes");
                InputLost(initial);
                check(active && !Reconnecting,"stale callbacks leave the new session alone");
                ShowInfo(()=>check(!active && state.Text=="PAUSED","help pauses recognition"));
                check(active && !listener.Awake && handsFree,"closing help restores wake mode");
                Start(false);
                check(active && listener.Awake && handsFree,"listen-once shortcut preserves an enabled session");
                InputLost(engine);
                Stop();
                Reconnect(long.MaxValue);
                check(!active && !continuousRequested && !Reconnecting,"stop during retry stays off");
                Start(true,null,true);
                ShowInfo(()=>Stop());
                check(!active && !continuousRequested,"stop inside help prevents resume");
                Start(false,null,true);
                InputLost(engine);
                Reconnect(long.MaxValue);
                check(!active && !Reconnecting,"one-shot input never turns into hands-free mode");
                Start(true,null,true);
                Execute(new Command("stop"),null);
                check(!active && !Reconnecting && fullDetail.Contains("voice"),"explicit voice stop stays off");
            } finally { Stop();tick.Start(); }
        }
        public bool QuietPhrase(byte[] data,string expected,int divisor,string streamWorker=null,bool trailingNoise=false)
        {
            tick.Stop();
            Start(true,null,true);
            if(streamWorker!=null) {
                var source=engine;
                StartMonitors(source,streamWorker);
            }
            var captions=new System.Collections.Generic.HashSet<string>();
            // Simulate an earlier room sound still occupying the decoder.
            // The new wake must interrupt it before Explorer can be heard.
            var previous=streamWorker!=null && expected=="open File Explorer"?new CancellationTokenSource():null;
            if(previous!=null)checking=previous;
            var watch=Stopwatch.StartNew();
            try {
                for(int pos=-SpeechFrames.Samples*8;pos<data.Length/2+SpeechFrames.Samples*(SpeechFrames.EndFrames+6);pos+=SpeechFrames.Samples) {
                    var part=new short[SpeechFrames.Samples];
                    for(int j=0;j<part.Length;j++) {
                        int ix=(pos+j)*2;
                        if(ix>=0 && ix+1<data.Length) part[j]=(short)(BitConverter.ToInt16(data,ix)/divisor);
                    }
                    FeedMic(part);
                    captions.Add(BarText(clock.ElapsedMilliseconds));
                    if(streamWorker!=null) {
                        Application.DoEvents();Thread.Sleep(40);
                    }
                }
                if(trailingNoise) {
                    // A separate burst while the previous settled request is
                    // still being recognized. No speech or new wake phrase.
                    var random=new Random(631);
                    for(int i=0;i<SpeechFrames.EndFrames+8;i++) {
                        var block=new short[SpeechFrames.Samples];
                        if(i<6)for(int j=0;j<block.Length;j++)block[j]=(short)random.Next(-650,651);
                        FeedMic(block);
                    }
                }
                while(checking!=null && watch.Elapsed.TotalSeconds<15) {Application.DoEvents();Thread.Sleep(10);}
                var label=BarText(clock.ElapsedMilliseconds);
                string result=!listener.Awake?"idle":listener.Text.Length==0?"wake":Command.Parse(listener.Text).Verb;
                bool heard=captions.Any(x=>x.StartsWith("Hearing you"));
                bool passed=(data.Length==0?!heard:heard && captions.Contains("Checking words…"));
                if(previous!=null)passed&=previous.IsCancellationRequested;
                if(streamWorker!=null) {
                    bool detectedWake=captions.Contains("Hey Jarvis · Listening");
                    Console.WriteLine("Streaming wake="+detectedWake+" command="+result);
                    passed&=detectedWake==(expected!="idle");
                }
                if(expected=="code") {
                    var submitted=listener.Poll(clock.ElapsedMilliseconds+SpeechFrames.SettleMs,speechInProgress,SpeechFrames.SettleMs);
                    Console.WriteLine("Coding sample: "+(submitted==null?"(none)":submitted.Verb+" "+submitted.Argument));
                    passed&=submitted!=null && submitted.Verb=="code" && submitted.Argument.ToLowerInvariant().Contains("python")
                        && Programming.Example(0,submitted.Argument)!=null;
                } else if(expected=="newWord" || expected=="newNote") {
                    var submitted=listener.Poll(clock.ElapsedMilliseconds+SpeechFrames.SettleMs,speechInProgress,SpeechFrames.SettleMs);
                    var sample=expected=="newWord"?"open Word and write hello world":"open Notepad and type hello world";
                    Console.WriteLine("Draft sample: "+(submitted==null?"(no command)":submitted.Verb+" "+submitted.Argument));
                    passed&=Assistant.IsExpectedSample(sample,submitted) && active && !listener.Awake;
                } else if(expected=="open Spotify" || expected=="song") {
                    var submitted=listener.Poll(clock.ElapsedMilliseconds+SpeechFrames.SettleMs,speechInProgress,SpeechFrames.SettleMs);
                    var dest=submitted==null?"":Apps.Destination(submitted)??"";
                    bool isSong=expected=="song";
                    passed&=(isSong ? dest.StartsWith("https://www.youtube.com/watch?v=") : dest=="https://open.spotify.com/")
                        && listener.Poll(clock.ElapsedMilliseconds+3000,false)==null &&
                        CheckYouTubeReply(submitted,isSong?"OpeningasongonYouTube":"OpeningSpotify");
                } else if(expected=="open YouTube" || expected=="open File Explorer") {
                    bool explorer=expected=="open File Explorer";
                    var submitted=listener.Poll(clock.ElapsedMilliseconds+SpeechFrames.SettleMs,speechInProgress,SpeechFrames.SettleMs);
                    passed&=submitted!=null && submitted.Verb=="open" &&
                        Apps.Resolve(submitted.Argument)==(explorer?Apps.Resolve("file explorer"):"https://www.youtube.com/") &&
                        listener.Poll(clock.ElapsedMilliseconds+3000,false)==null &&
                        CheckYouTubeReply(submitted,explorer?"OpeningFileExplorer":"OpeningYouTube");
                } else passed&=expected==result;
                if(data.Length>0 && expected!="idle" && divisor>1) passed&=frames.Gain>1.0;
                if(expected=="idle" && data.Length>0) passed&=label=="Missed wake word";
                if(!passed) Console.WriteLine("Expected "+expected+" got "+result+" bar="+label+" gain="+frames.Gain+" recognized="+listener.Text+" / "+heading.Text);
                return passed;
            } finally { Stop(); if(previous!=null)previous.Dispose(); }
        }
        // Test the same acknowledgement used after a successful launch, without
        // opening a browser or playing test audio through the user's speakers.
        bool CheckYouTubeReply(Command submitted,string expected="OpeningYouTube")
        {
            using(var output=new MemoryStream()) {
                string spoken="";
                EventHandler<SpeakProgressEventArgs> capture=(s,e)=>spoken+=e.Text;
                voice.SetOutputToWaveStream(output);
                voice.SpeakProgress+=capture;
                try {
                    speak.Checked=true;
                    ReplyOpened(submitted);
                    bool caption=talking && (submitted.Verb=="song"?fullDetail=="YouTube music video":BarText(clock.ElapsedMilliseconds).Replace(" ","")==expected);
                    var watch=Stopwatch.StartNew();
                    while(talking && watch.Elapsed.TotalSeconds<6) {Application.DoEvents();Thread.Sleep(10);}
                    bool ok=caption && output.Length>5000 && spoken.Replace(" ","").TrimEnd('.')==expected
                        && !talking && active && handsFree && !listener.Awake;
                    if(!ok) Console.WriteLine("Reply="+spoken+" audio="+output.Length+" caption="+caption);
                    return ok;
                } finally {
                    voice.SpeakProgress-=capture;
                    voice.SetOutputToNull();
                }
            }
        }
        // Feed one clip at a time to the same running listener. Let the real
        // synthesizer finish each reply before the next simulated utterance.
        public void CheckConversation()
        {
            using(var output=new MemoryStream())
            using(var speech=new SpeechSynthesizer()) {
                voice.SetOutputToWaveStream(output);
                speak.Checked=true;
                try {
                    var lines=new[]{"Hey Jarvis","can you hear me","Hey Jarvis what time is it"};
                    for(int i=0;i<lines.Length;i++) using(var clip=new MemoryStream()) {
                        speech.SetOutputToWaveStream(clip);
                        speech.Speak(lines[i]);
                        speech.SetOutputToNull();
                        clip.Position=0;
                        long before=output.Length;
                        if(i==0) Start(true,clip);
                        else {
                            engine.SetInputToWaveStream(clip);
                            engine.RecognizeAsync(RecognizeMode.Multiple);
                        }
                        var watch=Stopwatch.StartNew();
                        while(watch.Elapsed.TotalSeconds<9) {
                            Application.DoEvents();
                            if(!busy && !talking && output.Length>before+1000) break;
                            Thread.Sleep(15);
                        }
                        if(!active || talking || output.Length<=before+1000 || (i==0 && !listener.Awake)
                           || (i==1 && heading.Text!="I’m here") || (i==2 && fullDetail!="Local time on this computer."))
                            throw new Exception("Dialogue failed after "+lines[i]+" / "+heading.Text+" / "+fullDetail);
                        Console.WriteLine("Spoken response to "+lines[i]+": "+heading.Text);
                        Thread.Sleep(650);
                    }
                } finally { Stop();voice.SetOutputToNull(); }
            }
        }
        public string RunWave(MemoryStream wave,MemoryStream output,string expected,int pid)
        {
            var t=Target.Capture();
            if(t==null || t.Pid!=pid) throw new Exception("Fixture lost focus before the audio check.");
            if(output!=null) voice.SetOutputToWaveStream(output);
            speak.Checked=output!=null;
            Start(true,wave);
            if(engine!=null) {
                engine.SpeechRecognized+=(s,e)=>Console.WriteLine("Synthetic phrase: "+e.Result.Text+" ["+e.Result.Grammar.Name+"]");
                engine.SpeechRecognitionRejected+=(s,e)=>Console.WriteLine("Rejected synthetic phrase: "+e.Result.Text);
            }
            var watch=Stopwatch.StartNew();
            int timeout=expected=="Screen guide" || expected=="Preview" || expected=="Task result"?420:expected=="Local AI"?160:20;
            while(watch.Elapsed.TotalSeconds<timeout) {
                Application.DoEvents();
                bool greeted=expected!="I’m listening" || (output!=null && output.Length>5000);
                if(!busy && !talking && ((heading.Text==expected && greeted) || heading.Text=="Action stopped")) break;
                Thread.Sleep(12);
            }
            var status=heading.Text;
            var detail=fullDetail;
            if(expected=="Choose a number") {
                if(overlay==null || !overlay.Visible || !t.Same(Target.Capture())) throw new Exception("Numbers changed the foreground.");
                Release();
            } else Stop();
            if(output!=null) voice.SetOutputToNull();
            if(status!=expected) throw new Exception("Voice flow expected "+expected+" but got "+status+" / "+detail);
            return detail;
        }
    }
    class Tests
    {
        static int passed;
        static void Expect(bool success, string name)
        {
            if(!success) throw new Exception("FAILED " + name);
            passed++;
            Console.WriteLine("PASS " + name);
        }
        static void Denied(Action action, string name) {
            try {action();} catch (InvalidOperationException) {Expect(true,name);return;}
            throw new Exception("FAILED "+name);
        }
        static RecognitionResult Say(SpeechRecognitionEngine rec, SpeechSynthesizer speech,string phrase)
        {
            using(var wave=new MemoryStream()) {
                speech.SetOutputToWaveStream(wave);
                var prompt=new PromptBuilder();
                prompt.AppendBreak(TimeSpan.FromMilliseconds(260));
                prompt.AppendText(phrase);
                prompt.AppendBreak(TimeSpan.FromMilliseconds(1500));
                speech.Speak(prompt);
                speech.SetOutputToNull();
                wave.Position=0;
                rec.SetInputToWaveStream(wave);
                var result=rec.Recognize(TimeSpan.FromSeconds(8));
                rec.SetInputToNull();
                return result;
            }
        }
        static byte[] LocalClip(string name,string phrase,int format,int rate=0)
        {
            // The newer Windows voices are not enumerated by System.Speech.
            // Select an existing voice for this in-memory clip only.
            dynamic synth=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice"));
            dynamic buffer=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream"));
            dynamic voice=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpObjectToken"));
            try {
                buffer.Format.Type=format;
                synth.AudioOutputStream=buffer;
                voice.SetId(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens\"+name,"",false);
                synth.Voice=voice;
                synth.Rate=rate;
                synth.Speak(phrase,0);
                return (byte[])buffer.GetData();
            } finally {
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(synth);
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(buffer);
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(voice);
            }
        }
        static RecognitionResult LocalVoice(SpeechRecognitionEngine rec,string name,string phrase)
        {
                var data=LocalClip(name,phrase,22);
                using(var raw=new MemoryStream()) {
                    raw.Write(new byte[11024],0,11024);raw.Write(data,0,data.Length);
                    raw.Write(new byte[70560],0,70560);raw.Position=0;
                    rec.SetInputToAudioStream(raw,new System.Speech.AudioFormat.SpeechAudioFormatInfo(22050,
                        System.Speech.AudioFormat.AudioBitsPerSample.Sixteen,System.Speech.AudioFormat.AudioChannel.Mono));
                    var result=rec.Recognize(TimeSpan.FromSeconds(8));
                    rec.SetInputToNull();
                    return result;
                }
        }
        // Deliberate pauses both sides of the end-of-phrase threshold.
        // No app is launched and no voice leaves the process for network use.
        static byte[] TrimClip(byte[] data)
        {
            int first=0,last=data.Length;
            while(first<last && Math.Abs((int)BitConverter.ToInt16(data,first))<100) first+=2;
            while(last>first && Math.Abs((int)BitConverter.ToInt16(data,last-2))<100) last-=2;
            return data.Skip(first).Take(last-first).ToArray();
        }
        static void PausedSpeech()
        {
            using(var ui=new Assistant(false)) {
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                int count=0,fail=0;
                using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
                foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM"))) {
                    var cue=TrimClip(LocalClip(name,"Hey Jarvis",18));
                    var question=TrimClip(LocalClip(name,"can you hear me",18));
                    foreach(int gap in new[]{320,600,1050}) {
                        var clip=cue.Concat(new byte[gap*32]).Concat(question).ToArray();
                        bool ok=ui.QuietPhrase(clip,"hello",32);
                        Console.WriteLine((ok?"PASS ":"MISS ")+name+" pause "+gap+" ms");count++;
                        if(!ok) fail++;
                    }
                }
                ui.Close();
                Expect(count>0 && fail==0,"delayed second half of wake command");
            }
        }
        static void YouTubeSpeech(bool noise=false)
        {
            using(var ui=new Assistant(false)) {
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                int count=0,fail=0;
                using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
                foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM"))) {
                    var all=LocalClip(name,"Hey Jarvis open YouTube",18);
                    var start=TrimClip(LocalClip(name,"Hey Jarvis open",18));
                    var yt=TrimClip(LocalClip(name,"YouTube",18));
                    foreach(int gap in noise?new[]{0}:new[]{0,-1,400,1100}) {
                        var clip=gap<=0?all:start.Concat(new byte[gap*32]).Concat(yt).ToArray();
                        bool ok=ui.QuietPhrase(clip,"open YouTube",gap<0?32:1,null,noise);
                        Console.WriteLine((ok?"PASS ":"MISS ")+name+" open YouTube "+(gap==0?"normal":gap<0?"quiet":"pause "+gap+" ms"));
                        if(!ok)fail++;
                        count++;
                    }
                }
                ui.Close();
                Expect(count>0 && fail==0,"single YouTube destination for the full command");
            }
        }
        // An inexpensive room simulation. Add a fan tone, a short reflection
        // and a low microphone level before the normal input gain stage.
        static byte[] Room(byte[] samples,int noise)
        {
            var bytes=new byte[samples.Length+32000];
            var random=new Random(231);
            for(int i=0;i<bytes.Length;i+=2) {
                int j=i-24000;
                double dry=j>=0 && j+1<samples.Length?BitConverter.ToInt16(samples,j):0;
                double wet=j>=1700 && j-1699<samples.Length?BitConverter.ToInt16(samples,j-1700):0;
                int n=(int)((dry+wet*.33)/12+noise*(Math.Sin(i*Math.PI*120/16000)+random.NextDouble()-.5));
                bytes[i]=(byte)n;bytes[i+1]=(byte)(n>>8);
            }
            return bytes;
        }
        static void MusicSpeech(bool room,bool stream=false)
        {
            int total=0,fail=0;
            using(var ui=new Assistant(false)) {
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
                foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM"))) {
                    foreach(string phrase in new[]{"Hey Jarvis open Spotify","Hey Jarvis play any song in YouTube","Hey Jarvis play any song on YouTube"}) {
                        byte[] raw=LocalClip(name,phrase,18);
                        bool ok=ui.QuietPhrase(room?Room(raw,70):raw,phrase.Contains("Spotify")?"open Spotify":"song",1,stream?SpeechCheck.Detector:null);
                        Console.WriteLine((ok?"PASS ":"MISS ")+name+" "+phrase);
                        total++;if(!ok)fail++;
                    }
                }
                ui.Close();
            }
            Expect(total>0 && fail==0,"music speech "+(total-fail)+"/"+total);
        }
        static void CodingSpeech()
        {
            int count=0,failures=0;
            using(var ui=new Assistant(false))
            using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens")) {
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM"))) {
                    var clip=LocalClip(name,"Hey Jarvis, write a Python program to add two numbers",18);
                    bool ok=ui.QuietPhrase(clip,"code",1);
                    Console.WriteLine((ok?"PASS ":"MISS ")+name);
                    if(!ok)failures++;
                    count++;
                }
                ui.Close();
            }
            Expect(count>0 && failures==0,"coding recognition "+(count-failures)+"/"+count);
        }
        static void WritingSpeech()
        {
            int count=0,failures=0;
            using(var ui=new Assistant(false))
            using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens")) {
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM")))
                foreach(bool word in new[]{true,false}) {
                    var sample=word?"open Word and write hello world":"open Notepad and type hello world";
                    var clip=LocalClip(name,"Hey Jarvis, "+sample,18);
                    bool ok=ui.QuietPhrase(clip,word?"newWord":"newNote",1);
                    Console.WriteLine((ok?"PASS ":"MISS ")+name+" "+sample);
                    if(!ok)failures++;
                    count++;
                }
                ui.Close();
            }
            Expect(count>0 && failures==0,"draft recognition "+(count-failures)+"/"+count);
        }
        static void StreamSpeech(bool explorer=false)
        {
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"wake\JarvisWake.exe");
            Expect(File.Exists(path),"staged streaming detector");
            using(var ui=new Assistant(false)) {
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                int total=0,failed=0;
                using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
                foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM"))) {
                    foreach(bool wake in new[]{true,false}) {
                        string request=explorer?"open File Explorer":"open YouTube";
                        var clip=Room(LocalClip(name,(wake?"Hey Jarvis, ":"")+request,18),35);
                        bool ok=ui.QuietPhrase(clip,wake?request:"idle",1,path);
                        Console.WriteLine((ok?"PASS ":"MISS ")+name+" stream with wake="+wake);
                        total++;
                        if(!ok) failed++;
                    }
                }
                ui.Close();
                Expect(total>0 && failed==0,"live paced streaming detector "+(total-failed)+"/"+total);
            }
        }
        static void RoomSpeech()
        {
            using(var ui=new Assistant(false)) {
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                int total=0,fail=0;
                using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
                foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_en"))) {
                    foreach(var rate in new[]{0,4,-2}) {
                        var clip=Room(LocalClip(name,"Hey Jarvis, open YouTube",18,rate),115);
                        bool ok=ui.QuietPhrase(clip,"open YouTube",1);
                        Console.WriteLine((ok?"PASS ":"MISS ")+name+" room "+rate);
                        total++;
                        if(!ok) fail++;
                    }
                }
                ui.Close();
                Expect(total>0 && fail==0,"room speech "+(total-fail)+"/"+total);
            }
        }
        static void RegionalTests()
        {
            int count=0,failures=0;
            const string target="Hey Jarvis open YouTube";
            using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
            foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM"))) {
                foreach(var phrase in new[]{target,"open YouTube","Hey Jarvis do not open YouTube","Hey John open YouTube","Hey Jarvis open Google"}) {
                    var clip=new byte[7000].Concat(LocalClip(name,phrase,18)).Concat(new byte[17000]).ToArray();
                    var decision=SpeechCheck.RegionalCheck(clip,CancellationToken.None);
                    bool ok=phrase==target ? decision=="youtube" || decision=="possible" : decision=="none";
                    Console.WriteLine((ok?"PASS ":"MISS ")+name+" "+phrase+" -> "+decision);
                    count++;
                    if(!ok)failures++;
                }
            }
            const string full="hey jarvis open youtube";
            Expect(SpeechCheck.RegionalRecovery("youtube","","",true,0,0)==full,"complete regional match");
            Expect(SpeechCheck.RegionalRecovery("possible","","",true,0,0)==null,"partial result needs wake");
            Expect(SpeechCheck.RegionalRecovery("possible","hey jarvis","",true,.1f,0)==null,"rejected wake cannot validate partial result");
            Expect(SpeechCheck.RegionalRecovery("possible","","",true,0,950)==full,"acoustic confirmation of partial result");
            Expect(SpeechCheck.RegionalRecovery("youtube","open google","",false,.8f,990)==null,"respect conflicting destination");
            Expect(SpeechCheck.RegionalRecovery("youtube","","open YouTube and type hello",false,.8f,990)==null,"no inferred compound instruction");
            Expect(SpeechCheck.RegionalRecovery("youtube","","don't open youtube",true,0,990)==null,"respect negative request");
            Expect(SpeechCheck.RegionalRecovery("none","","",true,0,990)==null,"no guessed command");
            Expect(count>0 && failures==0,"regional speech "+(count-failures)+"/"+count);
        }
        static void AcousticTests()
        {
            Expect(SpeechCheck.HasDetector,"local acoustic detector installed");
            var stop=CancellationToken.None;
            int samples=0;
            using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
            foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM"))) {
                foreach(var phrase in new[]{"Hey Jarvis open YouTube","Hey Jarvis","open YouTube","Hey James","hi everyone"}) {
                    var clip=new byte[8500].Concat(LocalClip(name,phrase,18)).Concat(new byte[32000]).ToArray();
                    var score=SpeechCheck.WakeScore(clip,stop);
                    bool expected=phrase.StartsWith("Hey Jarvis");
                    Expect(expected?score>=800:score<600,name+" "+phrase+" detector "+score);
                    if(phrase=="Hey Jarvis open YouTube") {
                        var extra=SpeechCheck.Decode(null,stop,clip);
                        var heard=SpeechCheck.AcousticRecovery(score,"",extra);
                        var listener=new Listener();
                        listener.Hear(heard,1,10);
                        var cmd=listener.Poll(1800,false);
                        Expect(cmd!=null && cmd.Verb=="open" && Apps.Resolve(cmd.Argument)=="https://www.youtube.com/",
                            "recover a complete YouTube command when Windows returns no words: "+extra);
                    }
                    samples++;
                }
            }
            Expect(samples>0,"used installed English voices");
            Expect(SpeechCheck.AcousticRecovery(100,"","open youtube")==null,"weak audio never authorizes an app");
            Expect(SpeechCheck.AcousticRecovery(950,"open calculator","open youtube")=="hey jarvis","conflict requires fresh command");
            Expect(SpeechCheck.AcousticRecovery(970,"","do not open youtube")=="hey jarvis","no guessing from negation");
            Expect(SpeechCheck.AcousticRecovery(980,"","type a word")=="hey jarvis","no typing from acoustic recovery");
            Expect(SpeechCheck.AcousticRecovery(999,"","open anything.exe")=="hey jarvis","no unknown programs");
            Expect(SpeechCheck.AcousticRecovery(999,"hey jarvis open teams","Hey Jarvis, open YouTube.",true,.23f)=="hey jarvis open youtube","a rejected guess cannot veto two strong matches");
            Expect(SpeechCheck.AcousticRecovery(999,"hey jarvis open teams","Hey Jarvis, open YouTube.",true,.65f)=="hey jarvis","a credible conflicting app still requires a repeat");
            Expect(SpeechCheck.AcousticRecovery(999,"hey jarvis open teams","open YouTube.",true,.23f)=="hey jarvis","no conflict override without a clear spoken wake");
            Expect(SpeechCheck.AcousticRecovery(0,"open you tube","Hey Jarvis, open YouTube.")=="hey jarvis open youtube","independent matching destination when acoustic model is absent");
            Expect(SpeechCheck.AcousticRecovery(0,"open you tube","Open YouTube.")==null,"two matching destinations still require a wake");
            Expect(SpeechCheck.AcousticRecovery(0,"","Hey Jarvis, open YouTube.")==null,"one transcript alone cannot launch an app");
            Expect(SpeechCheck.AcousticRecovery(995,"hey jervis who formative","Hey Jarvis, open you do.",true,.38f)=="hey jarvis open youtube","clipped destination with three corroborating wake matches");
            Expect(SpeechCheck.AcousticRecovery(850,"hey jarvis","Hey Jarvis, open you do.")=="hey jarvis","weak acoustic evidence never guesses a clipped name");
            Expect(SpeechCheck.AcousticRecovery(995,"","Hey Jarvis, open you do.")=="hey jarvis","no clipped name correction from a single wake transcript");
            Expect(SpeechCheck.AcousticRecovery(995,"hey jarvis open calendar","Hey Jarvis, open you do.")=="hey jarvis","no clipped name correction over a credible conflicting app");
            Expect(SpeechCheck.AcousticRecovery(960,"","Hey Jarvis don't open YouTube")=="hey jarvis","negative request stays inactive");
            Expect(SpeechCheck.AcousticRecovery(930,"","Hey Jarvis open YouTube and type hello")=="hey jarvis","compound action is never inferred");
            Expect(SpeechCheck.Recover("Open YouTube.",true)=="open youtube","follow-up after a confirmed wake");
        }
        static void QuietSpeech()
        {
            using(var ui=new Assistant(false)) {
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                Expect(ui.QuietPhrase(new byte[0],"idle",1),"silence stays idle");
                Expect(SpeechCheck.Recover("Hey Jarvis open YouTube",false)=="hey jarvis","a missed wake cannot authorize an action");
                Expect(SpeechCheck.Recover("hello there",false)==null,"no activation on arbitrary speech");
                int fail=0;
                using(var voices=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
                foreach(string name in voices.GetSubKeyNames().Where(v=>v.StartsWith("MSTTS_V110_enIN_") || v.EndsWith("DavidM") || v.EndsWith("ZiraM"))){
                    foreach(var phrase in new[]{"Hey Jarvis","Hey Jarvis can you hear me","Hey Jarvis what time is it","hello everyone",
                        "Hey Jarvis please open YouTube","Hey Jarvis open WhatsApp","Hey Jarvis type hello world","Hey Jarvis go to the next tab"}) {
                        var expected=phrase=="Hey Jarvis"?"wake":phrase.Contains("hear")?"hello":phrase.Contains("time")?"time":
                            phrase.Contains("open")?"open":phrase.Contains("type")?"type":phrase.Contains("tab")?"nextTab":"idle";
                        var success=ui.QuietPhrase(LocalClip(name,phrase,18),expected,32);
                        if(success)Expect(true,"quiet speech "+name+" "+phrase);
                        else {Console.WriteLine("MISS "+name+" "+phrase);fail++;}
                    }
                }
                ui.Close();
                Expect(fail==0,"quiet speech and bar status");
            }
        }
        static void NaturalSpeech()
        {
            if(!SpeechCheck.Installed) {
                Console.WriteLine("Secondary speech model not installed. Skipping offline checks.");
                return;
            }
            Expect(Command.Parse("could you please open the WhatsApp app for me?").Argument=="whatsapp","natural WhatsApp request");
            Expect(Command.Parse("please type can you open it for me please").Argument=="can you open it for me please","dictation preserves polite phrases");
            Expect(Command.Incomplete("could you please open"),"pause after a polite request");
            Expect(Command.Parse("Open, YouTube").Argument=="youtube","punctuation following launch verb");
            Expect(Command.Parse("Open you too.").Argument=="youtube","spoken YouTube homophone");
            Expect(Command.Parse("type open you too").Argument=="open you too","no homophone correction in a draft");
            Expect(Command.Parse("search for open you too").Argument=="open you too","no homophone correction in a search");
            Expect(Command.Parse("type Open, YouTube").Argument=="Open, YouTube","dictated punctuation is preserved");
            Expect(SpeechCheck.Resolve("hey jarvis open due to","Hey Jarvis Open, YouTube",false,false,.64f)=="hey jarvis Open, YouTube","recover a punctuated app command");
            Expect(SpeechCheck.Resolve("hey jarvis open youtube","Hey Jarvis Open, calculator.",false,false,.78f)==null,"punctuation must not override conflicting app names");
            Expect(SpeechCheck.Resolve("hey jarvis open youtube","Hey Jarvis open calculator.",false,false,.78f)==null,"conflicting app names require a repeat");
            Expect(SpeechCheck.Resolve("hey jarvis open youtube","Hey Jarvis, don't open YouTube.",false,false,.78f)==null,"negative transcript vetoes launch");
            Expect(SpeechCheck.Resolve("open youtube","Hey Jarvis open calculator.",false,false,.78f)==null,"no wake inferred from secondary transcription");
            Expect(SpeechCheck.Resolve("hey jarvis click home","Hey Jarvis click send.",false,false,.76f)==null,"conflicting buttons require a repeat");
            using(var rec=Command.CreateRecognizer(true))
            using(var speech=new SpeechSynthesizer()) {
                RecognitionResult rejected=null;
                rec.SpeechRecognitionRejected+=(s,e)=>{rejected=e.Result;};
                string[,] cases={{"please open YouTube","open","youtube"},
                    {"can you open Google Chrome for me","open","google chrome"},
                    {"go to the next tab","nextTab",""},
                    {"type I will be there in ten minutes","type","i will be there in 10 minutes"},
                    {"open WhatsApp","open","whatsapp"},{"what is the capital of India","ask","what is the capital of india"},
                    {"click on the home button","click","home"}};
                int failed=0;
                var voices=speech.GetInstalledVoices().Where(v=>v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName=="en").Select(v=>v.VoiceInfo.Name).ToList();
                using(var oneCore=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"))
                    if(oneCore!=null) voices.AddRange(oneCore.GetSubKeyNames().Where(n=>n.StartsWith("MSTTS_V110_enIN_")));
                foreach(var name in voices){
                    bool local=name.StartsWith("MSTTS_");
                    if(!local) speech.SelectVoice(name);
                    for(int i=0;i<cases.GetLength(0);i++){
                        var phrase="Hey Jarvis "+cases[i,0];
                        rejected=null;
                        var raw=local?LocalVoice(rec,name,phrase):Say(rec,speech,phrase);
                        var result=raw??rejected;
                        var l=new Listener();
                        string extra=null;
                        if(SpeechCheck.Needed(result,false,raw==null)){
                            extra=SpeechCheck.Decode(result,CancellationToken.None);
                            var fixedText=SpeechCheck.Resolve(result.Text,extra,false,raw==null,result.Confidence);
                            if(fixedText!=null) l.Hear(fixedText,1,100);
                        } else if(raw!=null) l.Hear(raw.Text,raw.Confidence,100);
                        var command=l.Poll(2300,false);
                        if(command!=null && command.Verb==cases[i,1] && command.Argument.ToLowerInvariant().Replace("ten minutes","10 minutes").Replace("you tube","youtube").Replace("whats app","whatsapp")==cases[i,2])
                            Expect(true,name+" understood "+phrase);
                        else {failed++;Console.WriteLine("MISS "+phrase+" / "+(result==null?"no input":result.Text+" "+result.Confidence)+" / "+extra+" / "+(command==null?"no action":command.Verb+" "+command.Argument));}
                    }
                }
                Expect(failed==0,"all conversational speech fixtures");
            }
        }
        static void Recognition()
        {
            using(var rec=Command.CreateRecognizer())
            using(var speech=new SpeechSynthesizer()){
                if(speech.GetInstalledVoices().Any(v=>v.VoiceInfo.Name=="Microsoft David Desktop")) speech.SelectVoice("Microsoft David Desktop");
                string[,] phrases={{"Hey Jarvis","wake",""},{"Hey Jarvis open notepad","open","notepad"},
                    {"Hey Jarvis open calculator","open","calculator"},{"Hey Jarvis scroll down","down",""},
                    {"Hey Jarvis type hello world","type","hello world"},{"Hey Jarvis show numbers","numbers",""},
                    {"click number three","number","3"},{"Hey Jarvis next song","next",""},
                    {"Hey Jarvis what time is it","time",""},{"Hey Jarvis open notepad and type hello world","newNote","hello world"}};
                for(int i=0;i<phrases.GetLength(0);i++) {
                    var phrase=phrases[i,0];
                    Command.Waiting(rec,phrase.StartsWith("Hey"));
                    var result=Say(rec,speech,phrase);
                    var l=new Listener();
                    if(!phrase.StartsWith("Hey")) l.Arm(0);
                    if(result!=null) l.Hear(result.Text,result.Confidence,100);
                    var cmd=l.Poll(2000,false);
                    Expect(phrases[i,1]=="wake"?l.Awake:cmd!=null && cmd.Verb==phrases[i,1] && cmd.Argument==phrases[i,2],
                        phrase+" => "+(result==null?"none":result.Text));
                }
                var originalVoice=speech.Voice.Name;
                int missed=0;
                RecognitionResult rejected=null;
                rec.SpeechRecognitionRejected+=(s,e)=>{rejected=e.Result;};
                foreach(var installed in speech.GetInstalledVoices().Where(v=>v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName=="en")) {
                    speech.SelectVoice(installed.VoiceInfo.Name);
                    foreach(int rate in new[]{-2,0,2}) {
                        speech.Rate=rate;
                        rejected=null;
                        var wake=Say(rec,speech,"Hey Jarvis");
                        string detail="wake at speed "+rate+" with "+speech.Voice.Name+" => "+(wake==null?"none":wake.Text+" "+wake.Confidence);
                        if(wake!=null && Listener.WakeOnly(wake.Text) && wake.Confidence>=.40f) Expect(true,detail);
                        else if(wake==null && Listener.CanRetryWake(rejected)) Expect(true,"wake only, fresh command required at speed "+rate+" with "+speech.Voice.Name);
                        else {missed++; Console.WriteLine("MISS "+detail);}
                    }
                    speech.Rate=0;
                    foreach(var ordinary in new[]{"hello there","open notepad","can you hear me","hey everyone","I need a break","the meeting is over"}) {
                        rejected=null;
                        var result=Say(rec,speech,ordinary);
                        var idle=new Listener();
                        if(result!=null) idle.Hear(result.Text,result.Confidence,100);
                        Expect(!idle.Awake && !Listener.CanRetryWake(rejected),"ignored unrelated speech: "+ordinary);
                    }
                }
                Expect(missed==0,"all wake voice samples");
                speech.SelectVoice(originalVoice); speech.Rate=0;
                var paused=new Listener();
                long at=0;
                foreach(var segment in new[]{"Hey Jarvis open","notepad and type hello world"}) {
                    var part=Say(rec,speech,segment);
                    Expect(part!=null && part.Text.Equals(segment,StringComparison.OrdinalIgnoreCase),
                        "paused audio: "+segment+" => "+(part==null?"none":part.Text));
                    paused.Hear(part.Text,part.Confidence,at);
                    if(at==0) Expect(paused.Poll(2600,false)==null,"bare open still listening after 2.6 seconds");
                    Command.Waiting(rec,false);
                    at+=3000;
                }
                var combined=paused.Poll(at,false);
                Expect(combined!=null && combined.Verb=="newNote" && combined.Argument=="hello world","paused spoken command assembled in order");
                paused.Hear("hey jarvis open notepad",.85f,9000);
                var more=Say(rec,speech,"and type hello world");
                if(more==null) {
                    paused.Retry(10000);
                    Expect(paused.Poll(13000,false)==null && paused.Text=="","rejected continuation cannot dispatch a partial command");
                    more=Say(rec,speech,"open notepad and type hello world");
                }
                Expect(more!=null,"follow-up speech or full repeat recognized");
                paused.Hear(more.Text,more.Confidence,14000);
                var retry=paused.Poll(16500,false);
                Expect(retry!=null && retry.Verb=="newNote" && retry.Argument=="hello world","full command after retry");
            }
        }
        static void ProgramTests()
        {
            var apps=InstalledProgram.List();
            Console.WriteLine("Local desktop executable entries: "+apps.Length);
            Expect(apps.Any(a=>a.Exe.EndsWith("notepad.exe",StringComparison.OrdinalIgnoreCase)) &&
                apps.All(a=>InstalledProgram.IsLocalExe(a.Exe)),"Local application catalogue");
            var matches=InstalledProgram.Search(apps,"  CaLcUlAtOr  ");
            Expect(matches.Any(a=>String.Equals(a.Exe,Apps.Resolve("calculator"),StringComparison.OrdinalIgnoreCase)),
                "Calculator search finds Windows Calculator");
            Expect(!InstalledProgram.SingleMatch("",apps.Length) && !InstalledProgram.SingleMatch(" ",1) &&
                !InstalledProgram.SingleMatch("studio",2) && !InstalledProgram.SingleMatch("missing",0) &&
                InstalledProgram.SingleMatch("calculator",1),"Require an explicit choice for empty or ambiguous app searches");
            Expect(!InstalledProgram.IsLocalExe(@"\\remote\test.exe") && !InstalledProgram.IsLocalExe("notepad.exe") &&
                !InstalledProgram.IsLocalExe(@"C:\Windows\notepad.exe -x") && !InstalledProgram.IsLocalExe("https://example.com/x.exe"),
                "Reject URLs, relative executables and command arguments");
            var token=CancellationToken.None;
            var squares=CodeRunner.Run(0,Programming.Clean("for i in range(1, 6):\n    print(i * i)"),"",token);
            Expect(squares.Exit==0 && squares.Text.Replace("\r","")=="1\n4\n9\n16\n25","Reviewed program prints five squares");
            for(int i=0;i<Programming.Languages.Length;i++) {
                string name=Programming.Languages[i];
                string request="write a "+name+" program to print hello world";
                var cmd=Command.Parse(request);
                Expect(cmd.Verb=="code" && Programming.Language(cmd.Argument)==i,"Recognize "+name);
                var code=Programming.Generate(i,request,token);
                var run=CodeRunner.Run(i,code,"",token);
                Console.WriteLine(name+" ["+run.Exit+"] "+run.Text);
                Expect(run.Exit==0 && run.Text=="Hello world",name+" output");
                run=CodeRunner.Run(i,Programming.Example(i,"add two numbers"),"12 30",token);
                Expect(run.Exit==0 && (run.Text=="42" || run.Text=="42.0"),name+" standard input");
            }
            Expect(CodeRunner.Run(0,"print(","",token).Exit!=0,"Syntax errors returned");
            Denied(()=>Programming.Clean("print(1)\u202e"),"Reject invisible direction control");
            Denied(()=>CodeRunner.Run(0,"print(1)",new String('a',4097),token),"Bound standard input");
            bool limited=false;
            try { CodeRunner.Run(0,"print('x' * 35000)","",token); }
            catch(Exception error){limited=error.GetBaseException().Message.ToLowerInvariant().Contains("output");}
            Expect(limited,"Excessive output stops the program");
            bool stopped=false;
            try{CodeRunner.Run(0,"while True: pass","",token,600);}
            catch(TimeoutException){stopped=true;}
            Expect(stopped,"Infinite loop times out");
            using(var cancel=new CancellationTokenSource(400)) {
                stopped=false;
                try{CodeRunner.Run(1,"while(true) {}","",cancel.Token);}
                catch(OperationCanceledException){stopped=true;}
                Expect(stopped,"Cancel interrupts a running program");
            }
        }
        static void Logic()
        {
            foreach(string request in new[]{"write a program to add numbers","create a python program to add two numbers","please develop a Java program for sorting",
                "write and run a c sharp program to print hello world","create a javascript app","run a program","open code studio","write code for a calculator"})
                Expect(Command.Parse(request).Verb=="code","Review code request "+request);
            Expect(Command.Parse("open notepad and write a python program to sort").Verb=="newNote","Literal editor dictation stays text");
            Expect(Command.Parse("type run a program").Verb=="type","Quoted code command stays text");
            Expect(Command.Parse("don't run a program").Verb=="unknown","Negated code request ignored");
            Expect(Command.Parse("run Visual Studio Code").Verb=="programs" && Command.Parse("show installed apps").Verb=="programs","Run app requests use picker");
            Expect(Command.Incomplete("write a Python") && Command.Incomplete("write a python program to"),"Wait for incomplete coding prompts");
            Expect(Programming.Example(0,"calculate a mortgage")==null,"Custom requests go to model");
            Expect(Programming.Extract("Here you go:\n\x60\x60\x60python\nprint(2)\n\x60\x60\x60")=="print(2)","Extract fenced answer");
            Expect(CompactBar.Position(new Rectangle(-1920,0,1920,1040),new Size(380,50),0)==new Point(-1150,6),"top center on a left-hand monitor");
            Expect(CompactBar.Position(new Rectangle(0,40,1280,720),new Size(304,40),0)==new Point(488,46),"top center below a top taskbar");
            Expect(CompactBar.OnStop(new Point(284,20),new Size(304,40)) &&
                !CompactBar.OnStop(new Point(265,3),new Size(304,40)) &&
                !CompactBar.OnStop(new Point(300,20),new Size(304,40)),"only the visible stop circle is interactive");
            var l=new Listener();
            l.Hear("hey jarvis open youtube",.92f,0);
            Expect(l.CanIgnoreNoise(null,null),"unrecognized noise leaves a complete launch intact");
            Expect(l.CanIgnoreNoise(null,"*click*") && l.CanIgnoreNoise(null,"(background noise)"),"isolated noise labels preserve the parsed app");
            Expect(!l.CanIgnoreNoise(null,"*click* cancel") && !l.CanIgnoreNoise(null,"*stop*"),"never treat spoken words as sound labels");
            Expect(!l.CanIgnoreNoise("cancel",null) && !l.CanIgnoreNoise(null,"stop"),"a cancellation is not noise");
            Expect(!l.CanIgnoreNoise("open google",null) && !l.CanIgnoreNoise(null,"instead"),"a correction is not noise");
            l.Hear("hey jarvis open",.92f,20);
            Expect(!l.CanIgnoreNoise(null,null),"a partial request is never treated as settled");
            l.Hear("hey jarvis type yes",.92f,40);
            Expect(!l.CanIgnoreNoise(null,null),"noise recovery never authorizes typing");
            l.Reset();
            l.Hear("hey jervis",.48f,0);
            Expect(l.Awake && !l.TakeGreeting(300,false) && l.TakeGreeting(600,false) && !l.TakeGreeting(900,false),"one acknowledgment per isolated wake");
            l.Hear("what time is it",.85f,2200);
            Expect(l.Poll(3800,false).Verb=="time","standalone wake accepts the next command");
            l.Hear("hey jarvis open calculator",.45f,0);
            Expect(l.Awake && l.Text=="" && l.Poll(2000,false)==null,"uncertain wake never runs its attached action");
            l.Reset();
            l.Hear("hey jarvis",.90f,0);
            Expect(!l.TakeGreeting(700,true),"no interruption during ongoing speech");
            l.Hear("open notepad",.90f,1100);
            Expect(!l.TakeGreeting(1650,false) && l.Poll(2500,false).Verb=="open","combined command skips spoken prompt");
            Expect(Command.Parse("why is the sky blue").Verb=="ask","ordinary question uses local AI");
            l.Reset();
            l.Hear("open calculator",.95f,0);
            Expect(!l.Awake,"ordinary conversation ignored");
            l.Hear("hey jarvis click home",.18f,50);
            Expect(!l.Awake,"weak wake rejected");
            l.Hear("Hey, Jarvis!",.86f,100);
            Expect(l.Awake && l.Poll(3000,false)==null,"wake then pause");
            l.Hear("open",.9f,3200);
            Expect(l.Poll(6000,false)==null,"do not act on bare open");
            l.Hear("notepad and type",.8f,6200);
            Expect(l.Poll(8700,false)==null,"wait for dictated text");
            l.Hear("Hello",.75f,8900);
            Expect(l.Poll(10200,true)==null,"wait for ongoing speech");
            l.Hear("world",.85f,10400);
            var cmd=l.Poll(12000,false);
            Expect(cmd!=null && cmd.Verb=="newNote" && cmd.Argument=="Hello world","whole paused command");
            Expect(!l.Awake && l.Poll(15000,false)==null,"no duplicate execution");
            l.Hear("Hey Jarvis type",.8f,15500);
            Expect(l.Poll(25000,false).Verb=="timeout","incomplete command expires");
            Expect(Apps.Resolve("arbitrary-file.exe")==null && Apps.Resolve("unlisted --option")==null && Apps.Resolve("file:///secret")==null,"no arbitrary shell or URL");
            Expect(Apps.Resolve("you tube")=="https://www.youtube.com/","YouTube alias");
            foreach(string phrase in new[]{"open Word and write","open Microsoft Word and type","please open word, then write","start Word and then type"}) {
                var doc=Command.Parse(phrase+" Hello there");
                Expect(doc.Verb=="newWord" && doc.Argument=="Hello there" && Command.Incomplete(phrase),phrase+" waits for the full text");
            }
            Expect(Command.Parse("open Microsoft Word").Argument=="word","Word launch without dictation");
            Expect(Command.Parse("open Notepad and write Good evening").Verb=="newNote","Notepad write alias");
            var packagedNote=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                @"WindowsApps\Microsoft.WindowsNotepad_11.2609.11.0_x64__8wekyb3d8bbwe\Notepad\Notepad.exe");
            Expect(Apps.IsWindowsNotepad(packagedNote),"Recognize Windows 11 Notepad redirection");
            Expect(!Apps.IsWindowsNotepad(packagedNote.Replace("8wekyb3d8bbwe","other")) &&
                !Apps.IsWindowsNotepad(packagedNote+".other") && !Apps.IsWindowsNotepad("notepad.exe"),
                "Reject unknown redirected editors");
            Expect(Command.Parse("type open word and write hello").Verb=="type","a dictated command stays text");
            Expect(Command.Parse("don't open Word and type hello").Verb!="newWord","negative draft request");
            Expect(SpeechCheck.Resolve("hey jarvis open word and write hello","Hey Jarvis, open notepad and write hello",false,false,.83f)==null,"reject conflicting draft apps");
            Expect(SpeechCheck.Resolve("hey jarvis open word and write hello","Don't open Word and write hello",false,false,.8f)==null,"reject negated draft");
            Expect(SpeechCheck.Resolve("hey jarvis open word and write hello","Hey Jarvis, open Word and write hello",false,true,.2f)==null,"weak rejected draft requires a repeat");
            Expect(SpeechCheck.Resolve("hey jarvis open notepad and type some words","Open Notepad and type Sunday lunch.",false,false,.8f)=="hey jarvis Open Notepad and type Sunday lunch","an independently verified target lets the second engine refine text");
            Expect(!Assistant.IsExpectedSample("open Word and write hello world",new Command("newWord","different words")),"sample never writes unexpected text");
            Expect(!Assistant.IsExpectedSample("open Word and write hello world",new Command("newNote","hello world")),"sample never writes in another app");
            var writing=new Listener();
            writing.Hear("hey jarvis open Word and write",.95f,0);
            Expect(writing.Poll(3100,false)==null,"Word waits for text after a pause");
            writing.Hear("Good morning",.85f,3250);
            var draft=writing.Poll(5100,false);
            Expect(draft.Verb=="newWord" && draft.Argument=="Good morning","Word preserves follow-up dictation");
            foreach(string phrase in new[]{"play any song in you tube","play a song on YouTube","please play any song","open YouTube and play a song","play some music on youtube"}) {
                var song=Command.Parse(phrase);
                Expect(song.Verb=="song" && Apps.Destination(song).StartsWith("https://www.youtube.com/watch?v="),phrase+" opens a video directly");
            }
            var tracks=Enumerable.Range(0,4).Select(i=>Apps.NextSongUrl()).ToArray();
            Expect(tracks.Distinct().Count()==4 && tracks.All(t=>t.EndsWith("&autoplay=1")),"different songs in one rotation");
            foreach(string phrase in new[]{"open spotify","open spot ify","please launch spot i fy","Open Spotify web player."})
                Expect(Apps.Destination(Command.Parse(phrase))=="https://open.spotify.com/","Spotify "+phrase);
            Expect(Command.Parse("play music").Verb=="play" && Command.Parse("play the next song").Verb=="next","media controls still use Windows");
            Expect(Command.Parse("type open spot ify").Argument=="open spot ify" && Command.Parse("search youtube for play any song").Verb=="youtube","preserve dictation and search");
            Expect(Command.Parse("play Never Enough on youtube").Verb!="song","do not substitute an unrelated track");
            Expect(Command.Parse("don't play any song").Verb!="song","negative playback request");
            Expect(!SpeechCheck.PossibleRequest("") && !SpeechCheck.PossibleRequest("ambient sound") &&
                SpeechCheck.PossibleRequest("hey jarvis what time is it") && SpeechCheck.PossibleRequest("open file explorer") &&
                SpeechCheck.PossibleRequest("play any song in youtube"),"skip only unrelated sounds with no wake cue");
            foreach(var phrase in new[]{"open YouTube","open Spotify","play any song in YouTube","open File Explorer"}) {
                Expect(Assistant.IsExpectedSample(phrase,Command.Parse(phrase)) &&
                    !Assistant.IsExpectedSample(phrase,Command.Parse("open gmail")) &&
                    !Assistant.IsExpectedSample(phrase,Command.Parse("stop listening")) &&
                    !Assistant.IsExpectedSample(phrase,Command.Parse(phrase=="open Spotify"?"open YouTube":"open Spotify")),
                    "sample accepts only the requested action "+phrase);
            }
            Expect(SpeechCheck.RegionalRecovery("spotify-candidate","","hey jarvis open spotify",true,0,1)=="hey jarvis open spotify","independent exact Spotify match with soft wake");
            Expect(SpeechCheck.RegionalRecovery("song-candidate","","play any song on youtube",true,0,1)==null,"streaming marker alone cannot start playback");
            Expect(SpeechCheck.RegionalRecovery("spotify-candidate","hey jarvis who this forty five","Hey Jarvis opens Spotify.",true,.59f,865)=="hey jarvis open spotify","Spotify word boundary with independent confirmation");
            Expect(SpeechCheck.RegionalRecovery("spotify-candidate","hey jarvis open youtube","Hey Jarvis opens Spotify.",true,.59f,865)==null,"word boundary repair cannot redirect YouTube");
            Expect(SpeechCheck.RegionalRecovery("spotify-candidate","hey jarvis who opens Spotify","Hey Jarvis opens Spotify.",false,.9f,865)==null,"a question cannot trigger Spotify");
            Expect(SpeechCheck.RegionalRecovery("spotify-candidate","hey jarvis do not open spotify","Hey Jarvis opens Spotify.",true,.59f,865)==null,"a negative request cannot trigger Spotify");
            Expect(SpeechCheck.AcousticRecovery(980,"","do not play any song on youtube")=="hey jarvis","never guess a song after a negative request");
            Expect(SpeechCheck.AcousticRecovery(994,"hey jar vis when via De silva","Open file explorer.",true,.45f)=="hey jarvis open file explorer","recover Explorer after a strong wake and a rejected guess");
            Expect(SpeechCheck.AcousticRecovery(994,"hey jar vis when via De silva","Open file explorer.",false,.45f)=="hey jarvis","respect a recognized question");
            Expect(SpeechCheck.AcousticRecovery(994,"hey jarvis when do I open files","Open File Explorer.",true,.45f)=="hey jarvis","respect a question about opening files");
            Expect(SpeechCheck.AcousticRecovery(994,"hey jarvis when via De silva","Open settings.",true,.45f)=="hey jarvis","Explorer recovery does not broaden to other apps");
            Expect(SpeechCheck.AcousticRecovery(980,"","play any song in YouTube")=="hey jarvis play any song on youtube","song after confirmed wake");
            Expect(SpeechCheck.AcousticRecovery(0,"","play any song in YouTube")==null,"no implicit wake for a song");
            Expect(SpeechCheck.Recover("Open Spotify.",true)=="open spotify" && SpeechCheck.Recover("Play any song in YouTube.",true)=="play any song on youtube","music requests after a separate wake");
            Expect(Command.Incomplete("open spot") && Command.Incomplete("play any") && Command.Incomplete("play any song in"),"wait for the full music command");
            l.Arm(0);l.Retry(4400);l.Retry(7800);
            Expect(l.Poll(9000,false).Verb=="timeout" && !l.Awake,"repeated noise does not indefinitely suspend wake detection");
            Expect(SpeechCheck.RegionalRecovery("spotify-candidate","hey jarvis open slide off","hey jarvis open spot a bot",false,.63f,950)=="hey jarvis open spotify","two wake recognitions with a strong sound and an independent Spotify match");
            Expect(SpeechCheck.RegionalRecovery("spotify-candidate","","open spot a bot",false,.63f,950)==null,"no substitution from a lone partial Spotify guess");
            Expect(SpeechCheck.RegionalRecovery("song-candidate","","hey jarvis do not play any song on youtube",true,0,950)==null,"negative request overrides music guess");
            Expect(SpeechCheck.RegionalRecovery("song-candidate","","hey john play any song on youtube",true,0,950)==null,"wrong assistant name cannot start music");
            Expect(SpeechCheck.RegionalRecovery("song-candidate","","play any song on youtube",true,0,5)==null,"weak wake score cannot confirm speculative playback");
            Expect(SpeechCheck.RegionalRecovery("song-candidate","","hey jarvis play any song on youtube",true,0,5)=="hey jarvis play any song on youtube","two recognizers heard the exact wake and music command");
            Expect(SpeechCheck.RegionalRecovery("song-candidate","hey jarvis who wrote this","hey jarvis play any song in youtube",false,.8f,930)==null,"a recognized question is never replaced by music");
            Expect(SpeechCheck.RegionalRecovery("song-candidate","hey jarvis who someone to","hey jarvis play any song in youtube",true,.41f,705)=="hey jarvis play any song on youtube","a rejected question cannot veto a confirmed song request");
            Expect(Apps.SearchUrl("search","a & b")=="https://www.google.com/search?q=a%20%26%20b","escaped query");
            Expect(!Input.ValidText("hello\r\n") && !Input.ValidText(new string('a',501)),"no Enter or oversized typing");
            Expect(!Target.AllowedApp("WindowsTerminal") && !Target.AllowedApp("powershell"),"terminal guards");
            Expect(Choice.Restricted("Send") && Choice.Restricted("Delete account") && !Choice.Restricted("Home"),"action guard");
            Expect(Target.Sensitive("Enter password") && Target.Sensitive("verification code"),"sensitive fields");
            Expect(ScreenAgent.Arguments("notepad","show the menu")=="--mode guide --seconds 280 --private notepad --text \"show the menu\"","private Screen guide contract");
            Denied(()=>ScreenAgent.Arguments("notepad","x\" --mode background"),"JARVIS argument guard");
            Expect(Command.Parse("describe my screen").Verb=="guide" && Command.Parse("what is on my screen").Verb=="guide","guide request stays read only");
            Expect(Command.Parse("preview click home").Verb=="preview" && ScreenAgent.Arguments("notepad","click home","dry-run").StartsWith("--mode dry-run "),"preview cannot act");
            Expect(Command.Parse("do this click home").Verb=="task" && ScreenAgent.Arguments("notepad","click home","background").Contains("--private notepad "),"action scoped to selected app");
            Denied(()=>ScreenAgent.Arguments("notepad","send payment","background"),"sensitive task refused");
            Denied(()=>ScreenAgent.Arguments("notepad","click home","other"),"unknown mode refused");
        }
        static void Fixture()
        {
            using(var f=new Form{Text="JARVIS isolated test",ClientSize=new Size(370,164),TopMost=false}) {
                var edit=new TextBox{Name="draft",AccessibleName="Draft",Bounds=new Rectangle(16,15,325,28),TabIndex=0};
                var secret=new TextBox{Name="secret",AccessibleName="Credential",UseSystemPasswordChar=true,Bounds=new Rectangle(16,50,325,28),TabIndex=1};
                var home=new Button{Text="Home",Bounds=new Rectangle(15,95,90,37)};
                var erase=new Button{Text="Delete",Bounds=new Rectangle(125,95,90,37)};
                var change=new Button{Text="Switch",Bounds=new Rectangle(235,95,90,37)};
                f.Controls.AddRange(new Control[]{edit,secret,home,erase,change});
                home.Click+=(s,e)=>{edit.Focus();edit.SelectAll();f.Text="JARVIS fixture selected";};
                change.Click+=(s,e)=>{secret.Focus();home.Text="Renamed";};
                f.Shown+=(s,e)=>{f.Activate();edit.Focus();};
                var timer=new System.Windows.Forms.Timer{Interval=480000};timer.Tick+=(s,e)=>f.Close();timer.Start();
                Application.Run(f);
            }
        }
        static void BackgroundSound()
        {
            var input=new SpeechFrames();
            int delivered=0;
            // A test signal followed by a varying noise floor and short clicks.
            // No 1.28-second interval is completely silent.
            for(int i=0;i<160;i++) {
                bool voice=i>=12 && i<47;
                int amplitude=voice?180+(i%5)*220:i<12?3:i%12==0?130:i%2==0?27:15;
                var block=new short[SpeechFrames.Samples];
                for(int j=0;j<block.Length;j++) block[j]=(short)((j%32<16?1:-1)*amplitude);
                if(input.Push(block)!=null) delivered++;
            }
            Expect(delivered==1 && !input.InSpeech,"finish a command despite room noise and isolated clicks");
        }
        static void SessionTests()
        {
            BackgroundSound();
            using(var ui=new Assistant(false)) {
                ui.ShowInTaskbar=false; ui.StartPosition=FormStartPosition.Manual; ui.Location=new Point(-12000,-12000);
                ui.Show();ui.Hide();Application.DoEvents();
                ui.CheckMicSession();
                ui.Close();
            }
        }
        static void UI()
        {
            using(var f=new Assistant(false)) {
                f.ShowInTaskbar=false; f.StartPosition=FormStartPosition.Manual; f.Location=new Point(-12000,-12000);
                f.Show();
                Application.DoEvents();
                using(var image=new Bitmap(f.Width,f.Height)) {
                    f.DrawToBitmap(image,new Rectangle(0,0,image.Width,image.Height));
                    image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"window.png"));
                }
                Expect(f.Controls.Count>=9 && f.Controls.OfType<Button>().Any(b=>b.Text=="Enable Hey Jarvis"),"Windows UI starts with mic disabled");
                f.Hide();
                f.CheckConversation();
                Expect(true,"wake, answer, then wake again in the same session");
                f.Close();
            }
        }
        static string Audio(Assistant app,int pid,string phrase,string expected,MemoryStream output=null)
        {
            using(var speech=new SpeechSynthesizer())
            using(var wave=new MemoryStream()) {
                speech.SetOutputToWaveStream(wave);
                if(phrase.Contains(" ... ")) {
                    var parts=phrase.Split(new[]{" ... "},StringSplitOptions.None);
                    var prompt=new PromptBuilder();
                    prompt.AppendText(parts[0]);
                    prompt.AppendBreak(TimeSpan.FromSeconds(2.2));
                    prompt.AppendText(parts[1]);
                    speech.Speak(prompt);
                } else speech.Speak(phrase);
                speech.SetOutputToNull();
                wave.Position=0;
                string result=app.RunWave(wave,output,expected,pid);
                Expect(true,"end to end: "+phrase);
                return result;
            }
        }
        static Target WaitForSample(Process sample)
        {
            bool requested=false;
            for(int i=0;i<120;i++){
                Application.DoEvents();
                if(sample.HasExited) throw new Exception("The sample exited with status "+sample.ExitCode);
                var target=Target.Capture();
                if(target!=null && target.Pid==sample.Id) return target;
                sample.Refresh();
                if(!requested && i>8 && sample.MainWindowHandle!=IntPtr.Zero) {
                    requested=true;
                    Console.WriteLine("Requested focus for test window: "+RestoreSample(sample.MainWindowHandle));
                }
                Thread.Sleep(100);
            }
            throw new Exception("The isolated sample could not take focus. No commands were sent. Visible handle: "+(sample.MainWindowHandle!=IntPtr.Zero));
        }
        static void Desktop(Assistant app)
        {
            using(var fixture=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"fixture"){UseShellExecute=false})) {
                try {
                    Target t=WaitForSample(fixture);
                    Expect(t!=null && t.Pid==fixture.Id,"separate test window in front");
                    Thread.Sleep(250);
                    var choices=Choice.Find(t);
                    var fallback=ScreenAgent.DescribeControls(t,CancellationToken.None);
                    Expect(fallback.Contains("Home") && !fallback.Contains("Delete") && !fallback.Contains("Credential"),"partial guide lists only available controls");
                    Expect(choices.Any(c=>c.Matches("Home")) && !choices.Any(c=>c.Matches("Delete")),"discover controls and skip restricted actions");
                    var home=choices.Single(c=>c.Matches("Home"));
                    var change=choices.Single(c=>c.Matches("Switch"));
                    using(var bar=new CompactBar(()=>{},()=>{},v=>(int)(v*1.25))) {
                        bar.UpdateView("Say “Hey Jarvis”",25,false);
                        Application.DoEvents();
                        var work=Screen.FromHandle(t.Handle).WorkingArea;
                        Expect(bar.Visible && bar.TopMost && bar.Location==CompactBar.Position(work,bar.Size,0),"top bar visible on the active screen");
                        Expect(t.Same(Target.Capture()),"top bar does not take focus");
                        using(var image=new Bitmap(bar.Width,bar.Height)) {
                            bar.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                            image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bar.png"));
                        }
                    }
                    using(var greeting=new MemoryStream()){
                        Audio(app,fixture.Id,"Hey Jarvis","I’m listening",greeting);
                        Expect(greeting.Length>5000,"wake-only greeting produced audio");
                    }
                    using(var hello=new MemoryStream()){
                        Audio(app,fixture.Id,"Hey Jarvis can you hear me","I’m here",hello);
                        Expect(hello.Length>5000,"voice check produced audio");
                    }
                    Audio(app,fixture.Id,"Hey Jarvis ... type hello world","Draft typed");
                    Input.Type(t," 123",CancellationToken.None);
                    Thread.Sleep(150);
                    Audio(app,fixture.Id,"Hey Jarvis show numbers","Choose a number");
                    Audio(app,fixture.Id,"Hey Jarvis click number one","Done");
                    Expect(t.Read()=="hello world 123","non-activating numbered overlay targeted the visible control");
                    Audio(app,fixture.Id,"Hey Jarvis click home","Done");
                    Thread.Sleep(220);
                    Expect(t.Read()=="hello world 123","write unsent text, click and read exact selection");
                    using(var output=new MemoryStream()) {
                        Audio(app,fixture.Id,"Hey Jarvis read selected text","Reading selection",output);
                        Expect(output.Length>5000,"speech created for selected text");
                    }
                    Denied(()=>Input.Type(t,"Overwrite",CancellationToken.None),"preserve selected text");
                    change.Invoke(t);
                    Thread.Sleep(220);
                    Denied(()=>Input.Type(t,"No",CancellationToken.None),"password field refused");
                    Denied(()=>home.Invoke(t),"stale control refused");
                    using(var second=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"fixture"){UseShellExecute=false})){
                        try {
                            var other=WaitForSample(second);
                            Expect(!t.Same(other),"second application window in front");
                            Audio(app,second.Id,"Hey Jarvis type hello world","Draft typed");
                            Choice.Find(other,"Home").Single().Invoke(other);
                            Thread.Sleep(200);
                            Expect(other.Read()=="hello world","new voice command applies to the new window");
                            Denied(()=>t.Check(),"the old window is no longer a target");
                        } finally { if(!second.HasExited) second.CloseMainWindow(); }
                    }
                    app.Activate();
                    Application.DoEvents();
                    Denied(()=>t.Check(),"foreground changed while the original window is still open");
                    fixture.CloseMainWindow(); fixture.WaitForExit(2200);
                    Denied(()=>t.Check(),"closed window refused");
                } finally { if(!fixture.HasExited) fixture.CloseMainWindow(); }
            }
        }
        static void AiChecks(string[] args)
        {
            Expect(LocalAi.Present,"JARVIS, local server and model files found");
            using(var ui=new Assistant(false)) {
            ui.ShowInTaskbar=false;ui.Location=new Point(-12000,-12000);ui.StartPosition=FormStartPosition.Manual;
            ui.Show();ui.Hide();Application.DoEvents();
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"JarvisSample.exe");
            Expect(Process.GetProcessesByName("JarvisSample").Length==0,"sample is isolated");
            using(var sample=Process.Start(new ProcessStartInfo(path,"fixture"){UseShellExecute=false})) {
                try {
                    Target t=WaitForSample(sample);
                    Expect(t!=null && t.Pid==sample.Id && t.App=="jarvissample","only the test window selected");
                    if(!args.Contains("--screen")) using(var wave=new MemoryStream()){
                        string answer=Audio(ui,sample.Id,"Hey Jarvis ask what is seven plus five","Local AI",wave);
                        Expect((answer.Contains("12")||answer.ToLowerInvariant().Contains("twelve")) && wave.Length>5000,"spoken local model response: "+answer);
                    }
                    Expect(t.Same(WaitForSample(sample)),"screen test starts with the same sample");
                    using(var timer=new System.Windows.Forms.Timer{Interval=150}) {
                        int reviews=0;
                        timer.Tick+=(s,e)=>{
                            var form=Application.OpenForms["GuideReview"];
                            if(form==null || !form.Visible || !Object.Equals(form.Tag,sample.Id) || sample.HasExited) return;
                            Console.WriteLine("Fixture prompt: "+form.Controls["Question"].Text);
                            if(form.AcceptButton!=form.CancelButton) throw new Exception("Review must default to cancel");
                            reviews++;
                            ((Button)form.Controls[reviews==1?"Cancel":"AllowOnce"]).PerformClick();
                        };
                        timer.Start();
                        bool preview=args.Contains("--preview"),task=args.Contains("--task");
                        string question=preview?"Hey Jarvis preview click the home button":task?"Hey Jarvis do this click the home button":"Hey Jarvis guide me what is the name of the first button";
                        Audio(ui,sample.Id,question,"Cancelled");
                        Expect(reviews==1 && !Process.GetProcessesByName("freefall-windows").Any(),"cancel before screen capture");
                        if(!t.Same(Target.Capture())) {
                            Console.WriteLine("Refocusing isolated sample after Cancel");
                            RestoreSample(sample.MainWindowHandle);
                            Thread.Sleep(300);
                        }
                        var watch=Stopwatch.StartNew();
                        using(var wave=new MemoryStream()){
                            var result=Audio(ui,sample.Id,question,preview?"Preview":task?"Task result":"Screen guide",wave);
                            Expect(reviews==2,"one confirmation per request");
                            sample.Refresh();
                            if(task || preview) {
                                Console.WriteLine("Task reply: "+result);
                                Expect(sample.MainWindowTitle==(task?"JARVIS fixture selected":"JARVIS isolated test"),"checked actual Home button state");
                            } else Expect(!result.StartsWith("I couldn’t get") && result.ToLowerInvariant().Contains("home"),"JARVIS answer in "+watch.Elapsed.TotalSeconds.ToString("F1")+" seconds: "+result);
                            Expect(wave.Length>5000,"spoken guide produced "+wave.Length+" bytes of audio");
                        }
                        timer.Stop();
                    }
                } finally {if(!sample.HasExited) sample.CloseMainWindow();}
            }
            ui.Close();
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetForegroundWindow")]
        static extern bool RestoreSample(IntPtr handle);
        [STAThread]
        public static int Main(string[] args)
        {
            try {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if(args.Contains("fixture")) { Fixture();return 0; }
                if(args.Contains("--ai")) { AiChecks(args);return 0; }
                if(args.Contains("--programs")) { ProgramTests();return 0; }
                if(args.Contains("--coding")) { CodingSpeech();return 0; }
                if(args.Contains("--generate")) {
                    Console.WriteLine(Programming.Generate(0,"Write a Python program to print the squares of the numbers 1 to 5 using a for loop",CancellationToken.None));
                    return 0;
                }
                if(args.Contains("--speech")) { NaturalSpeech();return 0; }
                if(args.Contains("--quiet")) { QuietSpeech();return 0; }
                if(args.Contains("--pauses")) { PausedSpeech();return 0; }
                if(args.Contains("--session")) { SessionTests();return 0; }
                if(args.Contains("--acoustic")) { AcousticTests();return 0; }
                if(args.Contains("--regional")) { RegionalTests();return 0; }
                if(args.Contains("--youtube")) { YouTubeSpeech();return 0; }
                if(args.Contains("--trailing-noise")) { YouTubeSpeech(true);return 0; }
                if(args.Contains("--room")) { RoomSpeech();return 0; }
                if(args.Contains("--stream")) { StreamSpeech();return 0; }
                if(args.Contains("--explorer")) { StreamSpeech(true);return 0; }
                if(args.Contains("--writing")) { WritingSpeech();return 0; }
                if(args.Contains("--music-stream")) { MusicSpeech(true,true);return 0; }
                if(args.Contains("--music") || args.Contains("--music-room")) { MusicSpeech(args.Contains("--music-room"));return 0; }
                if(!args.Contains("--desktop-only")) { Logic(); SessionTests(); UI(); Recognition(); NaturalSpeech(); }
                if(!args.Contains("--no-desktop")) using(var ui=new Assistant(false)) {
                    ui.ShowInTaskbar=false;ui.Location=new Point(-12000,-12000);ui.StartPosition=FormStartPosition.Manual;
                    ui.Show(); Application.DoEvents();
                    Desktop(ui);
                    ui.Close();
                }
                Console.WriteLine("{0} checks passed.",passed);
                return 0;
            } catch(Exception e){ Console.Error.WriteLine(e); return 1; }
        }
    }
}
