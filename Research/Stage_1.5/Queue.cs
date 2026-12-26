using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

static partial class Program {
    const int QStart=Begin+3,QStop=Begin+4,QSave=Begin+5,DropCapture=Begin+6;
    sealed partial class FixtureForm {
        sealed partial class Receiver {
            int seq,downs,moves,ups,changes;
            long queued,dispatch;
            readonly List<string> trace=new List<string>();
            bool Inspect(ref Message m){
                switch(m.Msg){
                    case QStart:
                        seq=m.WParam.ToInt32();
                        queued=m.LParam.ToInt64();dispatch=Now();
                        moves=downs=ups=changes=0;
                        // Artificial receiver latency in the second burst only.
                        if(seq>=81 && seq<=160)System.Threading.Thread.Sleep(3);
                        m.Msg=Begin;break;
                    case QStop:
                        Check(seq==m.WParam.ToInt32());
                        trace.Add(String.Join(",",seq,queued,dispatch,Now(),downs,moves,ups,changes,Mask(),control.Focused?1:0));
                        live=false;seq=0;return true;
                    case QSave:
                        File.WriteAllLines("received.csv",trace);
                        m.Result=(IntPtr)trace.Count;return true;
                    case DropCapture:
                        if(GetCapture()==Handle)ReleaseCapture();
                        return true;
                    case 513:downs++;break;
                    case 514:ups++;break;
                    case 512:if((m.WParam.ToInt64()&1)!=0)moves++;break;
                    case 533:changes++;break;
                }
                return false;
            }
        }
    }
    static void Post(int m,IntPtr w,IntPtr l){
        Check(Target()&&Native.PostMessage(child,m,w,l));
    }
    static void Queue(){
        var start=Native.Rect(source).Location;
        Place(new Point(start.X+45,start.Y+45));
        string[] groups={"burst","slowReceiver","paced","cancel","captureLoss","outBack","lastOnly"};
        File.WriteAllText("plan",String.Join(",",groups)+" 80");
        File.WriteAllText("frequency",Stopwatch.Frequency.ToString());
        File.WriteAllText("focus",Send(Begin+2,Z,Z).ToString());
        int id=0;
        var inside=Pack(new Point(80,40));var outside=Pack(new Point(-20,40));
        using(var log=new StreamWriter("posted.csv")){
            log.WriteLine("id,group,sent,moves");
            foreach(var g in groups){
                for(int i=0;i<80;i++){
                    if(i%10==0)Checkpoint();
                    var ticket=(IntPtr)(++id);
                    int count=g=="outBack"?2:1;
                    Post(QStart,ticket,(IntPtr)Now());
                    Post(513,Tag,inside);
                    if(g=="outBack")Post(512,Tag,outside);
                    Post(512,Tag,inside);
                    if(g=="cancel")Post(31,Z,Z);
                    if(g=="captureLoss")Post(DropCapture,Z,Z);
                    Post(514,Z,inside);
                    Post(QStop,ticket,Z);
                    log.WriteLine(String.Join(",",id,g,2+count,count));
                    if(g=="paced")System.Threading.Thread.Sleep(5);
                }
                log.Flush();
                long a=Now();
                // A sent message can overtake posts. Wait for the observed marker, not a SendMessage barrier.
                while(Send(QSave,Z,Z)<id){
                    Check(Us(a)<2500000);System.Threading.Thread.Sleep(30);
                }
            }
        }
    }
}
