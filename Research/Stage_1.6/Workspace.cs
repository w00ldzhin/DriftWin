using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

static partial class Program {
    const int EditorToken=23;
    sealed partial class Target{
        public IntPtr EditProbe(int action){
            if(action==0){
                Check(text!=null&&SetProp(text.Handle,key,(IntPtr)EditorToken));
                return text.Handle;
            }
            if(action==1){
                if(!text.ContextMenuStrip.Visible)return Z;
                text.ContextMenuStrip.Close();return One;
            }
            if(action==2)return GetCapture()==text.Handle&&ReleaseCapture()?One:Z;
            throw new InvalidOperationException();
        }
    }
    static int sequence;
    static void PostEditor(IntPtr edit,int msg,IntPtr w,Point point){
        Check(Running()&&Child(edit,EditorToken)&&Native.PostMessage(edit,msg,w,Pack(point)));
        Barrier(++sequence);
    }
    static Point Project(Rectangle r,int x,int y){
        return new Point(r.Left+(x*r.Width+180)/360,r.Top+(y*r.Width+180)/360);
    }
    static int Yes(bool b){return b?1:0;}
    // Never inject device events. Compare the system hit test with an independently
    // addressed EDIT transaction. An unavailable hit must remain in the denominator.
    static void Workspace(int run){
        var a=Screen.PrimaryScreen.WorkingArea;
        Check(a.Width>=1400&&a.Height>=720&&Control.MouseButtons==MouseButtons.None);
        Check(Ask(FaultCall,Z,Z)==One);
        Check(Ask(0x8457,Z,Z)==One);
        IntPtr edit=Ask(0x8458,Z,Z);
        Check(Child(edit,EditorToken));
        using(var host=new Surface{Bounds=new Rectangle(a.Right-905,a.Top+45,880,606),BackColor=Orange})
        using(var probe=new Probe(host))
        using(var graph=new Graph(host))
        using(var log=new StreamWriter("workspace.csv"){AutoFlush=true})
        using(var proc=Process.GetCurrentProcess()){
            Surface peer=null;
            log.WriteLine("run,step,sample,generation,width,hits,selected,focus,capture,free,menu,cancel,want,color,ageUs,elapsedUs,editUs,src,other");
            try{
                graph.Bind(0,source,owner.Id,3);
                for(int i=0;i<42;i++){
                    Check(Running()&&Valid()&&Control.MouseButtons==MouseButtons.None);
                    if(i==18){
                        graph.Bind(1,Z,0,3);peer.Close();peer.Dispose();peer=null;
                    }
                    if(i==0||i==21){
                        peer=new Surface{Bounds=new Rectangle(a.Left+35,a.Top+105,360,196)};
                        peer.Controls.Add(new Label{Text="DriftWin B",Bounds=new Rectangle(100,8,148,32)});
                        Check(SetProp(peer.Handle,key,One));
                        peer.Show();Above(host);graph.Bind(1,peer.Handle,proc.Id,3);
                    }
                    int gen=i<18?1:i<21?0:2;
                    int width=90+36*(10-Math.Abs(i%20-10));
                    var r=new Rectangle(45+(int)(24*Math.Sin(i*.42)),160+(int)(46*Math.Cos(i*.27)),width,0);
                    var q=new Rectangle(Project(r,270,70),r.Size);
                    var pts=new[]{Project(r,235,170),Project(q,272,170),Project(r,310,170)};
                    var point=Project(r,25,64);
                    var screen=host.PointToScreen(point);
                    int x=Map(point.X,r.X,width,360),y=Map(point.Y,r.Y,width,360);
                    var origin=new Point(screen.X-x,screen.Y-y);
                    Check(host.Bounds.Contains(new Rectangle(origin,new Size(360,196))));
                    Place(origin);
                    var mask=new Region(host.ClientRectangle);
                    mask.Exclude(new Rectangle(point.X-3,point.Y-3,7,7));
                    host.Region=mask;
                    Check(Valid()&&Native.SetWindowPos(source,host.Handle,0,0,0,0,0x13));
                    Application.DoEvents();
                    var local=screen;
                    Check(Child(edit,EditorToken)&&ScreenToClient(edit,ref local));
                    int hit=Yes(WindowFromPoint(screen)==edit&&local==new Point(x-6-2,y-51-2));
                    int menu=0,cancel=0;
                    long start=Now();
                    PostEditor(edit,513,One,local);
                    var g=Gui(source);
                    int focus=Yes(g.size>0&&g.focus==edit),held=Yes(g.size>0&&g.capture==edit);
                    var end=new Point(local.X+81,local.Y);
                    PostEditor(edit,512,One,end);
                    PostEditor(edit,514,Z,end);
                    int range=ReadEdit(edit,EditorToken,0xb0,0);
                    int selected=Yes((range&65535)<(range>>16));
                    if(i%7==2){
                        PostEditor(edit,513,One,local);
                        bool captured=Gui(source).capture==edit;
                        PostEditor(edit,31,Z,Point.Empty);
                        cancel=Yes(captured&&Gui(source).capture==Z);
                        if(Gui(source).capture==edit)Ask(0x8458,(IntPtr)2,Z);
                    }
                    if(i%7==4){
                        PostEditor(edit,0x7b,edit,screen);
                        menu=Yes(Ask(0x8458,One,Z)==One);
                    }
                    g=Gui(source);
                    int free=Yes(g.size>0&&g.capture==Z);
                    long editUs=Us(start),t=Now();
                    int c=2+i%2,d=gen==0?5:1+i%2;
                    int want=c+16*d+256*(gen==0?c:d);
                    Ask(0x8457,(IntPtr)(c+1),Z);
                    if(peer!=null){peer.BackColor=d==1?Blue:Green;peer.Refresh();}
                    for(int s=0;s<5;s++){
                        long stamp;
                        int first=graph.DrawSlot(0,r,c,out stamp);
                        int second=peer==null?-1:graph.DrawSlot(1,q,d,out stamp);
                        graph.Commit();
                        Application.DoEvents();Check(DwmFlush()==0);
                        int color=probe.Read(pts,out stamp);
                        long age=stamp==0?-1:(long)(Now()*1e6/Stopwatch.Frequency-stamp/10.0);
                        log.WriteLine(String.Join(",",run,i,s,gen,width,hit,selected,focus,held,free,menu,cancel,
                            want,color,age,Us(t),editUs,first,second));
                    }
                }
            }finally{
                if(peer!=null)peer.Dispose();
                if(Valid())Ask(0x8457,(IntPtr)2,Z);
            }
        }
    }
}
