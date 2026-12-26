using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
static partial class Program {
    [DllImport("user32")]static extern IntPtr SetCapture(IntPtr h);
    const int FaultCall=0x8460;
    sealed partial class Target{
        IntPtr saved;
        bool armed;
        int captures;
        public IntPtr FaultAction(int code){
            if(!armed){armed=true;saved=GetFocus();}
            switch(code){
                case 0:return One;
                case 1:
                    System.Threading.Thread.Sleep(170);
                    return One;
                case 2:
                    using(var temp=new TextBox()){
                        using(var next=new Button()){
                        Controls.Add(temp);
                        Controls.Add(next);
                        SetFocus(temp.Handle);bool entered=GetFocus()==temp.Handle;
                        SetFocus(next.Handle);bool changed=GetFocus()==next.Handle;
                        Controls.Remove(temp);Controls.Remove(next);
                        if(!entered||!changed)return Z;
                        }
                    }
                    return One;
                case 3:
                    Check(GetCapture()==Z && Control.MouseButtons==MouseButtons.None);
                    SetCapture(Handle);Check(GetCapture()==Handle);captures++;
                    File.WriteAllText("held","");return One;
                case 4:Hide();return One;
                case 5:BeginInvoke(new Action(Close));return One;
            }
            throw new InvalidOperationException();
        }
        public void Recover(){
            if(!armed)return;
            if(!Visible)Show();
            if(GetCapture()!=Z)ReleaseCapture();
            SetFocus(saved);
            File.WriteAllText("state",String.Join(",",Visible?1:0,GetFocus()==saved?1:0,GetCapture()==Z?1:0,captures));
            armed=false;
        }
    }
    static void Fault(string mode){
        var home=Native.Rect(source);
        Check(Ask(FaultCall,Z,Z)==One);
        Place(new Point(home.Left+87,home.Top+62));
        if(mode=="close"){
            Check(Ask(FaultCall,(IntPtr)5,Z)==One&&owner.WaitForExit(1700)&&!Valid());
            return;
        }
        using(var view=new Surface()){
            view.Bounds=new Rectangle(home.Left+540,home.Top+95,430,315);view.Show();Application.DoEvents();
            var h=Register(view,source);
            try{
                Draw(h,new Rectangle(12,12,180,98),"default");Check(DwmFlush()==0);
                if(mode=="benchRpc"){
                    IntPtr r;
                    long t=Now();
                    Check(Valid());
                    var late=SendMessageTimeout(source,FaultCall,One,Z,2,25,out r)==Z;
                    long us=Us(t);
                    System.Threading.Thread.Sleep(220);
                    Check(late&&Ask(FaultCall,Z,Z)==One);
                    File.WriteAllText("rpc",us.ToString());
                }
                if(mode=="benchLoss"){
                    Check(Ask(FaultCall,(IntPtr)2,Z)==One);
                    Drop(ref h);
                    view.Close();
                    using(var other=new Surface{Bounds=view.Bounds}){
                        other.Show();Application.DoEvents();
                        h=Register(other,source);Draw(h,other.ClientRectangle,"default");
                        Check(DwmFlush()==0);Drop(ref h);
                    }
                    Check(Ask(FaultCall,(IntPtr)4,Z)==One&&!Native.IsWindowVisible(source));
                    return;
                }
                if(mode=="captureKill")Check(Ask(FaultCall,(IntPtr)3,Z)==One&&Gui(source).capture==source);
                File.WriteAllText("moved","");
                if(mode=="hang"||mode=="captureKill"||mode=="kill")System.Threading.Thread.Sleep(9000);
            }finally{Drop(ref h);}
        }
    }
}
