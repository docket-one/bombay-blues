using UnityEngine;

namespace BombayBlues.World
{
    // Every environment's sound, made as it plays (no audio files, nothing to license or download):
    //   rain: a wide hiss (two independent filtered noises, so it's wide in stereo) and drops ticking
    //     on glass (short resonant pings at random pitches);
    //   city: far below, a low rumble of traffic swelling and ebbing;
    //   surf: waves rolling in every 7 to 11 s, a swell of low noise that breaks into hiss;
    //   wind: a soft, gusting whistle of band-passed noise.
    // Each 0..1 (Escape's rain level sets Rain). Runs on the audio thread, allocation-free.
    [RequireComponent(typeof(AudioSource))]
    public class BBAmbience : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] float m_Rain = 0.7f;
        [SerializeField, Range(0f, 1f)] float m_City = 0.5f;
        [SerializeField, Range(0f, 1f)] float m_Surf;
        [SerializeField, Range(0f, 1f)] float m_Wind;
        [SerializeField, Range(0f, 1f)] float m_Volume = 0.35f;

        // Read on the audio thread.
        volatile float m_RainNow;
        volatile float m_CityNow;
        volatile float m_SurfNow;
        volatile float m_WindNow;
        volatile float m_VolumeNow;
        // Surf: where in the current wave, and how long it lasts; wind: its band-pass and gust.
        float m_WavePhase, m_WaveSeconds = 9f, m_SurfLow, m_SurfHigh, m_SurfPrev;
        float m_WindBand1, m_WindBand2, m_Gust, m_GustTarget;
        int m_GustCountdown;

        int m_SampleRate;
        uint m_Seed = 22695477u;
        // Per channel: band-passed hiss (a high-pass of a low-pass) and the rumble's low-pass.
        float m_LowL, m_LowR, m_HighL, m_HighR, m_PrevL, m_PrevR, m_RumbleL, m_RumbleR;
        // The drop ping: a decaying resonator, and where it sits between the ears.
        float m_PingY1, m_PingY2, m_PingA1, m_PingA2, m_PingGain, m_PingPan;
        float m_Swell, m_SwellTarget;
        int m_SwellCountdown;

        public float Rain
        {
            get => m_Rain;
            set => m_Rain = Mathf.Clamp01(value);
        }

        public void Set(float rain, float city, float surf, float wind)
        {
            m_Rain = rain;
            m_City = city;
            m_Surf = surf;
            m_Wind = wind;
        }

        void Awake()
        {
            m_SampleRate = AudioSettings.outputSampleRate;
            var source = GetComponent<AudioSource>();
            // An AudioSource plays OnAudioFilterRead's output only while it plays something.
            source.clip = null;
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = true;
            if (!source.isPlaying)
                source.Play();
        }

        void Update()
        {
            m_RainNow = m_Rain;
            m_CityNow = m_City;
            m_SurfNow = m_Surf;
            m_WindNow = m_Wind;
            m_VolumeNow = m_Volume;
        }

        float Noise()
        {
            m_Seed = m_Seed * 1664525u + 1013904223u;
            return (m_Seed >> 9) * (1f / 4194304f) - 1f;
        }

        void StartPing()
        {
            // A drop on glass: 1.8 to 5 kHz, gone in about 30 ms.
            var frequency = 1800f + (Noise() * 0.5f + 0.5f) * 3200f;
            var r = Mathf.Exp(-1f / (0.006f * m_SampleRate));
            m_PingA1 = 2f * r * Mathf.Cos(2f * Mathf.PI * frequency / m_SampleRate);
            m_PingA2 = -r * r;
            m_PingGain = 0.08f + (Noise() * 0.5f + 0.5f) * 0.12f;
            m_PingPan = Noise();
            m_PingY1 += m_PingGain;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_SampleRate <= 0)
                return;
            var rain = m_RainNow;
            var city = m_CityNow;
            var surf = m_SurfNow;
            var wind = m_WindNow;
            var volume = m_VolumeNow;
            var surfLowA = 1f - Mathf.Exp(-2f * Mathf.PI * 400f / m_SampleRate);
            var windF = 2f * Mathf.Sin(Mathf.PI * 650f / m_SampleRate);
            var dt = 1f / m_SampleRate;
            // Filter coefficients: hiss between about 500 Hz and 7 kHz, rumble under 150 Hz.
            var lowA = 1f - Mathf.Exp(-2f * Mathf.PI * 7000f / m_SampleRate);
            var highA = Mathf.Exp(-2f * Mathf.PI * 500f / m_SampleRate);
            var rumbleA = 1f - Mathf.Exp(-2f * Mathf.PI * 150f / m_SampleRate);
            var pingChance = rain * rain * 18f / m_SampleRate;
            var hiss = 0.22f * rain;
            for (var i = 0; i < data.Length; i += channels)
            {
                if (--m_SwellCountdown <= 0)
                {
                    // Traffic swells and ebbs over a few seconds.
                    m_SwellTarget = 0.4f + (Noise() * 0.5f + 0.5f) * 0.6f;
                    m_SwellCountdown = m_SampleRate * 3;
                }
                m_Swell += (m_SwellTarget - m_Swell) * 2e-5f;

                var nl = Noise();
                var nr = Noise();
                m_LowL += (nl - m_LowL) * lowA;
                m_LowR += (nr - m_LowR) * lowA;
                m_HighL = highA * (m_HighL + m_LowL - m_PrevL);
                m_HighR = highA * (m_HighR + m_LowR - m_PrevR);
                m_PrevL = m_LowL;
                m_PrevR = m_LowR;
                m_RumbleL += (Noise() - m_RumbleL) * rumbleA;
                m_RumbleR += (Noise() - m_RumbleR) * rumbleA;

                if (Noise() * 0.5f + 0.5f < pingChance)
                    StartPing();
                var ping = m_PingA1 * m_PingY1 + m_PingA2 * m_PingY2;
                m_PingY2 = m_PingY1;
                m_PingY1 = ping;

                var rumble = city * m_Swell * 1.4f;
                var left = m_HighL * hiss + m_RumbleL * rumble + ping * (0.5f - m_PingPan * 0.5f);
                var right = m_HighR * hiss + m_RumbleR * rumble + ping * (0.5f + m_PingPan * 0.5f);

                if (surf > 0f)
                {
                    // A wave: builds for 40% of its length, breaks, and drains away hissing.
                    m_WavePhase += dt / m_WaveSeconds;
                    if (m_WavePhase >= 1f)
                    {
                        m_WavePhase = 0f;
                        m_WaveSeconds = 7f + (Noise() * 0.5f + 0.5f) * 4f;
                    }
                    var p = m_WavePhase;
                    var body = p < 0.4f ? p / 0.4f : Mathf.Exp(-(p - 0.4f) * 5f);
                    var wash = p < 0.4f ? 0f : Mathf.Exp(-(p - 0.4f) * 3f) * Mathf.Min(1f, (p - 0.4f) * 20f);
                    var n = Noise();
                    m_SurfLow += (n - m_SurfLow) * surfLowA;
                    m_SurfHigh = 0.98f * (m_SurfHigh + n - m_SurfPrev);
                    m_SurfPrev = n;
                    var wave = (m_SurfLow * body * 1.6f + m_SurfHigh * wash * 0.25f) * surf;
                    left += wave;
                    right += wave * 0.9f + m_SurfHigh * wash * 0.03f * surf;
                }

                if (wind > 0f)
                {
                    if (--m_GustCountdown <= 0)
                    {
                        m_GustTarget = 0.2f + (Noise() * 0.5f + 0.5f) * 0.8f;
                        m_GustCountdown = m_SampleRate * 2;
                    }
                    m_Gust += (m_GustTarget - m_Gust) * 1e-5f;
                    // A state-variable band-pass round 650 Hz, gently resonant.
                    var input = Noise();
                    m_WindBand2 += windF * m_WindBand1;
                    var high = input - m_WindBand2 - 0.6f * m_WindBand1;
                    m_WindBand1 += windF * high;
                    var whistle = m_WindBand1 * 0.35f * wind * m_Gust;
                    left += whistle;
                    right += whistle * 0.8f;
                }
                data[i] = left * volume;
                if (channels > 1)
                {
                    data[i + 1] = right * volume;
                    for (var c = 2; c < channels; c++)
                        data[i + c] = 0f;
                }
            }
        }
    }
}
