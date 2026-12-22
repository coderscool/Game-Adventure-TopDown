using UnityEngine;

namespace Game.Features.Character.Systems
{
    /// <summary>
    /// Walks the 3D character with WASD relative to the camera, using a CharacterController.
    /// Shift sprints, left mouse button swings the sword, and the character never walks into the sea.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class Player3DMovement : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");

        private static readonly RaycastHit[] GroundHits = new RaycastHit[16];

        [Header("Speed")]
        [SerializeField] private float _runSpeed = 4.5f;
        [SerializeField] private float _sprintSpeed = 7f;
        [SerializeField] private float _acceleration = 22f;
        [SerializeField] private float _deceleration = 30f;
        [SerializeField] private float _turnSpeed = 720f;
        [Tooltip("Share of top speed kept while turning around 180 degrees; makes a sharp turn pivot instead of slide.")]
        [SerializeField, Range(0f, 1f)] private float _turnSlowdown = 0.25f;

        [Header("Physics")]
        [SerializeField] private float _gravity = -25f;

        [Header("Water")]
        [Tooltip("Ground lower than this is sea/shore; the character cannot step there.")]
        [SerializeField] private float _minGroundY = -0.25f;
        [SerializeField] private LayerMask _groundMask = ~0;

        [Header("Combat")]
        [SerializeField] private float _attackLockSeconds = 0.7f;

        [SerializeField] private Animator _animator;
        [SerializeField] private Camera _camera;

        private CharacterController _controller;
        private Vector3 _velocity;
        private float _speed;
        private float _verticalSpeed;
        private float _lockedUntil;

        /// <summary>Stops walking input for a moment, e.g. while attacking or being hit.</summary>
        public void LockInput(float seconds)
        {
            _lockedUntil = Mathf.Max(_lockedUntil, Time.time + seconds);
        }

        public void PlayHit()
        {
            if (_animator != null) _animator.SetTrigger(HitHash);
            LockInput(0.4f);
        }

        public void PlayDie()
        {
            if (_animator != null) _animator.SetTrigger(DieHash);
            LockInput(float.MaxValue * 0.5f);
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>();
            if (_camera == null)
                _camera = GetComponentInChildren<Camera>(true);
        }

        private void Start()
        {
            DisableLegacy2DRig();
        }

        /// <summary>
        /// The bootstrap spawns the 2D player and its camera in every scene. In a 3D scene they would
        /// read the same keys and fight over the camera, so switch them off here.
        /// </summary>
        private void DisableLegacy2DRig()
        {
            if (Player.Instance != null && Player.Instance.gameObject != gameObject)
                Player.Instance.gameObject.SetActive(false);

            foreach (Camera other in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (other == _camera || other.targetTexture != null) continue;

                other.enabled = false;
                if (other.CompareTag("MainCamera"))
                    other.tag = "Untagged";

                var listener = other.GetComponent<AudioListener>();
                if (listener != null)
                    listener.enabled = false;
            }
        }

        private void Update()
        {
            if (_camera == null)
                _camera = Camera.main;

            float dt = Time.deltaTime;
            bool locked = Time.time < _lockedUntil;

            Vector2 input = locked
                ? Vector2.zero
                : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 1f)
                input.Normalize();

            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            if (_camera != null)
            {
                forward = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(_camera.transform.right, Vector3.up).normalized;
            }

            Vector3 wish = forward * input.y + right * input.x;
            Vector3 wishDir = wish.sqrMagnitude > 1e-4f ? wish.normalized : Vector3.zero;

            // Zelda-style: the character turns toward the pressed direction (relative to the camera)
            // and always runs along the way it faces, so there is no sliding when changing direction.
            float targetSpeed = 0f;
            if (wishDir != Vector3.zero)
            {
                Quaternion look = Quaternion.LookRotation(wishDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, _turnSpeed * dt);

                float top = Input.GetKey(KeyCode.LeftShift) ? _sprintSpeed : _runSpeed;
                float align = Vector3.Dot(transform.forward, wishDir);
                targetSpeed = top * Mathf.Lerp(_turnSlowdown, 1f, Mathf.InverseLerp(-0.5f, 0.8f, align));
            }

            float rate = targetSpeed > _speed ? _acceleration : _deceleration;
            _speed = Mathf.MoveTowards(_speed, targetSpeed, rate * dt);
            _velocity = transform.forward * _speed;

            Vector3 step = BlockWater(_velocity * dt);

            if (_controller.isGrounded && _verticalSpeed < 0f)
                _verticalSpeed = -2f;
            _verticalSpeed += _gravity * dt;
            step.y = _verticalSpeed * dt;
            _controller.Move(step);

            if (!locked && _controller.isGrounded && Input.GetMouseButtonDown(0))
            {
                if (_animator != null) _animator.SetTrigger(AttackHash);
                LockInput(_attackLockSeconds);
            }

            if (_animator != null)
            {
                _animator.SetFloat(SpeedHash, _speed, 0.06f, dt);
            }
        }

        private Vector3 BlockWater(Vector3 step)
        {
            if (step.sqrMagnitude < 1e-8f) return step;

            Vector3 position = transform.position;
            if (!TryGroundY(position, out float current))
                current = position.y;

            if (!IsBlocked(position + step, current)) return step;

            var alongX = new Vector3(step.x, 0f, 0f);
            if (!IsBlocked(position + alongX, current)) return alongX;

            var alongZ = new Vector3(0f, 0f, step.z);
            if (!IsBlocked(position + alongZ, current)) return alongZ;

            _velocity = Vector3.zero;
            _speed = 0f;
            return Vector3.zero;
        }

        // Only walking further down into the water is blocked; walking up and out is always allowed,
        // otherwise a character standing on the shore could not move in any direction.
        private bool IsBlocked(Vector3 target, float currentGroundY)
        {
            if (!TryGroundY(target, out float targetY)) return false;
            return targetY < _minGroundY && targetY <= currentGroundY;
        }

        private bool TryGroundY(Vector3 position, out float groundY)
        {
            Vector3 origin = position + Vector3.up * 30f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, 80f, _groundMask, QueryTriggerInteraction.Ignore);

            bool any = false;
            float lowest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (GroundHits[i].collider == _controller) continue;
                any = true;
                lowest = Mathf.Min(lowest, GroundHits[i].point.y);
            }

            groundY = lowest;
            return any;
        }
    }
}
