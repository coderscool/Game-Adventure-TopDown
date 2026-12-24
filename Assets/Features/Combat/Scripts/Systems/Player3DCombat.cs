using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Game.Features.Character.Systems;
using Game.Features.Combat.Model;
using Game.Features.Equipment.Data;
using Game.Features.Equipment.Systems;

namespace Game.Features.Combat.Systems
{
    /// <summary>
    /// The 3D character's melee attack. Left mouse button starts a swing; the hit lands a moment later
    /// (when the blade is out in front) and hits everything inside the held weapon's area in front of the player.
    /// Added to the 3D body by Player3DMode. A held ToolItem or empty hands use the bare-hand numbers below,
    /// so an axe still chops a tree (the tree itself checks it is an axe).
    /// </summary>
    public class Player3DCombat : MonoBehaviour
    {
        private static readonly int AttackHash = Animator.StringToHash("Attack");

        [Header("Bare hands / tools")]
        [SerializeField] private float _damage = 10f;
        [Tooltip("How far the hit area reaches in front of the player (metres).")]
        [SerializeField] private float _range = 1.6f;
        [Tooltip("How wide the hit area is (metres).")]
        [SerializeField] private float _width = 1.6f;
        [SerializeField] private float _knockback = 5f;
        [SerializeField] private float _cooldownSeconds = 0.6f;

        [Header("Timing")]
        [Tooltip("Seconds from pressing the button to the hit landing (when the blade passes in front of the body).")]
        [SerializeField] private float _hitDelaySeconds = 0.3f;
        [Tooltip("The player cannot walk for this long after swinging; roughly the length of the swing animation.")]
        [SerializeField] private float _lockSeconds = 0.6f;

        [Header("Targets")]
        [SerializeField] private LayerMask _hitMask = ~0;
        [Tooltip("Height of the hit area's centre above the feet (metres).")]
        [SerializeField] private float _chestHeight = 0.9f;

        private Player3DMovement _movement;
        private Animator _animator;
        private float _nextAttackTime;

        private void Awake()
        {
            _movement = GetComponent<Player3DMovement>();
            _animator = GetComponentInChildren<Animator>();
        }

        private void Update()
        {
            if (!Input.GetMouseButtonDown(0) || Time.time < _nextAttackTime)
                return;

            if (_movement == null || _movement.IsLocked || !_movement.IsGrounded)
                return;

            // A click on the inventory, the shop or another window is not an attack.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            StartSwing();
        }

        private void StartSwing()
        {
            EquipmentManager equipment = EquipmentManager.Instance;
            WeaponItem weapon = equipment != null ? equipment.Held as WeaponItem : null;

            float cooldown = weapon != null ? weapon.CooldownSeconds : _cooldownSeconds;
            _nextAttackTime = Time.time + cooldown;

            if (_animator != null)
                _animator.SetTrigger(AttackHash);

            _movement.LockInput(_lockSeconds);
            equipment?.NotifySwing();

            StartCoroutine(HitAfterDelay());
        }

        private IEnumerator HitAfterDelay()
        {
            yield return new WaitForSeconds(_hitDelaySeconds);
            Strike();
        }

        private void Strike()
        {
            EquipmentManager equipment = EquipmentManager.Instance;
            WeaponItem weapon = equipment != null ? equipment.Held as WeaponItem : null;

            float damage = weapon != null ? weapon.Damage : _damage;
            HitShape shape = weapon != null ? weapon.Shape : HitShape.Box;
            float length = weapon != null ? weapon.Length : _range;
            float width = weapon != null ? weapon.Width : _width;
            float knockback = weapon != null ? weapon.Knockback : _knockback;

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 origin = transform.position + Vector3.up * _chestHeight;

            Collider[] colliders;
            switch (shape)
            {
                case HitShape.Circle:
                    colliders = Physics.OverlapSphere(origin + forward * length, length, _hitMask, QueryTriggerInteraction.Ignore);
                    break;

                case HitShape.Arc:
                    colliders = Physics.OverlapSphere(origin, length, _hitMask, QueryTriggerInteraction.Ignore);
                    break;

                default:
                    colliders = Physics.OverlapBox(
                        origin + forward * (length * 0.5f),
                        new Vector3(width * 0.5f, _chestHeight + 0.4f, length * 0.5f),
                        Quaternion.LookRotation(forward, Vector3.up),
                        _hitMask,
                        QueryTriggerInteraction.Ignore);
                    break;
            }

            var alreadyHit = new HashSet<IDamageable>();
            var direction = new Vector2(forward.x, forward.z);

            foreach (Collider collider in colliders)
            {
                if (collider.transform.IsChildOf(transform) || collider.transform.IsChildOf(Player.Instance.transform))
                    continue;

                if (shape == HitShape.Arc && !IsInsideArc(collider, origin, forward, width))
                    continue;

                IDamageable target = collider.GetComponentInParent<IDamageable>();
                if (target == null || target.Team == DamageTeam.Player || !target.IsAlive || !alreadyHit.Add(target))
                    continue;

                target.TakeHit(new HitInfo(damage, direction, knockback, DamageTeam.Player));
            }
        }

        // A fan hits what is inside the radius and within half the angle either side of the facing direction.
        private static bool IsInsideArc(Collider collider, Vector3 origin, Vector3 forward, float arcDegrees)
        {
            Vector3 toTarget = Vector3.ProjectOnPlane(collider.ClosestPoint(origin) - origin, Vector3.up);
            return toTarget.sqrMagnitude < 0.0001f || Vector3.Angle(forward, toTarget) <= arcDegrees * 0.5f;
        }
    }
}
