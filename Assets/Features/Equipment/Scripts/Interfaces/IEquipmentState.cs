namespace Game.Features.Equipment.Interfaces
{
    /// <summary>Held-item snapshot port, used by the save system.</summary>
    public interface IEquipmentState
    {
        /// <summary>The id of the held item, or an empty string when the hands are empty.</summary>
        string CaptureEquipment();

        /// <summary>Holds the item with this id if the player owns it. Null or empty means empty hands.</summary>
        void RestoreEquipment(string itemId);
    }
}
