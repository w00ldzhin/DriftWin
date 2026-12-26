using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    [DllImport("user32")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    const int RunWindows=Begin+7;
    static void Windows(){
        var home=Native.Rect(source);
        Place(new Point(home.Left+45,home.Top+45));
        Post(RunWindows,Z,Z);
        long t=Now();
        while(!File.Exists("finished")){
            Checkpoint();Check(Us(t)<7500000);
            System.Threading.Thread.Sleep(30);
        }
        Check(!File.Exists("failed"));
    }
    sealed partial class FixtureForm {
        static void Result(string test,bool ok){
            File.AppendAllText("windows.csv",test+","+(ok?1:0)+Environment.NewLine);
        }
        void Scenarios(){
            var old=Bounds;
            try{
                Activate();button.Focus();Application.DoEvents();
                Result("foreground",Native.GetForegroundWindow()==Handle && button.Focused);
                using(var edit=new TextBox{Bounds=new Rectangle(8,10,210,30)})
                using(var combo=new ComboBox{Bounds=new Rectangle(225,10,120,30)}){
                    Controls.Add(edit);Controls.Add(combo);
                    combo.Items.AddRange(new object[]{"one","two"});
                    edit.Focus();
                    var point=edit.PointToScreen(new Point(8,8));
                    Result("child",WindowFromPoint(point)==edit.Handle);
                    foreach(char c in "DriftWin")SendMessage(edit.Handle,258,(IntPtr)c,Z);
                    Result("chars",edit.Focused && edit.Text=="DriftWin");
                    var start=Pack(new Point(2,8));var end=Pack(new Point(140,8));
                    SendMessage(edit.Handle,513,Program.Tag,start);
                    SendMessage(edit.Handle,512,Program.Tag,end);
                    SendMessage(edit.Handle,514,Z,end);
                    Result("select",edit.SelectionLength==8 && GetCapture()==Z);
                    SendMessage(edit.Handle,513,Program.Tag,start);
                    SendMessage(edit.Handle,514,Z,start);
                    Result("caret",edit.SelectionStart==0 && edit.SelectionLength==0);
                    SendMessage(edit.Handle,515,Program.Tag,Pack(new Point(20,8)));
                    SendMessage(edit.Handle,514,Z,Pack(new Point(20,8)));
                    Result("double",edit.SelectionLength>0 && GetCapture()==Z);
                    using(var menu=new ContextMenuStrip()){
                        var item=menu.Items.Add("Test");
                        bool clicked=false;item.Click+=delegate{clicked=true;};
                        button.ContextMenuStrip=menu;
                        var xy=Pack(new Point(60,40));
                        SendMessage(button.Handle,516,(IntPtr)2,xy);
                        SendMessage(button.Handle,517,Z,xy);Application.DoEvents();
                        Result("right",menu.Visible);
                        if(!menu.Visible)SendMessage(button.Handle,123,button.Handle,Pack(button.PointToScreen(new Point(60,40))));
                        var pt=new Point(item.Bounds.X+8,item.Bounds.Y+4);
                        Result("menuHit",menu.Visible && WindowFromPoint(menu.PointToScreen(pt))==menu.Handle);
                        if(menu.Visible){
                            SendMessage(menu.Handle,513,Program.Tag,Pack(pt));
                            SendMessage(menu.Handle,514,Z,Pack(pt));
                        }
                        Result("menuClick",clicked);
                        menu.Close();button.ContextMenuStrip=null;
                    }
                    var arrow=Pack(new Point(combo.Width-8,combo.Height/2));
                    SendMessage(combo.Handle,513,Program.Tag,arrow);
                    SendMessage(combo.Handle,514,Z,arrow);
                    Application.DoEvents();Result("list",combo.DroppedDown);
                    combo.DroppedDown=false;
                    using(var other=new Form{Bounds=new Rectangle(old.X+8,old.Y+8,260,152),StartPosition=FormStartPosition.Manual,ShowInTaskbar=false}){
                        button.Focus();
                        SendMessage(button.Handle,513,Program.Tag,Pack(new Point(30,25)));
                        Result("held",GetCapture()==button.Handle);
                        other.Show();other.Activate();Application.DoEvents();
                        Result("switch",Native.GetForegroundWindow()==other.Handle && !button.Focused);
                        Result("autoRelease",GetCapture()==Z);
                        SendMessage(button.Handle,31,Z,Z);
                        SendMessage(button.Handle,514,Z,Pack(new Point(30,25)));
                        Result("cancel",GetCapture()==Z);
                        Result("overlap",Native.GetAncestor(WindowFromPoint(button.PointToScreen(new Point(30,25))),2)==other.Handle);
                        other.Close();
                    }
                    Activate();edit.Focus();Application.DoEvents();
                    Result("return",edit.Focused && Native.GetForegroundWindow()==Handle);
                    using(var dialog=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.CenterParent})
                    using(var timer=new Timer{Interval=100}){
                        timer.Tick+=delegate{
                            timer.Stop();
                            Result("modal",dialog.Visible && !IsWindowEnabled(Handle) && Native.GetForegroundWindow()==dialog.Handle);
                            dialog.Close();
                        };
                        timer.Start();dialog.ShowDialog(this);
                        Result("afterDialog",IsWindowEnabled(Handle) && Native.GetForegroundWindow()==Handle);
                    }
                    WindowState=FormWindowState.Minimized;Application.DoEvents();Result("min",IsIconic(Handle));
                    WindowState=FormWindowState.Normal;Application.DoEvents();
                    Result("restore",!IsIconic(Handle)&&Bounds==old);
                }
            }catch(Exception e){File.WriteAllText("failed",e.GetType().Name);}
            finally{
                if(GetCapture()!=Z)ReleaseCapture();
                WindowState=FormWindowState.Normal;Bounds=old;
                File.WriteAllText("finished","");
            }
        }
    }
}
