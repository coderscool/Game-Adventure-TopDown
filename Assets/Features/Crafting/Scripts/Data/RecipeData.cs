using System.Collections.Generic;
using UnityEngine;
using Game.Features.Items;
using Game.Features.Skills.Data;

namespace Game.Features.Crafting.Data
{
    /// <summary>
    /// One thing that can be crafted. Create from Create > Crafting > Recipe.
    /// A crafting station lists the recipes you give it.
    /// </summary>
    [CreateAssetMenu(menuName = "Crafting/Recipe", fileName = "Recipe_New")]
    public class RecipeData : ScriptableObject
    {
        [Header("Result")]
        [SerializeField] private ItemData _result;

        [Min(1)]
        [SerializeField] private int _resultAmount = 1;

        [Tooltip("Optional. Leave empty to use the name of the result item.")]
        [SerializeField] private string _displayName;

        [Header("Cost")]
        [SerializeField] private List<RecipeIngredient> _ingredients = new List<RecipeIngredient>();

        [Tooltip("Gold taken as well. 0 = free.")]
        [Min(0)]
        [SerializeField] private int _goldCost;

        [Header("Unlocking")]
        [Tooltip("Optional. The player needs this skill at this level to craft it. Leave the skill empty for no limit.")]
        [SerializeField] private UnlockRequirement _requirement;

        public ItemData Result => _result;
        public int ResultAmount => Mathf.Max(1, _resultAmount);
        public IReadOnlyList<RecipeIngredient> Ingredients => _ingredients;
        public int GoldCost => _goldCost;
        public UnlockRequirement Requirement => _requirement;

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrEmpty(_displayName))
                    return _displayName;

                return _result != null ? _result.ItemName : name;
            }
        }
    }
}
