using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Program {
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpi);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    public static string Folder;
    public static bool Child;
    public static string Role="host";
    public static void Log(string s){
        File.AppendAllText(Path.Combine(Folder,Role+".log"),s+Environment.NewLine);
    }
    [STAThread] static int Main(string[] args){
        try {
            if(args.Length==1 && args[0]=="test"){Tests.Run();return 0;}
            if(SetThreadDpiAwarenessContext(new IntPtr(-4))==IntPtr.Zero)return 2;
            if(args.Length<2||Path.GetFileName(args[1])!=args[1]||!args[1].StartsWith("trial-"))return 3;
            Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,args[1]);
            Child=args.Length==3;
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            if(args.Length==4 && (args[2]=="source" || args[2]=="sink")){
                Role=args[2];
                int remaining=4;
                for(int i=0;i<4;i++){
                    var form=new Receiver(args,i);
                    form.FormClosed+=delegate{if(--remaining==0)Application.ExitThread();};
                    form.Show();
                }
                Application.Run();
            }else if(args[0]=="motion" || args[0]=="sweep" || args[0]=="crash" ||
                     args[0]=="split" || args[0]=="verify" || args[0]=="abort" || args[0]=="switch"){
                Application.Run(new Motion(args));
            }else{
                if(Child)Role="receiver";
                Application.Run(new Gate(args));
            }
            return 0;
        }catch(Exception e){if(Folder!=null)Log("error="+e.GetType().Name+" "+e.Message);return 1;}
    }
}

sealed class Gate:Form {
    readonly bool child=Program.Child;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Pad pad=new Pad();
    RangeProbe probe;
    readonly Timer timer=new Timer();
    readonly Rectangle hole=new Rectangle(460,105,390,275);
    readonly Rectangle left=new Rectangle(30,105,390,275);
    readonly string mode;
    Process peer;
    int seconds,moves,clicks,wheel,hWheel,activeTicks,hostTicks,peerTicks;
    bool ready;
    string last="";
    public Gate(string[] args){
        mode=args[0];
        seconds=mode=="check"?4:mode=="range"?55:85;
        var wa=Screen.PrimaryScreen.WorkingArea;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        Bounds=new Rectangle(wa.Left+(wa.Width-880)/2,wa.Top+(wa.Height-460)/2,880,460);
        DoubleBuffered=true;
        Text=child?"DriftWin native receiver":"DriftWin PTP gate";
        TopMost=!child;
        if(!child){
            SetOpen(true);
            var info=new ProcessStartInfo(Application.ExecutablePath,mode+" "+args[1]+" "+Process.GetCurrentProcess().Id);
            info.UseShellExecute=false;
            peer=Process.Start(info);
        }else peer=Process.GetProcessById(int.Parse(args[2]));
        pad.Report=delegate(string s){Program.Log(s+" tick="+(uint)Environment.TickCount);last=s;};
        pad.Reset=delegate{};
        pad.Sample=delegate{};
        timer.Interval=100;
        timer.Tick+=Tick;
    }
    void SetOpen(bool open){
        var region=new Region(ClientRectangle);
        if(open)region.Exclude(hole);
        Region=region;
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        bool capable=!child || mode=="both";
        if(capable && !Pad.RegisterTouchpadCapableWindow(Handle,true))throw new Exception("PTP registration");
        if(!child && !Program.RegisterHotKey(Handle,1,0x4003,0x51))throw new Exception("Hotkey unavailable");
        if(!child && mode=="range"){
            probe=new RangeProbe{SetOpen=SetOpen};
            probe.Start(Handle);
            pad.Sample=delegate{probe.Open(true);};
        }
        Program.Log("ready capable="+capable);
        ready=true;
        timer.Start();
    }
    void Tick(object sender,EventArgs e){
        if(probe!=null)probe.Tick();
        if(peer.HasExited || clock.Elapsed.TotalSeconds>=seconds+(child?3:0)){Close();return;}
        if(!child){
            int pid;
            bool a=Program.WindowFromPoint(PointToScreen(new Point(230,220)))==Handle;
            Program.GetWindowThreadProcessId(Program.WindowFromPoint(PointToScreen(new Point(660,220))),out pid);
            if(a)hostTicks++;
            if(pid==peer.Id)peerTicks++;
            if(a && pid==peer.Id)activeTicks++;
        }
        Invalidate();
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){Close();return;}
        if(ready){
            if(probe!=null && (m.Msg==0xff || m.Msg==0x239 || m.Msg==0x23a || m.Msg==0x201)){
                var location=PointToClient(Cursor.Position);
                probe.Receive(m.Msg,left.Contains(location)?1:hole.Contains(location)?2:0);
            }
            if(m.Msg==0x200)moves++;
            if(m.Msg==0x201){
                clicks++;
                Program.Log("click tick="+(uint)Environment.TickCount+" two="+pad.Two+" v="+wheel+" h="+hWheel);
            }
            if(m.Msg==0x20A)wheel++;
            if(m.Msg==0x20E)hWheel++;
            if(m.Msg>=0x245 && m.Msg<=0x24C){
                var p=PointToClient(Cursor.Position);
                if(pad.Read(ref m,left.Contains(p)?1:hole.Contains(p)?2:0)){m.Result=IntPtr.Zero;return;}
            }
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        ready=false;timer.Stop();
        if(!child)Program.UnregisterHotKey(Handle,1);
        pad.End("closed");
        Program.Log(pad.Summary());
        if(probe!=null)Program.Log(probe.Summary());
        if(!child)Program.Log("A="+hostTicks+" B="+peerTicks);
        Program.Log(String.Format("mouse moves={0} down={1} wheel={2} hwheel={3} verifiedTicks={4}",moves,clicks,wheel,hWheel,activeTicks));
        base.OnFormClosed(e);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.Clear(Color.FromArgb(21,27,42));
        using(var f=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new Font("Segoe UI",22,FontStyle.Bold,GraphicsUnit.Pixel)){
            var r=child?hole:left;
            g.FillRectangle(child?Brushes.Teal:Brushes.RoyalBlue,r);
            int x=r.X+25;
            g.DrawString(child?"B   /   Окно другого процесса":"A   /   Холст",b,Brushes.White,x,130);
            g.DrawString("Кликните здесь. Затем выполните",f,Brushes.White,x,185);
            g.DrawString("сдвиг двумя пальцами и pinch.",f,Brushes.White,x,211);
            g.DrawString("Клики  "+clicks+"     Кадры PTP  "+pad.Two,f,Brushes.White,x,268);
            g.DrawString("Колесо V/H  "+wheel+" / "+hWheel+"     Жесты  "+pad.Ended,f,Brushes.White,x,295);
            if(!child){
                g.DrawString("DriftWin   /   1.4    •    Тачпад и мышь",b,Brushes.White,30,18);
                g.DrawString(mode=="range"?"Сначала сдвиг слева. Затем сдвиг и pinch справа. При касании зелёная область может мигнуть.":"1. Синяя область     2. Зелёная     3. Начните жест слева, одновременно ведите мышь вправо",f,Brushes.White,30,61);
                if(probe!=null && probe.Closed)g.FillRectangle(Brushes.Teal,hole);
                g.DrawString("Ctrl + Alt + Q     •     "+Math.Max(0,seconds-(int)clock.Elapsed.TotalSeconds)+" с",f,Brushes.White,635,28);
                g.DrawString(last,f,Brushes.White,30,408);
            }
        }
    }
}
