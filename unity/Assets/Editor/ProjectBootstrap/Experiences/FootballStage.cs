using System;
using System.Collections.Generic;
using System.IO;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectBootstrap
{
    // The written scenes that show GFC's look: Attack, one run from midfield to goal, and Actions, the seven things
    // a foot can do, side by side. Everything in them moves by the game's own movement, hair, light and ball code.
    sealed partial class FootballSetup
    {
        interface IScript
        {
            float Length { get; }
            void Begin(FootballSetup stage);
            void Tick(FootballSetup stage, float dt);
            // Film seconds to scene seconds, and the camera.
            float Rate(float time);
            (Vector3 at, Vector3 look, float view) Camera(FootballSetup stage);
        }

        // The scripts write straight into what the game's own view draws.
        float m_Time { get => m_View.Seconds; set => m_View.Seconds = value; }
        float m_Charge { get => m_View.Charge; set => m_View.Charge = value; }
        float m_Pillar { get => m_View.Pillar; set => m_View.Pillar = value; }
        float m_Streak { get => m_View.Streak; set => m_View.Streak = value; }
        float m_Cheer { get => m_View.Cheer; set => m_View.Cheer = value; }
        bool m_Flying { get => m_View.Flying; set => m_View.Flying = value; }
        ref BallFlight m_Flight => ref m_View.Ball;
        List<Vector3> m_Trail => m_View.Trail;
        FootballView.Figure[] m_Players => m_View.Figures;
        Transform m_Root => m_View.transform;
        List<(Vector3 at, Vector3 way, float born, float size, Color color)> m_Sparks => m_View.Sparks;

        FootballView.Figure Hero => m_Players[0];
        static Vector3 Ahead(float heading) => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;

        void Put(int player, float x, float z, float heading, float speed = 0f)
        {
            var motion = m_Players[player].Motion = new FootballMotion(player + 1);
            motion.Position = new Vector3(x, 0f, z);
            motion.Heading = heading;
            motion.Velocity = Ahead(heading) * speed;
        }

        void Begin(IScript script)
        {
            m_View.Clear();
            (m_Time, m_Cheer) = (0f, 0.3f);
            script.Begin(this);
            m_View.Cut();
        }

        // Runs a player for one step: where they want to go, and the way they face.
        void Go(int player, float dt, Vector3 velocity, float? face = null, float low = 0f)
        {
            var motion = m_Players[player].Motion;
            motion.Low = low;
            motion.LookAt = m_Flight.Position;
            motion.Step(dt, velocity, face ?? (velocity.sqrMagnitude > 0.2f ? Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg : motion.Heading));
        }

        void Hit(Vector3 velocity, Vector3 spin)
        {
            m_Flight.Velocity = velocity;
            m_Flight.Spin = spin;
            m_Flying = true;
        }

        void Burst(Vector3 at, float strength, Color color, int count = 26) => m_View.Burst(at, strength, color, count);

        static Vector3 Aim(Vector3 from, Vector3 to, float seconds, Vector3 spin, Vector3 push) => FootballMatch.AimAt(from, to, seconds, spin, push);

        void Advance(IScript script, float seconds)
        {
            for (var left = seconds; left > 1e-5f; left -= 1f / 120f)
                One(script, Mathf.Min(left, 1f / 120f));
        }

        void One(IScript script, float dt)
        {
            script.Tick(this, dt);
            if (m_Flying)
            {
                m_Flight.Advance(dt);
                // The net catches it.
                if (Mathf.Abs(m_Flight.Position.z) > k_HalfLong + 1.0f && m_Flight.Velocity.z * m_Flight.Position.z > 0f)
                {
                    m_Flight.Velocity = new Vector3(m_Flight.Velocity.x * 0.2f, m_Flight.Velocity.y * 0.4f, -m_Flight.Velocity.z * 0.06f);
                    m_Flight.Push = Vector3.zero;
                    m_Flight.Gravity = 1f;
                }
            }
            m_View.Step(dt);
        }

        void Draw(Vector3 eye) => m_View.Draw(eye);

        // ---- One attack ----

        sealed class Attack : IScript
        {
            public float Length => 8.75f;
            static readonly Vector3 k_Goal = new(-1.85f, 1.72f, 30f);
            const float k_Gather = 3.35f, k_Up = 5.65f, k_Touch = 6.65f, k_Flight = 0.92f;
            const float k_Meet = k_Touch + k_Flight * 0.93f;
            Vector3? m_Foot;
            Vector3 m_From;
            Vector3 m_Cam, m_Look;
            bool m_Lifted, m_Struck, m_Met;

            public float Rate(float t) => t switch { > 4.35f and < 4.95f => 0.45f, > k_Touch - 0.22f and < k_Touch + 0.10f => 0.22f, > k_Touch and < k_Meet - 0.12f => 0.55f, > k_Meet - 0.25f and < k_Meet + 0.18f => 0.28f, _ => 1f };

            public void Begin(FootballSetup s)
            {
                (m_Lifted, m_Struck, m_Met) = (false, false, false);
                m_Cam = default;
                s.Put(0, -5f, -14f, 12f, 6.5f);
                s.Put(1, -13f, -8f, 5f, 5f); s.Put(2, 9f, -6f, 0f, 5f); s.Put(3, 6f, 4f, 0f, 3f); s.Put(4, -6f, -20f, 0f, 3f); s.Put(5, 7f, -21f, 0f, 2f); s.Put(6, 0f, -28.5f, 0f);
                s.Put(7, -1.2f, -0.5f, 190f); s.Put(8, -7.5f, 10f, 170f); s.Put(9, 7f, 9f, 200f); s.Put(10, 4.5f, 18f, 185f); s.Put(11, -4.6f, 18.5f, 172f); s.Put(12, 12f, 14f, 200f); s.Put(13, 0.3f, 28.9f, 180f);
                s.m_Flight = BallFlight.At(new Vector3(-4.8f, BallFlight.Radius, -13.2f), Vector3.zero);
            }

            public void Tick(FootballSetup s, float dt)
            {
                var t = s.m_Time;
                var hero = s.Hero.Motion;
                // The run: at the defender, a shoulder one way, away the other.
                if (t < k_Gather)
                {
                    var to = t < 1.15f ? new Vector3(-3.4f, 0f, -4.2f) : t < 1.75f ? new Vector3(-4.6f, 0f, 0.6f) : t < 2.45f ? new Vector3(2.6f, 0f, 3.4f) : new Vector3(0.2f, 0f, 9.2f);
                    var way = to - hero.Position;
                    var pace = t > 2.9f ? Mathf.Lerp(7f, 0f, (t - 2.9f) / 0.4f) : t is > 1.05f and < 1.7f ? 5.6f : 7.9f;
                    if (hero.Doing == null && t is > 1.12f and < 1.2f)
                        hero.Start(FootballMotion.StepOver);
                    s.Go(0, dt, way.normalized * pace);
                    // The ball is knocked on and caught up with.
                    var touch = 0.5f - 0.5f * Mathf.Cos(t * 11f);
                    var at = hero.Position + Ahead(hero.Heading) * (0.62f + 0.42f * touch * Mathf.Clamp01(hero.Velocity.magnitude / 6f)) + Quaternion.Euler(0f, hero.Heading, 0f) * Vector3.right * 0.10f;
                    at.y = BallFlight.Radius;
                    s.m_Flight.Position = Vector3.Lerp(s.m_Flight.Position, at, 1f - Mathf.Exp(-18f * dt));
                }
                else
                {
                    if (hero.Doing == null && t < k_Gather + 0.1f)
                        hero.Start(FootballMotion.Gather);
                    if (hero.Doing == null && t is > k_Up and < k_Up + 0.1f)
                        hero.Start(FootballMotion.Monsoon);
                    var drift = t is > k_Up + 0.35f and < k_Touch + 0.5f ? 1.0f : 0f;
                    s.Go(0, dt, new Vector3(0f, 0f, drift), 0f);
                }
                var rise = Mathf.SmoothStep(0f, 1f, (t - k_Gather - 0.35f) / 0.9f);
                s.Hero.Pulse = t < k_Gather ? 0f : t < 4.53f ? rise * 0.55f : t < k_Touch ? 1f : Mathf.Lerp(1f, 0.25f, (t - k_Touch) / 1.2f);
                s.m_Pillar = t is > 4.53f and < 5.9f ? Mathf.Min(1f, (t - 4.53f) * 14f) * Mathf.SmoothStep(1f, 0f, (t - 5.1f) / 0.8f) : 0f;
                if (t >= 4.53f && t - dt < 4.53f)
                    s.Burst(hero.Position, 1f, FootballView.HomePulse, 40);

                // Up goes the ball, gravity brings it to the foot.
                if (!m_Lifted && t >= k_Up)
                {
                    m_Lifted = true;
                    var foot = m_Foot ?? hero.Position + new Vector3(0.3f, 2.2f, 0.9f);
                    s.m_Flight = BallFlight.At(s.m_Flight.Position, Aim(s.m_Flight.Position, foot, k_Touch - k_Up, Vector3.zero, Vector3.zero), new Vector3(6f, 0f, 0f));
                    s.m_Flying = true;
                }
                if (m_Lifted && !m_Struck)
                    s.m_Charge = Mathf.Clamp01((t - k_Up) * 0.9f) * 0.55f;
                if (!m_Struck && t >= k_Touch)
                {
                    m_Struck = true;
                    m_Foot = s.m_Root.InverseTransformPoint(s.Hero.Body.RightFoot.position);
                    m_From = s.m_Flight.Position;
                    s.m_Trail.Clear();
                    // Pushed up, then dragged down hard: the monsoon dive.
                    var push = new Vector3(0f, -9f, 0f);
                    var spin = new Vector3(34f, -30f, 0f);
                    s.m_Flight = BallFlight.At(m_From, Vector3.zero);
                    s.m_Flight.Push = push;
                    s.Hit(Aim(m_From, k_Goal, k_Flight, spin, push), spin);
                    s.m_Charge = 1f;
                    s.m_Cheer = 1f;
                    s.Burst(m_From, 1f, FootballView.HomePulse, 34);
                }

                // The keeper.
                var keeper = s.m_Players[13];
                keeper.Pulse = Mathf.SmoothStep(0f, 1f, (t - 6.0f) / 0.6f) * (t > k_Meet ? Mathf.Exp(-(t - k_Meet) * 2.5f) : 1f);
                if (keeper.Motion.Doing == null && t is > k_Meet - 0.56f and < k_Meet - 0.45f)
                    keeper.Motion.Start(FootballMotion.DiveRight);
                s.Go(13, dt, t > k_Meet - 0.42f && t < k_Meet + 0.25f ? new Vector3(-1.9f, 0f, -0.2f) : Vector3.zero, 180f, t < k_Meet - 0.5f ? Mathf.Clamp01(t - 4.5f) : 0f);
                if (!m_Met && t >= k_Meet)
                {
                    m_Met = true;
                    // Stronger, but it paid for it: slower and dimmer.
                    s.m_Flight.Velocity *= 0.62f;
                    s.m_Charge = 0.6f;
                    s.Burst(s.m_Flight.Position, 0.9f, Color.Lerp(k_AwayPulse, FootballView.HomePulse, 0.4f), 34);
                }
                if (m_Met)
                    s.m_Charge = 0.6f * Mathf.Exp(-(t - k_Meet) * 2.2f);

                // Everyone else reads the play.
                var ball = s.m_Flight.Position;
                var marker = s.m_Players[7].Motion;
                var sold = t is > 1.2f and < 1.9f;
                s.Go(7, dt, sold ? new Vector3(-4.6f, 0f, -0.6f) : t < 1.2f ? new Vector3((hero.Position.x - marker.Position.x) * 1.4f, 0f, -1.4f) : (hero.Position - marker.Position).normalized * (t < 3f ? 5f : 1.2f), sold ? 215f : null, t < 1.9f ? 1f : 0.2f);
                Run(s, 1, dt, new Vector3(-12f, 0f, 14f), 7f); Run(s, 2, dt, new Vector3(10f, 0f, 16f), 7f); Run(s, 3, dt, new Vector3(5f, 0f, 20f), 5f); Run(s, 4, dt, new Vector3(-5f, 0f, -4f), 4f); Run(s, 5, dt, new Vector3(6f, 0f, -6f), 4f); Run(s, 6, dt, new Vector3(0f, 0f, -22f), 2f);
                Run(s, 8, dt, new Vector3(-6.4f, 0f, 14f), 4f, ball); Run(s, 9, dt, new Vector3(5.6f, 0f, 14.5f), 4f, ball); Run(s, 10, dt, new Vector3(3.8f, 0f, 21f), 3.5f, ball); Run(s, 11, dt, new Vector3(-4.8f, 0f, 21.5f), 3.5f, ball); Run(s, 12, dt, new Vector3(9.5f, 0f, 18f), 5f, ball);
            }

            static void Run(FootballSetup s, int player, float dt, Vector3 to, float pace, Vector3? face = null)
            {
                var motion = s.m_Players[player].Motion;
                var way = to - motion.Position;
                way.y = 0f;
                var near = way.magnitude;
                float? heading = null;
                if (face is { } at)
                    heading = Mathf.Atan2(at.x - motion.Position.x, at.z - motion.Position.z) * Mathf.Rad2Deg;
                s.Go(player, dt, near < 0.3f ? Vector3.zero : way / near * Mathf.Min(pace, near * 1.6f), near < 0.6f ? Mathf.Atan2(s.m_Flight.Position.x - motion.Position.x, s.m_Flight.Position.z - motion.Position.z) * Mathf.Rad2Deg : heading, face != null ? 0.55f : 0f);
            }

            public (Vector3 at, Vector3 look, float view) Camera(FootballSetup s)
            {
                var t = s.m_Time;
                var hero = s.Hero.Motion;
                var ball = s.m_Flight.Position;
                Vector3 at, look;
                var view = 52f;
                var snap = m_Cam == default;
                if (t < k_Gather - 0.1f)
                {
                    // The Pro camera: behind and a little above, closer at a sprint, shaken by each stride.
                    var stride = Mathf.Abs(Mathf.Sin(t * 13f)) * 0.05f;
                    at = hero.Position + new Vector3(-hero.Position.x * 0.10f, 1.95f + stride, -4.5f);
                    look = hero.Position + new Vector3(0f, 1.15f, 4f);
                }
                else if (t < k_Up + 0.1f)
                {
                    var part = (t - k_Gather) / (k_Up - k_Gather);
                    var around = Mathf.Lerp(205f, 318f, Mathf.SmoothStep(0f, 1f, part));
                    at = hero.Position + Ahead(around) * -Mathf.Lerp(3.2f, 4.0f, part) + Vector3.up * Mathf.Lerp(0.55f, 0.75f, part);
                    look = hero.Position + Vector3.up * Mathf.Lerp(1.05f, 1.45f, part);
                    snap |= t < k_Gather;
                    view = 50f;
                }
                else if (t < k_Touch + 0.12f)
                {
                    at = hero.Position + new Vector3(2.9f, 0.70f, -1.9f);
                    look = hero.Position + new Vector3(0f, 1.85f, 0.45f);
                    snap |= t < k_Up + 0.14f;
                    view = 54f;
                }
                else if (t < k_Meet - 0.20f)
                {
                    at = ball + new Vector3(0.9f, 0.45f, -3.4f);
                    look = ball + new Vector3(0f, -0.1f, 4f);
                    snap |= t < k_Touch + 0.15f;
                    view = 62f;
                }
                else
                {
                    at = new Vector3(-6.0f, 1.0f, 25.4f);
                    look = new Vector3(-1.0f, 1.25f, 29.4f);
                    snap |= t < k_Meet - 0.17f;
                    view = 48f;
                }
                m_Cam = snap ? at : Vector3.Lerp(m_Cam, at, 0.22f);
                m_Look = snap ? look : Vector3.Lerp(m_Look, look, 0.28f);
                return (m_Cam, m_Look, view);
            }
        }

        // ---- The seven actions ----

        sealed class Actions : IScript
        {
            public const float Each = 2.3f;
            const float k_Touch = 1.15f;
            public float Length => Each * 12f;
            int m_Now = -1;
            bool m_Done;
            // Where the foot meets the ball, learnt the first time through.
            readonly Dictionary<int, Vector3> m_FootAt = new();
            public float Rate(float t) { var here = Mathf.Repeat(t, Each); return here is > k_Touch - 0.25f and < k_Touch + 0.15f ? 0.4f : 1f; }

            FootballMotion.Act Act => m_Now switch { 0 => FootballMotion.Pass, 1 => FootballMotion.Through, 2 => FootballMotion.Strike, 3 => FootballMotion.StepOver, 4 => FootballMotion.Roulette, 5 => FootballMotion.Tackle, 6 => FootballMotion.Slide, 7 => FootballMotion.Monsoon, 8 => FootballMotion.Header, 9 => FootballMotion.Bicycle, 10 => FootballMotion.Fouled, _ => FootballMotion.KneeSlide };

            public void Begin(FootballSetup s) => m_Now = -1;

            void Set(FootballSetup s)
            {
                for (var i = 0; i < 14; i++)
                    s.Put(i, i < 7 ? -14f : 14f, -26f + i % 7 * 3f, 0f);
                foreach (var player in s.m_Players)
                    player.Pulse = 0f;
                var speed = m_Now is 3 or 4 ? 4.6f : m_Now is 7 or 9 ? 0.6f : m_Now is 6 or 11 ? 7f : m_Now == 8 ? 4f : 5.5f;
                s.Put(0, 0f, -speed * k_Touch + (m_Now is 7 or 9 ? 0f : -0.3f), 0f, speed);
                s.Put(13, -14f, -20f, 0f);
                (s.m_Flying, s.m_Charge, s.m_Streak, s.m_Pillar, s.m_View.ShockAge, m_Done) = (false, 0f, 0f, 0f, 9f, false);
                s.m_Sparks.Clear();
                s.m_Trail.Clear();
                var foot = m_Now < 3 && m_FootAt.TryGetValue(m_Now, out var known) ? known : new Vector3(0.22f, 0f, 0.45f);
                s.m_Flight = BallFlight.At(new Vector3(foot.x, BallFlight.Radius, foot.z + 0.13f), Vector3.zero);
                if (m_Now is 5 or 6)
                    s.Put(7, m_Now == 6 ? 1.25f : 0.95f, 5.6f, 180f, 4f);
                else if (m_Now is 3 or 4)
                    s.Put(7, 0f, 4.2f, 180f);
                else if (m_Now == 10)
                    s.Put(7, -3.6f, -4.4f, 40f, 6f);
                // A cross to meet, in the air already.
                if (m_Now is 8 or 9)
                    s.m_Flight.Position = m_Now == 8 ? new Vector3(-5f, 1.2f, 8f) : new Vector3(-4f, 1f, 5.5f);
                else if (m_Now == 11)
                    s.m_Flight.Position = new Vector3(-6f, BallFlight.Radius, 9f);
            }

            public void Tick(FootballSetup s, float dt)
            {
                var part = (int)(s.m_Time / Each);
                if (part != m_Now)
                {
                    m_Now = part;
                    Set(s);
                }
                var t = s.m_Time - m_Now * Each;
                var hero = s.Hero.Motion;
                var act = Act;
                // Skills begin at their own start; everything else is timed to the touch.
                var start = k_Touch + (m_Now is 3 or 4 ? -0.3f : act.From);
                if (hero.Doing == null && t >= start && t < start + 0.05f)
                    hero.Start(act);
                var after = t - k_Touch;
                var pace = m_Now switch { 0 => after < 0f ? 5.5f : 3f, 1 => after < 0f ? 5.5f : 1.5f, 2 => after < 0f ? 5.5f : 2.5f, 3 => after < 0.25f ? 3.6f : 7.5f, 4 => after < 0.5f ? 3f : 7f, 5 => after < 0f ? 3.6f : 1.4f, 6 => after < 0.45f ? Mathf.Lerp(7f, 1.2f, (after + 0.2f) / 0.6f) : 1.5f, 7 => t is > 0.55f and < 1.7f ? 1f : 0f, 8 => 4f, 10 => after < 0f ? 5.5f : Mathf.Lerp(4f, 0f, after / 0.6f), 11 => Mathf.Lerp(7f, 0f, after / 1.0f), _ => 0f };
                var side = m_Now == 3 && after > 0.22f ? 4.5f : 0f;
                s.Go(0, dt, new Vector3(side, 0f, pace), m_Now == 3 && side > 0f ? 25f : 0f);

                if (m_Now is 3 or 4)
                {
                    var at = hero.Position + Ahead(hero.Heading) * 0.62f + Vector3.up * BallFlight.Radius;
                    s.m_Flight.Position = Vector3.Lerp(s.m_Flight.Position, at, 1f - Mathf.Exp(-(after < -0.3f ? 60f : 11f) * dt));
                    var fooled = after > 0f;
                    s.Go(7, dt, fooled ? new Vector3(m_Now == 3 ? -3.4f : 3.0f, 0f, 0.4f) : new Vector3(0f, 0f, -0.6f), fooled ? (m_Now == 3 ? 225f : 140f) : 180f, 1f);
                }
                else if (m_Now is 5 or 6)
                {
                    var rival = s.m_Players[7].Motion;
                    if (!m_Done)
                        s.m_Flight.Position = Vector3.Lerp(s.m_Flight.Position, rival.Position + new Vector3(m_Now == 6 ? -0.85f : -0.6f, BallFlight.Radius, -0.8f), 1f - Mathf.Exp(-40f * dt));
                    s.Go(7, dt, new Vector3(0f, 0f, after < 0f ? -4.2f : m_Now == 6 ? -1.6f : -0.8f), 180f, after < 0f ? 0f : 0.5f);
                }
                else if (m_Now == 7)
                {
                    s.Hero.Pulse = Mathf.SmoothStep(0f, 1f, t / 0.35f) * (after > 0f ? Mathf.Exp(-after * 0.8f) : 1f);
                    if (!s.m_Flying && t >= 0.15f)
                    {
                        s.m_Flying = true;
                        s.m_Flight.Velocity = Aim(s.m_Flight.Position, m_FootAt.TryGetValue(7, out var foot) ? foot : new Vector3(0.3f, 2.2f, 0.9f), k_Touch - 0.15f, Vector3.zero, Vector3.zero);
                    }
                    if (!m_Done)
                        s.m_Charge = Mathf.Clamp01(t) * 0.6f;
                    if (t >= 0.05f && t - dt < 0.05f)
                        s.Burst(hero.Position, 0.7f, FootballView.HomePulse, 20);
                }

                if (m_Now is 8 or 9 && !s.m_Flying && t >= 0.1f)
                    s.Hit(Aim(s.m_Flight.Position, m_FootAt.TryGetValue(m_Now, out var meet) ? meet : new Vector3(0f, 2f, 0.4f), k_Touch - 0.1f, Vector3.zero, Vector3.zero), Vector3.zero);
                if (m_Now == 10)
                {
                    var late = s.m_Players[7].Motion;
                    if (late.Doing == null && t >= k_Touch - 0.46f && t < k_Touch - 0.4f)
                        late.Start(FootballMotion.Slide);
                    s.Go(7, dt, new Vector3(3.6f, 0f, 4.6f).normalized * (after < 0.4f ? 5.4f : 0.6f), 40f);
                    if (after < 0f)
                        s.m_Flight.Position = hero.Position + new Vector3(0.1f, BallFlight.Radius, 0.75f);
                }
                if (m_Now == 11)
                {
                    s.m_Cheer = 1f;
                    s.Hero.Pulse = Mathf.SmoothStep(0f, 1f, after / 0.9f) * 0.45f;
                }
                if (!m_Done && after >= 0f)
                {
                    m_Done = true;
                    m_FootAt[m_Now] = m_Now == 8 ? s.m_Root.InverseTransformPoint(s.Hero.Head.position) + new Vector3(0f, 0.10f, 0.20f) : s.m_Root.InverseTransformPoint(s.Hero.Body.RightFoot.position);
                    var ball = s.m_Flight.Position;
                    switch (m_Now)
                    {
                        case 0: s.Hit(new Vector3(0.6f, 0.2f, 13f), new Vector3(90f, 0f, 0f)); s.m_Streak = 0.35f; break;
                        case 1: s.Hit(new Vector3(0.8f, 8.6f, 15.5f), new Vector3(-46f, 0f, 0f)); s.m_Streak = 0.55f; break;
                        case 2: s.Hit(new Vector3(-1.4f, 5.2f, 27f), new Vector3(-10f, 22f, 0f)); s.m_Streak = 1f; s.Burst(ball, 0f, new Color(0.7f, 0.85f, 1f), 9); break;
                        case 5: s.Hit(new Vector3(-2.6f, 1.2f, 2.4f), Vector3.zero); s.Burst(ball, 0f, new Color(1f, 0.9f, 0.7f), 7); break;
                        case 6: s.Hit(new Vector3(-6f, 2.4f, 5f), Vector3.zero); s.m_Streak = 0.4f; break;
                        case 8: s.Hit(new Vector3(1.5f, -2.5f, 15f), Vector3.zero); s.m_Streak = 0.5f; break;
                        case 9: s.Hit(new Vector3(0.6f, 1.5f, -22f), new Vector3(-20f, 0f, 0f)); s.m_Streak = 1f; s.Burst(ball, 0f, new Color(0.7f, 0.85f, 1f), 9); break;
                        case 10: s.Hit(new Vector3(1.2f, 0.4f, 5f), Vector3.zero); break;
                        case 7:
                            s.m_Trail.Clear();
                            s.Hit(new Vector3(-1f, 1.5f, 27f), new Vector3(34f, 0f, 0f));
                            s.m_Charge = 1f;
                            s.Burst(ball, 1f, FootballView.HomePulse, 34);
                            break;
                    }
                }
                // A slide throws up grass.
                if (m_Now is 6 or 10 or 11 && after is > -0.18f and < 0.5f)
                    s.m_Sparks.Add(((m_Now == 10 ? s.m_Players[7].Motion : hero).Position + new Vector3(0.1f, 0.03f, 0.35f), Quaternion.Euler(-28f, s.m_Time * 5000f % 120f - 60f, 0f) * Vector3.forward * 4.5f, s.m_Time, 0.014f, new Color(0.10f, 0.42f, 0.08f)));
                for (var i = 1; i < 14; i++)
                    if (i != 7 || m_Now is 0 or 1 or 2 or 7 or 8 or 9 or 11)
                        s.Go(i, dt, Vector3.zero, null, 0.2f);
            }

            public (Vector3 at, Vector3 look, float view) Camera(FootballSetup s)
            {
                var centre = new Vector3(0f, 0f, Mathf.Lerp(s.Hero.Motion.Position.z, 0.5f, 0.35f));
                return (centre + new Vector3(4.9f, 1.15f, -2.6f), centre + new Vector3(0f, m_Now is 1 or 7 or 8 or 9 ? 1.45f : 0.98f, 0.9f), 46f);
            }
        }

        // ---- Pictures and films ----

        public float View => 52f;

        public (string name, float yaw, float pitch, Action pose)[] Poses()
        {
            m_View.Prepare(true);
            // Once through to learn where the camera is at each moment, then again for each picture.
            var moments = new[] { ("8-run", 0.75f), ("9-step-over", 1.42f), ("10-sprint", 2.45f), ("11-gather", 4.30f), ("12-release", 4.74f), ("13-monsoon-dive", 6.66f), ("14-comet", 7.05f), ("15-save", 7.50f) };
            var attack = new Attack();
            var at = new Dictionary<string, (Vector3 eye, Quaternion turn)>();
            for (var pass = 0; pass < 2; pass++)
                Play(attack, float.MaxValue, (time, camera) =>
                {
                    foreach (var (name, when) in moments)
                        if (!at.ContainsKey(name) && time >= when && pass == 1)
                            at[name] = (camera.at, Quaternion.LookRotation(camera.look - camera.at));
                });
            var poses = new List<(string, float, float, Action)>();
            foreach (var (name, when) in moments)
            {
                var (eye, turn) = at[name];
                poses.Add((name, turn.eulerAngles.y, turn.eulerAngles.x, () =>
                {
                    m_Root.position = Vector3.zero;
                    Play(attack, when, null);
                    // The picture is taken from the middle of the world, so the world moves.
                    m_Root.position = -eye;
                    Draw(eye);
                }));
            }
            return poses.ToArray();
        }

        void Play(IScript script, float until, Action<float, (Vector3 at, Vector3 look, float view)> each)
        {
            Begin(script);
            while (m_Time < Mathf.Min(until, script.Length))
            {
                Advance(script, script.Rate(m_Time) / 30f);
                var camera = script.Camera(this);
                each?.Invoke(m_Time, camera);
            }
        }

        // Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.FootballSetup.Film -film <folder>
        //   -scene attack|actions [-from <seconds> -to <seconds>]: one picture for each thirtieth of a second.
        public static void Film()
        {
            var all = Environment.GetCommandLineArgs();
            string Argument(string name, string other = null) => Array.IndexOf(all, name) is var i and >= 0 ? all[i + 1] : other;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var folder = Argument("-film");
                Directory.CreateDirectory(folder);
                var stage = new FootballSetup();
                StereoBuilder.EnsureFolder(stage.Folder);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                stage.BuildScene(stage.Folder);
                stage.m_View.Prepare(true);
                Shader.SetGlobalFloat("_BBEnvDim", 0f);
                IScript script = Argument("-scene") == "actions" ? new Actions() : new Attack();
                stage.Play(script, float.MaxValue, null);
                var camera = new GameObject("Film").AddComponent<Camera>();
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 1000f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = target;
                var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                var frame = 0;
                // -scene places: a few moments of the attack in every place and weather. Else: -place city, -weather rain|snow.
                var places = Argument("-scene") == "places";
                var falling = Argument("-weather");
                stage.m_View.Stage(Argument("-place") == "city", falling == "rain" ? 1f : 0f, falling == "snow" ? 1f : 0f);
                void Save(string name)
                {
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), image.EncodeToJPG(92));
                }
                stage.Play(script, float.MaxValue, (time, view) =>
                {
                    camera.transform.SetPositionAndRotation(view.at, Quaternion.LookRotation(view.look - view.at));
                    camera.fieldOfView = view.view;
                    stage.Draw(view.at);
                    if (!places)
                        Save($"{frame:0000}");
                    else if (frame is 40 or 150 or 215 or 300)
                        for (var which = 0; which < 6; which++)
                        {
                            stage.m_View.Stage(which > 2, which % 3 == 1 ? 1f : 0f, which % 3 == 2 ? 1f : 0f);
                            stage.Draw(view.at);
                            Save($"{frame:0000}-{which}");
                        }
                    frame++;
                });
                Debug.Log($"[FootballFilm] {frame} frames, built after {EditorApplication.timeSinceStartup:F0} s");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[FootballFilm] {exception}");
                EditorApplication.Exit(1);
            }
        }
    }
}
