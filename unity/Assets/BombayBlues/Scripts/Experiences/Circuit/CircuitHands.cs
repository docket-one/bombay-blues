using UnityEngine;

namespace BombayBlues.Experiences
{
    // Between what a player presses and the car: eased as arms and feet would move. It never steers or brakes for you
    // (founder: "remove all help"); what stays is the car's own grip control, without which nobody can hold it.
    public sealed class CircuitHands
    {
        float m_Steer, m_Gas, m_Brake;

        // As far as the front wheels can usefully turn at this speed, as a share of the car's full lock. More than this
        // only scrubs the tyres, and a key is always pressed all the way.
        public static float Most(CircuitCar car)
        {
            float v = Mathf.Max(car.Speed, 1f), grip = 1.62f * (1f - 0.40f * car.Wet);
            var bend = grip * (9.81f + 0.0032f * v * v) / (v * v);
            var full = Mathf.Lerp(0.36f, 0.075f, Mathf.InverseLerp(8f, 80f, v));
            return Mathf.Clamp01(bend * 3.6f * (1f + v * v * 0.00012f) * 1.02f / full);
        }

        public void Take(CircuitCar car, bool held, float turn, float gas, float brake, bool slide, float seconds)
        {
            // Letting the wheel back is much quicker than turning it: measured, that alone took a fifth to a third
            // off the trips over the grass when driving with keys.
            m_Steer = Mathf.MoveTowards(m_Steer, turn, seconds * (Mathf.Abs(turn) < Mathf.Abs(m_Steer) || turn * m_Steer < 0f ? 12f : 5f));
            car.Hand = m_Steer;
            m_Gas = Mathf.MoveTowards(m_Gas, gas, seconds * 6f);
            m_Brake = Mathf.MoveTowards(m_Brake, brake, seconds * 8f);
            car.Steer = m_Steer * Mathf.Lerp(Most(car), 1f, car.Drifting ? 1f : 0f);
            (car.Throttle, car.Brake) = (m_Gas, held ? 1f : m_Brake);
            car.Drifting = !held && slide && car.Speed > 10f && Mathf.Abs(car.Across) < 6.6f && (Mathf.Abs(m_Steer) > 0.1f || Mathf.Abs(car.Slide) > 0.08f);
        }
    }
}
