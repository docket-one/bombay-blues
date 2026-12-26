using System.Collections.Generic;
using BombayBlues.Input;
using CardboardXR.Hands;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BombayBlues.Experiences
{
    // From your hands, a controller, keys or the headset's one button to what your body does (docs/references/gilla.md,
    // "Buttons, settled"). Whatever was used last is in charge, so nothing has to be chosen.
    public sealed class HunterHands
    {
        public enum With { Hands, Pad, Keys, Button }

        // Turning by stick or swipe: a step, or without steps.
        public bool Smooth;
        public With Now { get; private set; } = With.Hands;
        // Degrees to turn you by, this frame.
        public float Turned { get; private set; }
        public bool Pause { get; private set; }

        const float k_Step = 30f;

        // One hand as the camera sees it, measured against your head and never against the building, which rushes past.
        sealed class Palm
        {
            // Fist, or fingers together: it holds on to what it has.
            public bool Seen, Fist, Grip;
            public int Result = -1;
            public float When, Fast;
            // Speed: over the last fifth of a second, not between two looks. Drawn: where the arm on screen is.
            public Vector3 At, Speed, Drawn;
            // Where it was, and the logarithm of how big it was in the picture.
            public readonly Vector4[] Been = new Vector4[k_Looks];
            // How high it was seen, degrees: right also when the distance isn't.
            public readonly Vector4[] High = new Vector4[k_Looks];
            public readonly float[] Times = new float[k_Looks];
            public int Count;
            // How far it came lately, for pulls: over a little longer.
            public Vector3 Drawing, Came;
            // Degrees a second it comes down, how many it did, and how straight, 0 to 1: a wrong guess jumps about.
            public float Falling, Fell, Straight, Opened = -9f, Still;
            public float Struck = -9f, Closed, OpenFor, Pulled = -9f, Pulling = -9f, Shut = -9f, Firm = -9f, Gripped = -9f;
            public Vector3 Up = Vector3.up, Point = Vector3.forward, Fingers;
            // How far below the middle of the camera's view, against how far off.
            public float Down;
            // The chance that it is a right hand, over several looks.
            public float Right = 0.5f;
        }
        readonly Palm[] m_Palms = { new(), new() };
        // Pulls, one after another: when the last one began, whether it was quick, and whether they follow each other.
        float m_Began = -9f, m_Quick = -9f;
        bool m_Rhythm, m_Full;
        float m_Go, m_Away = 99f, m_Held, m_Tap = -9f, m_Swiped = -9f, m_Snapped, m_Last;
        bool m_Pinched, m_Thumb;
        // The hand that holds something, and when it was last lost in the middle of a throw.
        Palm m_Holds;
        float m_Flew = -9f;
        float m_JumpFor, m_Swipe, m_Blew = -9f;
        // The arm a single hand moves; -1 while there are two, or none.
        int m_Side = -1;
        // Which of the two the camera follows is the left hand.
        int m_Left;
        // The screen was touched with a hand in view, or before the game began: a finger that only holds the phone.
        bool m_Resting;
        const int k_Looks = 12;

        public void Listen() => BBGestures.Started += Began;
        public void Deaf() => BBGestures.Started -= Began;

        void Began(int hand, BBGestures.Gesture what)
        {
            if (what == BBGestures.Gesture.DoublePinch)
                m_Pinched = true;
            else if (what == BBGestures.Gesture.ThumbsUp)
                m_Thumb = true;
        }

        // Nothing pressed before counts afterwards.
        public void Rest()
        {
            (m_Go, m_Held, m_JumpFor, m_Swipe, m_Resting) = (0f, 0f, 0f, 0f, true);
            m_Pinched = m_Thumb = false;
            (m_Holds, m_Flew) = (null, -9f);
            (m_Began, m_Quick, m_Rhythm) = (-9f, -9f, false);
            foreach (var palm in m_Palms)
                palm.Seen = false;
        }

        // `head`: your head; `still`: what turns and moves it, so hands can be measured apart from it.
        public HunterAsk Read(Transform head, Transform still, HunterMatch match, float dt)
        {
            (Turned, Pause) = (0f, false);
            var ask = new HunterAsk();
            ask.Move.Look = head.forward;
            var way = Vector2.zero;
            var you = match.You;
            var full = you.Mover.Thing != null || you.Mover.Victim != null;
            Hands(ref ask, ref way, head, still, match, dt);
            Pad(ref ask, ref way, dt);
            Keys(ref ask, ref way);
            if (Application.isMobilePlatform)
                Button(ref ask, ref way, match, full, dt);
            // One button throws what is held, and swings the tool when nothing is.
            ask.Move.Strike |= ask.Move.Throw && !full && you.IsBeast;
            ask.Move.Throw &= full;
            var flat = Mathf.Atan2(head.forward.x, head.forward.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(head.forward.y) > 0.98f)
                flat = head.eulerAngles.y;
            ask.Move.Yours = Application.isMobilePlatform && Now is With.Hands or With.Button || ask.Move.Left.Seen || ask.Move.Right.Seen;
            ask.Move.Way = Quaternion.Euler(0f, flat, 0f) * Vector3.ClampMagnitude(new Vector3(way.x, 0f, way.y), 1f);
            return ask;
        }

        // ---- A controller ----

        void Pad(ref HunterAsk ask, ref Vector2 way, float dt)
        {
            var pad = Gamepad.current;
            if (pad == null)
                return;
            Pause |= pad.startButton.wasPressedThisFrame;
            var stick = pad.leftStick.ReadValue();
            var turn = pad.rightStick.ReadValue().x;
            if (stick.magnitude > 0.2f || Mathf.Abs(turn) > 0.5f || pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed || pad.buttonNorth.isPressed || pad.rightShoulder.isPressed || pad.rightTrigger.isPressed || pad.leftShoulder.isPressed)
                Now = With.Pad;
            if (Now != With.Pad)
                return;
            way = stick.magnitude < 0.15f ? Vector2.zero : stick;
            ask.Move.Sprint = stick.magnitude > 0.8f;
            // Part of the way is quiet, but never slower than quiet is.
            if (way != Vector2.zero && !ask.Move.Sprint)
                way = way.normalized * Mathf.Lerp(0.5f, 1f, stick.magnitude / 0.8f);
            ask.Move.Jump |= pad.buttonSouth.isPressed;
            ask.Move.Grab |= pad.rightShoulder.isPressed;
            ask.Move.Throw |= pad.rightTrigger.ReadValue() > 0.5f;
            ask.Power |= pad.buttonWest.isPressed || pad.leftShoulder.isPressed;
            ask.Shake |= pad.buttonEast.isPressed;
            ask.Call |= pad.buttonNorth.isPressed;
            ask.Move.Cower |= pad.dpad.down.isPressed;
            if (Smooth)
                Turned += Mathf.Abs(turn) > 0.2f ? turn * 130f * dt : 0f;
            else if (Mathf.Abs(turn) > 0.6f)
            {
                if (m_Snapped <= 0f)
                    (Turned, m_Snapped) = (Turned + k_Step * Mathf.Sign(turn), 0.35f);
                m_Snapped -= dt;
            }
            else
                m_Snapped = 0f;
        }

        // ---- A keyboard and mouse ----

        void Keys(ref HunterAsk ask, ref Vector2 way)
        {
            var keys = Keyboard.current;
            if (keys == null)
                return;
            Pause |= keys.escapeKey.wasPressedThisFrame;
            var mouse = Mouse.current;
            if (keys.anyKey.isPressed || !Application.isMobilePlatform && mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.delta.ReadValue().sqrMagnitude > 4f))
                Now = With.Keys;
            if (Now != With.Keys)
                return;
            float Axis(UnityEngine.InputSystem.Controls.KeyControl less, UnityEngine.InputSystem.Controls.KeyControl more) => (more.isPressed ? 1f : 0f) - (less.isPressed ? 1f : 0f);
            way = Vector2.ClampMagnitude(new Vector2(Axis(keys.aKey, keys.dKey) + Axis(keys.leftArrowKey, keys.rightArrowKey), Axis(keys.sKey, keys.wKey) + Axis(keys.downArrowKey, keys.upArrowKey)), 1f);
            ask.Move.Sprint = !keys.leftCtrlKey.isPressed;
            ask.Move.Jump |= keys.spaceKey.isPressed;
            ask.Power |= keys.leftShiftKey.isPressed || keys.eKey.isPressed;
            ask.Shake |= keys.fKey.isPressed;
            ask.Call |= keys.qKey.isPressed;
            ask.Move.Cower |= keys.cKey.isPressed;
            if (Application.isMobilePlatform || mouse == null)
                return;
            ask.Move.Grab |= mouse.leftButton.isPressed;
            ask.Move.Throw |= mouse.rightButton.isPressed;
        }

        // ---- The headset's button, when nothing else is there ----

        // Hands come first: the screen counts after four seconds without one, and only for a new touch.
        bool Rests(bool down)
        {
            m_Resting = down && (m_Resting || m_Away < 4f);
            if (m_Resting || m_Away < 4f)
                m_Held = 0f;
            return m_Resting || m_Away < 4f;
        }

        void Button(ref HunterAsk ask, ref Vector2 way, HunterMatch match, bool full, float dt)
        {
            var press = Pointer.current?.press;
            if (press == null || Rests(press.isPressed))
                return;
            if (press.isPressed)
            {
                Now = With.Button;
                m_Held += dt;
                if (m_Held > 0.25f)
                    (way, ask.Move.Sprint) = (Vector2.up, true);
                return;
            }
            var tapped = m_Held > 0f && m_Held <= 0.25f;
            m_Held = 0f;
            if (Now != With.Button)
                return;
            // Two taps: your power. One: whatever fits.
            m_Last += dt;
            if (tapped && m_Last < 0.4f)
                ask.Power = true;
            else if (tapped)
            {
                var you = match.You;
                if (you.Mover.Now == HunterMover.State.Held)
                    ask.Shake = true;
                else if (full)
                    ask.Move.Throw = true;
                else if (match.Touches(you) != null || you.IsBeast && match.Near(you))
                    ask.Move.Grab = true;
                else
                    m_JumpFor = 0.2f;
            }
            if (tapped)
                m_Last = 0f;
            m_JumpFor -= dt;
            ask.Move.Jump |= m_JumpFor > 0f;
        }

        // ---- Your hands ----

        void Hands(ref HunterAsk ask, ref Vector2 way, Transform head, Transform still, HunterMatch match, float dt)
        {
            var you = match.You;
            var gestures = BBGestures.Instance;
            var now = Time.unscaledTime;
            if (gestures == null || gestures.Tracker == null)
                return;
            var ahead = still.InverseTransformDirection(head.forward);
            var facing = Quaternion.Euler(0f, -Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, 0f);
            var (any, nipped) = (false, false);
            var full = m_Full = you.Mover.Thing != null || you.Mover.Victim != null;
            for (var i = 0; i < 2; i++)
            {
                var palm = m_Palms[i];
                if (!gestures.IsTracking(i))
                {
                    // Through a short gap it stays as it was, but a pull is measured afresh: found again, it seems to be elsewhere.
                    palm.Count = 0;
                    if (palm.Seen && now - palm.When < 0.2f)
                        any = true;
                    else if (palm.Seen)
                        (palm.Seen, palm.Grip, Low) = (false, false, palm.Down < -0.3f ? Low + 1 : 0);
                    else
                        palm.Seen = palm.Grip = false;
                    continue;
                }
                any = true;
                var pinch = gestures.IsPinching(i);
                if (pinch || gestures.IsFist(i) || gestures.IsGrip(i) || Closed(palm))
                    palm.Gripped = now;
                var held = palm.Grip;
                palm.Grip = now - palm.Gripped < k_Blur;
                nipped |= pinch && !held;
                var hand = gestures.Tracker.Hands[i];
                Vector3 From(Vector3[] joints) => facing * (still.InverseTransformPoint((joints[0] + joints[5] + joints[9] + joints[13] + joints[17]) / 5f) - still.InverseTransformPoint(head.position));
                var live = From(hand.Joints);
                // Sideways and up at once; how far off is a guess, so that comes slowly.
                var near = Mathf.Lerp(palm.Drawn.z, live.z, 1f - Mathf.Exp(-9f * dt));
                var seen = head.InverseTransformPoint(hand.Joints[9]);
                palm.Down = seen.y / Mathf.Max(seen.z, 0.05f);
                palm.Drawn = palm.Seen ? Vector3.Lerp(palm.Drawn, live, 1f - Mathf.Exp(-60f * dt)) : live;
                if (palm.Seen)
                    palm.Drawn.z = near;
                if (palm.Seen && palm.Result == hand.ResultCount)
                    continue;
                var j = hand.ObservedJoints;
                Vector3 fingers = facing * still.InverseTransformDirection(j[9] - j[0]), across = facing * still.InverseTransformDirection(j[17] - j[5]);
                Judge(palm, m_Palms[1 - i], hand.HandednessScore, now);
                var back = palm.Right < 0.5f ? Vector3.Cross(across, fingers) : Vector3.Cross(fingers, across);
                if (back.sqrMagnitude > 1e-10f)
                    (palm.Up, palm.Point) = (back.normalized, fingers.normalized);
                palm.Fingers = palm.Seen ? Vector3.Lerp(palm.Fingers, Curl(j), 0.6f) : Curl(j);
                var open = Open(palm, now);
                See(palm, From(j), hand.ObservedAt, gestures.IsFist(i) || gestures.IsGrip(i) || Closed(palm), hand.ResultCount, Span(hand.ImageLandmarks));
                if (open && palm.Fist)
                    palm.Shut = now;
                Stroke(palm, m_Palms[1 - i], now);
            }
            m_Away = any ? 0f : m_Away + dt;
            m_Left = Left(m_Palms[0], m_Palms[1], m_Left);
            Palm left = m_Palms[m_Left], right = m_Palms[1 - m_Left];
            // The other hand may be holding the phone: everything can be done with one.
            var alone = left.Seen == right.Seen ? null : left.Seen ? left : right;
            m_Side = alone == null ? -1 : full && you.Mover.Body.Tool != HunterBody.Carries.Nothing ? you.Mover.Catch : alone == left ? 0 : 1;
            if (any && (left.Seen && left.Speed.magnitude > 0.5f || right.Seen && right.Speed.magnitude > 0.5f || m_Pinched || left.Fist || right.Fist))
                Now = With.Hands;
            m_Go = Mathf.Max(0f, m_Go - dt);
            m_JumpFor -= dt;
            if (Now != With.Hands)
            {
                m_Pinched = m_Thumb = false;
                return;
            }
            // Held still before the camera: stop.
            if (left.Seen && left.Still > k_Stop || right.Seen && right.Still > k_Stop)
                m_Go = Mathf.Min(m_Go, 0.2f);
            // The body makes the steps between two pulls. Full speed, unless they are all slow.
            if (m_Go > 0f)
                (ask.Move.Sprint, way) = (now - m_Quick < k_Next, Vector2.up * Mathf.Min(1f, m_Go / 0.2f));
            var running = m_Go > 0f && m_Rhythm;
            ask.Move.Jump = m_JumpFor > 0f;
            // Both before your face: down, and hide behind them.
            ask.Move.Cower = left.Seen && right.Seen && !left.Fist && !right.Fist && Shields(left) && Shields(right);
            // Two fists that hold nothing: struggle.
            var both = left.Seen && right.Seen && left.Fist && right.Fist;
            ask.Shake = both && !full && Mathf.Min(left.Closed, right.Closed) > 0.33f || alone is { Closed: > 0.12f } && you.Mover.Now == HunterMover.State.Held;
            (ask.Move.Left, ask.Move.Right) = alone == null ? (Shown(left, now), Shown(right, now)) : m_Side == 0 ? (Shown(alone, now), default) : (default, Shown(alone, now));
            // A tool sits in the right hand, so the left one takes; with nothing in the way, either does. Closing is what counts.
            var bare = you.Mover.Body.Tool == HunterBody.Carries.Nothing;
            ask.Move.Grab = !full && (alone != null ? Closing(alone, now) : Closing(left, now) || bare && Closing(right, now));
            // Many pinch at a thing instead: that will do, if there is one.
            // And a fist closed a little too soon takes hold as well, once something is there.
            var soon = alone != null ? StillShut(alone, now) : StillShut(left, now) || bare && StillShut(right, now);
            // Pulling along closes the hand at every step, so then it takes only what is there, and picks nothing up.
            var there = match.Touches(you) != null || you.IsBeast && match.Near(you);
            ask.Move.Grab = running ? ask.Move.Grab && there : ask.Move.Grab || !full && (nipped || soon) && (there || soon && you.Mover.Nearest(head.forward) != null);
            // Opened while it moves: thrown. Opened at rest it keeps hold, or a lost hand would drop everything.
            var take = alone ?? (you.Mover.Catch == 0 ? left : right);
            ask.Move.Throw = Throws(take, full, now);
            // A real blow: a fist swung hard. With somebody in your hand either fist will do.
            if (you.IsBeast && you.Mover.Thing == null && now - m_Blew > 0.55f && (!running || full || match.Near(you)) && (alone != null ? Swings(alone) : Swings(right) || (bare || full) && Swings(left)))
                (ask.Move.Strike, ask.Move.Swung, m_Blew) = (true, true, now);
            ask.Power = m_Pinched;
            ask.Call = m_Thumb;
            m_Pinched = m_Thumb = false;
            if (m_Swipe != 0f)
                (Turned, m_Swipe) = (Turned + m_Swipe, 0f);
        }

        // Which of the two is the left hand. Alone, it changes sides only when it is clear; together one is left and one is right,
        // and if both look alike, the one further left.
        static int Left(Palm a, Palm b, int was)
        {
            if (!a.Seen && !b.Seen)
                return was;
            if (a.Seen != b.Seen)
            {
                var (right, one) = (a.Seen ? a.Right : b.Right, a.Seen ? 0 : 1);
                return right > 0.62f ? 1 - one : right < 0.38f ? one : was;
            }
            var apart = a.Right - b.Right;
            if (Mathf.Abs(apart) > 0.25f)
                return apart < 0f ? 0 : 1;
            return Mathf.Abs(a.At.x - b.At.x) > 0.04f ? a.At.x < b.At.x ? 0 : 1 : was;
        }

        // One look near the edge of the picture can take a right hand for a left one, so several decide, and a hand that comes
        // back soon is the one that went.
        void Judge(Palm palm, Palm other, float right, float now)
        {
            if (!palm.Seen)
            {
                if (!other.Seen && now - m_LastSeen < 2f)
                    palm.Right = m_LastRight;
                else if (now - palm.When > 0.25f)
                    palm.Right = right;
            }
            palm.Right = Mathf.Lerp(palm.Right, right, 0.2f);
            (m_LastRight, m_LastSeen) = (palm.Right, now);
        }

        float m_LastRight, m_LastSeen = -9f;

        // A quick hand blurs: seen open for less than this, it is still closed.
        const float k_Blur = 0.1f;

        // It was open just now, also if the camera lost it while it closed.
        static bool Open(Palm palm, float now) => !palm.Fist && (palm.Seen || now - palm.When < 0.6f);

        static bool StillShut(Palm palm, float now) => palm.Seen && palm.Fist && now - palm.Shut is > 0.35f and < 0.9f;

        // Opened while it moves. A quick hand is easily lost in the middle of it: found again open, it has thrown too.
        bool Throws(Palm take, bool full, float now)
        {
            if (m_Holds is { Seen: false, Fast: > 0.7f })
                m_Flew = now;
            var thrown = full && take.Seen && !take.Grip && (m_Holds == take && take.Fast > 0.7f || now - m_Flew < 0.5f);
            m_Holds = take.Seen && take.Grip ? take : null;
            if (thrown || take.Seen && take.Grip)
                m_Flew = -9f;
            return thrown;
        }

        // From the moment it is seen to close, however long the camera took to look again.
        static bool Closing(Palm palm, float now) => palm.Seen && palm.Fist && now - palm.Shut < 0.12f;

        const float k_Blow = 0.9f;
        static bool Swings(Palm palm) => palm.Seen && palm.Fist && palm.Closed > 0.04f && Sure(palm.Speed).magnitude > k_Blow;

        static HunterMover.Real Shown(Palm palm, float now) => new()
        {
            Seen = palm.Seen, Fist = palm.Seen && palm.Fist, Pull = palm.Seen && now - palm.Pulled < 0.12f, Up = palm.Up, Point = palm.Point, Fingers = palm.Fingers,
            At = palm.Drawn,
        };

        static bool Shields(Palm palm) => palm.At.y > -0.16f && palm.At.magnitude < 0.36f && palm.Speed.magnitude < 0.5f;

        // Hands lost at the bottom of the camera's view, one after another: whoever plays should hold them higher.
        public int Low { get; private set; }
        public void Told() => Low = 0;

        // How far thumb, index finger and the rest are closed: how near their tips are to the wrist, against their knuckles.
        static Vector3 Curl(IReadOnlyList<Vector3> j)
        {
            float Of(int tip, int knuckle) => Mathf.InverseLerp(1.75f, 1.1f, Vector3.Distance(j[tip], j[0]) / Mathf.Max(Vector3.Distance(j[knuckle], j[0]), 1e-4f));
            var palm = Mathf.Max(Vector3.Distance(j[5], j[17]), 1e-4f);
            return new Vector3(Mathf.InverseLerp(1.1f, 0.5f, Vector3.Distance(j[4], j[9]) / palm), Of(8, 5), (Of(12, 9) + Of(16, 13) + Of(20, 17)) / 3f);
        }

        static bool Closed(Palm palm) => palm.Seen && palm.Fingers.y > 0.7f && palm.Fingers.z > 0.75f;

        // How big the palm is in the picture: from its wrist and the four knuckles.
        static readonly int[] s_Palm = { 0, 5, 9, 13, 17 };
        static float Span(IReadOnlyList<Vector2> points)
        {
            var sum = 0f;
            foreach (var a in s_Palm)
                foreach (var b in s_Palm)
                    sum += Vector2.Distance(points[a], points[b]);
            return Mathf.Max(sum, 1e-4f);
        }

        // How far off it is, is a guess that jumps. What comes nearer gets bigger in the picture too: only as far as that agrees
        // does it count. Half as much again is let through, for a palm that tilts as it comes.
        // And a hand low in the picture seems to drop when it only seems further off, so that goes the same way.
        static Vector3 Agreed(Vector4 speed, Vector3 at)
        {
            var grown = -1.5f * at.z * speed.w;
            var deep = speed.z * grown <= 0f ? 0f : Mathf.Sign(speed.z) * Mathf.Min(Mathf.Abs(speed.z), Mathf.Abs(grown));
            var off = (deep - speed.z) / Mathf.Max(at.z, 0.1f);
            return new Vector3(speed.x + at.x * off, speed.y + at.y * off, deep);
        }

        void See(Palm palm, Vector3 at, float when, bool fist, int result, float size)
        {
            var gap = when - palm.When;
            if (fist)
                palm.Firm = when;
            fist |= palm.Seen && palm.Fist && when - palm.Firm < k_Blur;
            if (!palm.Seen || gap > 0.25f)
                (palm.Speed, palm.Fast, palm.OpenFor, palm.Closed, palm.Count, palm.Drawing, palm.Came, palm.Falling, palm.Fell, palm.Still) = (Vector3.zero, 0f, 0f, 0f, 0, Vector3.zero, Vector3.zero, 0f, 0f, 0f);
            if (palm.Count == 0 || gap > 1e-3f)
            {
                (palm.Been[palm.Count % k_Looks], palm.Times[palm.Count % k_Looks]) = (new Vector4(at.x, at.y, at.z, Mathf.Log(size)), when);
                palm.High[palm.Count % k_Looks].x = Mathf.Asin(Mathf.Clamp(at.y / Mathf.Max(at.magnitude, 1e-3f), -1f, 1f)) * Mathf.Rad2Deg;
                palm.Count++;
            }
            if (palm.Seen && gap is > 1e-3f and <= 0.25f)
            {
                var (speed, _) = Slope(palm, palm.Been, when, 0.21f);
                var (drawn, span) = Slope(palm, palm.Been, when, 0.28f);
                var high = Slope(palm, palm.High, when, 0.28f).speed.x;
                (palm.Falling, palm.Fell, palm.Straight) = (-high, -high * span, Straight(palm, when, high, 0.28f));
                palm.Still = span > 0f && Mathf.Abs(high) < 15f && Sure(Agreed(speed, at)).magnitude < 0.25f ? palm.Still + gap : 0f;
                var drawing = Agreed(drawn, at);
                palm.Speed = Agreed(speed, at);
                (palm.Drawing, palm.Came) = (drawing, Sure(drawing) * span);
                palm.Fast = Mathf.Max(Sure(palm.Speed).magnitude, palm.Fast * Mathf.Exp(-2.2f * gap));
                palm.Closed = fist ? palm.Closed + gap : 0f;
                palm.OpenFor = fist ? 0f : palm.OpenFor + gap;
            }
            (palm.At, palm.When, palm.Fist, palm.Seen, palm.Result) = (at, when, fist, true, result);
        }

        // The line that fits the last looks best, three looks at least: one wrong look among them moves it little.
        static (Vector4 speed, float span) Slope(Palm palm, Vector4[] been, float when, float window)
        {
            var count = 0;
            while (count < Mathf.Min(palm.Count, k_Looks) && (count < 3 || when - palm.Times[(palm.Count - 1 - count) % k_Looks] <= window + 0.002f))
                count++;
            if (count < 3)
                return default;
            var (middle, mean) = (0f, Vector4.zero);
            for (var i = 0; i < count; i++)
                (middle, mean) = (middle + (palm.Times[(palm.Count - 1 - i) % k_Looks] - when) / count, mean + been[(palm.Count - 1 - i) % k_Looks] / count);
            var (sum, all) = (0f, Vector4.zero);
            for (var i = 0; i < count; i++)
            {
                var t = palm.Times[(palm.Count - 1 - i) % k_Looks] - when - middle;
                (sum, all) = (sum + t * t, all + (been[(palm.Count - 1 - i) % k_Looks] - mean) * t);
            }
            return (all / Mathf.Max(sum, 1e-6f), when - palm.Times[(palm.Count - count) % k_Looks]);
        }

        // How much of what the height did is that line.
        static float Straight(Palm palm, float when, float speed, float window)
        {
            var (count, middle, mean, all, line) = (0, 0f, 0f, 0f, 0f);
            while (count < Mathf.Min(palm.Count, k_Looks) && (count < 3 || when - palm.Times[(palm.Count - 1 - count) % k_Looks] <= window + 0.002f))
                count++;
            for (var i = 0; i < count; i++)
                (middle, mean) = (middle + (palm.Times[(palm.Count - 1 - i) % k_Looks] - when) / count, mean + palm.High[(palm.Count - 1 - i) % k_Looks].x / count);
            for (var i = 0; i < count; i++)
            {
                var (t, high) = (palm.Times[(palm.Count - 1 - i) % k_Looks] - when - middle, palm.High[(palm.Count - 1 - i) % k_Looks].x - mean);
                (all, line) = (all + high * high, line + speed * speed * t * t);
            }
            return line / Mathf.Max(all, 1e-6f);
        }

        // One camera sees sideways and up well, and only guesses how far off a hand is.
        const float k_Depth = 0.6f;
        const float k_Pull = 0.09f;
        static Vector3 Sure(Vector3 speed) => new(speed.x, speed.y, speed.z * k_Depth);

        // Seconds: until the next pull must come to be one of a row; how long one carries you, alone and in a row; to stand still.
        const float k_Next = 1.6f, k_One = 0.62f, k_Row = 1.1f, k_Stop = 0.45f;

        // An arm that comes down pulls the floor under you, with a hand that closes on the way as well: most people pull as if on
        // a rope. A fist that was closed before is a blow, not a step, unless it goes on like that or holds somebody.
        void Pull(Palm palm, float now)
        {
            var draw = Sure(palm.Drawing);
            var open = !palm.Fist && palm.OpenFor >= 0.05f && (draw.z < -0.25f || draw.y < -0.45f && draw.z < 0.1f) && -(palm.Came.y + palm.Came.z) > k_Pull;
            // The first one has to be clear, those that follow less so.
            var going = now - m_Began < k_Next;
            if (!open && (palm.Falling < 30f || palm.Fell < (going ? 7f : 10f) || palm.Straight < (going ? 0.7f : 0.85f)))
                return;
            // Both hands at once are one pull.
            if (now - palm.Pulling > 0.25f)
                (m_Rhythm, m_Began) = (going && (m_Rhythm || now - m_Began > 0.25f), now);
            palm.Pulling = now;
            if (!m_Rhythm && !m_Full && now - palm.Opened > 0.7f)
                return;
            if (palm.Falling > 45f || Sure(palm.Speed).magnitude > 0.5f)
                m_Quick = now;
            (m_Go, palm.Pulled) = (Mathf.Max(m_Go, m_Rhythm ? k_Row : k_One), now);
        }

        // What an open hand says by how it moves.
        void Stroke(Palm palm, Palm other, float now)
        {
            if (!palm.Fist)
                palm.Opened = now;
            if (palm.Fist || palm.OpenFor < 0.05f)
            {
                Pull(palm, now);
                return;
            }
            var speed = Sure(palm.Speed);
            if (Mathf.Abs(speed.x) > 0.95f && Mathf.Abs(speed.x) > 1.7f * new Vector2(speed.y, speed.z).magnitude && now - m_Swiped > 0.6f)
            {
                (m_Swiped, m_Swipe) = (now, k_Step * Mathf.Sign(speed.x));
                return;
            }
            // Both down at once, and hard: up you go.
            if (speed.y < -0.75f && speed.y < speed.z)
            {
                palm.Struck = now;
                if (now - other.Struck < 0.14f && now - m_Tap > 0.45f)
                    (m_JumpFor, m_Tap, m_Go) = (0.24f, now, Mathf.Max(m_Go, 0.4f));
            }
            // One hand flicked up does it as well, but not one that only goes back for the next pull.
            if (speed.y > (m_Go > 0f ? 1.2f : 0.9f) && speed.y > 1.6f * new Vector2(speed.x, speed.z).magnitude && now - palm.Pulled > 0.2f && now - m_Tap > 0.45f)
                (m_JumpFor, m_Tap) = (0.24f, now);
            Pull(palm, now);
        }
    }
}
