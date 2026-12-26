using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static partial class Program {
    const int Change=0x8418;
    static readonly Color Green=Color.FromArgb(23,180,91);
    [DllImport("dwmapi")]static extern int DwmQueryThumbnailSourceSize(IntPtr h,out Size size);
    sealed partial class Target{
        Surface popup;
        public IntPtr ChangeScene(int op){
            if(op==1 || op==5){
                popup=new Surface{BackColor=Purple,Bounds=new Rectangle(Left+80,Top,200,48)};
                if(op==1)popup.Show(this);else popup.Show();
                Check(SetProp(popup.Handle,key,One));popup.Refresh();return popup.Handle;
            }
            if(op==2){popup.Left=Left+260;popup.Refresh();return popup.Handle;}
            if(op==0 && popup!=null){popup.Dispose();popup=null;}
            if(op==3||op==4){
                if(Controls.Count==0)Controls.Add(new Button{Bounds=new Rectangle(12,58,336,120),FlatStyle=FlatStyle.System,Text="Test"});
                BackColor=op==3?Green:Blue;Refresh();
            }
            return Z;
        }
    }
    static IntPtr Register(Surface view,IntPtr h){
        Check(Valid() && Native.Owned(h,owner.Id) && GetProp(h,key)==One);
        IntPtr thumb;
        Check(Native.DwmRegisterThumbnail(view.Handle,h,out thumb)==0);
        return thumb;
    }
    static void Draw(IntPtr thumb,Rectangle dest,string mode){
        var a=new Native.Thumb{dest=Native.Raw(dest),visible=1,opacity=255,flags=29,client=mode=="whole"?0:1};
        if(mode=="rect"){a.flags|=2;a.source=new Rectangle(0,0,360,196);}
        Check(Native.DwmUpdateThumbnailProperties(thumb,ref a)==0);
    }
    static void Drop(ref IntPtr thumb){
        if(thumb!=Z){Check(Native.DwmUnregisterThumbnail(thumb)==0);thumb=Z;}
    }
    static int Sentinel(Surface host,Point p){
        if(WindowFromPoint(p)!=host.Handle)return -1;
        var dc=Native.GetDC(Z);if(dc==Z)return -1;
        try{
            var rgb=Native.GetPixel(dc,p.X,p.Y);
            if(rgb==uint.MaxValue||WindowFromPoint(p)!=host.Handle)return -1;
            var colors=new[]{Blue,Green,Purple,Color.Black,Orange};
            for(int i=0;i<colors.Length;i++){
                var c=colors[i];
                int delta=Math.Max(Math.Abs((int)(rgb&255)-c.R),Math.Max(Math.Abs((int)((rgb>>8)&255)-c.G),Math.Abs((int)((rgb>>16)&255)-c.B)));
                if(delta<=5)return i+1;
            }
            return 0;
        }finally{Native.ReleaseDC(Z,dc);}
    }
    static Rectangle Box(int w){return new Rectangle(196,108,w,(w*196+180)/360);}
    static void Sample(StreamWriter log,Surface host,IntPtr thumb,string method,string phase,int w,long cost){
        var r=Box(w);
        var pt=host.PointToScreen(new Point(r.X+w/2,r.Y+r.Height/9));
        Application.DoEvents();long t=Now();Check(DwmFlush()==0);long wait=Us(t);
        int color=Sentinel(host,pt);
        Size size;Check(DwmQueryThumbnailSourceSize(thumb,out size)==0);
        log.WriteLine(String.Join(",",method,phase,w,color,size.Width,size.Height,cost,wait));
    }
    static void Composition(int run){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=1300 && area.Height>=560);
        Place(new Point(area.X+36,area.Y+36));
        using(var host=new Surface())
        using(var view=new Glass())
        using(var w=new StreamWriter("composition.csv")){
            host.Bounds=new Rectangle(area.Right-820,area.Top+32,820,500);
            host.BackColor=view.BackColor=Color.Black;
            host.Show();view.Cover(host);
            Check(host.PointToScreen(Box(90).Location).X>Native.Rect(source).Right+104);
            w.WriteLine("method,phase,width,color,sourceW,sourceH,apiUs,flushUs");
            string[] cases={"none","inside","cross","extra","whole","rect","unowned","overlap"};
            for(int j=0;j<cases.Length;j++){
                string method=cases[(j+run*3)%cases.Length];
                Check(Valid()&&Running());
                Ask(Change,(IntPtr)4,Z);
                IntPtr thumb=Register(view,source),second=Z,next=Z;
                try{
                    Draw(thumb,Box(90),method);Sample(w,host,thumb,method,"baseline",90,0);
                    Draw(thumb,Box(360),method);
                    if(method!="none")Ask(Change,method=="unowned"?(IntPtr)5:One,Z);
                    Sample(w,host,thumb,method,"open",360,0);
                    if(method!="none" && method!="inside"){
                        var h=Ask(Change,(IntPtr)2,Z);
                        Sample(w,host,thumb,method,"cross",360,0);
                        if(method!="cross"){
                            second=Register(view,h);
                            Draw(second,new Rectangle(456,108,200,48),"default");
                            Sample(w,host,thumb,method,"paired",360,0);
                            Drop(ref second);
                        }
                    }
                    Ask(Change,Z,Z);
                    foreach(int width in new[]{90,157,180}){
                        Draw(thumb,Box(width),method);
                        Sample(w,host,thumb,method,"closed",width,0);
                    }
                    Ask(Change,(IntPtr)3,Z);Draw(thumb,Box(90),method);
                    Sample(w,host,thumb,method,"green",90,0);
                    Sample(w,host,thumb,method,"settled",90,0);
                    bool overlap=method=="overlap";
                    long t=Now();
                    if(!overlap)Drop(ref thumb);
                    next=Register(view,source);
                    Draw(next,Box(90),method);
                    long api=Us(t);
                    Sample(w,host,next,method,"new",90,api);
                    t=Now();Drop(ref thumb);long release=Us(t);
                    Sample(w,host,next,method,"final",90,release);
                    w.Flush();
                }finally{Drop(ref next);Drop(ref second);Drop(ref thumb);}
            }
        }
    }
}
