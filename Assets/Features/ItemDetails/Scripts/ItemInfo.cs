using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using Game.Features.Inventory;
using Game.Features.Inventory.Views;
using Game.Features.Items;
using Game.Features.UI;

namespace Game.Features.ItemDetails
{
    public class ItemInfo : MonoBehaviour
    {
        private static readonly Color BlockedColor = new Color(1f, 0.45f, 0.45f, 1f);

        [FormerlySerializedAs("nameText")]
        [SerializeField] private TMP_Text _nameText;

        private ItemData _selected;
        private Color _normalColor;

        private void Awake()
        {
            ItemUI.Clicked += Show;
            _normalColor = _nameText.color;
            Clear();
        }

        private void OnDestroy()
        {
            ItemUI.Clicked -= Show;
        }

        public void Show(ItemUI itemUI)
        {
            if (itemUI == null || itemUI.Data == null)
            {
                Clear();
                return;
            }

            _selected = itemUI.Data;
            Show(_selected);
        }

        // Bound to a UnityEvent in the GameStart scene - keep the name.
        public void Use()
        {
            if (_selected == null)
                return;

            if (!ItemRules.CanUse(_selected))
            {
                Show(_selected);
                Debug.Log(ItemRules.RequirementText(_selected));
                return;
            }

            // Using a compass opens the world map, where the player picks where to go.
            if (_selected is CompassItem)
            {
                if (UIManager.Instance != null)
                    UIManager.Instance.ToggleMap();

                return;
            }

            ItemUseResult result = _selected.Use(out string message);

            if (result == ItemUseResult.Used && InventoryController.Instance != null)
            {
                InventoryController.Instance.RemoveItem(_selected, 1);
                if (!InventoryController.Instance.HasItem(_selected))
                {
                    Clear();
                    ShowMessage(message);
                    return;
                }
            }

            if (result == ItemUseResult.NotUsable && string.IsNullOrEmpty(message))
                message = "Vật phẩm này không dùng trực tiếp được";

            if (!string.IsNullOrEmpty(message))
                ShowMessage(message);
        }

        private void ShowMessage(string message)
        {
            _nameText.color = _normalColor;
            _nameText.text = message;
        }

        private void Show(ItemData item)
        {
            string requirement = ItemRules.CanUse(item) ? string.Empty : ItemRules.RequirementText(item);
            string title = RarityStyle.Colored(item);
            _nameText.text = string.IsNullOrEmpty(requirement) ? title : title + "\n" + requirement;
            _nameText.color = string.IsNullOrEmpty(requirement) ? _normalColor : BlockedColor;
        }

        public void Clear()
        {
            _selected = null;
            _nameText.color = _normalColor;
            _nameText.text = string.Empty;
        }
    }
}
