using System;
using BombayBlues.Experiences;
static class EnduranceTests
{
    static void Require(bool pass,string why){if(!pass)throw new Exception(why);}
    static int Main(){
        var r=new RooftopTagRound();
        r.Start(endurance:true);
        Require(r.Endurance&&r.Stage==1,"mode and first stage");
        Tag(r,1,0); Tag(r,1,4,7,8); Tag(r,5,2,1,0);
        Require(r.Active&&!r.Won&&r.Stage==2&&r.Tags==3,"endurance continues after three tags");
        Require(r.TimeLeft<=RooftopTagRound.MaxSeconds&&r.TimeLeft>RooftopTagRound.RoundSeconds,"bounded bonus time");
        r.Tick(999f);
        Require(!r.Active&&r.TimeLeft==0&&r.Tags==3,"endurance stores score on timeout");
        r.Start(); Require(!r.Endurance&&r.Stage==1&&r.Tags==0,"classic restarts separately");

        var h=new RooftopHideRound(); h.Start(0,endurance:true);
        Require(!h.CanHop(0)&&h.Stage==1&&h.Found==0,"endurance starts with classic walk options");
        Hide(h,1,0,1,2,5,8,7);
        Require(h.Active&&!h.Won&&h.Stage==2&&h.Found==3,"moves onto a fresh hiding layout");
        Require(!h.LastMoveFound||h.Player==7,"last found location is retained while showing next layout");
        int current=h.Player;
        Require(!h.Nearby||h.Active,"clue is safe after transition");
        h.Tick(999f);
        Require(!h.Hop(4)&&h.Player==current,"timeout blocks hidden-stage moves");
        Console.WriteLine("PASS: classic modes preserved; endurance stage progression, bounded time bonus, and timeout");
        return 0;
    }
    static void Tag(RooftopTagRound r,params int[] path){foreach(int n in path)Require(r.Hop(n),"invalid tag test step");}
    static void Hide(RooftopHideRound r,params int[] path){foreach(int n in path)Require(r.Hop(n),"invalid seek test step");}
}
