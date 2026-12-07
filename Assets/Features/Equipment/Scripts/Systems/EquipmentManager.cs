using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Features.Character.Systems;
using Game.Features.Equipment.Data;
using Game.Features.Equipment.Interfaces;
using Game.Features.Inventory;
using Game.Features.Items;

namespace Game.Features.Equipment.Systems
{
    /// <summary>
    /// What the player holds in hand. Lives in the Bootstrap prefab and is saved with the game.
    /// Q cycles through the weapons and tools the player owns (and empty hands).
    /// </summary>
    public class EquipmentManager : MonoBehaviour, IEquipmentState
    {
        private const KeyCode CycleKey = KeyCode.Q;

        public static EquipmentManager Instance { get; private set; }

        /// <summary>Raised when the held item changes.</summary>
        public event Action Changed;

        /// <summary>Raised when the player swings what they hold (an attack or a tool use). The held-item view plays its swing.</summary>
        public event Action Swung;

        private HeldItemView _view;
        private InventoryController _inventory;

        public EquippableItem Held { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (_inventory != null)
                _inventory.Changed -= OnInventoryChanged;
        }

        private void Update()
        {
            if (_inventory == null && InventoryController.Instance != null)
            {
                _inventory = InventoryController.Instance;
                _inventory.Changed += OnInventoryChanged;
            }

            if (_view == null && Player.Instance != null)
                _view = HeldItemView.Create(this, Player.Instance.transform);

            if (Input.GetKeyDown(CycleKey))
                CycleNext();
        }

        /// <summary>Holds the item. Returns false when the player does not own it.</summary>
        public bool Equip(EquippableItem item)
        {
            if (item == null || InventoryController.Instance == null || !InventoryController.Instance.HasItem(item))
                return false;

            Held = item;
            Changed?.Invoke();
            return true;
        }

        public void Unequip()
        {
            if (Held == null)
                return;

            Held = null;
            Changed?.Invoke();
        }

        /// <summary>Called by attacks and tool interactions so the held item swings.</summary>
        public void NotifySwing()
        {
            Swung?.Invoke();
        }

        /// <summary>Held item -> next owned weapon/tool -> ... -> empty hands -> first again.</summary>
        public void CycleNext()
        {
            InventoryController inventory = InventoryController.Instance;
            ItemDatabase database = ItemDatabase.Instance;
            if (inventory == null || database == null)
                return;

            var owned = new List<EquippableItem>();
            foreach (ItemData item in database.All)
            {
                if (item is EquippableItem equippable && inventory.HasItem(equippable) && ItemRules.CanUse(equippable))
                    owned.Add(equippable);
            }

            if (owned.Count == 0)
                return;

            owned.Sort((a, b) => string.CompareOrdinal(a.ItemId, b.ItemId));

            if (Held == null)
            {
                Equip(owned[0]);
                return;
            }

            int index = owned.IndexOf(Held);
            if (index < 0 || index == owned.Count - 1)
                Unequip();
            else
                Equip(owned[index + 1]);
        }

        public string CaptureEquipment()
        {
            return Held != null ? Held.ItemId : string.Empty;
        }

        public void RestoreEquipment(string itemId)
        {
            Held = null;

            if (!string.IsNullOrEmpty(itemId)
                && ItemDatabase.Instance != null
                && ItemDatabase.Instance.TryGetItem(itemId, out ItemData item)
                && item is EquippableItem equippable
                && InventoryController.Instance != null
                && InventoryController.Instance.HasItem(equippable))
            {
                Held = equippable;
            }

            Changed?.Invoke();
        }

        // Selling, dropping or crafting away the held item puts it away.
        private void OnInventoryChanged()
        {
            if (Held != null && !_inventory.HasItem(Held))
                Unequip();
        }
    }
}
