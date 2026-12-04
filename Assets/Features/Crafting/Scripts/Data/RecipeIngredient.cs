using System;
using UnityEngine;
using Game.Features.Items;

namespace Game.Features.Crafting.Data
{
    /// <summary>An item and how many of it a recipe uses up.</summary>
    [Serializable]
    public class RecipeIngredient
    {
        [SerializeField] private ItemData _item;

        [Min(1)]
        [SerializeField] private int _amount = 1;

        public ItemData Item => _item;
        public int Amount => Mathf.Max(1, _amount);
    }
}
