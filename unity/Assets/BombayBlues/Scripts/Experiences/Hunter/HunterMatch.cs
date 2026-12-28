using System;
using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    public enum HunterMode { Hunt, Shapeshifter, NightShift, FreePlay }
    public enum HunterSide { Chance, Monkey, Monster }
    public enum HunterPower { Spring, Sticky, Decoy, Mimic, Smoke, StrongArm, Medic }

    // What somebody asks of their body: from hands, a controller, keys or a bot, and one day from another phone.
    public struct HunterAsk
    {
        public HunterMover.Wish Move;
        // Its power, a struggle, a whistle or a roar.
        public bool Power, Shake, Call;
    }

    // Somebody in a round. Two bodies at most: the monkey everybody starts as, and the monster it may become.
    public sealed class HunterPlayer
    {
        public int Number, Fur;
        public string Name, Kind = "Grinner";
        public bool You, Fake;
        public HunterMover Monkey, Beast;
        public bool IsBeast, Helper, Ghost, Safe, Chosen, Shaken, Busy, Counted;
        public HunterPower Power;
        public HunterBrain Brain;
        public HunterAsk Ask;
        // Seconds until its power is ready, and how long it still works.
        public float Rest, Active, Held, Wet, Marked, Sung, Faded, Lived, Hung;
        public float Points;
        public int Catches, Escapes;
        public HunterDeath Last;
        internal HunterPlayer Credit;
        internal bool WasPower, WasShake, WasCall, WasGrab, Froze;
        internal float Mouth, Still, Cut, Thumped = -1f;
        internal HunterPlayer On;
        // The Hook's rope.
        public int Rope;
        public Vector3 RopeAt, RopeWay;
        // The computer's own: where it was when it last got on, and how long ago.
        internal Vector3 Stood;
        internal float Stuck;
        internal HunterPlayer Roped;

        public HunterMover Mover => IsBeast ? Beast : Monkey;
        public HunterLife Life => Mover.Life;
        public Vector3 At => Mover.At;
        public bool Hunts => IsBeast || Helper;
        // Somebody a monster could still catch.
        public bool Prey => !Hunts && !Ghost && !Safe && !Monkey.Life.Dead;
        public bool Free => !Busy && !Mover.Life.Dead && !Ghost && !Safe;
    }

    // One round, whole: who is what, who catches whom, what every power does, and how it ends. It knows nothing of screens,
    // buttons or bots' reasons; a test can play one without a picture. The rules are in docs/references/gilla.md.
    public sealed partial class HunterMatch
    {
        public sealed class Rules
        {
            public HunterMode Mode;
            public HunterSide You;
            // Nobody plays: a film, or a test.
            public bool Alone;
            public string Kind = "Grinner";
            public HunterPower Power;
            public int Monkeys = 5, Monsters, Night = 1, Fur, Waited;
            // How clever those against you are: 0 easy, 1 as good as they get.
            public float Clever = 0.5f;
            // Everybody's, so that nobody is quicker than anybody.
            public float Speed = 1f;
        }

        public enum Phase { Gather, Turn, Hide, Play, Vote, Over }
        public enum Cue
        {
            Step, Jump, Land, Knock, Grab, Throw, Free, Swing, Strike, Whimper, Shriek, Sob, Chatter, Growl, Roar, Warn, Bellow, Pounce, Saw, Slam, Rope, Click, Shout, Leap, Smoke, Whistle,
            Fuse, Boom, Door, Break, Shutter, Splash, Heal, Piece, Show, Bell, Turn, Dead, Back, Stone, Tick, Thump,
        }

        // A round of sound that runs out through the building.
        public struct Ring { public Vector3 At; public float Far, Glass, Left; }
        public struct Cloud { public Vector3 At; public float Left; }
        internal struct Noise { public Vector3 At; public float Far, When; public HunterPlayer By; }

        public const float Hold = 1.5f, Tell = 1.2f, Between = 45f;
        const float k_Gather = 8f, k_Dark = 1f, k_Wait = 5f, k_Vote = 14f;

        public readonly Rules Rule;
        public readonly HunterPlace Place;
        public readonly List<HunterPlayer> Players = new();
        public readonly List<Cloud> Clouds = new();
        public readonly List<HunterPiece> Pieces = new();
        public Phase Now { get; private set; }
        // Seconds of this phase; and of the whole round that are left.
        public float Clock { get; private set; }
        public float Left { get; private set; }
        public float Time { get; private set; }
        // How dark the picture is, between two places.
        public float Dark { get; private set; }
        public Ring Ping;
        // Seconds to the next bellow; below Tell it can be heard coming.
        public float ToBellow { get; private set; } = Between;
        public HunterPlayer You { get; private set; }
        public HunterPlayer Shifter { get; private set; }
        // Night Shift: how many there are to find, how many are in, and how often somebody may come back.
        public int Need { get; private set; }
        public int Got { get; private set; }
        public int Comebacks { get; private set; } = 3;
        public bool Showing { get; private set; }
        public bool Open => Showing && m_Shown > 6f;
        public int Bells { get; private set; } = 2;
        // Who votes for whom; the bell is at the middle of them.
        public readonly Dictionary<HunterPlayer, HunterPlayer> Votes = new();
        public HunterPlayer VotedOut { get; private set; }
        // How it ended: whether the monkeys won, and whether you did.
        public bool MonkeysWon { get; private set; }
        public bool Won { get; private set; }

        public event Action<Cue, Vector3, float, HunterPlayer> Heard;
        // Something you ought to be told.
        public event Action<string> Said;

        readonly HunterCast m_Cast;
        readonly Transform m_Under;
        readonly System.Random m_Random;
        readonly List<HunterLife> m_Lives = new();
        readonly List<Dying> m_Dying = new();
        readonly List<(HunterPlayer by, HunterPlayer of, HunterDeath? how)> m_Doomed = new();
        readonly List<(Rigidbody thing, HunterPlayer by, float left, bool strong)> m_Flying = new();
        readonly Dictionary<Rigidbody, HunterThing> m_Things = new();
        readonly List<Rigidbody> m_Lying = new();
        internal readonly Noise[] Noises = new Noise[24];
        int m_Noise;
        float m_Shown, m_Next;

        sealed class Dying
        {
            public HunterDeaths Play;
            public HunterPlayer By, Of, Other;
            public HunterShutter Shutter;
        }

        public HunterMatch(HunterPlace place, HunterCast cast, Transform under, Rules rules, int seed)
        {
            (Place, m_Cast, m_Under, Rule, m_Random) = (place, cast, under, rules, new System.Random(seed));
            place.Tidy();
            foreach (var thing in place.Things)
            {
                m_Things[thing.Solid] = thing;
                m_Lying.Add(thing.Solid);
            }
            Left = place.Minutes * 60f;
            var night = rules.Mode == HunterMode.NightShift;
            var monsters = rules.Mode switch { HunterMode.Hunt => rules.Monsters > 0 ? rules.Monsters : rules.Monkeys > 5 ? 2 : 1, HunterMode.Shapeshifter => 1, _ => 0 };
            var all = night ? 4 : rules.Monkeys + (rules.Mode == HunterMode.Hunt ? monsters : 0);
            // In a shuffled order round the middle; you are always the first in the list.
            var furs = Shuffled(HunterCast.Furs.Length);
            var taken = Array.IndexOf(furs, rules.Fur % furs.Length);
            (furs[0], furs[taken]) = (furs[taken], furs[0]);
            for (var i = 0; i < all; i++)
            {
                var player = Join(furs[i % furs.Length], i == 0 && !rules.Alone);
                player.Power = player.You ? rules.Power : (HunterPower)m_Random.Next(7);
            }
            if (!rules.Alone)
                You = Players[0];
            switch (rules.Mode)
            {
                case HunterMode.Hunt: Choose(monsters); break;
                case HunterMode.Shapeshifter:
                    Shifter = rules.You == HunterSide.Monster && You != null ? You : rules.You == HunterSide.Monkey || You == null ? Players[1 + m_Random.Next(all - 1)] : Players[m_Random.Next(all)];
                    Shifter.Kind = "Grinner";
                    Left = 240f;
                    break;
                case HunterMode.NightShift: Night(); break;
                case HunterMode.FreePlay: Left = 0f; break;
            }
            Assemble();
            if (night)
                Enter(Phase.Hide);
            else if (rules.Mode == HunterMode.FreePlay)
                Enter(Phase.Play);
        }

        int[] Shuffled(int many)
        {
            var order = new int[many];
            for (var i = 0; i < many; i++)
                order[i] = i;
            for (var i = many - 1; i > 0; i--)
            {
                var j = m_Random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        float Any(float from, float to) => from + (to - from) * (float)m_Random.NextDouble();

        HunterPlayer Join(int fur, bool you, bool fake = false)
        {
            var player = new HunterPlayer { Number = Players.Count, Fur = fur, Name = HunterCast.Furs[fur].name, You = you, Fake = fake };
            player.Monkey = Wire(new HunterMover(m_Cast.Monkey(fur, m_Under), Place.Gather, 0f), player);
            player.Brain = new HunterBrain(this, player, m_Random.Next());
            Players.Add(player);
            return player;
        }

        HunterMover Wire(HunterMover mover, HunterPlayer player)
        {
            m_Lives.Add(new HunterLife(mover));
            mover.Top *= Rule.Speed;
            mover.Near = (_, look) => Reach(player, look);
            mover.Seeks = thing => Wanted(player, thing);
            mover.Lying = m_Lying;
            mover.Under = (_, at) => Struck(player, at);
            mover.Thrown += (_, thing) => Threw(player, thing);
            mover.Heard += (sound, at, force) => Moved(player, sound, at, force);
            return mover;
        }

        // Whoever has waited longest is likeliest; you may also simply say.
        void Choose(int many)
        {
            var order = Shuffled(Players.Count);
            var you = Rule.You == HunterSide.Monster || Rule.You == HunterSide.Chance && m_Random.NextDouble() < (float)many / Players.Count * (1f + Rule.Waited);
            foreach (var i in order)
            {
                var player = Players[i];
                if (many > 0 && (player.You ? you : true) && !(you && You != null && !You.Chosen && many == 1 && !player.You))
                    (player.Chosen, many) = (true, many - 1);
            }
            foreach (var player in Players)
                if (player.Chosen)
                    player.Kind = player.You ? Rule.Kind : HunterCast.Monsters[m_Random.Next(7)];
        }

        static readonly (string[] who, int need)[] s_Nights =
        {
            (new[] { "Bhalu" }, 3), (new[] { "Usher" }, 3), (new[] { "Chhota" }, 4), (new[] { "Screamer" }, 4), (new[] { "Bhalu", "Chhota" }, 3), (new[] { "Usher", "Usher" }, 3), (new[] { "Screamer", "Usher" }, 3), (new[] { "Bhalu", "Chhota", "Screamer", "Usher" }, 4),
            (new[] { "Chhota", "Chhota" }, 3), (new[] { "Screamer", "Bhalu" }, 3), (new[] { "Usher", "Usher", "Chhota" }, 3), (new[] { "Bhalu", "Chhota", "Screamer", "Usher", "Usher" }, 4),
        };
        // So many in each building, one after the other.
        public const int Each = 4;
        public static int Nights => s_Nights.Length;
        public static string[] Who(int night) => s_Nights[night - 1].who;

        void Night()
        {
            var (who, need) = s_Nights[Mathf.Clamp(Rule.Night, 1, Nights) - 1];
            // More of them, more second chances.
            (Need, Left, Comebacks) = (need, 600f, 1 + 2 * who.Length);
            foreach (var kind in who)
                Night(kind);
            var spots = Shuffled(Place.PieceSpots.Length);
            var i = 0;
            foreach (var thing in Place.Things)
                if (thing.Kind == HunterThing.Sort.Piece && i < need)
                {
                    thing.gameObject.SetActive(true);
                    thing.Put(thing.First = Place.PieceSpots[spots[i++]], Quaternion.identity);
                }
        }

        // One of the computer's own: a player with no monkey to go back to.
        HunterPlayer Night(string kind)
        {
            var player = new HunterPlayer { Number = Players.Count, Name = kind, Kind = kind, Chosen = true };
            player.Beast = Wire(new HunterMover(m_Cast.Monster(kind, m_Under), Place.MonsterStarts[0], 0f), player);
            player.Monkey = player.Beast;
            player.IsBeast = true;
            player.Brain = new HunterBrain(this, player, m_Random.Next());
            Players.Add(player);
            return player;
        }

        // Together, in a ring, looking at each other.
        void Assemble()
        {
            var many = 0;
            foreach (var player in Players)
                many += player.Monkey != player.Beast && !player.Ghost && !player.Fake ? 1 : 0;
            var i = 0;
            foreach (var player in Players)
            {
                if (player.Monkey == player.Beast || player.Ghost || player.Fake || player.IsBeast)
                    continue;
                var turn = 360f * i++ / many + 180f;
                player.Monkey.Put(HunterPlace.Floor(Place.Gather + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * Mathf.Max(1.6f, 0.42f * many)), turn + 180f);
            }
        }

        void Enter(Phase phase)
        {
            (Now, Clock, m_Next) = (phase, 0f, 0f);
            switch (phase)
            {
                case Phase.Turn:
                    foreach (var player in Players)
                        if (player.Chosen && !player.IsBeast)
                            Grow(player);
                    Heard?.Invoke(Cue.Turn, Place.Gather, 1f, null);
                    break;
                case Phase.Hide:
                    int monkeys = m_Random.Next(Place.MonkeyStarts.Length), monsters = 0;
                    var far = Far(Place.MonkeyStarts[monkeys]);
                    var many = 0;
                    foreach (var player in Players)
                    {
                        if (player.IsBeast)
                            player.Beast.Put(HunterPlace.Floor(far + Quaternion.Euler(0f, 137f * monsters, 0f) * Vector3.forward * (1.6f * monsters++)), Toward(far, Place.Gather));
                        else
                            player.Monkey.Put(HunterPlace.Floor(Place.MonkeyStarts[monkeys] + Quaternion.Euler(0f, 137f * many, 0f) * Vector3.forward * (0.75f * Mathf.Sqrt(many++))), Toward(Place.MonkeyStarts[monkeys], Place.Gather));
                        player.Brain.Forget();
                    }
                    break;
                case Phase.Play:
                    ToBellow = Between;
                    break;
            }
        }

        static float Toward(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        // The monsters' start that is furthest from a place.
        Vector3 Far(Vector3 from)
        {
            var best = Place.MonsterStarts[0];
            foreach (var one in Place.MonsterStarts)
                if ((one - from).sqrMagnitude > (best - from).sqrMagnitude)
                    best = one;
            return best;
        }

        // ---- Who is what ----

        // The monster somebody becomes, ready where it is asked for.
        HunterMover Rise(HunterPlayer player, Vector3 floor, float yaw)
        {
            floor = HunterPlace.Room(floor);
            if (player.Beast == null || player.Beast.Body.name != player.Kind)
            {
                Drop(player.Beast);
                player.Beast = Wire(new HunterMover(m_Cast.Monster(player.Kind, m_Under), floor, yaw), player);
            }
            player.Beast.Body.gameObject.SetActive(true);
            player.Beast.Put(floor, yaw);
            (player.IsBeast, player.Helper, player.Rest, player.Active) = (true, false, 3f, 0f);
            player.Beast.Body.Own = player.Monkey.Body.Own;
            player.Monkey.Body.Own = false;
            return player.Beast;
        }

        void Drop(HunterMover mover)
        {
            if (mover == null)
                return;
            m_Lives.Remove(mover.Life);
            Kill(mover.Body.gameObject);
        }

        static void Kill(GameObject what)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(what);
            else
                UnityEngine.Object.DestroyImmediate(what);
        }

        // Where it stands, for all to see.
        void Grow(HunterPlayer player)
        {
            player.Busy = true;
            m_Dying.Add(new Dying { Of = player, Play = HunterDeaths.Turned(player.Monkey, (at, yaw) => Rise(player, at, yaw), m_Random.Next()) });
        }

        // A monkey again, with a puff.
        void Shrink(HunterPlayer player)
        {
            var (floor, yaw) = (player.Beast.At + Vector3.down * player.Beast.Body.Stand, player.Beast.Yaw);
            player.Beast.LetGo(true);
            HunterBlood.Now?.Blast(player.Beast.At, 1f);
            player.IsBeast = false;
            player.Beast.Body.gameObject.SetActive(false);
            Bring(player, floor, yaw, false);
            Heard?.Invoke(Cue.Smoke, player.At, 0.8f, player);
        }

        // Whole again: as itself, or as a small helper in soot.
        void Bring(HunterPlayer player, Vector3 floor, float yaw, bool helper)
        {
            player.Monkey.Body.gameObject.SetActive(true);
            player.Monkey.Life.Return(HunterPlace.Room(floor), yaw);
            player.Monkey.Body.Grow(1f);
            player.Monkey.Life.Hunts = player.Helper = helper;
            if (helper)
                HunterCast.Sooty(player.Monkey.Body);
            else
                HunterCast.Plain(player.Monkey.Body, player.Fur);
            (player.Counted, player.Held, player.Wet, player.Marked, player.Rest, player.Active, player.On) = (false, 0f, 0f, 0f, helper ? 2f : 0f, 0f, null);
            player.Brain.Forget();
        }

        // Out of it, but not away: it may go anywhere, and nobody sees it but itself.
        void Haunt(HunterPlayer player)
        {
            Bring(player, HunterPlace.Floor(player.Monkey.At), player.Monkey.Yaw, false);
            player.Ghost = player.Monkey.Life.Unseen = true;
            player.Monkey.Body.Fade = 0.72f;
            player.Monkey.Body.gameObject.SetActive(player.You);
            if (player.You)
                Said?.Invoke("You are a ghost now. Look round");
        }

        // Free play: anything, at any time. Null for a monkey.
        public void Become(HunterPlayer player, string kind)
        {
            if (player.Busy)
                return;
            var (floor, yaw) = (HunterPlace.Floor(player.At), player.Mover.Yaw);
            if (kind == null)
            {
                if (player.IsBeast)
                    Shrink(player);
                return;
            }
            player.Kind = kind;
            player.Monkey.LetGo(true);
            Rise(player, floor, yaw);
            player.Monkey.Body.gameObject.SetActive(false);
            HunterBlood.Now?.Blast(player.At, 1.4f);
            Heard?.Invoke(Cue.Roar, player.At, 1f, player);
        }

        // ---- One step ----

        public void Step(float dt, in HunterAsk yours)
        {
            if (dt <= 0f)
                return;
            Clock += dt;
            Time += dt;
            Phases(dt);
            for (var i = m_Dying.Count - 1; i >= 0; i--)
                Perform(m_Dying[i], dt);
            foreach (var piece in Pieces)
                piece.Step(dt);
            // By number: a decoy may join, or go, while they move.
            for (var i = 0; i < Players.Count; i++)
                Move(Players[i], yours, dt);
            Apart();
            foreach (var (by, of, how) in m_Doomed)
                Doom(by, of, how);
            m_Doomed.Clear();
            foreach (var life in m_Lives)
                if (life.Mover.Body.gameObject.activeSelf)
                    life.Step(dt, m_Active);
            Lively();
            Fly(dt);
            Fuses(dt);
            if (Rule.Mode == HunterMode.NightShift)
                Strays(dt);
            for (var i = Clouds.Count - 1; i >= 0; i--)
            {
                var cloud = Clouds[i];
                cloud.Left -= dt;
                Clouds[i] = cloud;
                if (cloud.Left <= 0f)
                    Clouds.RemoveAt(i);
            }
            Bellow(dt);
            Place.Step(dt, Open);
            HunterBlood.Now?.Step(dt);
        }

        void Apart()
        {
            bool Solid(HunterPlayer player) => player.Free && player.On == null && player.Mover.Victim == null && player.Mover.Now is not (HunterMover.State.Held or HunterMover.State.Posed or HunterMover.State.Ceiling);
            for (var i = 0; i < Players.Count; i++)
                if (Solid(Players[i]))
                    for (var j = i + 1; j < Players.Count; j++)
                        if (Solid(Players[j]))
                            Players[i].Mover.Part(Players[j].Mover);
        }

        readonly List<HunterLife> m_Active = new();

        // Only those who are there frighten anybody.
        void Lively()
        {
            m_Active.Clear();
            foreach (var player in Players)
                if (!player.Ghost && !player.Safe)
                    m_Active.Add(player.Life);
        }

        void Phases(float dt)
        {
            switch (Now)
            {
                case Phase.Gather:
                    Tick(k_Gather - Clock);
                    if (Clock >= k_Gather)
                    {
                        if (Rule.Mode == HunterMode.Shapeshifter)
                        {
                            Enter(Phase.Play);
                            if (You != null)
                                Said?.Invoke(You == Shifter ? "You are the shapeshifter" : "One of you is not a monkey");
                        }
                        else
                            Enter(Phase.Turn);
                    }
                    break;
                case Phase.Turn:
                    // The change, one breath to take it in, then dark.
                    Dark = Mathf.Clamp01((Clock - 3.2f) / 0.6f);
                    if (Clock > 3.8f && m_Dying.Count == 0)
                        Enter(Phase.Hide);
                    break;
                case Phase.Hide:
                    Dark = Mathf.Clamp01(1f - (Clock - 0.3f) / k_Dark);
                    Tick(k_Wait - Clock);
                    if (Clock >= k_Wait)
                        Enter(Phase.Play);
                    break;
                case Phase.Play:
                    if (Rule.Mode == HunterMode.FreePlay)
                    {
                        Left += dt;
                        break;
                    }
                    Left -= dt;
                    if (Left < 10.5f)
                        Tick(Left);
                    if (Showing)
                        m_Shown += dt;
                    Judge();
                    break;
                case Phase.Vote:
                    Tick(k_Vote - Clock);
                    Ballot();
                    if (Clock >= k_Vote)
                        Count();
                    break;
            }
        }

        // Once a second while little time is left.
        void Tick(float left)
        {
            if (left < 3.5f || Left < 10.5f && Now == Phase.Play && Rule.Mode != HunterMode.FreePlay)
                if (Mathf.CeilToInt(left) != Mathf.CeilToInt(m_Next) && left > 0f)
                {
                    m_Next = left;
                    Heard?.Invoke(Cue.Tick, Vector3.zero, left < 1f ? 1f : 0.6f, null);
                }
        }

        public int Alive
        {
            get
            {
                var many = 0;
                foreach (var player in Players)
                    many += player.Prey && !player.Fake ? 1 : 0;
                return many;
            }
        }

        public int Out
        {
            get
            {
                var many = 0;
                foreach (var player in Players)
                    many += player.Safe ? 1 : 0;
                return many;
            }
        }

        void Judge()
        {
            // The last one to go is seen to the end.
            var pending = m_Dying.Count > 0;
            switch (Rule.Mode)
            {
                case HunterMode.Hunt:
                    if (Alive == 0 && !pending)
                        End(false);
                    else if (Left <= 0f)
                        End(true);
                    break;
                case HunterMode.Shapeshifter:
                    if (Alive <= (Shifter.Prey ? 2 : 1) && !pending)
                        End(false);
                    else if (Left <= 0f)
                        End(true);
                    break;
                case HunterMode.NightShift:
                    var waiting = false;
                    foreach (var player in Players)
                        waiting |= player.Monkey != player.Beast && player.Life.Dead && Comebacks > 0;
                    if (You != null && You.Safe && !pending || Alive == 0 && Out > 0 && !pending)
                        End(true);
                    else if (Alive == 0 && !waiting && !pending || You != null && You.Ghost || Left <= 0f)
                        End(false);
                    break;
            }
        }

        void End(bool monkeys)
        {
            MonkeysWon = monkeys;
            foreach (var player in Players)
            {
                if (player.Fake)
                    continue;
                if (Rule.Mode == HunterMode.Hunt && player.Prey)
                    player.Points += 50f;
                if (Rule.Mode == HunterMode.NightShift && player.Safe)
                    player.Points += 100f;
                if (Rule.Mode == HunterMode.Shapeshifter && (player == Shifter) != monkeys)
                    player.Points += 50f;
                player.Points += Mathf.Floor(player.Lived);
            }
            Won = You != null && (Rule.Mode switch { HunterMode.Hunt => You.Chosen ? !monkeys : You.Prey, HunterMode.Shapeshifter => (You == Shifter) != monkeys, _ => You.Safe });
            foreach (var player in Players)
                player.Mover.LetGo(true);
            Enter(Phase.Over);
        }

        // ---- Somebody goes ----

        void Perform(Dying one, float dt)
        {
            if (one.Play.Step(dt) || !one.Play.Over)
                return;
            m_Dying.Remove(one);
            foreach (var player in new[] { one.By, one.Of, one.Other })
                if (player != null)
                    player.Busy = false;
            one.By?.Brain.Fed();
            if (one.Shutter != null)
            {
                one.Shutter.Lent = false;
                one.Shutter.Drop();
            }
            // What was a monkey a moment ago is only a skin now.
            foreach (var player in new[] { one.By, one.Of, one.Other })
                if (player != null && player.IsBeast && player.Beast != player.Monkey && player.Monkey.Body.gameObject.activeSelf && !player.Monkey.Life.Dead)
                {
                    player.Monkey.Body.gameObject.SetActive(false);
                    if (player == Shifter)
                        player.Active = 12f;
                }
            Pieces.AddRange(one.Play.Pieces);
            // Only so many of them lie about.
            while (Pieces.Count > 14)
            {
                Kill(Pieces[0].gameObject);
                Pieces.RemoveAt(0);
            }
        }

        // What this monster can do here, never the same twice running.
        HunterDeath Pick(HunterPlayer by, HunterPlayer of, out HunterDeaths.Stage stage, out HunterPlayer other, out HunterShutter shutter)
        {
            stage = new HunterDeaths.Stage { By = by.Mover, Of = of.Mover };
            (other, shutter) = (null, null);
            var special = by.Kind switch { "Bhalu" => HunterDeath.Bear, "Usher" => HunterDeath.Statue, "Chhota" => HunterDeath.LittleOne, "Screamer" => HunterDeath.Screamer, _ => default };
            if (special != 0)
                return special;
            // What the place offers comes first: you don't stand by a hoop every day.
            if (by.Last != HunterDeath.Dunked && Rim(by, k_Dunk, out stage.Wall, out stage.WallOut))
                return HunterDeath.Dunked;
            HunterPlayer friend = null, second = null;
            foreach (var one in Players)
            {
                if (one == by || one == of || !one.Free || one.Mover.Now is HunterMover.State.Held)
                    continue;
                var far = Vector3.Distance(one.At, of.At);
                if (one.Prey && !one.Fake && far < 5f && Mathf.Abs(one.At.y - of.At.y) < 1f)
                    friend = one;
                else if (one.IsBeast && far < 5f && Mathf.Abs(one.At.y - by.At.y) < 1f)
                    second = one;
            }
            var wall = Vector3.zero;
            var out_ = Vector3.zero;
            for (var i = 0; i < 8 && out_ == Vector3.zero; i++)
                if (Physics.Raycast(by.At, Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward, out var hit, 6f, HunterMover.Solid, QueryTriggerInteraction.Ignore) && hit.rigidbody == null && hit.distance > 2.2f && Mathf.Abs(hit.normal.y) < 0.1f
                    && Physics.Raycast(hit.point + Vector3.up * 0.7f + hit.normal * 0.5f, -hit.normal, 0.7f, HunterMover.Solid, QueryTriggerInteraction.Ignore))
                    (wall, out_) = (hit.point + Vector3.up * 0.2f, hit.normal);
            foreach (var one in Place.Shutters)
            {
                var far = Vector3.ProjectOnPlane(one.transform.position - by.At, Vector3.up).magnitude;
                if (one.Up && far is > 2.2f and < 4.5f && Mathf.Abs(one.transform.position.y - (by.At.y - by.Mover.Body.Stand)) < 0.5f)
                    shutter = one;
            }
            var may = new List<HunterDeath>();
            foreach (var kind in second != null ? new[] { HunterDeath.ManyAtOnce } : HunterDeaths.For(by.Kind))
            {
                var fits = kind switch { HunterDeath.ThrownAtWall => out_ != Vector3.zero, HunterDeath.IntoAnother => friend != null, HunterDeath.Shutter => shutter != null, HunterDeath.Infected => Rule.Mode == HunterMode.Hunt, _ => true };
                if (fits && kind != by.Last)
                    may.Add(kind);
            }
            // The same with a fire shutter.
            var best = may.Contains(HunterDeath.Shutter) ? HunterDeath.Shutter : may.Count > 0 ? may[m_Random.Next(may.Count)] : HunterDeaths.For(by.Kind)[0];
            other = best == HunterDeath.IntoAnother ? friend : best == HunterDeath.ManyAtOnce ? second : null;
            stage.Other = other?.Mover;
            (stage.Wall, stage.WallOut) = (wall, out_);
            if (best != HunterDeath.Shutter)
                shutter = null;
            else
                (stage.Thing, shutter.Lent) = (shutter.Curtain, true);
            if (best == HunterDeath.Infected)
            {
                of.Kind = HunterCast.Monsters[m_Random.Next(3)];
                stage.Rise = (at, yaw) => Rise(of, at, yaw);
            }
            return best;
        }

        void Doom(HunterPlayer by, HunterPlayer of, HunterDeath? how)
        {
            if (of.Busy || !of.Prey || by != null && (by.Busy || by.Life.Dead) || Now != Phase.Play)
                return;
            if (of.Fake)
            {
                Vanish(of);
                return;
            }
            HunterPlayer other = null;
            HunterShutter shutter = null;
            HunterDeaths.Stage stage;
            HunterDeath kind;
            if (how is { } said)
            {
                (kind, stage) = (said, new HunterDeaths.Stage { By = by?.Mover, Of = of.Mover });
                switch (said)
                {
                    case HunterDeath.Shark: (stage.Beast, stage.Thing, stage.Water) = (Place.Beast, Place.Sheet.transform, Place.WaterLevel); break;
                    case HunterDeath.Dynamite when by != null: (stage.By, stage.Other, stage.Thing, other) = (null, by.Mover, m_Handed, by); break;
                    case HunterDeath.Dynamite: stage.Wall = m_Went; break;
                    case HunterDeath.Shapeshifter: (stage.By, stage.Other, stage.Rise, other) = (null, by.Monkey, (at, yaw) => Rise(by, at, yaw), by); break;
                    case HunterDeath.FallingDoor: stage.Thing = m_Fell; break;
                    case HunterDeath.Dunked: Rim(by, 99f, out stage.Wall, out stage.WallOut); break;
                }
            }
            else
                kind = Pick(by, of, out stage, out other, out shutter);
            if (kind == HunterDeath.Dunked)
            {
                var ring = stage.Wall;
                stage.Through = () => Scored(by, ring, 2, "Dunk!");
            }
            of.Mover.LetGo(true);
            by?.Mover.LetGo(true);
            other?.Mover.LetGo(true);
            if (of.Mover.Now == HunterMover.State.Ceiling)
                of.Mover.Cling(false);
            (of.Busy, of.Credit) = (true, by != null && (by.Hunts || by == Shifter) ? by : how == HunterDeath.FallingDoor ? m_Broke : null);
            if (by != null)
                (by.Busy, by.Last) = (true, kind);
            if (other != null)
                other.Busy = true;
            (of.Last, of.Held) = (kind, 0f);
            m_Dying.Add(new Dying { By = by, Of = of, Other = other, Shutter = shutter, Play = new HunterDeaths(kind, stage, m_Random.Next()) });
            Sing(of, Cue.Shriek, 1f, 20f);
        }

        // Once for each who has gone.
        void Mourn(HunterPlayer player)
        {
            player.Counted = true;
            Heard?.Invoke(Cue.Dead, player.Monkey.At, 1f, player);
            if (player.Credit is { } by && by != player)
            {
                by.Catches++;
                by.Points += 40f;
            }
            player.Credit = null;
            if (player.You)
                Said?.Invoke(Ways[(int)player.Monkey.Life.By]);
        }

        // Each way to go, in a few words.
        public static readonly string[] Ways =
        {
            "", "Three punches", "A long neck", "Left, right, down", "Run through", "Off with your head", "One bite", "Flat as a coin", "Into the wall", "No arms, then nothing", "Pulled in two", "Sawn in two", "It was quiet, until it wasn't",
            "One arm, then the other", "Sliced in the air", "On the spit", "You are one of them now", "That was no friend", "Into each other", "One for each arm", "Something in the water", "What a scream", "A hug that didn't stop", "So small, so hungry", "A present from a friend", "You blinked", "The door fell", "Mind the shutter", "Nothing but net",
        };

        void Return(HunterPlayer player)
        {
            // Infected: it is up already, on the other side.
            if (player.IsBeast)
            {
                player.Monkey.Life.Return(player.At, 0f);
                player.Monkey.Body.gameObject.SetActive(false);
                player.Counted = false;
                player.Chosen = true;
                return;
            }
            switch (Rule.Mode)
            {
                case HunterMode.Hunt:
                    var at = Away(player);
                    Bring(player, at, Toward(at, Place.Gather), true);
                    if (player.You)
                        Said?.Invoke("You are back as a small helper. Hold on to them");
                    break;
                case HunterMode.Shapeshifter:
                    Haunt(player);
                    break;
                case HunterMode.NightShift when Comebacks <= 0:
                    Haunt(player);
                    break;
                default:
                    if (Rule.Mode == HunterMode.NightShift)
                        Comebacks--;
                    var home = Place.MonkeyStarts[m_Random.Next(Place.MonkeyStarts.Length)];
                    Bring(player, HunterPlace.Floor(home), Toward(home, Place.Gather), false);
                    if (player.You && Rule.Mode == HunterMode.NightShift)
                        Said?.Invoke(Comebacks switch { 0 => "You are back. That was the last comeback", 1 => "You are back. One comeback left", _ => $"You are back. {Comebacks} comebacks left" });
                    break;
            }
            Heard?.Invoke(Cue.Back, player.At, 1f, player);
        }

        // Somewhere nobody is.
        Vector3 Away(HunterPlayer player)
        {
            var (best, most) = (Place.Gather, -1f);
            for (var i = 0; i < 5; i++)
            {
                var spot = Place.Spots[m_Random.Next(Place.Spots.Length)];
                var near = 99f;
                foreach (var other in Players)
                    if (other.Prey)
                        near = Mathf.Min(near, Vector3.Distance(other.At, spot));
                if (near > most)
                    (best, most) = (spot, near);
            }
            return HunterPlace.Floor(best);
        }

        // ---- Voting, in Shapeshifter ----

        void Toll(HunterPlayer by)
        {
            if (Rule.Mode != HunterMode.Shapeshifter || Bells <= 0 || Now != Phase.Play || m_Dying.Count > 0)
                return;
            Bells--;
            Heard?.Invoke(Cue.Bell, Place.Bell.position, 1f, by);
            if (Shifter.IsBeast)
                Shrink(Shifter);
            Votes.Clear();
            Assemble();
            Enter(Phase.Vote);
            Said?.Invoke("Look at the one you suspect, and take hold");
        }

        // Your vote is whom you look at when you close your hand; the bots make up their minds one by one.
        void Ballot()
        {
            foreach (var player in Players)
            {
                if (!player.Prey || player.You || player.Fake || Votes.ContainsKey(player) || Clock < 4f + player.Number * 0.8f)
                    continue;
                Votes[player] = player.Brain.Accuse();
                Sing(player, Cue.Chatter, 0.7f, 0f);
            }
        }

        public HunterPlayer Pointed(HunterPlayer by, Vector3 look)
        {
            HunterPlayer best = null;
            var most = 0.94f;
            foreach (var other in Players)
                if (other != by && other.Prey && Vector3.Dot((other.At + Vector3.up * 0.15f - by.Mover.Body.EyesAt).normalized, look.normalized) is var close && close > most)
                    (best, most) = (other, close);
            return best;
        }

        void Count()
        {
            HunterPlayer most = null;
            int top = 0, next = 0;
            foreach (var player in Players)
            {
                var many = 0;
                foreach (var vote in Votes.Values)
                    many += vote == player ? 1 : 0;
                if (many > top)
                    (most, top, next) = (player, many, top);
                else
                    next = Mathf.Max(next, many);
            }
            VotedOut = top >= 2 && top > next ? most : null;
            Enter(Phase.Play);
            if (VotedOut == null)
                Said?.Invoke("Nobody could agree");
            else if (VotedOut == Shifter)
            {
                Said?.Invoke($"{(Shifter.You ? "You were" : Shifter.Name + " was")} the shapeshifter");
                Grow(Shifter);
                End(true);
            }
            else
            {
                Said?.Invoke($"{(VotedOut.You ? "You were" : VotedOut.Name + " was")} only a monkey");
                Haunt(VotedOut);
            }
        }

        // ---- What is seen and heard ----

        internal bool Clear(Vector3 from, Vector3 to)
        {
            var way = to - from;
            var count = Physics.RaycastNonAlloc(from, way.normalized, s_Hits, way.magnitude, HunterMover.Solid, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (s_Hits[i].rigidbody == null)
                    return false;
            foreach (var cloud in Clouds)
            {
                var near = from + Vector3.ClampMagnitude(Vector3.Project(cloud.At - from, way), way.magnitude) * (Vector3.Dot(cloud.At - from, way) > 0f ? 1f : 0f);
                if ((near - cloud.At).magnitude < k_Cloud * 0.85f)
                    return false;
            }
            return true;
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[8];

        // Eyes: 110 degrees of them, and nothing in between.
        internal bool Sees(HunterPlayer who, HunterPlayer whom, float half = 55f)
        {
            var from = who.Mover.Body.EyesAt;
            var to = whom.At + Vector3.up * (0.1f * whom.Mover.Body.Size);
            var look = who.You ? who.Ask.Move.Look : who.Mover.Body.Look * Vector3.forward;
            if (whom.Faded > 0.6f && (to - from).magnitude > 4f || (to - from).magnitude > 34f || look.sqrMagnitude > 0.01f && Vector3.Angle(Vector3.ProjectOnPlane(look, Vector3.up), Vector3.ProjectOnPlane(to - from, Vector3.up)) > half)
                return false;
            return Clear(from, to);
        }

        // The usher: is anybody looking?
        internal bool Watched(HunterPlayer who)
        {
            foreach (var other in Players)
                if (other.Prey && other.Free && Sees(other, who, other.You ? 48f : 40f))
                    return true;
            return false;
        }

        internal void Hear(Vector3 at, float far, HunterPlayer by)
        {
            if (by != null && by.Ghost || far <= 0f)
                return;
            Noises[m_Noise = (m_Noise + 1) % Noises.Length] = new Noise { At = at, Far = far, When = Time, By = by };
        }

        // A voice: a sound, a mouth that moves with it, and somebody who may hear it.
        internal void Sing(HunterPlayer player, Cue cue, float force, float far)
        {
            var body = player.Mover.Body;
            player.Mouth = cue is Cue.Shriek or Cue.Roar ? 0.8f : cue == Cue.Sob ? 1.1f : 0.45f;
            player.Sung = cue switch { Cue.Shriek => Any(1.6f, 2.8f), Cue.Sob => Any(1.8f, 3.0f), Cue.Whimper => Any(2.2f, 4f), Cue.Growl => Any(2.5f, 5f), _ => Any(1f, 2f) };
            Heard?.Invoke(cue, body.HeadAt, force, player);
            Hear(player.At, far, player);
        }

        void Voices(HunterPlayer player, float dt)
        {
            var body = player.Mover.Body;
            player.Mouth -= dt;
            if (!player.Life.Directed)
                body.Face.Voice = player.Mouth > 0f ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time * 19f + player.Number)) : 0f;
            if ((player.Sung -= dt) > 0f || player.Life.Dead || player.Ghost || Now is Phase.Vote or Phase.Over)
                return;
            // Your own body doesn't cry for you, except when it is held: that you may.
            if (player.You && player.Mover.Now != HunterMover.State.Held && !player.Busy)
                return;
            if (player.IsBeast)
            {
                if (player.Kind is "Usher" or "Whisper")
                    return;
                var angry = body.Face.Now is HunterFace.Mood.Hungry;
                Sing(player, angry && m_Random.NextDouble() < 0.3 ? Cue.Roar : Cue.Growl, angry ? 0.9f : 0.5f, 0f);
                return;
            }
            switch (body.Face.Now)
            {
                case HunterFace.Mood.Terror or HunterFace.Mood.Strangled: Sing(player, Cue.Shriek, 1f, 20f); break;
                case HunterFace.Mood.Cry: Sing(player, Cue.Sob, 0.8f, 9f); break;
                case HunterFace.Mood.Scared or HunterFace.Mood.Pain: Sing(player, Cue.Whimper, 0.6f, 5f); break;
                case HunterFace.Mood.Happy or HunterFace.Mood.Calm when m_Random.NextDouble() < 0.35: Sing(player, Cue.Chatter, 0.4f, 4f); break;
                default: player.Sung = 1.5f; break;
            }
        }

        void Moved(HunterPlayer player, HunterMover.Sound sound, Vector3 at, float force)
        {
            if (player.Ghost)
                return;
            var quiet = player.IsBeast && player.Kind is "Whisper" or "Usher" ? 0.12f : 1f;
            // Monsters come down like a tyrannosaur: slow, deep, and further apart than their hands. The two that sneak don't.
            if (player.IsBeast && quiet == 1f && player.Beast.Body.Size > 0.9f && (sound == HunterMover.Sound.Step || sound == HunterMover.Sound.Land && force > 0.3f))
            {
                if (sound == HunterMover.Sound.Step && Time - player.Thumped < k_Stride)
                    return;
                player.Thumped = Time;
                Thump(at, sound == HunterMover.Sound.Land ? 1f : force, player);
                return;
            }
            Heard?.Invoke((Cue)(int)sound, at, force * quiet, player);
            if (player.Hunts)
                return;
            Hear(at, sound switch { HunterMover.Sound.Step => force > 0.85f ? 11f : 0f, HunterMover.Sound.Land => force > 0.5f ? 14f : 0f, HunterMover.Sound.Knock => 12f, HunterMover.Sound.Throw => 7f, _ => 0f }, player);
        }

        const float k_Stride = 0.36f, k_Trembles = 6f;

        // The floor gives it on: what lies loose near by hops. Nobody's view is ever shaken.
        void Thump(Vector3 at, float force, HunterPlayer by)
        {
            Heard?.Invoke(Cue.Thump, at, force, by);
            foreach (var thing in Place.Things)
            {
                if (!thing.gameObject.activeSelf || thing.Solid.isKinematic || thing.Solid.linearVelocity.sqrMagnitude > 0.05f)
                    continue;
                var to = thing.transform.position - at;
                if (Mathf.Abs(to.y) < 1.5f && to.magnitude < k_Trembles)
                    thing.Solid.AddForce(Vector3.up * (1.1f * force * (1f - to.magnitude / k_Trembles)), ForceMode.VelocityChange);
            }
        }

        void Bellow(float dt)
        {
            if (Ping.Left > 0f)
            {
                Ping.Left -= dt;
                Ping.Far += 34f * dt;
                Ping.Glass = Mathf.Clamp01(Ping.Left / 0.7f) * Mathf.Clamp01((3.2f - Ping.Left) / 0.2f);
            }
            else
                Ping = default;
            if (Now != Phase.Play || Rule.Mode is not HunterMode.Hunt)
                return;
            HunterPlayer loud = null;
            var gap = Between;
            foreach (var player in Players)
                if (player.IsBeast && player.Life.Dead == false && (loud == null || player.Kind == "Bellows"))
                    (loud, gap) = (player, player.Kind == "Bellows" ? 22f : Between);
            if (loud == null)
                return;
            ToBellow = Mathf.Min(ToBellow, gap);
            var was = ToBellow;
            ToBellow -= dt;
            if (was > Tell && ToBellow <= Tell)
                Heard?.Invoke(Cue.Warn, loud.At, 1f, loud);
            if (ToBellow > 0f)
                return;
            ToBellow = gap;
            Show(loud);
        }

        // The whole building turns to glass as the sound goes by, and everybody learns where everybody is.
        public void Show(HunterPlayer by)
        {
            Ping = new Ring { At = by.Mover.Body.HeadAt, Far = 0f, Left = 3.2f };
            Heard?.Invoke(Cue.Bellow, Ping.At, 1f, by);
            if (!by.Busy)
                by.Mouth = 1.6f;
            foreach (var player in Players)
                player.Brain.Learn();
        }

        public void End()
        {
            foreach (var player in Players)
            {
                player.Mover.LetGo(true);
                Kill(player.Monkey.Body.gameObject);
                if (player.Beast != null && player.Beast != player.Monkey)
                    Kill(player.Beast.Body.gameObject);
            }
            foreach (var one in m_Dying)
                Pieces.AddRange(one.Play.Pieces);
            foreach (var piece in Pieces)
                if (piece != null)
                    Kill(piece.gameObject);
            Pieces.Clear();
            Players.Clear();
            Place.Tidy();
            HunterBlood.Now?.Clear();
        }
    }
}
