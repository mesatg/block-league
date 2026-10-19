using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>Turns a possibly missing generated sprite into something drawable.</summary>
    public static class ArtSprites
    {
        private static bool _warned;

        /// <summary>The sprite itself, or the placeholder square when it is missing. Warns once per session.</summary>
        public static Sprite Resolve(Sprite sprite)
        {
            if (sprite != null) return sprite;
            if (!_warned)
            {
                _warned = true;
                Debug.LogWarning("Generated art is missing (run Block League > Generate Art); drawing placeholder squares.");
            }
            return PlaceholderSprites.Square;
        }

        public static bool IsPlaceholder(Sprite sprite) => sprite == PlaceholderSprites.Square;

        /// <summary>Lets tests see the warning again.</summary>
        public static void ResetWarning() => _warned = false;

        /// <summary>Scales the renderer so the sprite covers exactly width x height world units (whatever its pixels per unit).</summary>
        public static void FitTo(SpriteRenderer renderer, float width, float height)
        {
            var size = renderer.sprite.bounds.size;
            renderer.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
        }
    }
}
