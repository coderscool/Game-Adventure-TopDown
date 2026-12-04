using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Features.Character.Systems;
using Game.Features.Skills.Data;
using Game.Features.Skills.Interfaces;
using Game.Features.Skills.Model;

namespace Game.Features.Skills.Systems
{
    /// <summary>
    /// Owns what the player has unlocked and how strong each skill is, the hotbar, cooldowns and costs.
    /// It does not know what a skill actually does: when one is used it raises SkillUsed and the skill runner reacts.
    /// </summary>
    public class SkillManager : MonoBehaviour, ISkillState
    {
        public const int HotbarSize = 4;
        private const string ResourcesPath = "Skills";

        public static SkillManager Instance { get; private set; }

        /// <summary>Raised whenever unlocks, levels or the hotbar change.</summary>
        public event Action Changed;

        /// <summary>Raised when a skill is successfully used. Args: skill, level.</summary>
        public event Action<SkillData, int> SkillUsed;

        /// <summary>Short messages for the player ("Not enough energy").</summary>
        public event Action<string> MessageRaised;

        private readonly List<SkillData> _catalog = new List<SkillData>();
        private readonly Dictionary<string, SkillData> _byId = new Dictionary<string, SkillData>();
        private readonly Dictionary<string, int> _levels = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _cooldownEnd = new Dictionary<string, float>();
        private readonly string[] _slots = new string[HotbarSize];

        public IReadOnlyList<SkillData> Catalog => _catalog;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadCatalog();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // ---------- Queries ----------

        public int GetLevel(SkillData skill)
        {
            return skill != null && _levels.TryGetValue(skill.SkillId, out int level) ? level : 0;
        }

        public bool IsUnlocked(SkillData skill)
        {
            return GetLevel(skill) > 0;
        }

        public bool CanUnlock(SkillData skill)
        {
            Player player = Player.Instance;
            return player != null && skill != null && !IsUnlocked(skill) && player.UnlockPoints >= skill.UnlockCost;
        }

        /// <summary>Upgrade points needed for the next level, or -1 when the skill is not unlocked or already maxed.</summary>
        public int NextUpgradeCost(SkillData skill)
        {
            int level = GetLevel(skill);
            return level <= 0 || level >= skill.MaxLevel ? -1 : skill.UpgradeCostTo(level + 1);
        }

        public bool CanUpgrade(SkillData skill)
        {
            Player player = Player.Instance;
            int cost = NextUpgradeCost(skill);
            return player != null && cost >= 0 && player.UnlockPoints >= cost;
        }

        public SkillData GetSlotSkill(int slot)
        {
            if (slot < 0 || slot >= HotbarSize || string.IsNullOrEmpty(_slots[slot]))
                return null;

            return _byId.TryGetValue(_slots[slot], out SkillData skill) ? skill : null;
        }

        public int GetSlotOf(SkillData skill)
        {
            if (skill == null)
                return -1;

            for (int i = 0; i < HotbarSize; i++)
            {
                if (_slots[i] == skill.SkillId)
                    return i;
            }

            return -1;
        }

        public float CooldownRemaining(SkillData skill)
        {
            if (skill == null || !_cooldownEnd.TryGetValue(skill.SkillId, out float end))
                return 0f;

            return Mathf.Max(0f, end - Time.time);
        }

        public float CooldownTotal(SkillData skill)
        {
            int level = GetLevel(skill);
            return level > 0 ? skill.GetLevel(level).CooldownSeconds : 0f;
        }

        /// <summary>True when the player has the required skill at the required level, or there is no requirement.</summary>
        public static bool Meets(UnlockRequirement requirement)
        {
            if (requirement == null || requirement.IsEmpty)
                return true;

            if (requirement.MinPlayerLevel > 0)
            {
                Player player = Player.Instance;
                if (player == null || player.Level < requirement.MinPlayerLevel)
                    return false;
            }

            if (requirement.Skill == null)
                return true;

            return Instance != null && Instance.GetLevel(requirement.Skill) >= requirement.MinLevel;
        }

        // ---------- Actions ----------

        public bool TryUnlock(SkillData skill)
        {
            Player player = Player.Instance;
            if (player == null || skill == null || IsUnlocked(skill))
                return false;

            if (player.UnlockPoints < skill.UnlockCost)
            {
                MessageRaised?.Invoke("Không đủ điểm mở khóa");
                return false;
            }

            player.UnlockPoints -= skill.UnlockCost;
            _levels[skill.SkillId] = 1;

            // New skills go on the first free hotbar slot.
            for (int i = 0; i < HotbarSize; i++)
            {
                if (string.IsNullOrEmpty(_slots[i]))
                {
                    _slots[i] = skill.SkillId;
                    break;
                }
            }

            MessageRaised?.Invoke("Đã mở khóa: " + skill.DisplayName);
            Changed?.Invoke();
            return true;
        }

        public bool TryUpgrade(SkillData skill)
        {
            Player player = Player.Instance;
            int cost = NextUpgradeCost(skill);

            if (player == null || cost < 0)
                return false;

            if (player.UnlockPoints < cost)
            {
                MessageRaised?.Invoke("Không đủ điểm mở khóa");
                return false;
            }

            player.UnlockPoints -= cost;
            _levels[skill.SkillId] = GetLevel(skill) + 1;

            MessageRaised?.Invoke($"{skill.DisplayName} lên cấp {GetLevel(skill)}");
            Changed?.Invoke();
            return true;
        }

        /// <summary>Puts a skill on a hotbar slot (0-based), or off the hotbar with slot -1.</summary>
        public void AssignSlot(SkillData skill, int slot)
        {
            if (!IsUnlocked(skill) || slot >= HotbarSize)
                return;

            int old = GetSlotOf(skill);
            if (old >= 0)
                _slots[old] = null;

            if (slot >= 0)
                _slots[slot] = skill.SkillId;

            Changed?.Invoke();
        }

        /// <summary>Moves a skill to the next hotbar slot, then off the bar, then back to slot 1.</summary>
        public void CycleSlot(SkillData skill)
        {
            int slot = GetSlotOf(skill);
            AssignSlot(skill, slot + 1 >= HotbarSize ? -1 : slot + 1);
        }

        /// <summary>Uses the skill on a hotbar slot if it is ready and affordable.</summary>
        public bool TryUseSlot(int slot)
        {
            SkillData skill = GetSlotSkill(slot);
            Player player = Player.Instance;

            if (skill == null || player == null || player.Hp <= 0f || CooldownRemaining(skill) > 0f)
                return false;

            int level = GetLevel(skill);
            SkillLevel numbers = skill.GetLevel(level);

            bool paid = skill.Resource == SkillResource.Energy
                ? player.TrySpendEnergy(numbers.ResourceCost)
                : player.TrySpendSpirit(numbers.ResourceCost);

            if (!paid)
            {
                MessageRaised?.Invoke(skill.Resource == SkillResource.Energy ? "Không đủ năng lượng" : "Không đủ tinh thần");
                return false;
            }

            _cooldownEnd[skill.SkillId] = Time.time + numbers.CooldownSeconds;
            SkillUsed?.Invoke(skill, level);
            return true;
        }

        // ---------- Save ----------

        public SkillProgressData[] CaptureSkills()
        {
            var list = new List<SkillProgressData>();

            foreach (KeyValuePair<string, int> pair in _levels)
            {
                SkillData skill = _byId.TryGetValue(pair.Key, out SkillData found) ? found : null;

                list.Add(new SkillProgressData
                {
                    skillId = pair.Key,
                    level = pair.Value,
                    slot = GetSlotOf(skill)
                });
            }

            return list.ToArray();
        }

        public void RestoreSkills(SkillProgressData[] data)
        {
            _levels.Clear();
            _cooldownEnd.Clear();

            for (int i = 0; i < HotbarSize; i++)
                _slots[i] = null;

            if (data != null)
            {
                foreach (SkillProgressData entry in data)
                {
                    if (entry == null || !_byId.TryGetValue(entry.skillId, out SkillData skill))
                    {
                        if (entry != null)
                            Debug.LogWarning($"Saved skill '{entry.skillId}' no longer exists; skipped.");

                        continue;
                    }

                    _levels[skill.SkillId] = Mathf.Clamp(entry.level, 1, skill.MaxLevel);

                    if (entry.slot >= 0 && entry.slot < HotbarSize)
                        _slots[entry.slot] = skill.SkillId;
                }
            }

            Changed?.Invoke();
        }

        // ---------- Internals ----------

        private void LoadCatalog()
        {
            _catalog.Clear();
            _byId.Clear();

            foreach (SkillData skill in Resources.LoadAll<SkillData>(ResourcesPath))
            {
                if (skill == null || string.IsNullOrEmpty(skill.SkillId))
                {
                    Debug.LogWarning("A skill asset has no Skill Id and was ignored.", skill);
                    continue;
                }

                if (_byId.ContainsKey(skill.SkillId))
                {
                    Debug.LogWarning($"Duplicate skill id '{skill.SkillId}' ignored.", skill);
                    continue;
                }

                _byId[skill.SkillId] = skill;
                _catalog.Add(skill);
            }

            _catalog.Sort((a, b) => a.UnlockCost.CompareTo(b.UnlockCost));
        }
    }
}
