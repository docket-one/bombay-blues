using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // What a driver who doesn't know the circuit needs told: its bends, the next one, how fast to take it and when to brake,
    // and where anything is on the map. It only tells; nothing here touches the car.
    public sealed class CircuitAhead
    {
        // To: metres round, may run past the start line. Turn: degrees, right positive. Speed: m/s for a whole car.
        public struct Curve { public float From, To, Turn, Speed; }
        public enum Call { Clear, Soon, Brake }

        // How good a driver the advice is for, 1 the best: quicker than most rivals, and with something left for a mistake.
        public const float Pace = 0.85f;
        const float k_Least = 1f / 450f, k_Flat = 95f;     // bends gentler than this are straight; from this speed on (m/s) nobody lifts
        public const float Slow = 130f / 3.6f, Middling = 220f / 3.6f;

        public readonly List<Curve> Curves = new();
        public readonly float Wide;                        // metres across the map's longer side
        readonly CircuitLine m_Line;
        readonly CircuitPilot m_Good;
        readonly Vector2 m_Centre;
        bool m_Braking;

        public Call Now { get; private set; }
        public Curve Next { get; private set; }            // the one to think of now
        public Curve? Then { get; private set; }           // another right behind it
        public float Left { get; private set; }            // metres to it, 0 inside it
        public float Speed { get; private set; }           // to take it at, as this car is
        public bool Flat { get; private set; }             // no need to lift

        public CircuitAhead(CircuitLine line, float wet)
        {
            m_Line = line;
            m_Good = new CircuitPilot(line, wet);
            m_Good.Learn(Pace);
            Vector2 low = Vector2.one * 9999f, high = -low;
            for (var s = 0f; s < line.Length; s += 5f)
            {
                var p = line.Middle(s);
                (low, high) = (Vector2.Min(low, new Vector2(p.x, p.z)), Vector2.Max(high, new Vector2(p.x, p.z)));
            }
            (m_Centre, Wide) = ((low + high) / 2f, Mathf.Max(high.x - low.x, high.y - low.y));
            Find();
        }

        // Every stretch that turns one way, from the first straight on, so none is cut in two by the start line.
        void Find()
        {
            const float step = 2f;
            var start = 0f;
            while (Mathf.Abs(m_Line.Bend(start)) > k_Least)
                start += step;
            var from = -1f;
            float turn = 0f, end = 0f;
            void Close()
            {
                if (from >= 0f && Mathf.Abs(turn) > 9f)
                {
                    var slow = k_Flat;
                    for (var s = from; s <= end; s += step)
                        slow = Mathf.Min(slow, m_Good.Corner(s) is var most && most >= k_Flat ? k_Flat : most * Pace);
                    var begin = Mathf.Repeat(from, m_Line.Length);
                    Curves.Add(new Curve { From = begin, To = begin + end - from, Turn = turn, Speed = slow });
                }
                (from, turn) = (-1f, 0f);
            }
            for (var s = start; s < start + m_Line.Length; s += step)
            {
                var bend = m_Line.Bend(s);
                if (Mathf.Abs(bend) < k_Least)
                {
                    // Straight for a moment is still the same bend.
                    if (from >= 0f && s - end > 14f)
                        Close();
                    continue;
                }
                if (from >= 0f && bend * turn < 0f)
                    Close();
                if (from < 0f)
                    from = s;
                turn += bend * step * Mathf.Rad2Deg;
                end = s;
            }
            Close();
            Curves.Sort((a, b) => a.From.CompareTo(b.From));
        }

        // On a square map, -0.5 .. 0.5 across its longer side.
        public Vector2 Spot(Vector3 at) => (new Vector2(at.x, at.z) - m_Centre) / Wide;

        // How slow it is at this point of the road: 0 not worth a colour, 1 a middling bend, 2 a slow one.
        public int Colour(float round)
        {
            foreach (var curve in Curves)
                if (Mathf.Repeat(round - curve.From, m_Line.Length) <= curve.To - curve.From)
                    return curve.Speed < Slow ? 2 : curve.Speed < Middling ? 1 : 0;
            return 0;
        }

        float Until(in Curve curve, float round) => Mathf.Repeat(curve.From - round, m_Line.Length);

        // Which bend you are in the first half of, else the next to come.
        int First(float round)
        {
            var (best, least) = (0, float.MaxValue);
            for (var i = 0; i < Curves.Count; i++)
            {
                var left = Until(Curves[i], round);
                if (Mathf.Repeat(round - Curves[i].From, m_Line.Length) < 0.6f * (Curves[i].To - Curves[i].From))
                    return i;
                if (left < least)
                    (best, least) = (i, left);
            }
            return best;
        }

        public void Look(CircuitCar car)
        {
            if (Curves.Count == 0)
                return;
            float round = car.Round, v = car.Speed, able = Mathf.Sqrt(Mathf.Clamp(car.Able, 0.15f, 1f));
            // What this place allows, all the braking to come included.
            float May(float at) => m_Good.Fast(at) is var fast && fast >= k_Flat ? 999f : fast * able;
            float now = Mathf.Min(May(round + v * 0.1f), May(round + v * 0.45f)), soon = May(round + v * 1.5f);
            // Once on, it stays until you are properly slow enough, so it never flickers.
            m_Braking = v > 8f && v > now + (m_Braking ? -1f : 1f);
            Now = m_Braking ? Call.Brake : v > soon && v > 8f ? Call.Soon : Call.Clear;
            var which = First(round);
            if (Now != Call.Clear)
            {
                // The one you brake for may lie behind a bend that needs no braking: follow the speed down to its lowest.
                var at = round + v * (m_Braking ? 0.45f : 1.5f);
                for (var gone = 0f; gone < 400f && m_Good.Fast(at + 2f) <= m_Good.Fast(at) + 0.02f; gone += 2f)
                    at += 2f;
                for (var i = 0; i < Curves.Count; i++)
                    if (Mathf.Repeat(at + 6f - Curves[i].From, m_Line.Length) <= Curves[i].To - Curves[i].From + 12f && (Until(Curves[i], round) < 500f || which == i))
                        which = i;
            }
            var (next, after) = (Curves[which], Curves[(which + 1) % Curves.Count]);
            Next = next;
            var inside = Mathf.Repeat(round - next.From, m_Line.Length) <= next.To - next.From;
            Left = inside ? 0f : Until(next, round);
            Speed = next.Speed * able;
            Flat = next.Speed >= k_Flat - 1f && able > 0.9f;
            var gap = Mathf.Repeat(after.From - next.To, m_Line.Length);
            Then = gap < 45f && Curves.Count > 1 ? after : null;
        }
    }
}
