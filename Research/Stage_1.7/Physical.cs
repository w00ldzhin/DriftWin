using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
static partial class Program {
    sealed class ScopedInput:IMessageFilter,IDisposable{
        readonly IntPtr own,canvas;
        readonly StreamWriter log;
        int n;
        bool Raw(bool stop){
            var device=stop?Z:own;
            uint flags=stop?1u:0u;
            Device[] types={new Device{page=1,usage=2,flags=flags,hwnd=device},
                new Device{page=13,usage=5,flags=flags,hwnd=device}};
            return RegisterRawInputDevices(types,2,System.Runtime.InteropServices.Marshal.SizeOf(typeof(Device)));
        }
        public ScopedInput(IntPtr h,IntPtr workspace,string role){
            own=h;canvas=workspace;
            Check(GetProp(own,key)==One&&GetProp(canvas,key)==One&&Raw(false));
            log=new StreamWriter("physical-"+role+".csv");
            log.WriteLine("qpc,age,msg,device,origin,raw,pt,x,y,rootX,rootY,focus,capture");
            Application.AddMessageFilter(this);
        }
        public bool PreFilterMessage(ref Message m){
            int msg=m.Msg;
            if(GetAncestorRoot(m.HWnd)!=own)return false;
            if(msg==256&&m.WParam.ToInt64()==27){File.WriteAllText("exit","");return false;}
            if(n>=48000||!(msg==255||msg==31||msg==533||msg>=512&&msg<=526||msg>=581&&msg<=583))return false;
            long q=Now();
            int age=unchecked(Environment.TickCount-(int)Native.GetMessageTime());
            Point p=Unpack(Native.GetMessagePos());
            if(!Local(canvas,p)||!Local(canvas,Cursor.Position))return false;
            Origin o;if(!GetCurrentInputMessageSource(out o))o=new Origin();
            var rect=Native.Rect(canvas);var root=Native.Rect(own);
            log.WriteLine(String.Join(",",q,age,msg,o.device,o.origin,msg==255?RawClass(m.LParam):"none",Kind(ref m),
                p.X-rect.X,p.Y-rect.Y,root.X-rect.X,root.Y-rect.Y,Yes(GetFocus()==m.HWnd),Yes(GetCapture()==m.HWnd)));
            n++;return false;
        }
        public void Dispose(){Application.RemoveMessageFilter(this);Raw(true);log.Dispose();}
    }
    static bool Local(IntPtr canvas,Point pt){
        IntPtr fg=Native.GetForegroundWindow();
        IntPtr top=GetAncestorRoot(WindowFromPoint(pt));
        return GetProp(canvas,key)==One&&fg!=Z&&GetProp(fg,key)==One&&top!=Z&&GetProp(top,key)==One&&Native.Rect(canvas).Contains(pt);
    }
    sealed class Canvas17:Surface{
        public Navigation Camera=new Navigation();
        public Pad Touchpad;
        protected override void WndProc(ref Message m){
            if(Touchpad!=null&&m.Msg>=581&&m.Msg<=588){
                if(!Local(Handle,Cursor.Position)){Touchpad.End("scope");Camera.Reset();}
                else if(Touchpad.Read(ref m,1)){m.Result=Z;return;}
            }
            base.WndProc(ref m);
        }
    }
}
