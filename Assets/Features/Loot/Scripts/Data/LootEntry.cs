using System;
using UnityEngine;
using Game.Features.Items;

namespace Game.Features.Loot.Data
{
    /// <summary>One line of a loot table: an item, how many, and the chance it drops.</summary>
    [Serializable]
    public class LootEntry
    {
        [SerializeField] private ItemData _item;

        [Min(1)]
        [SerializeField] private int _minAmount = 1;

        [Min(1)]
        [SerializeField] private int _maxAmount = 1;

        [Tooltip("1 = always drops (a fixed reward). 0.25 = one time in four.")]
        [Range(0f, 1f)]
        [SerializeField] private float _chance = 1f;

        public ItemData Item => _item;
        public float Chance => _chance;
        public int MinAmount => Mathf.Max(1, _minAmount);
        public int MaxAmount => Mathf.Max(MinAmount, _maxAmount);
    }
}
