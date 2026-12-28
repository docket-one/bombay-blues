using System;
using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // What each body does in a step of the round: takes, holds, breaks, throws, and its one power.
    public sealed partial class HunterMatch
    {
        const float k_Cloud = 2.6f, k_Blast = 3f, k_HookFar = 14f;

        public static readonly (string name, string what, float rest)[] Powers =
        {
            ("Spring", "A leap as high as a room", 14f), ("Sticky", "Hang from the ceiling", 25f), ("Decoy", "A copy of you runs off screaming", 25f), ("Mimic", "Your voice, far from you", 15f),
            ("Smoke", "Nobody sees through it", 25f), ("Strong arm", "Your throws knock monsters down", 20f), ("Medic", "Free a friend who is held", 30f),
        };

        static readonly Dictionary<string, (string what, float rest)> s_Beasts = new()
        {
            ["Grinner"] = ("Pounce", 5f), ["Tinker"] = ("Start the saw", 7f), ["Crusher"] = ("Slam", 8f), ["Hook"] = ("Throw the hook", 3f), ["Climber"] = ("Up to the ceiling", 0.6f), ["Whisper"] = ("Keep still and fade", 0f), ["Bellows"] = ("Shout", 8f),
        };

        public static string Does(string kind) => s_Beasts.TryGetValue(kind, out var beast) ? beast.what : "";

        // What the power button does for this one now.
        public string Offers(HunterPlayer player)
        {
            if (player.Helper)
                return "Shriek: show them a monkey";
            if (player == Shifter)
                return player.IsBeast ? "Change back" : "Change";
            return player.IsBeast ? s_Beasts.TryGetValue(player.Kind, out var beast) ? beast.what : "" : Powers[(int)player.Power].name;
        }

        // 0 spent, 1 ready.
        public float Ready(HunterPlayer player)
        {
            var whole = player.Helper ? 12f : player == Shifter ? k_Change : player.IsBeast ? s_Beasts.TryGetValue(player.Kind, out var beast) ? beast.rest : 0f : Powers[(int)player.Power].rest;
            return whole <= 0f ? 1f : Mathf.Clamp01(1f - player.Rest / whole);
        }

        Transform m_Handed, m_Fell;
        Vector3 m_Went;
        HunterPlayer m_Broke;
        readonly List<(HunterThing thing, float left)> m_Away = new();

        // ---- One body, one step ----

        void Move(HunterPlayer player, in HunterAsk yours, float dt)
        {
            var mover = player.Mover;
            if (player.Monkey != player.Beast && player.Monkey.Life.Dead)
            {
                if (!player.Counted)
                    Mourn(player);
                if (!player.Busy && player.Monkey.Life.Gone > HunterLife.Back && Now is Phase.Play or Phase.Vote)
                    Return(player);
                mover = player.Mover;
            }
            if (player.Safe || player.Fake && player.Ghost)
                return;
            player.Ask = player.You ? yours : player.Life.Dead || player.Busy || player.Ghost ? default : player.Brain.Think(dt);
            if (player.Ask.Move.Look.sqrMagnitude < 0.01f)
                player.Ask.Move.Look = Quaternion.Euler(0f, mover.Yaw, 0f) * Vector3.forward;
            ref var ask = ref player.Ask;
            var still = Now is Phase.Turn or Phase.Over || Now == Phase.Vote || Now == Phase.Hide && (player.IsBeast || Dark > 0.5f);
            if (still)
                ask = new HunterAsk { Move = new HunterMover.Wish { Look = ask.Move.Look }, Call = ask.Call };
            Voices(player, dt);
            var (power, shake, call, grab) = (ask.Power && !player.WasPower, ask.Shake && !player.WasShake, ask.Call && !player.WasCall, ask.Move.Grab && !player.WasGrab);
            (player.WasPower, player.WasShake, player.WasCall, player.WasGrab) = (ask.Power, ask.Shake, ask.Call, ask.Move.Grab);
            player.Rest = Mathf.Max(0f, player.Rest - dt);
            player.Marked = Mathf.Max(0f, player.Marked - dt);
            player.Cut -= dt;
            if (player.Active > 0f && !player.Busy)
            {
                player.Active -= dt;
                if (player.Active <= 0f)
                    Spent(player);
            }
            if (player.Prey && Now == Phase.Play)
                player.Lived += dt;

            if (player.Free)
            {
                mover.Slowed = Clinging(player) ? 0.45f : 1f;
                Water(player, dt);
                Held(player, shake, dt);
                if (ask.Move.Throw && player.IsBeast && Now == Phase.Play && mover.Victim != null && Whose(mover.Victim) is { } load && Rim(player, k_Dunk, out _, out _))
                {
                    ask.Move.Throw = false;
                    m_Doomed.Add((player, load, HunterDeath.Dunked));
                }
                if (Now is Phase.Play or Phase.Gather)
                {
                    if (grab)
                        Touch(player);
                    Using(player);
                    Shoulder(player);
                    if (power && player.Rest <= 0f && mover.Now is not (HunterMover.State.Held or HunterMover.State.Tumble) && !mover.Stunned)
                        Do(player);
                    Going(player, dt);
                    if (call && !player.Ghost)
                        Call(player);
                }
                else if (Now == Phase.Vote && grab && player.Prey && Pointed(player, ask.Move.Look) is { } one)
                {
                    Votes[player] = one;
                    Heard?.Invoke(Cue.Tick, player.At, 1f, player);
                }
            }
            if (Open && player.Prey && player.Free && Now == Phase.Play && mover.Now != HunterMover.State.Held && Place.Exit.Contains(player.At))
            {
                Leave(player);
                return;
            }
            // It moves only while nobody looks.
            if (player.Kind == "Usher" && player.IsBeast && !player.Busy && mover.Victim == null)
            {
                var was = player.Froze;
                player.Froze = Now == Phase.Play && Watched(player);
                if (was && !player.Froze)
                    Heard?.Invoke(Cue.Stone, player.At, 0.5f, player);
                if (player.Froze)
                    return;
            }
            Advance(player.Monkey, player, dt);
            if (player.Beast != player.Monkey)
                Advance(player.Beast, player, dt);
            if (!player.You)
                Caught(player, dt);
        }

        // The computer's own, wanting to get somewhere for ten seconds and not two steps further: caught in something, and out of
        // the game as long as it is. It goes on from the nearest place where one can walk.
        void Caught(HunterPlayer player, float dt)
        {
            var wants = Now == Phase.Play && player.Free && player.On == null && player.Mover.Victim == null && player.Mover.Now is not (HunterMover.State.Held or HunterMover.State.Posed)
                && (player.Brain.Going || Rule.Mode == HunterMode.NightShift && player.Prey);
            // Up and down a wall is not getting on.
            if (!wants || Vector3.ProjectOnPlane(player.At - player.Stood, Vector3.up).magnitude > 1.6f)
                (player.Stood, player.Stuck) = (player.At, 0f);
            if ((player.Stuck += dt) < 10f)
                return;
            player.Stuck = 0f;
            var (best, near) = (Place.Gather, 999f);
            foreach (var spot in Place.Spots)
                if (Vector3.Distance(spot, player.At) is var far && far > 2.5f && far < near)
                    (best, near) = (spot, far);
            player.Mover.Put(HunterPlace.Floor(best), player.Mover.Yaw);
            player.Brain.Forget();
        }

        // Out of the door, and out of the night.
        void Leave(HunterPlayer player)
        {
            player.Mover.LetGo(true);
            foreach (var other in Players)
                if (other.On == player)
                    other.On = null;
            player.Safe = true;
            player.Monkey.Body.gameObject.SetActive(false);
            Heard?.Invoke(Cue.Leap, player.At, 1f, player);
            if (!player.You)
                Said?.Invoke($"{player.Name} is out");
        }

        static void Advance(HunterMover mover, HunterPlayer player, float dt)
        {
            if (mover == null || !mover.Body.gameObject.activeSelf)
                return;
            mover.Step(mover == player.Mover ? player.Ask.Move : new HunterMover.Wish { Look = Quaternion.Euler(0f, mover.Yaw, 0f) * Vector3.forward }, dt);
            mover.Body.Step(dt);
        }

        // ---- Catching ----

        static float Reach(HunterPlayer player) => player.Mover.Body.Reach * 1.25f + 0.35f;

        // Whom it can take hold of when its hand closes.
        HunterMover Reach(HunterPlayer by, Vector3 look)
        {
            if (Now != Phase.Play || !by.Free)
                return null;
            if (by.Helper)
            {
                if (by.Rest <= 0f && Closest(by, by.At, 1.9f, look, 0.3f) is { } prey)
                {
                    (by.On, by.Hung) = (prey, 3f);
                    Heard?.Invoke(Cue.Grab, prey.At, 0.8f, by);
                }
                return null;
            }
            return by.IsBeast ? Closest(by, by.At, Reach(by), look, 0.45f)?.Mover : null;
        }

        // Somebody this one could take hold of now.
        public bool Near(HunterPlayer by) => by.Free && Closest(by, by.At, Reach(by), by.Ask.Move.Look, 0.45f) != null;

        HunterPlayer Closest(HunterPlayer by, Vector3 at, float far, Vector3 look, float ahead)
        {
            HunterPlayer best = null;
            foreach (var other in Players)
            {
                if (other == by || !other.Prey || !other.Free || other.Mover.Now is HunterMover.State.Held or HunterMover.State.Posed)
                    continue;
                var to = other.At - at;
                var flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (to.magnitude < far && (flat.magnitude < 0.6f || ahead <= -1f || Vector3.Dot(flat.normalized, Vector3.ProjectOnPlane(look, Vector3.up).normalized) > ahead) && Clear(by.At, other.At))
                    (best, far) = (other, to.magnitude);
            }
            return best;
        }

        // The tool comes down: on somebody, or on a door.
        HunterMover Struck(HunterPlayer by, Vector3 at)
        {
            if (Now != Phase.Play || !by.IsBeast)
                return null;
            foreach (var door in Place.Doors)
                if (door.Shut && Vector3.Distance(Vector3.ProjectOnPlane(door.Middle - at, Vector3.up), Vector3.zero) < 1.5f && Mathf.Abs(door.Middle.y - at.y) < 2.2f)
                    Batter(by, door, by.Kind == "Crusher" ? 3 : 1);
            var prey = Closest(by, at + Vector3.up * 0.3f, 1.35f, Vector3.zero, -1f);
            return prey == null || Finished(by, prey) ? null : prey.Mover;
        }

        // The blow that would take the last of it isn't a blow any more.
        bool Finished(HunterPlayer by, HunterPlayer prey)
        {
            if (!prey.Fake && prey.Life.Left - HunterLife.Blow(by.Mover.Body).much > 0.001f)
                return false;
            m_Doomed.Add((by, prey, null));
            return true;
        }

        // How long somebody hangs in its hand before it ends them. With real hands you do that yourself: swing the fist.
        float Patience(HunterPlayer player)
        {
            if (!player.You)
                return Hold;
            if (player.Ask.Move.Swung)
                return 0.35f;
            return Rim(player, k_Carry, out _, out _) ? 6f : player.Ask.Move.Left.Seen || player.Ask.Move.Right.Seen ? 4f : Hold;
        }

        void Held(HunterPlayer player, bool shake, float dt)
        {
            var mover = player.Mover;
            if (mover.Victim != null && Whose(mover.Victim) is { } prey)
            {
                prey.Held += dt;
                if (prey.Fake)
                    Vanish(prey);
                else if (prey.Held >= Patience(player) && player.IsBeast && Now == Phase.Play)
                    m_Doomed.Add((player, prey, null));
            }
            if (mover.Now != HunterMover.State.Held)
                player.Held = 0f;
            // Shaken off: once a round out of a monster's hand, always off a helper's.
            if (shake && mover.Now == HunterMover.State.Held && !player.Shaken)
                foreach (var by in Players)
                    if (by.Mover.Victim == mover)
                    {
                        player.Shaken = true;
                        Loose(by, player);
                        (player.Points, player.Escapes) = (player.Points + 25f, player.Escapes + 1);
                        break;
                    }
            if (player.Helper && player.On is { } on)
            {
                player.Hung -= dt;
                if (player.Hung <= 0f || !on.Prey || !on.Free || on.Mover.Now == HunterMover.State.Held || Vector3.Distance(on.At, player.At) > 2.6f)
                    (player.On, player.Rest) = (null, Mathf.Max(player.Rest, 3f));
                else
                {
                    // Right behind, both hands on.
                    var behind = on.At - Quaternion.Euler(0f, on.Mover.Yaw, 0f) * Vector3.forward * 0.55f;
                    player.Ask.Move = new HunterMover.Wish { Way = Vector3.ClampMagnitude((behind - player.At) * 3f, 1f), Look = on.At - player.At, Sprint = true };
                }
            }
            if (shake)
                foreach (var other in Players)
                    if (other.On == player)
                    {
                        (other.On, other.Rest) = (null, 8f);
                        other.Mover.Struck((other.At - player.At).normalized * (4f * other.Mover.Weight) + Vector3.up * 40f, other.At);
                        Heard?.Invoke(Cue.Free, player.At, 0.6f, player);
                    }
        }

        // Out of the hand, and a head start.
        void Loose(HunterPlayer by, HunterPlayer prey)
        {
            var away = Vector3.ProjectOnPlane(prey.At - by.At, Vector3.up).normalized;
            by.Mover.Stagger(by.Kind == "Whisper" ? 1.8f : 0.9f);
            prey.Mover.Speed = away * 7f + Vector3.up * 3.5f;
            prey.Held = 0f;
            Heard?.Invoke(Cue.Free, prey.At, 1f, prey);
        }

        bool Clinging(HunterPlayer to)
        {
            foreach (var player in Players)
                if (player.On == to)
                    return true;
            return false;
        }

        HunterPlayer Whose(HunterMover mover)
        {
            foreach (var player in Players)
                if (player.Mover == mover)
                    return player;
            return null;
        }

        // ---- Things in the building ----

        static bool Ahead(HunterPlayer player, Vector3 at, float far) => Vector3.Distance(player.At, at) < far && Vector3.Dot(Vector3.ProjectOnPlane(at - player.At, Vector3.up).normalized, Vector3.ProjectOnPlane(player.Ask.Move.Look, Vector3.up).normalized) > 0.35f;

        bool Wanted(HunterPlayer player, Rigidbody thing) => Rule.Mode == HunterMode.NightShift && player.Prey && m_Things.TryGetValue(thing, out var what) && what.Kind == HunterThing.Sort.Piece;

        // A piece in reach comes before the door beside it.
        bool Finds(HunterPlayer player) => player.Mover.Thing == null && player.Mover.Victim == null && player.Mover.Nearest(player.Ask.Move.Look) is { } near && Wanted(player, near);

        // What a closing hand would do here, in words; null if nothing.
        public string Touches(HunterPlayer player)
        {
            if (!player.Free)
                return null;
            if (Rule.Mode == HunterMode.NightShift && player.Prey)
            {
                if (Got == Need && !Showing && Vector3.Distance(player.At, Place.Machine.position) < 2.4f)
                    return Place.Show;
                if (player.Mover.Thing is { } held && m_Things.TryGetValue(held, out var piece) && piece.Kind == HunterThing.Sort.Piece)
                    return "Take it to " + Place.Desk;
            }
            if (Rule.Mode == HunterMode.Shapeshifter && Bells > 0 && player.Prey && Now == Phase.Play && Vector3.Distance(player.At, Place.Bell.position) < 2.2f)
                return "Ring the bell";
            if (Finds(player))
                return Place.Piece;
            foreach (var door in Place.Doors)
                if (!door.Broken && Ahead(player, door.Middle, 2.7f))
                    return player.IsBeast ? door.Shut ? "Break it" : null : door.Shut ? "Open" : "Shut";
            foreach (var shutter in Place.Shutters)
                if (shutter.Up && Ahead(player, shutter.Lever.position, 2f))
                    return "Drop the shutter";
            if (player.Mover.Thing == null && player.Mover.Victim == null && player.Mover.Nearest(player.Ask.Move.Look) is { } near)
                return m_Things.TryGetValue(near, out var thing) ? thing.Kind switch { HunterThing.Sort.Medicine => player.Life.Left < 1f ? "Medicine" : null, HunterThing.Sort.Dynamite => "Dynamite", HunterThing.Sort.Piece => null, _ => "Take" } : "Take";
            return null;
        }

        void Touch(HunterPlayer player)
        {
            if (player.Ghost)
                return;
            if (player.Prey && Now == Phase.Play)
            {
                if (Rule.Mode == HunterMode.NightShift && Got == Need && !Showing && Vector3.Distance(player.At, Place.Machine.position) < 2.4f)
                {
                    Showing = true;
                    Place.Run();
                    Heard?.Invoke(Cue.Show, Place.Machine.position, 1f, player);
                    Said?.Invoke("Out, now! The doors are opening");
                    Hear(Place.Machine.position, 60f, player);
                    return;
                }
                if (Rule.Mode == HunterMode.Shapeshifter && Vector3.Distance(player.At, Place.Bell.position) < 2.2f)
                {
                    Toll(player);
                    return;
                }
            }
            if (player.Mover.Thing != null || player.IsBeast && Closest(player, player.At, Reach(player), player.Ask.Move.Look, 0.45f) != null || Finds(player))
                return;
            foreach (var door in Place.Doors)
                if (!door.Broken && Ahead(player, door.Middle, 2.7f))
                {
                    if (!player.IsBeast)
                    {
                        door.Toggle();
                        Heard?.Invoke(Cue.Door, door.Middle, 1f, player);
                        Hear(door.Middle, 8f, player);
                    }
                    else if (door.Shut && player.Cut <= 0f)
                    {
                        player.Cut = 0.5f;
                        Batter(player, door, 1);
                    }
                    return;
                }
            foreach (var shutter in Place.Shutters)
                if (shutter.Up && Ahead(player, shutter.Lever.position, 2f))
                {
                    shutter.Drop();
                    Heard?.Invoke(Cue.Shutter, shutter.transform.position, 1f, player);
                    Hear(shutter.transform.position, 25f, player);
                    foreach (var other in Players)
                    {
                        // Whoever stands right under it is shoved out, not cut in two: that takes a monster's help.
                        var off = shutter.transform.InverseTransformPoint(other.At);
                        if (other.Free && Mathf.Abs(off.x) < 1.4f && Mathf.Abs(off.z) < 0.6f && off.y is > 0f and < 2.6f)
                            other.Mover.Struck(shutter.transform.forward * ((off.z < 0f ? -4f : 4f) * other.Mover.Weight), other.At);
                    }
                    return;
                }
        }

        // With something in its hand nobody can take hold of a door: it is pushed open by walking into it, and a monster batters it.
        void Shoulder(HunterPlayer player)
        {
            if (player.Mover.Thing == null && player.Mover.Victim == null || player.Ask.Move.Way.sqrMagnitude < 0.04f)
                return;
            foreach (var door in Place.Doors)
            {
                if (!door.Shut || door.Broken)
                    continue;
                var off = door.transform.InverseTransformPoint(player.At);
                if (Mathf.Abs(off.x) > 1.6f || Mathf.Abs(off.z) > 0.5f + 0.6f * player.Mover.Body.Size || off.y is < 0f or > 2.8f || off.z * door.transform.InverseTransformDirection(player.Ask.Move.Way).z > -0.05f)
                    continue;
                if (!player.IsBeast)
                {
                    door.Toggle();
                    Heard?.Invoke(Cue.Door, door.Middle, 1f, player);
                    Hear(door.Middle, 8f, player);
                }
                else if (player.Cut <= 0f)
                {
                    player.Cut = 0.5f;
                    Batter(player, door, 1);
                }
                return;
            }
        }

        void Batter(HunterPlayer by, HunterDoor door, int blows)
        {
            door.Blows += blows;
            Heard?.Invoke(Cue.Knock, door.Middle, 1f, by);
            if (door.Blows < 3)
                return;
            // Down it comes, on whoever hid behind it.
            var side = Vector3.Dot(by.At - door.transform.position, door.transform.forward);
            HunterPlayer under = null;
            foreach (var other in Players)
            {
                var off = door.transform.InverseTransformPoint(other.At);
                if (under == null && other.Prey && other.Free && !other.Fake && off.z * side < 0f && Mathf.Abs(off.z) < 1.7f && Mathf.Abs(off.x) < 1.6f && Mathf.Abs(off.y) < 2f && other.Mover.Now is not HunterMover.State.Held)
                    under = other;
            }
            var spare = under == null || Now != Phase.Play ? -1 : door.transform.InverseTransformPoint(under.At).x < 0f ? 0 : 1;
            if (spare >= 0 && door.Leaves[spare].localPosition.x + door.Leaves[spare].parent.localPosition.x > 0f != door.transform.InverseTransformPoint(under.At).x > 0f)
                spare = 1 - spare;
            door.Break(by.At, spare);
            if (spare >= 0)
            {
                (m_Fell, m_Broke) = (door.Leaves[spare], by);
                m_Doomed.Add((null, under, HunterDeath.FallingDoor));
            }
            Heard?.Invoke(Cue.Break, door.Middle, 1f, by);
            Hear(door.Middle, 30f, by);
        }

        // Has a reel, or a key, in its hand.
        internal bool Brings(HunterPlayer player) => player.Mover.Thing is { } held && m_Things.TryGetValue(held, out var thing) && thing.Kind == HunterThing.Sort.Piece;

        // What is in its hand, and what for.
        void Using(HunterPlayer player)
        {
            if (player.Mover.Thing is not { } held || !m_Things.TryGetValue(held, out var thing) || !player.Prey)
                return;
            if (thing.Kind == HunterThing.Sort.Medicine && player.Life.Left < 0.99f)
            {
                player.Mover.LetGo(true);
                player.Life.Heal();
                Heard?.Invoke(Cue.Heal, player.At, 1f, player);
                Gone(thing, 40f);
            }
            else if (thing.Kind == HunterThing.Sort.Piece && Got < Need && Vector3.Distance(player.At, Place.Machine.position) < 2.4f)
            {
                player.Mover.LetGo(true);
                thing.gameObject.SetActive(false);
                Got++;
                player.Points += 10f;
                Heard?.Invoke(Cue.Piece, Place.Machine.position, 1f, player);
                Said?.Invoke(Got < Need ? $"{Got} of {Need} {Place.Pieces}" : $"That is all of them. {Place.Show}");
            }
        }

        void Gone(HunterThing thing, float seconds)
        {
            thing.gameObject.SetActive(false);
            m_Away.Add((thing, seconds));
        }

        void Threw(HunterPlayer player, Rigidbody thing)
        {
            if (thing == null)
                return;
            if (Place.Ball != null && thing == Place.Ball.Solid)
                Shoot(player);
            m_Flying.Add((thing, player, 2.5f, player.Active > 0f && player.Power == HunterPower.StrongArm && player.Prey));
            if (!m_Things.TryGetValue(thing, out var what) || what.Kind != HunterThing.Sort.Dynamite)
                return;
            what.Fuse = 3f;
            Heard?.Invoke(Cue.Fuse, thing.position, 1f, player);
            // Not thrown: given, with a smile.
            if (player.Prey && Now == Phase.Play && Closest(player, player.At, 1.9f, player.Ask.Move.Look, 0.6f) is { Fake: false } friend)
            {
                what.Fuse = -1f;
                thing.isKinematic = true;
                m_Handed = thing.transform;
                m_Doomed.Add((player, friend, HunterDeath.Dynamite));
                m_Away.Add((what, 30f));
            }
        }

        void Fly(float dt)
        {
            for (var i = m_Flying.Count - 1; i >= 0; i--)
            {
                var (thing, by, left, strong) = m_Flying[i];
                m_Flying[i] = (thing, by, left - dt, strong);
                if (left < dt || thing == null || !thing.gameObject.activeInHierarchy || thing.linearVelocity.magnitude < 3f)
                {
                    m_Flying.RemoveAt(i);
                    continue;
                }
                foreach (var other in Players)
                {
                    var size = other.Mover.Body.Size;
                    if (other == by || other.Hunts == by.Hunts && !by.Fake || !other.Free || other.Fake || Vector3.Distance(thing.worldCenterOfMass, other.At) > 0.36f * size + 0.22f)
                        continue;
                    var way = thing.linearVelocity.normalized;
                    if (other.IsBeast)
                    {
                        Heard?.Invoke(Cue.Knock, other.At, 1f, other);
                        if (strong)
                            other.Mover.Struck((way + Vector3.up * 0.2f) * (6f * other.Mover.Weight), thing.position);
                        else
                            other.Mover.Stagger(other.Kind == "Whisper" ? 1.8f : 0.9f);
                        other.Life.Stained(0f);
                    }
                    else
                    {
                        if (other.Prey && other.Life.Left > 0.25f)
                            other.Life.Hurt(0.2f, thing.position, way, 0.2f, HunterDeath.Punched);
                        other.Mover.Struck(way * (4.5f * other.Mover.Weight), thing.position);
                    }
                    if (by.You && other.Hunts)
                        by.Points += 5f;
                    m_Flying.RemoveAt(i);
                    break;
                }
            }
        }

        void Fuses(float dt)
        {
            for (var i = m_Away.Count - 1; i >= 0; i--)
            {
                var (thing, left) = m_Away[i];
                m_Away[i] = (thing, left - dt);
                if (left >= dt)
                    continue;
                thing.Home();
                m_Away.RemoveAt(i);
            }
            foreach (var thing in Place.Things)
            {
                if (thing.Kind != HunterThing.Sort.Dynamite || thing.Fuse < 0f)
                    continue;
                thing.Fuse -= dt;
                if (thing.Fuse >= 0f)
                    continue;
                foreach (var player in Players)
                    if (player.Mover.Thing == thing.Solid)
                        player.Mover.LetGo(true);
                Blast(thing.Solid.worldCenterOfMass);
                Gone(thing, 30f);
            }
            if (Place.Ball != null)
                Court(dt);
        }

        // The ball through a ring counts; left lying somewhere else, it is back where it belongs after a while.
        public int Baskets { get; private set; }
        // Monkeys, monsters.
        public readonly int[] Score = new int[2];
        Vector3 m_Ball, m_ShotFrom;
        HunterPlayer m_Shot;
        float m_Lost;
        // From this far a monster can leap to the ring with somebody; from this far it may carry them there first.
        const float k_Dunk = 3.6f, k_Carry = 14f, k_Three = 5.4f;

        // The nearest ring on this floor: its middle, and the way from its board into the court.
        bool Rim(HunterPlayer player, float far, out Vector3 ring, out Vector3 out_)
        {
            (ring, out_) = (default, default);
            foreach (var hoop in Place.Hoops)
            {
                var at = Place.transform.TransformPoint(hoop);
                var away = Vector3.ProjectOnPlane(at - player.At, Vector3.up).magnitude;
                if (away > far || player.At.y > at.y + 1f || player.At.y < at.y - 3.4f)
                    continue;
                (far, ring, out_) = (away, at, Vector3.ProjectOnPlane(Place.transform.TransformPoint((Place.Hoops[0] + Place.Hoops[1]) / 2f) - at, Vector3.up).normalized);
            }
            return out_ != Vector3.zero;
        }

        // What a monster with somebody in its hand could do with a hoop: 0 nothing, 1 bring them nearer, 2 now.
        public int Dunk(HunterPlayer player) => !player.IsBeast || player.Mover.Victim == null || !Rim(player, k_Carry, out _, out _) ? 0 : Rim(player, k_Dunk, out _, out _) ? 2 : 1;

        // Thrown at a hoop, the ball takes the high way there. Aimed a little beside it, it comes down a little beside it.
        void Shoot(HunterPlayer player)
        {
            (m_Shot, m_ShotFrom) = (player, player.At);
            var ball = Place.Ball.Solid;
            var look = player.Ask.Move.Look.normalized;
            if (look.y < -0.35f)
                return;
            foreach (var hoop in Place.Hoops)
            {
                var ring = Place.transform.TransformPoint(hoop);
                var flat = Vector3.ProjectOnPlane(ring - ball.position, Vector3.up);
                var off = Vector3.SignedAngle(flat, Vector3.ProjectOnPlane(look, Vector3.up), Vector3.up);
                if (flat.magnitude is < 0.6f or > 15f || Mathf.Abs(off) > 20f)
                    continue;
                float g = -Physics.gravity.y, top = Mathf.Max(ring.y, ball.position.y) + 0.6f + 0.18f * flat.magnitude;
                // Steep enough to clear the front of the ring; and physics falls half a step further than the sum says.
                var rise = Mathf.Sqrt(2f * g * (top - ball.position.y));
                ball.linearVelocity = Quaternion.AngleAxis(off * 0.35f, Vector3.up) * flat / (rise / g + Mathf.Sqrt(2f * (top - ring.y) / g)) + Vector3.up * (rise + 0.5f * g * UnityEngine.Time.fixedDeltaTime);
                return;
            }
        }

        void Scored(HunterPlayer by, Vector3 ring, int points, string what)
        {
            Baskets++;
            if (by != null)
                Score[by.IsBeast ? 1 : 0] += points;
            Place.Count(Score[0], Score[1]);
            Heard?.Invoke(Cue.Slam, ring, what == "Dunk!" ? 1f : 0.4f, by);
            Heard?.Invoke(Cue.Piece, ring, 1f, null);
            Said?.Invoke($"{what} Monkeys {Score[0]}, monsters {Score[1]}");
        }

        void Court(float dt)
        {
            var (ball, was) = (Place.Ball.transform.position, m_Ball);
            m_Ball = ball;
            foreach (var hoop in Place.Hoops)
            {
                var ring = Place.transform.TransformPoint(hoop);
                if (was.y <= ring.y || ball.y > ring.y || was.y - ball.y > 2f || Vector2.Distance(new Vector2(ball.x, ball.z), new Vector2(ring.x, ring.z)) > 0.42f)
                    continue;
                var three = m_Shot != null && Vector3.ProjectOnPlane(m_ShotFrom - ring, Vector3.up).magnitude > k_Three;
                Scored(m_Shot, ring, three ? 3 : 2, three ? "Three!" : "Basket!");
            }
            var held = false;
            foreach (var player in Players)
                held |= player.Mover.Thing == Place.Ball.Solid;
            var near = Vector3.Distance(ball, Place.transform.TransformPoint((Place.Hoops[0] + Place.Hoops[1]) / 2f)) < 16f;
            m_Lost = held || near && ball.y > -0.3f ? 0f : m_Lost + dt;
            if (m_Lost < 15f)
                return;
            m_Lost = 0f;
            Place.Ball.Home();
            m_Ball = Place.Ball.transform.position;
        }

        float m_Look;
        UnityEngine.AI.NavMeshPath m_There;

        // A piece on the floor of a pool, or anywhere else that nobody can walk to: back where it last lay in reach, or the night
        // could never be won.
        void Strays(float dt)
        {
            if ((m_Look -= dt) > 0f)
                return;
            m_Look = 0.5f;
            m_There ??= new UnityEngine.AI.NavMeshPath();
            foreach (var thing in Place.Things)
            {
                if (thing.Kind != HunterThing.Sort.Piece || !thing.gameObject.activeSelf || thing.Solid.isKinematic || thing.Solid.linearVelocity.sqrMagnitude > 0.3f)
                    continue;
                var at = thing.transform.position;
                // Under a cupboard, say, or up in a tree: a friend is at it and can't get it.
                var tried = false;
                foreach (var player in Players)
                    tried |= !player.You && player.Prey && player.Free && Vector3.ProjectOnPlane(player.At - at, Vector3.up).magnitude < 1.5f;
                if ((thing.Missed = tried ? thing.Missed + 0.5f : Mathf.Max(0f, thing.Missed - 0.25f)) >= 6f)
                {
                    thing.Put(thing.First + Vector3.up * 0.1f, Quaternion.identity);
                    continue;
                }
                if (UnityEngine.AI.NavMesh.SamplePosition(at, out var near, 1.6f, UnityEngine.AI.NavMesh.AllAreas) && HunterPlace.Way(Place.Gather, near.position, m_There) && m_There.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
                    (thing.Good, thing.Lost) = (at, 0f);
                else if ((thing.Lost += 0.5f) >= 3f)
                    thing.Put(thing.Good + Vector3.up * 0.1f, Quaternion.identity);
            }
        }

        void Blast(Vector3 at)
        {
            m_Went = at;
            HunterBlood.Now?.Blast(at, 2.4f);
            Heard?.Invoke(Cue.Boom, at, 1f, null);
            Hear(at, 60f, null);
            foreach (var player in Players)
            {
                if (!player.Free || Vector3.Distance(player.At, at) > k_Blast + 0.2f * player.Mover.Body.Size || !Clear(at + Vector3.up * 0.4f, player.At))
                    continue;
                var way = (player.At - at).normalized + Vector3.up * 0.5f;
                if (player.Prey && Now == Phase.Play)
                    m_Doomed.Add((null, player, HunterDeath.Dynamite));
                else
                {
                    player.Mover.Struck(way * (7f * player.Mover.Weight), player.At);
                    player.Mover.Stagger(2.5f);
                }
            }
            foreach (var door in Place.Doors)
                if (door.Shut && Vector3.Distance(door.Middle, at) < k_Blast)
                    door.Break(at, -1);
        }

        void Water(HunterPlayer player, float dt)
        {
            var at = player.At;
            var level = Place.WaterLevel;
            if (Place.Sheet == null || player.Ghost || at.x < Place.Water.min.x || at.x > Place.Water.max.x || at.z < Place.Water.min.z || at.z > Place.Water.max.z || at.y > level + 0.35f * player.Mover.Body.Size || at.y < Place.Water.min.y - 1f)
            {
                // A hop out of it doesn't dry anybody, and what swims there waits.
                if (player.Mover.Now == HunterMover.State.Ground || player.Ghost || player.Mover.Now == HunterMover.State.Held)
                    player.Wet = 0f;
                return;
            }
            if (player.Wet == 0f)
            {
                Heard?.Invoke(Cue.Splash, at, 1f, player);
                Hear(at, 16f, player);
                if (player.You && player.Prey)
                    Said?.Invoke("Out of the water!");
            }
            player.Wet += dt;
            player.Mover.Slowed *= 0.55f;
            if (player.Wet < 2f || !player.Prey || player.Fake || Now != Phase.Play || player.Mover.Now == HunterMover.State.Held)
                return;
            foreach (var one in m_Dying)
                if (one.Play.Kind == HunterDeath.Shark)
                    return;
            m_Doomed.Add((null, player, HunterDeath.Shark));
        }

        // ---- Powers ----

        // Between one change of the shapeshifter's and the next.
        const float k_Change = 26f;

        void Do(HunterPlayer player)
        {
            var mover = player.Mover;
            var look = player.Ask.Move.Look.normalized;
            var flat = Vector3.ProjectOnPlane(look, Vector3.up).normalized;
            if (player.Ghost)
                return;
            if (player.Helper)
            {
                HunterPlayer shown = null;
                var far = 22f;
                foreach (var other in Players)
                    if (other.Prey && !other.Fake && Vector3.Distance(other.At, player.At) is var d && d < far && Sees(player, other, 80f))
                        (shown, far) = (other, d);
                Sing(player, Cue.Shriek, 1f, 0f);
                player.Rest = 12f;
                if (shown == null)
                    return;
                shown.Marked = 4f;
                foreach (var other in Players)
                    if (other.IsBeast)
                        other.Brain.Told(shown);
                return;
            }
            if (Rule.Mode == HunterMode.Shapeshifter && player == Shifter)
            {
                if (Now != Phase.Play)
                    return;
                player.Rest = k_Change;
                if (player.IsBeast)
                {
                    player.Active = 0f;
                    Shrink(player);
                    player.Rest = k_Change;
                }
                else if (Closest(player, player.At, 1.9f, look, 0.3f) is { } friend)
                {
                    foreach (var other in Players)
                        other.Brain.Witness(player);
                    m_Doomed.Add((player, friend, HunterDeath.Shapeshifter));
                }
                else
                {
                    foreach (var other in Players)
                        other.Brain.Witness(player);
                    player.Monkey.LetGo(true);
                    Grow(player);
                }
                return;
            }
            if (player.IsBeast)
            {
                if (Now != Phase.Play || !s_Beasts.TryGetValue(player.Kind, out var beast))
                    return;
                player.Rest = beast.rest;
                switch (player.Kind)
                {
                    case "Grinner":
                        mover.Launch(flat * 9.5f + Vector3.up * 4.4f);
                        player.Active = 0.85f;
                        Heard?.Invoke(Cue.Pounce, player.At, 1f, player);
                        break;
                    case "Tinker":
                        player.Active = 4f;
                        mover.Working = true;
                        Heard?.Invoke(Cue.Saw, player.At, 1f, player);
                        break;
                    case "Crusher":
                        Heard?.Invoke(Cue.Slam, player.At, 1f, player);
                        HunterBlood.Now?.Blast(player.At + Vector3.down * mover.Body.Stand * 0.9f, 0.7f);
                        foreach (var other in Players)
                            if (other.Prey && other.Free && Mathf.Abs(other.At.y - player.At.y) < 1.6f && Vector3.Distance(other.At, player.At) < 5f && other.Mover.Now is HunterMover.State.Ground or HunterMover.State.Wall)
                                other.Mover.Struck(Vector3.ProjectOnPlane(other.At - player.At, Vector3.up).normalized * (3.5f * other.Mover.Weight) + Vector3.up * (4f * other.Mover.Weight), other.At + Vector3.down * 0.3f);
                        foreach (var door in Place.Doors)
                            if (door.Shut && Vector3.Distance(door.Middle, player.At) < 3f)
                                Batter(player, door, 3);
                        mover.Stagger(1.2f);
                        break;
                    case "Hook":
                        (player.Rope, player.RopeAt, player.RopeWay, player.Active) = (1, mover.Body.HeadAt, look, 0f);
                        player.Rest = 99f;
                        Heard?.Invoke(Cue.Rope, player.At, 1f, player);
                        break;
                    case "Climber":
                        if (!mover.Cling(mover.Now != HunterMover.State.Ceiling) && player.You)
                            Said?.Invoke("No ceiling to hold here");
                        break;
                    case "Bellows":
                        Heard?.Invoke(Cue.Shout, player.At, 1f, player);
                        player.Mouth = 1f;
                        foreach (var other in Players)
                            if (other.Prey && other.Free && Vector3.Distance(other.At, player.At) < 8f && Clear(player.At, other.At))
                                other.Mover.Struck((other.At - player.At).normalized * (7f * other.Mover.Weight) + Vector3.up * (2f * other.Mover.Weight), other.At);
                        Hear(player.At, 40f, player);
                        break;
                }
                return;
            }
            var (_, _, rest) = Powers[(int)player.Power];
            switch (player.Power)
            {
                case HunterPower.Spring:
                    mover.Launch(Vector3.up * 13f + Vector3.ClampMagnitude(player.Ask.Move.Way, 1f) * 6f);
                    Heard?.Invoke(Cue.Leap, player.At, 1f, player);
                    break;
                case HunterPower.Sticky:
                    if (mover.Now == HunterMover.State.Ceiling || !mover.Cling(true))
                    {
                        if (player.You)
                            Said?.Invoke("No ceiling to hold here");
                        return;
                    }
                    player.Active = 10f;
                    break;
                case HunterPower.Decoy:
                    Copy(player, flat);
                    player.Active = 0f;
                    break;
                case HunterPower.Mimic:
                    var at = Physics.Raycast(mover.Body.EyesAt, look, out var hit, 20f, HunterMover.Solid, QueryTriggerInteraction.Ignore) ? hit.point + hit.normal * 0.3f : mover.Body.EyesAt + look * 20f;
                    Heard?.Invoke(Cue.Shriek, at, 1f, null);
                    Hear(at, 24f, null);
                    break;
                case HunterPower.Smoke:
                    Clouds.Add(new Cloud { At = player.At + Vector3.up * 0.3f, Left = 7f });
                    Heard?.Invoke(Cue.Smoke, player.At, 1f, player);
                    break;
                case HunterPower.StrongArm:
                    player.Active = 8f;
                    Heard?.Invoke(Cue.Grab, player.At, 1f, player);
                    break;
                case HunterPower.Medic:
                    HunterPlayer held = null;
                    foreach (var by in Players)
                        if (by.Mover.Victim != null && by.IsBeast && Whose(by.Mover.Victim) is { } friend && friend != player && Vector3.Distance(friend.At, player.At) < 10f)
                        {
                            Loose(by, held = friend);
                            break;
                        }
                    if (held == null)
                    {
                        if (player.You)
                            Said?.Invoke("Nobody near is held");
                        return;
                    }
                    player.Points += 25f;
                    Heard?.Invoke(Cue.Heal, held.At, 1f, player);
                    break;
            }
            player.Rest = rest;
        }

        // Its time is over.
        void Spent(HunterPlayer player)
        {
            if (player.Fake)
                Vanish(player);
            else if (player.IsBeast && Rule.Mode == HunterMode.Shapeshifter)
            {
                Shrink(player);
                player.Rest = k_Change;
            }
            else if (player.IsBeast)
                player.Mover.Working = false;
            else if (player.Power == HunterPower.Sticky)
                player.Mover.Cling(false);
        }

        // What goes on for a while.
        void Going(HunterPlayer player, float dt)
        {
            var mover = player.Mover;
            player.Still = mover.Speed.magnitude < 0.5f && !player.Mover.Working ? player.Still + dt : 0f;
            if (!player.IsBeast)
                return;
            switch (player.Kind)
            {
                case "Grinner" when player.Active > 0f && Rule.Mode != HunterMode.Shapeshifter:
                    if (mover.Victim == null && Closest(player, player.At, 1.55f, mover.Speed, -0.2f) is { } caught)
                        (mover, player.Active) = (Take(player, caught), 0f);
                    break;
                case "Tinker" when mover.Working && player.Active < 3f:
                    var tip = player.At + Vector3.ProjectOnPlane(player.Ask.Move.Look, Vector3.up).normalized * 1.0f;
                    if (player.Cut <= 0f && Closest(player, tip, 1.15f, Vector3.zero, -1f) is { } sawn)
                    {
                        player.Cut = 0.8f;
                        if (!Finished(player, sawn))
                        {
                            sawn.Life.Hit(mover, sawn.At);
                            sawn.Mover.Struck((Vector3.ProjectOnPlane(sawn.At - player.At, Vector3.up).normalized + Vector3.up * 0.35f) * (6f * sawn.Mover.Weight), sawn.At);
                        }
                    }
                    foreach (var door in Place.Doors)
                        if (door.Shut && Vector3.Distance(door.Middle, player.At) < 2.4f)
                            Batter(player, door, 3);
                    break;
                case "Hook" when player.Rope > 0: Rope(player, dt); break;
                case "Climber" when mover.Now == HunterMover.State.Ceiling:
                    if (mover.Speed.magnitude > 1f && player.Cut <= 0f)
                    {
                        player.Cut = 0.45f;
                        Heard?.Invoke(Cue.Click, player.At, 0.7f, player);
                    }
                    break;
                case "Whisper":
                    player.Faded = Mathf.MoveTowards(player.Faded, player.Still > 0.6f && mover.Victim == null ? 1f : 0f, dt * (player.Still > 0.6f ? 0.8f : 3f));
                    mover.Body.Fade = 0.94f * player.Faded;
                    break;
            }
        }

        static HunterMover Take(HunterPlayer by, HunterPlayer prey)
        {
            by.Mover.Seize(prey.Mover);
            return by.Mover;
        }

        // Out, into something, and one of the two comes to the other.
        void Rope(HunterPlayer player, float dt)
        {
            var mover = player.Mover;
            var hand = mover.Body.Hands[mover.Body.Tool == HunterBody.Carries.Nothing ? 1 : 0].At;
            if (mover.Now is HunterMover.State.Tumble or HunterMover.State.Posed || mover.Stunned)
                player.Rope = 4;
            switch (player.Rope)
            {
                case 1:
                    // It stands still while it throws.
                    player.Ask.Move.Way = Vector3.zero;
                    var step = 30f * dt;
                    foreach (var other in Players)
                    {
                        if (!other.Prey || !other.Free || other.Mover.Now is HunterMover.State.Held)
                            continue;
                        var along = Mathf.Clamp(Vector3.Dot(other.At - player.RopeAt, player.RopeWay), 0f, step);
                        if (Vector3.Distance(player.RopeAt + player.RopeWay * along, other.At) > 0.55f)
                            continue;
                        (player.Roped, player.Rope, player.Active) = (other, 2, 0f);
                        Heard?.Invoke(Cue.Grab, other.At, 1f, player);
                        Sing(other, Cue.Shriek, 1f, 20f);
                        return;
                    }
                    if (Physics.Raycast(player.RopeAt, player.RopeWay, out var hit, step + 0.1f, HunterMover.Solid, QueryTriggerInteraction.Ignore) && hit.rigidbody == null)
                    {
                        (player.RopeAt, player.Rope, player.Hung) = (hit.point, Vector3.Distance(hit.point, player.At) > 3f ? 3 : 4, 1.2f);
                        Heard?.Invoke(Cue.Knock, hit.point, 0.8f, player);
                        return;
                    }
                    player.RopeAt += player.RopeWay * step;
                    if (Vector3.Distance(player.RopeAt, player.At) > k_HookFar)
                        player.Rope = 4;
                    break;
                case 2:
                    var prey = player.Roped;
                    if (prey == null || !prey.Prey || !prey.Free || prey.Mover.Now == HunterMover.State.Held)
                    {
                        player.Rope = 4;
                        break;
                    }
                    player.Ask.Move.Way = Vector3.zero;
                    player.RopeAt = prey.At;
                    var to = hand - prey.At;
                    if (to.magnitude < 1.4f)
                    {
                        Take(player, prey);
                        player.Rope = 4;
                        break;
                    }
                    if (prey.Mover.Now is not HunterMover.State.Tumble)
                        prey.Mover.Struck(to.normalized * (3f * prey.Mover.Weight), prey.At);
                    prey.Mover.Speed = to.normalized * 15f + Vector3.up * 1.2f;
                    break;
                case 3:
                    player.Hung -= dt;
                    var way = player.RopeAt - player.At;
                    if (way.magnitude < 1.9f || player.Hung <= 0f)
                    {
                        player.Rope = 4;
                        break;
                    }
                    if (mover.Now != HunterMover.State.Air)
                        mover.Launch(way.normalized * 14f + Vector3.up * 2f);
                    else
                        mover.Speed = way.normalized * 16f + Vector3.up * 0.8f;
                    break;
            }
            if (player.Rope != 4)
                return;
            (player.Rope, player.Roped, player.Rest) = (0, null, 3f);
        }

        // A copy that runs off screaming.
        void Copy(HunterPlayer of, Vector3 way)
        {
            HunterPlayer fake = null;
            foreach (var player in Players)
                if (player.Fake && player.Ghost)
                    fake = player;
            fake ??= Join(of.Fur, false, true);
            var floor = HunterPlace.Floor(of.At + Quaternion.Euler(0f, 90f, 0f) * way * 0.7f);
            fake.Fur = of.Fur;
            Bring(fake, floor, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, false);
            (fake.Ghost, fake.Name, fake.Active, fake.Monkey.Life.Unseen) = (false, of.Name, 6f, false);
            fake.Brain.Run(way);
            Sing(fake, Cue.Shriek, 1f, 20f);
        }

        void Vanish(HunterPlayer fake)
        {
            if (fake.Ghost)
                return;
            foreach (var by in Players)
                if (by.Mover.Victim == fake.Monkey)
                    by.Mover.LetGo(true);
            (fake.Ghost, fake.Active, fake.Monkey.Life.Unseen) = (true, 0f, true);
            fake.Monkey.Body.gameObject.SetActive(false);
            HunterBlood.Now?.Blast(fake.At, 0.9f);
            Heard?.Invoke(Cue.Smoke, fake.At, 0.8f, fake);
        }

        void Call(HunterPlayer player)
        {
            if (player.IsBeast)
            {
                // Its own bellow, if the last was long enough ago.
                if (Rule.Mode == HunterMode.Hunt && ToBellow < Between - 18f && ToBellow > Tell + 0.01f && Now == Phase.Play)
                {
                    ToBellow = Tell;
                    Heard?.Invoke(Cue.Warn, player.At, 1f, player);
                }
                else
                    Sing(player, Cue.Roar, 1f, 0f);
            }
            else if (player.Helper)
                Sing(player, Cue.Shriek, 0.7f, 0f);
            else
            {
                player.Mouth = 0.6f;
                Heard?.Invoke(Cue.Whistle, player.Mover.Body.HeadAt, 1f, player);
                Hear(player.At, 14f, player);
            }
        }
    }
}
