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
    }
}
