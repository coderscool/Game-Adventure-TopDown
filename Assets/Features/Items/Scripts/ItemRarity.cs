using UnityEngine;

namespace Game.Features.Items
{
    /// <summary>How rare an item is. Only a label and a colour: it never changes the item's numbers. Append new ranks at the END.</summary>
    public enum ItemRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    /// <summary>The one place that says how each rarity looks. Change a colour or a name here and the whole game follows.</summary>
    public static class RarityStyle
    {
        public static Color ColorOf(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Uncommon: return new Color(0.35f, 0.85f, 0.4f);
                case ItemRarity.Rare: return new Color(0.3f, 0.6f, 1f);
                case ItemRarity.Epic: return new Color(0.7f, 0.4f, 1f);
                case ItemRarity.Legendary: return new Color(1f, 0.65f, 0.15f);
                default: return Color.white;
            }
        }

        public static string NameOf(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Uncommon: return "Không phổ biến";
                case ItemRarity.Rare: return "Hiếm";
                case ItemRarity.Epic: return "Sử thi";
                case ItemRarity.Legendary: return "Huyền thoại";
                default: return "Thường";
            }
        }

        /// <summary>The item name wrapped in its rarity colour (plain for Common).</summary>
        public static string Colored(ItemData item)
        {
            if (item == null)
                return string.Empty;

            if (item.Rarity == ItemRarity.Common)
                return item.ItemName;

            return "<color=#" + ColorUtility.ToHtmlStringRGB(ColorOf(item.Rarity)) + ">" + item.ItemName + "</color>";
        }
    }
}
