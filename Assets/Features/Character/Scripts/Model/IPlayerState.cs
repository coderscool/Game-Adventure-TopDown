using UnityEngine;

namespace Game.Features.Character.Model
{
    /// <summary>Player stats that can be saved/restored. Implemented by the Presentation layer.</summary>
    public interface IPlayerState
    {
        int Gold { get; set; }
        int Level { get; set; }

        /// <summary>Experience gathered towards the next level.</summary>
        int Exp { get; set; }

        /// <summary>Spent to unlock skills and to make them stronger.</summary>
        int UnlockPoints { get; set; }

        /// <summary>Spent to raise maximum health, energy and spirit.</summary>
        int UpgradePoints { get; set; }

        float MaxHp { get; set; }
        float Hp { get; set; }
        float MaxEnergy { get; set; }
        float Energy { get; set; }
        float MaxSpirit { get; set; }
        float Spirit { get; set; }

        string CurrentMapId { get; set; }
        bool IsOnBoat { get; set; }
        Vector3 Position { get; set; }
    }
}
