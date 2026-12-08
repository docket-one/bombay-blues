using TMPro;
using UnityEngine;

namespace BombayBlues.UI
{
    // What the BB kit draws with, kept in Resources so UI built at runtime in any scene finds it; the
    // editor's MaterialAssets step makes it:
    //   fonts (docs/design.md 5.1): Instrument Sans Regular, Medium and SemiBold for UI text, Fraunces
    //     SemiBold for display titles, as TextMesh Pro font assets;
    //   our icon family (design/icons, 5.3) and the launcher's tile art (Art/Tiles), as sprites by name;
    //   BBShapes' rounded sprites.
    public class BBAssets : ScriptableObject
    {
        public const string k_ResourcePath = "BBAssets";

        [SerializeField] TMP_FontAsset m_Regular;
        [SerializeField] TMP_FontAsset m_Medium;
        [SerializeField] TMP_FontAsset m_SemiBold;
        [SerializeField] TMP_FontAsset m_Display;
        [SerializeField] Sprite[] m_Icons;
        [SerializeField] Sprite[] m_Tiles;
        [SerializeField] Sprite m_Round;
        [SerializeField] Sprite m_Squircle;

        static BBAssets s_Instance;

        public static BBAssets Instance => s_Instance != null ? s_Instance : s_Instance = Resources.Load<BBAssets>(k_ResourcePath);

        public TMP_FontAsset Regular => m_Regular;
        public TMP_FontAsset Medium => m_Medium;
        public TMP_FontAsset SemiBold => m_SemiBold;
        public TMP_FontAsset Display => m_Display;
        public Sprite[] Icons => m_Icons;
        // Codex's tile artwork (Art/Tiles), for the launcher's own tiles.
        public Sprite[] Tiles => m_Tiles;
        // BBShapes' rounded sprite, saved so UI built in the editor keeps it.
        public Sprite Round => m_Round;
        public Sprite Squircle => m_Squircle;

        public TMP_FontAsset Font(BBTheme.Face face)
        {
            var font = face switch
            {
                BBTheme.Face.Display => m_Display,
                BBTheme.Face.SemiBold => m_SemiBold,
                BBTheme.Face.Medium => m_Medium,
                _ => m_Regular,
            };
            return font != null ? font : m_Regular;
        }

        public void Set(TMP_FontAsset regular, TMP_FontAsset medium, TMP_FontAsset semiBold, TMP_FontAsset display, Sprite[] icons,
            Sprite[] tiles, Sprite round, Sprite squircle)
        {
            m_Tiles = tiles;
            m_Regular = regular;
            m_Medium = medium;
            m_SemiBold = semiBold;
            m_Display = display;
            m_Icons = icons;
            m_Round = round;
            m_Squircle = squircle;
        }
    }
}
