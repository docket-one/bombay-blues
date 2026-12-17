using System;

namespace BombayBlues.Experiences
{
    public sealed class LanternShift
    {
        public enum Objective { Fuses, Pump, Priming, Escape, Escaped, Caught }
        public const int Rooms=12, Pump=7, Exit=11, Shifts=3;
        public const float PrimeSeconds=2.4f, FuseSeconds=.35f;
        static readonly int[][] Links = {
            new[] {1,4},new[] {0,2,5},new[] {1,3,6},new[] {2,7},
            new[] {0,5,8},new[] {1,4,6,9},new[] {2,5,7,10},new[] {3,6,11},
            new[] {4,9},new[] {5,8,10},new[] {6,9},new[] {7}
        };
        static readonly int[] Layouts = {(1<<1)|(1<<3)|(1<<8), (1<<4)|(1<<6)|(1<<10), (1<<2)|(1<<8)|(1<<10)};
        static readonly int[] Spawn = {10,3,7};
        static readonly float[] Pace = {10f,8f,6.4f};
        static readonly string[] Names = {"Night Gate","Fuse Gallery","Switch Hall","High Cistern","Valve Walk","West Locker",
            "Low Culvert","Main Pump","Settling Tank","East Locker","Pressure Vault","Outfall"};
        int remaining, investigate=-1;
        float stepClock, caughtClock;
        bool previousTorch;

        public LanternShift(int shift)
        {
            if((uint)shift>=Shifts)throw new ArgumentOutOfRangeException(nameof(shift));
            Shift=shift;
            remaining=Layouts[shift];
        }
        public int Shift { get; }
        public int Room { get; private set; }
        public int Fuses { get; private set; }
        public int Runner { get; private set; } = -1;
        public float PrimingLeft { get; private set; }
        public bool Hidden { get; private set; }
        public bool Torch { get; private set; } = true;
        public Objective Stage { get; private set; }
        public bool Terminal => Stage==Objective.Escaped || Stage==Objective.Caught;
        public bool LocateFuse => Torch && !Hidden && Stage==Objective.Fuses && (remaining&(1<<Room))!=0;
        public bool CanHide => Room==5 || Room==9;
        public bool ThreatHere => Runner==Room && !Hidden && !Terminal;
        public bool ThreatNear => Runner>=0 && !Terminal && (Runner==Room || Adjacent(Room,Runner));
        public static int FuseMaskFor(int shift) => (uint)shift<Shifts ? Layouts[shift] : 0;
        public static string Name(int room) => (uint)room<Rooms ? Names[room] : "";
        public static int[] Neighbors(int room) => (uint)room<Rooms ? (int[])Links[room].Clone() : Array.Empty<int>();
        public static bool Adjacent(int a,int b) => (uint)a<Rooms && Array.IndexOf(Links[a],b)>=0;

        public bool CanEnter(int room) => !Terminal && !Hidden && Stage!=Objective.Priming &&
            Adjacent(Room,room) && (room!=Exit || Stage==Objective.Escape);
        public bool Enter(int room)
        {
            if(!CanEnter(room))return false;
            Room=room;
            caughtClock=0f;
            if(Room==Exit) Stage=Objective.Escaped;
            return true;
        }
        public bool Use()
        {
            if(Terminal || Hidden)return false;
            if(LocateFuse)
            {
                remaining &= ~(1<<Room);
                if(++Fuses==1)
                {
                    Runner=Spawn[Shift];
                    stepClock=Pace[Shift]*.5f;
                }
                if(Fuses==3) Stage=Objective.Pump;
                return true;
            }
            if(Stage!=Objective.Pump || Room!=Pump)return false;
            PrimingLeft=PrimeSeconds;
            Stage=Objective.Priming;
            return true;
        }
        public bool ToggleTorch()
        {
            if(Terminal||Hidden)return false;
            Torch=!Torch; return true;
        }
        public bool ToggleHide()
        {
            if(Terminal || !CanHide || Stage==Objective.Priming)return false;
            Hidden=!Hidden;
            if(Hidden) { previousTorch=Torch; Torch=false; caughtClock=0f; investigate=-1; }
            else { Torch=previousTorch; caughtClock=0f; }
            return true;
        }

        public void Tick(float elapsed)
        {
            if(!(elapsed>0f) || float.IsInfinity(elapsed) || Terminal)return;
            elapsed=Math.Min(elapsed,240f);
            while(elapsed>0f && !Terminal)
            {
                float dt=Math.Min(.25f,elapsed);
                elapsed-=dt;
                if(Stage==Objective.Priming)
                {
                    PrimingLeft=Math.Max(0f,PrimingLeft-dt);
                    if(PrimingLeft<=0f)
                    {
                        Stage=Objective.Escape;
                        investigate=Pump;
                        stepClock=Math.Min(stepClock,2f);
                    }
                }
                if(Runner<0)continue;
                if(ThreatHere)
                {
                    caughtClock+=dt;
                    if(caughtClock>=2.6f) {Stage=Objective.Caught; break;}
                    continue;
                }
                caughtClock=0f;
                stepClock-=dt;
                if(stepClock>0f)continue;
                stepClock=Pace[Shift];
                if(Hidden)
                {
                    foreach(int n in Links[Runner]) if(n!=Room && n!=Exit) { Runner=n; break; }
                }
                else
                {
                    int target=investigate>=0?investigate:Room;
                    // Darkness buys time but doesn't remove a creature sharing the room.
                    if(!Torch && investigate<0 && !Adjacent(Runner,Room)) stepClock+=2f;
                    Runner=PathStep(Runner,target);
                    if(Runner==investigate) investigate=-1;
                }
            }
        }

        static int PathStep(int start,int end)
        {
            if(start==end)return start;
            var seen=new bool[Rooms];
            var queue=new int[Rooms];
            var first=new int[Rooms];
            int front=0, back=0;
            seen[start]=true;queue[back++]=start;
            while(front<back)
            {
                int at=queue[front++];
                foreach(int n in Links[at])
                {
                    if(n==Exit || seen[n])continue;
                    seen[n]=true;
                    first[n]=at==start?n:first[at];
                    if(n==end)return first[n];
                    queue[back++]=n;
                }
            }
            return start;
        }
    }
}
