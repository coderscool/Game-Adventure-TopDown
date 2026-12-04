using System;
using UnityEngine;

namespace Game.Features.Skills.Data
{
    /// <summary>The numbers of one level of a skill.</summary>
    [Serializable]
    public class SkillLevel
    {
        [Tooltip("Unlock points needed to reach this level. Ignored for level 1 (that one is paid by unlocking).")]
        [Min(0)]
        [SerializeField] private int _upgradeCost = 1;

        [Tooltip("Energy or Spirit spent each time the skill is used.")]
        [Min(0f)]
        [SerializeField] private float _resourceCost = 10f;

        [Min(0f)]
        [SerializeField] private float _cooldownSeconds = 3f;

        [Tooltip("The strength: damage for attacks, health for heals.")]
        [Min(0f)]
        [SerializeField] private float _power = 20f;

        [Tooltip("How far the skill reaches (attacks only).")]
        [Min(0f)]
        [SerializeField] private float _range = 2f;

        public int UpgradeCost => _upgradeCost;
        public float ResourceCost => _resourceCost;
        public float CooldownSeconds => _cooldownSeconds;
        public float Power => _power;
        public float Range => _range;
    }
}
