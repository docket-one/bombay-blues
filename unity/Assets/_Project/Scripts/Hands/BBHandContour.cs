using UnityEngine;

namespace BombayBlues.Hands
{
    // The camera image determines the silhouette. Filter depth independently
    // so a moving finger cannot trail behind its image as the depth settles.
    public sealed class BBHandContour
    {
        readonly Vector3[] rays = new Vector3[21];
        public void Reset() => System.Array.Clear(rays,0,rays.Length);

        public void Align(Vector3 origin, Vector3[] observed, Vector3[] filtered, float dt, float darkness, float confidence)
        {
            float uncertainty = Mathf.Max(darkness,Mathf.InverseLerp(.94f,.60f,confidence));
            float decay = Mathf.Exp(-dt * Mathf.Lerp(11f,7f,uncertainty));
            for (int i = 0; i < rays.Length; i++)
            {
                Vector3 direction = (observed[i] - origin).normalized;
                if (direction.sqrMagnitude < .99f) continue;
                Vector3 last = rays[i];
                if (last.sqrMagnitude > .99f && dt > 0 && dt <= .14f)
                {
                    // Smooth sub-degree vibration but allow articulated fingertips
                    // to reach their new positions within one sample on a fast close.
                    float step = (last - direction).magnitude * Mathf.Rad2Deg;
                    float move = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,1.35f + .6f*uncertainty,step));
                    direction = Vector3.Lerp(last,direction,1f - decay*(1f - move)).normalized;
                }
                rays[i] = direction;
                filtered[i] = origin + direction * (filtered[i]-origin).magnitude;
            }
        }
    }
}
