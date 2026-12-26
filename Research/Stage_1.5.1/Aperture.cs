using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    static void Aperture(){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=1050 && area.Height>=660);
        using(var mid=new Surface())
        using(var a=new Surface())
        using(var view=new Glass())
        using(var log=new StreamWriter("ordered.csv")){
            var origin=new Point(area.X+50,area.Y+48);
            Place(new Point(origin.X+520,origin.Y+180));
            mid.Bounds=new Rectangle(origin.X+30,origin.Y+350,360,196);
            mid.BackColor=Color.Black;mid.Show();
            a.Bounds=new Rectangle(origin,new Size(950,560));
            a.BackColor=view.BackColor=Orange;a.Show();view.Cover(a);
            Func<int> check=delegate{
                var hit=WindowFromPoint(a.PointToScreen(new Point(400,240)));
                return hit==a.Handle?1:hit==view.Handle?2:hit==source?3:hit==mid.Handle?4:hit==Z?0:-1;
            };
            int prior=check();
            Check(Native.SetWindowPos(a.Handle,Z,0,0,0,0,0x13));
            Application.DoEvents();Check(DwmFlush()==0);
            Check(Valid() && Native.SetWindowPos(source,a.Handle,0,0,0,0,0x13));
            Check(Native.SetWindowPos(mid.Handle,source,0,0,0,0,0x13));
            int current=check();
            File.WriteAllText("visibility",String.Join(",",prior,current,Native.IsWindowVisible(a.Handle),Native.GetForegroundWindow()==Z));
            if(current!=1){File.WriteAllText("blocked","inconclusive");return;}
            IntPtr full=Z,single=Z,nested=Z;
            log.WriteLine("seq,width,step,want,direct,nested,midCovered,sourceCovered,hit,error,applyUs,sinceUs");
            try{
                Ask(Change,(IntPtr)4,Z);
                full=Register(mid,source);single=Register(view,source);
                Check(Native.DwmRegisterThumbnail(view.Handle,mid.Handle,out nested)==0);
                Draw(full,mid.ClientRectangle,"default");
                int[] widths={90,118,148,179,180,181,220,270,309,360,409,360,270,179,120,90};
                for(int j=0;j<36;j++){
                    Check(Running()&&Valid());Application.DoEvents();
                    int width=widths[j%widths.Length],height=(width*196+180)/360;
                    int op=j==0?4:j==1?1:j==2?0:j%2==0?4:3;
                    int want=op==1?3:op==3?2:1;
                    int dx=j*13%41-20;
                    var dest=new Rectangle(700-width/2+dx,239-height/2+j%11,width,height);
                    var control=dest;control.Offset(-460,0);
                    var p=new Point(700+dx/2,240);
                    var expected=new Point(Map(p.X,dest.X,width,360),Map(p.Y,dest.Y,height,196));
                    long start=Now();
                    Ask(Change,(IntPtr)op,Z);
                    var actual=a.PointToScreen(p);
                    var home=new Point(actual.X-expected.X,actual.Y-expected.Y);
                    // Keep the real HWND immediately behind the host. The relay is never an input surface.
                    Check(Valid() && Native.SetWindowPos(source,a.Handle,home.X,home.Y,0,0,0x11));
                    Check(Native.Rect(source)==new Rectangle(home,new Size(360,196)));
                    var region=new Region(a.ClientRectangle);
                    region.Exclude(new Rectangle(p.X-7,p.Y-7,15,15));a.Region=region;
                    Draw(single,control,"default");Draw(nested,dest,"default");
                    long apply=Us(start);
                    for(int k=0;k<2;k++){
                        Application.DoEvents();Check(DwmFlush()==0);
                        Func<Rectangle,int> color=r=>Sentinel(a,a.PointToScreen(new Point(r.X+width/2,r.Y+height/9)));
                        int direct=color(control),via=color(dest);
                        bool covered=WindowFromPoint(mid.PointToScreen(new Point(175,100)))==a.Handle;
                        bool behind=WindowFromPoint(new Point(home.X+22,home.Y+150))==a.Handle;
                        var rel=actual;
                        bool hit=Valid() && WindowFromPoint(actual)==source && ScreenToClient(source,ref rel);
                        int error=hit?Math.Max(Math.Abs(rel.X-expected.X),Math.Abs(rel.Y-expected.Y)):-1;
                        log.WriteLine(String.Join(",",j,width,k,want,direct,via,covered?1:0,behind?1:0,hit?1:0,error,apply,Us(start)));
                    }
                }
            }finally{Drop(ref nested);Drop(ref single);Drop(ref full);}
        }
    }
}
