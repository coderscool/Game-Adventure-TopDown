namespace Game.Features.Skills.Data
{
    /// <summary>What a skill does when used. New kinds are added here and handled in the skill runner.</summary>
    public enum SkillEffectKind
    {
        /// <summary>A wide melee hit in front of the player. Power = damage, Range = length.</summary>
        WideSlash,

        /// <summary>Heals the player. Power = health restored.</summary>
        Heal
    }
}
