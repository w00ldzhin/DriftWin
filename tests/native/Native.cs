using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Native {
    [StructLayout(LayoutKind.Sequential)] public struct GuiInfo {
        public int size,flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public Rectangle box;
    }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GuiInfo info);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    public static bool Captured(IntPtr h,int id){
        int actual;
        var thread=Program.GetWindowThreadProcessId(h,out actual);
        var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
        return actual==id && thread!=0 && GetGUIThreadInfo(thread,ref info) &&
            info.capture!=IntPtr.Zero && GetAncestor(info.capture,2)==h;
    }
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")] public static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("user32.dll")] public static extern bool EnumWindows(Visit callback,IntPtr param);
    public delegate bool Visit(IntPtr h,IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l);
    public static bool Owned(IntPtr hwnd,int id){
        int actual;
        return hwnd!=IntPtr.Zero && Program.GetWindowThreadProcessId(hwnd,out actual)!=0 && actual==id;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder text,int length);
    public static IntPtr Find(int id,Size size,string name){
        var result=IntPtr.Zero;
        EnumWindows(delegate(IntPtr h,IntPtr l){
            if(Owned(h,id) && IsWindowVisible(h)){
                Rectangle r;
                var caption=new System.Text.StringBuilder(80);
                GetWindowText(h,caption,80);
                if(caption.ToString()==name && GetWindowRect(h,out r) && r.Width-r.X==size.Width && r.Height-r.Y==size.Height){
                    result=h;return false;
                }
            }
            return true;
        },IntPtr.Zero);
        return result;
    }
    [StructLayout(LayoutKind.Sequential)] public struct Thumb {
        public uint flags;
        public Rectangle dest,source;
        public byte opacity;
        public int visible,client;
    }
    [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref Thumb properties);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("user32.dll")] public static extern uint GetMessagePos();
    [DllImport("user32.dll")] public static extern int GetMessageTime();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rectangle r);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int ht,uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,uint flag);
    public static Rectangle Rect(IntPtr h){
        Rectangle r;
        if(!GetWindowRect(h,out r))throw new Exception("Stale window");
        return Rectangle.FromLTRB(r.X,r.Y,r.Width,r.Height);
    }
    public static Rectangle Raw(Rectangle rect){
        return new Rectangle(rect.Left,rect.Top,rect.Right,rect.Bottom);
    }
}
sealed class Stats {
    readonly List<int> values=new List<int>();
    public void Add(int v){if(values.Count<200000)values.Add(v);}
    public int Count {get{return values.Count;}}
    public int Rank(int percent){
        return values.Count==0?0:values[(values.Count*percent+99)/100-1];
    }
    public override string ToString(){
        values.Sort();
        return String.Format("n={0},p50={1},p95={2},max={3}",values.Count,Rank(50),Rank(95),Rank(100));
    }
}
sealed class Snapshot:IDisposable {
    readonly System.IO.MemoryMappedFiles.MemoryMappedFile file;
    readonly System.IO.MemoryMappedFiles.MemoryMappedViewAccessor view;
    int version;
    public Snapshot(string id,bool create){
        string name="Local\\DriftWin-"+id;
        file=create?System.IO.MemoryMappedFiles.MemoryMappedFile.CreateNew(name,128):
            System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(name);
        view=file.CreateViewAccessor();
    }
    public void Write(int index,Rectangle dest,int sourceWidth,bool gesture){
        view.Write(0,++version);
        System.Threading.Thread.MemoryBarrier();
        view.Write(4,index);view.Write(8,dest.X);view.Write(12,dest.Y);
        view.Write(16,dest.Width);view.Write(20,sourceWidth);view.Write(24,gesture?1:0);
        view.Write(28,dest.Height);
        System.Threading.Thread.MemoryBarrier();
        view.Write(0,++version);
    }
    public int Read(out Rectangle dest,out double scale,out bool gesture){
        int v=view.ReadInt32(0);
        System.Threading.Thread.MemoryBarrier();
        int i=view.ReadInt32(4);
        dest=new Rectangle(view.ReadInt32(8),view.ReadInt32(12),view.ReadInt32(16),view.ReadInt32(28));
        scale=(double)dest.Width/view.ReadInt32(20);
        gesture=view.ReadInt32(24)==1;
        System.Threading.Thread.MemoryBarrier();
        return v==0 || (v&1)!=0 || view.ReadInt32(0)!=v ? -1:i;
    }
    public void Dispose(){view.Dispose();file.Dispose();}
}
