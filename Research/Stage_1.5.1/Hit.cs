using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    sealed class Overlay:Surface{
        public bool TransparentHit,Armed,Foreign;
        public Point Probe,Goal;
        public IntPtr Local;
        public int Calls;
        protected override void WndProc(ref Message m){
            // Only act during a synchronous test query at the exact sentinel point.
            if(m.Msg==132 && Armed && Unpack(m.LParam.ToInt64())==Probe){
                Calls++;
                if(TransparentHit){
                    Armed=false;
                    if(Foreign)Place(Goal);
                    else Check(Native.SetWindowPos(Local,Z,Goal.X,Goal.Y,0,0,0x15));
                    m.Result=(IntPtr)(-1);return;
                }
            }
            base.WndProc(ref m);
        }
    }
    static void HitTest(){
        var area=Screen.PrimaryScreen.WorkingArea;
        var pos=new Point(area.X+area.Width/2,area.Y+area.Height/2);
        var start=new Point(pos.X-190,pos.Y-100);
        using(var overlay=new Overlay())
        using(var local=new Surface())
        using(var w=new StreamWriter("hit.csv")){
            w.WriteLine("caseId,step,width,foreign,method,queryThread,callback,recipient,error,us");
            File.WriteAllText("plan","2 x 3 x 2 x 16");
            int id=0;
            foreach(bool foreign in new[]{false,true}){
                if(!foreign){
                    Place(new Point(area.X+5,area.Y+5));
                    local.Bounds=new Rectangle(start,new Size(360,196));local.Show();
                }else{local.Hide();Place(start);}
                overlay.Bounds=new Rectangle(pos.X-220,pos.Y-140,440,280);
                overlay.Show();Application.DoEvents();
                IntPtr h=foreign?source:local.Handle;
                overlay.Local=local.Handle;overlay.Foreign=foreign;
                Check(Native.SetWindowPos(overlay.Handle,Z,0,0,0,0,0x13));
                foreach(string method in new[]{"solid","transparent","hole"})
                foreach(bool remote in new[]{false,true}){
                    for(int i=0;i<16;i++){
                        Check(Running()&&Valid());Application.DoEvents();
                        if(foreign)Place(start);else local.Location=start;
                        int width=new[]{90,225,409,720}[i%4];
                        var p=new Point(pos.X+i-8,pos.Y);
                        int expected=Map(p.X,pos.X-width/2+(i%3-1)*3,width,360);
                        overlay.Probe=p;overlay.Goal=new Point(p.X-expected,p.Y-98);
                        overlay.TransparentHit=method=="transparent";
                        var region=new Region(overlay.ClientRectangle);
                        if(method=="hole"){
                            var q=overlay.PointToClient(p);
                            region.Exclude(new Rectangle(q.X-4,q.Y-4,9,9));
                        }
                        overlay.Region=region;
                        overlay.Calls=0;overlay.Armed=true;
                        long t=Now();
                        var hit=remote?Ask(Query,Z,Pack(p)):WindowFromPoint(p);
                        long us=Us(t);
                        overlay.Armed=false;
                        int result=hit==h?1:hit==overlay.Handle?0:-1;
                        Point actual=p;
                        int err=-1;
                        if(result==1 && Valid() && ScreenToClient(h,ref actual))
                            err=Math.Max(Math.Abs(actual.X-expected),Math.Abs(actual.Y-98));
                        w.WriteLine(String.Join(",",id++,i,width,foreign?1:0,method,remote?"fixture":"host",overlay.Calls,result,err,us));
                    }
                }
            }
        }
    }
}
