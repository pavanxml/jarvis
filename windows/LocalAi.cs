using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Jarvis
{
    // The model is loaded per request on this small-memory PC. It listens on
    // loopback with an ephemeral key and is released even if a request fails.
    internal sealed class LocalAi : IDisposable
    {
        internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Jarvis");
        internal static readonly string Client=Path.Combine(Root,@"Freefall\PFiles64\Freefall\bin\freefall-windows.exe");
        static readonly string Server=Path.Combine(Root,@"llama\llama-server.exe");
        static readonly string Models=Path.Combine(Root,"AI");
        const string Model="Qwen3VL-2B-Instruct-Q4_K_M.gguf", Projector="mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf";
        const string ClientHash="B1505A9DB8569E5C6E1ABA9F542B2EE6A3ED99A486B2D28CBAB2E93AAF421C2B";
        const string ServerHash="6A4DDFBFD79C64297DF957D0CB8B7E5D51EF626B3594A0330B34486FA1B63552";
        readonly string key=Guid.NewGuid().ToString("N");
        readonly string url="http://127.0.0.1:"+Port();
        Process server;

        public static bool Present {
            get {
                return File.Exists(Client) && File.Exists(Server) &&
                    File.Exists(Path.Combine(Models,Model)) && File.Exists(Path.Combine(Models,Projector));
            }
        }
        static void Verify(string file,string expected)
        {
            using(var sha=SHA256.Create())
            using(var stream=File.OpenRead(file))
                if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=expected)
                    throw new InvalidOperationException("The installed AI program changed. Verify its version before use.");
        }
        internal static int Port()
        {
            var listener=new TcpListener(IPAddress.Loopback,0);
            try {listener.Start(); return ((IPEndPoint)listener.LocalEndpoint).Port;}
            finally {listener.Stop();}
        }
        internal static void CleanEnvironment(ProcessStartInfo psi)
        {
            var keys=new List<string>();
            foreach(string name in psi.EnvironmentVariables.Keys) {
                string n=name.ToUpperInvariant();
                if(n.StartsWith("LLAMA_") || n.StartsWith("FREEFALL_") || n.EndsWith("_API_KEY") ||
                    n.EndsWith("_TOKEN") || n.EndsWith("_PROXY") || n.StartsWith("PYTHON") || n.StartsWith("HF_"))
                    keys.Add(name);
            }
            foreach(string name in keys) psi.EnvironmentVariables.Remove(name);
            psi.EnvironmentVariables["NO_PROXY"]="127.0.0.1,localhost";
        }
        public void Configure(ProcessStartInfo client)
        {
            Verify(Client,ClientHash);
            CleanEnvironment(client);
            var env=client.EnvironmentVariables;
            // Do not import an unrelated Freefall installation's configuration.
            env["USERPROFILE"]=Models;
            env["HOME"]=Models;
            env["FREEFALL_PROVIDER"]="openai-compatible:qwen3-vl";
            env["FREEFALL_OPENAI_COMPATIBLE_BASE_URL"]=url+"/v1";
            env["OPENAI_COMPATIBLE_API_KEY"]=key;
            env["FREEFALL_DECIDER"]="local";
            env["FREEFALL_STT"]="off";
            env["FREEFALL_APP_NOTES"]="false";
            env["FREEFALL_MAX_TURNS"]="3";
            env["FREEFALL_MAX_TOKENS"]="180";
            env["FREEFALL_DRIVE_ALLOWED"]="false";
            env["FREEFALL_POINTER"]="";
        }
        HttpWebRequest Request(string path,int timeout)
        {
            var request=(HttpWebRequest)WebRequest.Create(url+path);
            request.Proxy=null;
            request.AllowAutoRedirect=false;
            request.Timeout=timeout;
            request.ReadWriteTimeout=timeout;
            request.KeepAlive=false;
            request.Headers[HttpRequestHeader.Authorization]="Bearer "+key;
            return request;
        }
        public void Start(bool vision,CancellationToken token)
        {
            if(!Present) throw new InvalidOperationException("The local AI package is missing. See the Windows guide.");
            Verify(Server,ServerHash);
            token.ThrowIfCancellationRequested();
            var psi=new ProcessStartInfo(Server) {
                Arguments="--host 127.0.0.1 --port "+new Uri(url).Port+" --offline --no-webui --log-disable --no-warmup --alias qwen3-vl"+
                    " -t 2 -tb 3 -c "+(vision?"8192":"2048")+" -b 512 -ub 128 -np 1 --temp 0 -m "+Model+
                    (vision?" --seed 42 --mmproj "+Projector+" --no-mmproj-offload --image-max-tokens 512":" --no-mmproj"),
                WorkingDirectory=Models,UseShellExecute=false,CreateNoWindow=true
            };
            CleanEnvironment(psi);
            psi.EnvironmentVariables["LLAMA_API_KEY"]=key;
            server=Process.Start(psi);
            var timer=Stopwatch.StartNew();
            while(!server.HasExited && timer.Elapsed.TotalSeconds<120) {
                token.ThrowIfCancellationRequested();
                try {
                    using(var response=(HttpWebResponse)Request("/v1/models",1800).GetResponse())
                    using(var reader=new StreamReader(response.GetResponseStream())) {
                        if(response.StatusCode==HttpStatusCode.OK && reader.ReadToEnd().Contains("qwen3-vl") && !server.HasExited) return;
                    }
                } catch(WebException e) { if(e.Response!=null) e.Response.Dispose(); }
                token.WaitHandle.WaitOne(300);
            }
            throw new InvalidOperationException("The local model couldn’t start. Check memory and disk space.");
        }
        public string Ask(string question,CancellationToken token)
        {
            return Complete("You are JARVIS, an on-device assistant. Introduce yourself only as JARVIS. Answer in at most three short plain sentences. You cannot access live information or take actions. If unsure, say so.",question,120,token);
        }
        public string Draft(string language,string request,CancellationToken token)
        {
            var prompt="Write a complete, small single-file console program in "+language+
                ". Return only source code without markdown or explanations. Use standard libraries only. "+
                "Use example values unless the request requires standard input. Print the result. "+
                "Do not access files, networks, environment variables, system commands or subprocesses. "+
                "Do not include installation commands. Keep it under 40 lines.";
            return Complete(prompt,request,640,token);
        }
        string Complete(string system,string question,int limit,CancellationToken token)
        {
            if(!Input.ValidText(question)) throw new InvalidOperationException("Use one short question.");
            token.ThrowIfCancellationRequested();
            var json=new JavaScriptSerializer();
            var body=Encoding.UTF8.GetBytes(json.Serialize(new {
                model="qwen3-vl", temperature=0, max_tokens=limit,
                messages=new[]{new {role="system",content=system},
                               new {role="user",content=question}}
            }));
            var request=Request("/v1/chat/completions",limit>120?300000:150000);
            request.Method="POST";
            request.ContentType="application/json; charset=utf-8";
            request.ContentLength=body.Length;
            using(token.Register(request.Abort)) {
                using(var stream=request.GetRequestStream()) stream.Write(body,0,body.Length);
                using(var response=request.GetResponse())
                using(var reader=new StreamReader(response.GetResponseStream())) {
                    var answer=json.Deserialize<Completion>(reader.ReadToEnd());
                    if(limit>120 && answer.choices[0].finish_reason=="length")
                        throw new InvalidOperationException("The program was too long. Ask for a smaller example.");
                    string text=answer.choices[0].message.content.Trim();
                    if(text.Length==0) throw new InvalidOperationException("No answer received. Try a shorter question.");
                    return text;
                }
            }
        }
        public sealed class Completion { public Answer[] choices {get;set;} }
        public sealed class Answer { public AnswerText message {get;set;} public string finish_reason {get;set;} }
        public sealed class AnswerText { public string content {get;set;} }
        public void Dispose()
        {
            if(server==null) return;
            try { if(!server.HasExited) {server.Kill(); server.WaitForExit(3000);} }
            catch(InvalidOperationException) {}
            finally {server.Dispose(); server=null;}
        }
    }
}
