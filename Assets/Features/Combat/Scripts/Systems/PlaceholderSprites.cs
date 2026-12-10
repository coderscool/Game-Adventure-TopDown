using UnityEngine;

namespace Game.Features.Combat.Systems
{
    /// <summary>Plain white sprite made in code, for placeholder visuals such as the slash.</summary>
    public static class PlaceholderSprites
    {
        private static Sprite _square;
        private static readonly System.Collections.Generic.Dictionary<int, Sprite> Wedges = new System.Collections.Generic.Dictionary<int, Sprite>();

        /// <summary>
        /// A white fan with a radius of 1 world unit, opening towards +X. 360 degrees gives a full circle.
        /// </summary>
        public static Sprite Wedge(int degrees)
        {
            degrees = Mathf.Clamp(degrees, 10, 360);

            if (Wedges.TryGetValue(degrees, out Sprite cached) && cached != null)
                return cached;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            float half = degrees * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
                    float dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                    bool inside = dx * dx + dy * dy <= 1f && Mathf.Abs(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg) <= half;
                    pixels[y * size + x] = inside ? Color.white : Color.clear;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size * 0.5f);
            sprite.name = "PlaceholderWedge" + degrees;
            Wedges[degrees] = sprite;
            return sprite;
        }

        /// <summary>A white square that is exactly 1 x 1 world units.</summary>
        public static Sprite Square
        {
            get
            {
                if (_square == null)
                {
                    var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                    var pixels = new Color[16];

                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = Color.white;

                    texture.SetPixels(pixels);
                    texture.Apply();

                    _square = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                    _square.name = "PlaceholderSquare";
                }

                return _square;
            }
        }
    }
}
