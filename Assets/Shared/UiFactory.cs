using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Game.Shared
{
    /// <summary>Small helpers to build UI in code (the skill HUD and the crafting panel have no prefab).</summary>
    public static class UiFactory
    {
        private static Sprite _white;

        /// <summary>A plain white sprite made in code. Images that are tinted or filled need a sprite.</summary>
        public static Sprite White
        {
            get
            {
                if (_white == null)
                {
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                    texture.Apply();

                    _white = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
                    _white.name = "UiWhite";
                }

                return _white;
            }
        }

        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder)
        {
            var canvasObject = new GameObject(name);
            canvasObject.transform.SetParent(parent, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            var rectObject = new GameObject(name, typeof(RectTransform));
            rectObject.transform.SetParent(parent, false);
            return (RectTransform)rectObject.transform;
        }

        public static Image CreateImage(Transform parent, string name, Color color, Sprite sprite)
        {
            RectTransform rect = CreateRect(parent, name);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size,
            TextAlignmentOptions alignment, Color color)
        {
            RectTransform rect = CreateRect(parent, name);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        public static Button CreateButton(Transform parent, string name, string text, Color color, Sprite sprite,
            out TextMeshProUGUI label)
        {
            Image image = CreateImage(parent, name, color, sprite);
            image.raycastTarget = true;

            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            label = CreateText(image.transform, "Label", text, 22f, TextAlignmentOptions.Center, Color.white);
            Stretch(label.rectTransform, 4f, 4f, 4f, 4f);
            return button;
        }

        public static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
