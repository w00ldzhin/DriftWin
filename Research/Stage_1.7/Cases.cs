using System;
using System.Drawing;
static class Cases {
    static int n;
    static void Test(bool yes){if(!yes)throw new Exception("case "+n);n++;}
    static void Main(){
        var t=new Timeline();
        var f=new SceneSnapshot(1,1,1,20,2,-8,0.5);
        var p=f.Project(0,67,64);
        Test(f.At(p)==0&&f.At(new Point(-5,0))==-1);
        Test(f.Client(0,p).X==68);
        Test(f.At(f.Project(1,5,2))==1);
        t.Begin(10);Test(t.Find(9,19)==null);
        t.Publish(f);
        Test(t.Find(20,24)==f);
        t.Begin(25);
        Test(t.Find(23,25)==null&&t.Find(22,24)==f);
        var next=new SceneSnapshot(2,1,2,29,12,-5,1.25);
        t.Publish(next);
        Test(t.Find(20,30)==null&&t.Find(30,33)==next);
        Test(!next.SameTarget(f,1)&&next.SameTarget(f,0));
        Test(t.Find(30,29)==null);
        var lockOn=new CaptureState();
        Test(!lockOn.Move(f));
        lockOn.Down(f,1);
        Test(lockOn.Move(f)&&!lockOn.Move(next));
        Test(!lockOn.Move(f));
        lockOn.Down(f,0);Test(lockOn.Move(next));
        lockOn.Cancel();Test(!lockOn.Move(next));
        foreach(double z in new[]{0.25,.5,.75,1,1.15,1.5,2}){
            var s=new SceneSnapshot(7,1,1,1,0,0,z);
            var a=s.Project(0,25,64);
            Test(s.Place(0,a)+new Size(s.Client(0,a))==a);
        }
        Console.WriteLine(n+" snapshot and capture checks passed");
    }
}
