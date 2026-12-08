namespace BombayBlues.UI
{
    // Tile artwork by name (Art/Tiles, Codex, docs/codex-prompts/v3-art-brief.md).
    public static class BBArt
    {
        public static UnityEngine.Sprite Tile(string name)
        {
            var assets = BBAssets.Instance;
            if (assets == null || assets.Tiles == null)
                return null;
            foreach (var sprite in assets.Tiles)
                if (sprite != null && sprite.name == name)
                    return sprite;
            UnityEngine.Debug.LogWarning($"[BBArt] No tile art named \"{name}\"");
            return null;
        }
    }
}
