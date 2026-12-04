using UnityEngine;
using Game.Features.Character.Systems;
using Game.Features.Inventory;
using Game.Features.Items;

namespace Game.Features.Loot.Systems
{
    /// <summary>
    /// An item lying on the ground. It hops out of its source, waits a moment, then flies to the player
    /// who comes close and goes into the inventory. If the inventory is full it stays put.
    /// Built entirely in code: no prefab needed.
    /// </summary>
    public class WorldItem : MonoBehaviour
    {
        private const string SortingLayerName = "Characters";
        private const float IconWorldSize = 0.5f;
        private const float HopSeconds = 0.35f;
        private const float HopHeight = 0.5f;
        private const float PickupDelaySeconds = 0.6f;
        private const float MagnetRadius = 2.5f;
        private const float MagnetSpeed = 7f;
        private const float PickupRadius = 0.35f;
        private const float LifetimeSeconds = 180f;
        private const float RetrySeconds = 1f;

        private ItemData _item;
        private int _amount;
        private Vector2 _from;
        private Vector2 _to;
        private float _age;
        private float _nextTryTime;
        private bool _warnedFull;
        private SpriteRenderer _renderer;
        private Transform _visual;

        /// <summary>Creates an item that hops from origin to a random spot nearby.</summary>
        public static WorldItem Spawn(ItemData item, int amount, Vector2 origin)
        {
            var root = new GameObject("Drop_" + item.ItemName);
            root.transform.position = origin;

            var worldItem = root.AddComponent<WorldItem>();
            worldItem.Setup(item, amount, origin);
            return worldItem;
        }

        private void Setup(ItemData item, int amount, Vector2 origin)
        {
            _item = item;
            _amount = amount;
            _from = origin;
            _to = origin + Random.insideUnitCircle.normalized * Random.Range(0.4f, 0.9f);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            _visual = visual.transform;

            _renderer = visual.AddComponent<SpriteRenderer>();
            _renderer.sortingLayerName = SortingLayerName;

            if (item.Icon != null)
            {
                _renderer.sprite = item.Icon;
                float height = Mathf.Max(0.01f, item.Icon.bounds.size.y);
                _visual.localScale = Vector3.one * (IconWorldSize / height);
            }
            else
            {
                _renderer.sprite = PlaceholderIcon.Square;
                _renderer.color = new Color(1f, 0.85f, 0.3f, 1f);
                _visual.localScale = Vector3.one * (IconWorldSize * 0.6f);
            }
        }

        private void Update()
        {
            _age += Time.deltaTime;

            if (_age > LifetimeSeconds)
            {
                Destroy(gameObject);
                return;
            }

            if (_age < HopSeconds)
            {
                float t = _age / HopSeconds;
                transform.position = Vector2.Lerp(_from, _to, t);
                _visual.localPosition = new Vector3(0f, Mathf.Sin(t * Mathf.PI) * HopHeight, 0f);
                UpdateSorting();
                return;
            }

            // Resting: bob a little so the item is easy to see.
            _visual.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 3f) * 0.04f, 0f);

            if (_age < PickupDelaySeconds)
                return;

            TryCollect();
        }

        private void TryCollect()
        {
            Player player = Player.Instance;
            if (player == null)
                return;

            Vector2 playerPosition = player.transform.position;
            float distance = Vector2.Distance(transform.position, playerPosition);

            if (distance > MagnetRadius || Time.time < _nextTryTime)
                return;

            if (distance > PickupRadius)
            {
                transform.position = Vector2.MoveTowards(transform.position, playerPosition, MagnetSpeed * Time.deltaTime);
                UpdateSorting();
                return;
            }

            InventoryController inventory = InventoryController.Instance;
            if (inventory != null && inventory.AddItem(_item, _amount))
            {
                Destroy(gameObject);
                return;
            }

            _nextTryTime = Time.time + RetrySeconds;

            if (!_warnedFull)
            {
                _warnedFull = true;
                Debug.Log($"Inventory full: {_item.ItemName} stays on the ground.");
            }
        }

        private void UpdateSorting()
        {
            _renderer.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f);
        }
    }
}
