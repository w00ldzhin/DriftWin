using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    [DllImport("user32")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
    // No capture, pixel readback, or per-frame window enumeration.
    static void Burst(int run){
        var a=Screen.PrimaryScreen.WorkingArea;
        Check(a.Width>=1400&&a.Height>=720);
        Place(new Point(a.Left+24,a.Top+45));
        using(var host=new Surface{Bounds=new Rectangle(a.Right-905,a.Top+45,880,606),BackColor=Orange})
        using(var w=new StreamWriter("burst.csv"))
        using(var proc=Process.GetCurrentProcess()){
            w.WriteLine("block,bridge,step,adjacent,contentUs,submitUs,flushUs,totalUs,cpuUs,working");
            host.Show();
            var h=new IntPtr[4];
            for(int k=0;k<4;k++)h[k]=Layer(0,k);
            for(int block=0;block<4;block++){
                int bridge=(run+block/2+block)%2;
                var v=new Link[4];
                try{
                    for(int k=0;k<4;k++)v[k]=new Link(host,h[k],bridge!=0);
                    Above(host);
                    long begin=0,cpu=0;
                    for(int i=-4;i<40;i++){
                        Check(Valid()&&Running());
                        if(i==0){begin=Now();cpu=proc.TotalProcessorTime.Ticks;}
                        int back=(i+4)%2;
                        Check(Layer(4,back)==h[back]);
                        bool z=GetWindow(h[1-back],2)==h[back];
                        long content=Now();
                        for(int k=0;k<4;k++)Check(Layer(1+(k+back)%2,k)==h[k]);
                        long c=Us(content),submit=Now();
                        int width=90+(i+4)*31%271;
                        for(int k=0;k<4;k++)Draw(v[k].last,new Rectangle(20+420*(k%2)+i,20+285*(k/2),width,width*196/360),"default");
                        long d=Us(submit),flush=Now();
                        Check(DwmFlush()==0);long f=Us(flush);
                        Application.DoEvents();
                        if(i<0)continue;
                        if(i==39)proc.Refresh();
                        w.WriteLine(String.Join(",",block,bridge,i,z?1:0,c,d,f,Us(begin),i==39?(proc.TotalProcessorTime.Ticks-cpu)/10:0,i==39?proc.WorkingSet64:0));
                    }
                    w.Flush();
                }finally{foreach(var link in v)if(link!=null)link.Dispose();}
            }
            for(int k=1;k<4;k++)Layer(5,k);
        }
    }
}
