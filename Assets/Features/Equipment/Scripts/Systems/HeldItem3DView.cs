using UnityEngine;
using UnityEngine.Serialization;
using Game.Features.Equipment.Data;

namespace Game.Features.Equipment.Systems
{
    /// <summary>
    /// Shows the held item's 3D prefab in the 3D player's hand. Put it on the Player3D prefab and point the
    /// sockets at the hand sockets. Follows EquipmentManager, so Q / the inventory change it.
    /// </summary>
    public class HeldItem3DView : MonoBehaviour
    {
        [FormerlySerializedAs("_socket")]
        [SerializeField] private Transform _rightSocket;
        [SerializeField] private Transform _leftSocket;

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

            if (_manager == null || _manager.Held == null) return;

            EquippableItem item = _manager.Held;
            if (item.HeldPrefab3D == null) return;

            Transform socket = item.Hand == HeldHand.Left ? _leftSocket : _rightSocket;
            if (socket == null) return;

            _shown = Instantiate(item.HeldPrefab3D, socket);
            _shown.transform.localPosition = Vector3.zero;
            _shown.transform.localRotation = Quaternion.identity;
        }
    }
}
