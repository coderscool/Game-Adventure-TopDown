using System;
using UnityEngine;

namespace Game.Features.Skills.Data
{
    /// <summary>
    /// "The player must reach this character level and/or have this skill at this level." Used by items
    /// and recipes. Leave both empty (level 0, no skill) for no requirement.
    /// </summary>
    [Serializable]
    public class UnlockRequirement
    {
        [Tooltip("Character level needed. 0 = no level needed.")]
        [Min(0)]
        [SerializeField] private int _minPlayerLevel;

        [Tooltip("Optional skill that must be unlocked.")]
        [SerializeField] private SkillData _skill;

        [Min(1)]
        [SerializeField] private int _minLevel = 1;

        public int MinPlayerLevel => _minPlayerLevel;
        public SkillData Skill => _skill;
        public int MinLevel => Mathf.Max(1, _minLevel);
        public bool IsEmpty => _skill == null && _minPlayerLevel <= 0;

        public string Describe()
        {
            if (IsEmpty)
                return string.Empty;

            string level = _minPlayerLevel > 0 ? $"Cần đạt cấp {_minPlayerLevel}" : string.Empty;
            string skill = _skill != null ? $"Cần kỹ năng {_skill.DisplayName} cấp {MinLevel}" : string.Empty;

            if (level.Length > 0 && skill.Length > 0)
                return level + ", " + skill;

            return level.Length > 0 ? level : skill;
        }
    }
}
