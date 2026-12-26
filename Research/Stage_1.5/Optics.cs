using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static partial class Program {
    static void Optics(){
        var screen=Screen.PrimaryScreen.WorkingArea;
        Check(screen.Width>=1000 && screen.Height>=512);
        Place(new Point(screen.X+20,screen.Y+20));
        using(var host=new Surface())
        using(var display=new Glass())
        using(var log=new StreamWriter("optics.csv")){
            host.Bounds=new Rectangle(screen.Right-864,screen.Y+(screen.Height-512)/2,864,512);
            host.Show();display.Bounds=host.Bounds;
            Check(Native.SetLayeredWindowAttributes(display.Handle,0,255,2));
            display.Show(host);Application.DoEvents();
            var dest=new Rectangle(200,100,360,196);
            Check(host.PointToScreen(dest.Location).X>Native.Rect(source).Right+104);
            IntPtr thumb;
            Check(Native.DwmRegisterThumbnail(display.Handle,source,out thumb)==0);
            try{
                log.WriteLine("phase,width,step,centerBlue,centerViolet,insideViolet,outsideViolet,nearBlue");
                foreach(string phase in new[]{"clean","inside","cross","extra","closed","wait","refresh","rebind"}){
                    IntPtr extra=Z;
                    if(phase=="inside")Send(ShowOwned,Tag,Z);
                    if(phase=="cross")Send(ShowOwned,(IntPtr)2,Z);
                    if(phase=="extra"){
                        IntPtr h=(IntPtr)Send(ShowOwned,(IntPtr)2,Z);
                        Check(Valid() && Native.Owned(h,owner.Id) && GetProp(h,key)==Tag);
                        Check(Native.DwmRegisterThumbnail(display.Handle,h,out extra)==0);
                    }
                    if(phase=="closed")Send(ShowOwned,Z,Z);
                    if(phase=="rebind"){
                        Check(Native.DwmUnregisterThumbnail(thumb)==0);
                        Check(Target() && Native.DwmRegisterThumbnail(display.Handle,source,out thumb)==0);
                    }
                    if(phase=="refresh")Send(ShowOwned,(IntPtr)3,Z);
                    bool sweep=phase!="inside" && phase!="cross" && phase!="extra";
                    try{
                        for(int j=0;j<(sweep?8:1);j++){
                            int w=sweep?90+45*j/2:360;
                            var r=new Rectangle(dest.X,dest.Y,w,(196*w+180)/360);
                            Draw(thumb,r);
                            if(extra!=Z)Draw(extra,new Rectangle(r.X+260,r.Y,200,48));
                            for(int i=0;i<4;i++){
                                Checkpoint();Application.DoEvents();Check(DwmFlush()==0);
                                var a=r;var b=r;a.Offset(130,0);b.Offset(230,0);
                                log.WriteLine(String.Join(",",phase,w,i,MarkerMatch(host,r,Marker),MarkerMatch(host,r,Violet),
                                    w==360?MarkerMatch(host,a,Violet):-2,w==360?MarkerMatch(host,b,Violet):-2,MarkerMatch(host,r,Marker,true)));
                            }
                        }
                    }finally{if(extra!=Z)Native.DwmUnregisterThumbnail(extra);}
                }
            }finally{Native.DwmUnregisterThumbnail(thumb);}
        }
    }
}
