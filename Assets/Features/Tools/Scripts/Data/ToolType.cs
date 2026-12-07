namespace Game.Features.Tools.Data
{
    /// <summary>Kinds of tool. Append new kinds at the END so existing assets keep their value.</summary>
    public enum ToolType
    {
        None,
        Axe,
        Pickaxe,
        Shovel,
        FishingRod,
        Sickle,
        Hammer
    }

    public static class ToolTypeNames
    {
        public static string Display(ToolType type)
        {
            switch (type)
            {
                case ToolType.Axe: return "Rìu";
                case ToolType.Pickaxe: return "Cuốc chim";
                case ToolType.Shovel: return "Xẻng";
                case ToolType.FishingRod: return "Cần câu";
                case ToolType.Sickle: return "Liềm";
                case ToolType.Hammer: return "Búa";
                default: return string.Empty;
            }
        }
    }
}
