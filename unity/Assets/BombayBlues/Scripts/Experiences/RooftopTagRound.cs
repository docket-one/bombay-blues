using System;

namespace BombayBlues.Experiences
{
    // Pure deterministic local rules; no Unity, clocks, network or position interpolation.
    public sealed class RooftopTagRound
    {
        public const int Cells = 9, Goal = 3;
        public const float RoundSeconds = 60f, MaxSeconds = 78f;
        internal const float EnduranceBonus = 8f;
        const float BotInterval = 1.45f;
        static readonly int[,] Directions = { {0,1}, {1,0}, {0,-1}, {-1,0} };
        float botClock;
        public int Player { get; private set; } = 4;
        public int Bot { get; private set; }
        public int Tags { get; private set; }
        public float TimeLeft { get; private set; } = RoundSeconds;
        public bool Active { get; private set; }
        public bool Endurance { get; private set; }
        public int Stage => Endurance ? Tags / Goal + 1 : 1;
        public bool Won => !Endurance && Tags == Goal;

        public void Start(bool endurance = false)
        {
            Endurance = endurance;
            Player = 4;
            Bot = 0;
            Tags = 0;
            TimeLeft = RoundSeconds;
            botClock = 0f;
            Active = true;
        }

        public static int Step(int cell, int x, int z)
        {
            if ((uint)cell >= Cells || x < -1 || x > 1 || z < -1 || z > 1 || (x == 0) == (z == 0)) return -1;
            x += cell % 3;
            z += cell / 3;
            return (uint)x < 3 && (uint)z < 3 ? x + 3 * z : -1;
        }

        static int Distance(int a, int b) => Math.Abs(a % 3 - b % 3) + Math.Abs(a / 3 - b / 3);
        public static bool AreNeighbors(int a, int b) => (uint)a < Cells && (uint)b < Cells && Distance(a, b) == 1;
        public bool CanHop(int cell) => Active && AreNeighbors(Player, cell);

        public bool Hop(int cell)
        {
            if (!CanHop(cell)) return false;
            Player = cell;
            if (Player == Bot)
            {
                Tags++;
                if (Endurance) TimeLeft = Math.Min(MaxSeconds, TimeLeft + EnduranceBonus);
                if (Won) Active = false;
                else
                {
                    Bot = Player == 4 ? 0 : 8 - Player;
                    botClock = 0f;
                }
            }
            return true;
        }

        public void Tick(float elapsed)
        {
            if (!Active || !(elapsed > 0f)) return;
            TimeLeft = Math.Max(0f, TimeLeft - elapsed);
            if (TimeLeft <= 0f) { Active = false; return; }
            botClock += elapsed;
            float interval = Endurance ? Math.Max(.62f, BotInterval - (Stage - 1) * .13f) : BotInterval;
            while (botClock >= interval)
            {
                botClock -= interval;
                int next = -1, best = 0;
                for (int i = 0; i < 4; i++)
                {
                    int candidate = Step(Bot, Directions[i,0], Directions[i,1]);
                    if (candidate < 0 || candidate == Player) continue;
                    int distance = Distance(candidate, Player);
                    if (distance > best) { next = candidate; best = distance; }
                }
                if (next >= 0) Bot = next;
            }
        }
    }
    // A different game loop on the same paths. Looking at a roof alone cannot reveal its hiding spot.
    public sealed class RooftopHideRound
    {
        static readonly int[][] Layouts = { new[] {0,2,7}, new[] {1,3,8}, new[] {2,5,6} };
        int hidden, discovered, seed;
        public static int LayoutCount => Layouts.Length;
        public int Player { get; private set; } = 4;
        public int Found { get; private set; }
        public float TimeLeft { get; private set; } = RooftopTagRound.RoundSeconds;
        public bool Active { get; private set; }
        public bool Endurance { get; private set; }
        public int Stage => Endurance ? Found / RooftopTagRound.Goal + 1 : 1;
        public bool Won => !Endurance && Found == RooftopTagRound.Goal;
        public bool LastMoveFound { get; private set; }

        public void Start(int layout, bool endurance = false)
        {
            if ((uint)layout >= Layouts.Length) throw new ArgumentOutOfRangeException(nameof(layout));
            Endurance=endurance;
            seed=layout;
            Player=4;
            Found=0;
            hidden=0;
            foreach(int roof in Layouts[layout]) hidden |= 1 << roof;
            discovered=0;
            LastMoveFound=false;
            TimeLeft=RooftopTagRound.RoundSeconds;
            Active=true;
        }

        public bool CanHop(int cell) => Active && RooftopTagRound.AreNeighbors(Player,cell);
        public bool WasFoundAt(int cell) => (uint)cell < RooftopTagRound.Cells && (discovered & (1 << cell)) != 0;
        public bool Nearby
        {
            get
            {
                for(int i=0;i<RooftopTagRound.Cells;i++)
                    if ((hidden & (1 << i)) != 0 && RooftopTagRound.AreNeighbors(Player,i)) return true;
                return false;
            }
        }

        public bool Hop(int cell)
        {
            if (!CanHop(cell)) return false;
            Player=cell;
            int bit=1<<cell;
            LastMoveFound=(hidden & bit)!=0;
            if(LastMoveFound)
            {
                hidden &= ~bit;
                discovered |= bit;
                Found++;
                if(Endurance)
                {
                    TimeLeft=Math.Min(RooftopTagRound.MaxSeconds,TimeLeft+RooftopTagRound.EnduranceBonus);
                    if (hidden==0) FillNext();
                }
                if(Won) Active=false;
            }
            return true;
        }

        void FillNext()
        {
            // Sample without replacement, excluding the current spot so no free finds on a transition.
            var rng=new Random(unchecked((seed+1)*1009+Stage*7919));
            var remaining=new int[RooftopTagRound.Cells-1];
            int k=0;
            for(int i=0;i<RooftopTagRound.Cells;i++) if(i!=Player) remaining[k++]=i;
            discovered=0;
            for(int i=0;i<RooftopTagRound.Goal;i++)
            {
                int swap=rng.Next(i,remaining.Length);
                (remaining[i],remaining[swap])=(remaining[swap],remaining[i]);
                hidden |= 1 << remaining[i];
            }
        }

        public void Tick(float elapsed)
        {
            if(!Active||!(elapsed>0f)) return;
            TimeLeft=Math.Max(0f,TimeLeft-elapsed);
            if(TimeLeft==0f) Active=false;
        }
    }
}
