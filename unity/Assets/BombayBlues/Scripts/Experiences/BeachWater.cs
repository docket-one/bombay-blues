using UnityEngine;

namespace BombayBlues.Experiences
{
    // Starlit Beach's moving sea: the clock its waves, sand and night lights share, and the ripples and
    // glowing plankton that hands and stones leave on it. The ripples are a 256 x 256 height field stepped
    // on the GPU (BombayBlues/Beach Ripples) at 60 a second, over the water in reach; it stops by itself
    // once the water is calm again, so an untouched sea costs nothing extra.
    public class BeachWater : MonoBehaviour
    {
        const int k_Size = 256;
        const int k_MaxSplats = 8;
        const float k_Step = 1f / 60f;
        const float k_CalmSeconds = 9f;
        // The square of water the ripples cover: its middle and side, in metres.
        public const float Side = 22.4f;
        public static readonly Vector2 Middle = Vector2.zero;

        static readonly int s_Time = Shader.PropertyToID("_EscapeTime");
        static readonly int s_Swell = Shader.PropertyToID("_EscapeSwell");
        static readonly int s_Ripples = Shader.PropertyToID("_BeachRipples");
        static readonly int s_Area = Shader.PropertyToID("_BeachRippleArea");
        static readonly int s_Splats = Shader.PropertyToID("_Splats");
        static readonly int s_Glows = Shader.PropertyToID("_SplatGlow");

        [SerializeField] Material m_RippleStep;

        readonly Vector4[] m_Splats = new Vector4[k_MaxSplats];
        readonly float[] m_Glow = new float[k_MaxSplats];
        RenderTexture m_Now, m_Next;
        int m_Waiting;
        float m_Owed, m_Active;

        public float Clock { get; private set; }
        public bool Rippling => m_Active > 0f;

        // Still, dark water until the first touch.
        void Awake() => Shader.SetGlobalTexture(s_Ripples, Texture2D.blackTexture);

        // calm: half-height waves, for Reduce motion.
        public void Begin(float clock, bool calm)
        {
            Release();
            m_Now = Field("Beach ripples A");
            m_Next = Field("Beach ripples B");
            Clock = clock;
            m_Owed = m_Active = 0f;
            m_Waiting = 0;
            Shader.SetGlobalFloat(s_Swell, calm ? 0.5f : 1f);
            Shader.SetGlobalVector(s_Area, new Vector4(Middle.x, Middle.y, 1f / Side, 1f / k_Size));
            Publish();
        }

        static RenderTexture Field(string name)
        {
            var field = new RenderTexture(k_Size, k_Size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            field.Create();
            var before = RenderTexture.active;
            RenderTexture.active = field;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
            return field;
        }

        void Publish()
        {
            Shader.SetGlobalFloat(s_Time, Clock);
            Shader.SetGlobalTexture(s_Ripples, m_Now);
        }

        // Touches the water: push sets the ripple's height, glow how brightly the plankton answers.
        public void Touch(Vector3 point, float radius, float push, float glow)
        {
            if (m_Now == null || m_Waiting >= k_MaxSplats)
                return;
            m_Splats[m_Waiting] = new Vector4((point.x - Middle.x) / Side + 0.5f, (point.z - Middle.y) / Side + 0.5f, radius / Side, push);
            m_Glow[m_Waiting++] = glow;
            m_Active = k_CalmSeconds;
        }

        public void Advance(float seconds)
        {
            if (m_Now == null)
                return;
            Clock += seconds;
            if (m_Active > 0f)
            {
                // After a stall, let the ripples fall behind rather than stall again catching up.
                m_Owed = Mathf.Min(m_Owed + seconds, 3f * k_Step);
                while (m_Owed >= k_Step)
                {
                    m_Owed -= k_Step;
                    m_Active -= k_Step;
                    StepRipples();
                }
            }
            Publish();
        }

        void StepRipples()
        {
            // An unused place has no radius, and is skipped.
            for (var i = m_Waiting; i < k_MaxSplats; i++)
                m_Splats[i] = Vector4.zero;
            m_RippleStep.SetVectorArray(s_Splats, m_Splats);
            m_RippleStep.SetFloatArray(s_Glows, m_Glow);
            m_Waiting = 0;
            Graphics.Blit(m_Now, m_Next, m_RippleStep);
            (m_Now, m_Next) = (m_Next, m_Now);
        }

        void OnDestroy() => Release();

        public void Release()
        {
            if (m_Now == null)
                return;
            Shader.SetGlobalTexture(s_Ripples, Texture2D.blackTexture);
            foreach (var field in new[] { m_Now, m_Next })
            {
                field.Release();
                if (Application.isPlaying)
                    Destroy(field);
                else
                    DestroyImmediate(field);
            }
            m_Now = m_Next = null;
        }
    }
}
