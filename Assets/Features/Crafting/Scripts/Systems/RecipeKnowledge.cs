using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Features.Crafting.Data;
using Game.Features.Crafting.Interfaces;
using Game.Features.Skills.Systems;

namespace Game.Features.Crafting.Systems
{
    /// <summary>Remembers which Book recipes the player has learned. Lives in the Bootstrap prefab and is saved with the game.</summary>
    public class RecipeKnowledge : MonoBehaviour, IRecipeState
    {
        public static RecipeKnowledge Instance { get; private set; }

        public event Action Changed;

        private readonly HashSet<string> _learned = new HashSet<string>();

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
        }

        public bool IsKnown(RecipeData recipe)
        {
            return recipe != null && _learned.Contains(recipe.RecipeId);
        }

        /// <summary>Returns true when the recipe was new to the player.</summary>
        public bool Learn(RecipeData recipe)
        {
            if (recipe == null || !_learned.Add(recipe.RecipeId))
                return false;

            Changed?.Invoke();
            return true;
        }

        /// <summary>True when the recipe is not hidden and its level requirement (if any) is met.</summary>
        public static bool IsVisible(RecipeData recipe)
        {
            if (recipe == null)
                return false;

            if (recipe.UnlockMode == RecipeUnlockMode.Book)
                return Instance != null && Instance.IsKnown(recipe);

            return true;
        }

        public static bool IsUnlocked(RecipeData recipe)
        {
            if (!IsVisible(recipe))
                return false;

            return recipe.UnlockMode == RecipeUnlockMode.Book || SkillManager.Meets(recipe.Requirement);
        }

        public string[] CaptureRecipes()
        {
            var result = new string[_learned.Count];
            _learned.CopyTo(result);
            return result;
        }

        public void RestoreRecipes(string[] recipeIds)
        {
            _learned.Clear();

            if (recipeIds != null)
            {
                foreach (string id in recipeIds)
                {
                    if (!string.IsNullOrEmpty(id))
                        _learned.Add(id);
                }
            }

            Changed?.Invoke();
        }
    }
}
