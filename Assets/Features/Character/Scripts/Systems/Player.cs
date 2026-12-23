using System;
using UnityEngine;
using UnityEngine.Serialization;
using Game.Features.Character.Model;

namespace Game.Features.Character.Systems
{
    public class Player : MonoBehaviour, IPlayerState
    {
        public static Player Instance { get; private set; }

        /// <summary>Raised by SavePlayer(); whoever owns persistence (GameManager) handles it.</summary>
        public static event Action SaveRequested;

        /// <summary>Raised after the player is moved instantly (teleport / spawn), so the camera can cut.</summary>
        public static event Action Warped;

        [FormerlySerializedAs("gold")] [SerializeField] private int _gold = 100;
        [FormerlySerializedAs("exp")] [FormerlySerializedAs("_exp")] [SerializeField] private int _unlockPoints;
        [FormerlySerializedAs("exps")] [FormerlySerializedAs("_exps")] [SerializeField] private int _upgradePoints;

        [FormerlySerializedAs("maxHp")] [SerializeField] private float _maxHp = 100f;
        [FormerlySerializedAs("hp")] [SerializeField] private float _hp = 100f;
        [FormerlySerializedAs("maxEnergy")] [SerializeField] private float _maxEnergy = 100f;
        [FormerlySerializedAs("energy")] [SerializeField] private float _energy = 100f;
        [FormerlySerializedAs("maxSpirit")] [SerializeField] private float _maxSpirit = 100f;
        [FormerlySerializedAs("spirit")] [SerializeField] private float _spirit = 100f;

        [FormerlySerializedAs("currentMapId")]
        [SerializeField] private string _currentMapId = "NoviceMap";

        [Header("Level")]
        [SerializeField] private int _level = 1;
        [SerializeField] private int _experience;
        [SerializeField] private int _maxLevel = 50;
        [Tooltip("Experience needed to go from level 1 to level 2.")]
        [SerializeField] private int _expToLevelTwo = 100;
        [Tooltip("Each following level needs this much more experience.")]
        [SerializeField] private int _expGrowthPerLevel = 50;
        [Tooltip("Upgrade points given for every level gained.")]
        [SerializeField] private int _upgradePointsPerLevel = 2;
        [Tooltip("Health, energy and spirit are refilled when levelling up.")]
        [SerializeField] private bool _refillOnLevelUp = true;

        [Header("Stat upgrades (gained per upgrade point)")]
        [SerializeField] private float _hpPerPoint = 10f;
        [SerializeField] private float _energyPerPoint = 10f;
        [SerializeField] private float _spiritPerPoint = 10f;

        [Header("Regeneration (per second)")]
        [SerializeField] private float _energyRegenPerSecond = 5f;
        [SerializeField] private float _spiritRegenPerSecond = 1f;

        /// <summary>Raised whenever gold, exp or any stat changes (HUD listens to this).</summary>
        public event Action StatsChanged;

        /// <summary>Raised after each level gained. Argument: the new level.</summary>
        public event Action<int> LeveledUp;

        /// <summary>Raised once when Hp reaches 0.</summary>
        public event Action Died;

        public int Gold { get => _gold; set { _gold = Mathf.Max(0, value); StatsChanged?.Invoke(); } }
        public int Level { get => _level; set { _level = Mathf.Clamp(value, 1, Mathf.Max(1, _maxLevel)); StatsChanged?.Invoke(); } }

        /// <summary>Experience gathered towards the next level (resets on every level up).</summary>
        public int Exp { get => _experience; set { _experience = Mathf.Max(0, value); StatsChanged?.Invoke(); } }

        public int MaxLevel => _maxLevel;

        /// <summary>Experience needed to leave the current level. 0 at the maximum level.</summary>
        public int ExpToNextLevel => _level >= _maxLevel ? 0 : _expToLevelTwo + (_level - 1) * _expGrowthPerLevel;

        /// <summary>Points spent to unlock skills and to upgrade them.</summary>
        public int UnlockPoints { get => _unlockPoints; set { _unlockPoints = Mathf.Max(0, value); StatsChanged?.Invoke(); } }

        /// <summary>Points spent to raise maximum health, energy and spirit.</summary>
        public int UpgradePoints { get => _upgradePoints; set { _upgradePoints = Mathf.Max(0, value); StatsChanged?.Invoke(); } }

        public float MaxHp
        {
            get => _maxHp;
            set { _maxHp = Mathf.Max(1f, value); _hp = Mathf.Min(_hp, _maxHp); StatsChanged?.Invoke(); }
        }

        public float Hp
        {
            get => _hp;
            set
            {
                bool wasAlive = _hp > 0f;
                _hp = Mathf.Clamp(value, 0f, _maxHp);
                StatsChanged?.Invoke();
                if (wasAlive && _hp <= 0f) Died?.Invoke();
            }
        }

        public float MaxEnergy
        {
            get => _maxEnergy;
            set { _maxEnergy = Mathf.Max(1f, value); _energy = Mathf.Min(_energy, _maxEnergy); StatsChanged?.Invoke(); }
        }

        public float Energy
        {
            get => _energy;
            set { _energy = Mathf.Clamp(value, 0f, _maxEnergy); StatsChanged?.Invoke(); }
        }

        public float MaxSpirit
        {
            get => _maxSpirit;
            set { _maxSpirit = Mathf.Max(1f, value); _spirit = Mathf.Min(_spirit, _maxSpirit); StatsChanged?.Invoke(); }
        }

        public float Spirit
        {
            get => _spirit;
            set { _spirit = Mathf.Clamp(value, 0f, _maxSpirit); StatsChanged?.Invoke(); }
        }

        /// <summary>Adds experience and levels up as many times as it pays for. Each level gives upgrade points.</summary>
        public void AddExp(int amount)
        {
            if (amount <= 0 || _level >= _maxLevel)
                return;

            _experience += amount;

            while (_level < _maxLevel && _experience >= ExpToNextLevel)
            {
                _experience -= ExpToNextLevel;
                _level++;
                _upgradePoints += _upgradePointsPerLevel;

                if (_refillOnLevelUp)
                {
                    _hp = _maxHp;
                    _energy = _maxEnergy;
                    _spirit = _maxSpirit;
                }

                LeveledUp?.Invoke(_level);
            }

            if (_level >= _maxLevel)
                _experience = 0;

            StatsChanged?.Invoke();
        }

        /// <summary>Spends one upgrade point to raise a maximum stat. Returns false when there are no points.</summary>
        public bool TryUpgradeStat(PlayerStat stat)
        {
            if (_upgradePoints < 1)
                return false;

            _upgradePoints--;

            switch (stat)
            {
                case PlayerStat.Hp:
                    _maxHp += _hpPerPoint;
                    _hp = Mathf.Min(_maxHp, _hp + _hpPerPoint);
                    break;
                case PlayerStat.Energy:
                    _maxEnergy += _energyPerPoint;
                    _energy = Mathf.Min(_maxEnergy, _energy + _energyPerPoint);
                    break;
                case PlayerStat.Spirit:
                    _maxSpirit += _spiritPerPoint;
                    _spirit = Mathf.Min(_maxSpirit, _spirit + _spiritPerPoint);
                    break;
            }

            StatsChanged?.Invoke();
            return true;
        }

        /// <summary>How much one upgrade point adds to a stat (for button labels).</summary>
        public float GainPerPoint(PlayerStat stat)
        {
            switch (stat)
            {
                case PlayerStat.Hp: return _hpPerPoint;
                case PlayerStat.Energy: return _energyPerPoint;
                default: return _spiritPerPoint;
            }
        }

        public void TakeDamage(float amount) { if (amount > 0f) Hp -= amount; }
        public void Heal(float amount) { if (amount > 0f) Hp += amount; }

        /// <summary>Returns false (and spends nothing) when there is not enough energy.</summary>
        public bool TrySpendEnergy(float amount)
        {
            if (amount < 0f || _energy < amount) return false;
            Energy -= amount;
            return true;
        }

        /// <summary>Returns false (and spends nothing) when there is not enough spirit.</summary>
        public bool TrySpendSpirit(float amount)
        {
            if (amount < 0f || _spirit < amount) return false;
            Spirit -= amount;
            return true;
        }

        public string CurrentMapId { get => _currentMapId; set => _currentMapId = value; }

        /// <summary>Runtime-only state (restored from save), not serialized in the scene.</summary>
        public bool IsOnBoat { get; set; }

        public Vector3 Position
        {
            get => transform.position;
            set => MoveTransform(value);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (_hp <= 0f)
                return;

            bool changed = false;

            if (_energy < _maxEnergy && _energyRegenPerSecond > 0f)
            {
                _energy = Mathf.Min(_maxEnergy, _energy + _energyRegenPerSecond * Time.deltaTime);
                changed = true;
            }

            if (_spirit < _maxSpirit && _spiritRegenPerSecond > 0f)
            {
                _spirit = Mathf.Min(_maxSpirit, _spirit + _spiritRegenPerSecond * Time.deltaTime);
                changed = true;
            }

            if (changed)
                StatsChanged?.Invoke();
        }

        /// <summary>Moves the player instantly and notifies listeners (e.g. the camera).</summary>
        public void WarpTo(Vector3 position)
        {
            MoveTransform(position);
            Warped?.Invoke();
        }

        // In 3D mode the character is a separate body with a CharacterController (which ignores plain
        // transform.position changes), so switch it off for the move and move this object too.
        private void MoveTransform(Vector3 position)
        {
            Transform body = Player3DMode.Body;
            if (body != null)
            {
                CharacterController controller = body.GetComponent<CharacterController>();
                bool wasEnabled = controller != null && controller.enabled;
                if (wasEnabled) controller.enabled = false;

                body.position = position;

                if (wasEnabled) controller.enabled = true;
            }

            transform.position = position;
            Physics2D.SyncTransforms();
            Physics.SyncTransforms();
        }

        // Bound to a UnityEvent in the GameStart scene - keep the name.
        public void SavePlayer()
        {
            if (SaveRequested == null)
            {
                Debug.LogWarning("Save did not complete: no save handler.");
                return;
            }

            SaveRequested.Invoke();
        }
    }
}
