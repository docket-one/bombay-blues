using System;
using BombayBlues.Experiences;

static class ModelTests
{
    static void Require(bool pass, string issue) { if (!pass) throw new Exception(issue); }
    public static int Main()
    {
        Require(DioramaBoard.MaskFor(0) == 0b000001011, "corner toggles only 0, 1 and 3");
        Require(DioramaBoard.MaskFor(4) == 0b010111010, "center toggles itself and four neighbors");
        var hints = new[] { new[] { 0,4 }, new[] { 2,6,4 }, new[] { 0,2,7,8 } };
        for(int n=0;n<hints.Length;n++) {
            var board = new DioramaBoard(n);
            Require(!board.Solved && board.Moves==0, "board starts unsolved");
            int initial=board.Lights;
            Require(!board.Press(-1) && !board.Press(9) && board.Lights==initial && board.Moves==0, "invalid press changes nothing");
            foreach(int tile in hints[n]) Require(board.Press(tile), "known move accepted");
            Require(board.Solved && board.Moves==hints[n].Length, "known answer solves each level");
            Require(!board.Press(0) && board.Solved, "solved board frozen until restart");
            board.Reset();
            Require(!board.Solved && board.Moves==0 && board.Lights==initial, "reset restores exact original");
        }
        var generated=new System.Collections.Generic.HashSet<int>();
        for(int i=3;i<50;i++) {
            var extra=new DioramaBoard(i);
            Require(!extra.Solved && extra.Lights==new DioramaBoard(i).Lights,"After Hours seeds reproducible and unsolved");
            int mask=extra.Lights;
            extra.Press(0);
            extra.Reset();
            Require(extra.Lights==mask,"After Hours reset is stable");
            generated.Add(mask);
        }
        Require(generated.Count>=10,"After Hours effort uses multiple distinct boards");
        var gate=new DioramaDwell();
        Require(!gate.Step(0,3f), "the entrance gaze cannot move a tile");
        Require(new DioramaDwell().AcceptDirect(0), "an intentional click is available at entry");
        gate.Step(-1,0);
        Require(!gate.Step(0,0.5f) && gate.Step(0,0.5f), "same gaze fires after dwell");
        Require(!gate.AcceptDirect(0), "a direct input cannot undo the just-fired dwell");
        Require(!gate.Step(0,3f) && !gate.Step(1,0.5f), "held gaze does not repeat and target transition resets");
        Require(gate.AcceptDirect(1), "direct click on a different control remains usable");
        Require(!gate.Step(1,3f), "direct click suppresses automatic double click");
        gate.Step(-1,0f);
        Require(!gate.Step(1,0f) && gate.Step(1,1f), "looking away rearms the dwell");
        Console.WriteLine("PASS: 3 puzzle layouts, boundary/reset/solved guards and dwell rearm");
        return 0;
    }
}
