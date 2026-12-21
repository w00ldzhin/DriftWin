using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Only creates and moves disposable windows owned by this thread.
public sealed class Aperture : Form {
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams; cp.ExStyle|=0x08000000; return cp;}
    }
    public Aperture(int x,int width) {
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        TopMost=true;
        Bounds=new Rectangle(x,100,width,200);
        Show();
    }
    public void Cut(int x) {
        var region=new Region(ClientRectangle);
        region.Exclude(new Rectangle(x-Left-1,79,3,3));
        Region=region;
    }
    public int Check(int x) {
        var p=new Point(x,180);
        if(WindowFromPoint(p)!=Handle)throw new Exception("Unexpected hit");
        return PointToClient(p).X;
    }
    public void Align(int x){
        Left=x;
        if(Left!=x || Width!=320 || Height!=200)throw new Exception("Position or size");
    }
}
