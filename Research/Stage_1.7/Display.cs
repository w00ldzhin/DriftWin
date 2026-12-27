using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    sealed class Display:IDisposable{
        [DllImport("Scene17.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int SceneOpen(IntPtr h,string tag,out IntPtr g);
        [DllImport("Scene17.dll")]static extern int SceneBind(IntPtr g,int slot,IntPtr h,int pid,int kind);
        [DllImport("Scene17.dll")]static extern int SceneDraw(IntPtr g,int slot,int x,int y,int width,uint fill,out long stamp);
        [DllImport("Scene17.dll")]static extern int ScenePan(IntPtr g,int slot,int x,int y,int width);
        [DllImport("Scene17.dll")]static extern int SceneCommit(IntPtr g);
        [DllImport("Scene17.dll")]static extern int SceneFence(IntPtr g);
        [DllImport("Scene17.dll")]static extern void SceneClose(IntPtr g);
        readonly IntPtr[] first=new IntPtr[2],last=new IntPtr[2];
        readonly Surface[] mid=new Surface[2];
        readonly Partner[] apps;
        readonly char mode;
        [DllImport("Scene17.dll")]static extern int SceneLabel(IntPtr h,ref IntPtr badge,int id);
        [DllImport("Scene17.dll")]static extern void BadgeClose(IntPtr badge);
        IntPtr scene,badge;
        static void Require(int r){if(r<0)throw new ExternalException("GPU",r);}
        public Display(Surface view,Partner[] pair,char kind){
            apps=pair;mode=kind;
            try{
                if(kind>='C')Require(SceneOpen(view.Handle,key,out scene));
                for(int i=0;i<2;i++){
                    Partner app=apps[i];Check(app.Alive());
                    if(scene!=Z){Require(SceneBind(scene,i,app.H,app.Proc.Id,3));continue;}
                    IntPtr input=app.H;
                    if(kind=='B'){
                        var m=mid[i]=new Surface{Bounds=new Rectangle(view.Left+20+i*385,view.Top+42,360,196)};
                        m.Show();Check(SetProp(m.Handle,key,One));
                        Require(Native.DwmRegisterThumbnail(m.Handle,input,out first[i]));
                        Draw(first[i],m.ClientRectangle,"default");input=m.Handle;
                    }
                    Require(Native.DwmRegisterThumbnail(view.Handle,input,out last[i]));
                }
            }catch{Dispose();throw;}
        }
        public long Fetch(int i,Rectangle r){
            Check(apps[i].Alive());
            if(scene==Z){Draw(last[i],r,"default");return 0;}
            long t;Require(SceneDraw(scene,i,r.X,r.Y,r.Width,0,out t));return t;
        }
        public void Pan(SceneSnapshot s){
            Require(SceneLabel(scene,ref badge,s.Id));
            for(int i=0;i<2;i++){
                Check(apps[i].Alive());
                var r=s.Rect(i);
                Require(ScenePan(scene,i,r.X,r.Y,r.Width));
            }
        }
        public long Submit(){
            if(scene!=Z)Require(SceneCommit(scene));
            long submitted=Now();
            if(mode>='D')Require(SceneFence(scene));
            Check(DwmFlush()==0);
            return submitted;
        }
        public void Dispose(){
            if(badge!=Z){BadgeClose(badge);badge=Z;}
            if(scene!=Z){SceneClose(scene);scene=Z;}
            for(int i=0;i<2;i++){Drop(ref last[i]);Drop(ref first[i]);if(mid[i]!=null)mid[i].Dispose();}
        }
    }
    static Point[] Marks(SceneSnapshot s){
        return new[]{s.Project(0,85,172),s.Project(0,265,172),s.Project(1,85,172),s.Project(1,265,172)};
    }
}
