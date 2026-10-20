using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>Fallback only: a runtime white square drawn when the generated art is missing. Created on first use, never when art exists.</summary>
    public static class PlaceholderSprites
    {
        private static Sprite _square;

        /// <summary>True once the fallback texture has been created.</summary>
        public static bool IsCreated => _square != null;

        /// <summary>True when the sprite is the fallback square; never creates it.</summary>
        public static bool IsSquare(Sprite sprite) => _square != null && sprite == _square;

        /// <summary>Drops the fallback so tests can check it is not recreated.</summary>
        public static void ReleaseForTests()
        {
            if (_square == null) return;
            Object.Destroy(_square.texture);
            Object.Destroy(_square);
            _square = null;
        }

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
