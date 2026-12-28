using UnityEngine;

namespace BombayBlues.Experiences
{
    // One Escape's light and air, for every Nature shader (Art/Shaders/Nature.hlsl): the sun or moon, the
    // sky's colours, haze, and a fire if there is one.
    [ExecuteAlways]
    public class EscapeLight : MonoBehaviour
    {
        public Vector3 SunDirection = Vector3.up;
        [Tooltip("Degrees across half the disc; 0: none is seen.")]
        public float SunRadius = 0.6f;
        [ColorUsage(false, true)] public Color Sun = Color.white;
        [ColorUsage(false, true)] public Color Zenith = Color.blue;
        [ColorUsage(false, true)] public Color Horizon = Color.cyan;
        [ColorUsage(false, true)] public Color Glow = Color.black;
        [ColorUsage(false, true)] public Color Bounce = Color.black;
        public float Haze = 0.002f;
        public float HazeFall = 0.01f;
        [Range(0f, 1f)] public float Stars;
        [Range(0f, 1f)] public float Cloud;
        public Vector3 FirePosition;
        public float FireReach;
        [ColorUsage(false, true)] public Color Fire = Color.black;
        [Tooltip("A sea of mist: its top (y), how softly it begins, how far off it starts, how thick 0..1.")]
        public Vector4 Fog;
        [ColorUsage(false, true)] public Color FogColor = Color.white;
        public Texture2D Detail;

        void OnEnable() => Apply();

        public void Apply()
        {
            var sun = SunDirection.normalized;
            Shader.SetGlobalVector("_NatSun", new Vector4(sun.x, sun.y, sun.z, SunRadius * Mathf.Deg2Rad));
            // Colours are given as light already (linear), so they are not converted again.
            Shader.SetGlobalVector("_NatSunColor", Sun);
            Shader.SetGlobalVector("_NatZenith", Zenith);
            Shader.SetGlobalVector("_NatHorizon", Horizon);
            Shader.SetGlobalVector("_NatGlow", Glow);
            Shader.SetGlobalVector("_NatBounce", Bounce);
            Shader.SetGlobalVector("_NatAir", new Vector4(Haze, HazeFall, Stars, Cloud));
            Shader.SetGlobalVector("_NatFire", new Vector4(FirePosition.x, FirePosition.y, FirePosition.z, FireReach));
            Shader.SetGlobalVector("_NatFireColor", Fire);
            Shader.SetGlobalVector("_NatFog", Fog);
            Shader.SetGlobalVector("_NatFogColor", FogColor);
            Shader.SetGlobalTexture("_NatDetail", Detail != null ? Detail : Texture2D.grayTexture);
        }
    }
}
