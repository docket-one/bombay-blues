using UnityEngine;

namespace BombayBlues.Experiences
{
    // Drives a car round: knows how fast each corner can be taken, looks ahead, brakes for it and feeds the power in.
    // Knows the car too: slower on worn tyres or with a broken wing, into the pits when it must, off the road when it is over.
    public sealed class CircuitPilot
    {
        readonly CircuitLine m_Line;
        readonly float[] m_Corner, m_Drop;   // what the car can do in each metre's bend; how steeply it falls there
        readonly float m_Grip;
        float[] m_Fast;
        public float Beside, Bold = 1f;      // metres off the racing line; how much of its own pace it uses
        public bool Held;                    // waiting on the grid or in the pits, brakes on, engine up
        public bool Shows;                   // hangs the tail out in corners
        public bool Pit;                     // comes in at the next chance
        public int Box = -1;                 // which one is theirs

        public CircuitPilot(CircuitLine line, float wet)
        {
            m_Line = line;
            var n = (int)line.Length;
            (m_Corner, m_Drop) = (new float[n], new float[n]);
            float grip = m_Grip = 1.62f * (1f - 0.46f * wet), down = 2.55f / 800f;
            Vector3 Along(float i) => line.Point(i, line.Line(i));
            for (var i = 0; i < n; i++)
            {
                // How hard the racing line bends here, and how much a dip presses the car down or a crest lifts it.
                Vector3 back = Along(i) - Along(i - 7f), on = Along(i + 7f) - Along(i);
                var bend = Mathf.Abs(Vector2.SignedAngle(new Vector2(back.x, back.z), new Vector2(on.x, on.z))) * Mathf.Deg2Rad * 2f / (back.magnitude + on.magnitude);
                var dip = (on.y / on.magnitude - back.y / back.magnitude) / 7f;
                var spare = bend - grip * Mathf.Min(down * 0.92f + dip, 0.0075f);
                m_Corner[i] = Mathf.Min(96f, spare <= 0.0004f ? 96f : Mathf.Sqrt(grip * 9.81f / spare));
            }
            for (var i = 0; i < n; i++)
                m_Drop[i] = 9.81f * (line.Height(i, 0f) - line.Height(i + 3f, 0f)) / 3f;
            Learn(1f);
        }

        // Another driver who has learnt the same circuit.
        public CircuitPilot(CircuitPilot like)
        {
            (m_Line, m_Corner, m_Drop, m_Grip) = (like.m_Line, like.m_Corner, like.m_Drop, like.m_Grip);
            Learn(1f);
        }

        // How good this driver is, 1 the best: slower through corners and earlier on the brakes, but flat out on a straight like
        // everybody else.
        public void Learn(float pace)
        {
            var n = m_Corner.Length;
            m_Fast = new float[n];
            for (var i = 0; i < n; i++)
                m_Fast[i] = m_Corner[i] >= 96f ? 96f : Mathf.Min(96f, m_Corner[i] * pace);
            const float down = 2.55f / 800f;
            for (var pass = 0; pass < 2; pass++)
                for (var i = n - 1; i >= 0; i--)
                {
                    var v = m_Fast[(i + 1) % n];
                    m_Fast[i] = Mathf.Min(m_Fast[i], Mathf.Sqrt(v * v + 2f * Mathf.Max(3f, 0.62f * pace * m_Grip * (9.81f + down * v * v) + 0.0011f * v * v - m_Drop[i])));
                }
        }

        public float Fast(float round) => m_Fast[(int)Mathf.Repeat(round, m_Fast.Length) % m_Fast.Length] * Bold;

        // What the bend itself allows here (m/s), braking for others apart.
        public float Corner(float round) => m_Corner[(int)Mathf.Repeat(round, m_Corner.Length) % m_Corner.Length];

        float m_Aside, m_Behind = 999f;      // metres moved over for others; the speed that keeps off the car in front

        readonly (float across, bool beside)[] m_Near = new (float, bool)[8];

        // The nearest lane clear of everyone close by: its own, or just past one of them on either side. Never through a car
        // alongside, and rather not across the nose of one in front.
        float Lane(float now, float own, int many)
        {
            float best = now, least = 999f;
            for (var k = -1; k < many * 2; k++)
            {
                var lane = k < 0 ? own : m_Near[k / 2].across + (k % 2 == 0 ? -3.1f : 3.1f);
                if (Mathf.Abs(lane) > 5.2f)
                    continue;
                float cost = Mathf.Abs(lane - now) + 0.3f * Mathf.Abs(lane - own);
                for (var i = 0; i < many; i++)
                {
                    var (across, beside) = m_Near[i];
                    if (Mathf.Abs(lane - across) < 3f)
                        cost += 100f;
                    if (Mathf.Abs(now - across) > 0.4f && (lane - across) * (now - across) < 0f)
                        cost += beside ? 100f : 1.5f;
                }
                if (cost < least)
                    (best, least) = (lane, cost);
            }
            return least < 100f ? best : now;
        }

        // Looks at the others: pulls out to pass, leaves room alongside, and lifts rather than run into someone.
        public void Mind(CircuitCar me, CircuitCar[] all, float seconds)
        {
            var own = m_Line.Line(me.Round) + Beside;
            float aside = 0f, half = m_Line.Length * 0.5f, reach = 14f + me.Speed * 1.1f;
            m_Behind = 999f;
            var pitted = m_Line.InPits(me.Round, me.Across);
            var coming = pitted || Pit && Mathf.Repeat(me.Round - m_Line.PitIn + 90f, half * 2f) < 90f + CircuitLine.PitRamp;
            var many = 0;
            foreach (var other in all)
            {
                if (other == me || other == null || other.Gone || Bold > 1.2f)
                    continue;
                var gap = Mathf.Repeat(other.Round - me.Round + half, half * 2f) - half;
                if (gap > reach || gap < -8f || !coming && m_Line.InPits(other.Round, other.Across))
                    continue;
                float side = other.Across - me.Across, closing = me.Speed - (other.Reverse ? -other.Speed : other.Speed);
                if (coming)
                {
                    // One behind the other on the way in, whatever is in front.
                    if (gap > 0f && Mathf.Abs(side) < (pitted ? 2.6f : 5f))
                        m_Behind = Mathf.Min(m_Behind, Mathf.Sqrt(other.Speed * other.Speed + 12f * Mathf.Max(gap - 9f, 0f)) - Mathf.Max(0f, 8f - gap));
                    continue;
                }
                // Backing towards you: as good as standing.
                var pace = other.Reverse ? 0f : other.Speed;
                bool beside = Mathf.Abs(gap) < 6.4f, nearing = gap > 0f && gap < 9f + Mathf.Max(closing, 0f) * 1.8f + me.Speed * 0.12f;
                if (!beside && !nearing || Mathf.Abs(side) > 7f)
                    continue;
                var quicker = Fast(me.Round + me.Speed * 0.3f) > pace + 1.5f;
                if ((beside || quicker || Mathf.Abs(side) < 2.4f) && many < m_Near.Length)
                    m_Near[many++] = (other.Across, beside);
                // Half a length back in a corner, give way.
                if (beside && gap > 1.5f && Mathf.Abs(side) < 2.4f)
                    m_Behind = Mathf.Min(m_Behind, pace - 1.5f);
                else if (!beside && Mathf.Abs(side) < 2.1f)
                    m_Behind = Mathf.Min(m_Behind, Mathf.Min(pace + Mathf.Max((gap - 7.5f) * 0.8f, -5f), Mathf.Sqrt(pace * pace + 26f * Mathf.Max(gap - 7.5f, 0f))));
            }
            if (many > 0)
                aside = Lane(me.Across, own, many) - own;
            m_Aside = Mathf.MoveTowards(m_Aside, Mathf.Clamp(aside, -7f, 7f), seconds * 3.4f);
            // Stopped right behind a car that isn't going anywhere, there is no room to steer round it: it edges out sideways
            // at a walk, unless somebody stands there. Without this the whole field queued behind one broken car.
            if (coming || Held || me.Out || me.Speed > 3f || m_Behind > 2f || Mathf.Abs(own + aside - me.Across) < 0.2f)
                return;
            var way = Mathf.Sign(own + aside - me.Across);
            foreach (var other in all)
                if (other != me && other != null && !other.Gone && Mathf.Abs(Mathf.Repeat(other.Round - me.Round + half, half * 2f) - half) < 5.6f
                    && (other.Across - me.Across) * way is > 0f and < 2.6f)
                    return;
            me.Edge(way * 1.6f * seconds);
        }

        // On the way in and out of the pits: how far across to be, and no faster than this. False: stay on the road.
        public bool PitWay(float round, bool stopped, out float across, out float speed)
        {
            (across, speed) = (0f, 999f);
            var s = Mathf.Repeat(round - m_Line.PitIn + 260f, m_Line.Length) - 260f;
            if (s > m_Line.PitLong + 40f)
                return false;
            float lane = -(m_Line.Base + CircuitLine.PitLane), box = -(m_Line.Base + CircuitLine.PitStand);
            var ramp = CircuitLine.PitRamp;
            if (s < 0f)
                across = Mathf.Lerp(m_Line.Line(round), -5.2f, Mathf.InverseLerp(-140f, -40f, s));
            else if (s < ramp)
                across = Mathf.Lerp(-5.2f, lane, Mathf.SmoothStep(0f, 1f, s / (ramp - 6f)));
            else if (s < m_Line.PitLong - ramp)
                across = lane;
            else
                across = Mathf.Lerp(lane, -5.2f, Mathf.SmoothStep(0f, 1f, (s - (m_Line.PitLong - ramp) - 4f) / (ramp - 8f)));
            if (s < m_Line.PitLong - ramp)
                speed = s > ramp - 8f ? 21.6f : Mathf.Sqrt(21.6f * 21.6f + 2f * 9f * (ramp - 8f - s));
            if (stopped || Box < 0)
                return true;
            var left = m_Line.Box(Box) - round;
            left = Mathf.Repeat(left + m_Line.Length / 2f, m_Line.Length) - m_Line.Length / 2f;
            if (left > -3f && left < 20f)
                across = Mathf.Lerp(box, lane, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 19f, left)));
            // The last two metres at a crawl, so it stops where the crew kneels.
            if (left > -3f)
                speed = Mathf.Min(speed, left < 0.25f ? 0f : Mathf.Sqrt(2f * 5f * Mathf.Max(left - 0.4f, 0f)) + 0.7f);
            return true;
        }

        // been: this visit's stop is done.
        public bool Been;

        public void Drive(CircuitCar car)
        {
            if (Held)
            {
                (car.Steer, car.Brake, car.Throttle, car.Drifting) = (0f, 1f, 0.7f, false);
                return;
            }
            car.Hand = null;
            var look = 7f + car.Speed * 0.36f;
            var pitting = false;
            float across = 0f, slow = 999f;
            if (Pit || Been)
            {
                pitting = PitWay(car.Round + look, Been, out across, out _) && PitWay(car.Round, Been, out _, out slow);
                // In the pits aim nearer, so the car really gets over to its box.
                if (pitting && m_Line.InPits(car.Round, car.Across))
                {
                    look = 4f + car.Speed * 0.28f;
                    PitWay(car.Round + look, Been, out across, out _);
                }
            }
            car.Limiter = pitting && m_Line.InPits(car.Round, car.Across) && m_Line.Parted(car.Round);
            if (!pitting)
                across = Mathf.Clamp(m_Line.Line(car.Round + look) + Beside + m_Aside, -5.2f, 5.2f);
            else if (m_Line.Pits(car.Round) < 0f)
                across = Mathf.Clamp(across + m_Aside, -5.6f, 5.6f);
            // It is over: off to the right and stop.
            var over1 = car.Out || car.Fire > 0f && !(Pit && m_Line.Pits(car.Round) >= 0f);
            if (over1)
                (across, slow) = (m_Line.Base - 2.6f, car.Fire > 0.25f || Mathf.Abs(car.Across) > m_Line.Base - 4.5f || car.Out ? 0f : 14f);
            var to = m_Line.Point(car.Round + look, across) - car.At;
            float ahead = Vector3.Dot(to, car.Ahead), side = Vector3.Dot(to, car.Right);
            var bend = 2f * side / Mathf.Max(ahead * ahead + side * side, 1f);
            var most = Mathf.Lerp(0.36f, 0.075f, Mathf.InverseLerp(8f, 80f, car.Speed));
            // Once out, the tail stays out until the corner is behind.
            var corner = 0f;
            for (var k = car.Drifting ? -12f : 4f; k <= 26f; k += 6f)
                corner = Mathf.Max(corner, Mathf.Abs(m_Line.Bend(car.Round + k)));
            car.Drifting = Shows && corner > (car.Drifting ? 0.006f : 0.0085f) && car.Speed is > 12f and < 66f && Mathf.Abs(car.Across) < 6.4f;
            car.Steer = Mathf.Clamp((bend * 3.6f * (1f + car.Speed * car.Speed * 0.00012f) - car.Turning * 0.01f) / most, -1f, 1f);
            var able = Mathf.Sqrt(Mathf.Clamp(car.Able, 0.15f, 1.1f));
            var may = Fast(car.Round + car.Speed * 0.05f) * able * (Shows ? 0.655f - 0.085f * car.Wet - 0.16f * Mathf.InverseLerp(2.2f, 5.5f, Mathf.Abs(car.Across)) : 1f);
            // Off the racing line a bend is tighter: lift, or run out of road.
            if (!Shows && may < 80f * Bold)
                may *= 1f - 0.016f * Mathf.Clamp(Mathf.Abs(car.Across - m_Line.Line(car.Round)) - 1.5f, 0f, 9f);
            var over = car.Speed - Mathf.Min(slow, Mathf.Min(m_Behind, may));
            car.Brake = car.Drifting ? Mathf.Clamp01(over * 0.10f) : Mathf.Clamp01(over * (slow < 5f ? 0.8f : 0.35f));
            car.Throttle = over > 0f ? 0f : Mathf.Clamp01(-over * 0.45f + 0.12f) * (1f - 0.55f * Mathf.InverseLerp(0.5f, 1f, Mathf.Abs(car.Steer)));
            // A hot engine is nursed: a lift on the straights cools it.
            if (car.Hot > 124f && !pitting)
                car.Throttle *= 0.7f;
            // A sliding car has less to turn with, so the power waits for the corner to open.
            if (car.Drifting)
                car.Throttle = Mathf.Max(Mathf.Min(car.Throttle, 0.75f), over > 1f ? 0.15f : 0.45f);
        }
    }
}
