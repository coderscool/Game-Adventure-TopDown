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
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");

        /// <summary>Set by windows (shop, ...) that need the mouse: stops walking, attacking and camera orbit.</summary>
        public static bool InputBlocked { get; set; }

        // Anything higher than this above the feet (tree crown, bridge overhead) is not ground to stand on.
        private const float StepReach = 0.6f;
        private const float LedgeProbe = 0.5f;

        private static readonly float[] SlideAngles = { 35f, -35f, 65f, -65f };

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


        [SerializeField] private Animator _animator;
        [SerializeField] private Camera _camera;

        private Transform _follower;
        private CharacterController _controller;
        private Vector3 _velocity;
        private float _speed;
        private float _verticalSpeed;
        private float _lockedUntil;

        /// <summary>Largest drop the character walks down, measured half a metre ahead. 0 = no limit. Set per map by World3DScene.</summary>
        public float MaxLedgeDrop { get; set; }

        public bool IsGrounded => _controller != null && _controller.isGrounded;

        /// <summary>True while a window is open or a swing / hit animation has locked the controls.</summary>
        public bool IsLocked => InputBlocked || Time.time < _lockedUntil;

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

        /// <summary>Gives the controller the camera and the model animator (set by Player3DMode right after adding it).</summary>
        public void Setup(Camera cam, Animator animator, Transform follower)
        {
            _camera = cam;
            _animator = animator;
            _follower = follower;
        }

        // The game's Player object (stats, save) stays glued to the 3D body.
        private void LateUpdate()
        {
            if (_follower != null)
                _follower.position = transform.position;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
        }

        private void Update()
        {
            if (_camera == null)
                _camera = Camera.main;

            float dt = Time.deltaTime;
            bool locked = InputBlocked || Time.time < _lockedUntil;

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
            if (alongX.sqrMagnitude > 1e-8f && !IsBlocked(position + alongX, current)) return alongX;

            var alongZ = new Vector3(0f, 0f, step.z);
            if (alongZ.sqrMagnitude > 1e-8f && !IsBlocked(position + alongZ, current)) return alongZ;

            // Edges that do not run along X or Z (a diagonal bridge): slide along them instead of stopping dead.
            foreach (float angle in SlideAngles)
            {
                Vector3 turned = Quaternion.Euler(0f, angle, 0f) * step * Mathf.Cos(angle * Mathf.Deg2Rad);
                if (!IsBlocked(position + turned, current)) return turned;
            }

            _velocity = Vector3.zero;
            _speed = 0f;
            return Vector3.zero;
        }

        // Only walking further down into the water is blocked; walking up and out is always allowed,
        // otherwise a character standing on the shore could not move in any direction.
        private bool IsBlocked(Vector3 target, float currentGroundY)
        {
            if (IsLedge(target, currentGroundY)) return true;
            if (!TryGroundY(target, out float targetY)) return false;
            return targetY < _minGroundY && targetY <= currentGroundY;
        }

        private bool IsLedge(Vector3 target, float currentGroundY)
        {
            // In the air (just spawned, falling) there is no edge to protect.
            if (MaxLedgeDrop <= 0f || !_controller.isGrounded) return false;

            Vector3 move = target - transform.position;
            move.y = 0f;
            if (move.sqrMagnitude < 1e-8f) return false;

            Vector3 ahead = transform.position + move.normalized * Mathf.Max(LedgeProbe, move.magnitude);
            return !TryGroundY(ahead, out float aheadY) || currentGroundY - aheadY > MaxLedgeDrop;
        }

        // The ground is the highest surface the character could stand on at that spot: a bridge deck counts,
        // the valley under it does not, and neither does a crown or roof above the head.
        private bool TryGroundY(Vector3 position, out float groundY)
        {
            Vector3 origin = position + Vector3.up * 30f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, 80f, _groundMask, QueryTriggerInteraction.Ignore);

            bool any = false;
            bool standable = false;
            float lowest = float.MaxValue;
            float highest = float.MinValue;
            float limit = position.y + StepReach;

            for (int i = 0; i < count; i++)
            {
                if (GroundHits[i].collider == _controller) continue;

                float y = GroundHits[i].point.y;
                any = true;
                lowest = Mathf.Min(lowest, y);

                if (y <= limit)
                {
                    standable = true;
                    highest = Mathf.Max(highest, y);
                }
            }

            groundY = standable ? highest : lowest;
            return any;
        }
    }
}
