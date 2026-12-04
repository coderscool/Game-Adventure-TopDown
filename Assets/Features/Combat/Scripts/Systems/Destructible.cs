using System;
using System.Collections;
using UnityEngine;
using Game.Features.Combat.Model;
using Game.Features.Inventory;
using Game.Features.Items;
using Game.Features.Loot.Data;
using Game.Features.Loot.Systems;

namespace Game.Features.Combat.Systems
{
    /// <summary>
    /// Anything the player breaks by hitting it (Space): a tree, a rock, a pot, a crate.
    /// It shakes when hit and drops its loot when its health runs out. It can grow back after a while.
    /// Add OneTimeObject too if it must stay broken when the player returns.
    /// </summary>
    public class Destructible : MonoBehaviour, IDamageable, ISingleUse
    {
        private static readonly Color HitTint = new Color(1f, 1f, 1f, 0.55f);
        private static readonly Color RefusedTint = new Color(0.6f, 0.6f, 0.9f, 1f);

        [Header("Strength")]
        [Tooltip("The player hits for 10 by default, so 30 means three hits.")]
        [Min(1f)]
        [SerializeField] private float _maxHealth = 30f;
        [Tooltip("Optional. The player must carry this item (an axe, a pickaxe) or hits do nothing.")]
        [SerializeField] private ItemData _requiredTool;

        [Header("Loot")]
        [SerializeField] private LootTable _lootTable;
        [SerializeField] private DropMode _dropMode = DropMode.Ground;
        [SerializeField] private int _goldMin;
        [SerializeField] private int _goldMax;

        [Header("After it breaks")]
        [Tooltip("Seconds until it grows back. 0 = never (use OneTimeObject to remember it).")]
        [SerializeField] private float _respawnSeconds;
        [Tooltip("Optional. Shown while broken (a stump, rubble). If empty the object simply disappears.")]
        [SerializeField] private Sprite _brokenSprite;

        private SpriteRenderer _renderer;
        private SpriteFlasher _flasher;
        private Collider2D[] _colliders;
        private Sprite _normalSprite;
        private Vector3 _restPosition;
        private Coroutine _shakeRoutine;
        private float _health;
        private bool _isBroken;

        public DamageTeam Team => DamageTeam.Enemy;

        public bool IsAlive => !_isBroken;

        public event Action Used;

        private void Awake()
        {
            _renderer = GetComponentInChildren<SpriteRenderer>();
            _colliders = GetComponentsInChildren<Collider2D>();
            _restPosition = transform.localPosition;
            _health = _maxHealth;

            if (_renderer != null)
                _normalSprite = _renderer.sprite;

            _flasher = GetComponent<SpriteFlasher>();
            if (_flasher == null)
                _flasher = gameObject.AddComponent<SpriteFlasher>();
        }

        public void TakeHit(HitInfo hit)
        {
            if (_isBroken || hit.SourceTeam != DamageTeam.Player)
                return;

            if (_requiredTool != null && !PlayerHasTool())
            {
                _flasher.Flash(RefusedTint, 0.15f);
                Debug.Log($"You need {_requiredTool.ItemName} to break this.");
                return;
            }

            _health -= hit.Damage;
            _flasher.Flash(HitTint, 0.1f);
            Shake();

            if (_health <= 0f)
                Break(true);
        }

        public void ApplyUsedState()
        {
            Break(false);
        }

        private bool PlayerHasTool()
        {
            InventoryController inventory = InventoryController.Instance;
            return inventory != null && inventory.HasItem(_requiredTool);
        }

        private void Break(bool giveRewards)
        {
            if (_isBroken)
                return;

            _isBroken = true;
            SetCollidersEnabled(false);
            ResetShake();

            if (_renderer != null)
            {
                if (_brokenSprite != null)
                    _renderer.sprite = _brokenSprite;
                else
                    _renderer.enabled = false;
            }

            if (!giveRewards)
                return;

            LootSpawner.GiveGold(_goldMin, _goldMax);
            LootSpawner.Drop(_lootTable, transform.position, _dropMode);

            Used?.Invoke();

            if (_respawnSeconds > 0f)
                StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(_respawnSeconds);

            _isBroken = false;
            _health = _maxHealth;
            SetCollidersEnabled(true);

            if (_renderer != null)
            {
                _renderer.sprite = _normalSprite;
                _renderer.enabled = true;
            }
        }

        private void SetCollidersEnabled(bool enabled)
        {
            foreach (Collider2D collider in _colliders)
            {
                if (collider != null)
                    collider.enabled = enabled;
            }
        }

        private void Shake()
        {
            if (_shakeRoutine != null)
                StopCoroutine(_shakeRoutine);

            _shakeRoutine = StartCoroutine(ShakeRoutine());
        }

        private IEnumerator ShakeRoutine()
        {
            float time = 0f;
            const float duration = 0.15f;

            while (time < duration)
            {
                time += Time.deltaTime;
                float offset = Mathf.Sin(time * 80f) * 0.06f * (1f - time / duration);
                transform.localPosition = _restPosition + new Vector3(offset, 0f, 0f);
                yield return null;
            }

            ResetShake();
        }

        private void ResetShake()
        {
            if (_shakeRoutine != null)
            {
                StopCoroutine(_shakeRoutine);
                _shakeRoutine = null;
            }

            transform.localPosition = _restPosition;
        }
    }
}
