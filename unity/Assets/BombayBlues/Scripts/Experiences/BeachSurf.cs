using System.Threading;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // The sound of the waves you see: each breaks, washes up and drains back in time with the water
    // (BeachShore.Phase), from where the sea is as the head turns, with a plink and spray for each stone or
    // fingertip that touches it. Made as it plays, like BBAmbience: no files. Allocation-free on the audio
    // thread.
    [RequireComponent(typeof(AudioSource))]
    public class BeachSurf : MonoBehaviour
    {
        const int k_Voices = 4;
        // The middle of the bay.
        const float k_SeaYaw = -28f;

        struct Voice
        {
            public float Age, Strength, Pan, Pitch, Angle, Low;
        }

        // Which way the fire is, and how near its next crackle.
        public float FireYaw;

        readonly Voice[] m_Voices = new Voice[k_Voices];
        // Splashes on their way to the audio thread: filled, then marked ready.
        readonly Vector3[] m_Sent = new Vector3[k_Voices];
        readonly int[] m_Ready = new int[k_Voices];
        int m_NextVoice;

        volatile float m_Gain, m_Clock, m_Left = 0.7f, m_Right = 0.7f, m_Bright = 1f, m_FireLeft = 0.7f, m_FireRight = 0.7f;
        float m_Snap, m_SnapFall = 0.99f, m_SnapLow;
        float m_Rate, m_Phase, m_GainNow, m_LeftNow, m_RightNow, m_BrightNow;
        float m_LowA, m_LowB, m_Band, m_HissL, m_HissR;
        float m_RollTo, m_WashTo, m_DrainTo, m_RollNow, m_WashNow, m_DrainNow;
        uint m_Seed = 22695477u;

        void Awake()
        {
            m_Rate = AudioSettings.outputSampleRate;
            for (var i = 0; i < k_Voices; i++)
                m_Voices[i].Age = 10f;
            var source = GetComponent<AudioSource>();
            source.clip = null;
            source.loop = true;
            source.spatialBlend = 0f;
        }

        public void Play(bool play)
        {
            var source = GetComponent<AudioSource>();
            if (play && !source.isPlaying)
                source.Play();
            else if (!play)
                source.Stop();
        }

        public void Follow(float clock, float headYaw, float gain)
        {
            m_Clock = clock;
            m_Gain = gain;
            var away = Mathf.DeltaAngle(headYaw, k_SeaYaw) * Mathf.Deg2Rad;
            (m_Left, m_Right) = Ears(away);
            (m_FireLeft, m_FireRight) = Ears(Mathf.DeltaAngle(headYaw, FireYaw) * Mathf.Deg2Rad);
            // With your back to it the hiss dulls, as your head shades it.
            m_Bright = 0.7f + 0.3f * Mathf.Cos(away);
        }

        // Left and right loudness of something this many radians to the right.
        public static (float left, float right) Ears(float away)
        {
            var side = Mathf.Sin(away) * 0.6f;
            return (Mathf.Sqrt(0.5f * (1f - side)), Mathf.Sqrt(0.5f * (1f + side)));
        }

        public void Splash(Vector3 point, Transform head, float strength)
        {
            var slot = m_NextVoice;
            m_NextVoice = (m_NextVoice + 1) % k_Voices;
            if (Volatile.Read(ref m_Ready[slot]) != 0)
                return;
            var away = Mathf.DeltaAngle(head.eulerAngles.y, BeachShore.Yaw(point - head.position)) * Mathf.Deg2Rad;
            m_Sent[slot] = new Vector3(Mathf.Clamp01(strength), Mathf.Sin(away) * 0.7f, Random.Range(0.85f, 1.2f));
            Volatile.Write(ref m_Ready[slot], 1);
        }

        // How loud the breaking wave, its wash and the draining water are, through one wave.
        public static (float roll, float wash, float drain) Loudness(float phase)
        {
            var roll = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.92f, phase)) + (phase < 0.2f ? Mathf.SmoothStep(1f, 0f, phase / 0.2f) : 0f);
            var wash = phase > 0.8f ? Mathf.SmoothStep(0f, 0.7f, (phase - 0.8f) / 0.2f)
                : phase < 0.12f ? Mathf.Lerp(0.7f, 1f, phase / 0.12f) : Mathf.SmoothStep(1f, 0f, (phase - 0.12f) / 0.3f);
            var drain = Mathf.Sin(Mathf.Clamp01((phase - 0.25f) / 0.6f) * Mathf.PI);
            return (roll, wash, drain);
        }

        float Noise()
        {
            m_Seed = m_Seed * 1664525u + 1013904223u;
            return (m_Seed >> 9) * (1f / 4194304f) - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Rate <= 0f || channels < 1)
                return;
            for (var v = 0; v < k_Voices; v++)
            {
                if (Volatile.Read(ref m_Ready[v]) == 0)
                    continue;
                var sent = m_Sent[v];
                m_Voices[v] = new Voice { Strength = sent.x, Pan = sent.y, Pitch = sent.z };
                Volatile.Write(ref m_Ready[v], 0);
            }
            var dt = 1f / m_Rate;
            // Ease onto the water's own phase, so frames arriving unevenly never click.
            var behind = Mathf.Repeat(BeachShore.Phase(m_Clock) - m_Phase + 0.5f, 1f) - 0.5f;
            m_Phase = Mathf.Repeat(m_Phase + (Mathf.Abs(behind) > 0.1f ? behind : behind * 0.1f), 1f);
            var (roll, wash, drain) = Loudness(m_Phase);
            var low = 1f - Mathf.Exp(-2f * Mathf.PI * 180f * dt);
            var mid = 1f - Mathf.Exp(-2f * Mathf.PI * 900f * dt);
            var smooth = 1f - Mathf.Exp(-dt * 12f);
            m_RollTo = roll; m_WashTo = wash; m_DrainTo = drain;
            for (var i = 0; i < data.Length; i += channels)
            {
                m_GainNow += (m_Gain - m_GainNow) * smooth;
                m_LeftNow += (m_Left - m_LeftNow) * smooth;
                m_RightNow += (m_Right - m_RightNow) * smooth;
                m_BrightNow += (m_Bright - m_BrightNow) * smooth;
                m_RollNow += (m_RollTo - m_RollNow) * smooth;
                m_WashNow += (m_WashTo - m_WashNow) * smooth;
                m_DrainNow += (m_DrainTo - m_DrainNow) * smooth;
                var a = Noise();
                var b = Noise();
                m_LowA += (a - m_LowA) * low;
                m_LowB += (m_LowA - m_LowB) * low;
                m_Band += (b - m_Band) * mid;
                m_HissL += (a - m_HissL) * 0.55f;
                m_HissR += (b - m_HissR) * 0.55f;
                var body = m_LowB * (0.25f + m_RollNow) * 3.2f + (m_Band - m_LowA) * (m_RollNow * 0.35f + m_WashNow * 0.5f);
                var fizz = (m_WashNow * 0.16f + m_DrainNow * 0.05f + 0.012f) * m_BrightNow;
                var left = (body + (m_HissL - m_Band) * fizz) * m_LeftNow;
                var right = (body + (m_HissR - m_Band) * fizz) * m_RightNow;

                // The fire: a low flutter, and wood snapping about seven times a second, some louder.
                if (a * 0.5f + 0.5f < 7f * dt)
                {
                    var hard = b * 0.5f + 0.5f;
                    m_Snap = 0.10f + 0.6f * hard * hard * hard;
                    m_SnapFall = Mathf.Exp(-dt / (0.0015f + 0.006f * hard));
                }
                m_Snap *= m_SnapFall;
                m_SnapLow += (b * m_Snap - m_SnapLow) * 0.5f;
                var fire = m_SnapLow * 0.5f + m_LowA * 0.10f;
                left += fire * m_FireLeft;
                right += fire * m_FireRight;

                for (var v = 0; v < k_Voices; v++)
                {
                    if (m_Voices[v].Age > 0.7f)
                        continue;
                    ref var voice = ref m_Voices[v];
                    voice.Age += dt;
                    // The bubble's rising note, and the spray falling back.
                    voice.Angle += 2f * Mathf.PI * (420f + 1900f * voice.Age) * voice.Pitch * dt;
                    voice.Low += (b - voice.Low) * 0.3f;
                    var bubble = Mathf.Sin(voice.Angle) * Mathf.Exp(-voice.Age * 26f) * 0.4f;
                    var spray = voice.Low * Mathf.Exp(-voice.Age * 9f) * 0.3f * voice.Strength;
                    var sound = (bubble + spray) * (0.3f + 0.7f * voice.Strength) * Mathf.Min(1f, voice.Age * 700f);
                    left += sound * (1f - voice.Pan) * 0.7f;
                    right += sound * (1f + voice.Pan) * 0.7f;
                }

                data[i] = left * m_GainNow * 0.5f;
                if (channels > 1)
                {
                    data[i + 1] = right * m_GainNow * 0.5f;
                    for (var c = 2; c < channels; c++)
                        data[i + c] = 0f;
                }
            }
            m_Phase = Mathf.Repeat(m_Phase + data.Length / channels * dt / BeachShore.Period, 1f);
        }

    }
}
