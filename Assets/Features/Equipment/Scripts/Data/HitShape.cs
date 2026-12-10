namespace Game.Features.Equipment.Data
{
    public enum HitShape
    {
        /// <summary>A rectangle in front of the player: Length x Width. Good for swords and spears.</summary>
        Box,

        /// <summary>A circle in front of the player, touching the player. Length is the radius. Good for hammers and slams.</summary>
        Circle,

        /// <summary>A fan around the player: Length is the radius, Width is the angle in degrees (e.g. 120). Good for wide sword sweeps.</summary>
        Arc
    }
}
