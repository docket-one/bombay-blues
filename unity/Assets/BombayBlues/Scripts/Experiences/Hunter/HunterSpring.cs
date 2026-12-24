using UnityEngine;

namespace BombayBlues.Experiences
{
    // A weight on a damped spring: what makes flesh follow late and settle. Steady at any frame time.
    public struct HunterSpring
    {
        public Vector3 At, Speed;

        // `goal` is where it should be at the end of this step. (Adding its speed on top threw every joint ahead of the body.)
        public void Follow(Vector3 goal, Vector3 goalSpeed, float hertz, float damping, float dt)
        {
            // The implicit step, so a long frame can never make it explode.
            float w = 2f * Mathf.PI * hertz, k = w * w * dt, c = 2f * damping * w;
            Speed = (Speed + k * (goal - At) + c * dt * goalSpeed) / (1f + c * dt + k * dt);
            At += Speed * dt;
        }
    }

    public struct HunterDial
    {
        public float At, Speed;

        public void Follow(float goal, float hertz, float damping, float dt)
        {
            float w = 2f * Mathf.PI * hertz, k = w * w * dt, c = 2f * damping * w;
            Speed = (Speed + k * (goal - At)) / (1f + c * dt + k * dt);
            At += Speed * dt;
        }
    }
}
