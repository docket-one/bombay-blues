using UnityEngine;

namespace BombayBlues.Experiences
{
    // Makes brute force cost: cutting a corner and knocking somebody off. The same rules for everyone, and only for
    // the one who caused it. Hits also hurt the car itself (CircuitCar.Health).
    public sealed class CircuitReferee
    {
        public const float Cost = 5f;
        public enum Why { CutWarning, Cut, Knock }

        struct Watched { public int By, Hit; public float Left, Speed; }

        readonly CircuitPilot m_Par;
        readonly float[] m_Off, m_ParOff, m_Last;
        readonly bool[] m_Warned;
        readonly System.Collections.Generic.List<Watched> m_Watched = new();

        public readonly float[] Penalty;
        // Who, why, and who suffered (or -1).
        public System.Action<int, Why, int> Ruled;

        public CircuitReferee(CircuitLine line, CircuitCar[] cars, float wet)
        {
            m_Par = new CircuitPilot(line, wet);
            var n = cars.Length;
            (m_Off, m_ParOff, m_Last, m_Warned, Penalty) = (new float[n], new float[n], new float[n], new bool[n], new float[n]);
            for (var i = 0; i < n; i++)
                m_Last[i] = cars[i].Round;
        }

        // Moved without driving: no short cut.
        public void Carried(int car, float round) => (m_Last[car], m_Off[car], m_ParOff[car]) = (round, 0f, 0f);

        static bool Outside(CircuitCar car)
        {
            foreach (var wheel in car.Wheels)
                if (wheel.On is CircuitGround.Road or CircuitGround.Kerb)
                    return false;
            return true;
        }

        // Two cars met this hard (m/s), going like this just before. From behind, the one behind is to blame; side by
        // side, the one who moved over.
        public void Touch(int a, int b, CircuitCar[] cars, Vector3 goingA, Vector3 goingB, float hard)
        {
            if (hard < 3f)
                return;
            var gap = cars[b].At - cars[a].At;
            gap.y = 0f;
            var ahead = (goingA + goingB).normalized;
            float along = Vector3.Dot(gap, ahead);
            var side = gap - ahead * along;
            var blameA = Mathf.Abs(along) > 2.8f ? along > 0f : Vector3.Dot(goingA + goingB, side) > 0f;
            // Backing into somebody is always your doing.
            if (cars[a].Reverse != cars[b].Reverse && cars[cars[a].Reverse ? a : b].Speed > 1f)
                blameA = cars[a].Reverse;
            var (by, hit, speed) = blameA ? (a, b, goingB.magnitude) : (b, a, goingA.magnitude);
            foreach (var one in m_Watched)
                if (one.By == by && one.Hit == hit)
                    return;
            m_Watched.Add(new Watched { By = by, Hit = hit, Left = 2.5f, Speed = speed });
        }

        public void Watch(CircuitCar[] cars, float length, float seconds)
        {
            for (var i = m_Watched.Count - 1; i >= 0; i--)
            {
                var one = m_Watched[i];
                var car = cars[one.Hit];
                one.Left -= seconds;
                // Already paid for, but not again for the same tangle.
                if (one.Speed > 0f && (Outside(car) || Mathf.Abs(car.Slide) > 0.7f || car.Speed < one.Speed * 0.45f))
                {
                    Penalty[one.By] += Cost;
                    Ruled?.Invoke(one.By, Why.Knock, one.Hit);
                    (one.Speed, one.Left) = (0f, 4f);
                }
                if (one.Left <= 0f)
                    m_Watched.RemoveAt(i);
                else
                    m_Watched[i] = one;
            }
            for (var i = 0; i < cars.Length; i++)
            {
                var car = cars[i];
                var moved = Mathf.Repeat(car.Round - m_Last[i] + length / 2f, length) - length / 2f;
                m_Last[i] = car.Round;
                if (Outside(car))
                {
                    m_Off[i] += seconds;
                    m_ParOff[i] += moved / m_Par.Fast(car.Round);
                    continue;
                }
                // Off the road and still quicker than a good driver on it: that was a short cut.
                if (m_Off[i] > 0.25f && m_ParOff[i] / 0.9f - m_Off[i] > 0.25f)
                {
                    if (m_Warned[i])
                        Penalty[i] += Cost;
                    Ruled?.Invoke(i, m_Warned[i] ? Why.Cut : Why.CutWarning, -1);
                    m_Warned[i] = true;
                }
                (m_Off[i], m_ParOff[i]) = (0f, 0f);
            }
        }
    }
}
