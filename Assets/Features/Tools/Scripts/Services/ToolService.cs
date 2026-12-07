using Game.Features.Equipment.Systems;
using Game.Features.Tools.Data;

namespace Game.Features.Tools.Services
{
    /// <summary>Answers "is the player holding a suitable tool?".</summary>
    public static class ToolService
    {
        public static bool HasTool(ToolType type, int minTier)
        {
            if (type == ToolType.None)
                return true;

            EquipmentManager equipment = EquipmentManager.Instance;
            return equipment != null
                && equipment.Held is ToolItem tool
                && tool.ToolType == type
                && tool.Tier >= minTier;
        }
    }
}
