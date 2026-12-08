using UnityEngine;

namespace BombayBlues.World
{
    // The lamps that light a BombayBlues/Warm scene: up to six points, each a colour and a range,
    // handed to the shader as globals. No real-time lights, so the room costs the phone nothing extra
    // per lamp. Each lamp's transform is its position; a gentle flicker makes flame-like ones live.
    public class BBLamps : MonoBehaviour
    {
        [System.Serializable]
        public struct Lamp
        {
            public Transform Point;
            [ColorUsage(false, true)] public Color Color;
            public float Range;
            [Range(0f, 0.2f)] public float Flicker;
        }

        public const int k_Max = 6;

        static readonly int s_Positions = Shader.PropertyToID("_BBLampPos");
        static readonly int s_Colors = Shader.PropertyToID("_BBLampColor");

        [SerializeField] Lamp[] m_Lamps = new Lamp[0];

        readonly Vector4[] m_PositionValues = new Vector4[k_Max];
        readonly Vector4[] m_ColorValues = new Vector4[k_Max];

        public void Set(Lamp[] lamps) => m_Lamps = lamps;

        // A live colour change for one lamp, e.g. the cinema's screen light following the picture.
        public void SetColor(int index, Color color)
        {
            if (index >= 0 && index < m_Lamps.Length) m_Lamps[index].Color = color;
        }

        public Color ColorOf(int index) =>
            index >= 0 && index < m_Lamps.Length ? m_Lamps[index].Color : Color.black;

        void OnDisable()
        {
            System.Array.Clear(m_ColorValues, 0, k_Max);
            Shader.SetGlobalVectorArray(s_Colors, m_ColorValues);
        }

        void LateUpdate() => Apply();

        // Hands the lamps to the shader now: each frame, and from the editor's environment shots.
        public void Apply()
        {
            var t = Time.time;
            for (var i = 0; i < k_Max; i++)
            {
                if (i < m_Lamps.Length && m_Lamps[i].Point != null)
                {
                    var lamp = m_Lamps[i];
                    var p = lamp.Point.position;
                    var flicker = 1f + lamp.Flicker * (Mathf.PerlinNoise(t * 3f, i * 7.3f) - 0.5f) * 2f;
                    m_PositionValues[i] = new Vector4(p.x, p.y, p.z, lamp.Range);
                    m_ColorValues[i] = (Vector4)(lamp.Color * flicker);
                }
                else
                {
                    m_PositionValues[i] = new Vector4(0f, -100f, 0f, 0.001f);
                    m_ColorValues[i] = Vector4.zero;
                }
            }
            Shader.SetGlobalVectorArray(s_Positions, m_PositionValues);
            Shader.SetGlobalVectorArray(s_Colors, m_ColorValues);
        }
    }
}
