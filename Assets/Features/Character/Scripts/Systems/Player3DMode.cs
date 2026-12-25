using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Features.Character.Systems
{
    /// <summary>
    /// Switches the persistent Player between its 2D body and the 3D character.
    /// A scene that contains a World3DScene marker is a 3D map: the 2D sprite, physics and camera are
    /// switched off and the 3D model, CharacterController and orbit camera are added.
    /// Loading any other scene switches everything back. Stats, gold, inventory and save data
    /// stay on the same Player object the whole time.
    /// </summary>
    public static class Player3DMode
    {
        private const string VisualResource = "Player3DVisual";

        // Behaviours of the 2D rig (matched by type name so this assembly needs no extra references).
        private static readonly string[] Legacy2DBehaviours = { "Movement", "YSort", "PlayerCombat", "SpriteFlasher" };

        private sealed class CameraState
        {
            public Camera Camera;
            public AudioListener Listener;
            public Behaviour Brain;
            public string Tag;
        }

        private static bool _active;
        private static GameObject _body;
        private static GameObject _visual;
        private static Camera _camera3D;
        private static Player3DMovement _movement;
        private static CharacterController _controller;
        private static Vector3 _savedScale;
        private static Quaternion _savedRotation;
        private static bool _savedSimulated;
        private static readonly List<Behaviour> DisabledBehaviours = new List<Behaviour>();
        private static readonly List<Renderer> DisabledRenderers = new List<Renderer>();
        private static readonly List<Collider2D> DisabledColliders = new List<Collider2D>();
        private static readonly List<CameraState> DisabledCameras = new List<CameraState>();

        public static bool IsActive => _active;

        /// <summary>The 3D character object while 3D mode is on (null in 2D scenes).</summary>
        public static Transform Body => _active && _body != null ? _body.transform : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _active = false;
            _body = null;
            _visual = null;
            _camera3D = null;
            _movement = null;
            _controller = null;
            DisabledBehaviours.Clear();
            DisabledRenderers.Clear();
            DisabledColliders.Clear();
            DisabledCameras.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // Covers the case where the first scene was already loaded before the hook ran.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EvaluateFirstScene()
        {
            Evaluate();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Evaluate();
        }

        private static void Evaluate()
        {
            Revert();

            World3DScene marker = Object.FindFirstObjectByType<World3DScene>();
            if (marker != null)
                Apply(marker);
        }

        private static void Apply(World3DScene marker)
        {
            Player player = Player.Instance;
            if (player == null)
                return;

            GameObject visualPrefab = Resources.Load<GameObject>(VisualResource);
            if (visualPrefab == null)
            {
                Debug.LogError("Player3DMode: Resources/" + VisualResource + " not found. Run Tools > Character > Build Player 3D.");
                return;
            }

            GameObject root = player.gameObject;

            _savedScale = root.transform.localScale;
            _savedRotation = root.transform.rotation;
            root.transform.localScale = Vector3.one;
            root.transform.rotation = Quaternion.identity;

            Disable2DBody(root);
            DisableOtherCameras();

            // Unity does not allow a CharacterController on an object that has 2D colliders / a Rigidbody2D,
            // so the 3D body is its own object; the Player follows it (see Player3DMovement) and WarpTo moves both.
            _body = new GameObject("Player3DBody");
            _body.tag = "Player";
            _body.transform.position = root.transform.position;

            _visual = Object.Instantiate(visualPrefab, _body.transform);
            _visual.name = "Player3DVisual";
            _visual.transform.localPosition = Vector3.zero;
            _visual.transform.localRotation = Quaternion.identity;
            _visual.transform.localScale = Vector3.one;

            _camera3D = _visual.GetComponentInChildren<Camera>(true);
            Animator animator = _visual.GetComponentInChildren<Animator>();

            _controller = _body.AddComponent<CharacterController>();
            _controller.height = 1.8f;
            _controller.radius = 0.35f;
            _controller.center = new Vector3(0f, 0.9f, 0f);
            _controller.stepOffset = 0.4f;

            _movement = _body.AddComponent<Player3DMovement>();
            _movement.Setup(_camera3D, animator, root.transform);
            _movement.MaxLedgeDrop = marker.MaxLedgeDrop;

            // Melee lives in Game.Combat, which depends on this assembly, so it is added by name.
            System.Type combat = System.Type.GetType("Game.Features.Combat.Systems.Player3DCombat, Game.Combat");
            if (combat != null)
                _body.AddComponent(combat);
            else
                Debug.LogWarning("Player3DMode: Player3DCombat not found; the 3D character cannot attack.");

            _active = true;
        }

        private static void Revert()
        {
            if (!_active)
                return;

            _active = false;

            if (_camera3D != null) Object.DestroyImmediate(_camera3D.gameObject);   // it detaches itself from the visual
            if (_body != null) Object.DestroyImmediate(_body);                      // takes visual, controller, movement with it
            _body = null;

            _movement = null;
            _controller = null;
            _camera3D = null;
            _visual = null;

            foreach (Behaviour b in DisabledBehaviours) if (b != null) b.enabled = true;
            foreach (Renderer r in DisabledRenderers) if (r != null) r.enabled = true;
            foreach (Collider2D c in DisabledColliders) if (c != null) c.enabled = true;
            DisabledBehaviours.Clear();
            DisabledRenderers.Clear();
            DisabledColliders.Clear();

            Player player = Player.Instance;
            if (player != null)
            {
                Rigidbody2D body = player.GetComponent<Rigidbody2D>();
                if (body != null) body.simulated = _savedSimulated;

                player.transform.localScale = _savedScale;
                player.transform.rotation = _savedRotation;
            }

            foreach (CameraState state in DisabledCameras)
            {
                if (state.Camera != null)
                {
                    state.Camera.enabled = true;
                    state.Camera.tag = state.Tag;
                }
                if (state.Listener != null) state.Listener.enabled = true;
                if (state.Brain != null) state.Brain.enabled = true;
            }
            DisabledCameras.Clear();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static void Disable2DBody(GameObject root)
        {
            foreach (Behaviour b in root.GetComponents<Behaviour>())
            {
                if (b == null || !b.enabled) continue;

                string typeName = b.GetType().Name;
                bool legacy = typeName == "Animator" || System.Array.IndexOf(Legacy2DBehaviours, typeName) >= 0;
                if (!legacy) continue;

                b.enabled = false;
                DisabledBehaviours.Add(b);
            }

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                r.enabled = false;
                DisabledRenderers.Add(r);
            }

            foreach (Collider2D c in root.GetComponentsInChildren<Collider2D>())
            {
                if (c == null || !c.enabled) continue;
                c.enabled = false;
                DisabledColliders.Add(c);
            }

            Rigidbody2D body = root.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                _savedSimulated = body.simulated;
                body.simulated = false;
            }
        }

        // The Bootstrap prefab owns a 2D camera rig (Cinemachine). The 3D camera must be the only one drawing.
        private static void DisableOtherCameras()
        {
            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (cam == null || cam.targetTexture != null || !cam.enabled) continue;

                var state = new CameraState
                {
                    Camera = cam,
                    Listener = cam.GetComponent<AudioListener>(),
                    Tag = cam.tag,
                };

                foreach (Behaviour b in cam.GetComponents<Behaviour>())
                {
                    if (b != null && b.GetType().Name == "CinemachineBrain")
                    {
                        state.Brain = b;
                        break;
                    }
                }

                cam.enabled = false;
                if (cam.CompareTag("MainCamera")) cam.tag = "Untagged";
                if (state.Listener != null) state.Listener.enabled = false;
                if (state.Brain != null) state.Brain.enabled = false;

                DisabledCameras.Add(state);
            }
        }
    }
}
