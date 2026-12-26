using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static partial class Program {
    const int ShowOwned=Begin+8;
    static readonly Color Violet=Color.FromArgb(185,38,220);
    sealed partial class FixtureForm {
        Surface popup;
        IntPtr Toggle(int mode){
            if(mode==3){Refresh();return Z;}
            if(mode==2){
                popup.Left=Left+260;popup.Refresh();return popup.Handle;
            }
            if(mode==1){
                popup=new Surface{BackColor=Violet,Bounds=new Rectangle(Left+80,Top,200,48)};
                popup.Show(this);popup.Refresh();
                Check(SetProp(popup.Handle,key,Program.Tag));
                return popup.Handle;
            }
            popup.Close();popup.Dispose();return Z;
        }
    }
    static void OwnedProjection(Surface host,Glass display,IntPtr thumb){
        var h=(IntPtr)Send(ShowOwned,Tag,Z);
        Check(Valid() && Native.Owned(h,owner.Id) && GetProp(h,key)==Tag);
        var r=new Rectangle(200,100,360,196);
        Draw(thumb,r);
        IntPtr top=Z;
        using(var log=new StreamWriter("popup.csv")){
            log.WriteLine("separate,blue,violet");
            try {
                for(int extra=0;extra<2;extra++){
                    if(extra==1){
                        Check(Valid() && Native.Owned(h,owner.Id) && GetProp(h,key)==Tag);
                        Check(Native.DwmRegisterThumbnail(display.Handle,h,out top)==0);
                        Draw(top,new Rectangle(r.X+80,r.Y,200,48));
                    }
                    for(int i=0;i<5;i++){
                        Application.DoEvents();Check(DwmFlush()==0);
                        log.WriteLine(String.Join(",",extra,MarkerMatch(host,r,Marker),MarkerMatch(host,r,Violet)));
                    }
                }
            } finally{
                if(top!=Z)Native.DwmUnregisterThumbnail(top);
                Send(ShowOwned,Z,Z);
            }
        }
    }
    static void Motion(){
        File.WriteAllText("plan","2 paths x 29 moves, 2 x 5 popup checks");
        var screen=Screen.PrimaryScreen.WorkingArea;
        Check(screen.Width>=864 && screen.Height>=512);
        var home=Native.Rect(source);
        Place(new Point(home.X+25,home.Y+25));
        File.WriteAllText("focus",Send(Begin+2,Z,Z).ToString());
        using(var host=new Surface())
        using(var display=new Glass())
        using(var log=new StreamWriter("motion.csv")){
            host.Bounds=new Rectangle(screen.X+(screen.Width-864)/2,screen.Y+(screen.Height-512)/2,864,512);
            host.Show();display.Bounds=host.Bounds;
            Check(Native.SetLayeredWindowAttributes(display.Handle,0,255,2));
            display.Show(host);Application.DoEvents();
            IntPtr thumb;
            Check(Native.DwmRegisterThumbnail(display.Handle,source,out thumb)==0);
            try{
                OwnedProjection(host,display,thumb);
                log.WriteLine("strategy,width,stale,post,capture,marker,elapsedUs,mask");
                for(int pin=0;pin<=1;pin++){
                    bool held=false;
                    try{
                        for(int j=0;j<=28;j++){
                            long start=Now();
                            Checkpoint();Application.DoEvents();
                            int w=90+(45*j)/2,h=(196*w+180)/360;
                            var box=new Rectangle(432-w/2+j%9-4,256-h/2,w,h);
                            int x=432+(j%7-3)*3,y=256;
                            Point p=host.PointToScreen(new Point(x,y));
                            Point goal=new Point(cell(x,box.X,w,360),cell(y,box.Y,h,196));
                            Point actual=p;
                            Check(ScreenToClient(source,ref actual));
                            int stale=Math.Max(Math.Abs(actual.X-goal.X),Math.Abs(actual.Y-goal.Y));
                            if(j==0 || pin==0)Place(new Point(p.X-goal.X,p.Y-goal.Y));
                            var region=new Region(host.ClientRectangle);region.Exclude(new Rectangle(x-7,y-7,15,15));
                            host.Region=region;Draw(thumb,box);
                            int post=Hit(p,goal,out actual);
                            Point local=p;Check(ScreenToClient(child,ref local));
                            if(!held){
                                Check(post==0 && Send(Begin,Z,Z)==1);
                                held=true;Send(513,Tag,Pack(local));
                            }
                            int cap=Native.Captured(source,owner.Id)?1:0;
                            Send(512,Tag,Pack(local));
                            Check(DwmFlush()==0);
                            int mark=MarkerMatch(host,box,Marker);
                            long mask=0;
                            if(j==28){Send(514,Z,Pack(local));held=false;mask=Send(End,Z,Z);}
                            log.WriteLine(String.Join(",",pin,w,stale,post,cap,mark,Us(start),mask));
                        }
                    }finally{if(held && Target()){Send(31,Z,Z);Send(514,Z,Z);}}
                }
            }finally{Native.DwmUnregisterThumbnail(thumb);}
        }
    }
}
