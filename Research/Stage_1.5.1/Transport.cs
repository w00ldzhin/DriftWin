using System;
using System.Drawing;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Windows.Forms;
using System.Runtime.InteropServices;

static partial class Program {
    const int StartPath=0x8412,Packet=0x8413,Finish=0x8414;
    const int RecordSize=32, DataSize=65536;
    [DllImport("user32")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    static string Channel {get{return "Local\\"+key+"-packets";}}
    // Once published a slot never changes. Latest is the competing camera state.
    static int Slot(int n){return 64+RecordSize*n;}
    static void Transfer(int seed){
        Place(new Point(Screen.PrimaryScreen.WorkingArea.X+86,Screen.PrimaryScreen.WorkingArea.Y+86));
        using(var file=MemoryMappedFile.CreateNew(Channel,DataSize))
        using(var map=file.CreateViewAccessor())
        using(var sent=new StreamWriter("send.csv")){
            File.WriteAllText("plan","seed "+seed+" / 2 policies x 3 schedules x 32 paths");
            sent.WriteLine("policy,schedule,path,fault,posted");
            Check(Ask(StartPath,Z,Z)==One);
            int seq=0;
            foreach(int policy in new[]{0,1})for(int schedule=0;schedule<3;schedule++){
                var rng=new Random(seed+schedule);
                for(int j=0;j<32;j++){
                    Check(Running() && Valid());
                    int fault=j%8; // 0 focus, 1 destroy and replace, 2 cancel, others normal
                    int count=schedule==2 && j>=16?0:3;
                    sent.WriteLine(String.Join(",",policy,schedule,j,fault,count));
                    for(int k=0;k<3;k++){
                        int p=180+rng.Next(-12,13);
                        int width=new[]{75,150,225,300,450,600}[rng.Next(6)];
                        int left=180-width/2+rng.Next(-6,7);
                        if(count==0)continue; // Admission happens before DOWN.
                        int slot=Slot(++seq);
                        map.Write(slot,Now());
                        map.Write(slot+8,p);map.Write(slot+12,left);map.Write(slot+16,width);
                        map.Write(slot+20,policy);map.Write(slot+24,j);map.Write(slot+28,schedule);
                        System.Threading.Thread.MemoryBarrier();
                        map.Write(0,seq);
                        Check(Valid() && Native.PostMessage(source,Packet,(IntPtr)seq,(IntPtr)k));
                        if(schedule==0)WaitFor(map,seq);
                        else if(schedule==1 && rng.Next(5)==0)System.Threading.Thread.Sleep(1);
                    }
                }
                // Artificial fixed batch credits. Replenish only after the entire batch.
                WaitFor(map,seq);sent.Flush();
            }
            Check(Ask(Finish,Z,Z)==(IntPtr)seq);
        }
    }
    static void WaitFor(MemoryMappedViewAccessor map,int seq){
        long start=Now();
        while(map.ReadInt32(4)<seq){
            Check(Running() && Valid() && Us(start)<6500000);
            System.Threading.Thread.Sleep(1);
        }
    }
    sealed class Sink:Control {
        public int Seen,X,MoveLeft;
        public Sink(){SetStyle(ControlStyles.Selectable,true);BackColor=Purple;Bounds=new Rectangle(30,22,300,142);}
        protected override void OnMouseDown(MouseEventArgs e){Seen=1;X=e.X;base.OnMouseDown(e);}
        protected override void OnMouseMove(MouseEventArgs e){
            Seen=2;X=e.X;MoveLeft=(e.Button&MouseButtons.Left)!=0?1:0;
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e){Seen=3;X=e.X;base.OnMouseUp(e);}
    }
    sealed partial class Target{
        MemoryMappedFile file;
        MemoryMappedViewAccessor map;
        StreamWriter trace;
        Sink sink;
        Button other;
        int last,epoch,locked;
        bool cancelled;
        void CreateSink(){
            sink=new Sink();Controls.Add(sink);epoch++;
            Check(SetProp(sink.Handle,key,One));
        }
        void StopPath(){
            if(!sink.IsDisposed && GetCapture()==sink.Handle)ReleaseCapture();
            cancelled=true;
        }
        void Receive(ref Message m){
            if(m.Msg==StartPath){
                file=MemoryMappedFile.OpenExisting(Channel);map=file.CreateViewAccessor();
                trace=new StreamWriter("delivery.csv");
                trace.WriteLine("id,policy,schedule,path,edge,age,lagUs,error,observed,held,focus,epoch,abort,moveLeft");
                other=new Button{Bounds=new Rectangle(4,170,60,24)};Controls.Add(other);
                CreateSink();Activate();sink.Focus();m.Result=One;return;
            }
            if(m.Msg==Finish){
                StopPath();trace.Dispose();map.Dispose();file.Dispose();
                m.Result=(IntPtr)last;return;
            }
            int id=m.WParam.ToInt32(),k=m.LParam.ToInt32();
            Check(id==++last && k==(id-1)%3);
            int slot=Slot(id),policy=map.ReadInt32(slot+20),j=map.ReadInt32(slot+24),schedule=map.ReadInt32(slot+28);
            if(schedule>0 && k==0)System.Threading.Thread.Sleep(schedule==1?2:6);
            int latest=map.ReadInt32(0);
            System.Threading.Thread.MemoryBarrier();
            Check(latest>=id);
            int p=map.ReadInt32(slot+8),view=policy==0?Slot(latest):slot;
            int q=Map(p,map.ReadInt32(view+12),map.ReadInt32(view+16),300);
            int expected=Map(p,map.ReadInt32(slot+12),map.ReadInt32(slot+16),300);
            if(k==0){
                sink.Focus();locked=epoch;cancelled=false;
            }else if(k==1){
                if(j%8==0)other.Focus();
                if(j%8==1){sink.Dispose();CreateSink();}
                if(j%8==2)SendMessage(sink.Handle,31,Z,Z);
            }
            if(epoch!=locked || !sink.Focused || (k!=0 && GetCapture()!=sink.Handle) || (j%8==2 && k!=0))
                StopPath();
            int observed=0,err=-1;
            if(!cancelled){
                Check(GetProp(sink.Handle,key)==One && Native.GetAncestor(sink.Handle,2)==Handle);
                sink.Seen=0;
                SendMessage(sink.Handle,new[]{513,512,514}[k],k==2?Z:One,Pack(new Point(q,75)));
                observed=sink.Seen;
                if(observed==k+1)err=Math.Abs(sink.X-expected);
            }
            bool held=GetCapture()==sink.Handle;
            if(k==2 && held)StopPath();
            trace.WriteLine(String.Join(",",id,policy,schedule,j,k,latest-id,Us(map.ReadInt64(slot)),err,observed,held?1:0,sink.Focused?1:0,epoch,cancelled?1:0,observed==2?sink.MoveLeft:-1));
            map.Write(4,id);
        }
    }
}
