using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Jarvis
{
    // Mono PCM, 16 kHz, 40 ms frames. Only keep a short lead-in and the current
    // phrase in memory. Adapt to room noise, not to the Windows volume slider.
    internal sealed class SpeechFrames
    {
        internal const int Samples=640;
        // Keep a natural pause between "open" and the app in one utterance.
        // Retain the same trailing audio for both speech decoders.
        internal const int EndFrames=32;
        const int TailFrames=17;
        internal const int SettleMs=1250-(EndFrames-TailFrames)*40;
        readonly Queue<short[]> lead=new Queue<short[]>();
        readonly List<short[]> frames=new List<short[]>();
        double floor=7;
        int strong,quiet,voiced,blocked,elapsed;
        // Use a low percentile to track even a fluctuating room or fan.
        // Only retain energy readings here, never audio from past phrases.
        readonly double[] levels=new double[50], ordered=new double[50];
        int levelCount,levelIndex;
        bool possibleReturn;
        public bool InSpeech {get{return frames.Count>0;}}
        public int Level {get;private set;}
        public double Gain {get;private set;}
        public bool TooLong {get;private set;}
        public void Reset()
        {
            lead.Clear();frames.Clear();quiet=strong=voiced=blocked=elapsed=0;TooLong=possibleReturn=false;
        }
        public void NewInput()
        {
            Reset();
            levelCount=levelIndex=Level=0;floor=7;
        }
        internal void BeginWake(short[][] history)
        {
            // A fresh segment already includes its original quiet lead-in.
            // Prepending earlier room noise can hide the start of "open".
            if(frames.Count>=20 && elapsed<=history.Length)return;
            // Keep the name and first syllables of the request even if the
            // normal sound gate started late or was already tracking noise.
            Reset();frames.AddRange(history);elapsed=frames.Count;voiced=5;
        }
        internal byte[] Push(short[] pcm)
        {
            TooLong=false;
            long sum=0,squares=0;
            foreach(int n in pcm){sum+=n;squares+=(long)n*n;}
            double rms=Math.Sqrt(Math.Max(0,squares/(double)pcm.Length-Math.Pow(sum/(double)pcm.Length,2)));
            levels[levelIndex]=rms;
            levelIndex=(levelIndex+1)%levels.Length;
            levelCount=Math.Min(levelCount+1,levels.Length);
            if(levelCount>=15 && levelIndex%5==0) {
                Array.Copy(levels,ordered,levelCount);
                Array.Sort(ordered,0,levelCount);
                double background=Math.Max(2,ordered[levelCount/4]);
                floor+=.55*(background-floor);
            }
            // The meter remains useful for quiet inputs which used to show 0%.
            Level=rms<2?0:Math.Min(100,(int)Math.Round(20*Math.Log10(rms/2+1)*1.35));
            bool above=rms>=Math.Max(12,floor*(InSpeech?2.1:2.8));
            if(blocked>0) { blocked--; return null; }
            if(!InSpeech) {
                if(!above) floor=.925*floor+.075*Math.Max(2,rms);
                lead.Enqueue(pcm);
                while(lead.Count>9) lead.Dequeue();
                strong=above?strong+1:0;
                if(strong<2) return null;
                frames.AddRange(lead);lead.Clear();voiced=strong;elapsed=frames.Count;
            } else {
                // One short impulse (e.g. a key press) during the trailing
                // pause cannot repeatedly postpone the end of the command.
                bool tentative=above && quiet>=4 && !possibleReturn;
                possibleReturn=tentative;
                if(tentative) above=false;
                // Low-energy parts of "Jarvis, open" can fall below the
                // room threshold. Preserve natural pauses up to 400 ms and
                // 160 ms on either side of longer gaps for soft syllables.
                if(above && quiet>10) frames.RemoveRange(frames.Count-quiet+4,quiet-8);
                frames.Add(pcm);
                elapsed++;
                if(above) { quiet=0; voiced++; } else quiet++;
            }
            if(elapsed>=500) {
                Reset();TooLong=true;blocked=8;floor=Math.Max(7,Math.Min(600,rms*.45));return null;
            }
            if(quiet<TailFrames || possibleReturn) return null;
            if(voiced<5) {Reset();return null;}
            if(quiet<EndFrames) return null;
            frames.RemoveRange(frames.Count-(EndFrames-TailFrames),EndFrames-TailFrames);
            int percent;
            var clip=Normalize(frames,out percent);
            Gain=percent/100.0;
            Reset();
            return clip;
        }
        static byte[] Normalize(List<short[]> blocks,out int percent)
        {
            int peak=1;
            foreach(var block in blocks) foreach(int value in block) peak=Math.Max(peak,Math.Abs(value));
            double gain=Math.Max(1,Math.Min(24,22500.0/peak));
            percent=(int)(gain*100);
            // Include quiet margins for the Windows end-of-phrase detector.
            var result=new byte[(blocks.Count+27)*Samples*2];
            int pos=Samples*2*3;
            foreach(var block in blocks) foreach(int value in block) {
                int sample=(int)(value*gain);
                result[pos++]=(byte)sample;
                result[pos++]=(byte)(sample>>8);
            }
            return result;
        }
    }

    internal sealed class Microphone : IDisposable
    {
        [StructLayout(LayoutKind.Sequential,Pack=2)]
        struct Format {public ushort Kind,Channels; public uint Rate,Bytes;public ushort Align,Bits,Extra;}
        [StructLayout(LayoutKind.Sequential)]
        struct Header {
            public IntPtr Data;
            public uint Length,Recorded;
            public IntPtr User;
            public uint Flags,Loops;
            public IntPtr Next,Reserved;
        }
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr device,uint index,ref Format format,IntPtr signal,IntPtr user,uint flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr device,IntPtr h,int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr device,IntPtr h,int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr device,IntPtr h,int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr device);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr device);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr device);
        readonly AutoResetEvent ready=new AutoResetEvent(false);
        readonly IntPtr[] headers=new IntPtr[12];
        readonly int size=Marshal.SizeOf(typeof(Header));
        IntPtr device;
        Thread reader;
        volatile bool ending;
        static void Check(int status) { if(status!=0) throw new InvalidOperationException("Windows microphone error "+status+"."); }
        public Microphone(Action<short[]> frame,Action lost)
        {
            try {
                var fmt=new Format{Kind=1,Channels=1,Rate=16000,Bytes=32000,Align=2,Bits=16};
                Check(waveInOpen(out device,UInt32.MaxValue,ref fmt,ready.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,0x50000));
                for(int i=0;i<headers.Length;i++) {
                    var p=headers[i]=Marshal.AllocHGlobal(size+SpeechFrames.Samples*2);
                    Marshal.StructureToPtr(new Header{Data=IntPtr.Add(p,size),Length=SpeechFrames.Samples*2},p,false);
                    Check(waveInPrepareHeader(device,p,size));
                    Check(waveInAddBuffer(device,p,size));
                }
                Check(waveInStart(device));
                reader=new Thread(()=>Read(frame,lost)){IsBackground=true,Name="JARVIS microphone"};
                reader.Start();
            } catch {Dispose();throw;}
        }
        void Read(Action<short[]> frame,Action lost)
        {
            int i=0;
            try {
                while(!ending) {
                    if(!ready.WaitOne(3500)) throw new TimeoutException();
                    while(!ending) {
                        var p=headers[i];
                        var h=(Header)Marshal.PtrToStructure(p,typeof(Header));
                        if((h.Flags&1)==0) break;
                        if(h.Recorded==0) throw new InvalidOperationException();
                        var data=new short[SpeechFrames.Samples];
                        Marshal.Copy(h.Data,data,0,Math.Min(data.Length,(int)h.Recorded/2));
                        Check(waveInAddBuffer(device,p,size));
                        i=(i+1)%headers.Length;
                        if(!ending) frame(data);
                    }
                }
            } catch { if(!ending) lost(); }
        }
        public void Dispose()
        {
            if(ending) return;
            ending=true; ready.Set();
            if(reader!=null && reader.IsAlive) reader.Join();
            if(device!=IntPtr.Zero) {
                waveInReset(device);
                foreach(var p in headers) if(p!=IntPtr.Zero) {
                    if(waveInUnprepareHeader(device,p,size)==0) Marshal.FreeHGlobal(p);
                }
                waveInClose(device);
                device=IntPtr.Zero;
            }
            ready.Dispose();
        }
    }
}
