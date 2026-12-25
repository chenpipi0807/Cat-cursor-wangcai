using System;
using System.IO;
using System.Runtime.InteropServices;

namespace WangCai
{
    // Optional local WAVs. No downloads, microphone, system volume changes or keyboard hooks.
    internal sealed class PetSound : IDisposable
    {
        bool enabled=true,purring;
        double last=-1;
        readonly Track[] tracks=new Track[3];
        public bool Enabled {get{return enabled;}set{enabled=value;if(!value)Stop();}}
        public PetSound(){
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Sounds");
#if MAC
            if(!Directory.Exists(dir))dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","Resources","Sounds");
#endif
            string[] names={"pat","pats","purr"};
            for(int i=0;i<3;i++){
                string file=Path.Combine(dir,names[i]+".wav");
                if(File.Exists(file))tracks[i]=new Track(file,"wc"+i);
            }
        }
        public bool Ready {get{return Array.TrueForAll(tracks,a=>a!=null && a.Loaded);}}
        public void Tick(Pose pose,int pressed,bool rumble,bool stopped){
            if(!enabled)return;
            if(stopped){Stop();return;}
            if(pressed!=0 && pose.Time-last>.075){
                last=pose.Time;Track tap=tracks[pressed==1?0:1]??tracks[0];
                if(tap!=null)tap.Play();
            }
            if(purring==rumble)return;
            purring=rumble;
            if(tracks[2]!=null){if(rumble)tracks[2].Play();else tracks[2].Stop();}
        }
        void Stop(){purring=false;foreach(Track t in tracks)if(t!=null)t.Stop();}
        public void Dispose(){foreach(Track t in tracks)if(t!=null)t.Dispose();}
        sealed class Track:IDisposable
        {
            public readonly bool Loaded;
#if MAC
            const string objc="/usr/lib/libobjc.A.dylib";
            [DllImport(objc)]static extern IntPtr objc_getClass(string name);
            [DllImport(objc)]static extern IntPtr sel_registerName(string name);
            [DllImport(objc,EntryPoint="objc_msgSend")]static extern IntPtr Send(IntPtr obj,IntPtr op);
            [DllImport(objc,EntryPoint="objc_msgSend")]static extern IntPtr Text(IntPtr obj,IntPtr op,[MarshalAs(UnmanagedType.LPUTF8Str)]string value);
            [DllImport(objc,EntryPoint="objc_msgSend")]static extern IntPtr Init(IntPtr obj,IntPtr op,IntPtr path,byte byReference);
            [DllImport(objc,EntryPoint="objc_msgSend")]static extern void Volume(IntPtr obj,IntPtr op,float volume);
            readonly IntPtr sound;
            public Track(string path,string alias){
                IntPtr file=Text(objc_getClass("NSString"),sel_registerName("stringWithUTF8String:"),path);
                sound=Init(Send(objc_getClass("NSSound"),sel_registerName("alloc")),sel_registerName("initWithContentsOfFile:byReference:"),file,0);
                Loaded=sound!=IntPtr.Zero;if(Loaded)Volume(sound,sel_registerName("setVolume:"),.48f);
            }
            public void Play(){if(Loaded){Stop();Send(sound,sel_registerName("play"));}}
            public void Stop(){if(Loaded)Send(sound,sel_registerName("stop"));}
            public void Dispose(){if(Loaded){Stop();Send(sound,sel_registerName("release"));}}
#else
            [DllImport("winmm.dll",CharSet=CharSet.Unicode)]static extern uint mciSendString(string command,IntPtr result,int size,IntPtr callback);
            readonly string name;
            static uint Command(string cmd){return mciSendString(cmd,IntPtr.Zero,0,IntPtr.Zero);}
            public Track(string path,string alias){
                name=alias;
                Loaded=Command("open \""+path+"\" type waveaudio alias "+name)==0;
            }
            public void Play(){if(Loaded)Command("play "+name+" from 0");}
            public void Stop(){if(Loaded)Command("stop "+name);}
            public void Dispose(){if(Loaded)Command("close "+name);}
#endif
        }
    }
}
