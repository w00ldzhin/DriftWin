using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

static class Entry17 {
    [STAThread] public static int Main(string[] args){return Program.Launch(args);}
}
static partial class Program {
    const int Cmd17=0x8470;
    [DllImport("user32")]static extern bool IsWindowEnabled(IntPtr h);
    static readonly Color[] Ink={Blue,Green,Purple,Orange};
    static int Digit(int i){return new[]{1,2,3,5}[i&3];}
    static int Token(int id){return Digit(id)+16*Digit(id>>2);}
    sealed class Edit17:TextBox {
        public int Expected;
        public long Received;
        public int Argument;
        protected override void WndProc(ref Message m){
            // Only arm one known lab message. No arbitrary keystrokes or payloads.
            if(Expected!=0&&m.Msg==Expected&&m.LParam.ToInt32()==Argument){
                Expected=0;Received=Now();
            }
            base.WndProc(ref m);
        }
    }
    sealed class Fixture17:Surface {
        readonly string role;
        readonly Edit17 box;
        readonly TrackBar slider;
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        ScopedInput input;
        int stamp,ack;
        IntPtr prior;
        internal Fixture17(string name){
            role=name;var a=Screen.PrimaryScreen.WorkingArea;
            Bounds=new Rectangle(a.Left+(name=="a"?12:395),a.Top+28,360,196);
            BackColor=Color.FromArgb(36,76,102);
            box=new Edit17{Multiline=true,WordWrap=false,ScrollBars=ScrollBars.Both,Bounds=new Rectangle(6,51,348,98)};
            for(int i=0;i<32;i++)box.AppendText("DriftWin "+name+" sample line "+i+"  abcdefghijklmnopqrstuvwxyz\r\n");
            box.Select(0,0);box.ScrollToCaret();
            int n=0;
            var btn=new Button{Bounds=new Rectangle(6,6,114,37),Text=name+" 0"};
            btn.Click+=delegate{btn.Text=role+" "+(++n);};
            slider=new TrackBar{Bounds=new Rectangle(124,6,230,38),TickStyle=TickStyle.None,Minimum=0,Maximum=100,Value=50};
            menu.Items.Add("DriftWin",null,delegate{btn.PerformClick();});box.ContextMenuStrip=menu;
            Controls.AddRange(new Control[]{btn,box,slider});
            var timer=new Timer{Interval=30};
            timer.Tick+=delegate{
                if(File.Exists("cancel")&&!File.Exists("released"+role)){
                    if(menu.Visible)menu.Close();
                    if(GetCapture()!=Z)ReleaseCapture();
                    if(Width!=360||Height!=196)Size=new Size(360,196);
                    Check(Native.SetWindowPos(Handle,(IntPtr)(-2),0,0,0,0,0x13));
                    if(prior==Z||GetAncestorRoot(prior)==Handle)SetFocus(prior);
                    if(GetCapture()==Z&&GetFocus()==prior&&Visible)File.WriteAllText("released"+role,"1");
                }
                if(File.Exists("quit")||guard.HasExited||life.ElapsedMilliseconds>57000)Close();
            };
            Shown+=delegate{
                Check(SetProp(Handle,key,One)&&SetProp(box.Handle,key,(IntPtr)23));
                prior=GetFocus();
                File.WriteAllText("start"+role,Process.GetCurrentProcess().Id+" "+Handle);
                File.Move("start"+role,"ready"+role);
                timer.Start();
            };
            FormClosed+=delegate{if(input!=null)input.Dispose();timer.Dispose();menu.Dispose();};
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            using(var lo=new SolidBrush(Ink[stamp&3]))
            using(var hi=new SolidBrush(Ink[(stamp>>2)&3])){
                e.Graphics.FillRectangle(lo,8,155,160,35);e.Graphics.FillRectangle(hi,192,155,160,35);
            }
        }
        protected override void WndProc(ref Message m){
            if(m.Msg!=Cmd17){base.WndProc(ref m);return;}
            int op=m.WParam.ToInt32(),v=m.LParam.ToInt32();
            m.Result=One;
            switch(op){
                case 0:stamp=v;Refresh();break;
                case 1:m.Result=box.Handle;break;
                case 2:ack=v;break;
                case 3:m.Result=(IntPtr)ack;break;
                case 4:m.Result=(IntPtr)box.SelectionLength;break;
                case 5:m.Result=menu.Visible?One:Z;menu.Close();break;
                case 6:
                    using(var dialog=new Surface{Bounds=new Rectangle(Left+16,Top+24,230,100)})
                    using(var timer=new Timer{Interval=130}){
                        bool shown=false;
                        dialog.Shown+=delegate{shown=dialog.Visible&&!IsWindowEnabled(Handle);timer.Start();};
                        timer.Tick+=delegate{dialog.Close();};
                        dialog.ShowDialog(this);m.Result=shown&&IsWindowEnabled(Handle)?One:Z;
                    }break;
                case 7:Width=v;break;
                case 8:BeginInvoke(new Action(Close));break;
                case 9:m.Result=(IntPtr)slider.Value;break;
                case 10:m.Result=PointToPacked();break;
                case 11:m.Result=(IntPtr)box.Received;break;
                case 12:box.Expected=0;box.Received=0;box.Argument=v;break;
                case 13:box.Expected=v;break;
                case 14:m.Result=Pack(new Point(box.SelectionStart,box.SelectionLength));break;
                case 15:
                    Check(input==null&&GetProp(m.LParam,key)==One);
                    input=new ScopedInput(Handle,m.LParam,role);break;
                default:m.Result=Z;break;
            }
        }
        IntPtr PointToPacked(){return Pack(PointToClient(box.PointToScreen(Point.Empty)));}
    }
    sealed class Partner:IDisposable{
        internal readonly Process Proc;
        internal readonly IntPtr H,Edit;
        public Partner(string role){
            string[] f=File.ReadAllText("ready"+role).Split(' ');
            Proc=Process.GetProcessById(int.Parse(f[0]));H=(IntPtr)long.Parse(f[1]);
            Check(Proc.Handle!=Z&&Alive());
            Edit=Cmd(1,0);Check(ChildOK());
        }
        public bool Alive(){return !Proc.HasExited&&!guard.HasExited&&Native.Owned(H,Proc.Id)&&GetProp(H,key)==One;}
        public bool ChildOK(){return Alive()&&Native.Owned(Edit,Proc.Id)&&GetAncestorRoot(Edit)==H&&GetProp(Edit,key)==(IntPtr)23;}
        public IntPtr Cmd(int op,int arg){
            IntPtr result=Z;
            Check(Alive()&&Remote(H,Cmd17,(IntPtr)op,(IntPtr)arg,2,1000,out result)!=Z);
            return result;
        }
        public void Move(Point pt,IntPtr after){
            Check(Alive()&&Native.SetWindowPos(H,after,pt.X,pt.Y,0,0,0x11));
            Check(Native.Rect(H)==new Rectangle(pt,new Size(360,196)));
        }
        public void Dispose(){Proc.Dispose();}
    }
    public static int Launch(string[] args){
        try{
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            Check(SetThreadDpiAwarenessContext((IntPtr)(-4))!=Z);
            key=args[1];guard=Process.GetProcessById(int.Parse(args[2]));
            Check(!guard.HasExited&&guard.Handle!=Z&&key.StartsWith("Drift15-")&&new DirectoryInfo(".").Name==key);
            var mode=args[0];
            if(mode=="a"||mode=="b"||mode=="c"){
                using(var app=new Fixture17(mode))Application.Run(app);
            }else{
                using(var a=new Partner("a"))
                using(var b=new Partner("b")){
                    Check(a.Proc.Id!=b.Proc.Id&&Running());
                    owner=a.Proc;source=a.H;
                    Unified(mode,new[]{a,b});
                }
            }
            return 0;
        }catch(Exception ex){
            if(key!=null&&new DirectoryInfo(".").Name==key)File.WriteAllText("failure"+args[0],ex.GetType().Name+" "+ex.HResult+" "+ex.StackTrace);
            return 52;
        }finally{if(GetCapture()!=Z)ReleaseCapture();}
    }
}
