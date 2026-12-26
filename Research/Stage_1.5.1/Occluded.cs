using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    static void Occluded(){
        var a=Screen.PrimaryScreen.WorkingArea;
        Check(a.Width>=1000 && a.Height>=560);
        using(var mid=new Surface())
        using(var host=new Surface())
        using(var w=new StreamWriter("occluded.csv")){
            var origin=new Point(a.X+42,a.Y+30);
            mid.Bounds=new Rectangle(origin.X+490,origin.Y+265,360,196);
            mid.BackColor=Color.Black;mid.Show();
            var home=new Point(origin.X+55,origin.Y+265);
            Place(home);
            host.Bounds=new Rectangle(origin,new Size(920,496));
            host.BackColor=Orange;host.Show();Application.DoEvents();
            Check(Native.SetWindowPos(host.Handle,Z,0,0,0,0,0x13));
            var checkPoint=host.PointToScreen(new Point(671,359));
            var checkSource=host.PointToScreen(new Point(188,350));
            IntPtr large=Z,direct=Z,nested=Z;
            w.WriteLine("seq,phase,step,width,want,direct,nested,covered,above,applyUs,sinceUs");
            try{
                Ask(Change,(IntPtr)4,Z);
                direct=Register(host,source);large=Register(mid,source);
                Check(Native.DwmRegisterThumbnail(host.Handle,mid.Handle,out nested)==0);
                Draw(large,mid.ClientRectangle,"default");
                int[] widths={90,90,90,120,156,179,180,225,270,180,179,135,90};
                for(int j=0;j<widths.Length;j++){
                    Check(Running()&&Valid());
                    int op=j==0?4:j==1?1:j==2?0:j%2==1?3:4;
                    int want=op==1?3:op==3?2:1;
                    int width=widths[j];
                    var left=new Rectangle(68+j%4*16,40,width,(196*width+180)/360);
                    var right=left;right.Offset(440,0);
                    if(j>=3)Place(new Point(home.X+(j%4)*10,home.Y));
                    long start=Now();
                    Ask(Change,(IntPtr)op,Z);
                    Draw(direct,left,"default");Draw(nested,right,"default");
                    long applied=Us(start);
                    for(int k=0;k<4;k++){
                        Application.DoEvents();Check(DwmFlush()==0);
                        var p=host.PointToScreen(new Point(left.X+width/2,left.Y+left.Height/9));
                        int single=Sentinel(host,p);p.Offset(440,0);
                        int multi=Sentinel(host,p);
                        int covered=WindowFromPoint(checkPoint)==host.Handle?1:0;
                        int above=WindowFromPoint(checkSource)==host.Handle?1:0;
                        w.WriteLine(String.Join(",",j,op,k,width,want,single,multi,covered,above,applied,Us(start)));
                    }
                }
            }finally{Drop(ref nested);Drop(ref large);Drop(ref direct);}
        }
    }
}
