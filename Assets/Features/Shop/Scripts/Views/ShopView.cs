using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Game.Features.Character.Systems;
using Game.Features.Inventory;
using Game.Features.Items;
using Game.Features.Shop.Data;
using Game.Features.Shop.Services;
using Game.Shared;

namespace Game.Features.Shop.Views
{
    /// <summary>
    /// The one shared shop window. A map's ShopTrigger tells it which ShopData to show.
    /// The window is built in code with the game's UI theme (UiTheme): item list on the left,
    /// the chosen item and the Buy button on the right. While it is open the 3D character
    /// cannot walk or swing, so the mouse is free to click.
    /// Put this on an object that is always active (it is on the main Canvas).
    /// </summary>
    public class ShopView : MonoBehaviour
    {
        public static ShopView Instance { get; private set; }

        private static readonly Color Ink = new Color(0.165f, 0.098f, 0.055f);

        [Header("Messages")]
        [SerializeField] private string _successMessage = "Mua thành công";
        [SerializeField] private string _notEnoughGoldMessage = "Không đủ vàng";
        [SerializeField] private string _inventoryFullMessage = "Túi đồ đã đầy";

        private sealed class Row
        {
            public ShopEntry Entry;
            public Image Background;
        }

        private GameObject _root;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _goldText;
        private TextMeshProUGUI _messageText;
        private RectTransform _listContent;
        private ScrollRect _scroll;

        private GameObject _detailGroup;
        private TextMeshProUGUI _hintText;
        private Image _detailIcon;
        private TextMeshProUGUI _detailName;
        private TextMeshProUGUI _detailInfo;
        private TextMeshProUGUI _detailPrice;
        private Button _buyButton;

        private readonly List<Row> _rows = new List<Row>();
        private ShopData _currentShop;
        private ShopEntry _selected;
        private bool _blockingInput;

        public bool IsOpenFor(ShopData shop)
        {
            return _root != null && _root.activeSelf && _currentShop == shop;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            BuildWindow();
            _root.SetActive(false);
        }

        private void OnDestroy()
        {
            ReleaseInput();

            if (Instance == this)
                Instance = null;
        }

        private void OnDisable()
        {
            if (_root != null && _root.activeSelf)
                Close();
        }

        private void Update()
        {
            if (_root != null && _root.activeSelf && Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        public void Open(ShopData shop)
        {
            if (shop == null)
            {
                Debug.LogWarning("ShopView.Open: shop is null.");
                return;
            }

            _currentShop = shop;
            _titleText.text = string.IsNullOrEmpty(shop.ShopName) ? "Cửa hàng" : shop.ShopName;
            SetMessage(string.Empty, UiTheme.Parchment);

            BuildList(shop.Entries);
            Select(FirstEntry());
            RefreshGold();

            Player player = Player.Instance;
            if (player != null)
                player.StatsChanged += RefreshGold;

            _root.SetActive(true);
            _root.transform.SetAsLastSibling();

            BlockInput();
        }

        // Can be bound to a close button's UnityEvent - keep the name.
        public void Close()
        {
            Player player = Player.Instance;
            if (player != null)
                player.StatsChanged -= RefreshGold;

            _currentShop = null;
            _selected = null;
            if (_root != null)
                _root.SetActive(false);

            ReleaseInput();
        }

        private void BlockInput()
        {
            _blockingInput = true;
            Player3DMovement.InputBlocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ReleaseInput()
        {
            if (!_blockingInput) return;

            _blockingInput = false;
            Player3DMovement.InputBlocked = false;
        }

        // ---------- Window ----------

        private void BuildWindow()
        {
            RectTransform rootRect = UiFactory.CreateRect(transform, "ShopWindow");
            _root = rootRect.gameObject;
            UiFactory.Stretch(rootRect, 0f, 0f, 0f, 0f);

            // Dark veil that also stops clicks from reaching the game behind the window.
            Image dim = UiFactory.CreateImage(rootRect, "Dim", UiTheme.Dim, UiFactory.White);
            dim.raycastTarget = true;
            UiFactory.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);

            Image window = UiFactory.CreateImage(rootRect, "Window", Color.white, null);
            UiTheme.Slice(window, UiTheme.Window);
            window.raycastTarget = true;
            Place(window.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1040f, 680f));

            BuildHeader(window.rectTransform);
            BuildListPanel(window.rectTransform);
            BuildDetailPanel(window.rectTransform);
            BuildFooter(window.rectTransform);
        }

        private void BuildHeader(RectTransform window)
        {
            Image banner = UiFactory.CreateImage(window, "Banner", Color.white, null);
            UiTheme.Slice(banner, UiTheme.Banner);
            Place(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(480f, 84f));

            _titleText = UiFactory.CreateText(banner.rectTransform, "Title", "Cửa hàng", 34f, TextAlignmentOptions.Center, UiTheme.Parchment);
            _titleText.fontStyle = FontStyles.Bold;
            UiFactory.Stretch(_titleText.rectTransform, 24f, 8f, 24f, 8f);

            Button close = UiFactory.CreateButton(window, "CloseButton", "X", Color.white, null, out TextMeshProUGUI closeLabel);
            UiTheme.StyleButton(close);
            ((Image)close.targetGraphic).color = new Color(1f, 0.62f, 0.55f);
            closeLabel.color = Ink;
            closeLabel.fontStyle = FontStyles.Bold;
            closeLabel.fontSize = 30f;
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(60f, 60f));
            close.onClick.AddListener(Close);
        }

        private void BuildListPanel(RectTransform window)
        {
            Image panel = UiFactory.CreateImage(window, "ListPanel", Color.white, null);
            UiTheme.Slice(panel, UiTheme.Panel);
            panel.raycastTarget = true;   // lets the mouse wheel scroll over empty space too
            Place(panel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(48f, 116f), new Vector2(580f, 450f));

            RectTransform viewport = UiFactory.CreateRect(panel.rectTransform, "Viewport");
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(12f, 12f);
            viewport.offsetMax = new Vector2(-34f, -12f);

            _listContent = UiFactory.CreateRect(viewport, "Content");
            _listContent.anchorMin = new Vector2(0f, 1f);
            _listContent.anchorMax = new Vector2(1f, 1f);
            _listContent.pivot = new Vector2(0.5f, 1f);
            _listContent.offsetMin = Vector2.zero;
            _listContent.offsetMax = Vector2.zero;

            var layout = _listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = _listContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll = panel.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _listContent;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40f;

            Image track = UiFactory.CreateImage(panel.rectTransform, "Scrollbar", Color.white, null);
            UiTheme.Slice(track, UiTheme.ScrollTrack);
            track.raycastTarget = true;
            track.rectTransform.anchorMin = new Vector2(1f, 0f);
            track.rectTransform.anchorMax = new Vector2(1f, 1f);
            track.rectTransform.pivot = new Vector2(1f, 0.5f);
            track.rectTransform.offsetMin = new Vector2(-28f, 14f);
            track.rectTransform.offsetMax = new Vector2(-10f, -14f);

            RectTransform sliding = UiFactory.CreateRect(track.rectTransform, "SlidingArea");
            UiFactory.Stretch(sliding, 2f, 2f, 2f, 2f);

            Image handle = UiFactory.CreateImage(sliding, "Handle", Color.white, null);
            UiTheme.Slice(handle, UiTheme.ScrollHandle);
            handle.raycastTarget = true;
            handle.rectTransform.anchorMin = Vector2.zero;
            handle.rectTransform.anchorMax = Vector2.one;
            handle.rectTransform.offsetMin = Vector2.zero;
            handle.rectTransform.offsetMax = Vector2.zero;

            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;

            _scroll.verticalScrollbar = bar;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        private void BuildDetailPanel(RectTransform window)
        {
            Image panel = UiFactory.CreateImage(window, "DetailPanel", Color.white, null);
            UiTheme.Slice(panel, UiTheme.Panel);
            Place(panel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-48f, 116f), new Vector2(340f, 450f));
            RectTransform p = panel.rectTransform;

            _hintText = UiFactory.CreateText(p, "Hint", "Chọn một món hàng ở bên trái", 24f, TextAlignmentOptions.Center, UiTheme.ParchmentDim);
            UiFactory.Stretch(_hintText.rectTransform, 24f, 24f, 24f, 24f);

            _detailGroup = UiFactory.CreateRect(p, "Detail").gameObject;
            var groupRect = (RectTransform)_detailGroup.transform;
            UiFactory.Stretch(groupRect, 0f, 0f, 0f, 0f);

            Image iconBox = UiFactory.CreateImage(groupRect, "IconBox", Color.white, null);
            UiTheme.Slice(iconBox, UiTheme.Slot);
            Place(iconBox.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(150f, 150f));

            _detailIcon = UiFactory.CreateImage(iconBox.rectTransform, "Icon", Color.white, null);
            _detailIcon.preserveAspect = true;
            UiFactory.Stretch(_detailIcon.rectTransform, 22f, 22f, 22f, 22f);

            _detailName = UiFactory.CreateText(groupRect, "Name", string.Empty, 30f, TextAlignmentOptions.Center, UiTheme.Parchment);
            _detailName.fontStyle = FontStyles.Bold;
            Place(_detailName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(300f, 76f));

            _detailInfo = UiFactory.CreateText(groupRect, "Info", string.Empty, 22f, TextAlignmentOptions.Top, UiTheme.ParchmentDim);
            Place(_detailInfo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -272f), new Vector2(300f, 70f));

            Image coin = UiFactory.CreateImage(groupRect, "PriceCoin", Color.white, UiTheme.Coin);
            Place(coin.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-70f, 118f), new Vector2(40f, 40f));

            _detailPrice = UiFactory.CreateText(groupRect, "Price", "0", 32f, TextAlignmentOptions.Left, UiTheme.Gold);
            _detailPrice.fontStyle = FontStyles.Bold;
            Place(_detailPrice.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0.5f), new Vector2(-40f, 118f), new Vector2(160f, 44f));

            _buyButton = UiFactory.CreateButton(groupRect, "BuyButton", "Mua", Color.white, null, out TextMeshProUGUI buyLabel);
            UiTheme.StyleButton(_buyButton);
            buyLabel.color = Ink;
            buyLabel.fontStyle = FontStyles.Bold;
            buyLabel.fontSize = 32f;
            Place((RectTransform)_buyButton.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(260f, 68f));
            _buyButton.onClick.AddListener(OnBuyClicked);
        }

        private void BuildFooter(RectTransform window)
        {
            Image coin = UiFactory.CreateImage(window, "GoldCoin", Color.white, UiTheme.Coin);
            Place(coin.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(52f, 62f), new Vector2(44f, 44f));

            _goldText = UiFactory.CreateText(window, "Gold", "0", 32f, TextAlignmentOptions.Left, UiTheme.Gold);
            _goldText.fontStyle = FontStyles.Bold;
            Place(_goldText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(104f, 62f), new Vector2(220f, 48f));

            _messageText = UiFactory.CreateText(window, "Message", string.Empty, 26f, TextAlignmentOptions.Right, UiTheme.Parchment);
            Place(_messageText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-48f, 62f), new Vector2(620f, 48f));
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // ---------- List ----------

        private void BuildList(IReadOnlyList<ShopEntry> entries)
        {
            foreach (Row old in _rows)
            {
                if (old.Background != null)
                    Destroy(old.Background.gameObject);
            }
            _rows.Clear();

            for (int i = 0; i < entries.Count; i++)
            {
                ShopEntry entry = entries[i];
                if (entry == null || entry.Item == null)
                    continue;

                _rows.Add(CreateRow(entry));
            }

            _scroll.verticalNormalizedPosition = 1f;
        }

        private Row CreateRow(ShopEntry entry)
        {
            ItemData item = entry.Item;

            Image background = UiFactory.CreateImage(_listContent, "Row_" + item.ItemName, Color.white, null);
            UiTheme.Slice(background, UiTheme.Slot);
            background.raycastTarget = true;

            var element = background.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 92f;
            element.minHeight = 92f;

            var button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;

            Image icon = UiFactory.CreateImage(background.rectTransform, "Icon", Color.white, item.Icon);
            icon.enabled = item.Icon != null;
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(64f, 64f));

            TextMeshProUGUI nameText = UiFactory.CreateText(background.rectTransform, "Name", RarityStyle.Colored(item), 26f, TextAlignmentOptions.BottomLeft, UiTheme.Parchment);
            nameText.fontStyle = FontStyles.Bold;
            nameText.richText = true;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            nameText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            nameText.rectTransform.anchorMax = new Vector2(1f, 1f);
            nameText.rectTransform.offsetMin = new Vector2(96f, 0f);
            nameText.rectTransform.offsetMax = new Vector2(-150f, -8f);

            TextMeshProUGUI typeText = UiFactory.CreateText(background.rectTransform, "Type", TypeName(item.Type), 20f, TextAlignmentOptions.TopLeft, UiTheme.ParchmentDim);
            typeText.rectTransform.anchorMin = new Vector2(0f, 0f);
            typeText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            typeText.rectTransform.offsetMin = new Vector2(96f, 8f);
            typeText.rectTransform.offsetMax = new Vector2(-150f, 0f);

            Image coin = UiFactory.CreateImage(background.rectTransform, "Coin", Color.white, UiTheme.Coin);
            Place(coin.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(34f, 34f));

            TextMeshProUGUI price = UiFactory.CreateText(background.rectTransform, "Price", entry.Price.ToString(), 28f, TextAlignmentOptions.Right, UiTheme.Gold);
            price.fontStyle = FontStyles.Bold;
            Place(price.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(80f, 40f));

            var row = new Row { Entry = entry, Background = background };
            button.onClick.AddListener(() => Select(entry));
            return row;
        }

        private ShopEntry FirstEntry()
        {
            return _rows.Count > 0 ? _rows[0].Entry : null;
        }

        private void Select(ShopEntry entry)
        {
            _selected = entry;

            foreach (Row row in _rows)
                UiTheme.Slice(row.Background, row.Entry == entry ? UiTheme.SlotSelected : UiTheme.Slot);

            bool has = entry != null;
            _detailGroup.SetActive(has);
            _hintText.gameObject.SetActive(!has);
            if (!has) return;

            ItemData item = entry.Item;
            _detailIcon.sprite = item.Icon;
            _detailIcon.enabled = item.Icon != null;
            _detailName.text = RarityStyle.Colored(item);
            _detailName.richText = true;
            _detailInfo.text = TypeName(item.Type) + "\n" + RarityStyle.NameOf(item.Rarity);
            _detailPrice.text = entry.Price.ToString();
            RefreshGold();
        }

        // ---------- Buying ----------

        private void OnBuyClicked()
        {
            if (_selected == null) return;

            BuyResult result = ShopService.TryBuy(Player.Instance, InventoryController.Instance, _selected);
            SetMessage(MessageFor(result), result == BuyResult.Success ? UiTheme.Good : UiTheme.Bad);
            RefreshGold();
        }

        private string MessageFor(BuyResult result)
        {
            switch (result)
            {
                case BuyResult.Success: return _successMessage;
                case BuyResult.NotEnoughGold: return _notEnoughGoldMessage;
                case BuyResult.InventoryFull: return _inventoryFullMessage;
                default: return string.Empty;
            }
        }

        private void SetMessage(string text, Color color)
        {
            _messageText.text = text;
            _messageText.color = color;
        }

        private void RefreshGold()
        {
            Player player = Player.Instance;
            if (player == null) return;

            _goldText.text = player.Gold.ToString();

            // The price turns red while the player cannot afford the chosen item.
            if (_selected != null)
                _detailPrice.color = player.Gold >= _selected.Price ? UiTheme.Gold : UiTheme.Bad;
        }

        private static string TypeName(ItemType type)
        {
            switch (type)
            {
                case ItemType.Ingredient: return "Nguyên liệu nấu ăn";
                case ItemType.Food: return "Thức ăn";
                case ItemType.Herb: return "Thảo dược";
                case ItemType.Medicine: return "Thuốc";
                case ItemType.Compass: return "La bàn";
                case ItemType.Material: return "Vật liệu";
                case ItemType.DevilFruit: return "Trái ác quỷ";
                default: return type.ToString();
            }
        }
    }
}
