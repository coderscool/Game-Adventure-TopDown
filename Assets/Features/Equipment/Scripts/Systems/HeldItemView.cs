using System.Collections;
using UnityEngine;
using Game.Features.Character.Systems;

namespace Game.Features.Equipment.Systems
{
    /// <summary>Draws the held item next to the player and swings it. Created by EquipmentManager; needs no prefab or art.</summary>
    public class HeldItemView : MonoBehaviour
    {
        private const float SideOffset = 0.4f;
        private const float HeightOffset = -0.1f;
        private const float SwingSeconds = 0.15f;
        private const float SwingDegrees = 80f;
        private const float LungeDistance = 0.25f;

        private EquipmentManager _manager;
        private Movement _movement;
        private SpriteRenderer _body;
        private SpriteRenderer _renderer;
        private Coroutine _swing;
        private float _side = 1f;
        private float _swingAngle;
        private float _lunge;

        public static HeldItemView Create(EquipmentManager manager, Transform player)
        {
            var go = new GameObject("HeldItem");
            go.transform.SetParent(player, false);

            var view = go.AddComponent<HeldItemView>();
            view._manager = manager;
            view._movement = player.GetComponent<Movement>();
            view._body = player.GetComponentInChildren<SpriteRenderer>();
            view._renderer = go.AddComponent<SpriteRenderer>();
            view._renderer.enabled = false;

            manager.Changed += view.Refresh;
            manager.Swung += view.PlaySwing;
            view.Refresh();
            return view;
        }

        private void OnDestroy()
        {
            if (_manager == null)
                return;

            _manager.Changed -= Refresh;
            _manager.Swung -= PlaySwing;
        }

        private void Refresh()
        {
            var item = _manager.Held;

            if (item == null || item.HeldSprite == null)
            {
                _renderer.enabled = false;
                return;
            }

            _renderer.sprite = item.HeldSprite;
            float height = Mathf.Max(0.01f, item.HeldSprite.bounds.size.y);
            transform.localScale = Vector3.one * (item.HeldSize / height);
            _renderer.enabled = true;
        }

        private void PlaySwing()
        {
            if (!_renderer.enabled)
                return;

            if (_swing != null)
                StopCoroutine(_swing);

            _swing = StartCoroutine(SwingRoutine());
        }

        private IEnumerator SwingRoutine()
        {
            float time = 0f;

            while (time < SwingSeconds)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / SwingSeconds);
                _swingAngle = Mathf.Lerp(0f, -SwingDegrees, t) * _side;
                _lunge = Mathf.Sin(t * Mathf.PI) * LungeDistance;
                yield return null;
            }

            _swingAngle = 0f;
            _lunge = 0f;
            _swing = null;
        }

        private void LateUpdate()
        {
            if (!_renderer.enabled)
                return;

            Vector2 facing = _movement != null ? _movement.Facing : Vector2.down;

            if (Mathf.Abs(facing.x) > 0.1f)
                _side = Mathf.Sign(facing.x);

            Vector2 forward = facing.sqrMagnitude > 0.01f ? facing.normalized : Vector2.down;

            transform.localPosition = new Vector3(_side * SideOffset, HeightOffset, 0f) + (Vector3)(forward * _lunge);
            transform.localRotation = Quaternion.Euler(0f, 0f, _swingAngle);
            _renderer.flipX = _side < 0f;

            if (_body != null)
            {
                _renderer.sortingLayerID = _body.sortingLayerID;
                _renderer.sortingOrder = _body.sortingOrder + (facing.y > 0.5f ? -1 : 1);
            }
        }
    }
}
