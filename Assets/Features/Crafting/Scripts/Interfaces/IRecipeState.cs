namespace Game.Features.Crafting.Interfaces
{
    /// <summary>Learned-recipe snapshot port, used by the save system.</summary>
    public interface IRecipeState
    {
        string[] CaptureRecipes();

        /// <summary>Replaces everything the player has learned. A null snapshot means nothing learned.</summary>
        void RestoreRecipes(string[] recipeIds);
    }
}
