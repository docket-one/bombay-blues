using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BombayBlues.Experiences;
using UnityEngine;
using Cue = BombayBlues.Experiences.HunterMatch.Cue;
using Phase = BombayBlues.Experiences.HunterMatch.Phase;

namespace ProjectBootstrap
{
    // The camera crew for Hunter Inbound's opening trailer. Nothing is staged: it follows real matches (-do film,
    // filmnight) and films whatever a trailer wants when it happens, with the sounds that went with it. -do cast shows
    // the monsters one by one. tools/art/hunter/make_trailer.py cuts it together.
    internal static partial class HunterPlay
    {
        sealed class Shot
        {
            public string Name;
            public int Long, Most;
            // Where to stand, and what to look at; null when there is nothing to film.
            public System.Func<HunterMatch, (Vector3 at, Vector3 to)?> See;
            public System.Func<HunterMatch, bool> When;
        }

        static List<Shot> s_Shots;
        static readonly Dictionary<string, int> s_Taken = new();
        static Shot s_Now;
        static string s_Take;
        static int s_Frame, s_Wait;
        static Vector3 s_At, s_To, s_Side;
        static HunterPlayer s_Prey, s_Beast;
        static StreamWriter s_Heard;
        static bool s_Glass;

        static Vector3 Up(float high) => Vector3.up * high;
        static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

        static void Crew()
        {
            s_Heard = new StreamWriter(Path.Combine(s_Folder, "heard.csv")) { AutoFlush = true };
            s_Game.Match.Heard += (cue, at, force, by) =>
            {
                if (s_Now != null)
                    s_Heard.WriteLine(string.Join(",", s_Take, s_Frame, cue, (cue is Cue.Tick or Cue.Warn ? 0f : Vector3.Distance(at, s_Camera.transform.position)).ToString("F2", CultureInfo.InvariantCulture), force.ToString("F2", CultureInfo.InvariantCulture), by == null ? 0 : by.Mover.Body.Size.ToString("F2", CultureInfo.InvariantCulture)));
            };
            s_Shots = new()
            {
                new Shot { Name = "gather", Long = 110, Most = 1, When = match => match.Now == Phase.Gather && match.Clock > 1f, See = match => (match.Place.Gather + Quaternion.Euler(0f, 150f + s_Frame * 0.45f, 0f) * new Vector3(0f, 1.25f, 4.1f), match.Place.Gather + Up(0.75f)) },
                new Shot { Name = "turn", Long = 118, Most = 1, When = match => match.Now == Phase.Turn && Find(match.Players.FirstOrDefault(one => one.Chosen), null), See = _ => (s_Prey.At + s_Side * (3.3f - s_Frame * 0.006f) + Up(0.35f), s_Prey.Mover.Body.HeadAt + Up(-0.1f)) },
                new Shot { Name = "chase", Long = 90, Most = 6, When = match => Chase(match, 6f), See = _ => s_Prey.Prey ? (s_Prey.At + Flat(s_Prey.Mover.Speed).normalized * 2.5f + s_Side * 0.7f + Up(0.35f), Vector3.Lerp(s_Prey.Mover.Body.HeadAt, s_Beast.Mover.Body.HeadAt, 0.35f)) : null },
                new Shot { Name = "fear", Long = 72, Most = 5, When = match => Near(match, 7f), See = _ => s_Prey.Prey ? (s_Prey.Mover.Body.HeadAt + s_Prey.Mover.Body.HeadTurn * new Vector3(0.18f, 0.02f, 1.05f), s_Prey.Mover.Body.HeadAt) : null },
                new Shot { Name = "grab", Long = 44, Most = 4, When = match => match.Now == Phase.Play && match.Players.FirstOrDefault(one => one.IsBeast && one.Mover.Victim != null) is { } by && Find(match.Players.FirstOrDefault(one => one.Mover == by.Mover.Victim), by), See = _ => (Vector3.Lerp(s_Prey.At, s_Beast.At, 0.5f) + s_Side * 2.7f + Up(0.5f), Vector3.Lerp(s_Prey.Mover.Body.HeadAt, s_Beast.Mover.Body.HeadAt, 0.55f)) },
                new Shot { Name = "glass", Long = 88, Most = 1, When = match => match.Ping.Left > 3f && Find(match.Players.FirstOrDefault(one => one.Prey && !one.You), null), See = _ => (s_Prey.Mover.Body.EyesAt + Up(0.5f) - s_Side * 1.2f, s_Prey.Mover.Body.EyesAt + s_Side * 3f) },
                new Shot { Name = "leap", Long = 66, Most = 4, When = match => match.Now == Phase.Play && Find(match.Players.FirstOrDefault(one => one.Prey && one.Mover.Now == HunterMover.State.Wall), null), See = _ => (s_Prey.At + s_Side * 3.2f + Up(-0.2f), s_Prey.At) },
                new Shot { Name = "out", Long = 80, Most = 1, When = match => match.Open && Find(match.Players.Where(one => one.Prey).OrderBy(one => Vector3.Distance(one.At, match.Place.Exit.center)).FirstOrDefault(), null) && Vector3.Distance(s_Prey.At, match.Place.Exit.center) < 8f, See = match => (match.Place.Exit.center + new Vector3(2.6f, 0.2f, 7.5f), match.Place.Exit.center) },
                new Shot { Name = "stare", Long = 70, Most = 3, When = match => match.Now == Phase.Play && Find(match.Players.FirstOrDefault(one => one.IsBeast && one.Free && one.Mover.Speed.magnitude > 5f), null), See = _ => (s_Prey.At + Flat(s_Prey.Mover.Speed).normalized * 3.4f + s_Side * 0.3f + Up(0.1f), s_Prey.Mover.Body.HeadAt) },
            };
        }

        // Somebody to film, from a side with room for the camera.
        static bool Find(HunterPlayer prey, HunterPlayer beast)
        {
            if (prey == null)
                return false;
            (s_Prey, s_Beast) = (prey, beast);
            var ahead = Quaternion.Euler(0f, prey.Mover.Yaw, 0f) * Vector3.forward;
            var best = 0f;
            foreach (var turn in new[] { 0f, 30f, -30f, 65f, -65f, 100f, -100f, 180f })
            {
                var way = Quaternion.Euler(0f, turn, 0f) * ahead;
                var room = Physics.SphereCast(prey.At + Up(0.3f), 0.25f, way, out var hit, 5f, HunterMover.Solid, QueryTriggerInteraction.Ignore) ? hit.distance : 5f;
                if (room > best + 0.8f)
                    (best, s_Side) = (room, way);
            }
            return best > 1.6f;
        }

        static bool Chase(HunterMatch match, float far) => match.Now == Phase.Play && (from prey in match.Players
            from beast in match.Players
            where prey.Prey && prey.Free && !prey.Fake && beast.IsBeast && beast.Free && prey.Mover.Speed.magnitude > 6f && beast.Mover.Speed.magnitude > 5f
            let d = Vector3.Distance(prey.At, beast.At)
            where d < far && d > 1.6f && Mathf.Abs(prey.At.y - beast.At.y) < 1.4f && Vector3.Dot(Flat(prey.Mover.Speed).normalized, Flat(prey.At - beast.At).normalized) > 0.75f && !Physics.Linecast(prey.At, beast.At, HunterMover.Solid, QueryTriggerInteraction.Ignore)
            orderby d
            select (prey, beast)).FirstOrDefault() is { prey: not null } pair && Find(pair.prey, pair.beast) && !Physics.Raycast(pair.prey.At, Flat(pair.prey.Mover.Speed).normalized, 4f, HunterMover.Solid, QueryTriggerInteraction.Ignore);

        static bool Near(HunterMatch match, float far) => match.Now == Phase.Play && (from prey in match.Players
            from beast in match.Players
            where prey.Prey && prey.Free && !prey.Fake && beast.IsBeast && prey.Mover.Speed.magnitude < 3f && Vector3.Distance(prey.At, beast.At) < far
            select prey).FirstOrDefault() is { } one && Find(one, null);

        static void Follow(HunterMatch match)
        {
            foreach (var player in match.Players)
            {
                player.Monkey.Body.Own = false;
                foreach (var mover in new[] { player.Monkey, player.Beast })
                    if (mover != null && mover.Body.gameObject.activeSelf)
                        mover.Body.Detail(0);
            }
            if (s_Wait > 0)
                s_Wait--;
            if (s_Now == null && s_Wait == 0)
                foreach (var shot in s_Shots)
                    if (s_Taken.GetValueOrDefault(shot.Name) < shot.Most && shot.When(match))
                    {
                        s_Taken[shot.Name] = s_Taken.GetValueOrDefault(shot.Name) + 1;
                        (s_Now, s_Frame, s_Take) = (shot, 0, $"{shot.Name}{s_Taken[shot.Name]}");
                        Directory.CreateDirectory(Path.Combine(s_Folder, s_Take));
                        break;
                    }
            if (s_Now == null)
                return;
            if (s_Now.See(match) is { } see)
            {
                // It stays in the room, and it has some weight.
                var from = s_Prey != null && s_Now.Name is not ("gather" or "out") ? s_Prey.At + Up(0.3f) : see.to;
                var way = see.at - from;
                if (Physics.SphereCast(from, 0.18f, way.normalized, out var hit, way.magnitude, HunterMover.Solid, QueryTriggerInteraction.Ignore))
                    see.at = from + way.normalized * Mathf.Max(0.3f, hit.distance - 0.1f);
                var ease = s_Frame == 0 ? 1f : 1f - Mathf.Exp(-(s_Now.Name is "chase" or "stare" ? 9f : 7f) / k_Rate);
                (s_At, s_To) = (Vector3.Lerp(s_At, see.at, ease), Vector3.Lerp(s_To, see.to, ease));
            }
            Picture($"{s_Take}/{s_Frame:0000}", s_At, s_To, s_Now.Name is "fear" ? 38f : 58f);
            if (++s_Frame >= s_Now.Long)
                (s_Now, s_Wait) = (null, 24);
        }

        static void Picture(string name, Vector3 at, Vector3 to, float wide)
        {
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                canvas.enabled = false;
            Get<Renderer>("m_Vignette").enabled = false;
            Shader.SetGlobalVector("_HunterView", Vector4.zero);
            HunterBlood.Now?.Draw(at);
            var parent = s_Camera.transform.parent;
            s_Camera.transform.SetParent(null, true);
            s_Camera.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
            s_Camera.fieldOfView = wide;
            Snap(name);
            s_Camera.transform.SetParent(parent, true);
        }

        // ---- The monsters, one by one ----

        static HunterMover s_Star;

        static void Parade()
        {
            const int each = 30;
            var all = HunterCast.Monsters.Concat(HunterCast.Night).ToArray();
            var (which, frame) = ((s_Tick - 1) / each, (s_Tick - 1) % each);
            InputSystemIdle();
            if (which >= all.Length)
            {
                Leave(0);
                return;
            }
            var place = Get<HunterPlace[]>("m_Places")[0];
            var floor = new Vector3(0f, 0f, 11f);
            if (frame == 0)
            {
                if (s_Star != null)
                    Object.Destroy(s_Star.Body.gameObject);
                foreach (var actor in Get<List<HunterMover>>("m_Actors"))
                    actor.Body.gameObject.SetActive(false);
                s_Star = new HunterMover(Get<HunterCast>("m_Cast").Monster(all[which], place.transform.parent), HunterPlace.Floor(place.transform.TransformPoint(floor)), 180f);   // before the seats, the screen far behind it
                new HunterLife(s_Star).Directed = true;
                Directory.CreateDirectory(Path.Combine(s_Folder, all[which]));
            }
            var body = s_Star.Body;
            body.Detail(0);
            var head = body.HeadAt;
            var eye = new Vector3(head.x + 0.25f * body.Size, Mathf.Max(0.35f, head.y - 0.25f * body.Size), head.z - (1.2f - 0.014f * frame) * body.Size);
            body.Face.Now = frame < 10 ? HunterFace.Mood.Hungry : HunterFace.Mood.Angry;
            body.Face.Voice = frame < 10 ? 0f : 0.7f + 0.3f * Mathf.Sin(frame * 0.9f);
            s_Star.Step(new HunterMover.Wish { Look = (eye - body.EyesAt).normalized }, 1f / k_Rate);
            body.Step(1f / k_Rate);
            Picture($"{all[which]}/{frame:0000}", eye, head + Up(0.05f * body.Size), 50f);
        }

        static void InputSystemIdle() => UnityEngine.InputSystem.InputSystem.QueueStateEvent(s_Pad, new UnityEngine.InputSystem.LowLevel.GamepadState());
    }
}
