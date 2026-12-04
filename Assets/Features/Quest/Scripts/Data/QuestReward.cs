using System;
using UnityEngine;
using UnityEngine.Serialization;
using Game.Features.Items;

namespace Game.Features.Quest.Data
{
    [Serializable]
    public class QuestItemReward
    {
        [SerializeField] private ItemData _item;

        [Min(1)]
        [SerializeField] private int _amount = 1;

        public ItemData Item => _item;
        public int Amount => Mathf.Max(1, _amount);
    }

    /// <summary>What the player gets for finishing a quest.</summary>
    [Serializable]
    public class QuestReward
    {
        [Min(0)]
        [SerializeField] private int _gold;

        [Tooltip("Experience towards the player's next level.")]
        [Min(0)]
        [SerializeField] private int _experience;

        [Tooltip("Unlock points: spent to unlock skills and to upgrade them.")]
        [Min(0)]
        [FormerlySerializedAs("_exp")]
        [SerializeField] private int _unlockPoints;

        [Tooltip("Upgrade points: spent to raise max health, energy and spirit.")]
        [Min(0)]
        [SerializeField] private int _upgradePoints;

        [SerializeField] private QuestItemReward[] _items = new QuestItemReward[0];

        public int Gold => _gold;
        public int Experience => _experience;
        public int UnlockPoints => _unlockPoints;
        public int UpgradePoints => _upgradePoints;
        public QuestItemReward[] Items => _items;
    }
}
