using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Jarvis
{
    // Keep wake detection independent of the endpoint timer and any queued
    // speech recognition. Reuse the same microphone. Never wait on the UI
    // thread for a model, a process or a pipe.
    internal sealed class WakeMonitor : IDisposable
    {
        internal sealed class Packet
        {
            public readonly byte[] Data=new byte[1+4*SpeechFrames.Samples*2];
            public long End;
        }
        readonly BlockingCollection<Packet> queue=new BlockingCollection<Packet>(4);
        readonly Queue<short[]> recent=new Queue<short[]>();
        readonly Action<long,int> receive;
        readonly string path;
        readonly object sync=new object();
        Process child;
        volatile bool stopped;
        Packet current;
        int count;
        long cursor,validFrom,processed,evidence;
        bool reset=true;
        public WakeMonitor(Action<long,int> receive,string worker=null)
        {
            this.receive=receive;
            path=worker??SpeechCheck.Detector;
            new Thread(Run){IsBackground=true,Name="JARVIS wake monitor"}.Start();
        }
        public void Clear()
        {
            recent.Clear();current=null;count=0;reset=true;validFrom=cursor+1;
        }
        // Only rule out background noise when the worker is caught up.
        // Reserve 2.4 seconds for quiet or uncertain wake sounds.
        public bool NoRecentCue {
            get {
                long end=Interlocked.Read(ref processed),hint=Interlocked.Read(ref evidence);
                return !stopped && end>=Math.Max(1,validFrom) && cursor-end<=8 &&
                    (hint<Math.Max(1,validFrom) || cursor-hint>60);
            }
        }
        public void Push(short[] block)
        {
            if(stopped) return;
            cursor++;
            recent.Enqueue(block);
            while(recent.Count>48) recent.Dequeue();
            if(current==null)current=new Packet();
            Buffer.BlockCopy(block,0,current.Data,1+count*SpeechFrames.Samples*2,SpeechFrames.Samples*2);
            if(++count<4)return;
            current.Data[0]=(byte)(reset?1:0);
            current.End=cursor;
            if(!queue.TryAdd(current)) { Clear();return; }
            reset=false;current=null;count=0;
        }
        public short[][] Take(long end)
        {
            if(stopped || end<validFrom || end>cursor || cursor-end>8) return null;
            return recent.ToArray();
        }
        internal static Process Open(string path)
        {
            var info=new ProcessStartInfo(path,"--stream") {
                WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            LocalAi.CleanEnvironment(info);
            return Process.Start(info);
        }
        void Run()
        {
            try {
                lock(sync) {
                    if(stopped) return;
                    child=Open(path);
                }
                child.BeginErrorReadLine();
                if(child.StandardOutput.ReadLine()!="ready")return;
                foreach(var packet in queue.GetConsumingEnumerable()) {
                    if(stopped)break;
                    child.StandardInput.BaseStream.Write(packet.Data,0,packet.Data.Length);
                    child.StandardInput.BaseStream.Flush();
                    int score;
                    if(!int.TryParse(child.StandardOutput.ReadLine(),out score))break;
                    if(score>=100 || (path==SpeechCheck.Regional && score!=0))
                        Interlocked.Exchange(ref evidence,packet.End);
                    Interlocked.Exchange(ref processed,packet.End);
                    // A softer match may prioritize a pending phrase. Only
                    // the independent, stricter checks can accept a command.
                    if(!stopped && ((score>=450 && score<=1000) || (path==SpeechCheck.Regional && score==1)))
                        receive(packet.End,score);
                }
            } catch(Exception) {
                // The offline whole-phrase checks remain active if this
                // optional helper is missing or interrupted.
            } finally {
                lock(sync) {
                    stopped=true;
                    if(child!=null) {
                        try{if(!child.HasExited)child.Kill();}catch{}
                        child.Dispose();child=null;
                    }
                }
            }
        }
        public void Dispose()
        {
            stopped=true;Clear();queue.CompleteAdding();
            lock(sync) {
                try { if(child!=null && !child.HasExited) child.Kill(); } catch {}
            }
        }
    }
}
