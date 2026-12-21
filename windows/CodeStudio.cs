using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Jarvis
{
    internal sealed class CodeStudio:Form
    {
        readonly TextBox prompt=new TextBox{MaxLength=500,AccessibleName="Describe your program"};
        readonly ComboBox language=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Language"};
        readonly RichTextBox editor=new RichTextBox{MaxLength=64000,AcceptsTab=true,WordWrap=false,DetectUrls=false,
            BorderStyle=BorderStyle.None,AccessibleName="Source code",Font=new Font("Consolas",11)};
        readonly TextBox input=new TextBox{Multiline=true,MaxLength=CodeRunner.MaxInput,ScrollBars=ScrollBars.Vertical,AccessibleName="Program input"};
        readonly RichTextBox output=new RichTextBox{ReadOnly=true,DetectUrls=false,BorderStyle=BorderStyle.None,
            AccessibleName="Program output",Font=new Font("Consolas",10.5f)};
        readonly Label status=new Label{AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Assistant.Accent};
        readonly Button generate=ActionButton("Generate",true),run=ActionButton("Run once",true),
            stop=ActionButton("Stop"),save=ActionButton("Save as"),load=ActionButton("Open file");
        readonly Action<string> speak;
        CancellationTokenSource work;
        bool dirty;
        static Button ActionButton(string text,bool primary=false)
        {
            var button=new Button{Text=text,AutoSize=false,FlatStyle=FlatStyle.Flat,BackColor=primary?Assistant.Blue:Assistant.Surface,
                ForeColor=Color.White,Cursor=Cursors.Hand};
            button.FlatAppearance.BorderSize=0;
            return button;
        }
        static Label LabelFor(string text)
        {
            return new Label{Text=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,
                ForeColor=Assistant.Subtle,UseMnemonic=false,AutoEllipsis=true};
        }
        public CodeStudio(string request,Action<string> say)
        {
            speak=say;
            Text="JARVIS  ·  Code Studio"; Name="CodeStudio";
            StartPosition=FormStartPosition.CenterScreen; BackColor=Assistant.Night;ForeColor=Color.White;
            Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            Size=new Size(Math.Min(930,area.Width),Math.Min(720,area.Height));
            MinimumSize=new Size(Math.Min(700,area.Width),Math.Min(480,area.Height));
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(14,10,14,14)};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int height in new[]{44,29,42,28,-67,29,-33,44})
                layout.RowStyles.Add(new RowStyle(height<0?SizeType.Percent:SizeType.Absolute,Math.Abs(height)));
            Controls.Add(layout);
            var head=new TableLayoutPanel{ColumnCount=4,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty};
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int width in new[]{140,100,100})head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
            var title=LabelFor("Code Studio");title.Font=new Font("Segoe UI",16,FontStyle.Bold);title.ForeColor=Color.White;
            language.Items.AddRange(Programming.Languages);
            language.SelectedIndex=Programming.Language(request);
            foreach(Control c in new Control[]{title,language,load,save}) {head.Controls.Add(c);c.Dock=DockStyle.Fill;}
            layout.Controls.Add(head,0,0);
            layout.Controls.Add(LabelFor("Describe a program  ·  Try “add two numbers” and enter 12 30 below"),0,1);
            var entry=new TableLayoutPanel{RowCount=1,ColumnCount=2,Dock=DockStyle.Fill,Margin=Padding.Empty};
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));entry.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,120));
            entry.Controls.Add(prompt);entry.Controls.Add(generate);
            prompt.Dock=generate.Dock=DockStyle.Fill;prompt.Margin=new Padding(3,7,8,3);
            layout.Controls.Add(entry,0,2);
            layout.Controls.Add(LabelFor("Source  ·  Review every line before running. Code can access your files and network."),0,3);
            layout.Controls.Add(editor,0,4);
            var io=new TableLayoutPanel{ColumnCount=2,RowCount=2,Dock=DockStyle.Fill,Margin=Padding.Empty};
            io.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));io.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,70));
            io.RowStyles.Add(new RowStyle(SizeType.Absolute,29));io.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            io.Controls.Add(LabelFor("Input  ·  Optional"),0,0);io.Controls.Add(LabelFor("Output"),1,0);
            io.Controls.Add(input,0,1);io.Controls.Add(output,1,1);
            layout.Controls.Add(io,0,5);layout.SetRowSpan(io,2);
            var footer=new TableLayoutPanel{ColumnCount=3,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int width in new[]{94,120})footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
            foreach(Control c in new Control[]{status,stop,run}){footer.Controls.Add(c);c.Dock=DockStyle.Fill;}
            layout.Controls.Add(footer,0,7);
            foreach(Control c in new Control[]{editor,input,output,prompt,language}) {
                c.BackColor=Assistant.Surface;c.ForeColor=Color.White;c.Dock=DockStyle.Fill;
            }
            editor.TextChanged+=(s,e)=>{dirty=true;if(work==null)UpdateState();};
            language.SelectedIndexChanged+=(s,e)=>UpdateState();
            generate.Click+=(s,e)=>Generate();
            prompt.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Generate();}};
            run.Click+=(s,e)=>RunOnce();
            stop.Click+=(s,e)=>Cancel();
            load.Click+=(s,e)=>OpenSource();
            save.Click+=(s,e)=>SaveSource();
            FormClosing+=(s,e)=>{
                if(work!=null){Cancel();e.Cancel=true;return;}
                if(e.CloseReason==CloseReason.UserClosing && !MayReplace())e.Cancel=true;
            };
            UpdateState();
            Shown+=(s,e)=>{
                if(request.Length==0 || Regex.IsMatch(request,@"^open (?:code editor|code studio)[.?!]?$",RegexOptions.IgnoreCase)) {
                    prompt.Focus();return;
                }
                if(Regex.IsMatch(request,@"^(?:run|open|load|edit)\b",RegexOptions.IgnoreCase)){OpenSource();return;}
                prompt.Text=request;
                if(!Regex.IsMatch(request,@"^(?:write|create|make|develop|build|generate)(?: and run)? (?:me )?(?:a |an |some )?(?:(?:python|java|java ?script|type ?script|c#|c sharp|go) )?(?:program|code|script|app|application)[.?!]*$",RegexOptions.IgnoreCase))Generate();
                else {prompt.SelectionStart=prompt.Text.Length;prompt.Focus();}
            };
        }
        internal void Cancel(){if(work!=null)work.Cancel();}
        void UpdateState()
        {
            bool ready=work==null;
            generate.Enabled=load.Enabled=language.Enabled=ready;
            stop.Enabled=!ready;input.ReadOnly=prompt.ReadOnly=editor.ReadOnly=!ready;
            bool source=editor.TextLength>0;
            save.Enabled=ready && source;
            bool runtime=CodeRunner.Runtime(language.SelectedIndex)!=null;
            run.Enabled=ready && source && runtime;
            if(ready)status.Text=runtime?"Ready  ·  "+Programming.Files[language.SelectedIndex]+"  ·  15 second limit":"Runtime missing  ·  You can still edit and save";
        }
        bool MayReplace()
        {
            return !dirty || editor.TextLength==0 || MessageBox.Show(this,"Discard unsaved code? Choose No to return and save a copy.",
                "JARVIS",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        }
        void OpenSource()
        {
            if(!MayReplace())return;
            using(var picker=new OpenFileDialog{Title="Open a trusted source file",Filter="Source files|*.py;*.js;*.java;*.cs;*.go;*.ts",RestoreDirectory=true}) {
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                try {
                    var index=Array.IndexOf(Programming.Extensions,Path.GetExtension(picker.FileName).ToLowerInvariant());
                    if(index<0 || new FileInfo(picker.FileName).Length>128000)throw new InvalidOperationException("Choose a small .py, .js, .java, .cs, .go or .ts file.");
                    var src=Programming.Clean(File.ReadAllText(picker.FileName,new UTF8Encoding(false,true)));
                    language.SelectedIndex=index;editor.Text=src;dirty=false;output.Clear();
                    status.Text="Opened a copy  ·  "+Path.GetFileName(picker.FileName);
                }catch(Exception error){Error(error);}
            }
        }
        void SaveSource()
        {
            int i=language.SelectedIndex;
            string ext=Programming.Extensions[i];
            using(var picker=new SaveFileDialog{Title="Save source code",Filter=Programming.Languages[i]+" source|*"+ext,
                DefaultExt=ext.Substring(1),FileName=Programming.Files[i],RestoreDirectory=true,OverwritePrompt=true}) {
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                try {
                    if(!String.Equals(Path.GetExtension(picker.FileName),ext,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Use the "+ext+" file extension.");
                    File.WriteAllText(picker.FileName,Programming.Clean(editor.Text),new UTF8Encoding(false));
                    dirty=false;status.Text="Saved  ·  "+Path.GetFileName(picker.FileName);
                }catch(Exception error){Error(error);}
            }
        }
        void Error(Exception error)
        {
            error=error.GetBaseException();
            status.Text=error is OperationCanceledException?"Stopped":"Couldn’t finish";
            output.Text=error is OperationCanceledException?"Cancelled.":error.Message;
        }
        async void Generate()
        {
            if(work!=null || !MayReplace())return;
            var request=prompt.Text.Trim();var i=language.SelectedIndex;
            var job=work=new CancellationTokenSource();
            UpdateState();status.Text="Writing on this PC…";output.Clear();
            try {
                var src=await Task.Run(()=>Programming.Generate(i,request,job.Token));
                job.Token.ThrowIfCancellationRequested();
                editor.Text=src;editor.Select(0,0);editor.ScrollToCaret();
                if(Programming.Example(i,"add two numbers")==src && input.TextLength==0)input.Text="12 30";
                work=null;UpdateState();status.Text="Draft ready  ·  Review before running";
                speak("Your program is ready for review.");
            }catch(Exception error){work=null;UpdateState();Error(error);}
            finally{job.Dispose();}
        }
        async void RunOnce()
        {
            if(work!=null || !run.Enabled)return;
            int i=language.SelectedIndex;
            string src;
            try {src=Programming.Clean(editor.Text);}catch(Exception error){Error(error);return;}
            string data=input.Text;
            if(MessageBox.Show(this,"Run the displayed "+Programming.Languages[i]+" program once on this PC?\n\n"+
                "Only run code you understand and trust. It runs under your Windows account and can change files or use the network.\n\n"+
                CodeRunner.Runtime(i),"JARVIS  ·  Review program",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            var job=work=new CancellationTokenSource();
            UpdateState();status.Text="Running…";output.Clear();
            try {
                var result=await Task.Run(()=>CodeRunner.Run(i,src,data,job.Token));
                job.Token.ThrowIfCancellationRequested();
                work=null;UpdateState();
                output.Text=result.Text.Length==0?"(no output)":result.Text;
                status.Text=result.Exit==0?"Finished  ·  Exit 0":"Program error  ·  Exit "+result.Exit;
                speak(result.Exit==0?"Program finished.":"Check the error in the output.");
            } catch(Exception error){work=null;UpdateState();Error(error);}
            finally{job.Dispose();}
        }
    }
}
