using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static partial class Program {
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr h,string key,IntPtr data);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h,string key);
    [DllImport("user32")] static extern IntPtr GetCapture();
    [DllImport("user32")] static extern bool ReleaseCapture();
    [DllImport("user32")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("dwmapi")] static extern int DwmFlush();
    [DllImport("native15",CallingConvention=CallingConvention.Cdecl)] static extern int cell(int p,int start,int d,int s);
    static readonly IntPtr Z=IntPtr.Zero, Tag=(IntPtr)1;
    static string key;
    static IntPtr source;
    static Process owner,guard;
    static Stopwatch life=Stopwatch.StartNew();
    static void Check(bool yes){if(!yes)throw new InvalidOperationException("trial precondition");}
    static bool Valid(){
        return !guard.HasExited && !owner.HasExited && Native.Owned(source,owner.Id) && GetProp(source,key)==Tag;
    }
    static void Checkpoint(){
        Check(Valid() && life.ElapsedMilliseconds<53000 && !File.Exists("../STOP"));
    }
    static void Place(Point p){
        Check(Valid() && Native.SetWindowPos(source,Z,p.X,p.Y,0,0,0x15));
        Check(Native.Rect(source)==new Rectangle(p,new Size(360,196)));
    }
    class Surface:Form {
        protected override bool ShowWithoutActivation{get{return true;}}
        public Surface(){
            FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
        }
    }
    static readonly Color Marker=Color.FromArgb(27,132,209);
    static void Fixture(){
        using(var f=new FixtureForm())
        using(var timer=new Timer()){
            Point pos=Screen.PrimaryScreen.WorkingArea.Location;
            pos.Offset(30,30);
            f.Bounds=new Rectangle(pos,new Size(360,196));
            f.BackColor=Marker;
            f.Shown+=delegate{
                Check(SetProp(f.Handle,key,Tag));
                File.WriteAllText("tmp",Process.GetCurrentProcess().Id+" "+f.Handle+" "+f.Child());
                File.Move("tmp","ready");
            };
            timer.Interval=20;
            timer.Tick+=delegate{
                if(File.Exists("cancel") && !File.Exists("released")){
                    IntPtr h=GetCapture();
                    if(h!=Z && Native.Owned(h,Process.GetCurrentProcess().Id)){
                        if(h==f.button.Handle)File.WriteAllText("held","");
                        SendMessage(h,31,Z,Z);
                        if(GetCapture()!=Z)ReleaseCapture();
                    }
                    if(GetCapture()==Z)File.WriteAllText("released","");
                }
                if(File.Exists("quit") || File.Exists("close") || guard.HasExited || life.ElapsedMilliseconds>59000)f.Close();
            };
            timer.Start();Application.Run(f);
        }
    }
    sealed partial class FixtureForm:Surface {
        public Button button=new Button {Bounds=new Rectangle(12,58,336,120),FlatStyle=FlatStyle.System,Text="DriftWin 1.5"};
        public IntPtr Child(){
            Controls.Add(button);Check(SetProp(button.Handle,key,Program.Tag));Observe();return button.Handle;
        }
    }
    static void Fault(string mode){
        var home=Native.Rect(source);
        Place(new Point(home.X+92,home.Y+52));
        if(mode=="captureKill"){
            Check(Send(Begin+2,Z,Z)==1);
            Send(513,Tag,Pack(new Point(80,25)));
            Check(Native.Captured(source,owner.Id));
        }
        File.WriteAllText("moved","");
        switch(mode){
            case "normal":break;
            case "hang":case "kill":case "captureKill":System.Threading.Thread.Sleep(20000);break;
            case "unhandled":
                // A terminal handler avoids interactive crash UI in this worker.
                AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs args){
                    Environment.Exit(args.IsTerminating?53:54);
                };
                var t=new System.Threading.Thread(new System.Threading.ThreadStart(delegate{
                    throw new InvalidOperationException("test thread");
                }));
                t.Start();t.Join(1500);return;
            case "close":
                File.WriteAllText("close","");Check(owner.WaitForExit(1500)&&!Valid());break;
            case "composition":
                var thumb=new Native.Thumb{flags=8,visible=1};
                Check(Native.DwmUpdateThumbnailProperties(Z,ref thumb)!=0);break;
            case "stale":
                var saved=key;key+="-invalid";
                Check(!Valid());key=saved;break;
            case "exception":throw new ApplicationException("controlled");
            default:throw new ArgumentException();
        }
    }
    [STAThread] static int Main(string[] args){
        try {
            Check(SetThreadDpiAwarenessContext((IntPtr)(-4))!=Z);
            key=args[1];guard=Process.GetProcessById(int.Parse(args[2]));
            Check(!guard.HasExited && key.StartsWith("Drift15-") && new DirectoryInfo(".").Name==key);
            if(args[0]=="fixture")Fixture();
            else{
                var ids=File.ReadAllText("ready").Split(' ');
                owner=Process.GetProcessById(int.Parse(ids[0]));source=(IntPtr)long.Parse(ids[1]);
                Checkpoint();
                child=(IntPtr)long.Parse(ids[2]);
                if(args[0].StartsWith("bench"))Bench(args[0]);
                else if(args[0]=="queue")Queue();
                else if(args[0]=="windows")Windows();
                else if(args[0]=="motion")Motion();
                else if(args[0]=="optics")Optics();
                else Fault(args[0]);
            }
            return 0;
        } catch(ApplicationException){return 51;}
        catch(Exception e){File.WriteAllText("error",e.GetType().Name+" "+e.StackTrace);return 52;}
    }
}
