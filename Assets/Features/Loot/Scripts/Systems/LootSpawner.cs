using System.Collections.Generic;
using UnityEngine;
using Game.Features.Character.Systems;
using Game.Features.Inventory;
using Game.Features.Items;
using Game.Features.Loot.Data;

namespace Game.Features.Loot.Systems
{
    /// <summary>The one place that turns a loot table into items in the world (or in the inventory).</summary>
    public static class LootSpawner
    {
        private static readonly List<(ItemData item, int amount)> Rolled = new List<(ItemData item, int amount)>();

        /// <summary>Rolls the table and delivers the items at the given position.</summary>
        public static void Drop(LootTable table, Vector2 position, DropMode mode)
        {
            if (table == null)
                return;

            Rolled.Clear();
            table.Roll(Rolled);

            foreach ((ItemData item, int amount) in Rolled)
                Deliver(item, amount, position, mode);

            Rolled.Clear();
        }

        /// <summary>Gives the player a random amount of gold between min and max.</summary>
        public static void GiveGold(int min, int max)
        {
            Player player = Player.Instance;
            if (player == null || max <= 0)
                return;

            player.Gold += Random.Range(Mathf.Max(0, min), Mathf.Max(min, max) + 1);
        }

        private static void Deliver(ItemData item, int amount, Vector2 position, DropMode mode)
        {
            if (mode == DropMode.Inventory)
            {
                InventoryController inventory = InventoryController.Instance;

                if (inventory != null && inventory.AddItem(item, amount))
                    return;
            }

            WorldItem.Spawn(item, amount, position);
        }
    }
}
