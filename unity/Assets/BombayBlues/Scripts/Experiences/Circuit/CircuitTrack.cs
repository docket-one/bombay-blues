using UnityEngine;

namespace BombayBlues.Experiences
{
    // One circuit's scenery, each in a scene of its own that CircuitGame loads: its shade, its colours, its marshals' posts.
    public sealed class CircuitTrack : MonoBehaviour
    {
        static readonly int s_Ground = Shader.PropertyToID("_CircuitGround"), s_Dry = Shader.PropertyToID("_CircuitDry"), s_Hills = Shader.PropertyToID("_CircuitHills"), s_Stones = Shader.PropertyToID("_CircuitStones"),
            s_Sea = Shader.PropertyToID("_CircuitSea");

        public string Id;
        [Tooltip("The shade on the road: every 4 m round, 9 places across.")]
        public byte[] Shade;
        [Tooltip("Grass, dry grass or sand, gravel.")]
        public Color Ground, Dry, Stones;
        [Tooltip("What stands round the horizon; alpha: how high.")]
        public Color Hills;
        [Tooltip("x, z: the way to open water; w: how much of the horizon it takes (0: none).")]
        public Vector4 Sea;

        public void Use()
        {
            Shader.SetGlobalColor(s_Ground, Ground);
            Shader.SetGlobalColor(s_Dry, Dry);
            Shader.SetGlobalColor(s_Stones, Stones);
            Shader.SetGlobalColor(s_Hills, Hills);
            Shader.SetGlobalVector(s_Sea, Sea);
        }
    }
}
