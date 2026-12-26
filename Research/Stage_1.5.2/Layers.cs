using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    const int LayerCase=0x8455;
    sealed class Probe:IDisposable{
        [DllImport("Capture152.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int OpenProbe(IntPtr h,string key);
        [DllImport("Capture152.dll")]static extern int ReadProbe(out long stamp,Point[] pts,int n);
        [DllImport("Capture152.dll")]static extern void CloseProbe();
        public bool Direct;
        bool open;
        public Probe(Surface host){
            Check(SetProp(host.Handle,key,One));
            host.Show();Above(host);Check(DwmFlush()==0);
            Direct=Sentinel(host,host.PointToScreen(new Point(65,60)))==5;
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
    sealed partial class Target{
        readonly Surface[] windows=new Surface[4];
        public IntPtr LayersAction(int act,int k){
            if(act==7||act==8)return ExtraLayer(act==7);
            windows[0]=this;
            if(act==0 && k!=0){
                Check(windows[k]==null);
                var v=new Surface{Bounds=new Rectangle(Left+k*29,Top+k*12,360,196)};
                windows[k]=v;v.Show();Check(SetProp(v.Handle,key,One));
            }
            var f=windows[k];Check(!f.IsDisposed && GetProp(f.Handle,key)==One);
            switch(act){
                case 1:case 2:f.BackColor=act==1?Blue:Green;f.Refresh();break;
                case 3: SetFocus(f.Handle);return GetFocus()==f.Handle?One:Z;
                case 4:
                    Check(Native.SetWindowPos(f.Handle,windows[1-k].Handle,0,0,0,0,0x13));break;
                case 5: Check(k>0);f.Dispose();windows[k]=null;return One;
                case 6:
                    Check(File.Exists("crash-own-fixture"));
                    BeginInvoke(new Action(delegate{Environment.Exit(63);}));return One;
            }
            return f.Handle;
        }
    }
    static IntPtr Layer(int act,int k){return Ask(LayerCase,(IntPtr)act,(IntPtr)k);}
    sealed class Link:IDisposable{
        public IntPtr H,first,last;
        public Surface mid;
        public Link(Surface view,IntPtr h,bool bridge){
            H=h;
            if(!bridge){last=Register(view,h);return;}
            mid=new Surface{BackColor=Color.Black,Bounds=new Rectangle(view.Left+20,view.Top+20,360,196)};
            mid.Show();
            first=Register(mid,h);
            Draw(first,mid.ClientRectangle,"default");
            Check(Native.DwmRegisterThumbnail(view.Handle,mid.Handle,out last)==0);
        }
        public void Reset(Surface view,Rectangle r){
            var temp=new Link(view,H,mid!=null);
            Draw(temp.last,r,"default");
            Dispose();first=temp.first;last=temp.last;mid=temp.mid;
        }
        public void Dispose(){Drop(ref last);Drop(ref first);if(mid!=null)mid.Dispose();mid=null;}
    }
    static void Above(Surface host){
        Check(Native.SetWindowPos(host.Handle,Z,0,0,0,0,0x13));Application.DoEvents();
    }
    static bool InFront(IntPtr a,IntPtr b){
        // Query only relative order, never enumerate desktop windows.
        var ra=Native.Rect(a);var rb=Native.Rect(b);
        var pt=new Point(Math.Max(ra.X,rb.X)+5,Math.Max(ra.Y,rb.Y)+5);
        return WindowFromPoint(pt)==a;
    }
    static void Layers(int run){
        var a=Screen.PrimaryScreen.WorkingArea;
        Check(a.Width>=1400 && a.Height>=720);
        Place(new Point(a.Left+24,a.Top+45));
        using(var host=new Surface{Bounds=new Rectangle(a.Right-905,a.Top+45,880,606),BackColor=Orange})
        using(var probe=new Probe(host))
        using(var w=new StreamWriter("layers.csv"))
        using(var perf=new StreamWriter("cost.csv"))
        using(var proc=Process.GetCurrentProcess()){
            w.WriteLine("group,bridge,n,step,phase,sample,slot,width,want,color,elapsedUs,flushUs,apiUs,focused,zOk,covered,screen,captureAgeUs");
            perf.WriteLine("group,bridge,n,begin,end,elapsedUs,cpuUs,working,privateBytes,fixtureUs");
            for(int group=0;group<4;group++){
                int mode=(group+run-1)%4;
                bool bridge=mode%2!=0;
                int n=mode<2?1:4;
                var links=new Link[n];var boxes=new Rectangle[n];
                long t0=Now(),utc=DateTime.UtcNow.Ticks,cpu=proc.TotalProcessorTime.Ticks,other=owner.TotalProcessorTime.Ticks;
                try{
                    for(int k=0;k<n;k++)links[k]=new Link(host,Layer(0,k),bridge);
                    Above(host);
                    for(int step=0;step<34;step++){
                        Check(Valid()&&Running());
                        string phase="move";
                        int width=new[]{90,179,270,120,360,180,135,225,90,90,90,90}[step%12];
                        if(step==8||step==20){phase="popup";Ask(Change,One,Z);}
                        if(step==9||step==21){phase="dismiss";Ask(Change,Z,Z);}
                        if(step==10||step==22)phase="update";
                        if(step==11||step==23)phase="repair";
                        if(n==4 && (step==13||step==14)){
                            phase="z";Layer(4,step%2);
                        }
                        if(n==4 && (step==15||step==16)){
                            phase="focus";Layer(3,step%2);
                        }
                        if(n==4 && step==17){
                            phase="replace";links[3].Dispose();Layer(5,3);
                            links[3]=new Link(host,Layer(0,3),bridge);Above(host);
                        }
                        if(n==4 && (step==26||step==27))phase="overlap";
                        if(n==4 && step==28)phase="separate";
                        for(int k=0;k<n;k++){
                            int left=24+(k%2)*420+step*7%51;
                            int top=22+(k/2)*292+step*9%43;
                            boxes[k]=new Rectangle(left,top,width,(width*196+180)/360);
                            if(phase=="overlap"&&k==1)boxes[k]=boxes[0];
                        }
                        long start=Now();
                        for(int k=0;k<n;k++){
                            Check(Layer(1+(step+k)%2,k)==links[k].H);
                            if(phase=="repair" && k==0){links[k].Reset(host,boxes[k]);Above(host);}
                            Draw(links[k].last,boxes[k],"default");
                        }
                        long cost=Us(start);
                        for(int j=0;j<4;j++){
                            Application.DoEvents();long flush=Now();Check(DwmFlush()==0);long wait=Us(flush);
                            var info=Gui(source);
                            int z=phase=="z"?(InFront(links[1-step%2].H,links[step%2].H)?1:0):-1;
                            var pts=Array.ConvertAll(boxes,r0=>new Point(r0.Left+r0.Width/2,r0.Top+r0.Height/9));
                            long stamp;
                            int packed=probe.Read(pts,out stamp);
                            for(int k=0;k<n;k++){
                                var r=boxes[k];
                                var pt=host.PointToScreen(new Point(r.Left+r.Width/2,r.Top+r.Height/9));
                                int expected=phase=="popup" && k==0?3:1+(step+k)%2;
                                if(phase=="overlap"&&k<2)expected=1+(step+1)%2;
                                var v=links[k];
                                int covered=v.mid==null?-1:WindowFromPoint(v.mid.PointToScreen(new Point(180,60)))==host.Handle?1:0;
                                int color=probe.Direct?Sentinel(host,pt):(packed==0?-1:(packed>>(k*4))&15);
                                w.WriteLine(String.Join(",",group,bridge?1:0,n,step,phase,j,k,width,expected,color,Us(start),wait,cost,
                                    info.size==0?-1:info.focus==v.H?1:0,z,covered,probe.Direct?1:0,stamp==0?-1:Now()*1e6/Stopwatch.Frequency-stamp/10.0));
                            }
                        }
                    }
                    proc.Refresh();owner.Refresh();
                    perf.WriteLine(String.Join(",",group,bridge?1:0,n,utc,DateTime.UtcNow.Ticks,Us(t0),(proc.TotalProcessorTime.Ticks-cpu)/10,
                        proc.WorkingSet64,proc.PrivateMemorySize64,(owner.TotalProcessorTime.Ticks-other)/10));
                    w.Flush();perf.Flush();
                }finally{
                    foreach(var item in links)if(item!=null)item.Dispose();
                    if(Valid())for(int k=1;k<n;k++)Layer(5,k);
                }
            }
        }
    }
    static void Crash(){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=975&&area.Height>=570);
        Place(new Point(area.X+50,area.Y+86));
        using(var host=new Surface{Bounds=new Rectangle(area.Right-490,area.Y+65,430,315),BackColor=Orange})
        using(var probe=new Probe(host))
        using(var w=new StreamWriter("crash.csv")){
            var link=new Link(host,source,true);
            var r=new Rectangle(50,40,180,98);
            Draw(link.last,r,"default");Above(host);
            var p=host.PointToScreen(new Point(140,50));
            w.WriteLine("step,alive,color,exit,dropOuter,dropInner,screen");
            for(int i=0;i<14;i++){
                Check(Running());
                if(i==4){
                    File.WriteAllText("crash-own-fixture","");
                    Check(Layer(6,0)==One&&owner.WaitForExit(1800)&&owner.ExitCode==63&&!Valid());
                }
                int a=-1,b=-1;
                if(i==10){
                    a=Native.DwmUnregisterThumbnail(link.last);b=Native.DwmUnregisterThumbnail(link.first);
                    link.last=link.first=Z;link.Dispose();
                }
                Application.DoEvents();Check(DwmFlush()==0);
                long stamp;
                int color=probe.Direct?Sentinel(host,p):probe.Read(new[]{new Point(140,50)},out stamp);
                w.WriteLine(String.Join(",",i,Valid()?1:0,color,owner.HasExited?owner.ExitCode:0,a,b,probe.Direct?1:0));
            }
        }
    }
}
