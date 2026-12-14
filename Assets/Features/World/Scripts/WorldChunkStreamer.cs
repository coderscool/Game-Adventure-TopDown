using System.Collections.Generic;
using Game.Features.Character.Systems;
using UnityEngine;

namespace Game.Features.World
{
    /// <summary>
    /// Bật/tắt các object tĩnh (cây, nhà, props...) theo vùng quanh người chơi.
    /// Mỗi child trực tiếp của các "Group Roots" được xếp vào một chunk theo vị trí lúc Awake.
    /// Chunk ở xa người chơi bị SetActive(false) nên không tốn render, sorting hay physics.
    /// Không đổi hierarchy, không đụng tới Tilemap.
    /// </summary>
    public class WorldChunkStreamer : MonoBehaviour
    {
        [Tooltip("Các Transform cha. Mỗi child trực tiếp của chúng là một đơn vị được stream (vd Trees_Large, Village_Houses).")]
        [SerializeField] private List<Transform> _groupRoots = new List<Transform>();

        [Tooltip("Cạnh một chunk (đơn vị thế giới). Nên lớn hơn chiều rộng màn hình.")]
        [SerializeField] private float _chunkSize = 32f;

        [Tooltip("Chunk cách chunk người chơi <= số này sẽ được bật.")]
        [SerializeField] private int _activateRadius = 1;

        [Tooltip("Chunk cách chunk người chơi > số này sẽ bị tắt. Phải >= Activate Radius.")]
        [SerializeField] private int _keepRadius = 2;

        [Tooltip("Số object tối đa được bật/tắt mỗi frame để tránh giật khi băng qua ranh giới chunk.")]
        [SerializeField] private int _maxTogglesPerFrame = 200;

        [SerializeField] private bool _drawGizmos = true;

        private readonly Dictionary<Vector2Int, Chunk> _chunks = new Dictionary<Vector2Int, Chunk>();
        private readonly Queue<(GameObject target, bool active)> _pending = new Queue<(GameObject, bool)>();
        private Transform _target;
        private Vector2Int _lastCenter;
        private bool _hasCenter;

        private sealed class Chunk
        {
            public readonly List<GameObject> Objects = new List<GameObject>();
            public bool Active = true;
        }

        private void Awake()
        {
            BuildChunks();
        }

        private void OnEnable()
        {
            Player.Warped += OnPlayerWarped;
        }

        private void OnDisable()
        {
            Player.Warped -= OnPlayerWarped;
        }

        private void Start()
        {
            TryAcquireTarget();
        }

        private void Update()
        {
            if (_target == null)
            {
                TryAcquireTarget();
                if (_target == null) return;
            }

            Vector2Int center = ToChunk(_target.position);
            if (!_hasCenter || center != _lastCenter)
            {
                _lastCenter = center;
                _hasCenter = true;
                Refresh(center);
            }

            FlushPending(_maxTogglesPerFrame);
        }

        private void BuildChunks()
        {
            _chunks.Clear();
            _chunkSize = Mathf.Max(1f, _chunkSize);

            foreach (Transform root in _groupRoots)
            {
                if (root == null) continue;
                foreach (Transform child in root)
                {
                    Vector2Int key = ToChunk(child.position);
                    if (!_chunks.TryGetValue(key, out Chunk chunk))
                    {
                        chunk = new Chunk();
                        _chunks.Add(key, chunk);
                    }
                    chunk.Objects.Add(child.gameObject);
                }
            }
        }

        private void TryAcquireTarget()
        {
            Player player = Player.Instance;
            if (player == null) return;

            _target = player.transform;
            SnapToTarget();
        }

        private void OnPlayerWarped()
        {
            if (_target == null) return;
            SnapToTarget();
        }

        private void SnapToTarget()
        {
            Vector2Int center = ToChunk(_target.position);
            Refresh(center);
            FlushPending(int.MaxValue);
            _lastCenter = center;
            _hasCenter = true;
        }

        private void Refresh(Vector2Int center)
        {
            int keep = Mathf.Max(_keepRadius, _activateRadius);
            foreach (KeyValuePair<Vector2Int, Chunk> pair in _chunks)
            {
                int dist = Mathf.Max(Mathf.Abs(pair.Key.x - center.x), Mathf.Abs(pair.Key.y - center.y));
                Chunk chunk = pair.Value;

                if (dist <= _activateRadius && !chunk.Active)
                {
                    chunk.Active = true;
                    Enqueue(chunk, true);
                }
                else if (dist > keep && chunk.Active)
                {
                    chunk.Active = false;
                    Enqueue(chunk, false);
                }
            }
        }

        private void Enqueue(Chunk chunk, bool active)
        {
            foreach (GameObject go in chunk.Objects)
                _pending.Enqueue((go, active));
        }

        private void FlushPending(int budget)
        {
            while (budget > 0 && _pending.Count > 0)
            {
                (GameObject target, bool active) item = _pending.Dequeue();
                if (item.target != null && item.target.activeSelf != item.active)
                    item.target.SetActive(item.active);
                budget--;
            }
        }

        private Vector2Int ToChunk(Vector3 worldPos)
        {
            return new Vector2Int(
                Mathf.FloorToInt(worldPos.x / _chunkSize),
                Mathf.FloorToInt(worldPos.y / _chunkSize));
        }

        private void OnDrawGizmosSelected()
        {
            if (!_drawGizmos) return;
            Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.35f);
            foreach (KeyValuePair<Vector2Int, Chunk> pair in _chunks)
            {
                Vector3 c = new Vector3((pair.Key.x + 0.5f) * _chunkSize, (pair.Key.y + 0.5f) * _chunkSize, 0f);
                Gizmos.DrawWireCube(c, new Vector3(_chunkSize, _chunkSize, 0f));
            }
        }
    }
}
