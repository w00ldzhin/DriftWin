using System;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;

sealed class Motion:Form {
    // Keep the changing input region off the visible DWM destination.
    sealed class Display:Form {
        protected override CreateParams CreateParams {
            get {
                var p=base.CreateParams;
                p.ExStyle|=0x80000|0x20|0x08000000; // layered, pass through, no activation
                return p;
            }
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        public Display(Rectangle area){
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;Bounds=area;ShowInTaskbar=false;
            TopMost=true;DoubleBuffered=true;BackColor=Color.FromArgb(21,27,42);
        }
    }
    Display display;
    Form ScreenLayer {get{return display==null?(Form)this:display;}}
    readonly bool split;
    int pins,refreshes;
    void RefreshThumb(Source s,int row){
        var props=new Native.Thumb{dest=Native.Raw(s.Boxes[row]),flags=1|4|8|16,visible=1,opacity=255,client=1};
        if(Native.DwmUpdateThumbnailProperties(s.Thumbs[row],ref props)!=0)errors++;
        refreshes++;
    }
    sealed class Source {
        public readonly Process Process;
        public readonly Snapshot State;
        public readonly Size Size;
        public readonly IntPtr[] Handles=new IntPtr[4];
        public readonly Rectangle[] Homes=new Rectangle[4];
        readonly string name;
        public IntPtr[] Thumbs=new IntPtr[4];
        public Rectangle[] Boxes=new Rectangle[4];
        public Source(string id,bool sink,bool focusProbe){
            name=sink?"sink":"source";
            State=new Snapshot(id+name,true);
            Size=Receiver.Dimensions(sink);
            var info=new ProcessStartInfo(Application.ExecutablePath,(focusProbe?"switch ":"motion ")+id+" "+name+" "+System.Diagnostics.Process.GetCurrentProcess().Id);
            info.UseShellExecute=false;
            Process=System.Diagnostics.Process.Start(info);
        }
        public bool Ready(){
            for(int i=0;i<4;i++){
                if(Handles[i]!=IntPtr.Zero)continue;
                Handles[i]=Native.Find(Process.Id,Size,"DriftWin "+name+i);
                if(Handles[i]==IntPtr.Zero)return false;
                Homes[i]=Native.Rect(Handles[i]);
            }
            return true;
        }
        public bool Alive(){return !Process.HasExited && Array.TrueForAll(Handles,h=>Native.Owned(h,Process.Id));}
    }
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Timer timer=new Timer();
    readonly Pad pad=new Pad();
    readonly RangeProbe range=new RangeProbe();
    readonly int[] factors={25,50,100,150};
    readonly Stats cost=new Stats();
    readonly string mode,token;
    readonly int seconds;
    Source[] sources;
    Point lastMouse=new Point(int.MinValue,int.MinValue);
    bool ready,gesture,busy,done;
    double zoom=1,tx,ty,dist,cx,cy;
    int errors,moves,misses,opened,blocked,swallowed,withPad,frames,goodPixels,drift,steps;
    int lastSource=-1,lastRow=-1;
    int pixelChecks;
    readonly int[] colors=new int[8];
    int start;
    public Motion(string[] args){
        split=args[0]=="split" || args[0]=="verify" || args[0]=="abort" || args[0]=="switch";
        mode=args[0]=="split"?"motion":args[0]=="abort"?"crash":args[0]=="verify"?"sweep":args[0];
        token=args[1];
        seconds=mode=="motion"?145:4;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        Bounds=Screen.PrimaryScreen.WorkingArea;
        if(Width<1250 || Height<930)throw new Exception("Test requires 1250 x 930 working area");
        DoubleBuffered=true;TopMost=true;
        BackColor=Color.FromArgb(21,27,42);Text="DriftWin native motion test";
        timer.Interval=16;timer.Tick+=Tick;
        pad.Report=Program.Log;
        pad.Reset=delegate{gesture=false;dist=0;lastMouse=new Point(int.MinValue,int.MinValue);};
        pad.Sample=MoveCamera;
        range.SetOpen=delegate(bool open){if(!open){Region=null;RefreshRegion();}else lastMouse=new Point(int.MinValue,int.MinValue);};
    }
    void RefreshRegion(){if(!split)LayoutViews();}
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        if(!Program.RegisterHotKey(Handle,1,0x4003,0x51))throw new Exception("Hotkey unavailable");
        if(!Pad.RegisterTouchpadCapableWindow(Handle,true))throw new Exception("PTP registration");
        range.SetMouse=true;range.Start(Handle);
        if(split){
            display=new Display(Bounds);
            display.Paint+=DrawLabels;
            if(!Native.SetLayeredWindowAttributes(display.Handle,0,255,2))throw new Exception("Display opacity");
            display.Show(this);
        }
        sources=new[]{new Source(token,false,mode=="switch"),new Source(token,true,mode=="switch")};
        timer.Start();
    }
    void LayoutViews(){
        int y=(Height-834)/2+42;
        for(int i=0;i<4;i++){
            int left=(Width-((520+152)*factors[i]/100+18))/2;
            foreach(var s in sources){
                int w=s.Size.Width*factors[i]/100,h=s.Size.Height*factors[i]/100;
                var r=new Rectangle((int)Math.Round(left*zoom+tx),(int)Math.Round(y*zoom+ty),Math.Max(1,(int)Math.Round(w*zoom)),Math.Max(1,(int)Math.Round(h*zoom)));
                s.Boxes[i]=r;
                if(s.Thumbs[i]==IntPtr.Zero && Native.DwmRegisterThumbnail(ScreenLayer.Handle,s.Handles[i],out s.Thumbs[i])!=0)throw new Exception("DWM registration");
                RefreshThumb(s,i);
                left+=w+18;
            }
            y+=232*factors[i]/100+26;
        }
        frames++;ScreenLayer.Invalidate();
    }
    void MoveCamera(Point a,Point b,Point anchor){
        range.Open(true);
        var p=PointToClient(anchor);
        double x=(a.X+b.X)*.5,y=(a.Y+b.Y)*.5;
        double d=Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2));
        if(dist>1 && d>1){
            double z=Math.Max(.15,Math.Min(3,zoom*d/dist));
            tx=p.X+(tx-p.X)*z/zoom+(x-cx)*.1;
            ty=p.Y+(ty-p.Y)*z/zoom+(y-cy)*.1;
            zoom=z; LayoutViews();
        }
        gesture=true;dist=d;cx=x;cy=y;
        Track(Cursor.Position,true);
    }
    bool Find(Point point,out int row,out int index){
        row=index=-1;
        var p=PointToClient(point);
        for(int i=0;i<4;i++)for(int j=0;j<2;j++){
            if(sources[j].Boxes[i].Contains(p)){row=i;index=j;return true;}
        }
        return false;
    }
    void ReleaseTarget(){
        if(lastSource>=0){
            var old=sources[lastSource];
            var h=old.Handles[lastRow];
            if(Native.Owned(h,old.Process.Id))Native.SetWindowPos(h,IntPtr.Zero,old.Homes[lastRow].Left,old.Homes[lastRow].Top,0,0,0x15);
            if(split)RefreshThumb(old,lastRow);
        }
        lastSource=lastRow=-1;
    }
    void Track(Point mouse,bool force){
        if(!ready || busy || done || (mode=="motion" && !AcceptForeground()) || (!force && lastMouse==mouse))return;
        busy=true;
        try{
            int i,j;lastMouse=mouse;
            bool inside=Find(mouse,out i,out j);
            bool pin=false;
            if(split && mode=="motion" && lastSource>=0){
                var prior=sources[lastSource];
                bool same=i==lastRow && j==lastSource;
                pin=Follow.PinCapture(lastRow,lastSource,!same && Native.Captured(prior.Handles[lastRow],prior.Process.Id),same);
                if(pin){i=lastRow;j=lastSource;pins++;}
            }
            if(!inside && !pin){
                if(Region!=null){Region=null;ReleaseTarget();RefreshRegion();}
                return;
            }
            var s=sources[j];
            if(!s.Alive()){errors++;return;}
            var r=RectangleToScreen(s.Boxes[i]);
            int x=Follow.Left(mouse.X,r.Left,0,(double)r.Width/s.Size.Width);
            int y=Follow.Left(mouse.Y,r.Top,0,(double)r.Height/s.Size.Height);
            if(!Bounds.Contains(new Rectangle(x,y,s.Size.Width,s.Size.Height))){
                Region=null;blocked++;ReleaseTarget();RefreshRegion();return;
            }
            bool change=lastSource!=j || lastRow!=i;
            if(change)ReleaseTarget();
            var t=Stopwatch.GetTimestamp();
            s.State.Write(i,r,s.Size.Width,gesture);
            if(!Native.SetWindowPos(s.Handles[i],IntPtr.Zero,x,y,0,0,(uint)(0x11|(change?0:4)))){errors++;return;}
            cost.Add((int)((Stopwatch.GetTimestamp()-t)*1000000/Stopwatch.Frequency));
            moves++;if(gesture)withPad++;
            if(Native.Rect(s.Handles[i])!=new Rectangle(x,y,s.Size.Width,s.Size.Height)){drift++;Region=null;return;}
            lastSource=j;lastRow=i;
            if(split)RefreshThumb(s,i);
            if(pin){Region=null;lastMouse=new Point(int.MinValue,int.MinValue);return;}
            if(range.Closed)return;
            var p=PointToClient(mouse);
            var hole=Rectangle.Intersect(new Rectangle(p.X-7,p.Y-7,15,15),s.Boxes[i]);
            var region=new Region(ClientRectangle);region.Exclude(hole);Region=region;
            RefreshRegion();
            opened++;
            if(Native.GetAncestor(Program.WindowFromPoint(mouse),2)!=s.Handles[i]){
                misses++;Region=null;RefreshRegion();
            }
        }finally{busy=false;}
    }
    void CheckPixels(){
        pixelChecks++;
        int k=0,mask=0;
        var dc=Native.GetDC(IntPtr.Zero);
        try{
            foreach(var s in sources)foreach(var r in s.Boxes){
                var p=PointToScreen(new Point(r.Left+r.Width/2,r.Top+Math.Max(2,r.Height*7/232)));
                uint c=Native.GetPixel(dc,p.X,p.Y);
                int red=(int)(c&255),green=(int)((c>>8)&255),blue=(int)((c>>16)&255);
                if(pixelChecks==3)Program.Log("probe="+k+" rgb="+red+","+green+","+blue);
                if(s==sources[0]?blue>115 && red<90 && green<115:green>95 && blue<135 && red<55){goodPixels++;colors[k]++;mask|=1<<k;}
                k++;
            }
        }finally{Native.ReleaseDC(IntPtr.Zero,dc);}
        Program.Log("sample="+pixelChecks+" mask="+mask+" active="+lastSource+","+lastRow);
    }
    bool wasActive,leaving;
    bool AcceptForeground(){
        if(leaving)return false;
        var h=Native.GetForegroundWindow();
        bool ours=h==Handle || h==ScreenLayer.Handle;
        if(!ours && h!=IntPtr.Zero){
            var root=Native.GetAncestor(h,3); // GA_ROOTOWNER includes owned popup windows
            foreach(var s in sources)
                if(Array.IndexOf(s.Handles,root)>=0 && Native.Owned(root,s.Process.Id))ours=true;
        }
        if(Follow.ExitOnSwitch(wasActive,ours)){
            leaving=true;Region=null;
            Program.Log("exitOutside=True");
            BeginInvoke(new Action(Close));
        }
        wasActive|=ours;
        return ours;
    }
    // Deliberately expose only a disposable form, never a user's window.
    Form cover;
    Source controller;
    IntPtr coverHandle;
    bool away,checkedSwitch;
    void CheckSwitch(int ms){
        if(ms<500 || checkedSwitch)return;
        var r=sources[0].Boxes[2];
        var p=PointToScreen(new Point(r.Left+60,r.Top+40));
        if(controller==null && cover==null){
            if(!AcceptForeground())return;
            Track(p,true);
            var active=Native.GetForegroundWindow();
            foreach(var s in sources)if(Array.IndexOf(s.Handles,active)>=0 && Native.Owned(active,s.Process.Id)){
                controller=s;
                System.IO.File.WriteAllText(System.IO.Path.Combine(Program.Folder,"focus.request"),"");
                return;
            }
            cover=new Form{StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,
                Bounds=new Rectangle(Left+10,Top+10,96,96),Text="DriftWin focus control"};
            cover.Show();cover.Activate();
            coverHandle=cover.Handle;
            return;
        }
        if(ms<950)return;
        if(controller!=null && coverHandle==IntPtr.Zero){
            var active=Native.GetForegroundWindow();
            if(Native.Owned(active,controller.Process.Id) && Array.IndexOf(controller.Handles,active)<0 &&
               Native.Find(controller.Process.Id,Native.Rect(active).Size,"DriftWin focus control")==active)
                coverHandle=active;
        }
        if(coverHandle==IntPtr.Zero || (controller!=null && !Native.Owned(coverHandle,controller.Process.Id)))return;
        if(ms<1350){
            if(Native.Rect(coverHandle).Left!=p.X-48){
                Track(p,true);
                away=Native.GetForegroundWindow()==coverHandle &&
                    Native.GetAncestor(Program.WindowFromPoint(p),2)==sources[0].Handles[2];
                Native.SetWindowPos(coverHandle,IntPtr.Zero,p.X-48,p.Y-48,0,0,0x15);
            }
            return;
        }
        checkedSwitch=true;
        bool front=Native.GetForegroundWindow()==coverHandle;
        bool covered=Native.GetAncestor(Program.WindowFromPoint(p),2)==coverHandle;
        int before=misses;
        Track(p,true);
        Program.Log("switch foreground="+front+" away="+away+" covered="+covered+" closed="+(misses>before && Region==null));
        AcceptForeground();
    }
    void Tick(object sender,EventArgs e){
        if(done)return;
        if(!ready){
            if(clock.Elapsed.TotalSeconds>9){Program.Log("error=fixture startup source="+sources[0].Ready()+" sink="+sources[1].Ready());Close();return;}
            if(!sources[0].Ready() || !sources[1].Ready())return;
            LayoutViews();start=Environment.TickCount;ready=true;
            Program.Log("ready pids="+sources[0].Process.Id+","+sources[1].Process.Id);
            return;
        }
        if(!sources[0].Alive()||!sources[1].Alive()){Program.Log("error=lost process");Close();return;}
        int ms=unchecked(Environment.TickCount-start);
        range.Tick();
        if(ms>=seconds*1000){
            if(mode!="motion")Program.Log("checks="+pixelChecks+" rows="+String.Join(",",colors)+" misses="+misses+" errors="+errors+" drift="+drift+" layouts="+frames);
            if(mode=="crash"){Program.Log("abrupt exit moves="+moves+" pixels="+goodPixels);Environment.Exit(29);}
            Close();return;
        }
        if(steps++%20==0)ScreenLayer.Invalidate(new Rectangle(0,0,Width,64));
        if(mode=="switch"){CheckSwitch(ms);return;}
        if(mode=="motion"){Track(Cursor.Position,false);return;}
        if(ms<500)return;
        if(steps%12==0)CheckPixels();
        int i=(ms/350)%4,j=(ms/1400)%2;
        var rect=sources[j].Boxes[i];
        Track(PointToScreen(new Point(rect.Left+rect.Width/3+(steps%12),rect.Top+rect.Height/2)),true);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){Close();return;}
        if(ready && !done && mode=="motion"){
            if(m.Msg==0xff || m.Msg==0x239 || m.Msg==0x23a || m.Msg==0x201){
                var p=Cursor.Position;
                int row,index;
                bool inside=Find(p,out row,out index);
                range.Receive(m.Msg,inside?2:0);
                if(m.Msg==0x201 && inside)swallowed++;
                if(m.Msg==0xff)Track(p,false);
            }
            if(m.Msg>=0x245 && m.Msg<=0x24C && pad.Read(ref m,2)){m.Result=IntPtr.Zero;return;}
        }
        base.WndProc(ref m);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(!split)DrawLabels(this,e);
    }
    void DrawLabels(object sender,PaintEventArgs e){
        if(!ready)return;
        using(var f=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel)){
            e.Graphics.DrawString("DriftWin  1.4    /    Текст, ползунок, оранжевая метка → A или B     •     Ctrl+Alt+Q     •     "+(seconds-(Environment.TickCount-start)/1000)+" с     •     PTP "+pad.Two,f,Brushes.White,24,16);
            for(int i=0;i<4;i++){
                var r=sources[0].Boxes[i];
                e.Graphics.DrawString(Math.Round(factors[i]*zoom)+"%",f,Brushes.White,r.Left-85,r.Top+8);
            }
        }
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        done=true;timer.Stop();Program.UnregisterHotKey(Handle,1);
        if(cover!=null)cover.Dispose();
        pad.End("closed");Program.Log(pad.Summary());Program.Log(range.Summary());
        if(split)Program.Log("capturePins="+pins+" refreshes="+refreshes);
        Program.Log(String.Format("moves={0} withPad={1} frames={2} opened={3} misses={4} blocked={5} intercepted={6} drift={7} errors={8} pixels={9} updateUs={10} cpuMs={11} elapsedMs={12}",
            moves,withPad,frames,opened,misses,blocked,swallowed,drift,errors,goodPixels,cost,
            (long)Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds,clock.ElapsedMilliseconds));
        foreach(var s in sources){
            foreach(var t in s.Thumbs)if(t!=IntPtr.Zero)Native.DwmUnregisterThumbnail(t);
            for(int i=0;i<4;i++)if(Native.Owned(s.Handles[i],s.Process.Id)){
                Native.SetWindowPos(s.Handles[i],IntPtr.Zero,s.Homes[i].Left,s.Homes[i].Top,0,0,0x15);
                Program.Log("beforeCloseRestored="+(Native.Rect(s.Handles[i])==s.Homes[i]));
                Native.PostMessage(s.Handles[i],16,IntPtr.Zero,IntPtr.Zero);
            }
            s.State.Dispose();
        }
        base.OnFormClosed(e);
    }
}
