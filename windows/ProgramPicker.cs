using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Jarvis
{
    internal sealed class InstalledProgram
    {
        internal readonly string Name,Exe;
        InstalledProgram(string name,string path){Name=name;Exe=path;}
        public override string ToString(){return Name;}
        internal static bool IsLocalExe(string path)
        {
            return !String.IsNullOrWhiteSpace(path) && path.Length<1024 &&
                System.Text.RegularExpressions.Regex.IsMatch(path,@"^[a-zA-Z]:\\[^:*?""<>|\r\n]+\.exe$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                && !path.Contains(@"\..\") && !path.Contains(@"\.\") &&
                !path.Any(Char.IsControl) && new DriveInfo(path.Substring(0,1)).DriveType==DriveType.Fixed;
        }
        static void Add(Dictionary<string,InstalledProgram> items,string name,string file)
        {
            if(!IsLocalExe(file) || !File.Exists(file))return;
            string root=Path.GetFullPath(file);
            if(name.Any(Char.IsControl) || name.Length>130)return;
            if(!items.ContainsKey(root))items[root]=new InstalledProgram(name,root);
        }
        static IEnumerable<string> Shortcuts(string folder,int depth=0)
        {
            if(depth>6 || !Directory.Exists(folder))yield break;
            string[] links,dirs;
            try {
                if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)yield break;
                links=Directory.GetFiles(folder,"*.lnk");
                dirs=Directory.GetDirectories(folder);
            }catch(Exception){yield break;}
            foreach(var link in links)yield return link;
            foreach(var child in dirs)foreach(var link in Shortcuts(child,depth+1))yield return link;
        }
        internal static InstalledProgram[] List()
        {
            var items=new Dictionary<string,InstalledProgram>(StringComparer.OrdinalIgnoreCase);
            // Inspect only local Start menu links. Never run the link, its
            // arguments, working directory or a string taken from speech.
            dynamic shell=null;
            try {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach(var root in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms})
                foreach(string path in Shortcuts(Environment.GetFolderPath(root)).Take(600)) {
                    dynamic link=null;
                    try {
                        link=shell.CreateShortcut(path);
                        if(String.IsNullOrWhiteSpace((string)link.Arguments))
                            Add(items,Path.GetFileNameWithoutExtension(path),(string)link.TargetPath);
                    } catch(Exception) {} finally {if(link!=null)Marshal.ReleaseComObject(link);}
                }
            } catch(Exception) {} finally {if(shell!=null)Marshal.ReleaseComObject(shell);}
            foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}) {
                try {
                    using(var root=RegistryKey.OpenBaseKey(hive,view))
                    using(var apps=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths")) {
                        if(apps==null)continue;
                        foreach(var key in apps.GetSubKeyNames()) {
                            try {
                                using(var sub=apps.OpenSubKey(key)) {
                                    if(sub!=null)Add(items,Path.GetFileNameWithoutExtension(key),(sub.GetValue("") as string??"").Trim('"'));
                                }
                            }catch(Exception){}
                        }
                    }
                }catch(Exception){}
            }
            foreach(string program in new[]{"notepad","calculator","paint","file explorer","word","excel","powerpoint","outlook","visual studio code"})
                Add(items,program,Apps.Resolve(program));
            return items.Values.OrderBy(item=>item.Name,StringComparer.OrdinalIgnoreCase).ToArray();
        }
        internal static InstalledProgram Pick(string path)
        {
            if(!IsLocalExe(path) || !File.Exists(path))throw new InvalidOperationException("Select a local installed .exe file.");
            return new InstalledProgram(Path.GetFileNameWithoutExtension(path),Path.GetFullPath(path));
        }
        internal static InstalledProgram[] Search(InstalledProgram[] programs,string query)
        {
            var q=query.Trim();
            return programs.Where(p=>p.Name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0 ||
                Path.GetFileNameWithoutExtension(p.Exe).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        }
        internal static bool SingleMatch(string query,int count)
        {
            return !String.IsNullOrWhiteSpace(query) && count==1;
        }
        internal void Open()
        {
            if(!IsLocalExe(Exe) || !File.Exists(Exe)) throw new InvalidOperationException("The program is no longer installed.");
            using(var p=Process.Start(new ProcessStartInfo(Exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Exe)})){}
        }
    }

    internal sealed class ProgramPicker:Form
    {
        readonly ListBox list=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None,
            BackColor=Assistant.Surface,ForeColor=Color.White,AccessibleName="Installed desktop apps"};
        readonly Label path=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,ForeColor=Assistant.Subtle};
        readonly TextBox search=new TextBox{Dock=DockStyle.Fill,MaxLength=160,AccessibleName="Filter apps"};
        readonly Button open=new Button{Text="Open app",Dock=DockStyle.Right,Width=120,BackColor=Assistant.Blue,FlatStyle=FlatStyle.Flat};
        InstalledProgram[] programs=new InstalledProgram[0];
        internal InstalledProgram Selected;
        internal ProgramPicker(string query)
        {
            Text="JARVIS  ·  Installed apps";Name="ProgramPicker";Font=new Font("Segoe UI",10);
            StartPosition=FormStartPosition.CenterScreen;BackColor=Assistant.Night;ForeColor=Color.White;
            MinimumSize=new Size(470,330);Size=new Size(630,510);
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),RowCount=5,ColumnCount=1};
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int h in new[]{34,38,-1,72,40})grid.RowStyles.Add(new RowStyle(h<0?SizeType.Percent:SizeType.Absolute,h<0?100:h));
            Controls.Add(grid);
            grid.Controls.Add(new Label{Text="Find an installed app and check its location before opening.",Dock=DockStyle.Fill,ForeColor=Assistant.Accent});
            search.Text=query;grid.Controls.Add(search);grid.Controls.Add(list);grid.Controls.Add(path);
            var actions=new Panel{Dock=DockStyle.Fill};
            var browse=new Button{Text="Choose an EXE…",Dock=DockStyle.Left,Width=156,FlatStyle=FlatStyle.Flat,BackColor=Assistant.Surface};
            actions.Controls.Add(browse);actions.Controls.Add(open);grid.Controls.Add(actions);
            open.Enabled=false;path.Text="Finding Start menu apps…";
            list.SelectedIndexChanged+=(s,e)=>{
                var app=list.SelectedItem as InstalledProgram;open.Enabled=app!=null;
                path.Text=app==null?"Select an app.":app.Exe;
            };
            open.Click+=(s,e)=>Choose(list.SelectedItem as InstalledProgram);
            browse.Click+=(s,e)=>{
                using(var picker=new OpenFileDialog{Title="Choose a trusted installed program",Filter="Windows programs|*.exe",RestoreDirectory=true}) {
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    try{Choose(InstalledProgram.Pick(picker.FileName));}
                    catch(Exception error){path.Text=error.Message;}
                }
            };
            search.TextChanged+=(s,e)=>Filter();
            Shown+=async(s,e)=>{
                search.Focus();search.SelectAll();
                try{programs=await Task.Run(()=>InstalledProgram.List());if(!IsDisposed)Filter();}
                catch(Exception){if(!IsDisposed)path.Text="Couldn’t read the app list. Choose a trusted EXE.";}
            };
        }
        void Filter()
        {
            var matches=InstalledProgram.Search(programs,search.Text);
            list.BeginUpdate();
            list.Items.Clear();
            list.Items.AddRange(matches);
            list.ClearSelected();
            list.EndUpdate();
            open.Enabled=false;
            if(InstalledProgram.SingleMatch(search.Text,matches.Length))list.SelectedIndex=0;
            else if(matches.Length>0)path.Text="Select an app to review its location.";
            else path.Text="No matching desktop app. Change the name or choose a trusted EXE.";
        }
        void Choose(InstalledProgram app)
        {
            if(app==null)return;
            if(MessageBox.Show(this,"Open this program once?\n\n"+app.Name+"\n"+app.Exe,"JARVIS  ·  Review app",MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes) {
                Selected=app;DialogResult=DialogResult.OK;
            }
        }
    }
}
