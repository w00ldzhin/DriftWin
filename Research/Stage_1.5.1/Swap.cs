using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    static void Swap(int run,bool probe=false){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=1300 && area.Height>=560);
        Place(new Point(area.X+36,area.Y+36));
        using(var host=new Surface())
        using(var view=new Glass())
        using(var w=new StreamWriter(probe?"repair.csv":"swap.csv")){
            host.Bounds=new Rectangle(area.Right-820,area.Top+32,820,500);
            host.BackColor=view.BackColor=Orange;host.Show();view.Cover(host);
            var dest=Box(90);
            var point=host.PointToScreen(new Point(dest.X+45,dest.Y+5));
            w.WriteLine("method,step,prepareUs,pre,opened,swapUs,first,second,flushUs"+(probe?",closed":""));
            string[] names=probe?new[]{"steady","alpha","pulse"}:new[]{"cold","standby","pulse","parallel"};
            for(int j=0;j<6*names.Length;j++){
                string mode=names[(j+run)%names.Length];
                Check(Running());Application.DoEvents();
                Ask(Change,(IntPtr)4,Z);
                IntPtr old=Register(view,source),spare=Z;
                try{
                    long t=Now();
                    if(mode=="standby")spare=Register(view,source);
                    long prepare=Us(t);
                    Draw(old,dest,"default");Check(DwmFlush()==0);
                    int pre=Sentinel(host,point);
                    Ask(Change,One,Z);
                    Check(DwmFlush()==0);int opened=Sentinel(host,point);
                    Ask(Change,Z,Z);
                    int closed=-1;
                    if(probe){
                        Draw(old,dest,"default");Check(DwmFlush()==0);
                        closed=Sentinel(host,point);
                    }
                    // No intentional frame boundary between retiring the old and exposing the new.
                    t=Now();
                    if(mode=="steady" || mode=="alpha"){
                        var change=new Native.Thumb{flags=4,opacity=mode=="alpha"?(byte)254:(byte)255};
                        Check(Native.DwmUpdateThumbnailProperties(old,ref change)==0);
                        Draw(old,dest,"default");
                    }else if(mode=="pulse"){
                        var hide=new Native.Thumb{flags=8,visible=0};
                        Check(Native.DwmUpdateThumbnailProperties(old,ref hide)==0);
                        Draw(old,dest,"default");
                    }else{
                        if(mode=="cold")Drop(ref old);
                        if(spare==Z)spare=Register(view,source);
                        Draw(spare,dest,"default");
                        Drop(ref old);
                    }
                    long swap=Us(t);
                    t=Now();Check(DwmFlush()==0);long flush=Us(t);
                    int first=Sentinel(host,point);
                    Check(DwmFlush()==0);
                    int second=Sentinel(host,point);
                    w.WriteLine(String.Join(",",mode,j,prepare,pre,opened,swap,first,second,flush)+(probe?","+closed:""));
                }finally{Drop(ref old);Drop(ref spare);}
            }
        }
    }
}
