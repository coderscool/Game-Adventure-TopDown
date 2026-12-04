using System;

namespace Game.Features.Skills.Model
{
    // Field names are the JSON save format - do not rename without a migration.
    [Serializable]
    public class SkillProgressData
    {
        public string skillId;
        public int level;

        /// <summary>Hotbar slot (0-based), or -1 when the skill is not on the hotbar.</summary>
        public int slot = -1;
    }
}
