using UnityEngine;

namespace Game.Features.Loot.Systems
{
    /// <summary>A white square made in code, used when an item has no icon yet.</summary>
    public static class PlaceholderIcon
    {
        private static Sprite _square;

        public static Sprite Square
        {
            get
            {
                if (_square == null)
                {
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                    texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                    texture.Apply();

                    _square = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
                    _square.name = "PlaceholderIcon";
                }

                return _square;
            }
        }
    }
}
