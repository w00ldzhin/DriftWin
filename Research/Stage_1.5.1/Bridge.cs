using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    static void Bridge(){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=1450 && area.Height>=660);
        Place(new Point(area.Left+45,area.Top+45));
        using(var middle=new Surface())
        using(var end=new Surface())
        using(var log=new StreamWriter("bridge.csv")){
            middle.BackColor=Color.Black;end.BackColor=Orange;
            middle.Bounds=new Rectangle(area.Left+590,area.Top+120,360,196);
            end.Bounds=new Rectangle(area.Right-440,area.Top+320,400,220);
            middle.Show();end.Show();Application.DoEvents();
            var left=new Rectangle(38,60,90,49);var right=new Rectangle(230,60,90,49);
            IntPtr direct=Z,large=Z,small=Z;
            log.WriteLine("phase,step,direct,full,nested");
            try{
                Ask(Change,(IntPtr)4,Z);
                direct=Register(end,source);large=Register(middle,source);
                Check(Native.DwmRegisterThumbnail(end.Handle,middle.Handle,out small)==0);
                foreach(int op in new[]{4,1,0,3,4}){
                    Ask(Change,(IntPtr)op,Z);
                    Draw(direct,left,"default");Draw(large,middle.ClientRectangle,"default");
                    Draw(small,right,"default");
                    for(int j=0;j<6;j++){
                        Check(Running()&&Valid());Application.DoEvents();Check(DwmFlush()==0);
                        int x=Sentinel(end,end.PointToScreen(new Point(left.X+45,left.Y+5)));
                        int y=Sentinel(middle,middle.PointToScreen(new Point(180,21)));
                        int z=Sentinel(end,end.PointToScreen(new Point(right.X+45,right.Y+5)));
                        log.WriteLine(String.Join(",",op,j,x,y,z));
                    }
                }
            }finally{Drop(ref small);Drop(ref large);Drop(ref direct);}
        }
    }
}
