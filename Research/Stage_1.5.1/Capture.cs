using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static partial class Program {
    const int WgcRequest=0x8426;
    [DllImport("Capture151.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int OpenProbe(IntPtr h,string key);
    [DllImport("Capture151.dll")] static extern int ReadProbe(out long time);
    [DllImport("Capture151.dll")] static extern void CloseProbe();
    static void CaptureTrial(){
        var a=Screen.PrimaryScreen.WorkingArea;
        Place(new System.Drawing.Point(a.Left+80,a.Top+100));
        File.WriteAllText("wgc-armed","");
        Check(Ask(WgcRequest,Z,Z)==One);
        long start=Now();
        while(!File.Exists("captured")){
            Check(Us(start)<22000000&&Running()&&Valid());
            System.Threading.Thread.Sleep(20);
        }
    }
    sealed partial class Target {
        public void MeasureTexture(){
            bool opened=false;
            try{
                ChangeScene(4);
                long init=Now();
                int hr=OpenProbe(Handle,key);
                opened=hr==0;
                File.WriteAllText("capture-status",hr+","+Us(init));
                if(!opened)return;
                using(var w=new StreamWriter("capture.csv")){
                    w.WriteLine("phase,op,ordinal,color,elapsedUs,ageUs,sampleUs,ownedOverMarker");
                    int[] ops={4,3,4,1,3,4,0,3,4,3,1,4,3,0,4,3,4};
                    for(int j=0;j<ops.Length;j++){
                        if(!Running())break;
                        int op=ops[j];long start=Now();
                        ChangeScene(op);
                        int covered=popup!=null && popup.Visible && popup.Owner==this &&
                            popup.Bounds.Contains(PointToScreen(new System.Drawing.Point(180,21)))?1:0;
                        int n=0;
                        while(Us(start)<(j==0?700000:225000) && Running()){
                            Application.DoEvents();
                            long stamp,t=Now();
                            int color=ReadProbe(out stamp);
                            long cost=Us(t);
                            if(color==0){System.Threading.Thread.Sleep(4);continue;}
                            long age=(long)(Now()*1000000.0/Stopwatch.Frequency)-stamp/10;
                            w.WriteLine(String.Join(",",j,op,++n,color,Us(start),age,cost,covered));
                            if(color<0)return;
                            System.Threading.Thread.Sleep(3);
                        }
                        if(n==0)w.WriteLine(String.Join(",",j,op,0,0,Us(start),-1,-1,covered));
                        w.Flush();
                    }
                }
            }finally{
                if(opened)CloseProbe();
                if(popup!=null)ChangeScene(0);
                File.WriteAllText("captured","");
            }
        }
    }
}
