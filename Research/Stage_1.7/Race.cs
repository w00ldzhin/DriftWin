using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

static partial class Program {
    // This observer never sends input. Timing and target choice are independent of rendering.
    sealed class Rays17 {
        public Partner Target;
        public Point ScreenPoint;
        public long Start;
        public volatile bool Finished;
        public Exception Failure;
        public void Read(){
            try{
                Check(SetThreadDpiAwarenessContext((IntPtr)(-4))!=Z);
                using(var log=new StreamWriter("rays.csv")){
                    log.WriteLine("t,end,hit,stable,cx,cy");
                    var rng=new Random(17017);
                    while(!Finished&&Us(Start)<12000000){
                        Thread.Sleep(rng.Next(1,19));
                        if(Finished)break;
                        Check(Target.ChildOK());
                        var position=Native.Rect(Target.H);
                        long t=Now();
                        bool hit=WindowFromPoint(ScreenPoint)==Target.Edit;
                        var actual=Native.Rect(Target.H);
                        log.WriteLine(String.Join(",",Relative(t,Start),Us(Start),Yes(hit),Yes(position==actual),
                            ScreenPoint.X-actual.Left,ScreenPoint.Y-actual.Top));
                    }
                }
            }catch(Exception e){Failure=e;}
        }
    }
    static void Race(Surface host,Partner[] apps,bool follow){
        var p=new Point(300,264);
        var screen=host.PointToScreen(p);
        var versions=new SceneSnapshot[180];
        using(var steps=new StreamWriter("steps.csv"))
        using(var probe=new Probe(host))
        using(var display=new Display(host,apps,'C')){
            PrepareBand(host,apps);
            Mask(host,p);
            apps[0].Move(host.PointToScreen(new Point(164,180)),host.Handle);
            Warm(display,Pose(1,0,1));
            steps.WriteLine("id,x,y,w,cx,cy,commit,read,seen,stamp,placed");
            var start=Now();
            var rays=new Rays17{Target=apps[0],ScreenPoint=screen,Start=start};
            var thread=new Thread(rays.Read){IsBackground=true};
            thread.Start();
            try{
                for(int k=0;k<versions.Length;k++){
                    Check(Running());Application.DoEvents();
                    double z=.78+.38*Math.Cos(.073*k);
                    var s=versions[k]=new SceneSnapshot(k+1,1,1,0,
                        p.X-440+(368-145-86*Math.Sin(.092*k))*z,
                        p.Y-303+(98-89-20*Math.Sin(.06*k))*z,z);
                    var intent=s.Client(0,p);
                    int placed=0;
                    Action<SceneSnapshot> place=delegate(SceneSnapshot f){
                        var origin=f.Place(0,p);
                        Check(host.ClientRectangle.Contains(new Rectangle(origin,new Size(360,196))));
                        apps[0].Move(host.PointToScreen(origin),host.Handle);placed=f.Id;
                    };
                    if(!follow)place(s);
                    display.Pan(s);long commit=display.Submit();
                    long stamp;int label;
                    Check(ReadJoint(out stamp,Marks(s),out label)>=0&&label<=s.Id);
                    long read=Now();
                    if(follow&&label>0)place(versions[label-1]);
                    var r=s.Rect(0);
                    steps.WriteLine(String.Join(",",s.Id,r.X,r.Y,r.Width,intent.X,intent.Y,Relative(commit,start),
                        Relative(read,start),label,Captured(stamp,start),placed));
                }
            }finally{rays.Finished=true;Check(thread.Join(900));}
            if(rays.Failure!=null)throw rays.Failure;
        }
    }
}
