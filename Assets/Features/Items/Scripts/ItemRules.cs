using Game.Features.Skills.Systems;

namespace Game.Features.Items
{
    /// <summary>Rules about using items. Obtaining an item is never blocked; using it can need a skill level.</summary>
    public static class ItemRules
    {
        /// <summary>True when the player meets the item's requirement (or it has none).</summary>
        public static bool CanUse(ItemData item)
        {
            return item == null || SkillManager.Meets(item.Requirement);
        }

        /// <summary>"Cần kỹ năng X cấp N", or an empty string when the item has no requirement.</summary>
        public static string RequirementText(ItemData item)
        {
            return item == null ? string.Empty : item.Requirement.Describe();
        }
    }
}
