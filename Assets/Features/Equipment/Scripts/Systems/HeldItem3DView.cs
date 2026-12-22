using UnityEngine;

namespace Game.Features.Equipment.Systems
{
    /// <summary>
    /// Shows the held item's 3D prefab in the 3D player's hand. Put it on the Player3D prefab and point
    /// <see cref="_socket"/> at the hand socket. Follows EquipmentManager, so Q / the inventory change it.
    /// </summary>
    public class HeldItem3DView : MonoBehaviour
    {
        [SerializeField] private Transform _socket;

        private EquipmentManager _manager;
        private GameObject _shown;

        private void Update()
        {
            if (_manager != null) return;

            _manager = EquipmentManager.Instance;
            if (_manager == null) return;

            _manager.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_manager != null)
                _manager.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (_shown != null)
            {
                Destroy(_shown);
                _shown = null;
            }

            if (_socket == null || _manager == null || _manager.Held == null) return;

            GameObject prefab = _manager.Held.HeldPrefab3D;
            if (prefab == null) return;

            _shown = Instantiate(prefab, _socket);
            _shown.transform.localPosition = Vector3.zero;
            _shown.transform.localRotation = Quaternion.identity;
        }
    }
}
