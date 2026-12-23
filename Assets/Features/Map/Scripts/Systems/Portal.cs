using UnityEngine;
using Game.Features.GameFlow.Managers;
using Game.Features.Inventory;
using Game.Features.Items;
using Game.Shared;

namespace Game.Features.Map.Systems
{
    /// <summary>
    /// A door, cave mouth or stairs. Put it on an object with a trigger collider.
    /// When the player steps in (or presses E) they travel to another scene, behind the loading screen,
    /// and appear at the SpawnPoint with the matching id.
    /// </summary>
    public class Portal : MonoBehaviour
    {
        private const KeyCode InteractKey = KeyCode.E;

        [Header("Destination")]
        [Tooltip("Scene name. It must be in File > Build Settings.")]
        [SerializeField] private string _targetScene;
        [Tooltip("The Spawn Id of a SpawnPoint in the target scene, e.g. HouseEntrance.")]
        [SerializeField] private string _targetSpawnId = "PlayerStart";

        [Header("Rules")]
        [Tooltip("Enter by just walking in. Off: the player must press E.")]
        [SerializeField] private bool _autoEnter;
        [Tooltip("Optional. The player must carry this item to go through (it is not used up).")]
        [SerializeField] private ItemData _requiredItem;

        private bool _isPlayerNear;

        private void Update()
        {
            if (_isPlayerNear && !_autoEnter && Input.GetKeyDown(InteractKey))
                TryEnter();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag(GameTags.Player))
                return;

            _isPlayerNear = true;

            if (_autoEnter)
                TryEnter();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.CompareTag(GameTags.Player))
                _isPlayerNear = false;
        }

        // 3D maps (World3DScene): the player has a CharacterController instead of a Collider2D.
        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(GameTags.Player))
                return;

            _isPlayerNear = true;

            if (_autoEnter)
                TryEnter();
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag(GameTags.Player))
                _isPlayerNear = false;
        }

        private void OnDisable()
        {
            _isPlayerNear = false;
        }

        private void TryEnter()
        {
            if (GameManager.Instance == null)
            {
                Debug.LogWarning("Portal: no GameManager (start the game from the Bootstrap).");
                return;
            }

            if (string.IsNullOrEmpty(_targetScene))
            {
                Debug.LogWarning("Portal: Target Scene is empty.", this);
                return;
            }

            if (_requiredItem != null && !HasRequiredItem())
            {
                Debug.Log($"Portal: you need {_requiredItem.ItemName} to go through.");
                return;
            }

            _isPlayerNear = false;
            GameManager.Instance.TravelTo(_targetScene, _targetSpawnId);
        }

        private bool HasRequiredItem()
        {
            InventoryController inventory = InventoryController.Instance;
            return inventory != null && inventory.HasItem(_requiredItem);
        }
    }
}
