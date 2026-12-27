using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
static partial class Program {
    sealed class Route:IDisposable{
        readonly StreamWriter events=new StreamWriter("events.csv");
        readonly CaptureState drag=new CaptureState();
        int serial;
        public int Sent,Delivered,Bound,Focus,Held,Free,Selected,Wheel,Menu,Cancel;
        public Route(){events.WriteLine("id,slot,msg,send,received,ack,version,focus,capture,cx,cy");}
        void Post(Partner app,Timeline timeline,SceneSnapshot s,int slot,int msg,IntPtr flags,Point p){
            Check(Running()&&app.ChildOK());
            app.Cmd(12,Pack(p).ToInt32());app.Cmd(13,msg);
            int token=++serial;
            long send=Now();
            Check(app.ChildOK()&&Native.PostMessage(app.Edit,msg,flags,Pack(p)));
            Sent++;
            Check(app.Alive()&&Native.PostMessage(app.H,Cmd17,(IntPtr)2,(IntPtr)token));
            while(app.Cmd(3,0).ToInt32()!=token){
                Check(Us(send)<500000&&Running());System.Threading.Thread.Sleep(1);
            }
            long received=app.Cmd(11,0).ToInt64();
            var g=Gui(app.H);
            Check(g.size>0);
            long ack=Now();
            bool delivered=received>=send&&received<=ack;
            var resolved=delivered?timeline.Find(send,received):null;
            Delivered+=Yes(delivered);Bound+=Yes(resolved==s);
            events.WriteLine(String.Join(",",s.Id,slot,msg,send,received,ack,resolved==null?0:resolved.Id,
                Yes(g.focus==app.Edit),Yes(g.capture==app.Edit),p.X,p.Y));
        }
        int FirstLine(Partner a){
            IntPtr n=Z;Check(a.ChildOK()&&Remote(a.Edit,0xce,Z,Z,2,350,out n)!=Z);return n.ToInt32();
        }
        public bool Grab(Partner app,Timeline tl,SceneSnapshot frame,int slot){
            Post(app,tl,frame,slot,513,One,new Point(25,14));
            return Gui(app.H).capture==app.Edit;
        }
        public int Step(Partner a,Timeline tl,SceneSnapshot s,int slot,Point local,int step){
            int msg=step==0?513:step==11?514:512;
            if(step!=0&&(!drag.Move(s)||drag.Slot!=slot||Gui(a.H).capture!=a.Edit)){
                drag.Cancel();return -1;
            }
            Post(a,tl,s,slot,msg,msg==514?Z:One,local);
            if(step==0&&Gui(a.H).capture==a.Edit)drag.Down(s,slot);
            if(step==11){drag.Cancel();return a.Cmd(4,0).ToInt32();}
            return 0;
        }
        public void Exercise(Partner app,Timeline timeline,SceneSnapshot s,int slot,Point ray,Point screen,bool crash){
            Sent=Delivered=Bound=Focus=Held=Free=Selected=0;Menu=Cancel=Wheel=-1;
            var delta=Unpack(app.Cmd(10,0).ToInt64());
            var p=s.Client(slot,ray)-new Size(delta);
            var end=s.Client(slot,s.Project(slot,133,64))-new Size(delta);
            Post(app,timeline,s,slot,513,One,p);
            var state=Gui(app.H);
            Focus=Yes(state.focus==app.Edit);Held=Yes(state.capture==app.Edit);
            if(crash){
                Check(Held==1);File.WriteAllText("held","");System.Threading.Thread.Sleep(3000);throw new TimeoutException();
            }
            if(Held==1)drag.Down(s,slot);
            if(drag.Move(s)&&Gui(app.H).capture==app.Edit)Post(app,timeline,s,slot,512,One,end);
            Post(app,timeline,s,slot,514,Z,end);drag.Cancel();
            IntPtr range=Z;
            Check(app.ChildOK()&&Remote(app.Edit,0xb0,Z,Z,2,350,out range)!=Z);
            int pair=unchecked((int)range.ToInt64());
            int length=app.Cmd(4,0).ToInt32();
            Selected=Yes(length>0&&length==(pair>>16)-(pair&65535));
            if(s.Id%3==1){
                int line=FirstLine(app);
                Post(app,timeline,s,slot,522,(IntPtr)(-120<<16),screen);
                Wheel=Yes(FirstLine(app)!=line);
            }else if(s.Id%3==2){
                Post(app,timeline,s,slot,0x7b,app.Edit,screen);
                Menu=Yes(app.Cmd(5,0)==One);
            }else{
                Post(app,timeline,s,slot,513,One,p);
                bool captured=Gui(app.H).capture==app.Edit;
                Post(app,timeline,s,slot,31,Z,Point.Empty);
                Cancel=Yes(captured&&Gui(app.H).capture==Z);
            }
            Free=Yes(Gui(app.H).capture==Z);
            events.Flush();
        }
        public void Dispose(){events.Dispose();}
    }
}
