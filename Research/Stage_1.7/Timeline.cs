using System;
using System.Drawing;
using System.Collections.Generic;

// Physical pixels relative to the workspace. No USER or mutable camera reads.
sealed class SceneSnapshot {
    public readonly int Id,GenA,GenB;
    public readonly long Ready;
    public readonly double X,Y,Zoom;
    public SceneSnapshot(int id,int genA,int genB,long ready,double x,double y,double z){
        if(!(z>=.25&&z<=2))throw new ArgumentOutOfRangeException("z");
        Id=id;GenA=genA;GenB=genB;Ready=ready;X=x;Y=y;Zoom=z;
    }
    public Rectangle Rect(int slot){
        int w=(int)Math.Round(360*Zoom);
        return new Rectangle((int)Math.Round(440+X+(376*slot-368)*Zoom),
            (int)Math.Round(303+Y-98*Zoom),w,(w*196+180)/360);
    }
    public Point Project(int slot,int x,int y){
        var r=Rect(slot);
        return new Point(r.Left+(x*r.Width+180)/360,r.Top+(y*r.Width+180)/360);
    }
    public int At(Point p){return Rect(1).Contains(p)?1:Rect(0).Contains(p)?0:-1;}
    public Point Client(int slot,Point p){
        var r=Rect(slot);
        return new Point((int)Math.Floor((p.X-r.Left)*360.0/r.Width),(int)Math.Floor((p.Y-r.Top)*360.0/r.Width));
    }
    public Point Place(int slot,Point p){return p-new Size(Client(slot,p));}
    public bool SameTarget(SceneSnapshot other,int slot){
        return other!=null&&(slot==0?GenA==other.GenA:GenB==other.GenB);
    }
}
sealed class Timeline {
    readonly List<SceneSnapshot> frames=new List<SceneSnapshot>();
    readonly List<long> changes=new List<long>();
    public void Begin(long q){
        if(changes.Count!=frames.Count||(frames.Count>0&&frames[frames.Count-1].Ready>=q))throw new InvalidOperationException();
        changes.Add(q);
    }
    public void Publish(SceneSnapshot s){
        if(changes.Count!=frames.Count+1||s.Ready<changes[frames.Count])throw new InvalidOperationException();
        frames.Add(s);
    }
    // Never fall forward to the latest camera during a transition.
    public SceneSnapshot Find(long lo,long hi){
        if(lo>hi)return null;
        for(int i=frames.Count-1;i>=0;i--){
            if(frames[i].Ready<=lo)return i+1==changes.Count||hi<changes[i+1]?frames[i]:null;
        }
        return null;
    }
}
sealed class CaptureState {
    SceneSnapshot owner;
    public int Slot{get;private set;}
    public void Down(SceneSnapshot s,int slot){owner=s;Slot=slot;}
    public bool Move(SceneSnapshot s){
        if(owner==null||s==null||!s.SameTarget(owner,Slot)){Cancel();return false;}
        return true;
    }
    public void Cancel(){owner=null;Slot=-1;}
}
sealed class Navigation {
    public double X,Y,Zoom=.85;
    double cx,cy,last;
    public void Reset(){last=0;}
    public void Sample(Point a,Point b){
        double dx=a.X-b.X,dy=a.Y-b.Y,d=Math.Sqrt(dx*dx+dy*dy);
        double x=(a.X+b.X)/2.0,y=(a.Y+b.Y)/2.0;
        if(last>0&&d>0){
            X+=(x-cx)*.10;Y+=(y-cy)*.10;
            Zoom=Math.Max(.25,Math.Min(2,Zoom*d/last));
        }
        cx=x;cy=y;last=d;
    }
}
