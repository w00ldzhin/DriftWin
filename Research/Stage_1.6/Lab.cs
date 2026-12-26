using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static partial class Program {
    static readonly string[] names={"Покой","Медленно","Быстро","Разворот","Зум"};
    static Rectangle PathAt(int step,double sec){
        double z=new[]{.25,.5,1,1.5}[step/5];
        double phase=sec*Math.PI*2;
        double dx=0;
        switch(step%5){
            case 1:dx=.085*Math.Sin(phase*.4);break;
            case 2:dx=.14*Math.Sin(phase*2);break;
            case 3:dx=.1*(2*Math.Abs(2*(sec-Math.Floor(sec))-1)-1);break;
            case 4:z*=1+.18*Math.Sin(phase);dx=.08*Math.Cos(phase);break;
        }
        int w=(int)Math.Round(z*360),h=(int)Math.Round(z*196);
        return new Rectangle(595-w/2+(int)Math.Round(dx*w),249-h/2,w,h);
    }
    static void Lab(bool aim){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>1020&&area.Height>620);
        using(var a=new Field())
        using(var view=new Glass())
        using(var cross=new Glass())
        using(var w=new StreamWriter("scene.csv")){
            a.Bounds=new Rectangle(area.X+(area.Width-1000)/2,area.Y+(area.Height-580)/2,1000,580);
            a.Show();Check(SetProp(a.Handle,key,One));
            var origin=a.PointToScreen(Point.Empty);
            var center=a.PointToScreen(new Point(595,249));
            Place(new Point(center.X-180,center.Y-98));
            Check(Native.SetWindowPos(source,a.Handle,0,0,0,0,0x13));
            var hole=new Rectangle(580,234,31,31);
            var region=new Region(a.ClientRectangle);region.Exclude(hole);a.Region=region;
            int stage=-1,remain=0;
            view.BackColor=Color.FromArgb(16,30,48);
            view.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;
                TextAt(g,aim?"DriftWin    /    первый клик":"DriftWin    /    начало жеста",24,28,21,Color.White);
                TextAt(g,remain+" с   ·   Esc выход",18,787,26,Color.White);
                using(var fill=new SolidBrush(Blue))g.FillRectangle(fill,29,126,210,245);
                TextAt(g,"A",44,51,157,Color.White);
                TextAt(g,aim?"1. Кликните здесь":"Кликните здесь",18,44,257,Color.White);
                string cue=aim?(stage<0?"Поставьте мышь в центр B. На каждый новый номер один клик.":(stage+1)+" / 20     "+names[stage%5]+"    "+new[]{25,50,100,150}[stage/5]+"%     Один клик в центре B"):
                    stage==0?"Клик A → наведите на центр B без клика. В B сделайте сдвиг и pinch.":stage==1?
                    "Клик в центре B. Оставьте мышь. Повторите сдвиг и pinch.":"B с подпиской. Ещё раз сдвиг и pinch без колеса.";
                if(aim&&stage>=0)g.FillRectangle(stage%2==0?Brushes.DarkCyan:Brushes.DarkSlateBlue,15,447,955,59);
                TextAt(g,cue,22,28,463,Color.White);
                TextAt(g,aim?"Курсор держите неподвижно. Тачпад не трогайте.":"В B держите курсор на белой точке. Между жестами отпускайте пальцы.",17,29,520,Color.PaleGreen);
                g.DrawLine(Pens.White,595,65,595,83);g.DrawLine(Pens.White,595,414,595,433);
            };
            view.Cover(a);var thumb=Register(view,source);
            if(aim){
                File.WriteAllText("fixed","");
                cross.BackColor=Color.Yellow;
                cross.Bounds=new Rectangle(center.X-14,center.Y-14,29,29);
                var ring=new Region(cross.ClientRectangle);ring.Exclude(new Rectangle(3,3,23,23));
                cross.Region=ring;
                Check(Native.SetLayeredWindowAttributes(cross.Handle,0,255,2));
                cross.Show(view);Application.DoEvents();
            }
            bool opt=false,sub=false,bound=false;
            try{
                Draw(thumb,PathAt(10,0),"default");Check(DwmFlush()==0);
                Check(Valid()&&WindowFromPoint(center)==source&&WindowFromPoint(a.PointToScreen(new Point(125,205)))==a.Handle);
                sub=RegisterTouchpadCapableThread(true);Check(sub);
                bound=Ask(StartTrace,a.Handle,One)==One;Check(bound);
                a.Input=new Recorder(a.Handle,source,a.Handle,true);
                w.WriteLine("id,begin,commit,ms,stage,left,top,width,height,bx,by,hit,focus,capture,fg,scope,subscription");
                var clock=Stopwatch.StartNew();int id=0,lastStage=-2,lastPaint=-300;
                File.WriteAllText("start",Now().ToString());
                while(clock.ElapsedMilliseconds<44000&&Running()&&Valid()){
                    Application.DoEvents();
                    int ms=(int)clock.ElapsedMilliseconds;
                    if(ms>=44000)break;
                    stage=aim?(ms<8000?-1:(ms-8000)/1800):ms<18500?0:ms<31500?1:2;
                    remain=(44999-ms)/1000;
                    if(!aim&&stage==2&&!opt){opt=Ask(0x8456,One,Z)==One;Check(opt);}
                    if(lastStage!=stage||ms-lastPaint>=250){lastPaint=ms;lastStage=stage;view.Invalidate();}
                    long begin=Now();
                    var r=aim&&stage>=0?PathAt(stage,(ms-8000)%1800/1000.0):PathAt(10,0);
                    if(aim){
                        var mouse=Cursor.Position;
                        var at=a.PointToClient(mouse);
                        if(!hole.Contains(at)||!a.Input.Scope(mouse))at=new Point(595,249);
                        var goal=new Point(Map(at.X,r.X,r.Width,360),Map(at.Y,r.Y,r.Height,196));
                        var pos=new Point(origin.X+at.X-goal.X,origin.Y+at.Y-goal.Y);
                        if(Native.Rect(source).Location!=pos)Place(pos);
                    }
                    Draw(thumb,r,"default");
                    var orig=Native.Rect(source);
                    long commit=Now();
                    var info=Gui(source);
                    if(Native.GetForegroundWindow()==source && WindowFromPoint(a.PointToScreen(new Point(560,221)))==source)
                        Check(Native.SetWindowPos(a.Handle,Z,0,0,0,0,0x13));
                    w.WriteLine(String.Join(",",++id,begin,commit,ms,stage,r.X,r.Y,r.Width,r.Height,orig.X-origin.X,orig.Y-origin.Y,
                        Identity(WindowFromPoint(center),a.Handle,source),Identity(info.focus,a.Handle,source),Identity(info.capture,a.Handle,source),
                        Identity(Native.GetForegroundWindow(),a.Handle,source),a.Input.Scope(center)?1:0,opt?1:0));
                    if(id%90==0)w.Flush();
                    System.Threading.Thread.Sleep(aim?7:14);
                }
            }finally{
                if(opt&&Valid())Ask(0x8456,Z,Z);
                if(bound&&Valid())Ask(EndTrace,Z,Z);
                if(a.Input!=null){a.Input.Dispose();a.Input=null;}
                if(sub)RegisterTouchpadCapableThread(false);
                Drop(ref thumb);
            }
        }
    }
}
