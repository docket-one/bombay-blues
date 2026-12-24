using System.Threading;
using BombayBlues.Input;
using BombayBlues.Platform;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BombayBlues.Experiences
{
    // An Escape whose thing to touch is a brass temple bell in reach: a fingertip or palm that meets it
    // rings it as hard as it was struck; so does a pinch, a tap or the gamepad's right trigger while
    // pointing at it. It also keeps the place's clock, and its rain. The bell's sound is made as it plays:
    // the partials of a real bell, the high ones dying first.
    [RequireComponent(typeof(AudioSource))]
    public class EscapeBell : EscapeLife, IPointerClickHandler
    {
        static readonly int s_Time = Shader.PropertyToID("_EscapeTime");
        static readonly int s_Swell = Shader.PropertyToID("_EscapeSwell");
        static readonly int s_Rain = Shader.PropertyToID("_NatRain");
        // Against the strike note: hum, prime, tierce, quint, nominal and above; how loud; how long (s).
        static readonly float[] s_Partial = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.74f, 4.07f };
        static readonly float[] s_Loud = { 0.30f, 0.34f, 0.22f, 0.10f, 0.26f, 0.12f, 0.07f };
        static readonly float[] s_Long = { 6.5f, 4.2f, 3.0f, 2.0f, 1.8f, 0.8f, 0.35f };
        const float k_AgainSeconds = 0.35f;

        [SerializeField] Transform m_Bell;
        [Tooltip("From the hook down to the middle of the bell, and how far from there it can be touched (m).")]
        [SerializeField] float m_Drop = 0.35f;
        [SerializeField] float m_Reach = 0.11f;
        [SerializeField] float m_Note = 620f;
        [SerializeField] bool m_Raining;

        readonly BellSwing m_Swing = new();
        readonly Vector3?[] m_Tips = new Vector3?[2];
        readonly float[] m_Level = new float[7];
        readonly float[] m_Angles = new float[7];
        CoreServices m_Core;
        AudioSource m_Source;
        bool m_Running;
        float m_Clock, m_RungAt = -10f, m_Rate, m_GainNow;
        volatile float m_Gain, m_Left = 0.7f, m_Right = 0.7f;
        float m_Struck;
        int m_Ready;

        public override bool HasRain => m_Raining;
        public float Swinging => m_Swing.Angle.magnitude;

        void Awake()
        {
            m_Rate = AudioSettings.outputSampleRate;
            m_Source = GetComponent<AudioSource>();
            m_Source.clip = null;
            m_Source.loop = true;
            m_Source.spatialBlend = 0f;
        }

        public override void Enter(CoreServices core)
        {
            m_Core = core;
            m_Clock = 0f;
            Shader.SetGlobalFloat(s_Time, 0f);
            // Where there is no rain to choose, its drifting snow always falls.
            if (!m_Raining)
                Shader.SetGlobalFloat(s_Rain, 1f);
            Shader.SetGlobalFloat(s_Swell, UI.BBFade.ReduceMotion ? 0.5f : 1f);
            m_Source.Play();
        }

        public override void Apply(bool running, float gain)
        {
            m_Running = running;
            m_Gain = gain;
            m_Tips[0] = m_Tips[1] = null;
        }

        public override void Rain(float level) => Shader.SetGlobalFloat(s_Rain, level);

        public override void Exit()
        {
            m_Source.Stop();
            m_Core = null;
        }

        public void OnPointerClick(PointerEventData _) => Ring(0.6f, m_Core != null ? m_Core.Head.forward : Vector3.forward);

        public override void Act()
        {
            // The bell is a click target already: only answer when nothing else is being pointed at.
            if (m_Core != null && !GazePointer.IsInteractive(m_Core.Gaze.Target))
                Ring(0.6f, m_Core.Head.forward);
        }

        // How hard a hand at this speed (m/s) strikes, 0..1.
        public static float Strength(float speed) => Mathf.Clamp01(Mathf.InverseLerp(0.05f, 1.6f, speed)) * 0.8f + 0.2f;

        void Ring(float strength, Vector3 toward)
        {
            if (m_Core == null || !m_Running || Time.unscaledTime - m_RungAt < k_AgainSeconds)
                return;
            m_RungAt = Time.unscaledTime;
            m_Swing.Push(new Vector2(toward.z, toward.x).normalized * (1.6f * strength));
            m_Struck = strength;
            Volatile.Write(ref m_Ready, 1);
            Haptics.Tick();
            Debug.Log($"[Bell] Rung at {strength:F2}");
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var away = Mathf.DeltaAngle(m_Core.Head.eulerAngles.y, BeachShore.Yaw(m_Bell.position - m_Core.Head.position)) * Mathf.Deg2Rad;
            (m_Left, m_Right) = BeachSurf.Ears(away);
            if (!m_Running)
                return;
            m_Clock += Time.deltaTime;
            Shader.SetGlobalFloat(s_Time, m_Clock);
            if (!GazePointer.SystemInputActive)
                Hands();
            m_Swing.Advance(Time.deltaTime);
            m_Bell.localRotation = Quaternion.Euler(-m_Swing.Angle.x * Mathf.Rad2Deg, 0f, m_Swing.Angle.y * Mathf.Rad2Deg);
        }

        void Hands()
        {
            var gestures = BBGestures.Instance;
            for (var hand = 0; hand < 2; hand++)
            {
                if (gestures == null || !gestures.IsTracking(hand))
                {
                    m_Tips[hand] = null;
                    continue;
                }
                var tracked = gestures.Tracker.Hands[hand];
                var middle = m_Bell.TransformPoint(Vector3.down * m_Drop);
                var tip = tracked.Joints[HandGeometry.IndexTip];
                var palm = tracked.PalmCentre;
                var near = Vector3.Distance(tip, middle) < Vector3.Distance(palm, middle) ? tip : palm;
                var inside = Vector3.Distance(near, middle) < m_Reach;
                // Only on the way in: a hand resting on the bell doesn't ring it again.
                if (inside && m_Tips[hand] is { } last && Vector3.Distance(last, middle) >= m_Reach)
                {
                    var velocity = gestures.Velocity(hand);
                    Ring(Strength(velocity.magnitude), velocity.sqrMagnitude > 0.01f ? velocity : middle - near);
                }
                m_Tips[hand] = near;
            }
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Rate <= 0f || channels < 1)
                return;
            if (Interlocked.Exchange(ref m_Ready, 0) == 1)
            {
                for (var i = 0; i < m_Level.Length; i++)
                    // Struck softly, a bell sounds rounder: less of its high partials.
                    m_Level[i] = Mathf.Min(1.2f, m_Level[i] + s_Loud[i] * m_Struck * Mathf.Lerp(i < 4 ? 1f : 0.35f, 1f, m_Struck));
            }
            var dt = 1f / m_Rate;
            for (var s = 0; s < data.Length; s += channels)
            {
                m_GainNow += (m_Gain - m_GainNow) * 0.001f;
                var sum = 0f;
                for (var i = 0; i < m_Level.Length; i++)
                {
                    m_Angles[i] += 2f * Mathf.PI * m_Note * s_Partial[i] * dt;
                    if (m_Angles[i] > 2f * Mathf.PI)
                        m_Angles[i] -= 2f * Mathf.PI;
                    sum += Mathf.Sin(m_Angles[i]) * m_Level[i];
                }
                sum *= m_GainNow * 0.34f;
                data[s] = sum * m_Left;
                if (channels > 1)
                    data[s + 1] = sum * m_Right;
                for (var c = 2; c < channels; c++)
                    data[s + c] = 0f;
            }
            for (var i = 0; i < m_Level.Length; i++)
                m_Level[i] *= Mathf.Exp(-(data.Length / channels) * dt * 3f / s_Long[i]);
        }
    }
}
