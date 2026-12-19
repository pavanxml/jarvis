using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace Jarvis
{
    internal sealed class Target
    {
        public readonly IntPtr Handle;
        public readonly int Pid;
        public readonly string App;
        static readonly int OwnPid=Process.GetCurrentProcess().Id;
        readonly long started;
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        private Target(IntPtr hwnd,int pid,Process process)
        {
            Handle=hwnd; Pid=pid; App=process.ProcessName.ToLowerInvariant();
            started=process.StartTime.ToUniversalTime().Ticks;
        }
        public static Target Capture()
        {
            try {
                IntPtr hwnd=GetForegroundWindow();
                int pid;
                if(hwnd==IntPtr.Zero || GetWindowThreadProcessId(hwnd,out pid)==0 || pid==OwnPid) return null;
                using(var proc=Process.GetProcessById(pid)) {
                    var t=new Target(hwnd,pid,proc);
                    if(!AllowedApp(t.App) || proc.HasExited) return null;
                    return t;
                }
            } catch { return null; }
        }
        public static bool AllowedApp(string app)
        {
            return !Regex.IsMatch(app,@"(terminal|powershell|pwsh|cmd$|conhost|windowsterminal|mintty|wsl|login|logon|consent|credential|password|1password|keepass|bitwarden|authenticator|lastpass|mstsc|teamviewer|anydesk|taskmgr|regedit|mmc$|applicationframehost|devenv|^code$|^cursor$|bash$|^run$|freefall)",RegexOptions.IgnoreCase);
        }
        public bool Same(Target other) {
            return other!=null && Handle==other.Handle && Pid==other.Pid && started==other.started;
        }
        public void Check()
        {
            if(!IsWindowVisible(Handle) || IsIconic(Handle))
                throw new InvalidOperationException("The chosen window closed or was minimized. Restore it and try again.");
            if(GetForegroundWindow()!=Handle)
                throw new InvalidOperationException("Window changed. Put the app in front and repeat the command.");
            if(!Same(Capture()))
                throw new InvalidOperationException("The app identity changed or could not be verified. Repeat the command.");
        }
        public AutomationElement Root() { Check(); return AutomationElement.FromHandle(Handle); }
        public static bool Sensitive(string label)
        {
            return Regex.IsMatch(label,@"\b(password|passcode|pin|otp|security code|verification code|one.time|secret|credit card|card number|cvv|cvc|address bar|address and search bar|command line|terminal|console|run command)\b",RegexOptions.IgnoreCase);
        }
        public void Verify(AutomationElement e)
        {
            // Check ancestry as well as the PID. Chrome renderers can be in a
            // separate process, but the enclosing native window must match.
            Check();
            for (int i=0; e!=null && i<48; i++,e=TreeWalker.RawViewWalker.GetParent(e)) {
                var info=e.Current;
                if(info.IsPassword || Sensitive(info.Name)) throw new InvalidOperationException("Private or command fields are excluded.");
                if(info.NativeWindowHandle!=0) {
                    IntPtr hwnd=new IntPtr(info.NativeWindowHandle);
                    if(GetAncestor(hwnd,2)!=Handle) break;
                    if(hwnd==Handle && info.ProcessId==Pid) return;
                }
            }
            throw new InvalidOperationException("I could not verify this control belongs to the active window.");
        }
        public AutomationElement Focused(bool editable)
        {
            var e=AutomationElement.FocusedElement;
            Verify(e);
            if(e==null || !e.Current.HasKeyboardFocus || e.Current.IsOffscreen || !e.Current.IsEnabled)
                throw new InvalidOperationException("Focus a visible text field first.");
            if(editable) {
                var c=e.Current;
                if(c.ControlType!=ControlType.Edit && c.ControlType!=ControlType.Document)
                    throw new InvalidOperationException("Select an editable text field first.");
                object pattern;
                bool writable=e.TryGetCurrentPattern(ValuePattern.Pattern,out pattern) && !((ValuePattern)pattern).Current.IsReadOnly;
                if (e.TryGetCurrentPattern(TextPattern.Pattern,out pattern)) {
                    var selection=((TextPattern)pattern).GetSelection();
                    if(selection.Any(r=>r.GetText(1).Length>0))
                        throw new InvalidOperationException("Deselect the text so I don’t overwrite it.");
                    if(selection.Length>0 && Object.Equals(selection[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute),false))
                        writable=true;
                }
                if(!writable) throw new InvalidOperationException("Windows cannot confirm that field is editable.");
            }
            return e;
        }
        public string Read()
        {
            var e=Focused(false);
            object pattern;
            if(!e.TryGetCurrentPattern(TextPattern.Pattern,out pattern))
                throw new InvalidOperationException("This app doesn’t expose text selections to Windows.");
            var range=((TextPattern)pattern).GetSelection().FirstOrDefault();
            string text=range==null?"":range.GetText(900).Trim();
            Verify(e);
            if(text.Length==0) throw new InvalidOperationException("Select the text you want to hear first.");
            return text;
        }
    }

    internal sealed class Choice
    {
        public AutomationElement Element;
        public string Name;
        public Rectangle Bounds;
        public int[] Id;
        public bool Matches(string text) {
            return String.Equals(Name.Trim().Replace("&","").TrimEnd('.','…'),text.Trim(),StringComparison.OrdinalIgnoreCase);
        }
        public static bool Restricted(string name)
        {
            return Target.Sensitive(name) || Regex.IsMatch(name,@"\b(send|post|publish|share|submit|upload|delete|erase|clear|remove|uninstall|discard|buy|order|pay|purchase|transfer|sign|log|install|allow|agree|grant|accept|approve|confirm|ok|yes|run|execute|save|overwrite|close|quit|exit|reset|restart|shut down|place call|call|join|connect|download|unsubscribe|block|report)\b",RegexOptions.IgnoreCase);
        }
        public static List<Choice> Find(Target target, string exact=null)
        {
            var result=new List<Choice>();
            var root=target.Root();
            var q=new Queue<AutomationElement>();
            q.Enqueue(root);
            var walker=TreeWalker.ControlViewWalker;
            var watch=Stopwatch.StartNew();
            int count=0;
            while(q.Count>0 && count<750 && watch.ElapsedMilliseconds<3600) {
                var parent=q.Dequeue();
                for(var child=walker.GetFirstChild(parent); child!=null; child=walker.GetNextSibling(child)) {
                    if(++count>750 || watch.ElapsedMilliseconds>3600) break;
                    var c=child.Current;
                    if(!c.IsEnabled || c.IsPassword || Target.Sensitive(c.Name)) continue;
                    var kind=c.ControlType;
                    if(kind==ControlType.Button || kind==ControlType.Hyperlink || kind==ControlType.TabItem || kind==ControlType.MenuItem) {
                        if(c.IsOffscreen || String.IsNullOrWhiteSpace(c.Name) || Restricted(c.Name)) continue;
                        var b=c.BoundingRectangle;
                        if(b.IsEmpty || b.Width<5 || b.Height<5) continue;
                        var item=new Choice{Element=child, Name=c.Name, Id=child.GetRuntimeId(),
                            Bounds=new Rectangle((int)b.Left,(int)b.Top,(int)b.Width,(int)b.Height)};
                        if(exact!=null && !item.Matches(exact)) continue;
                        object p;
                        if(!child.TryGetCurrentPattern(InvokePattern.Pattern,out p) && !child.TryGetCurrentPattern(SelectionItemPattern.Pattern,out p)) continue;
                        result.Add(item);
                        if((exact==null && result.Count==20) || (exact!=null && result.Count==2)) return result;
                    } else q.Enqueue(child);
                }
            }
            target.Check();
            if(exact!=null && (q.Count>0 || count>750 || watch.ElapsedMilliseconds>3600))
                throw new InvalidOperationException("Too many controls. Try ‘show numbers’ instead.");
            return result;
        }
        public void Invoke(Target target)
        {
            target.Verify(Element);
            var c=Element.Current;
            var b=c.BoundingRectangle;
            if(!c.IsEnabled || c.IsOffscreen || c.Name!=Name || Restricted(c.Name) || !Id.SequenceEqual(Element.GetRuntimeId())
                || b.IsEmpty || !Bounds.Equals(new Rectangle((int)b.Left,(int)b.Top,(int)b.Width,(int)b.Height)))
                throw new InvalidOperationException("That control changed. Say ‘show numbers’ again.");
            object pattern;
            if(Element.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)) {
                target.Check(); ((InvokePattern)pattern).Invoke();
            } else if(Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern)) {
                target.Check(); ((SelectionItemPattern)pattern).Select();
            } else throw new InvalidOperationException("The app no longer offers this control.");
        }
    }

    internal static class Input
    {
        // Native INPUT is 40 bytes on x64, including the mouse union.
        [StructLayout(LayoutKind.Explicit,Size=40)]
        struct Key {
            [FieldOffset(0)] public uint type;
            [FieldOffset(8)] public ushort vk;
            [FieldOffset(10)] public ushort scan;
            [FieldOffset(12)] public uint flags;
        }
        [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint n, Key[] keys, int size);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
        static void Guard()
        {
            foreach(int v in new[]{1,2,16,17,18,91,92})
                if(GetAsyncKeyState(v)<0) throw new InvalidOperationException("Release the mouse and modifier keys first.");
        }
        static Key K(int vk,bool up=false,bool unicode=false) {
            return new Key{type=1,vk=(ushort)(unicode?0:vk),scan=(ushort)(unicode?vk:0),flags=(uint)((up?2:0)|(unicode?4:0))};
        }
        static void Send(params Key[] keys)
        {
            Guard();
            if(SendInput((uint)keys.Length,keys,Marshal.SizeOf(typeof(Key)))!=keys.Length)
                throw new InvalidOperationException("Windows blocked input to this app.");
        }
        internal static bool ValidText(string text) {
            return !String.IsNullOrWhiteSpace(text) && text.Length<=500 && !text.Any(Char.IsControl);
        }
        internal static void NewNotepadTab(Target target)
        {
            if(target.App!="notepad")throw new InvalidOperationException("Bring Notepad to the front.");
            target.Check();
            Send(K(17),K(78),K(78,true),K(17,true));
        }
        public static void Type(Target target,string text,CancellationToken token,int[] expectedEditor=null)
        {
            if(!ValidText(text)) throw new InvalidOperationException("Use up to 500 characters on one line.");
            var edit=target.Focused(true);
            var id=edit.GetRuntimeId();
            if(expectedEditor!=null && !expectedEditor.SequenceEqual(id))
                throw new InvalidOperationException("The new document lost focus.");
            for(int i=0; i<text.Length; i++) {
                token.ThrowIfCancellationRequested();
                if(!edit.Current.HasKeyboardFocus || !id.SequenceEqual(AutomationElement.FocusedElement.GetRuntimeId()) || edit.Current.IsPassword)
                    throw new InvalidOperationException("Typing stopped because focus moved.");
                target.Check();
                var ch=text[i];
                if(Char.IsSurrogatePair(text,i)) {
                    var second=text[++i];
                    Send(K(ch,false,true),K(ch,true,true),K(second,false,true),K(second,true,true));
                } else Send(K(ch,false,true),K(ch,true,true));
                Thread.Sleep(16);
            }
        }
        static readonly Dictionary<string,int> Media = new Dictionary<string,int>{
            {"next",11},{"previous",12},{"playPause",14},{"play",46},{"pause",47},{"louder",10},{"quieter",9},{"mute",8}};
        public static bool IsMedia(string verb){ return Media.ContainsKey(verb); }
        public static void MediaKey(IntPtr owner,string verb) {
            if(!PostMessage(owner,0x0319,owner,new IntPtr(Media[verb]<<16)))
                throw new InvalidOperationException("Windows couldn’t route this media command.");
        }
        public static void Navigate(Target target,string verb)
        {
            target.Check();
            if(verb=="down" || verb=="up") {
                // Scroll the target via UI Automation, never a window under a different pointer.
                var e=AutomationElement.FocusedElement;
                target.Verify(e);
                for(int i=0;e!=null && i<40;i++,e=TreeWalker.ControlViewWalker.GetParent(e)) {
                    object pattern;
                    if(e.TryGetCurrentPattern(ScrollPattern.Pattern,out pattern) && ((ScrollPattern)pattern).Current.VerticallyScrollable) {
                        target.Verify(e);
                        ((ScrollPattern)pattern).Scroll(ScrollAmount.NoAmount,verb=="down"?ScrollAmount.LargeIncrement:ScrollAmount.LargeDecrement);
                        return;
                    }
                    if(e.Current.NativeWindowHandle==target.Handle.ToInt32()) break;
                }
                target.Check();
                int key=verb=="down"?34:33;
                Send(K(key),K(key,true));
                return;
            }
            if(!new[]{"chrome","msedge","firefox","brave","opera","vivaldi"}.Contains(target.App))
                throw new InvalidOperationException("Bring a supported browser to the front first.");
            switch(verb) {
                case "nextTab": Send(K(17),K(9),K(9,true),K(17,true)); break;
                case "previousTab": Send(K(17),K(16),K(9),K(9,true),K(16,true),K(17,true)); break;
                case "newTab": Send(K(17),K(84),K(84,true),K(17,true)); break;
                case "back": case "forward":
                    int arrow=verb=="back"?37:39;
                    Send(K(18),K(arrow),K(arrow,true),K(18,true)); break;
                default: throw new InvalidOperationException("Unknown navigation command.");
            }
        }
    }
}
