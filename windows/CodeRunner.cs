using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Jarvis
{
    // Runs user-reviewed source, never an arbitrary shell command. A job limits
    // resource use and lifetime. Programs still run with the user's file access.
    internal static class CodeRunner
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Limits
        {
            public long ProcessTime,JobTime;
            public uint Flags;
            public UIntPtr MinWorking,MaxWorking;
            public uint ProcessCount;
            public UIntPtr Affinity;
            public uint Priority,Scheduling;
            public ulong ReadOps,WriteOps,OtherOps,ReadBytes,WriteBytes,OtherBytes;
            public UIntPtr ProcessMemory,JobMemory,PeakProcess,PeakJob;
        }
        [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr attributes,string name);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job,int type,ref Limits limits,int size);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        internal const int MaxOutput=24000;
        internal const int MaxInput=4096;
        internal sealed class Result
        {
            public int Exit;
            public string Text;
        }
        static string Find(string root,string pattern,string binary)
        {
            if(!Directory.Exists(root))return null;
            return Directory.EnumerateDirectories(root,pattern).OrderByDescending(p=>p)
                .Select(p=>Path.Combine(p,binary)).FirstOrDefault(File.Exists);
        }
        internal static string Runtime(int language)
        {
            string programs=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string exe=null;
            switch(language) {
                case 0:
                    exe=Find(Path.Combine(local,@"Programs\Python"),"Python3*","python.exe") ??
                        Find(programs,"Python3*","python.exe");
                    break;
                case 1: case 5: exe=Path.Combine(programs,@"nodejs\node.exe");break;
                case 2:
                    foreach(string folder in new[]{"Eclipse Adoptium","Java","Microsoft","Amazon Corretto"}) {
                        exe=Find(Path.Combine(programs,folder),"jdk*", @"bin\java.exe");
                        if(exe!=null)break;
                    }
                    break;
                case 3: exe=Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(),"csc.exe");break;
                case 4: exe=Path.Combine(programs,@"Go\bin\go.exe");break;
            }
            return File.Exists(exe)?exe:null;
        }
        internal static Result Run(int language,string code,string input,CancellationToken token,int timeoutMs=15000)
        {
            token.ThrowIfCancellationRequested();
            if(new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                throw new InvalidOperationException("Restart JARVIS without administrator privileges to run code.");
            string runtime=Runtime(language);
            if(runtime==null)throw new InvalidOperationException("Language tools not found. See the Windows guide.");
            if(input.Length>MaxInput)throw new InvalidOperationException("Use shorter input.");
            if(String.IsNullOrWhiteSpace(code) || Programming.Clean(code)!=code)
                throw new InvalidOperationException("Check the code for unsupported formatting.");
            string work=Path.Combine(Path.GetTempPath(),"Jarvis-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            string file=Path.Combine(work,Programming.Files[language]);
            string compiled=Path.Combine(work,"Program.exe");
            try {
                File.WriteAllText(file,code,new UTF8Encoding(false));
                string args=new[]{"-I -B -S -X utf8 main.py","main.js","-Xmx128m -XX:ActiveProcessorCount=2 -Dfile.encoding=UTF-8 Main.java",
                    "/nologo /noconfig /utf8output /codepage:65001 /out:Program.exe Program.cs",
                    "build -p 2 -buildvcs=false -o Program.exe main.go","--experimental-strip-types main.ts"}[language];
                if(language==3 || language==4) {
                    // Framework csc.exe uses cvtres.exe when linking the executable.
                    var compile=language==4?Launch(runtime,args,work,"",token,90000,6):
                        Launch(runtime,args,work,"",token,timeoutMs,2);
                    if(compile.Exit!=0)return compile;
                    runtime=compiled;args="";
                }
                return Launch(runtime,args,work,input,token,timeoutMs);
            } finally {
                // Delete only our own named files. Never walk a user program's output tree.
                try {File.Delete(file);if(language==3 || language==4)File.Delete(compiled);Directory.Delete(work,false);}
                catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
        static async Task Read(StreamReader stream,StringBuilder output)
        {
            var buffer=new char[1024];
            int count;
            while((count=await stream.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))!=0) {
                lock(output) {
                    if(output.Length+count>MaxOutput) {
                        output.Append(buffer,0,MaxOutput-output.Length);
                        throw new InvalidOperationException("Output exceeded 24,000 characters.");
                    }
                    output.Append(buffer,0,count);
                }
            }
        }
        static async Task Supply(Stream stream,string input)
        {
            using(stream) {
                if(input.Length==0)return;
                var data=Encoding.UTF8.GetBytes(input.EndsWith("\n")?input:input+"\n");
                try {await stream.WriteAsync(data,0,data.Length).ConfigureAwait(false);}
                catch(IOException) {} // A command may finish without reading its input.
            }
        }
        static Result Launch(string exe,string args,string dir,string input,CancellationToken token,int timeout,uint processes=1)
        {
            token.ThrowIfCancellationRequested();
            var start=new ProcessStartInfo(exe,args) {
                UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=dir,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            var env=start.EnvironmentVariables;
            env.Clear();
            env["SystemRoot"]=env["WINDIR"]=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            env["PATH"]=Path.GetDirectoryName(exe)+";"+Environment.SystemDirectory;
            env["TEMP"]=env["TMP"]=env["HOME"]=env["USERPROFILE"]=dir;
            if(Path.GetFileName(exe)=="go.exe") {
                env["GOCACHE"]=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"go-build");
                env["GOENV"]=env["GOPROXY"]=env["GOWORK"]=env["GO111MODULE"]="off";
                env["GOTOOLCHAIN"]="local";env["CGO_ENABLED"]="0";env["GOMAXPROCS"]="2";
            }
            var job=CreateJobObject(IntPtr.Zero,null);
            if(job==IntPtr.Zero)throw new InvalidOperationException("Couldn’t create the run limits.");
            using(var process=new Process{StartInfo=start}) {
                try {
                    // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE | ACTIVE_PROCESS | JOB_MEMORY
                    var limits=new Limits{Flags=0x2000|8|0x200,ProcessCount=processes,JobMemory=new UIntPtr(512u*1024*1024)};
                    if(!SetInformationJobObject(job,9,ref limits,Marshal.SizeOf(typeof(Limits))))
                        throw new InvalidOperationException("Windows could not set run limits.");
                    if(!process.Start())throw new InvalidOperationException("Couldn’t start the language runtime.");
                    if(!AssignProcessToJobObject(job,process.Handle) && !process.HasExited) {
                        process.Kill();
                        throw new InvalidOperationException("Windows could not supervise this program.");
                    }
                    var watch=Stopwatch.StartNew();
                    var output=new StringBuilder();
                    var stdout=Read(process.StandardOutput,output);
                    var stderr=Read(process.StandardError,output);
                    var stdin=Supply(process.StandardInput.BaseStream,input);
                    while(!process.WaitForExit(30)) {
                        token.ThrowIfCancellationRequested();
                        if(stdout.IsFaulted || stderr.IsFaulted)throw new InvalidOperationException("Program stopped. Too much output or an output error.");
                        if(watch.ElapsedMilliseconds>timeout)throw new TimeoutException("Program stopped at the time limit.");
                    }
                    token.ThrowIfCancellationRequested();
                    if(!Task.WhenAll(stdout,stderr,stdin).Wait(1500))throw new TimeoutException("Timed out reading the result.");
                    return new Result{Exit=process.ExitCode,Text=output.ToString().TrimEnd()};
                } finally {
                    CloseHandle(job);
                    try {if(!process.HasExited)process.WaitForExit(1500);} catch(InvalidOperationException) {}
                }
            }
        }
    }
}
