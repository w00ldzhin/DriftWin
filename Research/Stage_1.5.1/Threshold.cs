using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
static partial class Program {
    static readonly Color Orange=Color.FromArgb(245,123,28);
    static void Threshold(int run){
        var area=Screen.PrimaryScreen.WorkingArea;
        Check(area.Width>=1300 && area.Height>=560);
        Place(new Point(area.X+36,area.Y+36));
        using(var w=new StreamWriter("threshold.csv")){
            w.WriteLine("caseId,phase,width,height,left,center,right");
            string[] names={"glass","plain","small","toggle","dormant","alpha","renew","late"};
            for(int j=0;j<names.Length;j++){
                string mode=names[(j+run*3)%names.Length];
                using(var host=new Surface())
                using(var glass=mode=="plain"?null:new Glass()){
                    Check(Running());Ask(Change,(IntPtr)4,Z);
                    host.Bounds=new Rectangle(area.Right-820,area.Top+32,820,500);
                    host.BackColor=Orange;host.Show();
                    if(glass!=null){glass.BackColor=Orange;glass.Cover(host);}
                    Surface view=glass==null?host:glass;
                    IntPtr old=Register(view,source),spare=Z;
                    try{
                        if(mode=="dormant")spare=Register(view,source);
                        foreach(string phase in new[]{"before","popup","closed","reset"}){
                            if(phase=="popup"){
                                if(mode=="toggle"){
                                    var hide=new Native.Thumb{flags=8,visible=0};
                                    Check(Native.DwmUpdateThumbnailProperties(old,ref hide)==0);
                                    Check(DwmFlush()==0);
                                }
                                Ask(Change,One,Z);
                                if(mode=="late")spare=Register(view,source);
                            }
                            if(phase=="closed"){
                                Ask(Change,Z,Z);Ask(Change,(IntPtr)3,Z);
                                if(mode=="renew")spare=Register(view,source);
                                if(spare!=Z){Drop(ref old);old=spare;spare=Z;}
                            }
                            if(phase=="reset"){Drop(ref old);old=Register(view,source);}
                            var sizes=phase=="closed"?new[]{Box(90),Box(178),Box(179),Box(180),Box(181),Box(90)}:
                                new[]{Box(phase=="popup" && mode!="small"?360:90)};
                            foreach(var r in sizes){
                                if(phase!="popup" || mode!="toggle"){
                                    var props=new Native.Thumb{flags=29,dest=Native.Raw(r),client=1,visible=1,opacity=mode=="alpha"?(byte)254:(byte)255};
                                    Check(Native.DwmUpdateThumbnailProperties(old,ref props)==0);
                                }
                                Application.DoEvents();Check(DwmFlush()==0);
                                Func<int,int> probe=n=>Sentinel(host,host.PointToScreen(new Point(r.X+r.Width*n/4,r.Y+r.Height/9)));
                                w.WriteLine(String.Join(",",mode,phase,r.Width,r.Height,probe(1),probe(2),probe(3)));
                            }
                        }
                    }finally{Drop(ref old);Drop(ref spare);}
                }
            }
        }
    }
}
