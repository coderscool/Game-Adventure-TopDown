using System;

namespace Game.Features.Loot.Systems
{
    /// <summary>Something that can be used up once (a chest opened, a pot smashed). OneTimeObject remembers it.</summary>
    public interface ISingleUse
    {
        /// <summary>Raised when the object is used up during play.</summary>
        event Action Used;

        /// <summary>Puts the object in its "already used" look and behaviour, with no rewards. Called when a save is loaded.</summary>
        void ApplyUsedState();
    }
}
