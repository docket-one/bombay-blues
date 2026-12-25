using UnityEngine;

namespace BombayBlues.Experiences
{
    // Plays CircuitSound as it is made.
    [RequireComponent(typeof(AudioSource))]
    public sealed class CircuitVoice : MonoBehaviour
    {
        CircuitSound m_Sound;
        volatile float m_Loud;
        float m_Now;

        void Awake()
        {
            m_Sound = new CircuitSound(AudioSettings.outputSampleRate);
            var source = GetComponent<AudioSource>();
            (source.clip, source.loop, source.spatialBlend) = (null, true, 0f);
            source.Play();
        }

        public void Hear(CircuitCar car, float wet, CircuitSound.Other[] others, float loud, float gun = 0f)
        {
            m_Sound.Hear(car, wet, others, gun);
            m_Loud = loud;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Sound == null)
                return;
            m_Now = Mathf.MoveTowards(m_Now, m_Loud, 0.06f);
            m_Sound.Fill(data, channels, m_Now);
        }
    }
}
