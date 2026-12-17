using System;
using BombayBlues.Experiences;

static class RoundTests
{
    static void Require(bool pass, string why) { if (!pass) throw new Exception(why); }
    public static int Main()
    {
        var r = new RooftopTagRound();
        Require(!r.Active && !r.Hop(7), "Lobby must not start or move by itself");
        r.Start();
        Require(r.Active && r.Player==4 && r.Bot==0 && r.Tags==0, "start state");
        Require(!r.Hop(0) && !r.Hop(8) && !r.Hop(-1) && r.Player==4, "reject diagonal/off-map hops");
        Require(r.Hop(1) && r.Hop(0) && r.Tags==1 && r.Bot==8, "reachable tag, immediate safe respawn");
        Require(r.Hop(1) && r.Hop(4) && r.Hop(7) && r.Hop(8) && r.Tags==2, "a second distinct catch");
        Require(r.Hop(5) && r.Hop(2) && r.Hop(1) && r.Hop(0) && r.Won && !r.Active, "third catch wins and freezes movement");
        Require(!r.Hop(1), "no movement after win");

        r.Start(); r.Tick(float.NaN); r.Tick(-3);
        Require(r.TimeLeft==RooftopTagRound.RoundSeconds, "invalid time has no effect");
        r.Tick(1.5f);
        Require(RooftopTagRound.AreNeighbors(0,r.Bot) && r.Bot!=r.Player, "bot moves one legal edge");
        r.Tick(RooftopTagRound.RoundSeconds);
        Require(!r.Active && !r.Won && r.TimeLeft==0 && !r.Hop(3), "timeout stops the round");
        r.Start();
        Require(r.Active && r.Tags==0 && !r.Won && r.TimeLeft==RooftopTagRound.RoundSeconds, "clean restart");
        Require(RooftopTagRound.Step(2,1,0)==-1 && RooftopTagRound.Step(2,-1,0)==1 &&
            RooftopTagRound.Step(2,0,1)==5 && RooftopTagRound.Step(2,1,1)==-1, "input grid has no wrap or diagonals");
        Console.WriteLine("PASS: one local tag round; legal hops, runner steps, catches, reset and timeout");
        return 0;
    }
}
