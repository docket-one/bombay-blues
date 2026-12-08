using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.UI
{
    // Bombay Blues' own icon family (docs/design.md 5.3): one outline style drawn for us, kept as SVG in
    // design/icons and rendered to white sprites in Art/Icons (design/icons/render_icons.py), tinted
    // where they're used. Found by file name.
    public static class BBIcons
    {
        // Every icon the app may ask for. A test checks each has a sprite.
        public static readonly string[] Names =
        {
            "apps", "arcade", "back", "battery", "bell", "brightness", "captions", "check", "chevron-left", "chevron-right",
            "cinema", "close", "escape", "eye", "hand", "home", "landscape-16x9", "memories", "mic", "mic-off", "moon",
            "pause", "phone", "photo", "play", "plus", "portrait-9x16", "profile", "rain", "recenter", "record", "restart",
            "room", "screen-size", "search", "settings", "skip-back-10", "skip-forward-10", "stop", "sun", "timer",
            "trophy", "volume", "volume-off", "wake-voice", "wifi",
        };

        static Dictionary<string, Sprite> s_Sprites;

        // The icon's sprite, or null for an unknown name (logged once).
        public static Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            if (s_Sprites == null || s_Sprites.Count == 0)
            {
                s_Sprites = new Dictionary<string, Sprite>();
                var assets = BBAssets.Instance;
                if (assets != null && assets.Icons != null)
                    foreach (var sprite in assets.Icons)
                        if (sprite != null)
                            s_Sprites[sprite.name] = sprite;
            }
            if (s_Sprites.TryGetValue(name, out var found))
                return found;
            Debug.LogWarning($"[BBIcons] No icon named \"{name}\"");
            s_Sprites[name] = null;
            return null;
        }
    }
}
