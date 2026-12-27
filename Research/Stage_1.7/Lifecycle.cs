using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
static partial class Program {
    const int Removed=unchecked((int)0x887A0005);
    static Display Rebuild(Surface host,Partner[] apps,Display old,int status){
        if(status!=Removed)Marshal.ThrowExceptionForHR(status);
        old.Dispose();
        Check(apps[0].Alive()&&apps[1].Alive());
        return new Display(host,apps,'D');
    }
    static void Lifecycle(Surface host,Partner[] apps){
        Partner replacement=null;
        using(var log=new StreamWriter("life.csv"){AutoFlush=true})
        using(var probe=new Probe(host))
        using(var route=new Route()){
            log.WriteLine("id,epoch,operation,ok,hit,want,color,elapsed");
            var timeline=new Timeline();
            PrepareBand(host,apps);
            Display graph=null;
            try{
                graph=new Display(host,apps,'D');
                int generation=1;
                for(int id=1;id<=6;id++){
                    Check(Running());WaitForRelease();
                    long start=Now();timeline.Begin(start);
                    bool ok=true;
                    string op="create";
                    if(id==2){
                        op="modal";ok=apps[0].Cmd(6,0)==One;
                    }
                    if(id==3){
                        op="resize";
                        graph.Dispose();graph=null;
                        apps[1].Cmd(7,392);
                        ok=Native.Rect(apps[1].H).Width==392;
                        apps[1].Cmd(7,360);
                        ok&=Native.Rect(apps[1].H).Width==360;
                        graph=new Display(host,apps,'D');
                    }
                    if(id==4){
                        // Test the removal recovery branch without resetting hardware.
                        op="removedSignal";graph=Rebuild(host,apps,graph,Removed);
                    }
                    if(id==5)op="closeHeld";
                    if(id==6){
                        op="reopen";
                        var old=apps[1];
                        while(!File.Exists("readyc")){Check(Running()&&Us(start)<5000000);System.Threading.Thread.Sleep(10);}
                        replacement=new Partner("c");
                        ok=!old.Alive()&&replacement.Alive()&&replacement.Proc.Id!=old.Proc.Id;
                        apps[1]=replacement;generation++;
                        graph=new Display(host,apps,'D');
                    }
                    var s=Pose(id,0,generation);int slot=id%2;
                    var pt=s.Project(slot,25,64);var at=host.PointToScreen(pt);
                    Mask(host,pt);var app=apps[slot];
                    app.Move(host.PointToScreen(s.Place(slot,pt)),host.Handle);
                    apps[0].Cmd(0,id);apps[1].Cmd(0,15-id);
                    long t=Now();int color=0,want=Token(id)+256*Token(15-id);
                    while(Us(t)<155000&&Running()){
                        Application.DoEvents();
                        graph.Fetch(0,s.Rect(0));graph.Fetch(1,s.Rect(1));graph.Submit();
                        long stamp;int n=probe.Read(Marks(s),out stamp);
                        if(n!=0)color=n;
                    }
                    var frozen=Pose(id,Now(),generation);timeline.Publish(frozen);
                    int hit=Yes(WindowFromPoint(at)==app.Edit);
                    if(id==5){
                        ok&=route.Grab(app,timeline,frozen,slot);
                        File.WriteAllText("restart","");
                        app.Cmd(8,0);
                        ok&=app.Proc.WaitForExit(1700)&&!app.Alive();
                        graph.Dispose();graph=null;
                    }else{
                        route.Exercise(app,timeline,frozen,slot,pt,at,false);
                        ok&=route.Held==1&&route.Free==1&&route.Selected==1&&route.Delivered==route.Sent;
                    }
                    log.WriteLine(String.Join(",",id,generation,op,Yes(ok),hit,want,color,Us(start)));
                }
            }finally{
                if(graph!=null)graph.Dispose();
                if(replacement!=null)replacement.Dispose();
            }
        }
    }
}
