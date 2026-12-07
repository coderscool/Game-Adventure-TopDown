using UnityEngine;
using Game.Features.Equipment.Data;

namespace Game.Features.Tools.Data
{
    /// <summary>An axe, a pickaxe, a fishing rod... It must be HELD in hand (Use it in the inventory, or press Q) for interactions to accept it.</summary>
    [CreateAssetMenu(menuName = "Item/Tool")]
    public class ToolItem : EquippableItem
    {
        [SerializeField] private ToolType _toolType = ToolType.Axe;

        [Tooltip("Higher tier = better tool. A requirement of tier 2 accepts tier 2 and above.")]
        [Min(1)]
        [SerializeField] private int _tier = 1;

        public ToolType ToolType => _toolType;
        public int Tier => Mathf.Max(1, _tier);
    }
}
