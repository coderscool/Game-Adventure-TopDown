using UnityEngine;
using Game.Features.Character.Systems;

namespace Game.Features.Items
{
    /// <summary>Food, medicine, potions... Eating it restores Hp, Energy and/or Spirit.</summary>
    [CreateAssetMenu(menuName = "Item/Consumable")]
    public class ConsumableItem : ItemData
    {
        [Header("Restores (0 = does not touch that stat)")]
        [SerializeField, Min(0f)] private float _hp;
        [SerializeField, Min(0f)] private float _energy;
        [SerializeField, Min(0f)] private float _spirit;

        public float Hp => _hp;
        public float Energy => _energy;
        public float Spirit => _spirit;

        public override ItemUseResult Use(out string message)
        {
            Player player = Player.Instance;
            if (player == null)
            {
                message = string.Empty;
                return ItemUseResult.NotUsable;
            }

            bool helpsHp = _hp > 0f && player.Hp < player.MaxHp;
            bool helpsEnergy = _energy > 0f && player.Energy < player.MaxEnergy;
            bool helpsSpirit = _spirit > 0f && player.Spirit < player.MaxSpirit;

            if (!helpsHp && !helpsEnergy && !helpsSpirit)
            {
                message = "Chỉ số đã đầy, chưa cần dùng";
                return ItemUseResult.NotUsable;
            }

            if (helpsHp) player.Hp += _hp;
            if (helpsEnergy) player.Energy += _energy;
            if (helpsSpirit) player.Spirit += _spirit;

            message = ItemName + ": " + Describe();
            return ItemUseResult.Used;
        }

        /// <summary>"+30 Máu, +10 Năng lượng" - handy for tooltips.</summary>
        public string Describe()
        {
            string text = string.Empty;
            if (_hp > 0f) text += "+" + Mathf.RoundToInt(_hp) + " Máu  ";
            if (_energy > 0f) text += "+" + Mathf.RoundToInt(_energy) + " Năng lượng  ";
            if (_spirit > 0f) text += "+" + Mathf.RoundToInt(_spirit) + " Tinh thần";
            return text.Trim();
        }
    }
}
