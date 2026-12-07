using Game.Features.Character.Systems;
using Game.Features.Crafting.Data;
using Game.Features.Crafting.Systems;
using Game.Features.Inventory;
using Game.Features.Skills.Systems;

namespace Game.Features.Crafting.Services
{
    /// <summary>The crafting rules. No UI here, so the same rules serve every station and screen.</summary>
    public static class CraftingService
    {
        /// <summary>Whether the recipe could be crafted right now, and if not, why.</summary>
        public static CraftResult Check(RecipeData recipe, InventoryController inventory, Player player)
        {
            if (recipe == null || recipe.Result == null || inventory == null || player == null)
                return CraftResult.Invalid;

            if (!RecipeKnowledge.IsVisible(recipe))
                return CraftResult.NotLearned;

            if (recipe.UnlockMode == RecipeUnlockMode.Level && !SkillManager.Meets(recipe.Requirement))
                return CraftResult.Locked;

            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient.Item != null && inventory.CountOf(ingredient.Item) < ingredient.Amount)
                    return CraftResult.MissingIngredients;
            }

            if (player.Gold < recipe.GoldCost)
                return CraftResult.NotEnoughGold;

            return CraftResult.Success;
        }

        /// <summary>Crafts once: takes the ingredients and gold, gives the result. Nothing is lost on failure.</summary>
        public static CraftResult TryCraft(RecipeData recipe, InventoryController inventory, Player player)
        {
            CraftResult check = Check(recipe, inventory, player);
            if (check != CraftResult.Success)
                return check;

            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                if (ingredient.Item != null)
                    inventory.RemoveItem(ingredient.Item, ingredient.Amount);
            }

            // The room freed by the ingredients counts, so the result is added after they are taken.
            if (!inventory.AddItem(recipe.Result, recipe.ResultAmount))
            {
                foreach (RecipeIngredient ingredient in recipe.Ingredients)
                {
                    if (ingredient.Item != null)
                        inventory.AddItem(ingredient.Item, ingredient.Amount);
                }

                return CraftResult.InventoryFull;
            }

            player.Gold -= recipe.GoldCost;
            return CraftResult.Success;
        }
    }
}
