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

        [Header("Held in hand (3D)")]
        [Tooltip("Optional. Prefab shown in the 3D player's right hand, with its pivot at the grip. Build it with Tools > Character > Setup Held Weapons 3D.")]
        [SerializeField] private GameObject _heldPrefab3D;

        [Tooltip("Which hand of the 3D character holds it. Weapons and tools: Right. Shields: Left.")]
        [SerializeField] private HeldHand _hand = HeldHand.Right;

        public Sprite HeldSprite => _heldSprite != null ? _heldSprite : Icon;
        public GameObject HeldPrefab3D => _heldPrefab3D;
        public HeldHand Hand => _hand;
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
