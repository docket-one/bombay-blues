using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // A thrown stone, stepped at a fixed rate so it flies the same at any frame rate: it falls, skips off
    // water it meets fast and shallow, sinks when it is too slow or too steep, and stops on sand.
    public sealed class StoneFlight
    {
        public enum Event { None, Skip, Sink, Sand }

        public const float StepSeconds = 1f / 120f;
        const float k_Gravity = 9.81f;
        const float k_SkipSpeed = 2.2f;
        const int k_MaxSkips = 7;

        readonly float m_Surface;
        readonly Func<Vector3, bool> m_IsWater;
        float m_Left;

        public StoneFlight(float surface, Func<Vector3, bool> isWater)
        {
            m_Surface = surface;
            m_IsWater = isWater;
        }

        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }
        public int Skips { get; private set; }
        public bool Flying { get; private set; }

        public void Launch(Vector3 position, Vector3 velocity)
        {
            Position = position;
            Velocity = velocity;
            Skips = 0;
            m_Left = 0f;
            Flying = true;
        }

        // Caught in the air.
        public void Stop() => Flying = false;

        // Moves on by seconds; contact is called at each touch, with the speed it came down at.
        public void Advance(float seconds, Action<Event, Vector3, float> contact)
        {
            m_Left += seconds;
            while (Flying && m_Left >= StepSeconds)
            {
                m_Left -= StepSeconds;
                var velocity = Velocity + Vector3.down * (k_Gravity * StepSeconds);
                var position = Position + velocity * StepSeconds;
                if (position.y <= m_Surface && velocity.y < 0f)
                {
                    position.y = m_Surface;
                    var fall = -velocity.y;
                    var along = new Vector2(velocity.x, velocity.z).magnitude;
                    Event what;
                    if (!m_IsWater(position))
                        what = Event.Sand;
                    else if (along > k_SkipSpeed && fall < along && Skips < k_MaxSkips)
                        what = Event.Skip;
                    else
                        what = Event.Sink;
                    if (what == Event.Skip)
                    {
                        Skips++;
                        velocity = new Vector3(velocity.x * 0.8f, Mathf.Clamp(fall * 0.5f, 0.7f, 2f), velocity.z * 0.8f);
                    }
                    else
                    {
                        velocity = Vector3.zero;
                        Flying = false;
                    }
                    Position = position;
                    Velocity = velocity;
                    contact?.Invoke(what, position, fall);
                    continue;
                }
                Position = position;
                Velocity = velocity;
            }
        }

        // The throw that first meets the surface at target.
        public static Vector3 Aim(Vector3 from, Vector3 target)
        {
            var away = target - from;
            var seconds = Mathf.Clamp(new Vector2(away.x, away.z).magnitude / 7f, 0.4f, 1.1f);
            return away / seconds + Vector3.up * (0.5f * k_Gravity * seconds);
        }

        // A camera reads a hand's throw slower and flatter than it was, and the water is 2 m away: carry it.
        public static Vector3 FromHand(Vector3 velocity) => velocity * 2.4f + Vector3.up * 0.6f;
    }
}
