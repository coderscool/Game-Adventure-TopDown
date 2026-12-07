using System.Collections.Generic;
using UnityEngine;
using Game.Features.Crafting.Systems;
using Game.Features.Items;

namespace Game.Features.Crafting.Data
{
    /// <summary>A book that teaches crafting recipes (set those recipes to Unlock Mode = Book). Using it learns them.</summary>
    [CreateAssetMenu(menuName = "Item/Recipe Book")]
    public class RecipeBookItem : ItemData
    {
        [SerializeField] private List<RecipeData> _recipes = new List<RecipeData>();

        [Tooltip("On: the book is used up when read. Off: the player keeps it.")]
        [SerializeField] private bool _consumeOnUse = true;

        public override ItemUseResult Use(out string message)
        {
            RecipeKnowledge knowledge = RecipeKnowledge.Instance;
            if (knowledge == null)
            {
                message = string.Empty;
                return ItemUseResult.NotUsable;
            }

            var learnedNames = new List<string>();
            foreach (RecipeData recipe in _recipes)
            {
                if (recipe != null && knowledge.Learn(recipe))
                    learnedNames.Add(recipe.DisplayName);
            }

            if (learnedNames.Count == 0)
            {
                message = "Bạn đã học hết công thức trong sách này rồi";
                return ItemUseResult.NotUsable;
            }

            message = "Đã học công thức: " + string.Join(", ", learnedNames);
            return _consumeOnUse ? ItemUseResult.Used : ItemUseResult.UsedKeep;
        }
    }
}
