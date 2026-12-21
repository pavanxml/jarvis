using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Speech.Recognition;

namespace Jarvis
{
    internal sealed class Command
    {
        public readonly string Verb, Argument;
        public bool IsDraft {get{return Verb=="newNote" || Verb=="newWord";}}
        public Command(string verb, string argument = "") { Verb = verb; Argument = argument; }
        static readonly Dictionary<string,string> Phrases = new Dictionary<string,string> {
            {"hello","hello"}, {"hi","hello"}, {"are you there","hello"},
            {"can you hear me","hello"}, {"how are you","hello"},
            {"what time is it","time"}, {"tell me the time","time"}, {"what is the time","time"},
            {"what is the date","date"}, {"what day is it","date"}, {"today's date","date"},
            {"scroll down","down"}, {"scroll up","up"}, {"next tab","nextTab"}, {"previous tab","previousTab"},
            {"scroll down please","down"}, {"scroll up please","up"}, {"go to the next tab","nextTab"},
            {"go to the previous tab","previousTab"}, {"switch to the next tab","nextTab"}, {"switch to the previous tab","previousTab"},
            {"move to the next tab","nextTab"}, {"go to next tab","nextTab"}, {"go to previous tab","previousTab"},
            {"change the song","next"}, {"play the next song","next"}, {"play the previous song","previous"},
            {"tell me what time it is","time"}, {"what's the time","time"}, {"what time is it now","time"},
            {"go back","back"}, {"go forward","forward"}, {"new tab","newTab"},
            {"next song","next"}, {"next track","next"}, {"previous song","previous"}, {"previous track","previous"},
            {"pause music","pause"}, {"play music","play"}, {"play or pause","playPause"},
            {"volume up","louder"}, {"volume down","quieter"}, {"toggle mute","mute"},
            {"show numbers","numbers"}, {"show controls","numbers"}, {"hide numbers","hide"},
            {"read selection","read"}, {"read selected text","read"}, {"read this aloud","read"},
            {"what is on my screen","describe"}, {"describe this window","describe"}, {"describe my screen","describe"},
            {"what do you see","describe"}, {"what's on my screen","describe"},
            {"stop listening","stop"}, {"microphone off","stop"}, {"cancel","cancel"},
            {"help","help"}, {"what can you do","help"}
        };
        internal static readonly string[] Apps = {
            "notepad","note pad","calculator","paint","file explorer","explorer","settings",
            "chrome","google chrome","edge","microsoft edge","firefox","visual studio code",
            "you tube","youtube","google","gmail","maps","google maps","whatsapp","whats app",
            "spotify","chat g p t","chatgpt","calendar","google calendar","outlook","word","excel","powerpoint",
            "github","linkedin","netflix","instagram","facebook","drive","google drive","meet","google meet","teams","gemini","reddit"
        };
        static readonly string[] Numbers = "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty".Split(' ');
        internal static readonly string[] Navigation = {"home","back","forward","next","previous","help","search","play","pause","view","edit","file","tools","settings","history","library","refresh","reload","new tab"};
        static readonly string[] Prefixes = { "open","launch","start","run","type","write","click","press","click number","search for","search youtube for","guide me","preview","do this","ask","ask jarvis" };
        static IEnumerable<string> SongPhrases()
        {
            foreach(string request in new[]{"play any song","play a song","play some music","play a random song","play music","play any music","play song"}) {
                if(request!="play music")yield return request;
                foreach(string service in new[]{"youtube","you tube"}) {
                    yield return request+" in "+service;
                    yield return request+" on "+service;
                    yield return "open "+service+" and "+request;
                }
            }
        }
        internal static IEnumerable<string> FixedCommands()
        {
            return Phrases.Keys.Concat(Apps.SelectMany(a => new[]{"open "+a,"launch "+a,"start "+a}))
                .Concat(Numbers.Skip(1).SelectMany(n => new[]{"click "+n,"click number "+n}))
                .Concat(Navigation.Select(n => "click "+n))
                .Concat(Navigation.SelectMany(n=>new[]{"click on the "+n+" button","click the "+n+" button","press the "+n+" button"}))
                .Concat(Prefixes).Concat(new[]{"open notepad and type","open note pad and type","search","read","show",
                    "open code editor","open code studio","show installed apps","run a program","write a program","create a program"});
        }
        internal static string Natural(string text)
        {
            // Only remove leading request words. Dictation and searches may
            // themselves contain "please", questions or application names.
            var s=Regex.Replace(text.Trim(),@"^(?:please[ ,]+)?(?:(?:could|can|would) you[ ,]+)?(?:please[ ,]+)?(?=(?:open|launch|start|run|create|develop|build|make|generate|type|write|click|press|scroll|play|go|read|show|tell|search|switch|describe|guide|ask|pause|stop|change)\b)","",RegexOptions.IgnoreCase);
            // Speech decoders often punctuate a pause, e.g. "Open, YouTube".
            // Only normalize punctuation immediately following a launch verb.
            s=Regex.Replace(s,@"^(open|launch|start)\s*[,.:!?…–—]+\s+","$1 ",RegexOptions.IgnoreCase);
            if(Regex.IsMatch(s,@"^(open|launch|start)\b",RegexOptions.IgnoreCase) &&
                !Regex.IsMatch(s,@"\b(type|write|and|then)\b",RegexOptions.IgnoreCase)) {
                s=Regex.Replace(s,@"^(open|launch|start) (?:the )?what['’]?s app\b","$1 whatsapp",RegexOptions.IgnoreCase);
                s=Regex.Replace(s,@"(?: (?:please|for me|application|app))+(?:[.?!])?$","",RegexOptions.IgnoreCase);
                s=Regex.Replace(s,@"^(open|launch|start) the ","$1 ",RegexOptions.IgnoreCase);
                s=Regex.Replace(s,@"^(open|launch|start) microsoft word[.?!]*$","$1 word",RegexOptions.IgnoreCase);
                // Only correct this homophone as the entire destination of a
                // launch. Never rewrite a search, question or dictated text.
                s=Regex.Replace(s,@"^(open|launch|start) (?:you too|you-tube|u tube|u-tube)[.?!]*$","$1 youtube",RegexOptions.IgnoreCase);
                s=Regex.Replace(s,@"^(open|launch|start) (?:spot[ -]?i[ -]?fy|spot[ -]?if[ -]?i|spot[ -]?a[ -]?fy|spotify web player)[.?!]*$","$1 spotify",RegexOptions.IgnoreCase);
            }
            return s;
        }
        internal static Command Parse(string text)
        {
            string s = Natural(text);
            string normalized = Regex.Replace(s.TrimEnd('.', '?', '!'), @"\s+", " ").ToLowerInvariant();
            string verb;
            if(Programming.IsRequest(normalized))return new Command("code",s);
            if(Regex.IsMatch(normalized,@"^(?:show|list|open) (?:my |all )?(?:installed )?(?:apps|applications|programs)$"))
                return new Command("programs");
            if(normalized.StartsWith("run "))return new Command("programs",normalized.Substring(4));
            if (Phrases.TryGetValue(normalized, out verb))
                return verb=="describe"?new Command("guide","Describe this app and its main controls in two short sentences."):new Command(verb);
            // Only an explicit request for an unspecified song can pick a video.
            if(Regex.IsMatch(normalized,@"^(?:open you[ -]?tube(?:,? (?:and|then))? )?play (?:me )?(?:(?:a |any |some |a random |one )?(?:song|music)|some songs)(?: (?:in|on|from) you[ -]?tube)?(?: please| for me)?$"))
                return new Command("song");
            if(Regex.IsMatch(normalized,@"^(where is|where do i|how do i|how can i) .+\b(here|this (app|window|screen|page))\b"))
                return new Command("guide",s);
            Match m = Regex.Match(s, @"^(?:open|start|launch) (note\s*pad|(?:microsoft )?word)[,.]? (?:and(?: then)?|then) (?:type|write)[,:]?\s+(.+)$", RegexOptions.IgnoreCase);
            if (m.Success) return new Command(m.Groups[1].Value.EndsWith("word",StringComparison.OrdinalIgnoreCase)?"newWord":"newNote",m.Groups[2].Value.Trim());
            m = Regex.Match(s, @"^(open|start|launch|type|write|click|press|search youtube for|search for|guide me|preview|do this|ask jarvis|ask)\s+(.+)$",RegexOptions.IgnoreCase);
            if (!m.Success) {
                if(Regex.IsMatch(normalized,@"^(who|what|when|where|why|how|explain|tell me about)\s+\S"))
                    return new Command("ask",s);
                return new Command("unknown");
            }
            string arg = m.Groups[2].Value.Trim();
            string key = arg.TrimEnd('.', '?', '!').ToLowerInvariant();
            switch(m.Groups[1].Value.ToLowerInvariant()) {
                case "open": case "start": case "launch": return new Command("open",key);
                case "type": case "write": return new Command("type",arg);
                case "search for": return new Command("search",arg);
                case "search youtube for": return new Command("youtube",arg);
                case "guide me": return new Command("guide",arg);
                case "preview": return new Command("preview",arg);
                case "do this": return new Command("task",arg);
                case "ask": case "ask jarvis": return new Command("ask",arg);
                default:
                    string value = Regex.Replace(key, @"^number\s+", "");
                    int index = Array.IndexOf(Numbers, value);
                    if(index > 0 || Int32.TryParse(value,out index))
                        return index < 1 || index > 20 ? new Command("unknown") : new Command("number",index.ToString());
                    return new Command("click",Regex.Replace(key,@"^(?:on\s+)?(?:the\s+)?(.+?)\s+(?:button|link|tab)$","$1"));
            }
        }
        internal static bool Incomplete(string phrase)
        {
            string lower = Natural(phrase).TrimEnd('.',',','?').ToLowerInvariant();
            return lower.Length == 0 || Prefixes.Contains(lower) || lower=="read" || lower=="show" || lower=="search"
                || Programming.Incomplete(lower)
                || Regex.IsMatch(lower,@"^(?:please|(?:can|could|would) you(?: please)?|(?:open|launch|start) (?:the|what|whats|chat|chat g|chat g p))$")
                || Regex.IsMatch(lower, @"^(?:open|launch|start) (?:(?:note\s*pad|(?:microsoft )?word)[,.]? (?:and(?: then)?|then)(?: type| write)?|microsoft|you|google chro|file|visual studio|spot|spot i|you ?tube and play)$")
                || Regex.IsMatch(lower,@"^play(?: me)?(?: (?:any|a|some|a random|(?:any |a )?song (?:on|in)(?: you)?))?$");
        }
        // Separate wake-only, command and dictation grammars allow both a single
        // utterance and a wake word followed by a pause. No action on hypotheses.
        public static void Waiting(SpeechRecognitionEngine engine,bool waiting)
        {
            // Keep common command grammars ready across a pause. The listener
            // ignores them until woken. Open dictation competes with the wake
            // phrase, so it is only enabled for a follow-up.
            foreach(var rule in engine.Grammars)
                if(!rule.Name.StartsWith("wake",StringComparison.Ordinal) && rule.Name!="command"
                    && rule.Name!="free" && rule.Enabled==waiting)
                    rule.Enabled=!waiting;
        }
        public static SpeechRecognitionEngine CreateRecognizer(bool waiting=false)
        {
            var info = SpeechRecognitionEngine.InstalledRecognizers()
                .Where(i=>i.Culture.TwoLetterISOLanguageName=="en")
                .OrderByDescending(i=>i.Culture.Equals(System.Globalization.CultureInfo.CurrentCulture)).FirstOrDefault();
            if (info==null) throw new InvalidOperationException("Install an English speech pack in Windows Settings, then restart JARVIS.");
            var rec = new SpeechRecognitionEngine(info);
            try {
                rec.EndSilenceTimeout = TimeSpan.FromMilliseconds(640);
                rec.EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(920);
                rec.BabbleTimeout = TimeSpan.FromSeconds(18);
                var wake = new Choices("hey jarvis","hey jar vis","hey jervis","hey jar viss");
                var fixedWords = new Choices(FixedCommands().Distinct().ToArray());
                var root = new GrammarBuilder { Culture=info.Culture };
                root.Append(wake);
                root.Append(fixedWords,0,1);
                rec.LoadGrammar(new Grammar(root){Name="wake",Priority=1});
                var cmd = new GrammarBuilder { Culture=info.Culture };
                cmd.Append(fixedWords);
                rec.LoadGrammar(new Grammar(cmd){Name="command"});
                var appName=new GrammarBuilder { Culture=info.Culture };
                appName.Append(new Choices(Apps));
                rec.LoadGrammar(new Grammar(appName){Name="appName",Weight=0.75f});
                foreach(bool withWake in new[]{true,false}) {
                    var launch=new GrammarBuilder { Culture=info.Culture };
                    if(withWake) launch.Append(wake);
                    launch.Append(new Choices("please open","can you open","could you open","would you open",
                        "can you please open","could you please open","please open the"));
                    launch.Append(new Choices(Apps));
                    launch.Append(new Choices("for me","please"),0,1);
                    rec.LoadGrammar(new Grammar(launch){Name=withWake?"wakeLaunch":"launch",Priority=1});
                    var free = new GrammarBuilder { Culture=info.Culture };
                    if(withWake) free.Append(wake);
                    free.Append(new Choices(Prefixes.Concat(new[]{"open notepad and type","open note pad and type"}).ToArray()));
                    free.AppendDictation();
                    rec.LoadGrammar(new Grammar(free){Name=withWake?"wakeFree":"free",Weight=0.65f});
                    var draft=new GrammarBuilder {Culture=info.Culture};
                    if(withWake) draft.Append(wake);
                    draft.Append(new Choices("open","start","launch"));
                    draft.Append(new Choices("word","microsoft word","notepad","note pad"));
                    draft.Append(new Choices("and type","and write","then type","then write","and then write","and then type"));
                    draft.AppendDictation();
                    rec.LoadGrammar(new Grammar(draft){Name=withWake?"wakeDraft":"draft",Weight=.85f});
                    var coding=new GrammarBuilder {Culture=info.Culture};
                    if(withWake)coding.Append(wake);
                    coding.Append(new Choices("write","create","develop","build","make","generate","write and run","create and run"));
                    coding.Append(new Choices("a","me a","some"),0,1);
                    coding.Append(new Choices("python","java","java script","c sharp","go","type script"),0,1);
                    coding.Append(new Choices("program","code","script"));
                    coding.AppendDictation();
                    rec.LoadGrammar(new Grammar(coding){Name=withWake?"wakeCoding":"coding",Weight=.9f});
                    var question=new GrammarBuilder { Culture=info.Culture };
                    if(withWake) question.Append(wake);
                    question.Append(new Choices("who","what","when","where","why","how","explain","tell me about"));
                    question.AppendDictation();
                    rec.LoadGrammar(new Grammar(question){Name=withWake?"wakeQuestion":"question",Weight=.55f});
                }
                var writeMore=new GrammarBuilder { Culture=info.Culture };
                writeMore.Append(new Choices("and type","then type","notepad and type","and write","then write","word and write","word and type"));
                writeMore.AppendDictation();
                rec.LoadGrammar(new Grammar(writeMore){Name="continueWriting"});
                rec.LoadGrammar(new DictationGrammar {Name="continuation", Weight=0.35f});
                // Keep the probability of a standalone wake independent of
                // the number of ways to ask for music.
                foreach(bool withWake in new[]{true,false}) {
                    var songs=new GrammarBuilder {Culture=info.Culture};
                    if(withWake)songs.Append(wake);
                    songs.Append(new Choices(SongPhrases().ToArray()));
                    rec.LoadGrammar(new Grammar(songs){Name=withWake?"wakeSong":"song"});
                }
                Waiting(rec,waiting);
                return rec;
            } catch { rec.Dispose(); throw; }
        }
    }

    internal sealed class Listener
    {
        static readonly Regex Wake = new Regex(@"^hey[ ,]+j[ae]r\s*viss?\b[ ,.!?:-]*", RegexOptions.IgnoreCase);
        public static bool HasWake(string text) { return !String.IsNullOrEmpty(text) && Wake.IsMatch(text); }
        public static string StripWake(string text) { return Wake.Replace(text,"",1).Trim(); }
        public string Text {get;private set;}
        public bool Awake {get;private set;}
        long last;
        bool acknowledge;
        public void Reset() { Awake=false; Text=""; acknowledge=false; }
        public void Arm(long now) { Reset(); Awake=true; last=now; }
        public void Retry(long now)
        {
            // Repeated rejected sounds must not hold the follow-up window
            // open forever and keep streaming wake recognition suspended.
            if(!Awake)return;
            if(Text.Length>0)Arm(now);
            else acknowledge=false;
        }
        public bool CanIgnoreNoise(string rejected,string transcript)
        {
            if(!Awake || String.IsNullOrEmpty(Text))return false;
            // The second decoder sometimes describes a sound in asterisks
            // or parentheses. Only accept an isolated non-speech label.
            if(!String.IsNullOrWhiteSpace(transcript) && !Regex.IsMatch(transcript,
                @"^\s*[\*(]\s*(?:gunshot|(?:background |static |white )?noise|static|silence|music|applause|wind|click(?:ing)?|thud|knock(?:ing)?|rustling|buzzing|inaudible)\s*[\*)]\s*$",
                RegexOptions.IgnoreCase))return false;
            if(!String.IsNullOrWhiteSpace(rejected) && (HasWake(rejected) ||
                Regex.IsMatch(rejected,@"\b(?:stop|hold|wait|never|not|no|cancel|don['’]?t|instead|open|launch|start)\b",
                    RegexOptions.IgnoreCase)))return false;
            var cmd=Command.Parse(Text);
            return cmd.Verb=="song" || (cmd.Verb=="open" && Command.Apps.Contains(cmd.Argument));
        }
        public bool TakeGreeting(long now,bool inProgress) {
            if(!acknowledge || inProgress || now-last<350 || !Awake || Text.Length>0) return false;
            acknowledge=false;
            last=now;
            return true;
        }
        public static bool WakeOnly(string text) {
            if(String.IsNullOrWhiteSpace(text)) return false;
            var match=Wake.Match(text.Trim());
            return match.Success && match.Length==text.Trim().Length;
        }
        public static bool CanRetryWake(RecognitionResult result) {
            return result!=null && result.Confidence>=.42f && WakeOnly(result.Text);
        }
        public void Hear(string segment, float confidence, long now)
        {
            segment = segment.Trim();
            bool woke = Wake.IsMatch(segment);
            // A softer wake can ask for a command, but cannot run an action.
            if (confidence < (woke ? .40f : .34f)) return;
            if (woke) {
                Arm(now);
                segment=confidence<.57f?"":Wake.Replace(segment,"",1);
                acknowledge=segment.Length==0;
            }
            if(!Awake) return;
            if(segment.Length>0) {acknowledge=false; Text=(Text+" "+segment).Trim();}
            if(Text.Length>650) { Reset(); return; }
            last=now;
        }
        public Command Poll(long now,bool speechInProgress,int settleMs=1250)
        {
            if (!Awake) return null;
            bool incomplete=Command.Incomplete(Text);
            if (now-last>=24000 || (incomplete && !speechInProgress && now-last>=8500)) {
                Reset(); return new Command("timeout");
            }
            if (incomplete || speechInProgress || now-last < settleMs) return null;
            var command=Command.Parse(Text);
            Reset();
            return command;
        }
    }
}
