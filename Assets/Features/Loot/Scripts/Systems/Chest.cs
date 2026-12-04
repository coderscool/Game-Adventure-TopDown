using System;
using UnityEngine;
using Game.Features.Inventory;
using Game.Features.Items;
using Game.Features.Loot.Data;
using Game.Shared;

namespace Game.Features.Loot.Systems
{
    /// <summary>
    /// A chest. Put it on an object with a trigger collider; the player presses E near it to open it.
    /// Add OneTimeObject too if it must stay open when the player returns.
    /// </summary>
    public class Chest : MonoBehaviour, ISingleUse
    {
        private const KeyCode InteractKey = KeyCode.E;
        private static readonly Color OpenedTint = new Color(0.6f, 0.6f, 0.6f, 1f);

        [Header("Contents")]
        [Tooltip("Entries with chance 1 are fixed rewards; lower chances are random bonus items.")]
        [SerializeField] private LootTable _lootTable;
        [SerializeField] private DropMode _dropMode = DropMode.Ground;
        [SerializeField] private int _goldMin;
        [SerializeField] private int _goldMax;

        [Header("Lock (optional)")]
        [Tooltip("The player must carry this item to open the chest.")]
        [SerializeField] private ItemData _requiredKey;
        [Tooltip("Take the key away when the chest is opened.")]
        [SerializeField] private bool _consumeKey;

        [Header("Look")]
        [Tooltip("Optional. Shown after opening. If empty the chest just turns darker.")]
        [SerializeField] private Sprite _openedSprite;
        [Tooltip("The sprite to change. Leave empty to use the one on this object.")]
        [SerializeField] private SpriteRenderer _renderer;

        private bool _isPlayerNear;
        private bool _isOpened;

        public event Action Used;

        private void Awake()
        {
            if (_renderer == null)
                _renderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void Update()
        {
            if (_isPlayerNear && !_isOpened && Input.GetKeyDown(InteractKey))
                TryOpen();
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
            _isOpened = true;
            ShowOpened();
        }

        private void TryOpen()
        {
            if (_requiredKey != null)
            {
                InventoryController inventory = InventoryController.Instance;

                if (inventory == null || !inventory.HasItem(_requiredKey))
                {
                    Debug.Log($"Chest is locked: you need {_requiredKey.ItemName}.");
                    return;
                }

                if (_consumeKey)
                    inventory.RemoveItem(_requiredKey, 1);
            }

            _isOpened = true;
            ShowOpened();

            Vector2 position = (Vector2)transform.position + Vector2.down * 0.6f;
            LootSpawner.GiveGold(_goldMin, _goldMax);
            LootSpawner.Drop(_lootTable, position, _dropMode);

            Used?.Invoke();
        }

        private void ShowOpened()
        {
            if (_renderer == null)
                return;

            if (_openedSprite != null)
                _renderer.sprite = _openedSprite;
            else
                _renderer.color = OpenedTint;
        }
    }
}
