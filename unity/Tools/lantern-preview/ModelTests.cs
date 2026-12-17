using System;
using System.Collections.Generic;
using BombayBlues.Experiences;

static class ModelTests
{
    static int tests;
    static void Check(bool p,string message) { tests++; if(!p) throw new Exception(message); }
    static void Walk(LanternShift m,int goal)
    {
        var q=new Queue<int>(); var prev=new int[LanternShift.Rooms]; Array.Fill(prev,-1);
        prev[m.Room]=m.Room; q.Enqueue(m.Room);
        while(q.Count>0)
        {
            int n=q.Dequeue();
            foreach(int a in LanternShift.Neighbors(n))
                if(prev[a]<0 && (a!=LanternShift.Exit || m.Stage==LanternShift.Objective.Escape))
                { prev[a]=n; q.Enqueue(a); }
        }
        Check(prev[goal]>=0,"authored target is reachable without crossing the locked exit");
        var route=new Stack<int>();
        for(int n=goal;n!=m.Room;n=prev[n]) route.Push(n);
        while(route.Count>0) Check(m.Enter(route.Pop()),"valid authored crossing");
    }
    static int Main()
    {
        var seen=new HashSet<int>();
        for(int layout=0;layout<LanternShift.Shifts;layout++)
        {
            var m=new LanternShift(layout);
            int mask=LanternShift.FuseMaskFor(layout);
            Check(seen.Add(mask),"unique arrangement per shift");
            Check(!m.Enter(LanternShift.Exit)&&!m.Use(),"non-neighbor exit and empty entry cannot advance");
            for(int n=0;n<LanternShift.Rooms;n++)
                foreach(int j in LanternShift.Neighbors(n))
                    Check(Array.IndexOf(LanternShift.Neighbors(j),n)>=0,"reciprocal doorway");
            int found=0;
            for(int n=0;n<LanternShift.Rooms;n++) if((mask&(1<<n))!=0)
            {
                Walk(m,n);
                Check(m.LocateFuse&&m.Use(),"lit fuse can be collected");
                found++;
                Check(m.Fuses==found&&m.Runner>=0&&!m.Use(),"first fuse wakes creature; no duplicate collection");
            }
            Check(found==3&&m.Stage==LanternShift.Objective.Pump,"exactly three fuses unlock pump objective");
            Walk(m,LanternShift.Pump);
            Check(m.Use()&&m.Stage==LanternShift.Objective.Priming&&!m.Enter(LanternShift.Exit),"gate locked while pump primes");
            m.Tick(2.3f);
            Check(m.Stage==LanternShift.Objective.Priming,"hold window cannot be skipped");
            m.Tick(.2f);
            Check(m.Stage==LanternShift.Objective.Escape,"pump opens exit after prime interval");
            Walk(m,LanternShift.Exit);
            Check(m.Stage==LanternShift.Objective.Escaped&&!m.Enter(LanternShift.Pump),"explicit escape and terminal input ignored");
        }
        var a=new LanternShift(0);
        int first=0; while((LanternShift.FuseMaskFor(0)&(1<<first))==0)first++;
        Walk(a,first);
        a.ToggleTorch();
        Check(!a.LocateFuse&&!a.Use(),"dark fuse cannot be collected");
        a.ToggleTorch(); a.Use();
        Walk(a,5);
        Check(a.ToggleHide()&&a.Hidden&&!a.Torch&&!a.Enter(4),"hiding extinguishes beam and blocks movement");
        a.Tick(75f);
        Check(a.Stage!=LanternShift.Objective.Caught,"hidden player survives repeated threat steps");
        Check(a.ToggleHide()&&!a.Hidden&&a.Torch,"emerge restores previous torch state");
        a.Tick(240f);
        Check(a.Stage==LanternShift.Objective.Caught,"exposed stationary player can be caught");
        Console.WriteLine($"PASS: {tests} Lantern assertions, {LanternShift.Shifts} complete distinct routes + fail/hide/retry prerequisites");
        return 0;
    }
}
