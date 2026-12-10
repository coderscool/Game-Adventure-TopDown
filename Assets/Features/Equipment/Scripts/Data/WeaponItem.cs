using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Features.Equipment.Data
{
    /// <summary>A weapon. While it is held, pressing Space attacks with these numbers instead of bare hands.</summary>
    [CreateAssetMenu(menuName = "Item/Weapon")]
    public class WeaponItem : EquippableItem
    {
        [Header("Attack")]
        [Min(1f)] [SerializeField] private float _damage = 15f;
        [Tooltip("Seconds between two attacks. Smaller = faster.")]
        [Min(0.05f)] [SerializeField] private float _cooldownSeconds = 0.4f;
        [Min(0f)] [SerializeField] private float _knockback = 5f;

        [Header("Hit area (what the weapon can hit)")]
        [SerializeField] private HitShape _shape = HitShape.Box;

        [Tooltip("Box: how far it reaches. Circle and Arc: the radius.")]
        [FormerlySerializedAs("_range")]
        [Min(0.3f)] [SerializeField] private float _length = 1.4f;

        [Tooltip("Box: how wide it is. Arc: the angle in degrees (120 = wide sweep). Not used by Circle.")]
        [Min(0.1f)] [SerializeField] private float _width = 1.4f;

        public float Damage => _damage;
        public float CooldownSeconds => _cooldownSeconds;
        public float Knockback => _knockback;
        public HitShape Shape => _shape;
        public float Length => _length;
        public float Width => _width;
    }
}
