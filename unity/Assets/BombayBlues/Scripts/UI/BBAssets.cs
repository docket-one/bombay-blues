using TMPro;
using UnityEngine;

namespace BombayBlues.UI
{
    // The fonts the Material UI is set in, as TextMesh Pro font assets: Inter Regular and SemiBold (Bombay Blues' type, docs/design.md 5.1) and
    // Material Icons (Round). Kept in Resources so UI built at runtime in any scene finds them; the
    // editor's MaterialAssets step makes it.
    public class BBAssets : ScriptableObject
    {
        public const string k_ResourcePath = "BBAssets";

        [SerializeField] TMP_FontAsset m_Regular;
        [SerializeField] TMP_FontAsset m_Medium;
        [SerializeField] TMP_FontAsset m_Icons;
        [SerializeField] Sprite m_Round;
        [SerializeField] Sprite m_Squircle;

        static BBAssets s_Instance;

        public static BBAssets Instance => s_Instance != null ? s_Instance : s_Instance = Resources.Load<BBAssets>(k_ResourcePath);

        public TMP_FontAsset Regular => m_Regular;
        public TMP_FontAsset Medium => m_Medium;
        public TMP_FontAsset Icons => m_Icons;
        // BBShapes' rounded sprite, saved so UI built in the editor keeps it.
        public Sprite Round => m_Round;
        public Sprite Squircle => m_Squircle;

        public void Set(TMP_FontAsset regular, TMP_FontAsset medium, TMP_FontAsset icons, Sprite round, Sprite squircle)
        {
            m_Squircle = squircle;
            m_Regular = regular;
            m_Medium = medium;
            m_Icons = icons;
            m_Round = round;
        }
    }
}
