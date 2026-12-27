using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
static partial class Program {
    static long Relative(long value,long t){return value==0?-1:(long)((value-t)*1e6/Stopwatch.Frequency);}
    static long Captured(long stamp,long t){return stamp==0?-1:(long)(stamp/10.0-t*1e6/Stopwatch.Frequency);}
    static SceneSnapshot Pose(int id,long ready,int gen){
        int w=new[]{90,180,270,360,405,324,288,225,360,180,396,270}[(id-1)%12];
        return new SceneSnapshot(id,1,gen,ready,12*Math.Sin(id*1.4),36*Math.Cos(id*.81),w/360.0);
    }
    static void PrepareBand(Surface host,Partner[] apps){
        Mask(host,null);
        var point=host.PointToScreen(new Point(224,208));
        if(WindowFromPoint(point)!=host.Handle){
            Band(host,apps,true);Band(host,apps,false);
        }
    }
    static void Warm(Display d,SceneSnapshot s){
        var seen=new bool[2];long start=Now();
        while(!seen[0]||!seen[1]){
            Check(Running()&&Us(start)<1800000);
            Application.DoEvents();
            for(int i=0;i<2;i++)seen[i]|=d.Fetch(i,s.Rect(i))!=0;
            Check(DwmFlush()==0);
        }
    }
    static void Batch(Surface host,Partner[] apps,string mode){
        char kind=mode.Length==2?mode[0]:'D';
        int count=mode=="fault"?1:12;
        long setup=Now();
        using(var proc=Process.GetCurrentProcess())
        using(var route=new Route())
        using(var frames=new StreamWriter("frames.csv"){AutoFlush=true})
        using(var trials=new StreamWriter("trials.csv"){AutoFlush=true})
        using(var probe=new Probe(host))
        using(var display=new Display(host,apps,kind)){
            var timeline=new Timeline();
            frames.WriteLine("id,sample,fetchA,readA,fetchB,readB,submit,flush,outStamp,outRead,color");
            trials.WriteLine("id,slot,width,x,y,px,py,start,requestA,requestB,srcA,srcB,readA,readB,submit,fence,outStamp,outRead,want,color,attempt,preHit,preErr,side,hit,err,sent,received,bound,focus,held,selected,free,wheel,menu,cancel,elapsed,cpu,ram");
            if(kind>='C')Warm(display,Pose(1,0,1));
            PrepareBand(host,apps);
            long start=Now(),cpu=proc.TotalProcessorTime.Ticks;
            File.WriteAllText("clock",String.Join(",",Stopwatch.Frequency,setup,start));
            for(int id=1;id<=count;id++){
                Check(Running());
                WaitForRelease();
                long t=Now();timeline.Begin(t);
                var s=Pose(id,0,1);
                int slot=(id-1)%2;
                var a=apps[slot];
                var ray=s.Project(slot,25,64);
                Check(s.At(ray)==slot&&a.ChildOK());
                var screen=host.PointToScreen(ray);
                Mask(host,ray);
                int preHit=Yes(WindowFromPoint(screen)==a.Edit);
                var origin=host.PointToScreen(s.Place(slot,ray));
                var old=Native.Rect(a.H);
                int preErr=Math.Max(Math.Abs(old.X-origin.X),Math.Abs(old.Y-origin.Y));
                a.Move(origin,host.Handle);
                Application.DoEvents();
                long[] change=new long[2],input=new long[2],receive=new long[2];
                change[0]=Now();apps[0].Cmd(0,id);
                int delay=id%3==0?16:0;
                if(delay>0)System.Threading.Thread.Sleep(delay);
                change[1]=Now();apps[1].Cmd(0,15-id);
                int want=Token(id)+256*Token(15-id);
                int color=0;
                long submit=0,fence=0,stamp=0,read=0;
                for(int k=0;k<(kind=='E'?100:16)&&Running();k++){
                    long[] got=new long[2],gotAt=new long[2];
                    for(int j=0;j<2;j++){
                        if(kind<'C'&&k!=0||kind=='D'&&input[j]!=0||kind=='E'&&submit!=0)continue;
                        long q=display.Fetch(j,s.Rect(j));
                        if(q==0)continue;
                        got[j]=q;gotAt[j]=Now();
                        if(kind=='C'||Captured(q,change[j])>=0){input[j]=q;receive[j]=gotAt[j];}
                    }
                    long posted=0;
                    bool settle=kind=='E'&&submit==0&&Us(t)<72000&&
                        (Us(change[1])<28000||Us(Math.Max(receive[0],receive[1]))<12000||input[0]==0||input[1]==0);
                    if((kind<'C'&&k==0)||(kind=='C'&&(k==0||got[0]!=0||got[1]!=0))||
                        (kind>='D'&&!settle&&submit==0&&input[0]!=0&&input[1]!=0)){
                        posted=submit=display.Submit();fence=Now();
                    }
                    long observed=0;
                    if(settle)System.Threading.Thread.Sleep(1);
                    int n=settle?-1:probe.Read(Marks(s),out observed);
                    long at=Now();
                    if(n>0){stamp=observed;read=at;color=n;}
                    frames.WriteLine(String.Join(",",id,k,Captured(got[0],t),Relative(gotAt[0],t),Captured(got[1],t),
                        Relative(gotAt[1],t),Relative(posted,t),Relative(fence,t),Captured(observed,t),Relative(at,t),n));
                    Application.DoEvents();
                    if(Us(t)>=105000)break;
                }
                bool published=submit!=0;
                var frozen=Pose(id,Now(),1);
                timeline.Publish(frozen);
                int side=Yes(WindowFromPoint(new Point(screen.X+16,screen.Y))==host.Handle);
                var local=screen;
                Check(a.ChildOK()&&ScreenToClient(a.Edit,ref local));
                var offset=Unpack(a.Cmd(10,0).ToInt64());
                var intended=s.Client(slot,ray)-new Size(offset);
                int err=Math.Max(Math.Abs(intended.X-local.X),Math.Abs(intended.Y-local.Y));
                int hit=Yes(WindowFromPoint(screen)==a.Edit);
                long attempt=Now();
                route.Exercise(a,timeline,frozen,slot,ray,screen,mode=="fault");
                proc.Refresh();
                trials.WriteLine(String.Join(",",id,slot,s.Rect(slot).Width,s.Rect(slot).X,s.Rect(slot).Y,ray.X,ray.Y,
                    t,Relative(change[0],t),Relative(change[1],t),Captured(input[0],t),Captured(input[1],t),
                    Relative(receive[0],t),Relative(receive[1],t),Relative(submit,t),Relative(fence,t),
                    Captured(stamp,t),Relative(read,t),want,color,Relative(attempt,t),preHit,preErr,side,hit,err,
                    route.Sent,route.Delivered,published?route.Bound:0,route.Focus,route.Held,route.Selected,route.Free,
                    route.Wheel,route.Menu,route.Cancel,Us(t),(proc.TotalProcessorTime.Ticks-cpu)/10,proc.WorkingSet64));
            }
            Mask(host,null);
            File.AppendAllText("clock",","+Now());
        }
    }
}
