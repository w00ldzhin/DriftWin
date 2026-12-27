using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    [DllImport("Capture152.dll")]static extern int ReadJoint(out long time,Point[] pts,out int seen);
    [DllImport("Scene17.dll")]static extern int GlobalTiming(out long display,out long blank);
    static void Continuous(Canvas17 host,Partner[] apps,bool live,bool fenced,bool joined,bool paced){
        PrepareBand(host,apps);
        using(var log=new StreamWriter("motion.csv"))
        using(var route=new Route())
        using(var probe=new Probe(host))
        using(var display=new Display(host,apps,'C')){
            var timeline=new Timeline();
            var cam=host.Camera;
            bool registered=false;ScopedInput raw=null;
            long start=Now();
            try{
                Warm(display,Pose(1,0,1));
                PrepareBand(host,apps);
                if(live){
                    Check(DesktopReceivesInput()&&WindowFromPoint(host.PointToScreen(new Point(42,55)))==host.Handle);
                    registered=RegisterTouchpadCapableThread(true);Check(registered);
                    host.Touchpad=new Pad{Sample=delegate(Point a,Point b,Point ignored){cam.Sample(a,b);},
                        Reset=cam.Reset,Report=delegate(string ignored){}};
                    raw=new ScopedInput(host.Handle,host.Handle,"host");
                    foreach(var app in apps)Check(app.Cmd(15,host.Handle.ToInt32())==One);
                }
                log.WriteLine("id,slot,x,y,w,begin,commit,ready,px,py,hit,held,after,err,selection,want,color,stamp,frameRead,srcA,srcB,focus,ptp,seen,polls,displayed,vblank,eligible"+(live?",right":""));
                Point? last=null;
                int priorSlot=-1;
                start=Now();File.WriteAllText("clock",Stopwatch.Frequency+","+start);
                for(int k=0;Running()&&(live?Us(start)<40000000:k<144);k++){
                    Application.DoEvents();
                    int block=k/12,part=k%12;
                    if(!live){
                        cam.Zoom=.72+.34*Math.Sin(k*.092);
                        cam.X=25*Math.Sin(k*.16);cam.Y=38*Math.Cos(k*.116);
                        if(part==0){apps[0].Cmd(0,block+1);apps[1].Cmd(0,14-block);}
                    }
                    var s=new SceneSnapshot(k+1,1,1,0,cam.X,cam.Y,cam.Zoom);
                    int heldSlot=-1;
                    for(int j=0;j<2;j++){
                        var info=Gui(apps[j].H);
                        if(info.size>0&&GetAncestorRoot(info.capture)==apps[j].H)heldSlot=j;
                    }
                    var mouse=live?host.PointToClient(Cursor.Position):s.Project(block%2,25+part*10,64);
                    bool inside=host.ClientRectangle.Contains(mouse);
                    int slot=heldSlot>=0?heldSlot:inside?s.At(mouse):-1;
                    Point screen=host.PointToScreen(mouse);
                    int err=-1,hit=0,after=0,focus=0,selection=0;
                    Point local=screen;
                    long begin=Now();timeline.Begin(begin);
                    Point? hole=null;
                    if(slot>=0&&inside){
                        var pos=s.Place(slot,mouse);
                        if(host.ClientRectangle.Contains(new Rectangle(pos,new Size(360,196)))){
                            var a=apps[slot];
                            Point point=host.PointToScreen(pos);
                            if(Native.Rect(a.H).Location!=point||GetWindow(host.Handle,2)!=a.H)
                                a.Move(point,host.Handle);
                            if(heldSlot<0)hole=mouse;
                        }else slot=-1;
                    }else slot=-1;
                    if(last!=hole){Mask(host,hole);last=hole;}
                    long ta=display.Fetch(0,s.Rect(0)),tb=display.Fetch(1,s.Rect(1));
                    // Only the scripted bench may hold the next publication. Never
                    // hold a physical mouse edge or gate a decision on a test color.
                    if(joined&&slot>=0&&slot!=priorSlot){
                        while(Running()&&Us(begin)<36000){
                            Check(DwmFlush()==0);
                            long a=display.Fetch(0,s.Rect(0)),b=display.Fetch(1,s.Rect(1));
                            if(a!=0)ta=a;
                            if(b!=0)tb=b;
                        }
                    }
                    priorSlot=slot;
                    display.Pan(s);
                    long commit=display.Submit();
                    var frozen=new SceneSnapshot(s.Id,1,1,Now(),s.X,s.Y,s.Zoom);
                    timeline.Publish(frozen);
                    long stamp=0;int seen=0,color=0,polls=0;
                    var points=Marks(s);
                    do{
                        long ts;int label;
                        int sample=ReadJoint(out ts,points,out label);
                        Check(sample>=0);polls++;
                        if(sample>0){stamp=ts;seen=label;color=sample;}
                        if(!fenced||seen==s.Id)break;
                        if(joined)Check(DwmFlush()==0);
                        else System.Threading.Thread.Sleep(1);
                    }while(Running()&&Us(commit)<55000);
                    long read=Now(),displayed=0,vblank=0,eligible=0;
                    if(paced){
                        // Preserve the original frameRead. Only the scripted sender waits.
                        do{
                            Check(GlobalTiming(out displayed,out vblank)==0);
                            eligible=Now();
                            if(displayed>0&&Captured(stamp,displayed)<=0&&displayed<=eligible)break;
                            Check(DwmFlush()==0);
                        }while(Running()&&Us(read)<24000);
                    }
                    if(slot>=0){
                        var a=apps[slot];Check(a.ChildOK());
                        hit=Yes(WindowFromPoint(screen)==a.Edit);
                        Check(ScreenToClient(a.Edit,ref local));
                        var offset=Unpack(a.Cmd(10,0).ToInt64());
                        var want=frozen.Client(slot,mouse)-new Size(offset);
                        err=Math.Max(Math.Abs(want.X-local.X),Math.Abs(want.Y-local.Y));
                        if(!live)selection=route.Step(a,timeline,frozen,slot,local,part);
                        var g=Gui(a.H);after=Yes(g.capture==a.Edit);focus=Yes(g.focus==a.Edit);
                    }
                    bool scoped=!live||inside&&Local(host.Handle,screen);
                    log.WriteLine(String.Join(",",s.Id,slot,s.Rect(0).X,s.Rect(0).Y,s.Rect(0).Width,
                        Relative(begin,start),Relative(commit,start),Relative(frozen.Ready,start),
                        scoped?mouse.X:-1,scoped?mouse.Y:-1,hit,heldSlot,after,err,selection,
                        live?0:Token(block+1)+256*Token(14-block),color,Captured(stamp,start),Relative(read,start),
                        Captured(ta,start),Captured(tb,start),focus,live?host.Touchpad.Two:0,seen,polls,
                        Relative(displayed,start),Relative(vblank,start),Relative(eligible,start))+(live?","+s.Rect(1).X:""));
                    if(live)System.Threading.Thread.Sleep(2);
                }
                if(live)File.WriteAllText("pad",host.Touchpad.Summary());
            }finally{
                host.Touchpad=null;
                if(registered)RegisterTouchpadCapableThread(false);
                if(raw!=null)raw.Dispose();
                Mask(host,null);
            }
        }
    }
}
