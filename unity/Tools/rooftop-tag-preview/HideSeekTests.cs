using System;
using BombayBlues.Experiences;

static class HideSeekTests
{
    static void Require(bool pass, string why) { if(!pass) throw new Exception(why); }
    static int Main()
    {
        var r = new RooftopHideRound();
        Require(!r.Active && !r.Hop(1), "explicit start");
        r.Start(0);
        Require(r.Player==4 && r.Found==0 && !r.Hop(0) && r.Found==0, "no diagonal or free find");
        Require(r.Hop(1) && r.Hop(0) && r.Found==1 && r.LastMoveFound, "first authored hiding spot found");
        Require(r.Hop(1) && !r.LastMoveFound && r.Hop(0) && r.Found==1, "no duplicate finds");
        Require(r.Hop(1) && r.Hop(2) && r.Found==2, "second spot");
        Require(r.Hop(5) && r.Hop(8) && r.Hop(7) && r.Found==3 && r.Won && !r.Active, "third spot wins");
        r.Start(1);
        Require(r.Active && r.Found==0 && !r.LastMoveFound && r.Player==4, "layout change resets result");
        r.Tick(60f);
        Require(!r.Active && !r.Won && !r.Hop(3), "timeout blocks action");
        Console.WriteLine("PASS: hide and seek; unique finds, layout change and timeout");
        return 0;
    }
}
