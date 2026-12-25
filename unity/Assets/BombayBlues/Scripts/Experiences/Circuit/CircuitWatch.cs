using UnityEngine;

namespace BombayBlues.Experiences
{
    // What is worth leaving the seat for.
    public enum CircuitMoment { None, Wheel, Fire, Engine, Tyre, Brakes, Finished, Pits, Win }

    // What has just happened to a view: put the eye beside the road, ask what next, sit down again.
    public enum CircuitBeat { None, Look, Ask, Back }

    // The slow view from beside the road: when it starts, how slowly the world runs, how dark it is, when it is over.
    // Only for big moments, one view for each event, and never for a hit that breaks nothing big. CircuitGame has the rest.
    public sealed class CircuitWatch
    {
        const float k_Out = 0.16f, k_Lit = 0.41f, k_Seen = 3.9f, k_Back = 4.1f, k_Whole = 4.35f;
        // Whatever else breaks within this much racing (s) belongs to the same event. The crew's view ends this long before they do.
        public const float Apart = 10f, Early = 1.6f;

        float m_Clock = -1f, m_Quiet;
        int m_Known;
        bool m_Served;

        public CircuitMoment Moment { get; private set; }
        public int Seen { get; private set; }           // views so far
        public bool On => m_Clock >= 0f;
        public bool Watching => Moment != CircuitMoment.None && m_Clock < k_Back;
        public bool Quiet => m_Quiet > 0f;

        // Everything about a car that counts as a failure. None of it comes from how hard it was hit.
        static int Broken(CircuitCar car)
        {
            int broken = 0, stops = 0;
            for (var i = 0; i < 4; i++)
            {
                ref var wheel = ref car.Wheels[i];
                broken |= wheel.Lost ? 1 << i : wheel.Burst ? 16 << i : 0;
                stops += !wheel.Lost && wheel.Pads <= 0f ? 1 : 0;
            }
            return broken | (car.Fire > 0f ? 256 : 0) | (car.Engine <= 0.02f ? 512 : 0) | (stops > 1 ? 1024 : 0);
        }

        // Call for every bit of racing. Returns whether a view has just begun.
        public bool Look(CircuitCar car, in CircuitPits.Stop stop, float raced)
        {
            int broken = Broken(car), fresh = broken & ~m_Known;
            m_Known = broken;
            m_Quiet = On ? Apart : Mathf.Max(0f, m_Quiet - raced);
            if (stop.Now is CircuitPits.Step.Work or CircuitPits.Step.Wait)
            {
                // Once for each stop, but not after a tow: that was a view already.
                if (m_Served)
                    return false;
                m_Served = true;
                return stop.Time >= 0f && Begin(CircuitMoment.Pits);
            }
            m_Served = false;
            if (fresh == 0 || Quiet)
                return false;
            return Begin((fresh & 15) != 0 ? CircuitMoment.Wheel : (fresh & 256) != 0 ? CircuitMoment.Fire : (fresh & 512) != 0 ? CircuitMoment.Engine : (fresh & 240) != 0 ? CircuitMoment.Tyre : CircuitMoment.Brakes);
        }

        public bool Begin(CircuitMoment moment)
        {
            if (On)
                return false;
            (Moment, m_Clock) = (moment, 0f);
            Seen++;
            return true;
        }

        public void Stop() => (Moment, m_Clock) = (CircuitMoment.None, -1f);

        // Only the way back out of the dark, after a tow.
        public void Wake() => (Moment, m_Clock) = (CircuitMoment.None, k_Back);

        // seconds: as you live them. ask: the car can't go on, and you are to be asked instead of sat down again.
        public CircuitBeat Move(float seconds, in CircuitPits.Stop stop, bool ask)
        {
            if (!On)
                return CircuitBeat.None;
            var before = m_Clock;
            m_Clock += seconds;
            if (before < k_Out && m_Clock >= k_Out)
                return CircuitBeat.Look;
            if (Moment == CircuitMoment.Pits && m_Clock > k_Lit && before < k_Seen)
                m_Clock = Done(stop) ? k_Seen : Mathf.Min(m_Clock, 2f);
            if (ask && Watching && m_Clock > (Moment == CircuitMoment.Finished ? 1.5f : k_Seen - 0.2f))
            {
                Stop();
                return CircuitBeat.Ask;
            }
            if (before < k_Back && m_Clock >= k_Back)
                return CircuitBeat.Back;
            if (m_Clock >= k_Whole)
                Stop();
            return CircuitBeat.None;
        }

        static bool Done(in CircuitPits.Stop stop) => stop.Now != CircuitPits.Step.Work || stop.Wheels >= 0.97f || stop.Time >= stop.Need - Early;

        public float Dark => !On ? 0f : m_Clock < k_Out ? m_Clock / k_Out : m_Clock < 2f ? Mathf.InverseLerp(k_Lit, k_Out, m_Clock) : m_Clock < k_Back ? Mathf.InverseLerp(k_Seen, k_Back, m_Clock) : Mathf.InverseLerp(k_Whole, k_Back, m_Clock);

        // How fast the race runs, for everyone alike. The crew is slow only while the wheels come off and go on.
        public float Rate(in CircuitPits.Stop stop) => Moment switch
        {
            CircuitMoment.None or CircuitMoment.Finished => 1f,
            CircuitMoment.Pits => stop.Now == CircuitPits.Step.Work && stop.Wheels is < 0.26f or > 0.72f and < 0.97f ? 0.35f : 1f,
            _ => 0.25f,
        };
    }
}
