using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    static void TextAt(Graphics g,string text,float size,int x,int y,Color color){
        using(var f=new Font("Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))g.DrawString(text,f,b,x,y);
    }
    sealed partial class Target{
        bool lit;
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);lit=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);lit=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);if(recorder==null)return;
            var g=e.Graphics;g.Clear(lit?Color.DarkOrange:Green);
            for(int i=0;i<6;i++)g.DrawLine(Pens.LightCyan,60*i,0,60*i,196);
            g.DrawLine(Pens.LightCyan,0,98,360,98);
            TextAt(g,"B",35,13,10,Color.White);
            g.DrawEllipse(Pens.White,155,73,50,50);
            g.FillEllipse(Brushes.White,175,93,10,10);
            TextAt(g,lit?"УДЕРЖАНИЕ":"НАЖМИТЕ В ЦЕНТР",17,12,155,Color.White);
        }
    }
    sealed class Field:Surface {
        public Recorder Input;
        public Pad Pad;
        public double X,Y,Zoom=.75;
        double cx,cy,dist;
        public int Frames,Gesture,StartInB=-1;
        public void Motion(Point a,Point b,Point unused){
            double x=(a.X+b.X)/2.0,y=(a.Y+b.Y)/2.0;
            double d=Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2));
            if(dist>0 && d>0){
                Zoom=Math.Min(1.12,Math.Max(.4,Zoom*d/dist));
                X=Math.Max(-52,Math.Min(52,X+(x-cx)*.10));
                Y=Math.Max(-48,Math.Min(48,Y+(y-cy)*.10));
            }else{
                Gesture++;
                var msg=Unpack(Native.GetMessagePos());
                var local=PointToClient(msg);
                IntPtr recipient=WindowFromPoint(msg);
                StartInB=Projection().Contains(local)&&recipient==source?1:
                    new Rectangle(24,106,320,258).Contains(local)&&recipient==Handle?0:-1;
            }
            cx=x;cy=y;dist=d;Frames++;
        }
        public void Reset(){dist=0;}
        public Rectangle Projection(){
            int w=(int)Math.Round(Zoom*360),h=(int)Math.Round(Zoom*196);
            return new Rectangle(630+(int)X-w/2,242+(int)Y-h/2,w,h);
        }
        protected override void WndProc(ref Message m){
            if(Input!=null){
                if(m.Msg==256 && m.WParam.ToInt64()==27)File.WriteAllText("exit","");
                Input.Record(ref m);
                if(m.Msg>=581 && m.Msg<=588 && Pad!=null){
                    if(Input.Scope(Unpack(Native.GetMessagePos()))){
                        if(Pad.Read(ref m,1)){m.Result=Z;return;}
                    }else Reset();
                }
            }
            base.WndProc(ref m);
        }
    }
    static void Stand(bool live){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=920&&area.Height>=540);
        int duration=live?42000:3800;
        using(var a=new Field())
        using(var view=new Glass())
        using(var frames=new StreamWriter("frames.csv")){
            a.Bounds=new Rectangle(area.X+(area.Width-910)/2,area.Y+(area.Height-510)/2,910,510);
            a.Show();Check(SetProp(a.Handle,key,One));
            Point origin=a.PointToScreen(Point.Empty);
            var initial=origin;initial.Offset(450,144);Place(initial);
            Check(Native.SetWindowPos(source,a.Handle,0,0,0,0,0x13));
            view.BackColor=Color.FromArgb(15,29,47);
            var clock=new Stopwatch();
            int error=-1,pre=-1,left=duration/1000;
            bool held=false;
            view.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;
                TextAt(g,live?"DriftWin    /    проверка жестов":"DriftWin    /    самопроверка",24,22,15,Color.White);
                TextAt(g,left+" с      Esc  выход",18,718,20,Color.LightSteelBlue);
                TextAt(g,"A    Тачпад над холстом",18,24,67,Color.LightSkyBlue);
                TextAt(g,"B    Окно другого процесса",18,376,67,Color.PaleGreen);
                using(var fill=new SolidBrush(Blue))g.FillRectangle(fill,24,106,320,258);
                TextAt(g,"A",44,45,126,Color.White);
                TextAt(g,"Два пальца",25,45,210,Color.White);
                TextAt(g,"Сдвиг, затем pinch",20,45,253,Color.White);
                TextAt(g,"Кадры PTP   "+a.Frames+"       Масштаб   "+Math.Round(a.Zoom*100)+"%",17,24,394,Color.White);
                var status=error<0?"вне цели":error+" px";
                TextAt(g,"До    "+(pre<0?"—":pre.ToString())+"     После    "+status+"     Захват    "+(held?"да":"нет"),17,405,394,error==0?Color.LightGreen:Color.Orange);
                string cue=left>29?"1 / 3    Кликните A. Не двигая мышь, сделайте сдвиг двумя пальцами, затем pinch.":
                    left>16?"2 / 3    Кликните в центр B. Отпустите мышь. Повторите сдвиг и pinch. Колесо не трогайте.":
                    "3 / 3    Начните сдвиг в A, не отпуская пальцы, ведите мышь в B и удерживайте левую кнопку.";
                TextAt(g,cue,16,23,452,Color.White);
            };
            view.Cover(a);
            var thumb=Register(view,source);
            bool bound=false,ptp=false;
            try{
                ptp=RegisterTouchpadCapableThread(true);
                File.WriteAllText("mode",live?"physical":"synthetic");
                File.WriteAllText("ptp",ptp.ToString());
                bound=Ask(StartTrace,a.Handle,live?One:Z)==One;Check(bound);
                Draw(thumb,a.Projection(),"default");
                a.Input=new Recorder(a.Handle,source,a.Handle,live);
                var pad=new Pad{Report=delegate(string ignored){},Sample=a.Motion,Reset=a.Reset};
                if(live && ptp)a.Pad=pad;
                frames.WriteLine("id,begin,commit,flush,left,top,width,height,bx,by,hit,pre,post,held,focus,ptp,gesture,startInB");
                long lastPaint=-1000;int seq=0;var prev=Rectangle.Empty;
                Point lastPoint=new Point(-1,-1);
                bool lastHeld=false;
                int priorFrames=-1;
                File.WriteAllText("start",Now().ToString());
                clock.Start();
                while(clock.ElapsedMilliseconds<duration && Running() && Valid()){
                    Application.DoEvents();
                    int ms=(int)clock.ElapsedMilliseconds;
                    left=(duration-ms+999)/1000;
                    if(ms-lastPaint>=100){lastPaint=ms;view.Invalidate();}
                    if(!live){
                        int phase=ms/300;
                        a.X=phase%4*7;a.Y=phase%3*6;
                        a.Zoom=.52+(phase%6)*.095;
                    }
                    Rectangle dest=a.Projection();
                    var pt=live?Cursor.Position:new Point(origin.X+628+ms/300%5,origin.Y+242);
                    bool scoped=!live||a.Input.Scope(pt);
                    if(!scoped){a.Reset();System.Threading.Thread.Sleep(10);continue;}
                    Point local=a.PointToClient(pt);
                    var info=Gui(source);
                    held=info.size!=0&&info.capture==source;
                    if(prev==dest && lastPoint==local && lastHeld==held && priorFrames==a.Frames){System.Threading.Thread.Sleep(5);continue;}
                    priorFrames=a.Frames;
                    prev=dest;lastPoint=local;lastHeld=held;
                    long start=Now();
                    var goal=new Point(Map(local.X,dest.X,dest.Width,360),Map(local.Y,dest.Y,dest.Height,196));
                    bool target=dest.Contains(local)||held;
                    var r=Native.Rect(source);
                    pre=target?Math.Max(Math.Abs(pt.X-r.X-goal.X),Math.Abs(pt.Y-r.Y-goal.Y)):-1;
                    if(target)Place(new Point(pt.X-goal.X,pt.Y-goal.Y));
                    var region=new Region(a.ClientRectangle);
                    if(target && !held){
                        var hole=new Rectangle(local.X-7,local.Y-7,15,15);
                        hole.Intersect(dest);region.Exclude(hole);
                    }
                    a.Region=region;
                    Draw(thumb,dest,"default");
                    r=Native.Rect(source);
                    var control=new Point(r.X+24,r.Y+24);
                    if(WindowFromPoint(control)==source && Native.GetForegroundWindow()==source){
                        Check(Native.SetWindowPos(a.Handle,Z,0,0,0,0,0x13));
                    }
                    r=Native.Rect(source);
                    int hit=Identity(WindowFromPoint(pt),a.Handle,source);
                    error=target && (hit==2||held)?Math.Max(Math.Abs(pt.X-r.X-goal.X),Math.Abs(pt.Y-r.Y-goal.Y)):-1;
                    long commit=Now();
                    if(!live)Check(DwmFlush()==0);
                    frames.WriteLine(String.Join(",",++seq,start,commit,live?0:Now(),dest.X,dest.Y,dest.Width,dest.Height,r.X-origin.X,r.Y-origin.Y,hit,pre,error,held?1:0,Identity(info.focus,a.Handle,source),a.Frames,a.Gesture,a.StartInB));
                    if(!live && error==0){
                        foreach(int msg in new[]{513,512,514})Check(Ask(SmokeEdge,(IntPtr)msg,Pack(pt))==One);
                    }
                    if(seq%20==0)frames.Flush();
                    System.Threading.Thread.Sleep(5);
                }
                File.WriteAllText("summary",pad.Summary());
            }finally{
                if(bound && Valid())Ask(EndTrace,Z,Z);
                if(a.Input!=null){a.Input.Dispose();a.Input=null;}
                if(ptp)RegisterTouchpadCapableThread(false);
                Drop(ref thumb);
            }
        }
    }
}
