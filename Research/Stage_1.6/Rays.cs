using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    [DllImport("user32")]static extern IntPtr ChildWindowFromPointEx(IntPtr parent,Point pt,int flags);
    // Negative and positive controls on the same private, non-input desktop.
    static void Rays(){
        Check(!DesktopReceivesInput());
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=900&&area.Height>=640);
        Check(Ask(0x8457,Z,Z)==One);
        var edit=Ask(0x8458,Z,Z);
        using(var host=new Surface{Bounds=new Rectangle(area.Left+10,area.Top+10,880,606)})
        using(var log=new StreamWriter("rays.csv")){
            host.Show();Above(host);
            log.WriteLine("step,width,covered,aperture,child,side,exact,closed");
            for(int i=0;i<42;i++){
                Check(Valid()&&Running()&&!DesktopReceivesInput()&&Child(edit,EditorToken));
                var r=Camera(i);
                var pt=Project(r,25,64);
                var screen=host.PointToScreen(pt);
                int x=Map(pt.X,r.X,r.Width,360),y=Map(pt.Y,r.Y,r.Width,360);
                Place(new Point(screen.X-x,screen.Y-y));
                Check(Valid()&&Native.SetWindowPos(source,host.Handle,0,0,0,0,0x13));
                var local=screen;
                Check(ScreenToClient(edit,ref local));
                var offset=Unpack(Ask(0x8458,(IntPtr)4,Z).ToInt64());
                int exact=Yes(local==new Point(x-offset.X,y-offset.Y));
                int child=Yes(ChildWindowFromPointEx(source,new Point(x,y),7)==edit);
                int covered=Yes(WindowFromPoint(screen)==host.Handle);
                var mask=new Region(host.ClientRectangle);
                mask.Exclude(new Rectangle(pt.X-3,pt.Y-3,7,7));
                host.Region=mask;
                Application.DoEvents();
                int aperture=Yes(WindowFromPoint(screen)==edit);
                int side=Yes(WindowFromPoint(new Point(screen.X+20,screen.Y))==host.Handle);
                host.Region=null;
                Application.DoEvents();
                log.WriteLine(String.Join(",",i,r.Width,covered,aperture,child,side,exact,Yes(WindowFromPoint(screen)==host.Handle)));
            }
            Ask(0x8457,(IntPtr)2,Z);
        }
    }
}
