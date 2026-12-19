using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Jarvis
{
    // A separate, non-activating window keeps the current editor and selection
    // in focus. It follows the foreground monitor, not the mouse pointer.
    internal sealed class CompactBar : Form
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        readonly Font brand, body;
        readonly Action restore,stop;
        readonly ToolTip hint=new ToolTip();
        string caption="";
        int peak;
        bool hot,working;
        Point anchor;
        int offset,dragOrigin;
        Rectangle display;
        bool dragging,stopPressed,moved,off;
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get { var p=base.CreateParams; p.ExStyle|=0x08000000|0x80; return p; }
        }
        public CompactBar(Action restore,Action stop,Func<int,int> d)
        {
            this.restore=restore;this.stop=stop;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            TopMost=true; ShowInTaskbar=false; DoubleBuffered=true;
            ClientSize=new Size(d(304),d(40));
            BackColor=Assistant.Night; Cursor=Cursors.Hand;
            brand=new Font("Segoe UI",9.3f,FontStyle.Bold);
            body=new Font("Segoe UI",9.6f,FontStyle.Regular);
            using(var pill=Outline(0)) Region=new Region(pill);
            hint.SetToolTip(this,"Click to open JARVIS  ·  Drag sideways to move  ·  Ctrl + Alt + X to stop");
        }
        GraphicsPath Outline(float inset)
        {
            var path=new GraphicsPath();
            float diameter=Height-inset*2;
            path.AddArc(inset,inset,diameter,diameter,90,180);
            path.AddArc(Width-Height+inset,inset,diameter,diameter,270,180);
            path.CloseFigure();
            return path;
        }
        internal static Point Position(Rectangle area,Size size,int offset)
        {
            int available=Math.Max(0,area.Width-size.Width);
            return new Point(area.Left+Math.Max(0,Math.Min(available,available/2+offset)),area.Top+6);
        }
        void PlaceBar()
        {
            var foreground=GetForegroundWindow();
            Rectangle bounds=(foreground==IntPtr.Zero?Screen.FromPoint(Cursor.Position):Screen.FromHandle(foreground)).WorkingArea;
            if(bounds!=display) { display=bounds; offset=0; }
            var point=Position(bounds,Size,offset);
            if(Location!=point) Location=point;
        }
        public void UpdateView(string text,int volume,bool busy,bool micOff=false)
        {
            if(off!=micOff) {
                off=micOff;stopPressed=dragging=hot=false;
                hint.SetToolTip(this,off?"Open JARVIS to resume listening":"Click to open JARVIS  ·  Drag sideways to move  ·  Ctrl + Alt + X to stop");
            }
            if(caption!=text) {caption=text;AccessibleName="JARVIS · "+text;}
            working=busy;
            peak=Math.Max(peak-8,Math.Min(100,volume));
            PlaceBar();
            if(!Visible) Show();
            Invalidate();
        }
        internal static bool OnStop(Point point,Size size)
        {
            // The painted circle is smaller than the original rectangular hit area.
            double dx=point.X-(size.Width-size.Height*.5),dy=point.Y-size.Height*.5;
            return dx*dx+dy*dy<=size.Height*size.Height*.325*.325;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left) return;
            anchor=Cursor.Position;
            dragOrigin=offset;
            stopPressed=!off && OnStop(e.Location,ClientSize);
            dragging=off || e.X<Width-Height;
            moved=false;
            Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if((dragging || stopPressed) && (Math.Abs(Cursor.Position.X-anchor.X)>4 || Math.Abs(Cursor.Position.Y-anchor.Y)>4))
                moved=true;
            if(dragging) {
                int room=Math.Max(0,(display.Width-Width)/2);
                offset=Math.Max(-room,Math.Min(room,dragOrigin+Cursor.Position.X-anchor.X));
                PlaceBar();
            }
            hot=!off && !dragging && OnStop(e.Location,ClientSize);
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if(!Capture) dragging=stopPressed=false;
            base.OnMouseCaptureChanged(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot=false; }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left) return;
            bool open=dragging,clickedStop=stopPressed && !off && OnStop(e.Location,ClientSize);
            dragging=stopPressed=false;Capture=false;
            if(moved || !ClientRectangle.Contains(e.Location) || Math.Abs(Cursor.Position.X-anchor.X)>4 ||
                Math.Abs(Cursor.Position.Y-anchor.Y)>4) return;
            if(open) restore();
            else if(clickedStop) stop();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float s=Height/40f;
            Color accent=working?Color.FromArgb(171,157,255):Assistant.Accent;
            using(var fill=new LinearGradientBrush(ClientRectangle,Color.FromArgb(20,40,71),Assistant.Night,5f))
            using(var rim=new Pen(Color.FromArgb(135,accent),1.2f*s))
            using(var path=Outline(.8f*s)) { g.FillPath(fill,path); g.DrawPath(rim,path); }
            using(var p=new Pen(off?Assistant.Subtle:accent,2.1f*s)) {
                p.StartCap=p.EndCap=LineCap.Round;
                for(int i=0;i<5;i++){
                    float x=(15+i*4)*s;
                    float wave=(float)(.5+.5*Math.Sin(Environment.TickCount*.012+i*1.4));
                    float v=off?0:working?6:Math.Min(7,peak*.15f);
                    float h=s*(1.6f+(i%2)*2+v*wave);
                    g.DrawLine(p,x,Height/2-h,x,Height/2+h);
                }
            }
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g,"JARVIS",brand,new Rectangle((int)(38*s),0,(int)(60*s),Height),Color.White,flags);
            TextRenderer.DrawText(g,caption,body,new Rectangle((int)(103*s),0,(int)(158*s),Height),Color.FromArgb(212,229,255),flags);
            using(var p=new Pen(Assistant.Surface,1.5f*s)) g.DrawLine(p,95*s,12*s,95*s,28*s);
            if(off) {
                using(var p=new Pen(accent,2*s)) g.DrawLines(p,new[]{new PointF(Width-24*s,15*s),new PointF(Width-19*s,20*s),new PointF(Width-24*s,25*s)});
                return;
            }
            using(var b=new SolidBrush(hot?Color.FromArgb(158,55,72):Color.FromArgb(63,38,57))) g.FillEllipse(b,Width-33*s,7*s,26*s,26*s);
            using(var b=new SolidBrush(Color.FromArgb(255,143,153))) g.FillRectangle(b,Width-24*s,16*s,8*s,8*s);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){hint.Dispose();brand.Dispose();body.Dispose();}
            base.Dispose(disposing);
        }
    }
    internal sealed partial class Assistant
    {
        CompactBar compact;
        long stoppedBarUntil;
        void StopFromBar()
        {
            Stop("Stopped from the JARVIS bar. Choose Enable Hey Jarvis to resume.");
            stoppedBarUntil=clock.ElapsedMilliseconds+7000;
            UpdateBar();
        }
        string BarText(long now)
        {
            if(testingVoice) return "Sample · Mic off";
            if(Reconnecting) return "Reconnecting mic…";
            if(infoOpen && continuousRequested) return "Listening paused";
            if(busy) return heading.Text;
            if(talking) return greeting?"Yes?  ·  Listening":heading.Text=="Opening…"?barNote:"Speaking…";
            if(micMuted) return "Mic muted";
            if(streamingScore>0) return "Hey Jarvis · Listening";
            if(speechInProgress) return (listener.Awake?"Listening  ":"Hearing you  ")+orb.Level+"%";
            if(checking!=null) return "Checking words…";
            if(listener.Awake) {
                if(heading.Text=="Please repeat") return "Please repeat";
                if(listener.Text.Length>0) return listener.Text;
                return "Listening…";
            }
            if(signal.Text=="No mic signal") return "No mic signal";
            if(now<barUntil) return barNote;
            if(now<levelUntil) return "Mic  "+orb.Level+"%  ·  Say Hey Jarvis";
            return "Say “Hey Jarvis”";
        }
        void UpdateBar()
        {
            bool stopped=!active && !busy && !talking && !continuousRequested;
            if(!stopped) stoppedBarUntil=0;
            if((stopped && clock.ElapsedMilliseconds>=stoppedBarUntil) || reviewDialog!=null) {
                if(compact!=null && compact.Visible) compact.Hide();
                return;
            }
            if(compact==null || compact.IsDisposed)
                compact=new CompactBar(()=>{stoppedBarUntil=0; WindowState=FormWindowState.Normal; Activate();},StopFromBar,D);
            compact.UpdateView(stopped?"Mic off · Click to reopen":BarText(clock.ElapsedMilliseconds),active?orb.Level:0,busy||talking||checking!=null,stopped);
        }
    }
}
