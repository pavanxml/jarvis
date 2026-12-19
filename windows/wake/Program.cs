using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Runtime.InteropServices;

// Offline acoustic checks. Accept 16-kHz PCM from the parent over an anonymous
// pipe. Return scores and timing only. This process never opens a device.
// Model format and transforms: https://github.com/dscripka/openWakeWord
try {
    NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, "onnxruntime.dll"));
    using var opts = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1, LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR };
    InferenceSession Load(string name) => new(Path.Combine(AppContext.BaseDirectory, name+".onnx"),opts);
    using var mel = Load("melspectrogram");
    using var embed = Load("embedding_model");
    using var wake = Load("hey_jarvis_v0.1");
    if(args.Contains("--check")) {
        foreach(var m in new[]{mel, embed, wake})
            Console.WriteLine(string.Join(", ",m.InputMetadata.Select(p=>p.Key+" "+string.Join("x",p.Value.Dimensions))));
        return 0;
    }
    static float[] Run(InferenceSession model,float[] data,params int[] shape) {
        var input = NamedOnnxValue.CreateFromTensor(model.InputMetadata.Keys.First(),new DenseTensor<float>(data,shape));
        using var output = model.Run(new[]{input});
        return output.First().AsTensor<float>().ToArray();
    }
    int span=wake.InputMetadata.First().Value.Dimensions[1];
    if(args.Contains("--stream")) {
        // Every 160 ms update two 80 ms embeddings. Retain only the context
        // for the next spectrogram and the keyword model's rolling window.
        const int step=2560;
        var packet=new byte[step*2+1];
        var history=new float[11840+step];
        var scaled=new float[history.Length];
        var inputs=new float[2*76*32];
        var rolling=new float[span*96];
        using var pipe=Console.OpenStandardInput();
        Console.WriteLine("ready");
        while(true) {
            int offset=0;
            while(offset<packet.Length) {
                int n=pipe.Read(packet,offset,packet.Length-offset);
                if(n==0)return 0;
                offset+=n;
            }
            if(packet[0]!=0) { Array.Clear(history); Array.Clear(rolling); }
            Array.Copy(history,step,history,0,history.Length-step);
            for(int i=0;i<step;i++) history[history.Length-step+i]=BitConverter.ToInt16(packet,1+2*i);
            float peak=1;
            foreach(float value in history) peak=Math.Max(peak,Math.Abs(value));
            float gain=Math.Clamp(22500f/peak,1,24);
            for(int i=0;i<history.Length;i++)scaled[i]=history[i]*gain;
            var fft=Run(mel,scaled,1,scaled.Length);
            for(int i=0;i<fft.Length;i++)fft[i]=fft[i]/10+2;
            for(int i=0;i<2;i++) Array.Copy(fft,fft.Length-(84-i*8)*32,inputs,i*76*32,76*32);
            var vectors=Run(embed,inputs,2,76,32,1);
            float probability=0;
            for(int i=0;i<2;i++) {
                Array.Copy(rolling,96,rolling,0,rolling.Length-96);
                Array.Copy(vectors,i*96,rolling,rolling.Length-96,96);
                probability=Math.Max(probability,Run(wake,rolling,1,span,96)[0]);
            }
            Console.WriteLine((int)(probability*1000));
        }
    }
    const int pad=24000;
    byte[] buffer=new byte[16000*2*6];
    int count=0;
    using(var src=Console.OpenStandardInput()) {
        while(count<buffer.Length) {
            int n=src.Read(buffer,count,buffer.Length-count);
            if(n==0)break;
            count+=n;
        }
    }
    if(count<3200 || count%2!=0)return 2;
    var waveform=new float[pad+count/2+6400];
    for(int i=0;i<count/2;i++) waveform[i+pad]=BitConverter.ToInt16(buffer,2*i);
    var spectrum=Run(mel,waveform,1,waveform.Length);
    for(int i=0;i<spectrum.Length;i++)spectrum[i]=spectrum[i]/10+2;
    int frames=(spectrum.Length/32-76)/8+1;
    var windows=new float[frames*76*32];
    for(int i=0;i<frames;i++)Array.Copy(spectrum,i*8*32,windows,i*76*32,76*32);
    var features=Run(embed,windows,frames,76,32,1);
    float best=0;
    int end=0;
    var chunk=new float[span*96];
    for(int i=0;i+span<=frames;i++) {
        Array.Copy(features,i*96,chunk,0,chunk.Length);
        float prob=Run(wake,chunk,1,span,96)[0];
        if(prob>best) {
            best=prob;
            end=(i+span-1)*80+760-pad/16;
        }
    }
    Console.WriteLine($"{(int)(best*1000)} {end}");
    return 0;
} catch(Exception ex) {
    if(args.Contains("--check"))Console.Error.WriteLine(ex.Message);
    return 1;
}
