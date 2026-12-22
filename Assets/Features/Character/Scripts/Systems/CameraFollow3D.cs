using UnityEngine;

namespace Game.Features.Character.Systems
{
    /// <summary>
    /// Third-person orbit camera (Zelda / Genshin style). Put it on a Camera that is a child of the player:
    /// it detaches itself on start and then follows.
    /// Hold the right mouse button and move the mouse to orbit, Q/E rotate with keys, the wheel zooms.
    /// Geometry between the player and the camera pulls the camera in instead of hiding the player.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow3D : MonoBehaviour
    {
        private static readonly RaycastHit[] CollisionHits = new RaycastHit[16];

        [Header("Target")]
        [SerializeField] private Transform _target;
        [Tooltip("Height above the player's feet that the camera looks at (about the chest/neck).")]
        [SerializeField] private float _lookHeight = 1.5f;
        [Tooltip("Sideways shift of the camera for an over-the-shoulder look. 0 = centred behind the player.")]
        [SerializeField] private float _shoulderOffset;

        [Header("Orbit")]
        [SerializeField] private float _pitch = 28f;
        [SerializeField] private float _yaw;
        [SerializeField] private float _minPitch = -10f;
        [SerializeField] private float _maxPitch = 65f;
        [SerializeField] private float _mouseSensitivity = 2f;
        [SerializeField] private float _rotateSpeed = 100f;
        [SerializeField] private bool _invertY;

        [Header("Distance")]
        [SerializeField] private float _distance = 5.5f;
        [SerializeField] private float _minDistance = 3f;
        [SerializeField] private float _maxDistance = 12f;
        [SerializeField] private float _zoomSpeed = 1.2f;

        [Header("Lens")]
        [SerializeField] private float _fieldOfView = 52f;

        [Header("Follow")]
        [Tooltip("Smoothing of the camera pivot following the player. Rotation itself is never smoothed.")]
        [SerializeField] private float _smoothTime = 0.08f;

        [Header("Collision")]
        [SerializeField] private float _collisionRadius = 0.3f;
        [SerializeField] private float _minCollisionDistance = 0.8f;
        [SerializeField] private float _recoverSpeed = 6f;
        [SerializeField] private LayerMask _collisionMask = ~0;

        private Camera _camera;
        private Vector3 _pivot;
        private Vector3 _pivotVelocity;
        private float _currentDistance;
        private bool _dragging;

        private void Start()
        {
            _camera = GetComponent<Camera>();
            _camera.fieldOfView = _fieldOfView;

            if (_target == null)
                _target = transform.parent;

            transform.SetParent(null, true);

            _currentDistance = _distance;
            if (_target != null)
            {
                _pivot = PivotGoal();
                Apply(0f);
            }
        }

        private void OnDisable()
        {
            SetDragging(false);
        }

        private void LateUpdate()
        {
            if (_target == null) return;

            float dt = Time.deltaTime;
            ReadInput(dt);

            _pivot = Vector3.SmoothDamp(_pivot, PivotGoal(), ref _pivotVelocity, _smoothTime);
            Apply(dt);
        }

        private Vector3 PivotGoal()
        {
            return _target.position + Vector3.up * _lookHeight;
        }

        private void ReadInput(float dt)
        {
            bool wantsOrbit = Input.GetMouseButton(1);
            if (wantsOrbit != _dragging)
                SetDragging(wantsOrbit);

            if (_dragging)
            {
                float ySign = _invertY ? 1f : -1f;
                _yaw += Input.GetAxisRaw("Mouse X") * _mouseSensitivity;
                _pitch += Input.GetAxisRaw("Mouse Y") * _mouseSensitivity * ySign;
            }

            float turn = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
            _yaw += turn * _rotateSpeed * dt;

            _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);
            _yaw = Mathf.Repeat(_yaw, 360f);

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.001f)
                _distance = Mathf.Clamp(_distance - scroll * _zoomSpeed, _minDistance, _maxDistance);
        }

        private void SetDragging(bool dragging)
        {
            _dragging = dragging;
            Cursor.lockState = dragging ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !dragging;
        }

        private void Apply(float dt)
        {
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 back = rotation * Vector3.back;
            Vector3 origin = _pivot + rotation * Vector3.right * _shoulderOffset;

            float allowed = ResolveCollision(origin, back, _distance);

            // Pull in at once so geometry never covers the player; ease back out so it does not pop.
            _currentDistance = allowed < _currentDistance
                ? allowed
                : Mathf.MoveTowards(_currentDistance, allowed, _recoverSpeed * dt);

            transform.SetPositionAndRotation(origin + back * _currentDistance, rotation);
        }

        private float ResolveCollision(Vector3 origin, Vector3 direction, float maxDistance)
        {
            int count = Physics.SphereCastNonAlloc(origin, _collisionRadius, direction, CollisionHits,
                maxDistance, _collisionMask, QueryTriggerInteraction.Ignore);

            float best = maxDistance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = CollisionHits[i];
                if (hit.distance <= 0f) continue;
                if (_target != null && hit.collider.transform.IsChildOf(_target)) continue;
                best = Mathf.Min(best, hit.distance);
            }

            return Mathf.Max(best, Mathf.Min(_minCollisionDistance, maxDistance));
        }
    }
}
