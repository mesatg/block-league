using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>Runtime white square used until the procedural art of Plan 5 replaces it.</summary>
    public static class PlaceholderSprites
    {
        private static Sprite _square;

        /// <summary>A 1x1 world-unit white sprite, pivot at the centre.</summary>
        public static Sprite Square
        {
            get
            {
                if (_square != null) return _square;

                const int size = 8;
                var texture = new Texture2D(size, size) { filterMode = FilterMode.Point, name = "PlaceholderSquare" };
                var pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                texture.SetPixels32(pixels);
                texture.Apply();
                _square = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                _square.name = "PlaceholderSquare";
                return _square;
            }
        }
    }
}
