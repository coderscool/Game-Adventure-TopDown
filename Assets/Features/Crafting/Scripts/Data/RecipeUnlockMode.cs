namespace Game.Features.Crafting.Data
{
    public enum RecipeUnlockMode
    {
        /// <summary>Craftable once the player meets the recipe's Requirement (an empty requirement = always craftable).</summary>
        Level,

        /// <summary>Hidden until the player learns it, e.g. by reading a RecipeBookItem.</summary>
        Book
    }
}
