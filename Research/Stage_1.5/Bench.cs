using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static partial class Program {
    [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h,int m,IntPtr w,IntPtr l,uint opt,uint ms,out IntPtr result);
    sealed class Glass:Surface {
        protected override CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x08000000;return p;}
        }
    }
    static long Now(){return Stopwatch.GetTimestamp();}
    static long Us(long since){return (long)((Now()-since)*(1000000.0/Stopwatch.Frequency));}
    static IntPtr child;
    static bool Target(){
        return Valid() && Native.Owned(child,owner.Id) && Native.GetAncestor(child,2)==source && GetProp(child,key)==Tag;
    }
    static int Hit(Point p,Point expected,out Point local){
        local=p;
        if(WindowFromPoint(p)!=child || !Target() || !ScreenToClient(source,ref local))return -1;
        return Math.Max(Math.Abs(expected.X-local.X),Math.Abs(expected.Y-local.Y));
    }
    static IntPtr Pack(Point p){return (IntPtr)((p.X&65535)|(p.Y<<16));}
    static long Send(int msg,IntPtr w,IntPtr l){
        IntPtr result=Z;
        Check(Target() && SendMessageTimeout(child,msg,w,l,2,400,out result)!=Z);
        return result.ToInt64();
    }
    const int Begin=0x8460, End=0x8461;
    sealed partial class FixtureForm {
        sealed partial class Receiver:NativeWindow {
            Button control;
            int edges,move,click,cap,order;
            bool live;
            public Receiver(Button button){
                control=button;
                AssignHandle(button.Handle);
                button.Click+=delegate{if(live)click++;};
            }
            int Mask(){return edges+8*move+16*click+32*cap+64*order+128*(GetCapture()==Handle?1:0);}
            protected override void WndProc(ref Message m){
                if(m.Msg==ShowOwned){
                    m.Result=((FixtureForm)control.FindForm()).Toggle(m.WParam.ToInt32());return;
                }
                if(m.Msg==RunWindows){
                    var f=(FixtureForm)control.FindForm();
                    f.BeginInvoke(new Action(f.Scenarios));return;
                }
                if(Inspect(ref m))return;
                if(m.Msg==Begin+2){
                    control.FindForm().Activate();
                    m.Result=control.Focus() && Native.GetForegroundWindow()==control.FindForm().Handle ? Program.Tag : Z;
                    return;
                }
                if(m.Msg==Begin){
                    live=true;edges=move=click=cap=order=0;
                    m.Result=TagValue();return;
                }
                if(m.Msg==End){
                    live=false;
                    m.Result=(IntPtr)Mask();
                    return;
                }
                if(live){
                    if(m.Msg==513){if(edges!=0)order=1;edges|=1;}
                    if(m.Msg==512 && (m.WParam.ToInt64()&1)!=0){if(edges!=1)order=1;move=1;}
                    if(m.Msg==514){if((edges&3)!=1)order=1;edges|=2;}
                    if(m.Msg==31)edges|=4;
                }
                base.WndProc(ref m);
                if(live && m.Msg==513 && GetCapture()==Handle)cap=1;
            }
            IntPtr TagValue(){return Program.Tag;}
        }
        public void Observe(){new Receiver(button);}
    }
    // Never synthesise global input. Only the marked fixture receives messages.
    static long Deliver(Point p){
        Check(ScreenToClient(child,ref p));
        IntPtr l=Pack(p);
        Check(Send(Begin,Z,Z)==1);
        Send(513,Tag,l);
        try {Send(512,Tag,l);}
        finally{Send(514,Z,l);}
        return Send(End,Z,Z);
    }
    static void Draw(IntPtr thumb,Rectangle r){
        var props=new Native.Thumb{dest=Native.Raw(r),flags=29,visible=1,opacity=255,client=1};
        Check(Native.DwmUpdateThumbnailProperties(thumb,ref props)==0);
    }
    static int MarkerMatch(Surface host,Rectangle dest,Color color,bool near=false){
        var spot=host.PointToScreen(new Point(dest.Left+dest.Width/2,dest.Top+dest.Height/9));
        if(WindowFromPoint(spot)!=host.Handle)return -1;
        var dc=Native.GetDC(Z);
        if(dc==Z)return -1;
        try{
            uint rgb=Native.GetPixel(dc,spot.X,spot.Y);
            if(rgb==uint.MaxValue || WindowFromPoint(spot)!=host.Handle)return -1;
            if(near)return Math.Abs((int)(rgb&255)-color.R)<=5 && Math.Abs((int)((rgb>>8)&255)-color.G)<=5 && Math.Abs((int)((rgb>>16)&255)-color.B)<=5?1:0;
            return rgb==(uint)(color.R+256*color.G+65536*color.B)?1:0;
        } finally{Native.ReleaseDC(Z,dc);}
    }
    static void Bench(string mode){
        bool split=mode!="benchA",wide=mode=="benchC";
        int[] widths={90,180,225,270,360,409,540,720};
        int n=20;
        File.WriteAllText("plan",mode+" "+(n*widths.Length*2));
        using(var host=new Surface())
        using(var display=split?new Glass():null)
        using(var log=new StreamWriter("bench.csv")){
            var screen=Screen.PrimaryScreen.WorkingArea;
            Check(screen.Width>=864 && screen.Height>=512);
            host.Bounds=new Rectangle(screen.X+(screen.Width-864)/2,screen.Y+(screen.Height-512)/2,864,512);
            if(mode=="benchD")File.WriteAllText("focus",Send(Begin+2,Z,Z).ToString());
            host.BackColor=Color.Black;host.Show();
            if(split){
                display.Bounds=host.Bounds;
                Check(Native.SetLayeredWindowAttributes(display.Handle,0,255,2));
                display.Show(host);
            }
            Application.DoEvents();
            var anchor=host.PointToScreen(Point.Empty);
            Check(Valid() && Native.SetWindowPos(source,host.Handle,0,0,0,0,0x13));
            IntPtr thumb;
            Check(Native.DwmRegisterThumbnail(split?display.Handle:host.Handle,source,out thumb)==0);
            try {
                var proc=Process.GetCurrentProcess();
                File.WriteAllText("config",screen.Width+" "+screen.Height+" "+GetDpiForWindow(source)+" "+Stopwatch.Frequency);
                log.WriteLine("width,fast,step,dx,pan,pre,post,placeUs,routeUs,sendUs,mask,flushUs,marker,cycleUs,elapsedUs,cpuUs,rss,leak,fixedZ,active");
                Draw(thumb,new Rectangle(80,50,360,196));
                Check(DwmFlush()==0);
                System.Threading.Thread.Sleep(100);
                long cpu=proc.TotalProcessorTime.Ticks,start=Now();
                foreach(int width in widths)for(int fast=0;fast<=1;fast++){
                    int height=(width*196+180)/360;
                    Point prev=Point.Empty;int last=0;
                    for(int j=0;j<n;j++){
                        long loop=Now();
                        Checkpoint();Application.DoEvents();
                        int wave=5-Math.Abs(5-j%10);
                        int pan=(fast==1?10:2)*(wave-2);
                        int dx=(fast==1?15:3)*(wave-2);
                        int x=432+dx,y=256+height/10;
                        var dest=new Rectangle(432-width/2+pan,256-height/2,width,height);
                        var p=new Point(x+anchor.X,y+anchor.Y);
                        var ideal=new Point(cell(x,dest.X,width,360),cell(y,dest.Y,height,196));
                        Point local;
                        int pre=Hit(p,ideal,out local);
                        var pos=new Point(p.X-ideal.X,p.Y-ideal.Y);
                        long a=Now();Place(pos);long place=Us(a);
                        int radius=wide?24:7;
                        var hole=new Rectangle(x-radius,y-radius,2*radius+1,2*radius+1);
                        hole.Intersect(dest);
                        var region=new Region(host.ClientRectangle);region.Exclude(hole);
                        host.Region=region;
                        Draw(thumb,dest);
                        int post=Hit(p,ideal,out local);
                        long route=Us(a),mask=0,send=0;
                        if(post==0){
                            long b=Now();mask=Deliver(p);send=Us(b);
                        }
                        // A successful hit is meaningless if the entire source came to the front.
                        var control=new Point(p.X+46,p.Y);
                        bool active=Native.GetForegroundWindow()==source;
                        int leak=Native.GetAncestor(WindowFromPoint(control),2)==source?1:0;
                        if(leak!=0 && Target()){
                            Check(Native.SetWindowPos(host.Handle,Z,0,0,0,0,0x13));
                        }
                        int fixedZ=WindowFromPoint(control)==host.Handle?1:0;
                        long flush=-1;int mark=-2;
                        if(j%4==3){
                            long b=Now();Check(DwmFlush()==0);flush=Us(b);
                            mark=MarkerMatch(host,dest,Marker);
                        }
                        if(fast==0)System.Threading.Thread.Sleep(8);
                        if(j==n-1)proc.Refresh();
                        log.WriteLine(String.Join(",",width,fast,j,j==0?0:p.X-prev.X,j==0?0:pan-last,pre,post,place,route,send,mask,flush,mark,Us(loop),Us(start),(proc.TotalProcessorTime.Ticks-cpu)/10,j==n-1?proc.WorkingSet64:0,leak,fixedZ,active?1:0));
                        prev=p;last=pan;
                    }
                    log.Flush();
                }
            } finally{Native.DwmUnregisterThumbnail(thumb);}
        }
    }
}
