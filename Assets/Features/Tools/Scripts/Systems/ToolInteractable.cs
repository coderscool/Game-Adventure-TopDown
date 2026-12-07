using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using Game.Features.Equipment.Systems;
using Game.Features.Loot.Data;
using Game.Features.Loot.Systems;
using Game.Features.Tools.Data;
using Game.Shared;

namespace Game.Features.Tools.Systems
{
    /// <summary>
    /// Something the player works on with a tool by standing next to it and pressing E:
    /// a fishing spot, a dig spot, an ore vein, a bush to cut, a lock to pick.
    /// Needs a trigger collider. Add OneTimeObject too if it must stay used when the player returns.
    /// </summary>
    public class ToolInteractable : MonoBehaviour, ISingleUse
    {
        private const KeyCode InteractKey = KeyCode.E;
        private static readonly Color UsedTint = new Color(0.6f, 0.6f, 0.6f, 1f);

        [Header("Tool")]
        [SerializeField] private ToolRequirement _tool;

        [Header("Reward")]
        [SerializeField] private LootTable _lootTable;
        [SerializeField] private DropMode _dropMode = DropMode.Inventory;
        [SerializeField] private int _goldMin;
        [SerializeField] private int _goldMax;

        [Header("After use")]
        [Tooltip("Seconds until it can be used again. 0 = never (add OneTimeObject to remember it).")]
        [SerializeField] private float _respawnSeconds;
        [Tooltip("Optional. Shown while it is used up. If empty it just turns darker.")]
        [SerializeField] private Sprite _usedSprite;
        [Tooltip("The sprite to change. Leave empty to use the one on this object.")]
        [SerializeField] private SpriteRenderer _renderer;

        [Header("Extra")]
        [Tooltip("Anything else that should happen: open a door, play a sound, start a quest...")]
        [SerializeField] private UnityEvent _onUsed;

        private bool _isPlayerNear;
        private bool _isUsed;
        private Sprite _normalSprite;
        private Color _normalColor = Color.white;

        public event Action Used;

        private void Awake()
        {
            if (_renderer == null)
                _renderer = GetComponentInChildren<SpriteRenderer>();

            if (_renderer != null)
            {
                _normalSprite = _renderer.sprite;
                _normalColor = _renderer.color;
            }
        }

        private void Update()
        {
            if (_isPlayerNear && !_isUsed && Input.GetKeyDown(InteractKey))
                TryUse();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag(GameTags.Player))
                _isPlayerNear = true;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.CompareTag(GameTags.Player))
                _isPlayerNear = false;
        }

        private void OnDisable()
        {
            _isPlayerNear = false;
        }

        public void ApplyUsedState()
        {
            _isUsed = true;
            ShowUsed();
        }

        private void TryUse()
        {
            if (!_tool.IsMet())
            {
                Debug.Log(_tool.Describe());
                return;
            }

            _isUsed = true;
            ShowUsed();

            LootSpawner.GiveGold(_goldMin, _goldMax);
            LootSpawner.Drop(_lootTable, (Vector2)transform.position + Vector2.down * 0.6f, _dropMode);

            EquipmentManager.Instance?.NotifySwing();
            _onUsed?.Invoke();
            Used?.Invoke();

            if (_respawnSeconds > 0f)
                StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(_respawnSeconds);

            _isUsed = false;

            if (_renderer != null)
            {
                _renderer.sprite = _normalSprite;
                _renderer.color = _normalColor;
            }
        }

        private void ShowUsed()
        {
            if (_renderer == null)
                return;

            if (_usedSprite != null)
                _renderer.sprite = _usedSprite;
            else
                _renderer.color = UsedTint;
        }
    }
}
