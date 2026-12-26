using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program{
    [DllImport("Capture152.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int BindRoute(IntPtr host,IntPtr receiver,IntPtr mirror,int pid,string tag,int mode,int width,[In,Out]int[] status,out IntPtr route);
    [DllImport("Capture152.dll")] static extern int DropRoute(IntPtr route);
    sealed class ColorLayer:Surface{
        protected override CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x80000;return p;}
        }
    }
    sealed partial class Target{
        ColorLayer colorLayer;
        IntPtr ExtraLayer(bool create){
            if(!create){colorLayer.Dispose();colorLayer=null;return One;}
            colorLayer=new ColorLayer{Bounds=new Rectangle(Left,Top+210,360,196),BackColor=Green};
            Check(SetProp(colorLayer.Handle,key,One)&&Native.SetLayeredWindowAttributes(colorLayer.Handle,0,255,2));
            colorLayer.Show();colorLayer.Refresh();return colorLayer.Handle;
        }
    }
    sealed class Peer:IDisposable{
        readonly System.Threading.ManualResetEvent ready=new System.Threading.ManualResetEvent(false);
        readonly System.Threading.ManualResetEvent stop=new System.Threading.ManualResetEvent(false);
        readonly System.Threading.Thread thread;
        public IntPtr H;
        public Peer(Rectangle bounds){
            thread=new System.Threading.Thread(new System.Threading.ThreadStart(delegate{
                Check(SetThreadDpiAwarenessContext((IntPtr)(-4))!=Z);
                using(var f=new ColorLayer{Bounds=bounds,BackColor=Green}){
                    H=f.Handle;Check(SetProp(H,key,One)&&Native.SetLayeredWindowAttributes(H,0,255,2));
                    f.Show();f.Refresh();ready.Set();
                    while(!stop.WaitOne(3)&&Running())Application.DoEvents();
                }
            }));
            thread.IsBackground=true;thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();Check(ready.WaitOne(2000));
        }
        public void Dispose(){stop.Set();Check(thread.Join(1200));ready.Dispose();stop.Dispose();}
    }
    static void Direct(int run,bool controls=false){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=975&&area.Height>=570);
        Place(new Point(area.X+50,area.Y+55));
        var before=Native.Rect(source);
        using(var host=new Surface{Bounds=new Rectangle(area.Right-490,area.Y+65,430,315),BackColor=Orange})
        using(var probe=new Probe(host))
        using(var local=controls?new ColorLayer{Bounds=before,BackColor=Green}:null)
        using(var peer=controls?new Peer(before):null)
        using(var w=new StreamWriter(controls?"peers.csv":"direct.csv")){
            if(controls){
                Check(SetProp(local.Handle,key,One)&&Native.SetLayeredWindowAttributes(local.Handle,0,255,2));
                local.Show();local.Refresh();
                int ignored;Check(GetWindowThreadProcessId(local.Handle,out ignored)!=GetWindowThreadProcessId(peer.H,out ignored));
            }
            w.WriteLine("kind,mode,width,surface,drag,wheel,commit,bind,drop,first,last,reads,sameRect,bindUs,screen");
            IntPtr edit=Ask(ControlCase,Z,One);
            IntPtr layered=Ask(LayerCase,(IntPtr)7,Z);
            int width=new[]{90,270,360}[run-1];
            for(int k=controls?5:0;k<(controls?8:5);k++)for(int m=k<3?1:0;m<=(k<3?5:k>=5?3:0);m++){
                Check(Running()&&Valid()&&Child(edit,1));
                var dest=k==0?host.Handle:k==2?edit:k==4||k==7?layered:k==5?local.Handle:k==6?peer.H:source;
                int pid=k==0||k==5||k==6?Process.GetCurrentProcess().Id:owner.Id;
                IntPtr mirror=m==0?dest:Z;
                Check(Native.Owned(dest,pid)&&GetProp(dest,key)==One);
                int[] status={1,1,1,1};
                IntPtr route;
                long start=Now();
                int bind=BindRoute(host.Handle,dest,mirror,pid,key,m,width,status,out route);
                long cost=Us(start);
                int first=0,last=0,reads=0,drop=1;
                try{
                    var pts=new[]{new Point(24+width/4,39),new Point(24+width*3/4,39)};
                    for(int i=0;i<5 && bind==0;i++){
                        Application.DoEvents();Check(Running()&&Valid()&&DwmFlush()==0);
                        long stamp;
                        int pair=probe.Read(pts,out stamp);
                        if(probe.Direct){
                            int a=Sentinel(host,host.PointToScreen(pts[0])),b=Sentinel(host,host.PointToScreen(pts[1]));
                            pair=a>0&&b>0?a+16*b:0;
                        }else if(stamp/10.0<start*1e6/Stopwatch.Frequency)pair=0;
                        if(pair!=0){reads++;first=pair&15;last=pair>>4;}
                    }
                }finally{if(route!=Z)drop=DropRoute(route);}
                Check(Valid());
                w.WriteLine(String.Join(",",k,m,width,status[0],status[1],status[2],status[3],bind,drop,first,last,reads,Native.Rect(source)==before?1:0,cost,probe.Direct?1:0));
                w.Flush();
                Check(drop>=0);
            }
            Ask(LayerCase,(IntPtr)8,Z);Ask(ControlCase,(IntPtr)5,Z);
        }
    }
}
