using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    sealed class Graph:IDisposable{
        [DllImport("Scene16.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int SceneOpen(IntPtr h,string tag,out IntPtr g);
        [DllImport("Scene16.dll")]static extern int SceneBind(IntPtr g,int slot,IntPtr h,int pid,int kind);
        [DllImport("Scene16.dll")]static extern int SceneDraw(IntPtr g,int slot,int x,int y,int width,uint fill,out long stamp);
        [DllImport("Scene16.dll")]static extern int SceneCommit(IntPtr g);
        [DllImport("Scene16.dll")]static extern void SceneClose(IntPtr g);
        IntPtr graph;
        static void Require(int hr){if(hr<0)throw new ExternalException("scene "+hr,hr);}
        public Graph(Surface view){
            Check(SetProp(view.Handle,key,One));Require(SceneOpen(view.Handle,key,out graph));
        }
        public void Bind(int slot,IntPtr h,int pid,int kind){
            if(h!=Z)Check(Valid()&&Native.Owned(h,pid)&&GetProp(h,key)==One);
            Require(SceneBind(graph,slot,h,pid,kind));
        }
        public int DrawSlot(int slot,Rectangle r,int want,out long stamp){
            Check(Valid());
            int code=SceneDraw(graph,slot,r.X,r.Y,r.Width,want==1?0xff1b84d1u:0xff17b45bu,out stamp);
            Require(code);return code;
        }
        public void Commit(){Require(SceneCommit(graph));}
        public void Dispose(){SceneClose(graph);graph=Z;}
    }
    static void CompareGraph(int run,bool isolated){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=1400&&area.Height>=720);
        Place(new Point(area.Left+24,area.Top+45));
        using(var log=new StreamWriter(isolated?"secondary.csv":"graph.csv"))
        using(var proc=Process.GetCurrentProcess()){
            log.WriteLine("run,mode,step,phase,sample,expected,color,apiUs,elapsedUs,ageUs,flushUs,cpuUs,working,blockUs,draw,inputAgeUs");
            for(int j=0;j<2;j++){
                int mode=(j+run)%2==1?3:isolated?5:4;
                using(var host=new Surface{Bounds=new Rectangle(area.Right-905,area.Top+45,880,606),BackColor=Orange})
                using(var probe=new Probe(host))
                using(var graph=new Graph(host)){
                    graph.Bind(0,source,owner.Id,mode);
                    long cpu=proc.TotalProcessorTime.Ticks,block=Now();
                    File.AppendAllText("intervals",run+","+mode+","+block+",");
                    for(int step=0;step<24;step++){
                        int phase=step%6;
                        Check(Running()&&Valid());
                        int width=new[]{360,180,90,90,90,90}[phase];
                        var r=new Rectangle(194+(step%5)*8,120+step%3*7,width,(width*196+180)/360);
                        var pts=new[]{new Point(r.Left+width/2,r.Top+r.Height/9)};
                        if(phase==2)Ask(Change,One,Z);
                        if(phase==3)Ask(Change,Z,Z);
                        int expected=phase==2?3:1+step%2;
                        long t=Now();
                        Ask(Change,(IntPtr)(step%2==0?4:3),Z);
                        for(int s=0;s<5;s++){
                            long start=s==0?t:Now(),srcTime;
                            int draw=graph.DrawSlot(0,r,1+step%2,out srcTime);
                            graph.Commit();
                            long api=Us(start);
                            long srcAge=srcTime==0?-1:(long)(Now()*1e6/Stopwatch.Frequency-srcTime/10.0);
                            Application.DoEvents();long flush=Now();Check(DwmFlush()==0);long wait=Us(flush);
                            long stamp;int color=probe.Read(pts,out stamp);
                            long age=stamp==0?-1:(long)(Now()*1e6/Stopwatch.Frequency-stamp/10.0);
                            if(step==23&&s==4)proc.Refresh();
                            log.WriteLine(String.Join(",",run,mode,step,phase,s,expected,color,api,Us(t),age,wait,
                                (proc.TotalProcessorTime.Ticks-cpu)/10,proc.WorkingSet64,Us(block),draw,srcAge));
                        }
                    }
                    File.AppendAllText("intervals",Now()+"\n");
                }
            }
        }
    }
}
