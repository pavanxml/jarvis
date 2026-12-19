using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Microsoft.Win32;

namespace Jarvis
{
    static class Apps
    {
        static readonly Dictionary<string,string> Web = new Dictionary<string,string>{
            {"youtube","www.youtube.com"},{"google","www.google.com"},{"gmail","mail.google.com"},
            {"whatsapp","web.whatsapp.com"},{"spotify","open.spotify.com"},{"maps","maps.google.com"},
            {"calendar","calendar.google.com"},{"chatgpt","chatgpt.com"},{"github","github.com"},
            {"linkedin","www.linkedin.com"},{"netflix","www.netflix.com"},{"instagram","www.instagram.com"},
            {"facebook","www.facebook.com"},{"drive","drive.google.com"},{"meet","meet.google.com"},
            {"teams","teams.microsoft.com"},{"gemini","gemini.google.com"},{"reddit","www.reddit.com"}};
        static readonly Dictionary<string,string> Programs = new Dictionary<string,string>{
            {"chrome","chrome.exe"},{"edge","msedge.exe"},{"firefox","firefox.exe"},
            {"visual studio code","Code.exe"},{"outlook","OUTLOOK.EXE"},{"word","WINWORD.EXE"},
            {"excel","EXCEL.EXE"},{"powerpoint","POWERPNT.EXE"}};
        static readonly Dictionary<string,string> BuiltIn = new Dictionary<string,string>{
            {"notepad","notepad.exe"},{"calculator","calc.exe"},{"paint","mspaint.exe"}};
        internal static string Resolve(string name)
        {
            string alias=name.ToLowerInvariant().Replace("you tube","youtube").Replace("note pad","notepad")
                .Replace("whats app","whatsapp").Replace("chat g p t","chatgpt").Replace("microsoft edge","edge")
                .Replace("google chrome","chrome").Replace("google maps","maps").Replace("google calendar","calendar")
                .Replace("google drive","drive").Replace("google meet","meet");
            string value;
            if(Web.TryGetValue(alias,out value)) return "https://"+value+"/";
            if(BuiltIn.TryGetValue(alias,out value)) return Path.Combine(Environment.SystemDirectory,value);
            if(alias=="explorer" || alias=="file explorer") return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            if(alias=="settings") return "ms-settings:";
            if(Programs.TryGetValue(alias,out value)) {
                foreach(string hive in new[]{@"HKEY_CURRENT_USER\",@"HKEY_LOCAL_MACHINE\"}) {
                    string path=(Registry.GetValue(hive+@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+value,"",null) as string ?? "").Trim('"');
                    if(Path.IsPathRooted(path) && File.Exists(path) && Path.GetFileName(path).Equals(value,StringComparison.OrdinalIgnoreCase)) return path;
                }
            }
            return null;
        }
        public static string SearchUrl(string verb,string query)
        {
            return (verb=="youtube"?"https://www.youtube.com/results?search_query=":"https://www.google.com/search?q=")+Uri.EscapeDataString(query);
        }
        // Use direct watch links with a random starting point. Keep the
        // rotation in memory and never use dictated text as a video URL.
        static readonly string[] songs={"zXWJLEE7LeI","fdubeMFwuGs","VPRjCeoBqrI","4_eEgJhsBMo"};
        static int songIndex=new Random().Next(songs.Length);
        internal static string NextSongUrl()
        {
            lock(songs) {
                string id=songs[songIndex];
                songIndex=(songIndex+1)%songs.Length;
                return "https://www.youtube.com/watch?v="+id+"&autoplay=1";
            }
        }
        internal static string Destination(Command command)
        {
            if(command.Verb=="song")return NextSongUrl();
            if(command.Verb=="open")return Resolve(command.Argument);
            if(command.Verb=="search" || command.Verb=="youtube")return SearchUrl(command.Verb,command.Argument);
            return null;
        }
        public static void Open(Command command)
        {
            var path=Destination(command);
            if(path==null) throw new InvalidOperationException("I couldn’t find a supported app with that name. See Commands.");
            using(var process=Process.Start(new ProcessStartInfo(path){UseShellExecute=true})) {}
        }
        public static Task NewWordDocument(string text,CancellationToken token)
        {
            if(!Input.ValidText(text))throw new InvalidOperationException("Use up to 500 characters on one line.");
            var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker=new Thread(()=>{
                dynamic word=null,documents=null,document=null,range=null;
                try {
                    token.ThrowIfCancellationRequested();
                    var type=Type.GetTypeFromProgID("Word.Application");
                    if(type==null)throw new InvalidOperationException("Microsoft Word isn’t installed. Try Open Notepad and write.");
                    word=Activator.CreateInstance(type);
                    word.Visible=true;
                    token.ThrowIfCancellationRequested();
                    documents=word.Documents;
                    document=documents.Add();
                    // Only the document returned by Add is eligible. Never
                    // use ActiveDocument, the clipboard or the global focus.
                    range=document.Content;
                    if((string)document.Path!="" || ((string)range.Text??"").TrimEnd('\r').Length!=0 ||
                        (bool)document.ReadOnly)
                        throw new InvalidOperationException("Word didn’t provide a new blank document. No text was entered.");
                    range.SetRange(0,0);
                    token.ThrowIfCancellationRequested();
                    range.Text=text;
                    range.SetRange(0,text.Length);
                    if(!String.Equals((string)range.Text,text,StringComparison.Ordinal))
                        throw new InvalidOperationException("Check the text in the new Word document. I couldn’t verify every character.");
                    done.TrySetResult(true);
                } catch(OperationCanceledException){done.TrySetCanceled();}
                catch(InvalidOperationException ex){done.TrySetException(ex);}
                catch(Exception){done.TrySetException(new InvalidOperationException("Word couldn’t create a draft. Check for an open Word dialog or use Notepad."));}
                finally {
                    foreach(object item in new object[]{range,document,documents,word})
                        if(item!=null && Marshal.IsComObject(item))Marshal.ReleaseComObject(item);
                }
            }){IsBackground=true,Name="JARVIS Word draft"};
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            return done.Task;
        }
        internal static bool IsWindowsNotepad(string path)
        {
            string prefix=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "WindowsApps",@"Microsoft.WindowsNotepad_");
            return path!=null && path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)
                && Regex.IsMatch(path.Substring(prefix.Length),@"^\d+(?:\.\d+){3}_(?:x64|x86|arm64)__8wekyb3d8bbwe\\(?:Notepad\\)?Notepad\.exe$",RegexOptions.IgnoreCase);
        }
        static bool NoteEditor(AutomationElement e)
        {
            var info=e.Current;
            return info.ControlType==ControlType.Document || (info.ControlType==ControlType.Edit &&
                (info.ClassName=="Edit" || info.ClassName.StartsWith("RichEdit",StringComparison.OrdinalIgnoreCase)));
        }
        public static void NewNote(string text,CancellationToken token)
        {
            if(!Input.ValidText(text)) throw new InvalidOperationException("Use a short line of text.");
            token.ThrowIfCancellationRequested();
            using(var p=Process.Start(new ProcessStartInfo(Resolve("notepad")){UseShellExecute=false})) {
                var watch=Stopwatch.StartNew();
                var launcherId=p.Id;
                while(watch.ElapsedMilliseconds<10000) {
                    token.ThrowIfCancellationRequested();
                    var t=Target.Capture();
                    if(t!=null && t.App=="notepad") {
                        string binary;
                        using(var process=Process.GetProcessById(t.Pid))binary=process.MainModule.FileName;
                        // Windows 11 may redirect the system launcher to a running
                        // Notepad with restored tabs. Never type into a restored tab.
                        bool packaged=IsWindowsNotepad(binary);
                        if(!packaged && (t.Pid!=launcherId || !String.Equals(binary,Resolve("notepad"),StringComparison.OrdinalIgnoreCase))) {
                            Thread.Sleep(100);
                            continue;
                        }
                        Thread.Sleep(450);
                        t.Check();
                        int[] previous=null;
                        if(packaged) {
                            var original=t.Focused(false);
                            if(!NoteEditor(original)) {Thread.Sleep(100);continue;}
                            previous=original.GetRuntimeId();
                            token.ThrowIfCancellationRequested();
                            Input.NewNotepadTab(t);
                            for(int attempt=0;attempt<30;attempt++) {
                                Thread.Sleep(100);
                                token.ThrowIfCancellationRequested();
                                t.Check();
                                var current=AutomationElement.FocusedElement;
                                if(current!=null && NoteEditor(current) && !previous.SequenceEqual(current.GetRuntimeId()))break;
                            }
                        }
                        var edit=t.Focused(true);
                        var id=edit.GetRuntimeId();
                        if(!NoteEditor(edit) || (previous!=null && previous.SequenceEqual(id)))break;
                        object pat;
                        if(edit.TryGetCurrentPattern(TextPattern.Pattern,out pat)
                            && ((TextPattern)pat).DocumentRange.GetText(501).TrimEnd('\r','\n').Length==0) {
                            Input.Type(t,text,token,id);
                            for(int attempt=0;attempt<5;attempt++) {
                                token.ThrowIfCancellationRequested();
                                Thread.Sleep(80);
                                string written=((TextPattern)pat).DocumentRange.GetText(503).TrimEnd('\r','\n');
                                if(String.Equals(written,text,StringComparison.Ordinal))return;
                            }
                            throw new InvalidOperationException("Check the new note. I couldn’t verify every character.");
                        }
                        break;
                    }
                    Thread.Sleep(100);
                }
                throw new InvalidOperationException("I couldn’t verify a new blank note. Focus your note and say ‘Hey Jarvis, type …’.");
            }
        }
    }

    static class ScreenAgent
    {
        // Never use PATH, a shell or a user-supplied flag.
        internal static string Arguments(string app,string request,string mode="guide")
        {
            if(mode!="guide" && mode!="dry-run" && mode!="background")
                throw new InvalidOperationException("Unsupported task mode.");
            if(!Regex.IsMatch(app,@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,70}$") || !Target.AllowedApp(app)
                || !Input.ValidText(request) || request.IndexOfAny(new[]{'"','\\'})>=0 || request.StartsWith("-"))
                throw new InvalidOperationException("Use a short plain question with no quotes or switches.");
            if(mode=="background" && (Choice.Restricted(request) ||
                Regex.IsMatch(request,@"\b(paste|passwords?|secrets?|credentials?|payments?|logins?|email|reply|forward|message|checkout|call|dial|enter|return|sudo|shell|terminal|powershell|script|address bar|url|https?|code|admin|change settings|grant|authorize)\b",RegexOptions.IgnoreCase)))
                throw new InvalidOperationException("Please handle that task yourself. You can ask me for guidance instead.");
            return "--mode "+mode+" --seconds 280 --private "+app+" --text \""+request+"\"";
        }
        internal static string DescribeControls(Target target,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            target.Check();
            var names=Choice.Find(target).Select(item=>item.Name.Trim())
                .Where(name=>name.Length<=45 && !name.Any(Char.IsControl))
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(7).ToArray();
            target.Check();
            token.ThrowIfCancellationRequested();
            return names.Length==0?"I couldn’t identify any available controls.":
                "Available controls include "+String.Join(", ",names)+".";
        }
        public static string Run(Target target,string request,string mode,CancellationToken token)
        {
            // This client speaks the guide's 'say' output. Drawing a label on
            // its own gives a voice user no answer.
            string arguments=Arguments(target.App,mode=="guide"?
                "Please speak the answer aloud using say in one short sentence. "+request:request,mode);
            token.ThrowIfCancellationRequested();
            target.Check();
            // Prefer a single verifiable accessibility action for a named button.
            // Never retry a failed or ambiguous click with the model.
            var direct=Command.Parse(request);
            if(mode!="guide" && direct.Verb=="click") {
                var matches=Choice.Find(target,direct.Argument);
                if(matches.Count!=1)
                    throw new InvalidOperationException("I couldn’t find one matching control. Try “show numbers”.");
                var button=matches.Single();
                if(mode=="dry-run") return "I would click "+button.Name+" in "+target.App+". No changes were made.";
                token.ThrowIfCancellationRequested();
                button.Invoke(target);
                return "Clicked "+button.Name+".";
            }
            var exe=LocalAi.Client;
            if(!File.Exists(exe))
                throw new InvalidOperationException("The JARVIS screen guide is missing.");
            var settings=new ProcessStartInfo(exe,arguments) {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
                WorkingDirectory=Path.GetDirectoryName(exe)
            };
            target.Check();
            using(var ai=new LocalAi()) {
                ai.Configure(settings);
                ai.Start(true,token);
                // Consent is for this approved task with the bundled local model.
                // The Windows client still denies action confirmations.
                settings.Arguments+=" --brain ws://127.0.0.1:"+LocalAi.Port()+"/v1/session --yes";
            target.Check();
            token.ThrowIfCancellationRequested();
            using(var p=new Process{StartInfo=settings}) {
                string answer="";
                bool captureError=false, refused=false, stopped=false;
                int completed=0;
                object gate=new object();
                p.OutputDataReceived+=(s,e)=>{
                    if(e.Data==null) return;
                    lock(gate) {
                        if(e.Data.StartsWith("say: ",StringComparison.Ordinal) && answer.Length<1200)
                            answer=(answer+" "+e.Data.Substring(5)).Trim();
                        if(e.Data.Contains("no frame") || e.Data.Contains("capture stopped")) captureError=true;
                        if(e.Data.StartsWith("stopped:")) stopped=true;
                        if(e.Data.Contains(" ok=false")) refused=true;
                        if(e.Data.Contains(" ok=true")) completed++;
                    }
                };
                p.Start();
                try {
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    var watch=Stopwatch.StartNew();
                    while(!p.WaitForExit(150)) {
                        token.ThrowIfCancellationRequested();
                        target.Check();
                        if(watch.Elapsed.TotalSeconds>350) throw new InvalidOperationException("JARVIS timed out.");
                    }
                    p.WaitForExit();
                    target.Check();
                    lock(gate) {
                        if(stopped) throw new InvalidOperationException("Stopped at your request.");
                        if(refused && mode=="background") throw new InvalidOperationException("Some steps were blocked. Check the app before continuing.");
                        if(answer.Length>0 && p.ExitCode==0)
                            return (mode=="dry-run"?"Preview only. No actions were applied. ":"")+answer.Substring(0,Math.Min(answer.Length,1200));
                        if(mode=="guide") {
                            token.ThrowIfCancellationRequested();
                            if(answer.Length>0)
                                return "I only got a partial answer. "+answer.Substring(0,Math.Min(answer.Length,1200));
                            return "I couldn’t get a full screen answer. "+DescribeControls(target,token);
                        }
                        if(captureError) throw new InvalidOperationException("JARVIS couldn’t see the chosen window.");
                        if(completed>0 && p.ExitCode==0 && mode=="dry-run")
                            return "Preview finished. No changes were made. The model provided no explanation.";
                        if(mode=="background")
                            return "Please check the result in the app. I could not verify whether the task finished.";
                        throw new InvalidOperationException("JARVIS did not finish an answer. Ask one short question and keep the window in front.");
                    }
                } finally { if(!p.HasExited) p.Kill(); }
            }
            }
        }
    }
}
