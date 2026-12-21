using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace Jarvis
{
    internal sealed class Markers : Form
    {
        readonly List<Choice> controls;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { var cp=base.CreateParams; cp.ExStyle|=0x08000000|0x20|0x80; return cp; }
        }
        public Markers(List<Choice> choices)
        {
            controls=choices;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            Bounds=SystemInformation.VirtualScreen;
            TopMost=true; ShowInTaskbar=false;
            BackColor=TransparencyKey=Color.Fuchsia;
            DoubleBuffered=true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            int d=(int)Math.Round(26*g.DpiX/96);
            using(var blue=new SolidBrush(Color.FromArgb(20,80,213)))
            using(var font=new Font("Segoe UI",10,FontStyle.Bold)) {
                var placed=new List<Rectangle>();
                for(int i=0;i<controls.Count;i++) {
                    var b=controls[i].Bounds;
                    var r=new Rectangle(Math.Max(0,Math.Min(Width-d,b.X-Left-d/4)),Math.Max(0,Math.Min(Height-d,b.Y-Top-d/4)),d,d);
                    for(int n=0;n<20 && placed.Any(p=>p.IntersectsWith(r));n++) r.Offset(0,r.Y+d*2<Height?d:-d);
                    placed.Add(r);
                    g.FillRectangle(blue,r);
                    g.DrawRectangle(Pens.White,r);
                    TextRenderer.DrawText(g,(i+1).ToString(),font,r,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                }
            }
        }
    }

    internal sealed class Orb : Control
    {
        public bool On, Busy;
        public int Level;
        public Orb(){ DoubleBuffered=true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(Width/2f,Height/2f);
            g.ScaleTransform(Height/170f,Height/170f);
            var cyan=Busy?Color.FromArgb(153,141,255):Color.FromArgb(79,218,255);
            using(var halo=new GraphicsPath()){
                halo.AddEllipse(-125,-114,250,228);
                using(var glow=new PathGradientBrush(halo)){
                    glow.CenterColor=Color.FromArgb(On?164:82,36,112,255);
                    glow.SurroundColors=new[]{Color.Transparent};
                    g.FillPath(glow,halo);
                }
            }
            for(int side=-1;side<=1;side+=2) for(int i=0;i<23;i++){
                double wave=On?Math.Sin(Environment.TickCount*.005+i*.7):Math.Sin(i*.72);
                float h=(float)(1+(23-i)*.045*(.65+.35*wave)*(10+(On?Level*.32:0)));
                using(var pen=new Pen(Color.FromArgb(180-i*7,cyan),2)){ g.DrawLine(pen,side*(78+i*5),-h,side*(78+i*5),h); }
            }
            using(var pen=new Pen(Color.FromArgb(70,cyan),1)){g.DrawEllipse(pen,-70,-70,140,140);g.DrawEllipse(pen,-65,-65,130,130);}
            using(var path=new GraphicsPath()){
                path.AddEllipse(-57,-57,114,114);
                using(var brush=new PathGradientBrush(path)){
                    brush.CenterPoint=new PointF(12,15); brush.CenterColor=Color.FromArgb(9,21,63);
                    brush.SurroundColors=new[]{Color.FromArgb(34,96,237)};
                    g.FillPath(brush,path);
                }
                using(var rim=new Pen(cyan,1.8f)) g.DrawPath(rim,path);
            }
            for(int i=0;i<30;i++){
                double angle=i*.20944+(On?Environment.TickCount*.0006:0);
                var points=new PointF[101];
                for(int j=0;j<=100;j++) {
                    double a=j*Math.PI/50;
                    double r=46+9*Math.Sin(3*a+angle);
                    points[j]=new PointF((float)(r*Math.Cos(a)),(float)(r*Math.Sin(a)*Math.Cos(angle)));
                }
                using(var pen=new Pen(Color.FromArgb(80,i%2==0?cyan:Color.FromArgb(138,137,255)),.85f)) g.DrawLines(pen,points);
            }
        }
    }

    internal sealed partial class Assistant : Form
    {
        public static readonly Color Night=Color.FromArgb(9,17,33), Surface=Color.FromArgb(22,35,58),
            Accent=Color.FromArgb(94,216,255), Subtle=Color.FromArgb(161,182,211), Blue=Color.FromArgb(40,100,235);
        readonly Orb orb=new Orb();
        readonly Button toggle=new Button(), commands=new Button();
        readonly Label state=new Label(), heading=new Label(), description=new Label(), shortCuts=new Label();
        readonly CheckBox speak=new CheckBox();
        readonly Label signal=new Label();
        readonly Button testVoice=new Button();
        readonly ToolTip tips=new ToolTip();
        string fullDetail="";
        float scale;
        int D(int n){return (int)Math.Round(n*scale);}
        void Place(Control c,int x,int y,int w,int h,float size,string text,Color color,bool bold=false)
        {
            c.AutoSize=false;
            c.Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);
            c.SetBounds(D(x),D(y),D(w),D(h));
            c.Text=text; c.ForeColor=color;
            var lab=c as Label;
            if(lab!=null){lab.TextAlign=ContentAlignment.MiddleCenter; lab.UseMnemonic=false;}
            var button=c as Button;
            if(button!=null) {
                button.BackColor=Surface; button.FlatStyle=FlatStyle.Flat;
                button.FlatAppearance.BorderSize=0; button.Cursor=Cursors.Hand;
                using(var path=new GraphicsPath()) {
                    int d=D(19),right=c.Width-d,bottom=c.Height-d;
                    path.AddArc(0,0,d,d,180,90); path.AddArc(right,0,d,d,270,90);
                    path.AddArc(right,bottom,d,d,0,90);path.AddArc(0,bottom,d,d,90,90);
                    path.CloseFigure(); c.Region=new Region(path);
                }
            }
            Controls.Add(c);
        }
        void LayoutWindow()
        {
            Text="JARVIS  ·  Windows"; Name="Jarvis";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false; StartPosition=FormStartPosition.CenterScreen;
            BackColor=Night; ForeColor=Color.White;
            using(var g=CreateGraphics()) scale=g.DpiX/96;
            int width=444, height=532;
            ClientSize=new Size(D(width),D(height));
            AutoScroll=true;
            var logo=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom};
            Place(logo,22,18,34,34,9,"",Color.White);
            Place(new Label(),57,17,94,36,11,"J A R V I S",Color.White,true);
            var code=new Button();var apps=new Button();
            Place(code,166,18,67,34,9,"Code",Accent,true);
            Place(apps,240,18,67,34,9,"Apps",Color.White,true);
            code.Click+=(s,e)=>{if(!busy && !testingVoice)OpenStudio("");};
            apps.Click+=(s,e)=>{if(!busy && !testingVoice)ChooseProgram("");};
            Place(commands,314,18,108,34,9,"Commands",Color.White,true);
            Place(orb,18,61,408,164,9,"",Accent);
            Place(state,23,225,398,23,9,"MIC OFF",Accent,true);
            Place(heading,18,253,408,42,18,"Ready when you are",Color.White,true);
            Place(description,32,299,380,64,10.5f,"Enable the microphone, then say"+Environment.NewLine+"“Hey Jarvis, can you hear me?”",Subtle);
            description.Click+=(s,e)=>{
                if(description.Cursor!=Cursors.Hand) return;
                var answer=fullDetail;
                var title=heading.Text;
                ShowInfo(()=>MessageBox.Show(this,answer,"JARVIS  ·  "+title,MessageBoxButtons.OK,MessageBoxIcon.Information));
            };
            Place(toggle,35,380,374,48,11,"Enable Hey Jarvis",Color.White,true);
            toggle.BackColor=Blue; toggle.TabIndex=0;
            Place(speak,35,438,165,32,9.75f,"  Spoken replies",Color.White);
            Place(signal,200,438,99,32,8.8f,"",Accent);
            Place(testVoice,306,438,103,32,9,"Test voice",Color.White,true);
            testVoice.Click+=(s,e)=>{
                if(busy || talking) return;
                var output=AudioStatus.Read(false);
                if(output!=null && output.Silent) {
                    Status("Speakers muted","Windows output is muted or at zero. Check your sound settings.");
                    return;
                }
                if(voice==null || !speak.Enabled) {
                    Status("Voice unavailable","Check that an English Windows voice is installed and an output device is connected.");
                    return;
                }
                CancelTranscription();
                listener.Reset();
                if(active && handsFree) Command.Waiting(engine,true);
                else if(active) Release();
                speak.Checked=true;
                Reply("Voice test","You should hear a short greeting.","Hello. I’m Jarvis. I can speak to you.");
            };
            speak.Checked=true; speak.Cursor=Cursors.Hand; speak.TabIndex=1;
            Place(shortCuts,10,484,424,27,9,"Ctrl + Alt + J    Listen once       Ctrl + Alt + X    Stop",Subtle);
            if(Screen.PrimaryScreen.WorkingArea.Height<Height) {
                ClientSize=new Size(D(width)+SystemInformation.VerticalScrollBarWidth,Screen.PrimaryScreen.WorkingArea.Height-(Height-ClientSize.Height)-8);
            }
            toggle.Click+=(s,e)=>{ if(active || busy || talking || Reconnecting) Stop("Stopped with the microphone button."); else Start(true); };
            commands.Click+=(s,e)=>HelpWindow();
            speak.CheckedChanged+=(s,e)=>{if(!speak.Checked && voice!=null) voice.SpeakAsyncCancelAll();};
            KeyPreview=true;
            KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape) { Stop("Stopped with Escape."); e.Handled=true; }};
        }
        void Status(string title,string detail)
        {
            if(title=="Voice is faint" || title=="Background noise" || title=="Missed wake word" ||
                title=="Audio unavailable" || title=="Speakers muted" || title=="Try again" || title=="Please repeat" ||
                title=="Done" || title=="I’m here" || title=="Draft typed" || title=="Action stopped" || title=="Opening…") {
                barNote=title=="Opening…" && detail=="YouTube music video"?"Song on YouTube":
                    title=="Opening…" && Command.Apps.Contains(detail.ToLowerInvariant())?"Opening "+detail:title;
                barUntil=clock.ElapsedMilliseconds+3400;
            }
            heading.Text=title;
            fullDetail=detail;
            bool longAnswer=(title=="Screen guide" || title=="Local AI" || title=="Preview" || title=="Task result") && (detail.Length>92 || detail.Contains("\n"));
            description.Cursor=longAnswer?Cursors.Hand:Cursors.Default;
            description.ForeColor=longAnswer?Accent:Subtle;
            description.Text=longAnswer?detail.Replace("\r"," ").Replace("\n"," ").Substring(0,Math.Min(65,detail.Length))+"…  View full answer ↗":
                detail.Length>124 ? detail.Substring(0,121)+"…" : detail;
            tips.SetToolTip(description,detail);
            if(!active) signal.Text="";
            testVoice.Enabled=!busy && !talking && !Reconnecting && !testingVoice;
            commands.Enabled=!testingVoice;
            state.Text=testingVoice?"SAMPLE · MIC OFF":Reconnecting?"RECONNECTING MIC":infoOpen && continuousRequested?"PAUSED":
                busy?"WORKING":talking?"SPEAKING":!active?"MIC OFF":title=="Checking your words"?"CHECKING SPEECH":
                title=="Hearing you…"?"HEARING SOUND":title=="Check microphone"?"CHECK MIC":
                listener.Awake?"LISTENING":"WAITING FOR HEY JARVIS";
            state.ForeColor=active||busy||talking?Accent:Subtle;
            toggle.Text=active || Reconnecting?"Stop listening":busy||talking?"Stop":"Enable Hey Jarvis";
            toggle.BackColor=active||busy||talking?Surface:Blue;
            orb.On=active||busy||talking; orb.Busy=busy||talking; orb.Invalidate();
            // Keep the minimized window informative without exposing dictation.
            string hint=title=="Missed wake word"?"  ·  Wake word missed":title=="Background noise"?"  ·  Noisy input":"";
            if(title=="Opening…" && talking && !testingVoice)hint="  ·  "+barNote;
            if(testingVoice) hint="  ·  "+sampleCommand;
            if(active && clock.ElapsedMilliseconds-lastStreamingWake<12000) hint+="  ·  Wake detected";
            if(state.Text=="MIC OFF") {
                if(title=="Microphone off" && detail.StartsWith("Stopped ")) hint="  ·  "+detail.Split('.')[0];
                else if(title=="Can’t start listening") hint="  ·  Input unavailable";
                else if(title=="Microphone off" && detail.StartsWith("Audio input")) hint="  ·  Input interrupted";
                else if(title=="Opening…") hint="  ·  "+barNote;
                else if(title!="Microphone off") hint="  ·  One-time session ended";
            }
            Text="JARVIS  ·  "+state.Text+hint;
        }
        bool ApproveGuide(Target target,string question,string mode)
        {
            target.Check();
            bool act=mode=="background";
            string modeName=act?"Control app":mode=="dry-run"?"Preview only":"Screen guide";
            using(var dialog=new Form{Text="JARVIS  ·  "+modeName,StartPosition=FormStartPosition.CenterScreen,
                ClientSize=new Size(D(420),D(315)),FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,MinimizeBox=false,BackColor=Night,ForeColor=Color.White,Icon=Icon,
                TopMost=true,Name="GuideReview",Tag=target.Pid}) {
                var title=new Label{Text=(act?"Allow actions in ":"Share windows of ")+target.App+"?",AutoEllipsis=true,UseMnemonic=false,
                    Font=new Font("Segoe UI",14,FontStyle.Bold),Bounds=new Rectangle(D(20),D(18),D(380),D(36))};
                var info=new Label{Text="JARVIS reads images and text from this app’s windows on this PC. "+(act?
                    "It may click and type for this task. Check the request below. Press Ctrl + Alt + X to stop.":
                    "No clicks or typing. Keep this app in front. Press Ctrl + Alt + X to stop."),
                    ForeColor=Subtle,Font=new Font("Segoe UI",10),Bounds=new Rectangle(D(20),D(62),D(380),D(96))};
                var prompt=new TextBox{Name="Question",ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=question,
                    BackColor=Surface,ForeColor=Color.White,Font=new Font("Segoe UI",10),BorderStyle=BorderStyle.None,
                    Bounds=new Rectangle(D(20),D(163),D(380),D(78))};
                var cancel=new Button{Text="Cancel",Name="Cancel",DialogResult=DialogResult.Cancel,Font=new Font("Segoe UI",10),
                    FlatStyle=FlatStyle.Flat,BackColor=Surface,Bounds=new Rectangle(D(125),D(259),D(115),D(38))};
                var allow=new Button{Text=act?"Run once":"Allow once",Name="AllowOnce",DialogResult=DialogResult.Yes,Font=new Font("Segoe UI",10,FontStyle.Bold),
                    FlatStyle=FlatStyle.Flat,BackColor=Blue,Bounds=new Rectangle(D(251),D(259),D(149),D(38))};
                dialog.Controls.AddRange(new Control[]{title,info,prompt,cancel,allow});
                dialog.AcceptButton=dialog.CancelButton=cancel;
                dialog.ActiveControl=cancel;
                reviewDialog=dialog;
                try {
                    var result=WindowState==FormWindowState.Minimized?dialog.ShowDialog():dialog.ShowDialog(this);
                    if(result!=DialogResult.Yes) {
                        Status("Cancelled","No screen was shared.");
                        return false;
                    }
                } finally {reviewDialog=null;}
            }
            if(!target.Same(Target.Capture())) SetForegroundWindow(target.Handle);
            target.Check();
            return true;
        }
        void HelpWindow()
        {
            using(var dialog=new Form{Text="JARVIS  ·  Commands",StartPosition=FormStartPosition.CenterParent,
                ClientSize=new Size(D(455),D(490)),BackColor=Night,ForeColor=Color.White,Icon=Icon,MinimizeBox=false}) {
                var guide=new RichTextBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,ReadOnly=true,BackColor=Night,ForeColor=Color.White,DetectUrls=false};
                dialog.Padding=new Padding(D(19)); dialog.Controls.Add(guide);
                var attach=new Button{Text=LocalAi.Present?"JARVIS  ·  On-device AI ready":"Local AI package missing",Height=D(42),Dock=DockStyle.Bottom,FlatStyle=FlatStyle.Flat,BackColor=Surface,Font=new Font("Segoe UI",10)};
                dialog.Controls.Add(attach);
                bool canTest=!continuousRequested && !active && !talking && !busy && speak.Checked && voice!=null;
                string selected=null;
                if(canTest) {
                    var tests=new TableLayoutPanel{Dock=DockStyle.Bottom,Height=D(126),ColumnCount=2,RowCount=3};
                    for(int i=0;i<2;i++) tests.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
                    for(int i=0;i<3;i++) tests.RowStyles.Add(new RowStyle(SizeType.Percent,100f/3));
                    var labels=new[]{"Test YouTube","Test Spotify","Test song","Test File Explorer","Test Word draft","Test Notepad draft"};
                    var phrases=new[]{"open YouTube","open Spotify","play any song in YouTube","open File Explorer",
                        "open Word and write hello world","open Notepad and type hello world"};
                    for(int i=0;i<phrases.Length;i++) {
                        var phrase=phrases[i];
                        var sample=new Button{Text=labels[i],Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,
                            BackColor=Blue,Font=new Font("Segoe UI",9.5f)};
                        sample.Click+=(s,e)=>{selected=phrase;dialog.DialogResult=DialogResult.Yes;};
                        tests.Controls.Add(sample,i%2,i/2);
                    }
                    dialog.Controls.Add(tests);
                }
                dialog.Controls.Add(new Label{Text=canTest?"Samples open apps or play music. Drafts write “hello world” in a new document without saving.":
                    "To run a sample, stop listening and enable spoken replies.",
                    Height=D(42),Dock=DockStyle.Bottom,ForeColor=Subtle,TextAlign=ContentAlignment.MiddleCenter,
                    Font=new Font("Segoe UI",9.5f)});
                attach.Click+=(s,e)=>{
                    if(LocalAi.Present) {
                        MessageBox.Show(dialog,"Say “Hey Jarvis, ask why the sky is blue” for a local answer. Use “Hey Jarvis, guide me through this window” for screen help. The AI starts only when needed.","JARVIS on this PC");
                        return;
                    }
                    MessageBox.Show(dialog,"Install the supported JARVIS package and local model as described in the Windows guide.","JARVIS");
                };
                string[,] rows={
                    {"Code Studio","Say “Hey Jarvis, write a Python program to add two numbers” or choose Code. Review the source before choosing Run once. Say “Run a program” to open an existing source file. Use Apps for installed desktop programs."},
                    {"Ask JARVIS and use the screen guide","Say “Hey Jarvis, ask what makes a rainbow” for a spoken answer. Say “Hey Jarvis, guide me through this window” while using another app. Approve one window-sharing request at a time. Keep that app in front."},
                    {"Getting started","Choose Test voice to hear a greeting. Enable Hey Jarvis, say “Hey Jarvis” and wait for “Yes?” or give the whole command at once. Ctrl + Alt + J listens once. Ctrl + Alt + X stops the microphone and speech."},
                    {"Use another app","Minimize JARVIS and bring your app to the front. Try “Hey Jarvis, describe this window”, “Hey Jarvis, preview click Home” or “Hey Jarvis, do this click Home”. Check the app and request before choosing Run once. Press Ctrl + Alt + X to stop."},
                    {"Open and search","Open Notepad, Calculator, Paint, File Explorer, Settings, Chrome, Edge or YouTube. Try “Search for …” or “Search YouTube for …”."},
                    {"Write and listen","Say “Open Word and write hello world” or “Open Notepad and type hello world”. For an existing document, focus the text field and say “Type hello world”. Review drafts before saving. Highlight text and say “Read selected text”."},
                    {"Control the active window","Say “Show numbers”, then “Hey Jarvis, click number three” within 25 seconds. You can also say “Click Home”, “Hide numbers”, “Scroll down” or “Scroll up”."},
                    {"Browser and music","Open Spotify. Play any song on YouTube. Play music, pause music, next song, previous song, volume up or down. Next tab, previous tab, new tab, go back or forward."},
                    {"Privacy","Ask sends only the question to your local model. Guide uses windows of the approved app. Close private documents in that app first. The local model stops when the request finishes."}};
                for(int i=0;i<rows.GetLength(0);i++){
                    guide.SelectionFont=new Font("Segoe UI",11,FontStyle.Bold);guide.SelectionColor=Accent;guide.AppendText(rows[i,0]+"\n");
                    guide.SelectionFont=new Font("Segoe UI",10);guide.SelectionColor=Color.White;guide.AppendText(rows[i,1]+"\n\n");
                }
                guide.Select(0,0); guide.ScrollToCaret();
                ShowInfo(()=>dialog.ShowDialog(this));
                if(canTest && selected!=null && dialog.DialogResult==DialogResult.Yes) TestSample(selected);
            }
        }
    }
}
