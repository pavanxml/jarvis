using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Optional Indian English checks for short phrases and streaming wake cues.
// Only fixed decision labels leave this process, never a transcript.
internal static class Check
{
    const CallingConvention C=CallingConvention.Cdecl;
    const string Dll="libvosk.dll";
    [DllImport(Dll,CallingConvention=C)] static extern void vosk_set_log_level(int level);
    [DllImport(Dll,CallingConvention=C)] static extern IntPtr vosk_model_new(string directory);
    [DllImport(Dll,CallingConvention=C)] static extern void vosk_model_free(IntPtr model);
    [DllImport(Dll,CallingConvention=C)] static extern IntPtr vosk_recognizer_new(IntPtr model,float rate);
    [DllImport(Dll,CallingConvention=C)] static extern IntPtr vosk_recognizer_new_grm(IntPtr model,float rate,string grammar);
    [DllImport(Dll,CallingConvention=C)] static extern int vosk_recognizer_accept_waveform(IntPtr recognizer,byte[] bytes,int count);
    [DllImport(Dll,CallingConvention=C)] static extern IntPtr vosk_recognizer_final_result(IntPtr recognizer);
    [DllImport(Dll,CallingConvention=C)] static extern IntPtr vosk_recognizer_partial_result(IntPtr recognizer);
    [DllImport(Dll,CallingConvention=C)] static extern IntPtr vosk_recognizer_result(IntPtr recognizer);
    [DllImport(Dll,CallingConvention=C)] static extern void vosk_recognizer_reset(IntPtr recognizer);
    [DllImport(Dll,CallingConvention=C)] static extern void vosk_recognizer_free(IntPtr recognizer);
    const string Grammar="[\"hey jarvis\",\"hey jar vis\",\"hey jar vice\",\"open youtube\",\"open you tube\","+
        "\"please open\",\"open google\",\"open spotify\",\"open spot if i\",\"spot a fly\","+
        "\"play any song in youtube\",\"play any song on youtube\",\"play a song\",\"do not play\","+
        "\"hello\",\"do not open\",\"don't open\",\"stop\",\"cancel\",\"hey james\","+
        "\"hey john\",\"hey travis\",\"open whatsapp\",\"[unk]\"]";
    static string Transcribe(IntPtr model,byte[] pcm,int count,bool restricted)
    {
        var r=restricted?vosk_recognizer_new_grm(model,16000,Grammar):vosk_recognizer_new(model,16000);
        if(r==IntPtr.Zero) return "";
        try {
            if(vosk_recognizer_accept_waveform(r,pcm,count)<0) return "";
            string json=Marshal.PtrToStringAnsi(vosk_recognizer_final_result(r));
            var result=new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,string>>(json);
            return result["text"].Replace("jar vis","jarvis").Replace("jar vice","jarvis").Replace("you tube","youtube");
        } finally {vosk_recognizer_free(r);}
    }
    static string Decide(IntPtr model,byte[] pcm,int count)
    {
        const string launch=@"^hey jarvis (?:please )?open youtube$";
        string constrained=Transcribe(model,pcm,count,true);
        // These are candidates only. The parent must verify the wake sound
        // and an independent transcription before either can be acted on.
        if(Regex.IsMatch(constrained,@"^hey jarvis (?:please )?open spotify$"))return "spotify-candidate";
        if(Regex.IsMatch(constrained,@"^hey jarvis (?:vis )?(?:please )?play (?:any|a) song (?:in|on) youtube$"))return "song-candidate";
        if(constrained!="hey jarvis" && !Regex.IsMatch(constrained,launch)) return "none";
        // A small vocabulary can force ordinary speech into a near match.
        // Recheck against unrestricted English before accepting a request.
        string full=Transcribe(model,pcm,count,false);
        if(constrained=="hey jarvis")return full=="hey jarvis"?"wake":"none";
        if(Regex.IsMatch(full,launch))return "youtube";
        if(Regex.IsMatch(full,@"^(?:(?:hey job is|his job is|hey jarves) )?(?:please )?open youtube$"))
            return "possible";
        return "none";
    }
    // Scan live 160 ms blocks while the more expensive transcription runs.
    // A 1 only prioritizes a segment. It never authorizes an action.
    static int Stream(IntPtr model)
    {
        var r=vosk_recognizer_new_grm(model,16000,Grammar);
        if(r==IntPtr.Zero)return 1;
        try {
            var packet=new byte[5120];
            var parser=new JavaScriptSerializer();
            bool found=false;
            int blocks=0;
            using(var input=Console.OpenStandardInput()) {
                Console.WriteLine("ready");
                while(true) {
                    int reset=input.ReadByte();
                    if(reset<0)return 0;
                    for(int offset=0;offset<packet.Length;) {
                        int read=input.Read(packet,offset,packet.Length-offset);
                        if(read<=0)return 0;
                        offset+=read;
                    }
                    if(reset!=0 || blocks>=125) {
                        vosk_recognizer_reset(r);found=false;blocks=0;
                    }
                    int result=vosk_recognizer_accept_waveform(r,packet,packet.Length);
                    if(result<0)return 1;
                    blocks++;
                    var json=Marshal.PtrToStringAnsi(result==0?vosk_recognizer_partial_result(r):vosk_recognizer_result(r));
                    var words=parser.Deserialize<System.Collections.Generic.Dictionary<string,string>>(json)[result==0?"partial":"text"];
                    bool hit=!found && Regex.IsMatch(words,@"\bhey jar(?:vis| vis| vice)\b");
                    // A partial name is a hint to keep the complete audio
                    // check. Only the full wake phrase takes priority.
                    Console.WriteLine(hit?1:Regex.IsMatch(words,@"\bjar(?:vis| vis| vice)\b")?2:0);
                    found=result==0 && (found || hit);
                    if(result!=0)blocks=0;
                }
            }
        } finally {vosk_recognizer_free(r);}
    }
    static int Main(string[] args)
    {
        try {
            vosk_set_log_level(-1);
            var model=vosk_model_new("vosk-model-small-en-in-0.4");
            if(model==IntPtr.Zero)return 1;
            try {
                if(args.Length==1 && args[0]=="--check")return 0;
                if(args.Length==1 && args[0]=="--stream")return Stream(model);
                var data=new byte[8*32000];
                int count=0,n;
                using(var input=Console.OpenStandardInput())
                    while(count<data.Length && (n=input.Read(data,count,data.Length-count))>0)count+=n;
                if(count<16000 || count%2!=0)return 2;
                Console.WriteLine(Decide(model,data,count));
                return 0;
            } finally {vosk_model_free(model);}
        } catch(Exception) {return 1;}
    }
}
