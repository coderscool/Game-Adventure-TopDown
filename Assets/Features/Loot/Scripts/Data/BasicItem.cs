using UnityEngine;
using Game.Features.Items;

namespace Game.Features.Loot.Data
{
    /// <summary>
    /// A plain item with no special behaviour: wood, stone, meat, hide... Create from Create > Item > Basic Item.
    /// Put the asset in Features/Items/Resources/Items so saves can find it.
    /// </summary>
    [CreateAssetMenu(menuName = "Item/Basic Item", fileName = "Item_New")]
    public class BasicItem : ItemData
    {
    }
}
