using UnityEngine;

namespace BombayBlues.Experiences
{
    // Pit stops, the same for everyone: a speed limit behind the wall, a box to stop in, a crew that changes tyres, fills
    // the tank and mends what it can, and nobody let go into a car coming down the lane. Also when each rival comes in.
    public sealed class CircuitPits
    {
        public enum Step { Away, Lane, Work, Wait }

        public struct Stop
        {
            public Step Now;
            public float Time, Tyres, Fuel, Mending, Need;      // seconds: so far, for each job, and in all
            public float From, To;                              // fuel, before and after (kg)
            public CircuitTyre Next;
            public bool Shod, Wing, Brakes, Arms, Engine;
            public int Made;
            // The new wheel is on: the old one is off between 0.25 and 0.6 of the tyres' time.
            public readonly float Wheels => Tyres <= 0f ? 1f : Mathf.Clamp01(Time / Tyres);
        }

        public const float Limit = 80f / 3.6f, Flow = 11f;      // m/s; kg a second
        const int k_Yours = 5;
        // Everybody stops for tyres once in a race, you too. Who comes home without has this added to their time (s).
        public const float Missed = 30f;
        public const int Shortest = 3;                          // laps; in less there is no time for it

        readonly CircuitLine m_Line;
        readonly CircuitCar[] m_Cars;
        readonly CircuitPilot[] m_Pilots;
        readonly CircuitTimes m_Times;
        readonly int m_Laps;
        readonly float m_Wet;
        readonly float[] m_Burnt, m_Fuel;
        readonly bool[] m_Told, m_Judged;
        readonly int[] m_Plan;
        readonly float[] m_Stood;
        readonly int[] m_Freed;

        public readonly Stop[] Stops;
        // What you want next: the crew has these ready.
        public CircuitTyre Next;
        // Too fast in the lane; came home without a stop.
        public System.Action<int> Sped, Skipped;

        public CircuitPits(CircuitLine line, CircuitCar[] cars, CircuitPilot[] pilots, CircuitTimes times, int laps, float wet)
        {
            (m_Line, m_Cars, m_Pilots, m_Times, m_Laps, m_Wet) = (line, cars, pilots, times, laps, wet);
            var n = cars.Length;
            (Stops, m_Burnt, m_Fuel, m_Told, m_Plan, m_Stood) = (new Stop[n], new float[n], new float[n], new bool[n], new int[n], new float[n]);
            (m_Judged, m_Freed) = (new bool[n], new int[n]);
            // A third to two thirds of the way in; team mates never on the same lap.
            int from = Mathf.Max(1, Mathf.RoundToInt(laps * 0.34f)) - 1, over = Mathf.Max(1, Mathf.RoundToInt(laps * 0.62f) - from);
            for (var i = 0; i < n; i++)
            {
                pilots[i].Box = BoxOf(i);
                m_Fuel[i] = cars[i].Fuel;
                m_Plan[i] = laps < Shortest ? -1 : from + ((i - 1) % 10 * 2 + (i - 1) / 10 + over) % over;
            }
            Next = Other(cars[0].Tyre);
        }

        public static int BoxOf(int car) => car == 0 ? k_Yours : (car - 1) % 10 is var team && team < k_Yours ? team : (car - 1) % 10 + 1;

        CircuitTyre Other(CircuitTyre now) => m_Wet > 0.5f ? CircuitTyre.Rain : now == CircuitTyre.Hard ? CircuitTyre.Soft : CircuitTyre.Hard;

        // What a kilometre costs, in kilograms, before a car has shown its own.
        public const float PerMetre = 0.0028f;

        // Enough to get home, with a little over.
        public float Needs(int car)
        {
            var left = Mathf.Max(0f, m_Laps * m_Line.Length - m_Times.Gone[car]);
            var each = m_Times.Gone[car] > 2000f ? Mathf.Clamp(m_Burnt[car] / m_Times.Gone[car], 0.002f, 0.006f) : PerMetre;
            return Mathf.Min(CircuitCar.Tank, left * each * 1.1f + 1.5f);
        }

        // Still has its stop to make.
        public bool Owes(int car) => m_Laps >= Shortest && Stops[car].Made == 0;

        public bool Yours => Stops[0].Now is Step.Work or Step.Wait;

        public void Move(float seconds)
        {
            for (var i = 0; i < m_Cars.Length; i++)
            {
                var (car, pilot) = (m_Cars[i], m_Pilots[i]);
                ref var stop = ref Stops[i];
                m_Burnt[i] += Mathf.Max(0f, m_Fuel[i] - car.Fuel);
                m_Fuel[i] = car.Fuel;
                // A dead car is pushed into its garage at once, or craned off the road after a while.
                m_Stood[i] = car.Speed < 1f && !pilot.Held ? m_Stood[i] + seconds : 0f;
                // Stuck but whole: back on the road, as you may at any time. Three times at most.
                if (i != 0 && m_Stood[i] > 6f && m_Freed[i] < 3 && car.Unfit == CircuitEnd.None && !car.Out && !m_Line.InPits(car.Round, car.Across) && Free(i))
                    (m_Stood[i], m_Freed[i]) = (0f, m_Freed[i] + 1);
                // A rival that can't race on, or can't get going again. Yours is for you to say (CircuitGame).
                if (i != 0 && (car.Unfit != CircuitEnd.None && stop.Now is Step.Away or Step.Lane || m_Stood[i] > (m_Line.InPits(car.Round, car.Across) ? 25f : 15f)))
                    car.Retire();
                if (i != 0 && car.Out && m_Stood[i] > (m_Line.InPits(car.Round, car.Across) ? 4f : 14f))
                    car.Gone = true;
                if (m_Times.Home[i] > 0f && !m_Judged[i])
                {
                    m_Judged[i] = true;
                    if (Owes(i))
                        Skipped?.Invoke(i);
                }
                if (car.Gone)
                    continue;
                var behind = m_Line.InPits(car.Round, car.Across) && m_Line.Parted(car.Round);
                if (i != 0)
                    Decide(i);
                // Home: an easy lap, no racing.
                if (i != 0 && m_Times.Home[i] > 0f)
                    pilot.Bold = 0.45f;
                if (stop.Now is Step.Work or Step.Wait)
                {
                    Serve(i, ref stop, seconds);
                    continue;
                }
                if (!behind)
                {
                    if (stop.Now == Step.Lane)
                        stop.Now = Step.Away;
                    m_Told[i] = false;
                    if (pilot.Been && (m_Line.Pits(car.Round) < 0f || !m_Line.InPits(car.Round, car.Across) && m_Line.Pits(car.Round) > m_Line.PitLong - 8f))
                        pilot.Been = false;
                    continue;
                }
                if (stop.Now == Step.Away)
                    stop.Now = Step.Lane;
                if (car.Speed > Limit + 2f && !m_Told[i])
                {
                    m_Told[i] = true;
                    Sped?.Invoke(i);
                }
                if (pilot.Been || car.Speed > 0.4f || car.Out)
                    continue;
                var (along, aside) = Miss(i);
                if (Mathf.Abs(along) < 3.5f && Mathf.Abs(aside) < 2f)
                    Begin(i, ref stop, Mathf.Abs(along) + Mathf.Abs(aside));
            }
        }

        // How far from its marks a car stands: along (m, before it is negative) and across.
        public (float along, float aside) Miss(int car)
        {
            var half = m_Line.Length / 2f;
            return (Mathf.Repeat(m_Cars[car].Round - m_Line.Box(BoxOf(car)) + half, half * 2f) - half, m_Cars[car].Across + m_Line.Base + CircuitLine.PitStand);
        }

        // Is it time? Asked once a lap, just before the way in.
        void Decide(int i)
        {
            var (car, pilot) = (m_Cars[i], m_Pilots[i]);
            var s = Mathf.Repeat(car.Round - m_Line.PitIn + 300f, m_Line.Length) - 300f;
            if (pilot.Pit || pilot.Been || s is < -240f or > -120f || car.Out)
                return;
            var left = m_Laps - m_Times.Lap[i] - 1;
            if (left < 1)
                return;
            var hurt = car.Rubber < 0.12f || car.FrontWing < 0.4f || car.RearWing < 0.4f || car.Hot > 124f || car.Fire > 0f;
            foreach (var wheel in car.Wheels)
                hurt |= wheel.Pads < 0.25f || wheel.Arm < 0.55f;
            var dry = car.Fuel < m_Line.Length * PerMetre * 1.35f;
            // Its own lap for it, or the last chance.
            pilot.Pit = Owes(i) && (m_Times.Lap[i] == m_Plan[i] || left == 1) || hurt || dry && (Needs(i) - 1.5f) / 1.1f > car.Fuel;
        }

        // missed: how far off its marks; the crew has to carry everything over.
        void Begin(int i, ref Stop stop, float missed)
        {
            var car = m_Cars[i];
            stop.Now = Step.Work;
            stop.Time = 0f;
            stop.Shod = false;
            stop.Next = i == 0 ? Next : Other(car.Tyre);
            (stop.From, stop.To) = (car.Fuel, Mathf.Max(car.Fuel, Needs(i)));
            (stop.Wing, stop.Brakes, stop.Arms, stop.Engine) = (car.FrontWing < 0.85f || car.RearWing < 0.85f, false, false, car.Engine < 0.6f || car.Hot > 122f || car.Fire > 0f || car.Radiator[0] < 0.7f || car.Radiator[1] < 0.7f);
            foreach (var wheel in car.Wheels)
            {
                stop.Brakes |= wheel.Pads < 0.7f;
                stop.Arms |= wheel.Arm < 0.8f;
            }
            stop.Tyres = 2.5f + missed * 0.7f + 0.13f * ((i * 7 + stop.Made) % 5);
            stop.Fuel = (stop.To - stop.From) / Flow + 0.6f;
            stop.Mending = (stop.Wing ? 4f : 0f) + (stop.Brakes ? 3f : 0f) + (stop.Arms ? 4f : 0f) + (stop.Engine ? 5f : 0f);
            stop.Need = Mathf.Max(stop.Tyres, Mathf.Max(stop.Fuel, stop.Mending)) + 0.35f;
            m_Pilots[i].Held = true;
        }

        // Fetched from the road and stood in its own box: the crew starts when the tow has arrived. The part of the lap it had
        // driven is lost, unless the pits are just ahead: a tow forward would pay for itself. The tow never takes the flag.
        public const float Towing = 20f, Near = 1000f;

        // How far a tow would carry it (m): back is negative.
        public float Way(int i)
        {
            var by = Mathf.Repeat(m_Line.Box(BoxOf(i)) - m_Cars[i].Round, m_Line.Length);
            return by > Near || m_Times.Gone[i] + by >= m_Laps * m_Line.Length ? by - m_Line.Length : by;
        }

        public void Tow(int i)
        {
            var (car, by) = (m_Cars[i], Way(i));
            car.Douse();
            car.Put(m_Line.Box(BoxOf(i)), -(m_Line.Base + CircuitLine.PitStand), 0f);
            m_Times.Carried(i, car.Round, by);
            Begin(i, ref Stops[i], 0f);
            Stops[i].Engine = true;
            (Stops[i].Time, m_Told[i], m_Pilots[i].Been) = (-Towing, true, false);
        }

        void Serve(int i, ref Stop stop, float seconds)
        {
            var car = m_Cars[i];
            stop.Time += seconds;
            // On its stands, whatever the engine does.
            (car.Forward, car.Sideways, car.Turning) = (0f, 0f, 0f);
            car.Fuel = m_Fuel[i] = Mathf.Lerp(stop.From, stop.To, Mathf.Clamp01((stop.Time - 0.4f) / Mathf.Max(stop.Fuel - 0.6f, 0.1f)));
            if (car.Fire > 0f && stop.Time > 1.2f)
                car.Fire = Mathf.Max(0f, car.Fire - seconds * 0.8f);
            if (!stop.Shod && stop.Wheels > 0.58f)
            {
                stop.Shod = true;
                car.Shod(stop.Next);
            }
            if (stop.Now == Step.Work && stop.Time >= stop.Need)
            {
                car.Mend(stop.Wing, stop.Brakes, stop.Arms, stop.Engine);
                stop.Now = Step.Wait;
            }
            if (stop.Now == Step.Wait && (Clear(i) || stop.Time > stop.Need + 8f))
            {
                stop.Now = Step.Lane;
                stop.Made++;
                (m_Pilots[i].Held, m_Pilots[i].Pit, m_Pilots[i].Been) = (false, false, true);
                if (i == 0)
                    Next = Other(car.Tyre);
            }
        }

        // Where nobody stands, here or just ahead, rolling.
        bool Free(int i)
        {
            var car = m_Cars[i];
            for (var on = 0f; on <= 40f; on += 8f)
                foreach (var across in new[] { 0f, 3.6f, -3.6f })
                {
                    var (at, clear) = (m_Line.Point(car.Round + on, across), true);
                    foreach (var other in m_Cars)
                    {
                        var gap = other.At - at;
                        gap.y = 0f;
                        clear &= other == car || other.Gone || gap.magnitude > 7f && !(other.Speed > 14f && Mathf.Repeat(car.Round + on - other.Round, m_Line.Length) < 45f);
                    }
                    if (!clear)
                        continue;
                    car.Put(car.Round + on, across, 14f);
                    return true;
                }
            return false;
        }

        // Nobody coming down the lane.
        bool Clear(int i)
        {
            for (var j = 0; j < m_Cars.Length; j++)
            {
                var other = m_Cars[j];
                if (j == i || other.Gone || other.Speed < 3f || !m_Line.InPits(other.Round, other.Across) || other.Across < -m_Line.Base - 6f)
                    continue;
                var gap = Mathf.Repeat(m_Cars[i].Round - other.Round + m_Line.Length / 2f, m_Line.Length) - m_Line.Length / 2f;
                if (gap is > -5f and < 24f)
                    return false;
            }
            return true;
        }
    }
}
