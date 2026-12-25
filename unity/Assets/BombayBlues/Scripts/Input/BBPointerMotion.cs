using UnityEngine;

namespace BombayBlues.Input
{
    // Filter the angular error once per observation. Between observations retain
    // the correction while allowing the renderer to update its pose prediction.
    public sealed class BBPointerMotion
    {
        int last = -1;
        float at, noise;
        Vector3 raw, shown, step;
        Vector3 correction;

        public void Reset() => last = -1;

        public Vector3 Sample(int result, float time, Vector3 direction)
        {
            if (result == last) return (direction + correction).normalized;
            float dt = time - at;
            if (last < 0 || dt <= 0 || dt > .15f)
            {
                shown = direction;
                noise = .16f;
                step = Vector3.zero;
            }
            else
            {
                Vector3 change = direction - raw;
                // Alternating small steps increase damping. Sustained travel
                // in a consistent direction reduces resistance to fine aiming.
                float degrees = change.magnitude * Mathf.Rad2Deg;
                float alignment = Vector3.Dot(change.normalized, step.normalized);
                if (degrees < 1.2f && alignment < -.25f)
                    noise = Mathf.Lerp(noise, Mathf.Clamp(.6f * degrees, .09f, .45f), .22f);
                float miss = (direction - shown).magnitude * Mathf.Rad2Deg;
                float follow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(noise, .8f + noise, miss));
                if (alignment > .8f && degrees > noise * .45f) follow = Mathf.Max(follow, .65f);
                float blend = 1f - (1f - follow) * Mathf.Exp(-dt * 11f);
                shown = Vector3.Lerp(shown, direction, blend).normalized;
                step = change;
            }
            correction = shown - direction;
            raw = direction;
            last = result;
            at = time;
            return shown;
        }
    }
}
