using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static partial class Program {
    [DllImport("user32")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr h,string key,IntPtr data);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h,string key);
    [DllImport("user32")] static extern IntPtr GetCapture();
    [DllImport("user32")] static extern bool ReleaseCapture();
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h,int m,IntPtr w,IntPtr l,uint opt,uint ms,out IntPtr result);
    [DllImport("dwmapi")] static extern int DwmFlush();
    static readonly IntPtr Z=IntPtr.Zero,One=(IntPtr)1;
    static readonly Color Blue=Color.FromArgb(27,132,209);
    static readonly Color Purple=Color.FromArgb(185,38,220);
    static string key;
    static IntPtr source;
    static Process owner,guard;
    static Stopwatch life=Stopwatch.StartNew();
    static long Now(){return Stopwatch.GetTimestamp();}
    static long Us(long start){return (long)((Now()-start)*1e6/Stopwatch.Frequency);}
    static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){
        if(!ok){
            if(key!=null&&new DirectoryInfo(".").Name==key)File.WriteAllText("invariant",line.ToString());
            throw new InvalidOperationException("trial invariant");
        }
    }
    static bool Running(){
        return !guard.HasExited && life.ElapsedMilliseconds<54500 && !File.Exists("../STOP")&&!File.Exists("exit");
    }
    static bool Valid(){
        return !guard.HasExited && !owner.HasExited && Native.Owned(source,owner.Id) && GetProp(source,key)==One;
    }
    static void Place(Point pos){
        Check(Valid() && Native.SetWindowPos(source,Z,pos.X,pos.Y,0,0,0x15));
        Check(Native.Rect(source)==new Rectangle(pos,new Size(360,196)));
    }
    static IntPtr Ask(int code,IntPtr w,IntPtr l){
        IntPtr result=Z;
        Check(Valid() && SendMessageTimeout(source,code,w,l,2,1200,out result)!=Z);
        return result;
    }
    static IntPtr Pack(Point p){return (IntPtr)((p.X&65535)|(p.Y<<16));}
    static Point Unpack(long n){return new Point((short)n,(short)(n>>16));}
    static int Map(int x,int left,int d,int extent){return (int)Math.Floor((x-left)*(double)extent/d);}
    class Surface:Form {
        protected override bool ProcessCmdKey(ref Message m,Keys keys){
            if(keys==Keys.Escape){File.WriteAllText("exit","");return true;}
            return base.ProcessCmdKey(ref m,keys);
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        public Surface(){
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
            BackColor=Blue;DoubleBuffered=true;
        }
    }
    sealed class Glass:Surface{
        protected override CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x08000000;return p;}
        }
        public void Cover(Surface host){
            Bounds=host.Bounds;
            Check(Native.SetLayeredWindowAttributes(Handle,0,255,2));
            Show(host);Application.DoEvents();
        }
    }
    static readonly Color Orange=Color.FromArgb(223,123,17);
    sealed partial class Target:Surface{
        [DllImport("user32",EntryPoint="GetRawInputData")]static extern uint RawMouse(IntPtr h,uint code,[Out]byte[] data,ref uint n,uint header);
        void ButtonEdge(ref Message msg){
            if(msg.Msg!=255||recorder==null||!live||!recorder.Scope(Unpack(Native.GetMessagePos())))return;
            uint n=48;
            var data=new byte[n];
            if(RawMouse(msg.LParam,0x10000003,data,ref n,24)!=48||BitConverter.ToUInt32(data,0)!=0)return;
            int edge=data[28]&3;
            if(edge!=0)File.AppendAllText("edges.csv",Now()+","+edge+"\n");
        }
        partial void Observe(ref Message m,ref bool done);
        protected override void WndProc(ref Message m){
            if(m.Msg==FaultCall){m.Result=FaultAction(m.WParam.ToInt32());return;}
            if(m.Msg==0x8458){m.Result=EditProbe(m.WParam.ToInt32());return;}
            if(m.Msg==0x8457){m.Result=Setup(m.WParam.ToInt32());return;}
            if(m.Msg==Change){m.Result=ChangeScene(m.WParam.ToInt32());return;}
            if(m.Msg==ControlCase){m.Result=ControlAction(m.WParam.ToInt32(),m.LParam);return;}
            if(m.Msg==0x8456){m.Result=RegisterTouchpadCapableThread(m.WParam!=Z)?One:Z;return;}
            ButtonEdge(ref m);
            bool done=false;Observe(ref m,ref done);
            if(!done)base.WndProc(ref m);
        }
    }
    static void Fixture(){
        using(var f=new Target())
        using(var timer=new Timer()){
            var a=Screen.PrimaryScreen.WorkingArea;
            f.Bounds=new Rectangle(a.X+20,a.Y+20,360,196);
            f.Shown+=delegate{
                Check(SetProp(f.Handle,key,One));
                File.WriteAllText("tmp",Process.GetCurrentProcess().Id+" "+f.Handle);
                File.Move("tmp","ready");
            };
            timer.Interval=25;
            timer.Tick+=delegate{
                if(File.Exists("cancel") && !File.Exists("released")){
                    f.Recover();
                    if(GetCapture()!=Z)ReleaseCapture();
                    if(GetCapture()==Z)File.WriteAllText("released","");
                }
                if(File.Exists("quit")||guard.HasExited||life.ElapsedMilliseconds>59000)f.Close();
            };
            timer.Start();Application.Run(f);
        }
    }
    [STAThread] static int Main(string[] args){
        try{
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            Check(SetThreadDpiAwarenessContext((IntPtr)(-4))!=Z);
            key=args[1];guard=Process.GetProcessById(int.Parse(args[2]));
            Check(!guard.HasExited && key.StartsWith("Drift15-") && new DirectoryInfo(".").Name==key);
            if(args[0]=="fixture"){Fixture();return 0;}
            var ids=File.ReadAllText("ready").Split(' ');
            owner=Process.GetProcessById(int.Parse(ids[0]));source=(IntPtr)long.Parse(ids[1]);
            Check(owner.Handle!=Z && guard.Handle!=Z && Running()&&Valid());
            File.WriteAllText("frequency",Stopwatch.Frequency.ToString());
            switch(args[0]){
                case "benchPairs1":case "benchPairs2":case "benchPairs3":Pairs(int.Parse(args[0].Substring(10)));break;
                case "benchPrime1":case "benchPrime2":case "benchPrime3":Pairs(int.Parse(args[0].Substring(10)),true);break;
                case "benchWorkspace1":case "benchWorkspace2":case "benchWorkspace3":Workspace(int.Parse(args[0].Substring(14)));break;
                case "benchGraph1":case "benchGraph2":case "benchGraph3":CompareGraph(int.Parse(args[0].Substring(10)),false);break;
                case "benchIsolated":CompareGraph(1,true);break;
                case "benchRays":Rays();break;
                case "benchRpc":case "benchLoss":case "close":case "kill":case "captureKill":case "hang":Fault(args[0]);break;
                case "benchDual":Stand(true);break;
                case "benchOpt1":case "benchOpt2":case "benchOpt3":Occlusion(int.Parse(args[0].Substring(8)));break;
                case "benchCheck":Board(true,false);break;
                case "benchBoard":Board(false,false);break;
                case "benchText":Board(false,true);break;
                case "benchCompare1":case "benchCompare2":case "benchCompare3":Compare(int.Parse(args[0].Substring(12)));break;
                case "benchSmoke":Stand(false);break;
                case "benchPad":Lab(false);break;
                case "benchAim":Lab(true);break;
                default: throw new ArgumentException();
            }
            return 0;
        }catch(Exception e){
            if(key!=null && new DirectoryInfo(".").Name==key)File.WriteAllText("error",e.GetType().Name+" "+e.HResult+" "+e.StackTrace);
            return 52;
        }finally{if(GetCapture()!=Z)ReleaseCapture();}
    }
}
