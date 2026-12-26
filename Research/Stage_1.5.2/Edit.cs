using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
static partial class Program {
    const int ControlCase=0x8452;
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int ex,string cls,string text,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr arg);
    [DllImport("user32")]static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32")]static extern IntPtr SetFocus(IntPtr h);
    [DllImport("user32")]static extern IntPtr GetFocus();
    [DllImport("user32")]static extern IntPtr SendMessageW(IntPtr h,int msg,out int lo,out int hi);
    [DllImport("user32",EntryPoint="SendMessageTimeoutW",ExactSpelling=true)]static extern IntPtr Remote(IntPtr h,int msg,IntPtr a,IntPtr b,int flags,int wait,out IntPtr result);
    [DllImport("user32")]static extern bool GetGUIThreadInfo(uint thread,ref Native.GuiInfo info);
    static Native.GuiInfo Gui(IntPtr h){
        var info=new Native.GuiInfo{size=Marshal.SizeOf(typeof(Native.GuiInfo))};
        int pid;uint thread=GetWindowThreadProcessId(h,out pid);
        if(thread==0 || !GetGUIThreadInfo(thread,ref info))info.size=0;
        return info;
    }
    sealed partial class Target{
        IntPtr edit,ack;
        public IntPtr ControlAction(int action,IntPtr value){
            switch(action){
                case 0:
                    Check(edit==Z);
                    edit=CreateWindowEx(0,"EDIT","ABCDEFGHIJKLMNOPQRSTUVWX",0x50000100,6,8,348,30,Handle,Z,Z,Z);
                    Check(edit!=Z&&SetProp(edit,key,value));return edit;
                case 1:ack=value;return One;
                case 2:return ack;
                case 3:SetFocus(Handle);return GetFocus()==Handle?One:Z;
                case 4:return GetCapture()==edit && ReleaseCapture()?One:Z;
                case 5:
                    Check(edit!=Z && DestroyWindow(edit));edit=Z;return One;
                case 6:
                    int lo,hi;
                    SendMessageW(edit,0xb0,out lo,out hi);
                    return (IntPtr)(lo|(hi<<16));
                default:throw new ArgumentException();
            }
        }
    }
    static bool Child(IntPtr h,int token){
        return Valid()&&Native.Owned(h,owner.Id)&&Native.GetAncestor(h,2)==source&&GetProp(h,key)==(IntPtr)token;
    }
    static int ReadEdit(IntPtr h,int token,int code,int w){
        IntPtr r=Z;
        Check(Child(h,token) && SendMessageTimeout(h,code,(IntPtr)w,Z,2,350,out r)!=Z);
        return unchecked((int)r.ToInt64());
    }
    static void Barrier(int token){
        Check(Valid() && Native.PostMessage(source,ControlCase,One,(IntPtr)token));
        var q=Now();
        while(Ask(ControlCase,(IntPtr)2,Z)!=(IntPtr)token){
            Check(Running()&&Us(q)<600000);Thread.Sleep(1);
        }
    }
    static void Edit(int seed){
        var rng=new Random(seed);
        var area=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=800&&area.Height>=450);
        Place(new Point(area.Left+80,area.Top+75));
        using(var w=new StreamWriter("edit.csv")){
            w.WriteLine("trial,fault,planned,sent,delayMs,start,end,caret,lo,hi,hadFocus,held,changed,cancelled,exact,released,same,us,remoteDown,remoteUp,x1,x2,wideDown,wideUp");
            int token=1;
            IntPtr child=Ask(ControlCase,Z,(IntPtr)token);
            for(int i=0;i<32;i++){
                Check(Running());
                int fault=i%8, from=rng.Next(1,7),to=rng.Next(13,20),delay=rng.Next(0,6);
                int a=ReadEdit(child,token,0xd6,from)&65535,b=ReadEdit(child,token,0xd6,to)&65535;
                Check(a>0 && b>a && b<348);
                var start=Now();
                Action<int,int> send=delegate(int msg,int x){
                    Check(Child(child,token)&&Native.PostMessage(child,msg,msg==514?Z:One,Pack(new Point(x,8))));
                };
                send(513,a);Barrier(i*4+1);
                var down=Gui(source);Check(down.size>0);
                int remoteDown=ReadEdit(child,token,0xb0,0);
                IntPtr wide=Z,wideUp=Z;
                Check(Child(child,token)&&Remote(child,0xb0,Z,Z,2,350,out wide)!=Z);
                int caret=Ask(ControlCase,(IntPtr)6,Z).ToInt32()&65535;
                if(delay>0)Thread.Sleep(delay);
                int sent=1,changed=0,cancel=0,same=0;
                for(int j=1;j<=128;j++){
                    if(j==65){
                        Barrier(i*4+2);
                        if(fault==1||fault==2)Place(new Point(area.X+80+(i%4)*47,area.Y+90+(i%5)*13));
                        if(fault==3||fault==4||fault==5){
                            changed=Ask(ControlCase,(IntPtr)fault,Z)==One?1:0;
                            var info=Gui(source);Check(info.size>0);
                            if(!Child(child,token)||info.focus!=child||info.capture!=child){
                                cancel=1;
                                if(fault==5){
                                    var old=child;child=Ask(ControlCase,Z,(IntPtr)(++token));
                                    same=old==child?1:0;Check(!Child(old,token-1));
                                }
                                if(fault!=5&&info.capture==child)Ask(ControlCase,(IntPtr)4,Z);
                                break;
                            }
                        }
                    }
                    send(512,a+(b-a)*j/128);sent++;
                }
                if(cancel==0){send(514,b);sent++;}
                Barrier(i*4+3);
                int remoteUp=ReadEdit(child,token,0xb0,0);
                Check(Child(child,token)&&Remote(child,0xb0,Z,Z,2,350,out wideUp)!=Z);
                int sel=Ask(ControlCase,(IntPtr)6,Z).ToInt32();
                int lo=sel&65535,hi=sel>>16;
                var final=Gui(source);Check(final.size>0);
                w.WriteLine(String.Join(",",i,fault,130,sent,delay,from,to,caret,lo,hi,down.focus==child?1:0,down.capture==child?1:0,changed,cancel,
                    cancel==0&&lo==from&&hi==to&&caret==from?1:0,final.capture==Z?1:0,same,Us(start),remoteDown,remoteUp,a,b,wide,wideUp));
                Check(final.capture==Z);w.Flush();
            }
            Ask(ControlCase,(IntPtr)5,Z);
        }
    }
}
