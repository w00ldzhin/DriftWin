using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static partial class Program {
    static bool Arrived(Graph graph,int slot,Rectangle r,long threshold){
        long stamp;
        return graph.DrawSlot(slot,r,1,out stamp)==0&&stamp>=threshold;
    }
    static long Clock100ns(){return (long)(Now()*(1e7/Stopwatch.Frequency));}
    // The two sampling points stay within their respective surfaces for every
    // camera position, including when an earlier transform is retained.
    static void Pairs(int run,bool prime=false){
        var a=Screen.PrimaryScreen.WorkingArea;
        Check(a.Width>=1700&&a.Height>=720);
        Place(new Point(a.Left+30,a.Top+40));
        var pts=new[]{new Point(185,220),new Point(500,278)};
        var palette=new[]{Blue,Green,Purple};
        using(var log=new StreamWriter(prime?"prime.csv":"pairs.csv"))
        using(var proc=Process.GetCurrentProcess()){
            log.WriteLine("run,mode,step,sample,width,delay,readyA,readyB,commits,commitUs,color,ageUs,elapsedUs,setupUs");
            int count=prime?3:2;
            for(int j=0;j<count;j++){
                int mode=(j+run-1)%count;
                long setup=Now();
                if(prime)Ask(0x8457,(IntPtr)4,Z);
                using(var peer=new Surface{Bounds=new Rectangle(a.Left+420,a.Top+40,360,196),BackColor=Orange})
                using(var host=new Surface{Bounds=new Rectangle(a.Right-905,a.Top+45,880,606),BackColor=Orange})
                using(var probe=new Probe(host))
                using(var graph=new Graph(host)){
                    Check(SetProp(peer.Handle,key,One));peer.Show();
                    graph.Bind(0,source,owner.Id,3);
                    graph.Bind(1,peer.Handle,proc.Id,3);
                    if(mode==2){
                        bool seenA=false,seenB=false;
                        var init=new Rectangle(100,178,252,137);
                        while(!seenA||!seenB){
                            Check(Running()&&Us(setup)<2000000);
                            Application.DoEvents();Check(DwmFlush()==0);
                            seenA|=Arrived(graph,0,init,1);
                            seenB|=Arrived(graph,1,new Rectangle(Project(init,270,70),init.Size),1);
                        }
                        // Do not publish these initialization frames.
                    }
                    long setupUs=Us(setup);
                    for(int i=0;i<18;i++){
                        int w=252+24*(6-Math.Abs(i%12-6));
                        var r=new Rectangle(100+(int)(30*Math.Sin(i)),170+(int)(8*Math.Cos(i)),w,196*w/360);
                        var q=new Rectangle(Project(r,270,70),r.Size);
                        Check(r.Contains(pts[0])&&!q.Contains(pts[0])&&q.Contains(pts[1]));
                        int delay=i%2==0?0:2;
                        long t=Now(),minA=Clock100ns(),minB=long.MaxValue,commitUs=-1;
                        Ask(0x8457,(IntPtr)(i%3==0?5:2+i%3),Z);
                        bool first=false,second=false;
                        int commits=0;
                        for(int s=0;s<6;s++){
                            Check(Running()&&Valid());
                            if(s==delay){
                                minB=Clock100ns();
                                peer.BackColor=palette[(i+1)%3];peer.Refresh();
                            }
                            if(!first||mode==0)first|=Arrived(graph,0,r,minA);
                            if(!second||mode==0)second|=Arrived(graph,1,q,minB);
                            if(mode==0||(first&&second&&commits==0)){
                                graph.Commit();if(commits++==0)commitUs=Us(t);
                            }
                            Application.DoEvents();Check(DwmFlush()==0);
                            long stamp;
                            int color=probe.Read(pts,out stamp);
                            long age=stamp==0?-1:(Clock100ns()-stamp)/10;
                            log.WriteLine(String.Join(",",run,mode,i,s,w,delay,Yes(first),Yes(second),
                                commits,commitUs,color,age,Us(t),setupUs));
                        }
                    }
                }
            }
        }
    }
}
