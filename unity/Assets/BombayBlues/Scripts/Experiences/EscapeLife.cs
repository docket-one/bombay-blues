using CardboardXR.Demos;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // What lives in an Escape : moving water, weather, things to touch. EscapeDemo
    // starts and stops it with the place, and passes on the pause and sound choices.
    public abstract class EscapeLife : MonoBehaviour
    {
        public abstract void Enter(CoreServices core);
        // running: false while the user pauses the place or the app is in the background. gain: 0..1.
        public abstract void Apply(bool running, float gain);
        public abstract void Exit();
        // Whether it rains here, and how hard (0..1).
        public virtual bool HasRain => false;
        public virtual void Rain(float level) { }
        // The gamepad's right trigger.
        public virtual void Act() { }
    }
}
