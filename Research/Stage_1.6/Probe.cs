using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    static void Above(Surface v){Check(Native.SetWindowPos(v.Handle,Z,0,0,0,0,0x13));Application.DoEvents();}
    sealed class Probe:IDisposable{
        [DllImport("Capture152.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int OpenProbe(IntPtr h,string key);
        [DllImport("Capture152.dll")]static extern int ReadProbe(out long stamp,Point[] pts,int n);
        [DllImport("Capture152.dll")]static extern void CloseProbe();
        public bool Direct;
        bool open;
        public Probe(Surface host){
            Check(SetProp(host.Handle,key,One));
            host.Show();Above(host);Check(DwmFlush()==0);
            Direct=false;
            int status=Direct?0:OpenProbe(host.Handle,key);
            open=!Direct && status==0;
            File.WriteAllText("probe",Direct?"visible":"wgc "+status);
        }
        public int Read(Point[] pts,out long stamp){
            stamp=0;
            if(!open)return 0;
            long t=Now();
            do{
                int code=ReadProbe(out stamp,pts,pts.Length);
                if(code<0){File.WriteAllText("captureError",code.ToString());return 0;}
                if(code>0)return code;
                System.Threading.Thread.Sleep(2);
            }while(Us(t)<18000 && Running());
            return 0;
        }
        public void Dispose(){if(open)CloseProbe();}
    }
}
