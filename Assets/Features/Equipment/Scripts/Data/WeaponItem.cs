using UnityEngine;

namespace Game.Features.Equipment.Data
{
    /// <summary>A weapon. While it is held, pressing Space attacks with these numbers instead of bare hands.</summary>
    [CreateAssetMenu(menuName = "Item/Weapon")]
    public class WeaponItem : EquippableItem
    {
        [Header("Attack")]
        [Min(1f)] [SerializeField] private float _damage = 15f;
        [Tooltip("How far the hit box reaches in front of the player.")]
        [Min(0.5f)] [SerializeField] private float _range = 1.4f;
        [Tooltip("Seconds between two attacks. Smaller = faster.")]
        [Min(0.05f)] [SerializeField] private float _cooldownSeconds = 0.4f;
        [Min(0f)] [SerializeField] private float _knockback = 5f;

        public float Damage => _damage;
        public float Range => _range;
        public float CooldownSeconds => _cooldownSeconds;
        public float Knockback => _knockback;
    }
}
