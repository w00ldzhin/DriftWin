using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

// The observer is local to these two disposable processes. It never forwards input.
sealed class Receiver:Form,IMessageFilter {
    Form probe;
    const string FormatId="DriftWin.Lab.Internal";
    sealed class Results {
        public int move,hover,down,up,hold,focus,chars,selection,caret,slide,menu,command,scroll,hscroll,overlap,drag,drop,capture,loss;
        public Stats error=new Stats(),press=new Stats(),age=new Stats();
        public override string ToString(){
            return String.Format("move={0} enter={1} down={2} up={3} hold={4} focused={5} changes={6} select={7} caret={8} slider={9} menu={10} command={11} wheel={12} hWheel={13} withPad={14} drag={15} drop={16} captured={17} captureChanged={18} errorPx={19} pressPx={20} ageMs={21}",move,hover,down,up,hold,focus,chars,selection,caret,slide,menu,command,scroll,hscroll,overlap,drag,drop,capture,loss,error,press,age);
        }
    }
    readonly Results R=new Results();
    readonly Snapshot snap;
    readonly Process parent;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Timer timer=new Timer();
    readonly TextBox edit=new TextBox();
    readonly bool sink;
    readonly string logName;
    readonly Rectangle initial;
    readonly int index;
    int unmatched,resizes,items,sameRow,right,baseDown,baseDownExact,holdPad,scrollChanges,completed,cancelled;
    int firstLine;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    void CheckScroll(){
        if(sink || !started || !edit.IsHandleCreated)return;
        int line=SendMessage(edit.Handle,0xce,IntPtr.Zero,IntPtr.Zero).ToInt32(); // EM_GETFIRSTVISIBLELINE, own edit
        if(line!=firstLine)scrollChanges++;
        firstLine=line;
    }
    bool started;
    public static Size Dimensions(bool sink){return new Size(sink?152:520,232);}
    public Receiver(string[] args,int slot){
        index=slot;
        sink=args[2]=="sink";
        logName=sink?"sink":"source";
        parent=Process.GetProcessById(int.Parse(args[3]));
        snap=new Snapshot(args[1]+logName,false);
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;
        var wa=Screen.PrimaryScreen.WorkingArea;
        initial=new Rectangle(new Point(wa.Left+24,wa.Top+(sink?350:100)),Dimensions(sink));
        Bounds=initial;
        BackColor=sink?Color.FromArgb(12,132,100):Color.FromArgb(53,76,151);
        Text="DriftWin "+logName+index;
        Font=new Font("Segoe UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
        var drop=new Label{Bounds=sink?new Rectangle(9,32,134,170):new Rectangle(352,163,150,55),
            Text=sink?"OLE  •  B":"Сюда  •  A",TextAlign=ContentAlignment.MiddleCenter,
            BackColor=Color.Teal,ForeColor=Color.White,AllowDrop=true};
        drop.DragEnter+=delegate(object s,DragEventArgs e){if(e.Data.GetDataPresent(FormatId,false))e.Effect=DragDropEffects.Copy;};
        drop.DragDrop+=delegate(object s,DragEventArgs e){
            string value=e.Data.GetDataPresent(FormatId,false)?e.Data.GetData(FormatId,false) as string:null;
            if(value=="test0" || value=="test1" || value=="test2" || value=="test3"){
                if(value=="test"+index)sameRow++;
                R.drop++;drop.Text="OK   "+(++items);e.Effect=DragDropEffects.Copy;
            }
        };
        Controls.Add(drop);
        if(!sink){
            edit.Bounds=new Rectangle(16,16,486,86);
            edit.Multiline=true;edit.WordWrap=false;edit.ScrollBars=ScrollBars.Both;
            edit.SetBounds(16,16,486,86);
            edit.ShortcutsEnabled=false;
            for(int i=1;i<=16;i++)edit.AppendText("Drift sample "+i+"  •  select text here and move the camera.\r\n");
            edit.Select(0,0);edit.ScrollToCaret();
            var menu=new ContextMenuStrip();
            menu.Items.Add("Lab command",null,delegate{R.command++;});
            menu.Opened+=delegate{R.menu++;};
            edit.ContextMenuStrip=menu;
            int caret=0;
            edit.MouseUp+=delegate{
                if(edit.SelectionLength>0)R.selection++;
                if(caret!=edit.SelectionStart)R.caret++;
                caret=edit.SelectionStart;
                if(edit.Focused && Native.GetForegroundWindow()==Handle)R.focus++;
            };
            edit.TextChanged+=delegate{if(started)R.chars++;};
            var track=new TrackBar{Bounds=new Rectangle(15,107,487,48),AutoSize=false,Maximum=100,Value=30};
            track.ValueChanged+=delegate{R.slide++;};
            var item=new Label{Bounds=new Rectangle(16,163,304,55),Text="Перетащите  →",BackColor=Color.DarkOrange,
                TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.Black};
            item.MouseDown+=delegate(object s,MouseEventArgs e){
                if(e.Button!=MouseButtons.Left)return;
                R.drag++;
                var data=new DataObject();data.SetData(FormatId,false,"test"+index);
                if(item.DoDragDrop(data,DragDropEffects.Copy)==DragDropEffects.Copy)completed++;
                else cancelled++;
            };
            Controls.AddRange(new Control[]{edit,track,item});
        }
        foreach(Control c in Controls){
            c.MouseEnter+=delegate{R.hover++;};
            c.MouseCaptureChanged+=delegate{R.loss++;};
        }
        SizeChanged+=delegate{if(started)resizes++;};
        timer.Interval=100;
        timer.Tick+=delegate{
            if(args[0]=="switch" && probe==null && Native.GetForegroundWindow()==Handle &&
               System.IO.File.Exists(System.IO.Path.Combine(Program.Folder,"focus.request"))){
                probe=new Form{AutoScaleMode=AutoScaleMode.None,StartPosition=FormStartPosition.Manual,
                    FormBorderStyle=FormBorderStyle.None,Bounds=new Rectangle(wa.Left+10,wa.Top+10,240,160),
                    Text="DriftWin focus control"};
                probe.Show();
                Program.Log("focusProbe="+(Native.GetForegroundWindow()==probe.Handle));
            }
            CheckScroll();
            if(parent.HasExited || clock.Elapsed.TotalSeconds>165){Close();return;}
        };
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        Bounds=initial;
        var r=Native.Rect(Handle);
        Program.Log("shown="+Visible+" size="+r.Width+"x"+r.Height);
        started=true;Application.AddMessageFilter(this);timer.Start();
    }
    public bool PreFilterMessage(ref Message m){
        if(!started || m.Msg<0x200 || m.Msg>0x20e)return false;
        Control c=Control.FromHandle(m.HWnd);
        if(c==null || c.FindForm()!=this)return false;
        Rectangle dest;double scale;bool gesture;
        int row=snap.Read(out dest,out scale,out gesture);
        if(row!=index){unmatched++;return false;}
        var r=R;
        if(gesture)r.overlap++;
        if(m.Msg==0x204)right++;
        if(m.Msg==0x20a){r.scroll++;return false;}
        if(m.Msg==0x20e){r.hscroll++;return false;}
        if(m.Msg!=0x200 && m.Msg!=0x201 && m.Msg!=0x202)return false;
        if(m.Msg==0x200){
            r.move++;
            if((m.WParam.ToInt64()&1)!=0){r.hold++;if(c.Capture)r.capture++;if(gesture)holdPad++;}
        }else if(m.Msg==0x201)r.down++;else r.up++;
        uint pos=Native.GetMessagePos();
        int x=(short)pos,y=(short)(pos>>16);
        int l=(int)m.LParam.ToInt64();
        var local=PointToClient(c.PointToScreen(new Point((short)l,(short)(l>>16))));
        int ex=local.X-(x-Follow.Left(x,dest.Left,0,scale));
        int ey=local.Y-(y-Follow.Left(y,dest.Top,0,(double)dest.Height/Height));
        int error=Math.Max(Math.Abs(ex),Math.Abs(ey));
        if(m.Msg==0x201 && scale==new double[]{.25,.5,1,1.5}[index] && dest.Height==Height*scale){
            baseDown++;if(error==0)baseDownExact++;
        }
        r.error.Add(error);
        if(m.Msg!=0x200)r.press.Add(error);
        r.age.Add(Math.Max(0,unchecked(Environment.TickCount-Native.GetMessageTime())));
        return false;
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        timer.Stop();Application.RemoveMessageFilter(this);
        if(probe!=null)probe.Dispose();
        started=false;
        Bounds=initial;
        Program.Log("row="+index+" "+R);
        Program.Log("detail="+index+" baseDown="+baseDown+" exact="+baseDownExact+" right="+right+" firstLineChanges="+scrollChanges+" holdPad="+holdPad+" sameRowDrop="+sameRow+" copied="+completed+" cancelled="+cancelled);
        Program.Log("restored="+(Bounds==initial && Native.Rect(Handle)==initial)+" resizes="+resizes+" unmatched="+unmatched+
            " parentGone="+parent.HasExited+" cpuMs="+(long)Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds);
        snap.Dispose();base.OnFormClosing(e);
    }
}
