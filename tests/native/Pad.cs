using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class Gesture {
    double x,y,d;
    public int Frames,Start;
    public double Span,Pan;
    public bool Crossed;
    public void Step(int x0,int y0,int x1,int y1,int zone){
        double cx=(x0+x1)/2.0,cy=(y0+y1)/2.0;
        double distance=Math.Sqrt(Math.Pow(x0-x1,2)+Math.Pow(y0-y1,2));
        if(Frames++==0){x=cx;y=cy;d=distance;Start=zone;}
        if(zone!=Start)Crossed=true;
        Pan=Math.Max(Pan,Math.Sqrt(Math.Pow(cx-x,2)+Math.Pow(cy-y,2)));
        Span=Math.Max(Span,Math.Abs(distance-d));
    }
}
sealed class Pad {
    [StructLayout(LayoutKind.Sequential)] public struct Touch {
        public uint type,id,frame,flags;
        public IntPtr device,target;
        public Point screen,metric,raw,metricRaw;
        public uint time,history;
        public int input;
        public uint keys;
        public ulong performance;
        public uint change,touchFlags,mask;
        public Rectangle contact,contactRaw;
        public uint orientation,pressure;
    }
    [DllImport("user32.dll")] static extern bool GetPointerType(uint id,out uint type);
    [DllImport("user32.dll")] static extern bool GetPointerFrameTouchpadInfo(uint id,ref uint n,[Out] Touch[] data);
    [DllImport("user32.dll")] public static extern bool RegisterTouchpadCapableWindow(IntPtr h,bool enable);
    uint? last;
    readonly Touch[] points=new Touch[16];
    Gesture g;
    public int Down,Updates,Up,Lost,ReadErrors,TypeErrors,Two,Ended;
    public Action<string> Report;
    public Action<Point,Point,Point> Sample;
    public Action Reset;
    public void End(string reason){
        if(g==null)return;
        if(reason=="up")Ended++;
        Report(String.Format("gesture start={0} frames={1} pan={2:F0} span={3:F0} crossed={4} end={5}",g.Start,g.Frames,g.Pan,g.Span,g.Crossed,reason));
        g=null;
        if(Reset!=null)Reset();
    }
    public bool Read(ref Message m,int zone){
        int msg=m.Msg;
        if(msg==0x24C){Lost++;End("capture");last=null;return false;}
        if(msg<0x245 || msg>0x247)return false;
        uint id=(uint)(m.WParam.ToInt64()&65535),kind;
        if(!GetPointerType(id,out kind)){TypeErrors++;return false;}
        if(kind!=5)return false;
        if(msg==0x246)Down++;else if(msg==0x247)Up++;else Updates++;
        uint n=(uint)points.Length;
        if(!GetPointerFrameTouchpadInfo(id,ref n,points)||n==0||n>points.Length){ReadErrors++;End("error");return true;}
        if(last==points[0].frame)return true;
        last=points[0].frame;
        if(n!=2 || (points[0].flags&0x8004)!=4 || (points[1].flags&0x8004)!=4){
            if(((points[0].flags | (n>1?points[1].flags:0))&0x8000)!=0)End("cancel");
            else End("up");
            return true;
        }
        Two++;
        if(g==null)g=new Gesture();
        var a=points[0].metric;var b=points[1].metric;
        g.Step(a.X,a.Y,b.X,b.Y,zone);
        if(Sample!=null)Sample(a,b,points[0].screen);
        return true;
    }
    public string Summary(){
        return String.Format("pad down={0} updates={1} up={2} two={3} ended={4} lost={5} errors={6} typeErrors={7}",Down,Updates,Up,Two,Ended,Lost,ReadErrors,TypeErrors);
    }
}
