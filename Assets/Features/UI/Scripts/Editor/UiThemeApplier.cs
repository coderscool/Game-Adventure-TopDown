using System;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game.Features.UI.EditorTools
{
    /// <summary>
    /// Re-skins the existing inventory window (in Bootstrap.prefab) with the game's UI theme:
    /// wood window with a title banner, a 5x5 grid of bigger slots, an item panel and a close button.
    /// Layout and look only; no gameplay script is touched. Safe to run again (it rebuilds its own decoration).
    /// Menu: Tools > UI > Apply Theme To Inventory.
    /// </summary>
    public static class UiThemeApplier
    {
        private const string BootstrapPath = "Assets/Features/GameFlow/Resources/Bootstrap.prefab";
        private const string SlotPath = "Assets/Features/Inventory/Prefabs/Slot.prefab";
        private const string ItemPath = "Assets/Features/Items/Prefabs/Item.prefab";
        private const string ThemeDir = "Assets/Shared/Resources/UiTheme/";
        private const float PixelScale = 3f;

        private static readonly Color Parchment = new Color(0.945f, 0.886f, 0.722f);
        private static readonly Color Ink = new Color(0.165f, 0.098f, 0.055f);
        private static readonly Color Dim = new Color(0.04f, 0.02f, 0.01f, 0.6f);

        [MenuItem("Tools/UI/Apply Theme To Inventory")]
        public static void ApplyInventory()
        {
            Sprite window = Load("window");
            if (window == null)
            {
                EditorUtility.DisplayDialog("UI theme", "Chưa thấy sprite trong Assets/Shared/Resources/UiTheme. Đợi Unity import xong rồi chạy lại.", "OK");
                return;
            }

            StyleSlotPrefab();
            StyleItemPrefab();
            StyleInventoryWindow();

            AssetDatabase.SaveAssets();
            Debug.Log("[UI] Đã áp theme cho túi đồ (Bootstrap.prefab, Slot.prefab, Item.prefab).");
        }

        // ---------- helpers ----------

        private static Sprite Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(ThemeDir + name + ".png");
        }

        private static void Slice(Image image, string spriteName)
        {
            image.sprite = Load(spriteName);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / PixelScale;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Trim() == name) return t;
            return null;
        }

        private static void RemoveChild(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        private static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static TextMeshProUGUI NewText(Transform parent, string name, string text, float size, TextAlignmentOptions align, Color color)
        {
            RectTransform rect = NewRect(parent, name);
            var t = rect.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = TMP_Settings.defaultFontAsset;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static void StyleButton(Button button)
        {
            var image = (Image)button.targetGraphic;
            Slice(image, "button");
            image.color = Color.white;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = Load("button"),
                pressedSprite = Load("button_pressed"),
                selectedSprite = Load("button"),
                disabledSprite = Load("button_disabled"),
            };
        }

        // ---------- prefabs ----------

        private static void StyleSlotPrefab()
        {
            GameObject slot = PrefabUtility.LoadPrefabContents(SlotPath);
            try
            {
                var image = slot.GetComponent<Image>();
                if (image != null)
                {
                    Slice(image, "slot");
                    image.color = Color.white;
                }
                PrefabUtility.SaveAsPrefabAsset(slot, SlotPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(slot);
            }
        }

        // The item icon was made for 40px slots (25px icon, 8pt count); scale both up for the 64px slots.
        private static void StyleItemPrefab()
        {
            GameObject item = PrefabUtility.LoadPrefabContents(ItemPath);
            try
            {
                Transform icon = FindDeep(item.transform, "Image");
                if (icon != null)
                    ((RectTransform)icon).sizeDelta = new Vector2(46f, 46f);

                Transform amount = FindDeep(item.transform, "Amount");
                if (amount != null)
                {
                    ((RectTransform)amount).sizeDelta = new Vector2(36f, 20f);
                    var text = amount.GetComponent<TMP_Text>();
                    if (text != null)
                    {
                        text.fontSize = 17f;
                        text.fontStyle = FontStyles.Bold;
                        text.alignment = TextAlignmentOptions.BottomRight;
                        text.color = Parchment;
                        text.outlineWidth = 0.25f;
                        text.outlineColor = new Color32(42, 25, 14, 255);
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(item, ItemPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(item);
            }
        }

        // ---------- inventory window ----------

        private static void StyleInventoryWindow()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BootstrapPath);
            try
            {
                Transform inventory = null;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Inventory" && t.Find("Background") != null) { inventory = t; break; }
                }
                if (inventory == null)
                {
                    Debug.LogError("[UI] Không tìm thấy Inventory/Background trong Bootstrap.prefab.");
                    return;
                }

                Transform background = inventory.Find("Background");
                Transform list = background.Find("ListItem");
                Transform detail = background.Find("ItemDetail");
                if (list == null || detail == null)
                {
                    Debug.LogError("[UI] Thiếu ListItem hoặc ItemDetail dưới Inventory/Background.");
                    return;
                }

                RemoveChild(background, "ThemeWindow");
                RemoveChild(background, "ThemeTitle");
                RemoveChild(background, "ThemeClose");

                // Dark veil behind the window.
                var veil = background.GetComponent<Image>();
                veil.sprite = null;
                veil.type = Image.Type.Simple;
                veil.color = Dim;

                // Wood window, behind the two panels.
                RectTransform windowRect = NewRect(background, "ThemeWindow");
                windowRect.SetSiblingIndex(0);
                var windowImage = windowRect.gameObject.AddComponent<Image>();
                Slice(windowImage, "window");
                windowImage.raycastTarget = true;
                Place(windowRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 580f));

                StyleItemGrid(list);
                StyleDetail(detail);

                // Title banner and close button sit above the panels.
                RectTransform banner = NewRect(background, "ThemeTitle");
                var bannerImage = banner.gameObject.AddComponent<Image>();
                Slice(bannerImage, "banner");
                bannerImage.raycastTarget = false;
                Place(banner, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 290f - 8f), new Vector2(420f, 84f));
                TextMeshProUGUI title = NewText(banner, "Title", "Túi đồ", 34f, TextAlignmentOptions.Center, Parchment);
                title.fontStyle = FontStyles.Bold;
                title.rectTransform.anchorMin = Vector2.zero;
                title.rectTransform.anchorMax = Vector2.one;
                title.rectTransform.offsetMin = new Vector2(24f, 8f);
                title.rectTransform.offsetMax = new Vector2(-24f, -8f);

                RectTransform close = NewRect(background, "ThemeClose");
                var closeImage = close.gameObject.AddComponent<Image>();
                var closeButton = close.gameObject.AddComponent<Button>();
                closeButton.targetGraphic = closeImage;
                StyleButton(closeButton);
                closeImage.color = new Color(1f, 0.62f, 0.55f);
                Place(close, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(430f - 40f, 290f - 40f), new Vector2(60f, 60f));
                TextMeshProUGUI closeLabel = NewText(close, "Label", "X", 30f, TextAlignmentOptions.Center, Ink);
                closeLabel.fontStyle = FontStyles.Bold;
                closeLabel.rectTransform.anchorMin = Vector2.zero;
                closeLabel.rectTransform.anchorMax = Vector2.one;
                closeLabel.rectTransform.offsetMin = Vector2.zero;
                closeLabel.rectTransform.offsetMax = Vector2.zero;

                BindClose(root, closeButton);

                PrefabUtility.SaveAsPrefabAsset(root, BootstrapPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void StyleItemGrid(Transform list)
        {
            var rect = (RectTransform)list;
            Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200f, -25f), new Vector2(396f, 380f));

            var image = list.GetComponent<Image>();
            Slice(image, "panel");
            image.color = Color.white;

            Transform viewport = list.Find("Viewport");
            if (viewport != null)
            {
                var vr = (RectTransform)viewport;
                vr.anchorMin = Vector2.zero;
                vr.anchorMax = Vector2.one;
                vr.offsetMin = new Vector2(0f, 0f);
                vr.offsetMax = new Vector2(-16f, 0f);

                Transform content = viewport.Find("Content");
                var grid = content != null ? content.GetComponent<GridLayoutGroup>() : null;
                if (grid != null)
                {
                    grid.cellSize = new Vector2(64f, 64f);
                    grid.spacing = new Vector2(8f, 8f);
                    grid.padding = new RectOffset(12, 12, 12, 12);
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = 5;
                    grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
                    grid.childAlignment = TextAnchor.UpperLeft;
                }
            }

            Transform bar = list.Find("Scrollbar Vertical");
            if (bar != null)
            {
                var br = (RectTransform)bar;
                br.sizeDelta = new Vector2(14f, br.sizeDelta.y);
                var track = bar.GetComponent<Image>();
                if (track != null) { Slice(track, "scroll_track"); track.color = Color.white; }

                Transform handle = FindDeep(bar, "Handle");
                if (handle != null)
                {
                    var hi = handle.GetComponent<Image>();
                    if (hi != null) { Slice(hi, "scroll_handle"); hi.color = Color.white; }
                }
            }
        }

        private static void StyleDetail(Transform detail)
        {
            var rect = (RectTransform)detail;
            Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(206f, -25f), new Vector2(370f, 380f));

            var image = detail.GetComponent<Image>();
            Slice(image, "panel");
            image.color = Color.white;

            Transform name = detail.Find("Name");
            if (name != null)
            {
                var nr = (RectTransform)name;
                nr.anchorMin = new Vector2(0f, 0f);
                nr.anchorMax = new Vector2(1f, 1f);
                nr.offsetMin = new Vector2(24f, 110f);
                nr.offsetMax = new Vector2(-24f, -24f);

                var text = name.GetComponent<TMP_Text>();
                if (text != null)
                {
                    text.fontSize = 28f;
                    text.alignment = TextAlignmentOptions.Top;
                    text.color = Parchment;
                    text.textWrappingMode = TextWrappingModes.Normal;
                    text.richText = true;
                }
            }

            foreach (Transform child in detail)
            {
                var button = child.GetComponent<Button>();
                if (button == null) continue;

                Place((RectTransform)child, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(240f, 64f));
                StyleButton(button);

                var label = child.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = "Sử dụng";
                    label.fontSize = 30f;
                    label.fontStyle = FontStyles.Bold;
                    label.color = Ink;
                    label.alignment = TextAlignmentOptions.Center;
                }
            }
        }

        // The runtime types live in other assemblies, so the Close button is wired to UIManager.ToggleInventory by name.
        private static void BindClose(GameObject root, Button button)
        {
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "UIManager") continue;

                var action = (UnityAction)Delegate.CreateDelegate(typeof(UnityAction), mb, "ToggleInventory", false);
                if (action != null)
                    UnityEventTools.AddVoidPersistentListener(button.onClick, action);
                else
                    Debug.LogWarning("[UI] UIManager.ToggleInventory không tìm thấy; nút X chưa nối.");
                return;
            }
            Debug.LogWarning("[UI] Không thấy UIManager trong Bootstrap.prefab; nút X chưa nối.");
        }
    }
}
