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
        [Tooltip("Level = craftable when the Requirement below is met (empty requirement = always). Book = hidden until learned from a Recipe Book item.")]
        [SerializeField] private RecipeUnlockMode _unlockMode = RecipeUnlockMode.Level;

        [Tooltip("Level mode only. The player needs this skill at this level to craft it. Leave the skill empty for no limit.")]
        [SerializeField] private UnlockRequirement _requirement;

        [Tooltip("Needed for Book mode: a unique id that is saved when the recipe is learned. Leave empty to use the asset name. Never change it after release.")]
        [SerializeField] private string _recipeId;

        public ItemData Result => _result;
        public int ResultAmount => Mathf.Max(1, _resultAmount);
        public IReadOnlyList<RecipeIngredient> Ingredients => _ingredients;
        public int GoldCost => _goldCost;
        public UnlockRequirement Requirement => _requirement;
        public RecipeUnlockMode UnlockMode => _unlockMode;
        public string RecipeId => string.IsNullOrEmpty(_recipeId) ? name : _recipeId;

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
