using UnityEngine;

namespace BombayBlues.Experiences
{
    // Who is where and how quick: laps, their three parts, best and fastest ones, gaps and the final order. Yours is car 0.
    public sealed class CircuitTimes
    {
        public const int Parts = 3;
        public enum Mark { None, Slower, Best, Fastest }

        readonly float m_Length;
        readonly int m_Laps;
        readonly float[] m_Last, m_LapFrom, m_PartFrom;
        readonly int[] m_Part;
        readonly float[,] m_BestPart;
        readonly float[] m_FastPart = new float[Parts];

        public readonly float[] Gone, Home, BestLap;      // metres raced; when it finished and its best lap (s), 0: not yet
        public readonly int[] Lap;                        // laps done
        public readonly bool[] Out;                       // didn't get home
        public readonly bool[] Void;                      // this lap won't count as a best one: a corner was cut
        public readonly Mark[] Marks = new Mark[Parts];   // how your latest three parts went
        public float LastLap { get; private set; }        // yours
        public Mark LastMark { get; private set; }
        public float Fastest { get; private set; }
        public int FastestBy { get; private set; } = -1;

        public CircuitTimes(CircuitCar[] cars, float length, int laps)
        {
            (m_Length, m_Laps) = (length, laps);
            var n = cars.Length;
            (m_Last, m_LapFrom, m_PartFrom, Gone, Home, BestLap) = (new float[n], new float[n], new float[n], new float[n], new float[n], new float[n]);
            (m_Part, Lap, Void, Out, m_BestPart) = (new int[n], new int[n], new bool[n], new bool[n], new float[n, Parts]);
            for (var i = 0; i < n; i++)
            {
                m_Last[i] = cars[i].Round;
                // The grid is behind the line.
                Gone[i] = m_Last[i] > length / 2f ? m_Last[i] - length : m_Last[i];
            }
        }

        public float LapTime(float time) => time - m_LapFrom[0];

        // Returns whether you have just finished a lap.
        public bool Follow(CircuitCar[] cars, float time)
        {
            var lapped = false;
            for (var i = 0; i < cars.Length; i++)
            {
                var half = m_Length / 2f;
                Out[i] = cars[i].Out && Home[i] == 0f;
                Gone[i] += Mathf.Repeat(cars[i].Round - m_Last[i] + half, m_Length) - half;
                m_Last[i] = cars[i].Round;
                while (Home[i] == 0f)
                {
                    var over = Gone[i] - (Lap[i] + (m_Part[i] + 1f) / Parts) * m_Length;
                    if (over < 0f)
                        break;
                    lapped |= Cross(i, time - over / Mathf.Max(cars[i].Speed, 5f)) && i == 0;
                }
            }
            return lapped;
        }

        // Moved without driving, by this much (m, back is negative). This lap is no record.
        public void Carried(int car, float round, float by)
        {
            Gone[car] += by;
            (m_Last[car], Void[car]) = (round, true);
        }

        // Over the end of a part, at this very moment.
        bool Cross(int car, float at)
        {
            var part = m_Part[car];
            var took = at - m_PartFrom[car];
            var mark = Judge(took, ref m_BestPart[car, part], ref m_FastPart[part], out _, Void[car]);
            if (car == 0)
            {
                if (part == 0)
                    System.Array.Clear(Marks, 0, Parts);
                Marks[part] = mark;
            }
            m_PartFrom[car] = at;
            m_Part[car] = (part + 1) % Parts;
            if (m_Part[car] != 0)
                return false;
            var lap = at - m_LapFrom[car];
            var fastest = Fastest;
            mark = Judge(lap, ref BestLap[car], ref fastest, out var first, Void[car]);
            Fastest = fastest;
            if (first)
                FastestBy = car;
            if (car == 0)
                (LastLap, LastMark) = (lap, mark);
            (m_LapFrom[car], Void[car]) = (at, false);
            if (++Lap[car] >= m_Laps)
                Home[car] = at;
            return true;
        }

        static Mark Judge(float took, ref float best, ref float fastest, out bool first, bool cut)
        {
            first = !cut && (fastest == 0f || took < fastest);
            var better = !cut && (best == 0f || took < best);
            if (better)
                best = took;
            if (first)
                fastest = took;
            return first ? Mark.Fastest : better ? Mark.Best : Mark.Slower;
        }

        // Seconds to the car in front, or -1 for the leader.
        public float Ahead(int car, float speed)
        {
            var nearest = float.MaxValue;
            for (var i = 0; i < Gone.Length; i++)
                if (i != car && !Out[i] && Gone[i] > Gone[car])
                    nearest = Mathf.Min(nearest, Gone[i] - Gone[car]);
            return nearest == float.MaxValue ? -1f : nearest / Mathf.Max(speed, 15f);
        }

        // Racing: by distance. Once you are home: by time with penalties, guessing the rest from their pace so far.
        // Whoever is out comes after everybody still going, the one who got furthest first.
        public int Place(int car, float time, float[] penalties)
        {
            var place = 1;
            for (var i = 0; i < Gone.Length; i++)
                if (i != car && (Out[i] != Out[car] ? Out[car] : Home[0] > 0f && !Out[car] ? Total(i, time) + penalties[i] < Total(car, time) + penalties[car] : Gone[i] > Gone[car]))
                    place++;
            return place;
        }

        float Total(int car, float time) => Home[car] > 0f ? Home[car] : Mathf.Max(time, time * m_Laps * m_Length / Mathf.Max(Gone[car], 1f));
    }
}
