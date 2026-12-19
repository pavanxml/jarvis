using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Jarvis
{
    // Read-only Core Audio diagnostics. No sound samples or device settings
    // are captured, stored or changed here.
    public sealed class AudioStatus
    {
        public string Name {get;private set;}
        public bool Muted {get;private set;}
        public int Percent {get;private set;}
        public bool Silent {get{return Muted || Percent==0;}}
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices
        {
            void EnumAudioEndpoints(int flow,int mask,out IntPtr endpoints);
            void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
        }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            void Activate(ref Guid iid,int context,IntPtr activationParams,[MarshalAs(UnmanagedType.IUnknown)]out object result);
            void OpenPropertyStore(int mode,out IntPtr store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
        }
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume
        {
            void Slot1();void Slot2();void Slot3();void Slot4();void Slot5();void Slot6();
            void GetMasterVolumeLevelScalar(out float value);
            void Slot8();void Slot9();void Slot10();void Slot11();void Slot12();
            void GetMute([MarshalAs(UnmanagedType.Bool)]out bool value);
        }
        public static AudioStatus Read(bool microphone,int role=0)
        {
            IDevices devices=null;
            IDevice device=null;
            object obj=null;
            try {
                devices=(IDevices)new Devices();
                devices.GetDefaultAudioEndpoint(microphone?1:0,role,out device);
                var iid=typeof(IVolume).GUID;
                device.Activate(ref iid,23,IntPtr.Zero,out obj);
                var volume=(IVolume)obj;
                float level; bool muted;
                volume.GetMasterVolumeLevelScalar(out level);
                volume.GetMute(out muted);
                string name=microphone?"Microphone":"Speakers";
                try {
                    string id; device.GetId(out id);
                    var path=@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\"+
                        (microphone?"Capture":"Render")+@"\"+id.Substring(id.LastIndexOf('{'))+@"\Properties";
                    name=Registry.GetValue(path,"{a45c254e-df1c-4efd-8020-67d146a850e0},14",name) as string ?? name;
                } catch {}
                return new AudioStatus{Name=name,Muted=muted,Percent=(int)Math.Round(level*100)};
            } catch(COMException) {return null;}
              catch(InvalidCastException) {return null;}
            finally {
                if(obj!=null) Marshal.ReleaseComObject(obj);
                if(device!=null) Marshal.ReleaseComObject(device);
                if(devices!=null) Marshal.ReleaseComObject(devices);
            }
        }
    }
}
