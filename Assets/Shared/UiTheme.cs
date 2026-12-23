using UnityEngine;
using UnityEngine.UI;

namespace Game.Shared
{
    /// <summary>
    /// The look of the game's windows: wood frame, dark inside, gold accents (sprites in Shared/Resources/UiTheme).
    /// Windows built in code take their sprites and colours from here, so restyling is one place.
    /// </summary>
    public static class UiTheme
    {
        private const string Folder = "UiTheme/";

        /// <summary>The sprites are drawn small; sliced images are shown this many times larger.</summary>
        public const float PixelScale = 3f;

        public static readonly Color Parchment = new Color(0.945f, 0.886f, 0.722f);
        public static readonly Color ParchmentDim = new Color(0.78f, 0.70f, 0.52f);
        public static readonly Color Gold = new Color(0.96f, 0.83f, 0.42f);
        public static readonly Color Dim = new Color(0.04f, 0.02f, 0.01f, 0.6f);
        public static readonly Color Good = new Color(0.55f, 0.85f, 0.45f);
        public static readonly Color Bad = new Color(0.95f, 0.45f, 0.35f);

        public static Sprite Window => Load("window");
        public static Sprite Panel => Load("panel");
        public static Sprite Slot => Load("slot");
        public static Sprite SlotSelected => Load("slot_selected");
        public static Sprite Button => Load("button");
        public static Sprite ButtonPressed => Load("button_pressed");
        public static Sprite ButtonDisabled => Load("button_disabled");
        public static Sprite Banner => Load("banner");
        public static Sprite ScrollTrack => Load("scroll_track");
        public static Sprite ScrollHandle => Load("scroll_handle");
        public static Sprite Coin => Load("coin");

        private static Sprite Load(string name)
        {
            var sprite = Resources.Load<Sprite>(Folder + name);
            if (sprite == null)
                Debug.LogWarning("UiTheme: sprite '" + name + "' not found in Resources/" + Folder);
            return sprite;
        }

        /// <summary>Shows a sliced theme sprite at pixel-art scale.</summary>
        public static void Slice(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f / PixelScale;
        }

        /// <summary>Button whose normal / pressed / disabled looks are theme sprites.</summary>
        public static void StyleButton(Button button)
        {
            Image image = button.targetGraphic as Image;
            if (image != null)
            {
                Slice(image, Button);
                image.color = Color.white;
            }

            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = Button,
                pressedSprite = ButtonPressed,
                selectedSprite = Button,
                disabledSprite = ButtonDisabled,
            };
        }
    }
}
