namespace Game.Features.Loot.Data
{
    /// <summary>Where dropped items go.</summary>
    public enum DropMode
    {
        /// <summary>Items pop out onto the ground and the player walks over them to collect.</summary>
        Ground,

        /// <summary>Items go straight into the inventory (they fall on the ground if it is full).</summary>
        Inventory
    }
}
