using System;
using UnityEngine;
using Game.Features.Tools.Services;

namespace Game.Features.Tools.Data
{
    /// <summary>"Needs an axe of tier 1+". Type None means no tool is needed.</summary>
    [Serializable]
    public struct ToolRequirement
    {
        [SerializeField] private ToolType _type;

        [Min(1)]
        [SerializeField] private int _minTier;

        public ToolType Type => _type;
        public int MinTier => Mathf.Max(1, _minTier);
        public bool IsRequired => _type != ToolType.None;

        public bool IsMet()
        {
            return !IsRequired || ToolService.HasTool(_type, MinTier);
        }

        /// <summary>"Cần Rìu (cấp 2+)", or an empty string when nothing is needed.</summary>
        public string Describe()
        {
            if (!IsRequired)
                return string.Empty;

            string text = "Cần cầm " + ToolTypeNames.Display(_type);
            return MinTier > 1 ? text + " (cấp " + MinTier + "+)" : text;
        }
    }
}
