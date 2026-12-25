using UnityEngine;

namespace BombayBlues.Experiences
{
    // The light in a map's air, for everything that moves through it. See Hunter.hlsl.
    [ExecuteAlways]
    public class HunterLight : MonoBehaviour
    {
        [SerializeField] Texture3D m_Air;
        [SerializeField] Vector3 m_Corner, m_Size;
        [SerializeField] Color m_Haze;

        public void Set(Texture3D air, Vector3 corner, Vector3 size, Color haze) => (m_Air, m_Corner, m_Size, m_Haze) = (air, corner, size, haze);

        void OnEnable() => Apply();

        void OnDisable() => Shader.SetGlobalVector("_HunterLightSize", Vector4.zero);

        void LateUpdate() => Shader.SetGlobalMatrix("_HunterFrom", transform.worldToLocalMatrix);

        public void Apply()
        {
            if (m_Air == null)
                return;
            Shader.SetGlobalTexture("_HunterLight", m_Air);
            Shader.SetGlobalVector("_HunterLightLow", m_Corner);
            Shader.SetGlobalVector("_HunterLightSize", new Vector4(1f / m_Size.x, 1f / m_Size.y, 1f / m_Size.z, 1f));
            Shader.SetGlobalVector("_HunterHaze", m_Haze);
            Shader.SetGlobalMatrix("_HunterFrom", transform.worldToLocalMatrix);
        }
    }
}
