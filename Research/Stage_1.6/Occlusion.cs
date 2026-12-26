using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program{
    static void Occlusion(int run){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>1430 && area.Height>780);
        Place(new Point(area.X+36,area.Y+36));
        Check(Ask(0x8457,Z,Z)==One);
        using(var log=new StreamWriter("optical.csv")){
            log.WriteLine("run,glass,covered,step,index,want,color,ageUs,elapsedUs");
            for(int k=0;k<4;k++){
                int mode=(k+run-1)%4;
                bool glass=mode>=2,covered=mode%2==1;
                using(var panel=new Surface{Bounds=new Rectangle(area.Right-920,area.Y+30,880,606)})
                using(var host=glass?(Surface)new Glass():new Surface())
                using(var mid=new Surface{BackColor=Blue}){
                    mid.Bounds=new Rectangle(covered?panel.Left+10:area.X+36,covered?panel.Top+30:area.Y+352,360,196);
                    mid.Show();panel.Show();Above(panel);
                    host.Bounds=panel.Bounds;host.BackColor=Orange;
                    if(glass)((Glass)host).Cover(panel);
                    using(var probe=new Probe(host)){
                        IntPtr first=Z,last=Z;
                        try{
                            first=Register(mid,source);Draw(first,mid.ClientRectangle,"default");
                            Check(Native.DwmRegisterThumbnail(host.Handle,mid.Handle,out last)==0);
                            for(int i=0;i<8;i++){
                                Check(Running()&&Valid());
                                int expected=2+i%2;
                                var r=new Rectangle(260+i*4,150,450,245);
                                var reg=new Region(panel.ClientRectangle);reg.Exclude(new Rectangle(440+i,260,17,17));panel.Region=reg;
                                long start=Now();
                                Check(Ask(0x8457,(IntPtr)(expected+1),Z)==One);
                                Draw(last,r,"default");
                                for(int j=0;j<5;j++){
                                    Application.DoEvents();Check(DwmFlush()==0);
                                    long stamp;
                                    int color=probe.Read(new[]{new Point(r.X+350,r.Y+212)},out stamp);
                                    long age=stamp==0?-1:(long)(Now()*1e6/Stopwatch.Frequency-stamp/10.0);
                                    log.WriteLine(String.Join(",",run,glass?1:0,covered?1:0,i,j,expected,color,age,Us(start)));
                                }
                            }
                        }finally{Drop(ref last);Drop(ref first);}
                    }
                }
            }
            Ask(0x8457,(IntPtr)2,Z);
        }
    }
}
