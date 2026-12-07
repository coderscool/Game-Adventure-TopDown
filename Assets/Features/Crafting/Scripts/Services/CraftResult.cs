namespace Game.Features.Crafting.Services
{
    public enum CraftResult
    {
        Success,
        MissingIngredients,
        Locked,
        NotLearned,
        NotEnoughGold,
        InventoryFull,
        Invalid
    }
}
