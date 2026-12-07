using UnityEngine;
using Game.Features.Equipment.Systems;
using Game.Features.Items;

namespace Game.Features.Equipment.Data
{
    /// <summary>Base of everything the player can hold in hand (weapons, tools). Using it in the inventory holds or puts it away.</summary>
    public abstract class EquippableItem : ItemData
    {
        [Header("Held in hand")]
        [Tooltip("Optional. Drawn in the player's hand. Leave empty to use the item icon.")]
        [SerializeField] private Sprite _heldSprite;

        [Tooltip("How tall the item looks in the hand, in world units (the player is about 1).")]
        [Min(0.1f)]
        [SerializeField] private float _heldSize = 0.6f;

        public Sprite HeldSprite => _heldSprite != null ? _heldSprite : Icon;
        public float HeldSize => Mathf.Max(0.1f, _heldSize);

        public override ItemUseResult Use(out string message)
        {
            EquipmentManager manager = EquipmentManager.Instance;
            if (manager == null)
            {
                message = string.Empty;
                return ItemUseResult.NotUsable;
            }

            if (manager.Held == this)
            {
                manager.Unequip();
                message = "Đã cất " + ItemName;
                return ItemUseResult.UsedKeep;
            }

            if (!manager.Equip(this))
            {
                message = string.Empty;
                return ItemUseResult.NotUsable;
            }

            message = "Đang cầm " + ItemName;
            return ItemUseResult.UsedKeep;
        }
    }
}
