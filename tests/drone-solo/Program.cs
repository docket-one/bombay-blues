using System;
using BombayBlues.Experiences;
static class DroneSoloTests
{
    static void Check(bool good,string reason){if(!good)throw new Exception(reason);}
    public static void Main()
    {
        Check(DroneSoloRace.Axis(float.NaN)==0 && DroneSoloRace.Axis(.04f)==0,"neutral dead zone");
        Check(DroneSoloRace.Axis(.5f)==1 && DroneSoloRace.Axis(-.5f)==-1,"signed limits");
        float[] times=new float[3];
        for(int c=0;c<3;c++)
        {
            var r=new DroneSoloRace(c);
            Check(r.Gates.Length==5,"five gates");
            r.Step(float.NaN,1,.01f);r.Step(0,1,.101f);Check(r.Seconds==0,"invalid step ignored");
            for(int i=0;i<50;i++)r.Step(1,0,.01f);
            Check(r.Passed==0,"off-course or later gate cannot count");
            for(int i=0;i<7200&&!r.Finished;i++){var a=r.Assist();r.Step(a.X,a.Z,1f/60);}
            Check(r.Finished && r.Passed==10,"complete two ordered laps");
            var s=r.Seconds;r.Step(1,1,.01f);Check(r.Seconds==s,"finish must be terminal");
            Check(s>2&&s<120,"plausible time");times[c]=s;
            Console.WriteLine("Circuit "+(c+1)+": ten ordered gates in "+s.ToString("0.00")+"s");
        }
        Check(times[0]!=times[1]&&times[1]!=times[2],"distinct routes");
        var edge=new DroneSoloRace(0);
        for(int i=0;i<1000;i++)edge.Step(1,0,.01f);
        Check(edge.Position.X==3.2f&&edge.Passed==0,"deck bounds hold");
        Console.WriteLine("All deterministic flight rule checks passed.");
    }
}
