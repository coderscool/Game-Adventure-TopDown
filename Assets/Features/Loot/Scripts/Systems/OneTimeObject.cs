using System;
using UnityEngine;
using Game.Features.Save;

namespace Game.Features.Loot.Systems
{
    /// <summary>
    /// Add to a chest or a breakable that must stay gone/opened when the player comes back.
    /// Every one needs its own save id (see the setup guide).
    /// </summary>
    public class OneTimeObject : SaveableBehaviour
    {
        [Serializable]
        private class State
        {
            public bool used;
        }

        private ISingleUse _target;
        private bool _used;

        private void Awake()
        {
            _target = GetComponent<ISingleUse>();

            if (_target == null)
                Debug.LogWarning("OneTimeObject needs a Chest or Destructible on the same object.", this);
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            if (_target != null)
                _target.Used += OnUsed;
        }

        private void OnDisable()
        {
            if (_target != null)
                _target.Used -= OnUsed;
        }

        public override string CaptureState()
        {
            return JsonUtility.ToJson(new State { used = _used });
        }

        public override void RestoreState(string json)
        {
            if (string.IsNullOrEmpty(json))
                return;

            State state = JsonUtility.FromJson<State>(json);
            if (state == null || !state.used)
                return;

            _used = true;
            _target?.ApplyUsedState();
        }

        private void OnUsed()
        {
            _used = true;
            RequestSceneSave();
        }
    }
}
