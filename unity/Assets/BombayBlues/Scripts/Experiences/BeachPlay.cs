using BombayBlues.Input;
using BombayBlues.Platform;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BombayBlues.Experiences
{
    // What Starlit Beach does when it's touched (docs/design.md 6). A hand passing over the water leaves a
    // glowing wake where it points; a pinch there drops a ring. The stones on the rock can be picked up and
    // skipped across the bay. With no hand seen, a tap (or the gamepad's right trigger) throws a stone at
    // the water you look at. Logs [Beach].
    [DefaultExecutionOrder(-70)]
    public class BeachPlay : EscapeLife
    {
        // Moving less than this leaves no mark, so a resting hand's jitter doesn't flicker.
        const float k_WakeSpacing = 0.12f;
        const float k_SetDownSpeed = 0.35f;
        const float k_ReturnSeconds = 2.5f;
        const float k_SettleSeconds = 0.2f;

        [SerializeField] BeachWater m_Water;
        [SerializeField] BeachSurf m_Surf;
        [SerializeField] BBGrabbable[] m_Stones;

        sealed class Stone
        {
            public BBGrabbable Item;
            public Pose Home;
            public StoneFlight Flight;
            // Counting down to when it is back on the rock; under 0: it's there, held or flying.
            public float Away = -1f;
            public float Settle = 1f;
        }

        readonly Vector3?[] m_Last = new Vector3?[2];
        readonly bool[] m_Pinched = new bool[2];
        Stone[] m_All = System.Array.Empty<Stone>();
        CoreServices m_Core;
        BBHandCursor m_Cursor;
        bool m_Running;
        float m_Gain;

        public override void Enter(CoreServices core)
        {
            m_Core = core;
            m_Cursor = FindFirstObjectByType<BBHandCursor>();
            m_Water.Begin(0f, BBFade.ReduceMotion);
            m_All = new Stone[m_Stones.Length];
            for (var i = 0; i < m_All.Length; i++)
            {
                var stone = new Stone
                {
                    Item = m_Stones[i],
                    Home = new Pose(m_Stones[i].transform.position, m_Stones[i].transform.rotation),
                    Flight = new StoneFlight(-BeachShore.Eye, BeachShore.IsWater),
                };
                m_All[i] = stone;
                stone.Item.Grabbed += _ =>
                {
                    stone.Flight.Stop();
                    stone.Away = -1f;
                };
                stone.Item.Released += (_, velocity) => LetGo(stone, velocity);
            }
            m_Surf.Play(true);
        }

        public override void Apply(bool running, float gain)
        {
            m_Running = running;
            m_Gain = gain;
            m_Last[0] = m_Last[1] = null;
        }

        public override void Exit()
        {
            m_Surf.Play(false);
            m_Water.Release();
            m_Core = null;
        }

        void LetGo(Stone stone, Vector3 velocity)
        {
            if (velocity.magnitude < k_SetDownSpeed)
                stone.Away = k_SettleSeconds;
            else
                stone.Flight.Launch(stone.Item.transform.position, StoneFlight.FromHand(velocity));
        }

        void Update()
        {
            if (m_Core == null)
                return;
            m_Surf.Follow(m_Water.Clock, m_Core.Head.eulerAngles.y, m_Gain);
            if (!m_Running)
                return;
            if (!GazePointer.SystemInputActive)
            {
                var seen = Hands();
                var press = Pointer.current?.press;
                if (!seen && press != null && press.wasPressedThisFrame)
                    Act();
            }
            foreach (var stone in m_All)
                Move(stone, Time.deltaTime);
            m_Water.Advance(Time.deltaTime);
        }

        // Each hand's wake and rings. False while neither hand is seen.
        bool Hands()
        {
            var gestures = BBGestures.Instance;
            var seen = false;
            for (var hand = 0; hand < 2; hand++)
            {
                if (gestures == null || !gestures.IsTracking(hand))
                {
                    m_Last[hand] = null;
                    m_Pinched[hand] = false;
                    continue;
                }
                seen = true;
                var pinched = gestures.Feed != null && gestures.Feed.IsPinchingHand(hand);
                var began = pinched && !m_Pinched[hand];
                m_Pinched[hand] = pinched;
                var busy = BBGrabber.Instance != null && BBGrabber.Instance.IsHolding(hand);
                // The cursor hand's button always wins over the water behind it.
                var onButton = m_Cursor != null && m_Cursor.CursorHand == hand && GazePointer.IsInteractive(m_Core.Gaze.Target);
                if (busy || onButton || m_Cursor == null || !m_Cursor.TryGetAim(hand, out var ray) || !BeachShore.TryHit(ray, out var point))
                {
                    m_Last[hand] = null;
                    continue;
                }
                if (began)
                {
                    Splash(point, 0.7f);
                    Haptics.Tick();
                }
                Wake(hand, point);
            }
            return seen;
        }

        void Wake(int hand, Vector3 point)
        {
            if (m_Last[hand] is not { } last)
            {
                m_Last[hand] = point;
                return;
            }
            var moved = Vector3.Distance(last, point);
            if (moved < k_WakeSpacing)
                return;
            m_Last[hand] = point;
            // A jump is the hand being found again somewhere else, not a sweep.
            if (moved > 2.5f)
                return;
            var marks = Mathf.Min(3, Mathf.CeilToInt(moved / (k_WakeSpacing * 2f)));
            for (var i = 1; i <= marks; i++)
                m_Water.Touch(Vector3.Lerp(last, point, i / (float)marks), 0.16f, 0.03f, 0.55f);
        }

        void Splash(Vector3 point, float strength)
        {
            m_Water.Touch(point, Mathf.Lerp(0.16f, 0.3f, strength), Mathf.Lerp(0.12f, 0.35f, strength), Mathf.Lerp(0.6f, 1.2f, strength));
            m_Surf.Splash(point, m_Core.Head, strength);
        }

        // Throws the next stone at the water in the middle of the view.
        public override void Act()
        {
            if (m_Core == null || !m_Running || GazePointer.SystemInputActive || GazePointer.IsInteractive(m_Core.Gaze.Target))
                return;
            if (!BeachShore.TryHit(new Ray(m_Core.Head.position, m_Core.Head.forward), out var point))
                return;
            foreach (var stone in m_All)
            {
                if (stone.Item.IsHeld || stone.Flight.Flying || stone.Away >= 0f)
                    continue;
                stone.Flight.Launch(stone.Item.transform.position, StoneFlight.Aim(stone.Item.transform.position, point));
                return;
            }
        }

        void Move(Stone stone, float dt)
        {
            var body = stone.Item.transform;
            if (stone.Item.IsHeld)
                return;
            if (stone.Flight.Flying)
            {
                stone.Flight.Advance(dt, (what, point, fall) =>
                {
                    if (what != StoneFlight.Event.Sand)
                        Splash(point, Mathf.Clamp01(fall / 5f));
                    if (what == StoneFlight.Event.Skip)
                        return;
                    stone.Away = k_ReturnSeconds;
                    if (what == StoneFlight.Event.Sink)
                        body.gameObject.SetActive(false);
                    Debug.Log($"[Beach] A stone {(what == StoneFlight.Event.Sink ? "sank" : "landed on the sand")} {new Vector2(point.x, point.z).magnitude:F1} m away after {stone.Flight.Skips} skips");
                });
                body.position = stone.Flight.Position;
                body.Rotate(0f, 900f * dt, 0f, Space.World);
                return;
            }
            if (stone.Away >= 0f)
            {
                stone.Away -= dt;
                if (stone.Away >= 0f)
                    return;
                body.gameObject.SetActive(true);
                body.SetPositionAndRotation(stone.Home.position, stone.Home.rotation);
                stone.Settle = 0f;
            }
            if (stone.Settle < 1f)
            {
                stone.Settle = Mathf.Min(1f, stone.Settle + dt / k_SettleSeconds);
                body.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, BBEase.EaseOut(stone.Settle));
            }
        }
    }
}
