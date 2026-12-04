using System.Collections.Generic;
using UnityEngine;

namespace Game.Features.Skills.Data
{
    /// <summary>
    /// One skill. Create from Create > Skills > Skill and put the asset in Features/Skills/Resources/Skills.
    /// Unlocking costs unlock points and gives level 1; every later level costs upgrade points.
    /// </summary>
    [CreateAssetMenu(menuName = "Skills/Skill", fileName = "Skill_New")]
    public class SkillData : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Unique id used in saves. Never change it after players have saves.")]
        [SerializeField] private string _skillId;
        [SerializeField] private string _displayName;
        [TextArea]
        [SerializeField] private string _description;
        [SerializeField] private Sprite _icon;

        [Header("Unlocking")]
        [Tooltip("Unlock points spent to learn the skill.")]
        [Min(0)]
        [SerializeField] private int _unlockCost = 5;

        [Header("Effect")]
        [SerializeField] private SkillEffectKind _effect = SkillEffectKind.WideSlash;
        [SerializeField] private SkillResource _resource = SkillResource.Energy;

        [Header("Levels (first entry = level 1)")]
        [SerializeField] private List<SkillLevel> _levels = new List<SkillLevel> { new SkillLevel() };

        public string SkillId => _skillId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        public string Description => _description;
        public Sprite Icon => _icon;
        public int UnlockCost => _unlockCost;
        public SkillEffectKind Effect => _effect;
        public SkillResource Resource => _resource;
        public int MaxLevel => Mathf.Max(1, _levels.Count);

        /// <summary>The numbers for a level (1-based). Levels outside the range use the nearest one.</summary>
        public SkillLevel GetLevel(int level)
        {
            if (_levels.Count == 0)
                return new SkillLevel();

            return _levels[Mathf.Clamp(level, 1, _levels.Count) - 1];
        }

        /// <summary>Upgrade points to go from (level - 1) to level.</summary>
        public int UpgradeCostTo(int level)
        {
            return GetLevel(level).UpgradeCost;
        }
    }
}
