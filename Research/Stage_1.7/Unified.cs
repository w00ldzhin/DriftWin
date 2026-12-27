using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    static void Mask(Surface v,Point? p){
        if(p==null){v.Region=null;return;}
        var r=new Region(v.ClientRectangle);
        r.Exclude(new Rectangle(p.Value.X-3,p.Value.Y-3,7,7));
        v.Region=r;
    }
    static void Band(Surface host,Partner[] apps,bool above){
        // Transient test windows only. Never activate or change a foreign HWND.
        IntPtr z=(IntPtr)(above?-1:-2);
        foreach(var t in apps)Check(t.Alive()&&Native.SetWindowPos(t.H,z,0,0,0,0,0x13));
        Check(GetProp(host.Handle,key)==One&&Native.SetWindowPos(host.Handle,z,0,0,0,0,0x13));
        Application.DoEvents();
    }
    static void Unified(string mode,Partner[] apps){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=1280&&area.Height>=720);
        using(var host=new Canvas17{BackColor=Orange,Bounds=new Rectangle(area.Left+(area.Width-880)/2,area.Top+(area.Height-606)/2,880,606)}){
            host.Show();Above(host);Check(SetProp(host.Handle,key,One));
            if(mode=="early"||mode=="follow"){Race(host,apps,mode=="follow");return;}
            if(mode=="motion"||mode=="live"||mode=="fenced"||mode=="joined"||mode=="paced"){
                bool grouped=mode=="joined"||mode=="paced";
                Continuous(host,apps,mode=="live",mode=="fenced"||grouped,grouped,mode=="paced");
                return;
            }
            if(mode=="life"){Lifecycle(host,apps);return;}
            if(mode!="probe"){Batch(host,apps,mode);return;}
            var s=new SceneSnapshot(1,1,1,Now(),0,0,1);
            var pt=s.Project(0,40,65);var screen=host.PointToScreen(pt);
            using(var log=new StreamWriter("probe.csv"){AutoFlush=true}){
                log.WriteLine("phase,input,closed,open,side,color");
                Action<int,int> inspect=delegate(int phase,int color){
                    Mask(host,null);Application.DoEvents();
                    var x=WindowFromPoint(screen);
                    Mask(host,pt);Application.DoEvents();
                    log.WriteLine(String.Join(",",phase,Yes(DesktopReceivesInput()),Yes(x==host.Handle),
                        Yes(WindowFromPoint(screen)==apps[0].Edit),Yes(WindowFromPoint(new Point(screen.X+20,screen.Y))==host.Handle),color));
                };
                foreach(int i in new[]{1,0}){
                    apps[i].Move(host.PointToScreen(s.Rect(i).Location),host.Handle);apps[i].Cmd(0,i+2);
                }
                inspect(0,0);
                Band(host,apps,true);
                inspect(13,0);
                using(var probe=new Probe(host)){
                    inspect(1,0);
                    using(var display=new Display(host,apps,'D')){
                        for(int k=0;k<10;k++){
                            Check(Running());
                            for(int i=0;i<2;i++)display.Fetch(i,s.Rect(i));
                            display.Submit();
                            long t;inspect(k+2,probe.Read(Marks(s),out t));
                        }
                    }
                }
                inspect(12,0);
                Band(host,apps,false);
                inspect(14,0);
            }
        }
    }
}
