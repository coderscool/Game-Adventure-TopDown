namespace Game.Features.Crafting.Services
{
    public enum CraftResult
    {
        Success,
        MissingIngredients,
        Locked,
        NotEnoughGold,
        InventoryFull,
        Invalid
    }
}
