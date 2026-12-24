using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Game.Features.Character.Systems;
using Game.Features.Combat.Model;
using Game.Features.Inventory;
using Game.Features.Items;
using Game.Features.Loot.Data;
using Game.Features.Loot.Systems;
using Game.Features.Tools.Data;

namespace Game.Features.Combat.Systems
{
    /// <summary>
    /// Anything in a 3D map the player breaks by hitting it: a tree (axe), a rock (pickaxe), a crate.
    /// It sways when hit; at zero health it falls over (or pops), leaves an optional stump / rubble prefab,
    /// puts its loot straight into the inventory and can grow back after a while.
    /// Needs a 3D collider (a capsule around the trunk is enough).
    /// </summary>
    public class Destructible3D : MonoBehaviour, IDamageable, ISingleUse
    {
        public enum BreakStyle
        {
            /// <summary>Tips over away from the hit, like a felled tree.</summary>
            Fall,
            /// <summary>Shrinks away quickly, like a rock or a pot.</summary>
            Pop
        }

        private static readonly List<(ItemData item, int amount)> Rolled = new List<(ItemData item, int amount)>();

        [Header("Strength")]
        [Tooltip("The player hits for 10 by default, so 30 means three hits.")]
        [Min(1f)]
        [SerializeField] private float _maxHealth = 30f;
        [Tooltip("The player must hold this kind of tool (axe, pickaxe) or hits do nothing. Type None = no tool needed.")]
        [SerializeField] private ToolRequirement _tool;

        [Header("Loot (goes straight into the inventory)")]
        [SerializeField] private LootTable _lootTable;
        [SerializeField] private int _goldMin;
        [SerializeField] private int _goldMax;

        [Header("When it breaks")]
        [SerializeField] private BreakStyle _style = BreakStyle.Fall;
        [Min(0.1f)]
        [SerializeField] private float _breakSeconds = 0.7f;
        [Tooltip("Optional. Appears where it stood (a stump, rubble).")]
        [SerializeField] private GameObject _brokenPrefab;
        [Tooltip("Seconds until it grows back. 0 = never (add OneTimeObject to remember it between visits).")]
        [SerializeField] private float _respawnSeconds;

        private Collider[] _colliders;
        private Renderer[] _renderers;
        private Quaternion _restRotation;
        private Vector3 _restScale;
        private GameObject _brokenInstance;
        private Coroutine _motion;
        private Vector3 _lastHitDirection = Vector3.forward;
        private float _health;
        private bool _isBroken;

        public DamageTeam Team => DamageTeam.Enemy;

        public bool IsAlive => !_isBroken;

        public event Action Used;

        private void Awake()
        {
            _colliders = GetComponentsInChildren<Collider>();
            _renderers = GetComponentsInChildren<Renderer>();
            _restRotation = transform.localRotation;
            _restScale = transform.localScale;
            _health = _maxHealth;
        }

        public void TakeHit(HitInfo hit)
        {
            if (_isBroken || hit.SourceTeam != DamageTeam.Player)
                return;

            _lastHitDirection = new Vector3(hit.Direction.x, 0f, hit.Direction.y);
            if (_lastHitDirection.sqrMagnitude < 0.0001f)
                _lastHitDirection = transform.forward;
            _lastHitDirection.Normalize();

            if (!_tool.IsMet())
            {
                Sway(0.3f);
                Debug.Log(_tool.Describe());
                return;
            }

            _health -= hit.Damage;
            Sway(1f);

            if (_health <= 0f)
                Break(true);
        }

        public void ApplyUsedState()
        {
            Break(false);
        }

        private void Break(bool giveRewards)
        {
            if (_isBroken)
                return;

            _isBroken = true;
            SetCollidersEnabled(false);

            SpawnBroken();

            if (!giveRewards)
            {
                SetRenderersEnabled(false);
                return;
            }

            LootSpawner.GiveGold(_goldMin, _goldMax);
            GiveLoot();
            Used?.Invoke();

            StopMotion();
            _motion = StartCoroutine(BreakRoutine());

            if (_respawnSeconds > 0f)
                StartCoroutine(RespawnRoutine());
        }

        private void GiveLoot()
        {
            if (_lootTable == null)
                return;

            Rolled.Clear();
            _lootTable.Roll(Rolled);

            InventoryController inventory = InventoryController.Instance;
            foreach ((ItemData item, int amount) in Rolled)
            {
                if (inventory == null || !inventory.AddItem(item, amount))
                    Debug.Log("Túi đồ đầy, không nhận được " + item.ItemName);
            }
            Rolled.Clear();
        }

        private void SpawnBroken()
        {
            if (_brokenPrefab == null)
                return;

            _brokenInstance = Instantiate(_brokenPrefab, transform.position, _restRotation, transform.parent);
            _brokenInstance.transform.localScale = _restScale;
        }

        // ---------- motion ----------

        private void Sway(float strength)
        {
            StopMotion();
            _motion = StartCoroutine(SwayRoutine(strength));
        }

        private void StopMotion()
        {
            if (_motion != null)
            {
                StopCoroutine(_motion);
                _motion = null;
            }
        }

        private IEnumerator SwayRoutine(float strength)
        {
            const float duration = 0.3f;
            Vector3 axis = Vector3.Cross(Vector3.up, _lastHitDirection);
            float time = 0f;

            while (time < duration)
            {
                time += Time.deltaTime;
                float angle = Mathf.Sin(time * 45f) * 5f * strength * (1f - time / duration);
                transform.localRotation = _restRotation * Quaternion.AngleAxis(angle, axis);
                yield return null;
            }

            transform.localRotation = _restRotation;
            _motion = null;
        }

        private IEnumerator BreakRoutine()
        {
            float time = 0f;

            if (_style == BreakStyle.Fall)
            {
                // Tips over away from the player, speeding up like a falling trunk.
                Vector3 axis = Vector3.Cross(Vector3.up, _lastHitDirection);
                while (time < _breakSeconds)
                {
                    time += Time.deltaTime;
                    float t = Mathf.Clamp01(time / _breakSeconds);
                    transform.localRotation = _restRotation * Quaternion.AngleAxis(85f * t * t, axis);
                    yield return null;
                }
            }
            else
            {
                float duration = Mathf.Min(_breakSeconds, 0.2f);
                while (time < duration)
                {
                    time += Time.deltaTime;
                    transform.localScale = _restScale * (1f - Mathf.Clamp01(time / duration));
                    yield return null;
                }
            }

            SetRenderersEnabled(false);
            transform.localRotation = _restRotation;
            transform.localScale = _restScale;
            _motion = null;
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(_respawnSeconds);

            StopMotion();
            if (_brokenInstance != null)
                Destroy(_brokenInstance);

            _isBroken = false;
            _health = _maxHealth;
            transform.localRotation = _restRotation;
            transform.localScale = _restScale;
            SetRenderersEnabled(true);
            SetCollidersEnabled(true);
        }

        private void SetCollidersEnabled(bool enabled)
        {
            foreach (Collider collider in _colliders)
            {
                if (collider != null)
                    collider.enabled = enabled;
            }
        }

        private void SetRenderersEnabled(bool enabled)
        {
            foreach (Renderer r in _renderers)
            {
                if (r != null)
                    r.enabled = enabled;
            }
        }
    }
}
