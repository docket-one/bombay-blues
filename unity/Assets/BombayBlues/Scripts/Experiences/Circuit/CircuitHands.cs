using UnityEngine;

namespace BombayBlues.Experiences
{
    // Between what a player presses and the car: eased as arms and feet would move. It never steers or brakes for you
    // (founder: "remove all help"); what stays is the car's own grip control, without which nobody can hold it.
    public sealed class CircuitHands
    {
        // How long the brake is held on a standing car before it goes backwards (s).
        const float k_Wait = 0.35f;
        float m_Steer, m_Gas, m_Brake, m_Stood;
        bool m_Pressed;

        // As far as the front wheels can usefully turn at this speed, as a share of the car's full lock. More than this
        // only scrubs the tyres, and a key is always pressed all the way.
        public static float Most(CircuitCar car)
        {
            float v = Mathf.Max(car.Speed, 1f), grip = 1.62f * (1f - 0.40f * car.Wet);
            var bend = grip * (9.81f + 0.0032f * v * v) / (v * v);
            var full = Mathf.Lerp(0.36f, 0.075f, Mathf.InverseLerp(8f, 80f, v));
            return Mathf.Clamp01(bend * 3.6f * (1f + v * v * 0.00012f) * 1.02f / full);
        }

        // stay: stopping is what you want here (the pits, a fire), so only a new press of the brake goes backwards.
        public void Take(CircuitCar car, bool held, float turn, float gas, float brake, bool slide, float seconds, bool stay = false)
        {
            Gears(car, held, gas, brake, seconds, stay);
            // Backwards the two change places: the brake drives it, the accelerator stops it.
            if (car.Reverse)
                (gas, brake) = car.Forward > 0.5f ? (0f, Mathf.Max(gas, brake)) : (brake, gas);
            // Letting the wheel back is much quicker than turning it: measured, that alone took a fifth to a third
            // off the trips over the grass when driving with keys.
            m_Steer = Mathf.MoveTowards(m_Steer, turn, seconds * (Mathf.Abs(turn) < Mathf.Abs(m_Steer) || turn * m_Steer < 0f ? 12f : 5f));
            car.Hand = m_Steer;
            m_Gas = Mathf.MoveTowards(m_Gas, gas, seconds * 6f);
            m_Brake = Mathf.MoveTowards(m_Brake, brake, seconds * 8f);
            car.Steer = m_Steer * Mathf.Lerp(Most(car), 1f, car.Drifting ? 1f : 0f);
            (car.Throttle, car.Brake) = (m_Gas, held ? 1f : m_Brake);
            car.Drifting = !held && !car.Reverse && slide && car.Speed > 10f && Mathf.Abs(car.Across) < 6.6f && (Mathf.Abs(m_Steer) > 0.1f || Mathf.Abs(car.Slide) > 0.08f);
        }

        // Backwards once it stands and the brake is held or pressed anew; forwards again on the accelerator, once it has stopped.
        void Gears(CircuitCar car, bool held, float gas, float brake, float seconds, bool stay)
        {
            var pressed = brake > 0.5f;
            var stands = car.Stands;
            // Let go by the crew or the starter with the foot still down, it needs a new press.
            m_Stood = held ? -1e6f : stands && pressed ? m_Stood + seconds : 0f;
            var was = car.Reverse;
            if (held)
                car.Shift(false);
            else if (car.Reverse)
                car.Shift(gas < 0.1f || car.Forward < -0.5f);
            else
                car.Shift(stands && pressed && gas < 0.1f && (!m_Pressed || !stay && m_Stood > k_Wait));
            // What the feet were doing is for the other pedal now.
            if (car.Reverse != was)
                (m_Gas, m_Brake) = (0f, 0f);
            // Pressed while the wheels were still running down counts once they stand.
            m_Pressed = held || pressed && (m_Pressed || stands || car.Speed > 0.6f);
        }
    }
}
