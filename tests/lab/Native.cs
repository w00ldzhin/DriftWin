using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;
public static class LabNative {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int l,t,r,b; }
    [StructLayout(LayoutKind.Sequential)] public struct Gui {
        public int size, flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public Rect rect;
    }
    delegate bool Callback(IntPtr h,IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int id,out Rect r,int size);
    public static Rect Frame(IntPtr h,int width,int height) {
        Rect r;
        if(DwmGetWindowAttribute(h,9,out r,Marshal.SizeOf(typeof(Rect)))==0 && r.r-r.l==width && r.b-r.t==height) return r;
        return Bounds(h);
    }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
    public static bool Purple(IntPtr canvas,int x,int y) {
        if(Class(canvas)!="DriftWinCanvas") throw new Exception("Expected canvas");
        Point p=new Point{x=x,y=y};
        if(!ClientToScreen(canvas,ref p))return false;
        var dc=GetDC(IntPtr.Zero);
        try {
            uint c=GetPixel(dc,p.x,p.y);
            return (c>>16)>180 && (c&255)>120 && (c&255)<180 && ((c>>8)&255)<145;
        } finally {ReleaseDC(IntPtr.Zero,dc);}
    }
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("user32.dll")] public static extern int GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,int flags);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int t,ref Gui gui);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,int id,IntPtr w,IntPtr l);
    public static int Pid(IntPtr h){int pid;GetWindowThreadProcessId(h,out pid);return pid;}
    public static IntPtr[] Visible(){
        var v=new List<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr p){if(IsWindowVisible(h))v.Add(h);return true;},IntPtr.Zero);
        return v.ToArray();
    }
    public static string Title(IntPtr h){var s=new StringBuilder(160);GetWindowText(h,s,160);return s.ToString();}
    public static string Class(IntPtr h){var s=new StringBuilder(160);GetClassName(h,s,160);return s.ToString();}
    public static Rect Bounds(IntPtr h){Rect r;if(!GetWindowRect(h,out r))throw new Exception("Stale HWND"); return r;}
    public static Gui Thread(IntPtr h){
        int pid; var g=new Gui();g.size=Marshal.SizeOf(g);
        if(!GetGUIThreadInfo(GetWindowThreadProcessId(h,out pid),ref g))throw new Exception("No GUI thread");
        return g;
    }
    public static bool Mouse(IntPtr h,int m,int x,int y,int keys){
        if(Class(h)!="DriftWinCanvas") throw new Exception("Expected canvas");
        if(m==522) {var p=new Point{x=x,y=y}; ClientToScreen(h,ref p); x=p.x;y=p.y;}
        return PostMessage(h,m,(IntPtr)keys,(IntPtr)((y<<16)|(x&65535)));
    }
    struct Point {public int x,y;}
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    public static int[] Origin(IntPtr h){
        Point p=new Point();
        if(!ClientToScreen(h,ref p))throw new Exception("Stale HWND");
        return new[]{p.x,p.y};
    }
}
