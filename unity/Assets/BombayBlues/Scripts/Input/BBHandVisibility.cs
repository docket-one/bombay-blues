using UnityEngine;

namespace BombayBlues.Input
{
    // A brief visual hold absorbs missed camera results. This affects only
    // rendering. Hit testing and gestures always use fresh observations.
    public sealed class BBHandVisibility
    {
        float last = float.NegativeInfinity;
        public void Reset() => last = float.NegativeInfinity;
        public float Update(float now, bool seen)
        {
            if (seen) last = now;
            float elapsed = now - last;
            return elapsed < 0 ? 0 : 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.11f,.23f,elapsed));
        }
    }
}
