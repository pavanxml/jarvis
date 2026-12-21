using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Jarvis
{
    // Recheck a bounded segment from the current recognizer. No extra mic,
    // temp files, online request, user text in command-line arguments or logs.
    internal static class SpeechCheck
    {
        static readonly string Root=Path.Combine(LocalAi.Root,"Speech");
        static readonly string Exe=Path.Combine(Root,@"Release\whisper-cli.exe");
        internal static readonly string Detector=Path.Combine(LocalAi.Root,@"Wake\JarvisWake.exe");
        internal static readonly string Regional=Path.Combine(Root,@"India\JarvisIndia.exe");
        internal static bool HasDetector {get{return File.Exists(Detector);}}
        internal static bool PossibleRequest(string text)
        {
            if(String.IsNullOrWhiteSpace(text))return false;
            if(Listener.HasWake(text))return true;
            var request=Command.Parse(text);
            return request.Verb=="song" || (request.Verb=="open" && Command.Apps.Contains(request.Argument));
        }
        static bool NegatesLaunch(string text)
        {
            return !String.IsNullOrEmpty(text) &&
                Regex.IsMatch(text,@"\b(?:do not|don['’]?t|never|cancel|stop|not)\b.*\b(?:open|launch|start|play)\b",RegexOptions.IgnoreCase);
        }
        static string CheckAudio(string exe,byte[] pcm,int length,CancellationToken token)
        {
            try {
                token.ThrowIfCancellationRequested();
                var info=new ProcessStartInfo(exe) {
                    WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,
                    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
                };
                LocalAi.CleanEnvironment(info);
                using(var proc=Process.Start(info))
                using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)) {
                    // The regional model starts alongside the main speech
                    // decoder. Allow a cold load within the same time budget.
                    limit.CancelAfter(exe==Regional?6000:3500);
                    using(limit.Token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch{}})) {
                        proc.BeginErrorReadLine();
                        var read=proc.StandardOutput.ReadToEndAsync();
                        using(var input=proc.StandardInput.BaseStream)
                            input.Write(pcm,0,length);
                        proc.WaitForExit();
                        if(proc.ExitCode==0 && !limit.IsCancellationRequested)return read.Result.Trim();
                    }
                }
            } catch(Exception) { /* Optional helper. Keep Windows speech available. */ }
            return "";
        }
        internal static int WakeScore(byte[] pcm,CancellationToken token)
        {
            if(!HasDetector || pcm==null || pcm.Length<3200) return 0;
            var fields=CheckAudio(Detector,pcm,Math.Min(pcm.Length,32000*6),token).Split(' ');
            int score,end;
            if(fields.Length==2 && int.TryParse(fields[0],out score) && int.TryParse(fields[1],out end)
                && end>=400 && end<=3200 && score>=0 && score<=1000) return score;
            return 0;
        }
        internal static string RegionalCheck(byte[] pcm,CancellationToken token)
        {
            if(pcm==null || pcm.Length>32000*8 || !File.Exists(Regional))return "";
            return CheckAudio(Regional,pcm,pcm.Length,token);
        }
        internal static bool MusicCandidate(string decision)
        {
            return decision=="song-candidate" || decision=="spotify-candidate";
        }
        static string ConfirmMusic(string decision,string first,string second,bool rejected,float confidence,int score)
        {
            if(String.IsNullOrWhiteSpace(second) || NegatesLaunch(first) || NegatesLaunch(second))return null;
            // An exact matching wake and request in two independent
            // recognizers can recover a soft voice. Partial matches cannot.
            if(score<500 && !Listener.HasWake(second))return null;
            bool song=decision=="song-candidate";
            var primary=Command.Parse(Listener.StripWake(first??""));
            // In continuous speech "open Spotify" can be transcribed as
            // "opens Spotify". Require the regional Spotify match, both
            // wake transcripts and strong acoustic evidence for this repair.
            if(!song && score>=800 && Listener.HasWake(first) && Listener.HasWake(second) &&
                (primary.Verb=="unknown" || (rejected && primary.Verb=="ask") ||
                    (primary.Verb=="open" && primary.Argument=="spotify")) &&
                Regex.IsMatch(Listener.StripWake(second),@"^opens spotify[.!]?$",RegexOptions.IgnoreCase))
                return "hey jarvis open spotify";
            // The open dictation grammar can return a rejected question.
            // Defer only when both engines heard the wake, the acoustic
            // detector fired and the regional model agrees on the action.
            bool weakQuestion=rejected && confidence<.57f && primary.Verb=="ask" && score>=600 &&
                Listener.HasWake(first) && Listener.HasWake(second);
            if(!rejected || confidence>=.4f) {
                if(primary.Verb=="open" && Command.Apps.Contains(primary.Argument) && (song || primary.Argument!="spotify"))return null;
                if(!weakQuestion && primary.Verb!="open" && primary.Verb!="unknown" && !(song && (primary.Verb=="song" || primary.Verb=="play")))return null;
            }
            // Only compare whole phrases. Never reinterpret fragments of
            // dictation, a requested artist or a different app as a match.
            string text=second.Trim().TrimEnd('.','!','?');
            bool wake=Listener.HasWake(text);
            text=Listener.StripWake(text);
            var near=Regex.Match(text,@"^hey[ ,]+(?:job is|jobist|jargus|jarves|jar vice)[ ,.!?-]+",RegexOptions.IgnoreCase);
            if(!wake && !near.Success && score<800)return null;
            if(near.Success)text=text.Substring(near.Length);
            var cmd=Command.Parse(text);
            if(song)return cmd.Verb=="song"?"hey jarvis play any song on youtube":null;
            if(cmd.Verb=="open" && (cmd.Argument=="spotify" ||
                (score>=900 && wake && Listener.HasWake(first) && Regex.IsMatch(cmd.Argument,@"^spot (?:a bot|of us|a fly)$"))))
                return "hey jarvis open spotify";
            return null;
        }
        internal static string RegionalRecovery(string decision,string first,string second,bool rejected,float confidence,int score)
        {
            if(MusicCandidate(decision))return ConfirmMusic(decision,first,second,rejected,confidence,score);
            if(decision!="youtube" && decision!="possible" && decision!="wake")return null;
            if(NegatesLaunch(first) || NegatesLaunch(second))return null;
            if(decision=="wake")return "hey jarvis";
            foreach(var phrase in new[]{rejected && confidence<.4f?"":first,second}) {
                if(String.IsNullOrWhiteSpace(phrase))continue;
                var cmd=Command.Parse(Listener.StripWake(phrase));
                if(cmd.Verb=="open") {
                    if(Regex.IsMatch(cmd.Argument,@"\b(?:and|then|type|write|instead)\b"))return null;
                    if(Command.Apps.Contains(cmd.Argument) && Apps.Resolve(cmd.Argument)!="https://www.youtube.com/")return null;
                } else if(cmd.Verb!="unknown")return null;
            }
            // A partial match in free English still needs a separate wake
            // match. Neither a lone app name nor a guessed wake can launch.
            if(decision=="possible" && score<800 && !((!rejected || confidence>=.42f) && Listener.HasWake(first))
                && !Listener.HasWake(second))return null;
            return "hey jarvis open youtube";
        }
        // Acoustic evidence alone may ask for a follow-up. A launch also
        // requires an exact supported app in the independent transcription.
        internal static string AcousticRecovery(int score,string first,string transcript,bool rejected=false,float confidence=1)
        {
            const string wake="hey jarvis";
            string retry=score>=600?wake:null;
            if(String.IsNullOrWhiteSpace(transcript)) return retry;
            if(NegatesLaunch(first) || NegatesLaunch(transcript)) return retry;
            bool exact=Listener.HasWake(transcript);
            string text=Listener.StripWake(transcript.Trim()).TrimEnd('.','!','?');
            // A substitution in the name must be at the beginning, and is
            // only considered after independently detecting the sound.
            if(!exact && score>=800)
                text=Regex.Replace(text,@"^(?:hey[ ,.!-]+)?(?:jarv(?:ice|es|iz|is)|jar (?:vis|vice)|jervis|travis|java['’]s|job (?:this|is))\b[ ,.!?:-]*","",RegexOptions.IgnoreCase);
            var requested=Command.Parse(text);
            var primary=Command.Parse(Listener.StripWake(first??""));
            if(requested.Verb=="song") {
                bool same=primary.Verb=="song";
                if(!same && primary.Verb!="unknown" && (!rejected || confidence>=.40f))return retry;
                if(score>=800 || (exact && (score>=600 || same)))return wake+" play any song on youtube";
                return retry;
            }
            // In fast speech the final consonant can disappear. Only resolve
            // this close sound when all three checks heard the wake phrase.
            // Keep the normal destination conflict check below.
            if(score>=900 && exact && Listener.HasWake(first) &&
                requested.Verb=="open" && requested.Argument=="you do")
                requested=new Command("open","youtube");
            if(requested.Verb=="open" && Command.Apps.Contains(requested.Argument) &&
               Apps.Resolve(requested.Argument)!=null) {
                bool corroborated=primary.Verb=="open" && Command.Apps.Contains(primary.Argument);
                bool reliable=!rejected || confidence>=.40f;
                if(corroborated && Apps.Resolve(primary.Argument)!=Apps.Resolve(requested.Argument)) {
                    // A rejected low-confidence guess is not an instruction.
                    if(reliable || !exact || score<800) return retry;
                    corroborated=false;
                }
                // With a pause, Windows can hear the wake and reject the
                // rest as an unintelligible question. Allow the independent
                // decoder's exact Explorer command only with a strong wake.
                bool explorerAfterPause=rejected && confidence<.57f && score>=950 &&
                    primary.Verb=="ask" && Listener.HasWake(first) &&
                    !Regex.IsMatch(first,@"\b(?:open|launch|start|instead|cancel|stop|never|not)\b",RegexOptions.IgnoreCase) &&
                    Regex.IsMatch(text,@"^open file explorer$",RegexOptions.IgnoreCase);
                if(reliable && primary.Verb!="open" && primary.Verb!="unknown" && !explorerAfterPause) return retry;
                // An exact, unprompted wake plus the same named destination
                // in both transcripts also works when the detector is absent.
                if(score<800 && !(exact && (score>=600 || (reliable && corroborated)))) return retry;
                return wake+" open "+requested.Argument;
            }
            if(score<800) return retry;
            if(requested.Verb=="hello" || requested.Verb=="time" || requested.Verb=="date")
                return wake+" "+text;
            return wake;
        }
        const string Model="ggml-base.en-q5_1.bin";
        public static bool Installed {get{return File.Exists(Exe) && File.Exists(Path.Combine(Root,Model));}}
        public static bool Needed(RecognitionResult result,bool awake,bool rejected)
        {
            if(result==null || (!awake && !Listener.HasWake(result.Text))) return false;
            if(Listener.WakeOnly(result.Text) && (!rejected || Listener.CanRetryWake(result))) return false;
            var body=Listener.StripWake(result.Text);
            if(!rejected && Command.Incomplete(body)) return false;
            var cmd=Command.Parse(body);
            // Short fixed commands with a good acoustic match stay instant.
            bool needs=rejected || result.Confidence<.84f || cmd.Verb=="ask" || cmd.Verb=="unknown" || cmd.Verb=="code" || cmd.Verb=="programs" ||
                cmd.Verb=="type" || cmd.IsDraft || cmd.Verb=="search" || cmd.Verb=="youtube" ||
                (cmd.Verb=="open" && !Command.Apps.Contains(cmd.Argument));
            return needs && Installed;
        }
        public static string Decode(RecognitionResult result,CancellationToken token,byte[] pcm=null)
        {
            try {
                token.ThrowIfCancellationRequested();
                var clip=pcm==null?result.Audio:null;
                double seconds=pcm!=null?pcm.Length/32000.0:clip==null?0:clip.Duration.TotalSeconds;
                if(seconds<.30 || seconds>22) return null;
                var context=(int)Math.Min(1500,Math.Max(400,Math.Ceiling(seconds*50)+150));
                // Give the second decoder the spelling of the name only after
                // the first decoder already heard the wake phrase.
                var text=result==null?"":result.Text;
                var parsed=Command.Parse(Listener.StripWake(text));
                var verb=parsed.Verb;
                bool openEnded=verb=="type" || parsed.IsDraft || verb=="ask" || verb=="click" || verb=="code" || verb=="programs" ||
                    verb=="guide" || verb=="search" || verb=="youtube";
                var spelling=openEnded && Listener.HasWake(text)?" --prompt \"Hey Jarvis.\"":"";
                var info=new ProcessStartInfo(Exe,"-m "+Model+" -t 3 -ac "+context+" -bs 1 -bo 1 -nf -ng -nt -np -otxt -of -"+spelling+" -f -") {
                    WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true,
                    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
                };
                LocalAi.CleanEnvironment(info);
                using(var input=new MemoryStream()) {
                    if(pcm==null) clip.WriteToWaveStream(input);
                    else using(var w=new BinaryWriter(input,Encoding.ASCII,true)) {
                        w.Write(0x46464952); w.Write(36+pcm.Length); w.Write(0x45564157);
                        w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)1);
                        w.Write(16000); w.Write(32000); w.Write((short)2); w.Write((short)16);
                        w.Write(0x61746164); w.Write(pcm.Length); w.Write(pcm);
                    }
                    input.Position=0;
                    token.ThrowIfCancellationRequested();
                    using(var p=Process.Start(info)) {
                        try {
                            var read=p.StandardOutput.ReadToEndAsync();
                            p.BeginErrorReadLine();
                            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)) {
                                limit.CancelAfter(10500);
                                using(limit.Token.Register(()=>{try {if(!p.HasExited) p.Kill();}catch{}})) {
                                    input.CopyTo(p.StandardInput.BaseStream);
                                    p.StandardInput.Close();
                                    p.WaitForExit();
                                    if(p.ExitCode!=0 || limit.IsCancellationRequested) return null;
                                    var transcript=Regex.Replace(read.Result.Trim(),@"\s+"," ");
                                    if(!Input.ValidText(transcript) || Regex.IsMatch(transcript,@"[\[\]<>]")) return null;
                                    return transcript;
                                }
                            }
                        } finally {
                            if(!p.HasExited) p.Kill();
                            Array.Clear(input.GetBuffer(),0,(int)input.Length);
                        }
                    }
                }
            } catch(Exception){return null;}
        }
        // A second, unprompted recognition of the *whole* wake phrase can
        // start a conversation. It cannot authorize a click or other action.
        internal static string Recover(string words,bool awake)
        {
            if(String.IsNullOrWhiteSpace(words) || (!awake && !Listener.HasWake(words))) return null;
            var body=Listener.StripWake(words).TrimEnd('.','?','!');
            var command=Command.Parse(body);
            var verb=command.Verb;
            if(awake && verb=="open" && Command.Apps.Contains(command.Argument))
                return "open "+command.Argument;
            if(awake && verb=="song")return "play any song on youtube";
            if(verb=="hello" || verb=="time" || verb=="date" || verb=="ask" || verb=="stop" || verb=="code" || verb=="programs")
                return (Listener.HasWake(words)?"hey jarvis ":"")+body;
            return Listener.HasWake(words)?"hey jarvis":null;
        }
        public static string Resolve(string first,string second,bool awake,bool rejected,float confidence)
        {
            bool wake=Listener.HasWake(first);
            if(!awake && !wake) return null;
            string original=(!rejected && confidence>=(wake?.57f:.34f))?first:null;
            if(String.IsNullOrWhiteSpace(second)) return original;
            if((NegatesLaunch(first) || NegatesLaunch(second)) &&
                (new[]{"open","song"}.Contains(Command.Parse(Listener.StripWake(first)).Verb) ||
                 new[]{"open","song"}.Contains(Command.Parse(Listener.StripWake(second)).Verb))) return null;
            string a=Listener.StripWake(first);
            string b=Listener.StripWake(second).TrimEnd('.','?','!').Trim();
            var before=Command.Parse(a);
            // A coding request only opens a review window. In particular,
            // never send a misheard "write a program" to the focused app.
            var review=Command.Parse(b);
            if(before.Verb=="code" || review.Verb=="code" || before.Verb=="programs" || review.Verb=="programs") {
                if(NegatesLaunch(first) || NegatesLaunch(second))return null;
                if((review.Verb=="code" || review.Verb=="programs") && wake==Listener.HasWake(second) &&
                    (before.Verb==review.Verb || before.Verb=="unknown" || before.Verb=="type" || rejected))
                    return (wake?"hey jarvis ":"")+b;
                return before.Verb=="code" || before.Verb=="programs"?original:null;
            }
            if(before.IsDraft) {
                // Repair a joined dictation boundary only after Windows
                // independently recognized a write request for that editor.
                b=Regex.Replace(b,@"^((?i:(?:open|start|launch) (?:note\s*pad|(?:microsoft )?word)[,.]? (?:and|then) ))(?i:right|write)(?=[A-Z])","$1write ");
                if(NegatesLaunch(second))return null;
                var other=Command.Parse(b);
                if(other.IsDraft && before.Verb!=other.Verb)return null;
                if(other.Verb==before.Verb && Input.ValidText(other.Argument)) {
                    // The new document and wake must already be authorized.
                    // A second decoder can refine just the dictated text.
                    if(original!=null && confidence<.85f && wake && !Listener.HasWake(second))
                        return "hey jarvis "+b;
                    if((original!=null || confidence>=.4f) && wake==Listener.HasWake(second) &&
                        String.Equals(before.Argument,other.Argument.Trim('"','“','”'),StringComparison.OrdinalIgnoreCase))
                        return first;
                }
            }
            // Never infer a new wake from dictation or accept a guessed action.
            if(wake && !Listener.HasWake(second)) return original;
            if(!wake && Listener.HasWake(second)) return original;
            if(b.Length==0) return wake?"hey jarvis":null;
            if(before.Verb=="open" && b.StartsWith("opened ",StringComparison.OrdinalIgnoreCase)
                && String.Equals(before.Argument,b.Substring(7),StringComparison.OrdinalIgnoreCase))
                b="open "+before.Argument;
            var after=Command.Parse(b);
            if((before.IsDraft || after.IsDraft) && before.Verb!=after.Verb)return null;
            if(after.Verb=="unknown") return original;
            if(after.Verb=="open" && !Command.Apps.Contains(after.Argument)) return original;
            bool same=before.Verb==after.Verb;
            if(after.Verb=="song" && (same || before.Verb=="unknown" || (rejected && confidence<.4f)))
                return wake?"hey jarvis play any song on youtube":"play any song on youtube";
            if(!same && (before.Verb=="song" || after.Verb=="song"))return null;
            if(same && String.Equals(before.Argument,after.Argument,StringComparison.OrdinalIgnoreCase) && original!=null)
                return original;
            // Accept a fresh exact wake + known app or question. A conflicting
            // click, text edit, media key, URL or screen task needs a repeat.
            if(after.Verb=="open" && before.Verb=="open" && Command.Apps.Contains(before.Argument) &&
                Apps.Resolve(before.Argument)!=Apps.Resolve(after.Argument)) return null;
            bool simple=after.Verb=="hello" || after.Verb=="date" || after.Verb=="time" ||
                after.Verb=="ask" || after.Verb=="open" || after.Verb=="cancel" || after.Verb=="stop";
            if(!simple) {
                if(!same) return null;
                if(after.Verb=="type" || after.IsDraft || after.Verb=="search" || after.Verb=="youtube") {
                    if(rejected && confidence<.4f) return null;
                    if(original!=null && confidence>=.85f) return original;
                } else if(!String.Equals(before.Argument,after.Argument,StringComparison.OrdinalIgnoreCase)) return null;
            }
            return (wake?"hey jarvis ":"")+b;
        }
    }
}
