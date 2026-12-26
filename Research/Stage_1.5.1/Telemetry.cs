using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    const int StartTrace=0x8420,EndTrace=0x8421,SmokeEdge=0x8422;
    [StructLayout(LayoutKind.Sequential)]struct Device{
        public ushort page,usage;public uint flags;public IntPtr hwnd;
    }
    [StructLayout(LayoutKind.Sequential)]struct Header{
        public uint type,size;public IntPtr device,param;
    }
    [StructLayout(LayoutKind.Sequential)]struct Origin{public uint device,origin;}
    [DllImport("user32")]static extern bool GetCurrentInputMessageSource(out Origin info);
    [DllImport("user32")]static extern bool GetGUIThreadInfo(uint thread,ref Native.GuiInfo info);
    [DllImport("user32")]static extern bool RegisterRawInputDevices(Device[] devices,uint n,int bytes);
    [DllImport("user32")]static extern uint GetRawInputData(IntPtr handle,uint cmd,out Header header,ref uint bytes,uint headerBytes);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern uint GetRawInputDeviceInfo(IntPtr device,uint cmd,[In,Out]byte[] data,ref uint bytes);
    [DllImport("user32")]static extern bool RegisterTouchpadCapableThread(bool enable);
    static int Identity(IntPtr h,IntPtr a,IntPtr b){return h==a?1:h==b?2:h==Z?0:-1;}
    static Native.GuiInfo Gui(IntPtr h){
        var info=new Native.GuiInfo{size=Marshal.SizeOf(typeof(Native.GuiInfo))};
        int pid;uint thread=GetWindowThreadProcessId(h,out pid);
        if(thread==0 || !GetGUIThreadInfo(thread,ref info))info.size=0;
        return info;
    }
    static string RawClass(IntPtr h){
        uint n=(uint)Marshal.SizeOf(typeof(Header));Header hdr;
        if(GetRawInputData(h,0x10000005,out hdr,ref n,n)!=n)return "readError";
        if(hdr.device==Z)return "noHandle";
        if(hdr.type==0)return "mouse";
        if(hdr.type!=2)return "other";
        var data=new byte[32];data[0]=32;n=32;
        if(GetRawInputDeviceInfo(hdr.device,0x2000000b,data,ref n)==uint.MaxValue)return "unknown";
        return BitConverter.ToUInt16(data,20)==13 && BitConverter.ToUInt16(data,22)==5?"padHid":"other";
    }
    // Only accept input while one of the two marked windows owns the foreground.
    // Do not record paths or events that cross the outer edge of the experiment.
    sealed class Recorder:IDisposable{
        readonly IntPtr a,b,self;
        readonly StreamWriter log;
        readonly bool live;
        readonly int pidA,pidB;
        int n;
        public Recorder(IntPtr a,IntPtr b,IntPtr self,bool live){
            this.a=a;this.b=b;this.self=self;this.live=live;
            GetWindowThreadProcessId(a,out pidA);GetWindowThreadProcessId(b,out pidB);
            log=new StreamWriter(self==a?"a.csv":"b.csv");
            log.WriteLine("qpc,age,event,device,origin,raw,ex,ey,cx,cy,lx,ly,bx,by,hit,focus,capture,fg,held");
            File.WriteAllText(self==a?"rawA":"rawB",Register(false).ToString());
            if(!live)Register(true); // Capability probe only. Smoke never consumes physical events.
        }
        bool Register(bool stop){
            uint flags=stop?1u:0u;
            var h=stop?Z:self;
            Device[] devices={new Device{page=1,usage=2,flags=flags,hwnd=h},new Device{page=13,usage=5,flags=flags,hwnd=h}};
            return RegisterRawInputDevices(devices,2,Marshal.SizeOf(typeof(Device)));
        }
        public bool Scope(Point p){
            if(!live || n>=48000)return false;
            var fg=Native.GetForegroundWindow();
            if(fg!=a && fg!=b)return false;
            if(!Native.Owned(a,pidA)||!Native.Owned(b,pidB)||GetProp(a,key)!=One||GetProp(b,key)!=One)return false;
            var area=Native.Rect(a);
            if(!area.Contains(p)||!area.Contains(Cursor.Position))return false;
            return Identity(WindowFromPoint(p),a,b)>0&&Identity(WindowFromPoint(Cursor.Position),a,b)>0;
        }
        public void Record(ref Message m){
            int id=m.Msg;
            if(!live || !(id==255||id==533||id==31||(id>=512&&id<=517)||id==522||id==526||
                          (id>=581&&id<=583)||id==588))return;
            long q=Now();Origin origin;
            if(!GetCurrentInputMessageSource(out origin))origin=new Origin();
            var pt=Unpack(Native.GetMessagePos());var cursor=Cursor.Position;
            int age=unchecked(Environment.TickCount-(int)Native.GetMessageTime());
            if(!Scope(pt)||!Native.Rect(a).Contains(cursor))return;
            var rel=Unpack(m.LParam.ToInt64());
            if(id>=512&&id<=517){
                var msgPoint=Native.Rect(self).Location;msgPoint.Offset(rel);
                if(!Native.Rect(a).Contains(msgPoint))return;
            }else rel=Point.Empty;
            var dest=WindowFromPoint(pt);
            string raw=id==255?RawClass(m.LParam):"none";
            bool held=id>=512&&id<=517&&(m.WParam.ToInt64()&1)!=0;
            Write(q,age,id,origin,raw,pt,cursor,rel,dest,held);
        }
        public void Synthetic(int id,Point p,Point rel){
            if(!live)Write(Now(),0,id,new Origin(),"script",p,p,rel,WindowFromPoint(p),id!=514);
        }
        void Write(long q,int age,int id,Origin origin,string raw,Point p,Point cursor,Point rel,IntPtr dest,bool held){
            var root=Native.Rect(a);var r=Native.Rect(b);var info=Gui(self);
            log.WriteLine(String.Join(",",q,age,id,origin.device,origin.origin,raw,p.X-root.X,p.Y-root.Y,
                cursor.X-root.X,cursor.Y-root.Y,rel.X,rel.Y,r.X-root.X,r.Y-root.Y,Identity(dest,a,b),
                info.size==0?-2:Identity(info.focus,a,b),info.size==0?-2:Identity(info.capture,a,b),
                Identity(Native.GetForegroundWindow(),a,b),held?1:0));
            if((++n%64)==0||id==514)log.Flush();
        }
        public void Dispose(){if(live)Register(true);log.Dispose();}
    }
    sealed partial class Target{
        Recorder recorder;
        bool live;
        IntPtr host;
        partial void Observe(ref Message m,ref bool done){
            if(m.Msg==StartTrace){
                host=m.WParam;live=m.LParam!=Z;
                Check(GetProp(host,key)==One);
                recorder=new Recorder(host,Handle,Handle,live);Refresh();
                m.Result=One;done=true;return;
            }
            if(recorder==null)return;
            if(m.Msg==EndTrace){
                recorder.Dispose();recorder=null;m.Result=One;done=true;return;
            }
            if(m.Msg==SmokeEdge && !live){
                var point=Unpack(m.LParam.ToInt64());
                var local=PointToClient(point);
                recorder.Synthetic(m.WParam.ToInt32(),point,local);done=true;m.Result=One;return;
            }
            if(m.Msg==256 && m.WParam.ToInt64()==27)File.WriteAllText("exit","");
            recorder.Record(ref m);
        }
    }
}
