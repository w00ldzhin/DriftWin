using System;
using System.Runtime.InteropServices;
static class Tests {
    static void Check(bool ok){if(!ok)throw new Exception("Test failed");}
    public static void Run(){
        Check(IntPtr.Size==8 && Marshal.SizeOf(typeof(Pad.Touch))==144);
        var g=new Gesture();
        g.Step(0,0,100,0,1);
        g.Step(0,20,100,20,1);
        g.Step(0,20,100,20,2);
        Check(g.Frames==3 && g.Pan==20 && g.Span==0 && g.Crossed);
        g.Step(-10,20,110,20,2);
        Check(g.Span==20 && g.Pan==20);
        double[] zoom={0.25,0.5,1.0,1.5};
        int[] next={176,92,50,36};
        int[] errors={-44,-20,-8,-4};
        for(int i=0;i<4;i++){
            int prior=Follow.Left(330,300,0,zoom[i]);
            int moved=Follow.Left(342,300,8,zoom[i]);
            Check(342-moved==next[i] && moved-prior==errors[i]);
        }
        Check(Follow.Left(299,300,0,2)==300);
        var stats=new Stats();
        Check(stats.ToString()=="n=0,p50=0,p95=0,max=0");
        for(int i=20;i>=1;i--)stats.Add(i);
        Check(stats.ToString()=="n=20,p50=10,p95=19,max=20");
        Check(Marshal.SizeOf(typeof(Native.Thumb))==48);
        Check(Marshal.SizeOf(typeof(Native.GuiInfo))==72);
        Check(Follow.PinCapture(2,1,true,false));
        Check(!Follow.PinCapture(2,1,false,false));
        Check(!Follow.PinCapture(-1,1,true,false));
        Check(!Follow.PinCapture(2,2,true,true));
        Check(!Follow.PinCapture(2,1,true,true));
        Check(!Follow.ExitOnSwitch(false,false));
        Check(!Follow.ExitOnSwitch(true,true));
        Check(Follow.ExitOnSwitch(true,false));
    }
}
