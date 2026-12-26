using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    static void Pulse(IntPtr h){
        var hide=new Native.Thumb{flags=8,visible=0};
        Check(Native.DwmUpdateThumbnailProperties(h,ref hide)==0);
    }
    static void Compare(int run){
        var a=Screen.PrimaryScreen.WorkingArea;
        Check(a.Width>=1400&&a.Height>=720);
        Place(new Point(a.Left+32,a.Top+40));
        using(var host=new Surface{Bounds=new Rectangle(a.Right-905,a.Top+45,880,606),BackColor=Orange})
        using(var probe=new Probe(host))
        using(var w=new StreamWriter("compare.csv"))
        using(var proc=Process.GetCurrentProcess()){
            w.WriteLine("run,mode,step,phase,sample,expected,color,apiUs,elapsedUs,ageUs,flushUs,cpuUs,working,blockUs");
            for(int j=0;j<3;j++){
                int mode=(j+run-1)%3;
                using(var mid=new Surface{Bounds=new Rectangle(host.Left+20,host.Top+20,360,196)}){
                    IntPtr first=Z,last=Z;
                    try{
                        if(mode==1){
                            mid.Show();Above(host);first=Register(mid,source);Draw(first,mid.ClientRectangle,"default");
                            Check(Native.DwmRegisterThumbnail(host.Handle,mid.Handle,out last)==0);
                        }else last=Register(host,source);
                        long cpu=proc.TotalProcessorTime.Ticks;
                        long block=Now();
                        File.AppendAllText("intervals",run+","+mode+","+block+",");
                        for(int step=0;step<24;step++){
                            Check(Running()&&Valid());
                            int phase=step%6;
                            int width=new[]{360,180,90,90,90,90}[phase];
                            var r=new Rectangle(194+(step%5)*8,120+step%3*7,width,(width*196+180)/360);
                            var pts=new[]{new Point(r.Left+width/2,r.Top+r.Height/9)};
                            if(phase==2)Ask(Change,One,Z);
                            if(phase==3)Ask(Change,Z,Z);
                            int expected=phase==2?3:1+step%2;
                            long t=Now();
                            Ask(Change,(IntPtr)(step%2==0?4:3),Z);
                            if(mode==2&&phase==3)Pulse(last);
                            Draw(last,r,"default");
                            long api=Us(t);
                            for(int s=0;s<5;s++){
                                Application.DoEvents();long flush=Now();Check(DwmFlush()==0);long wait=Us(flush);
                                long stamp;int color=probe.Read(pts,out stamp);
                                long age=stamp==0?-1:(long)(Now()*1e6/Stopwatch.Frequency-stamp/10.0);
                                if(step==23&&s==4)proc.Refresh();
                                w.WriteLine(String.Join(",",run,mode,step,phase,s,expected,color,api,Us(t),age,wait,
                                    (proc.TotalProcessorTime.Ticks-cpu)/10,proc.WorkingSet64,Us(block)));
                            }
                        }
                        File.AppendAllText("intervals",Now()+"\n");
                    }finally{Drop(ref last);Drop(ref first);}
                }
            }
        }
    }
}
