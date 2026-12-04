using System.Collections.Generic;
using UnityEngine;
using Game.Features.Items;

namespace Game.Features.Loot.Data
{
    /// <summary>
    /// What a tree, rock, pot, chest or monster can drop. One table can be shared by many objects.
    /// Create from Create > Loot > Loot Table.
    /// </summary>
    [CreateAssetMenu(menuName = "Loot/Loot Table", fileName = "Loot_New")]
    public class LootTable : ScriptableObject
    {
        [SerializeField] private List<LootEntry> _entries = new List<LootEntry>();

        public IReadOnlyList<LootEntry> Entries => _entries;

        /// <summary>Rolls every entry once and adds what dropped to the result list.</summary>
        public void Roll(List<(ItemData item, int amount)> result)
        {
            foreach (LootEntry entry in _entries)
            {
                if (entry == null || entry.Item == null || Random.value > entry.Chance)
                    continue;

                result.Add((entry.Item, Random.Range(entry.MinAmount, entry.MaxAmount + 1)));
            }
        }
    }
}
