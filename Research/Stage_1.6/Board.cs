using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
static partial class Program {
    [DllImport("user32")] static extern short GetKeyState(int keyCode);
    sealed partial class Target:IMessageFilter{
        int revision;
        StreamWriter actions;
        TextBox text;
        void Mark(string code,int value){
            if(actions!=null)actions.WriteLine(Now()+","+code+","+value);
        }
        public bool PreFilterMessage(ref Message m){
            if(actions==null||GetAncestorRoot(m.HWnd)!=Handle)return false;
            if(m.Msg==256&&m.WParam.ToInt32()==27){
                if(GetCapture()!=Z){
                    Mark("cancel",1);
                    ReleaseCapture();
                }else File.WriteAllText("exit","");
                return true;
            }
            if(m.Msg>=512&&m.Msg<=526){
                var c=Control.FromHandle(m.HWnd);
                int id=c==null||c.Tag==null?0:(int)c.Tag;
                bool held=GetKeyState(1)<0;
                if(m.Msg!=512||held)Mark("m"+m.Msg,id+(held?10:0)+(GetCapture()==m.HWnd?20:0));
            }
            return false;
        }
        public IntPtr Setup(int action){
            if(action==5){BackColor=Blue;Refresh();return One;}
            if(action==3||action==4){BackColor=action==3?Green:Purple;Refresh();return One;}
            if(action==1)return (IntPtr)revision;
            if(action==2){
                Application.RemoveMessageFilter(this);
                Mark("final",text.SelectionLength);
                actions.Dispose();actions=null;return One;
            }
            actions=new StreamWriter("actions.csv"){AutoFlush=true};
            actions.WriteLine("qpc,event,value");
            BackColor=Color.FromArgb(36,91,126);
            var btn=new Button{Tag=1,Text="Клик 0",Bounds=new Rectangle(6,6,114,38),BackColor=Color.White};
            var slide=new TrackBar{Tag=2,Minimum=0,Maximum=100,Value=50,TickStyle=TickStyle.None,Bounds=new Rectangle(123,6,231,37)};
            text=new TextBox{Tag=3,Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,Bounds=new Rectangle(6,51,348,98)};
            for(int i=1;i<=20;i++)text.AppendText("DriftWin    "+i+"    Первая строка для проверки выделения текста и прокрутки.\r\n");
            text.Select(0,0);text.ScrollToCaret();
            var combo=new ComboBox{Tag=4,DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(9,156,205,36)};
            combo.Items.AddRange(new object[]{"Список","Вариант 2","Вариант 3"});combo.SelectedIndex=0;
            var menu=new ContextMenuStrip();
            menu.Items.Add("Проверка",null,delegate{Mark("command",1);});
            menu.Opened+=delegate{Mark("menu",1);};
            menu.Closed+=delegate{revision++;Mark("menu",0);};
            text.ContextMenuStrip=menu;
            combo.DropDown+=delegate{Mark("list",1);};
            combo.DropDownClosed+=delegate{revision++;Mark("list",0);};
            combo.SelectedIndexChanged+=delegate{Mark("choice",combo.SelectedIndex);};
            int count=0;
            btn.Click+=delegate{btn.Text="Клик "+(++count);Mark("click",count);};
            slide.ValueChanged+=delegate{Mark("slide",slide.Value);};
            text.MouseUp+=delegate{Mark("select",text.SelectionLength);Mark("caret",text.SelectionStart);};
            text.TextChanged+=delegate{Mark("change",1);};
            foreach(Control c in new Control[]{btn,slide,text,combo}){
                Controls.Add(c);
                c.GotFocus+=delegate{Mark("focus",(int)c.Tag);};
                c.MouseCaptureChanged+=delegate{Mark("capture",c.Capture?(int)c.Tag:0);};
            }
            Application.AddMessageFilter(this);
            Refresh();return One;
        }
    }
    static IntPtr GetAncestorRoot(IntPtr h){return h==Z?Z:Native.GetAncestor(h,2);}
    static void Board(bool smoke,bool edit){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=1200&&area.Height>=680);
        using(var a=new Surface())
        using(var view=new Glass())
        using(var mid=new Surface())
        using(var log=new StreamWriter("board.csv")){
            a.Bounds=new Rectangle(area.X+(area.Width-1050)/2,area.Y+(area.Height-610)/2,1050,610);
            a.Show();Check(SetProp(a.Handle,key,One));
            var origin=a.PointToScreen(Point.Empty);
            var pivot=new Point(500,290);
            var initial=a.PointToScreen(new Point(345,192));Place(initial);
            Check(Ask(0x8457,Z,Z)==One);
            mid.Bounds=new Rectangle(a.Left+10,a.Top+30,360,196);mid.Show();
            Above(a);Check(Native.SetWindowPos(source,a.Handle,0,0,0,0,0x13));
            int mode=0,left=45;
            view.BackColor=Color.FromArgb(16,30,48);
            view.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;
                TextAt(g,"DriftWin     /     "+new[]{"A     Прямая","B     Через 1:1","C     Восстановление"}[mode],25,31,27,Color.White);
                TextAt(g,left+" с   ·   Esc",19,865,29,Color.White);
                TextAt(g,edit?"Клик в тексте, набор, выделение, колесо. Затем ПКМ, Esc и список.":"В каждом варианте нажмите «Клик», потяните бегунок и выделите строку.",21,32,493,Color.White);
                TextAt(g,edit?"Для отмены потяните бегунок и нажмите Esc, пока удерживаете ЛКМ.":"Сравните мерцание, исчезновение картинки и точность. Масштаб меняется по сценарию.",18,32,542,Color.LightGreen);
            };
            view.Cover(a);
            IntPtr first=Z,last=Z;
            File.WriteAllText("start",Now().ToString());
            var t=Stopwatch.StartNew();
            var prev=Rectangle.Empty;
            int prevMode=-1,rev=0,paint=-300,checks=0;
            log.WriteLine("ms,mode,w,hit,held,active,submitUs,revision,exposed,after");
            int forced=0,wrong=0;
            try{
                int duration=smoke?3600:45000;
                while(t.ElapsedMilliseconds<duration&&Running()&&Valid()){
                    Application.DoEvents();int ms=(int)t.ElapsedMilliseconds;
                    mode=edit?2:Math.Min(2,ms/(duration/3));
                    left=(duration-ms+999)/1000;
                    if(mode!=prevMode){
                        Drop(ref last);Drop(ref first);
                        if(mode==1){
                            first=Register(mid,source);Draw(first,mid.ClientRectangle,"default");
                            Check(Native.DwmRegisterThumbnail(view.Handle,mid.Handle,out last)==0);
                        }else last=Register(view,source);
                        prevMode=mode;paint=-300;
                    }
                    if(ms-paint>=180){view.Invalidate();paint=ms;}
                    var info=Gui(source);
                    bool held=info.size>0&&GetAncestorRoot(info.capture)==source;
                    var pt=smoke?a.PointToScreen(pivot):Cursor.Position;
                    var local=a.PointToClient(pt);
                    double phase=ms*.001*Math.PI;
                    int width=edit?450:450+(int)(42*Math.Sin(phase*.48));
                    int height=(width*196+180)/360;
                    var r=new Rectangle(525-width/2+(edit?0:(int)(32*Math.Sin(phase*.6))),290-height/2,width,height);
                    bool target=r.Contains(local)||held;
                    long begin=Now();
                    if(target&&a.ClientRectangle.Contains(local)){
                        int x=Map(local.X,r.Left,width,360),y=Map(local.Y,r.Top,height,196);
                        var pos=new Point(pt.X-x,pt.Y-y);
                        if(a.Bounds.Contains(new Rectangle(pos,new Size(360,196)))&&Native.Rect(source).Location!=pos)Place(pos);
                    }
                    var region=new Region(a.ClientRectangle);
                    if(target&&!held){var hole=new Rectangle(local.X-8,local.Y-8,17,17);hole.Intersect(r);region.Exclude(hole);}
                    a.Region=region;
                    if(smoke&&checks%15==0){
                        Check(Valid()&&Native.SetWindowPos(source,Z,0,0,0,0,0x13));forced++;
                    }
                    var rect=Native.Rect(source);
                    var sample=new Point(rect.Left+(pt.X-rect.Left<180?325:28),rect.Top+84);
                    bool exposed=GetAncestorRoot(WindowFromPoint(sample))==source;
                    if(exposed){
                        Check(Valid()&&GetProp(a.Handle,key)==One&&Native.SetWindowPos(source,a.Handle,0,0,0,0,0x13));
                    }
                    int change=Ask(0x8457,One,Z).ToInt32();
                    if(change!=rev&&mode==2)Pulse(last);
                    if(change!=rev||prev!=r||edit)Draw(last,r,"default");
                    rev=change;prev=r;
                    var hit=GetAncestorRoot(WindowFromPoint(pt))==source;
                    bool after=GetAncestorRoot(WindowFromPoint(sample))==source;
                    if(after)wrong++;
                    if(hit)checks++;
                    if(smoke||held||hit||Native.GetForegroundWindow()==source||Native.GetForegroundWindow()==a.Handle)
                        log.WriteLine(String.Join(",",ms,mode,width,hit?1:0,held?1:0,Native.GetForegroundWindow()==source?1:0,Us(begin),rev,exposed?1:0,after?1:0));
                    System.Threading.Thread.Sleep(10);
                }
                if(smoke)Check(checks>30&&forced>=5&&wrong==0);
            }finally{
                if(Valid())Ask(0x8457,(IntPtr)2,Z);
                Drop(ref last);Drop(ref first);
            }
        }
    }
}
