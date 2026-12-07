using UnityEngine;
using UnityEngine.Serialization;
using Game.Features.Skills.Data;

namespace Game.Features.Items
{
    [CreateAssetMenu(menuName = "Inventory/Item")]
    public abstract class ItemData : ScriptableObject
    {
        [FormerlySerializedAs("itemId")]
        [SerializeField] private string _itemId;

        [FormerlySerializedAs("itemName")]
        [SerializeField] private string _itemName;

        [FormerlySerializedAs("icon")]
        [SerializeField] private Sprite _icon;

        [FormerlySerializedAs("stackable")]
        [SerializeField] private bool _stackable = true;

        [FormerlySerializedAs("maxStack")]
        [SerializeField] private int _maxStack = 99;

        [FormerlySerializedAs("Type")]
        [SerializeField] private ItemType _type;

        [Tooltip("Label and colour only (name colour, inventory glow). Does not change any number.")]
        [SerializeField] private ItemRarity _rarity = ItemRarity.Common;

        [Header("Using")]
        [Tooltip("Optional. The player needs this skill at this level to USE the item (it can still be picked up or bought). Leave the skill empty for no limit.")]
        [SerializeField] private UnlockRequirement _requirement;

        public UnlockRequirement Requirement => _requirement;
        public string ItemId => _itemId;
        public string ItemName => _itemName;
        public Sprite Icon => _icon;
        public bool Stackable => _stackable;
        public int MaxStack => _maxStack;
        public ItemType Type => _type;
        public ItemRarity Rarity => _rarity;

        /// <summary>
        /// Called when the player presses "Use" on this item in the inventory. The default item cannot be used.
        /// Override it for items with an effect (see ConsumableItem, RecipeBookItem).
        /// </summary>
        public virtual ItemUseResult Use(out string message)
        {
            message = string.Empty;
            return ItemUseResult.NotUsable;
        }
    }

    public enum ItemUseResult
    {
        /// <summary>Nothing happened (no effect, or the effect was refused). Item is kept.</summary>
        NotUsable,
        /// <summary>The effect was applied and the item is used up (one copy is removed).</summary>
        Used,
        /// <summary>The effect was applied but the item stays in the inventory.</summary>
        UsedKeep
    }

    public enum ItemType
    {
        Ingredient,
        Food,
        Herb,
        Medicine,
        Compass,
        Material,
        DevilFruit
    }
}
