using UnityEditor;
using UnityEngine;

namespace Game.Shared.EditorTools
{
    /// <summary>
    /// Imports the PNGs in Shared/Resources/UiTheme as crisp pixel-art sprites with the right 9-slice borders,
    /// so nothing has to be set by hand in the Sprite Editor.
    /// </summary>
    public sealed class UiThemeImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Shared/Resources/UiTheme/";

        // left, bottom, right, top (pixels of the small source image)
        private static Vector4 BorderOf(string name)
        {
            switch (name)
            {
                case "window": return new Vector4(10, 10, 10, 10);
                case "panel": return new Vector4(6, 6, 6, 6);
                case "slot":
                case "slot_selected": return new Vector4(5, 5, 5, 5);
                case "button":
                case "button_pressed":
                case "button_disabled": return new Vector4(6, 6, 6, 6);
                case "banner": return new Vector4(10, 6, 10, 6);
                case "scroll_track":
                case "scroll_handle": return new Vector4(3, 3, 3, 3);
                default: return Vector4.zero;
            }
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;

            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = BorderOf(name);
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
