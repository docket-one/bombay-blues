using UnityEngine;

namespace BombayBlues.Experiences
{
    // Between what a player presses and the car. help: 0 full, 1 some, 2 off.
    public sealed class CircuitHands
    {
        readonly CircuitLine m_Line;
        float m_Steer, m_Gas, m_Brake, m_Lane;
        bool m_Placed;

        public CircuitHands(CircuitLine line) => m_Line = line;

        // As far as the front wheels can usefully turn at this speed, as a share of the car's full lock. More than this
        // only scrubs the tyres, and a key is always pressed all the way.
        static float Most(CircuitCar car)
        {
            float v = Mathf.Max(car.Speed, 1f), grip = 1.62f * (1f - 0.40f * car.Wet);
            var bend = grip * (9.81f + 0.0032f * v * v) / (v * v);
            var full = Mathf.Lerp(0.36f, 0.075f, Mathf.InverseLerp(8f, 80f, v));
            return Mathf.Clamp01(bend * 3.6f * (1f + v * v * 0.00012f) * 1.02f / full);
        }

        // Your wishes, eased as arms and feet would move, with as much help as you asked for.
        public void Take(CircuitCar car, CircuitPilot pilot, float turn, float gas, float brake, bool slide, int help, float seconds)
        {
            // Turning the wheel back is quicker than turning it.
            m_Steer = Mathf.MoveTowards(m_Steer, turn, seconds * (Mathf.Abs(turn) < Mathf.Abs(m_Steer) || turn * m_Steer < 0f ? 7f : 3.6f));
            m_Gas = Mathf.MoveTowards(m_Gas, gas, seconds * 6f);
            m_Brake = Mathf.MoveTowards(m_Brake, brake, seconds * 8f);
            if (pilot.Held)
            {
                (car.Steer, car.Throttle, car.Brake, car.Drifting) = (m_Steer, m_Gas, 1f, false);
                return;
            }
            var mine = m_Steer * Mathf.Lerp(Most(car), 1f, car.Drifting ? 1f : 0f);
            var sliding = slide && car.Speed > 10f && Mathf.Abs(car.Across) < 6.6f && (Mathf.Abs(m_Steer) > 0.1f || Mathf.Abs(car.Slide) > 0.08f);
            (car.Steer, car.Throttle, car.Brake) = (mine, m_Gas, m_Brake);
            if (help < 2)
            {
                if (!m_Placed)
                    (m_Lane, m_Placed) = (car.Across, true);
                // The tightest corner coming up: 0 none, 1 a hairpin.
                var tight = 0f;
                for (var k = 0f; k <= 1f; k += 0.125f)
                    tight = Mathf.Max(tight, Mathf.Abs(m_Line.Bend(car.Round + 8f + k * car.Speed * 1.1f)));
                tight = Mathf.InverseLerp(0.003f, 0.012f, tight);
                var lost = Mathf.Abs(car.Across) > 7f;
                // It keeps to the road and you choose where on it: freely on a straight, less in a corner, where only
                // one way round is quick. Some help lets you turn away from that; full doesn't, unless you slide.
                m_Lane = lost ? 0f : Mathf.Clamp(m_Lane + m_Steer * seconds * Mathf.Lerp(3f, 5f, car.Speed / 60f) * (1f - 0.5f * car.Wet), -4.6f, 4.6f);
                pilot.Beside = (m_Lane - m_Line.Line(car.Round)) * (slide ? 0f : 1f - (0.8f + 0.15f * car.Wet) * tight);
                (pilot.Bold, pilot.Shows) = ((help == 0 ? 0.88f : 0.93f) - 0.05f * car.Wet, slide);
                pilot.Drive(car);
                var (theirs, slow, theirGas) = (car.Steer, car.Brake, car.Throttle);
                // The tail comes out in a corner, once slow enough to hold it there; until then it brakes for you.
                sliding = car.Drifting && car.Speed < pilot.Fast(car.Round + car.Speed * 0.05f) * 0.95f;
                // Wide of the road: slowly, and back.
                if (lost)
                    (theirs, slow) = (Mathf.Clamp(theirs, -Most(car), Most(car)), Mathf.Clamp01((car.Speed - 24f) * 0.2f));
                var free = lost ? 0f : sliding ? 0.12f : help == 0 ? 0f : Mathf.Lerp(0.45f, 0.2f, tight) * (1f - 0.5f * car.Wet);
                car.Steer = Mathf.Clamp(theirs + mine * free, -1f, 1f);
                car.Brake = Mathf.Max(m_Brake, slow);
                car.Throttle = m_Gas * (1f - Mathf.Clamp01(slow * 3f));
                if (sliding && !lost)
                    car.Throttle = m_Gas * theirGas;
            }
            car.Drifting = sliding;
        }
    }
}
