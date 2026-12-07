using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Features.Character.Systems;
using Game.Features.Crafting.Data;
using Game.Features.Crafting.Services;
using Game.Features.Crafting.Systems;
using Game.Features.Inventory;
using Game.Features.Skills.Systems;
using Game.Shared;

namespace Game.Features.Crafting.Views
{
    /// <summary>The crafting window. Built in code, so it needs no prefab; it creates itself.</summary>
    public class CraftingView : MonoBehaviour
    {
        private const int CanvasSortOrder = 46;

        private const string Good = "#7CFC7C";
        private const string Bad = "#FF7777";

        private static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.12f, 0.94f);
        private static readonly Color RowColor = new Color(1f, 1f, 1f, 0.07f);
        private static readonly Color ButtonColor = new Color(0.2f, 0.55f, 0.3f, 1f);
        private static readonly Color DisabledColor = new Color(0.3f, 0.3f, 0.3f, 1f);

        public static CraftingView Instance { get; private set; }

        private GameObject _panel;
        private RectTransform _content;
        private TMP_Text _titleText;
        private TMP_Text _messageText;
        private CraftingStation _station;
        private bool _dirty;
        private int _shownGold = -1;
        private InventoryController _watchedInventory;
        private RecipeKnowledge _watchedKnowledge;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
                return;

            var root = new GameObject("CraftingRuntime");
            DontDestroyOnLoad(root);
            root.AddComponent<CraftingView>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Build();
            _panel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            Unwatch();
        }

        public bool IsOpenFor(CraftingStation station)
        {
            return _panel.activeSelf && _station == station;
        }

        public void Open(CraftingStation station)
        {
            _station = station;
            _titleText.text = station.StationName + "   (E để đóng)";
            _messageText.text = string.Empty;
            _panel.SetActive(true);
            _dirty = true;
            Watch();
        }

        public void Close()
        {
            _panel.SetActive(false);
            _station = null;
            Unwatch();
        }

        private void Watch()
        {
            Unwatch();

            _watchedInventory = InventoryController.Instance;
            if (_watchedInventory != null)
                _watchedInventory.Changed += MarkDirty;

            if (SkillManager.Instance != null)
                SkillManager.Instance.Changed += MarkDirty;

            _watchedKnowledge = RecipeKnowledge.Instance;
            if (_watchedKnowledge != null)
                _watchedKnowledge.Changed += MarkDirty;
        }

        private void Unwatch()
        {
            if (_watchedInventory != null)
                _watchedInventory.Changed -= MarkDirty;

            _watchedInventory = null;

            if (SkillManager.Instance != null)
                SkillManager.Instance.Changed -= MarkDirty;

            if (_watchedKnowledge != null)
                _watchedKnowledge.Changed -= MarkDirty;

            _watchedKnowledge = null;
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void Update()
        {
            if (!_panel.activeSelf)
                return;

            Player player = Player.Instance;
            if (player != null && player.Gold != _shownGold)
                _dirty = true;

            if (!_dirty)
                return;

            _dirty = false;
            Rebuild(player);
        }

        private void Rebuild(Player player)
        {
            _shownGold = player != null ? player.Gold : 0;

            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);

            if (_station == null)
                return;

            foreach (RecipeData recipe in _station.Recipes)
            {
                // Book recipes the player has not learned yet are hidden completely.
                if (recipe != null && recipe.Result != null && RecipeKnowledge.IsVisible(recipe))
                    BuildRow(recipe, player);
            }
        }

        private void BuildRow(RecipeData recipe, Player player)
        {
            InventoryController inventory = InventoryController.Instance;
            CraftResult status = CraftingService.Check(recipe, inventory, player);

            Image row = UiFactory.CreateImage(_content, "Row_" + recipe.name, RowColor, UiFactory.White);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 120f;

            TMP_Text info = UiFactory.CreateText(row.transform, "Info", BuildInfo(recipe, inventory, player), 22f, TextAlignmentOptions.TopLeft, Color.white);
            UiFactory.Stretch(info.rectTransform, 14f, 8f, 250f, 8f);

            TextMeshProUGUI label;
            Button button = UiFactory.CreateButton(row.transform, "Craft", "Chế tạo", ButtonColor, UiFactory.White, out label);

            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(220f, 52f);
            rect.anchoredPosition = new Vector2(-14f, 0f);

            bool canCraft = status == CraftResult.Success;
            button.interactable = canCraft;
            button.targetGraphic.color = canCraft ? ButtonColor : DisabledColor;

            button.onClick.AddListener(() =>
            {
                CraftResult result = CraftingService.TryCraft(recipe, InventoryController.Instance, Player.Instance);
                _messageText.text = MessageFor(result, recipe);
                _dirty = true;
            });
        }

        private static string BuildInfo(RecipeData recipe, InventoryController inventory, Player player)
        {
            var builder = new StringBuilder();
            builder.Append(recipe.DisplayName);

            if (recipe.ResultAmount > 1)
                builder.Append(" x").Append(recipe.ResultAmount);

            builder.Append("\n<size=19>Cần: ");

            bool first = true;
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient.Item == null)
                    continue;

                int have = inventory != null ? inventory.CountOf(ingredient.Item) : 0;
                string color = have >= ingredient.Amount ? Good : Bad;

                if (!first)
                    builder.Append(",  ");

                builder.Append($"<color={color}>{ingredient.Item.ItemName} {have}/{ingredient.Amount}</color>");
                first = false;
            }

            if (recipe.GoldCost > 0)
            {
                string color = player != null && player.Gold >= recipe.GoldCost ? Good : Bad;
                builder.Append(first ? string.Empty : ",  ").Append($"<color={color}>{recipe.GoldCost} vàng</color>");
            }

            builder.Append("</size>");

            if (recipe.UnlockMode == RecipeUnlockMode.Level && !SkillManager.Meets(recipe.Requirement))
                builder.Append($"\n<size=19><color={Bad}>{recipe.Requirement.Describe()}</color></size>");

            return builder.ToString();
        }

        private static string MessageFor(CraftResult result, RecipeData recipe)
        {
            switch (result)
            {
                case CraftResult.Success: return "Đã chế tạo: " + recipe.DisplayName;
                case CraftResult.MissingIngredients: return "Thiếu nguyên liệu";
                case CraftResult.NotEnoughGold: return "Không đủ vàng";
                case CraftResult.InventoryFull: return "Túi đồ đã đầy";
                case CraftResult.Locked: return recipe.Requirement.Describe();
                case CraftResult.NotLearned: return "Bạn chưa học công thức này";
                default: return string.Empty;
            }
        }

        private void Build()
        {
            Canvas canvas = UiFactory.CreateCanvas(transform, "CraftingCanvas", CanvasSortOrder);

            Image panel = UiFactory.CreateImage(canvas.transform, "Panel", PanelColor, UiFactory.White);
            panel.raycastTarget = true;
            _panel = panel.gameObject;

            RectTransform panelRect = panel.rectTransform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(900f, 680f);

            _titleText = UiFactory.CreateText(panel.transform, "Title", string.Empty, 32f, TextAlignmentOptions.TopLeft, Color.white);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _titleText.rectTransform.sizeDelta = new Vector2(-40f, 44f);
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, -16f);

            _messageText = UiFactory.CreateText(panel.transform, "Message", string.Empty, 22f, TextAlignmentOptions.BottomLeft, new Color(0.7f, 1f, 0.7f));
            _messageText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _messageText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _messageText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _messageText.rectTransform.sizeDelta = new Vector2(-40f, 34f);
            _messageText.rectTransform.anchoredPosition = new Vector2(0f, 10f);

            RectTransform viewport = UiFactory.CreateRect(panel.transform, "Viewport");
            UiFactory.Stretch(viewport, 20f, 70f, 20f, 52f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;

            _content = UiFactory.CreateRect(viewport, "Content");
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;

            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = panel.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
        }
    }
}
