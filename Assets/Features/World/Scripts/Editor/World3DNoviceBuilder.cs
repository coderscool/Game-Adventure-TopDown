using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Features.World.EditorTools
{
    /// <summary>
    /// Dựng NoviceMap bản 3D (Assets/Scenes/NoviceMap_3D.unity) từ lưới tile của NoviceMap 2D
    /// (đã xuất ra Data/NoviceMap_3D.json). Dùng chung code địa hình/cây/đá/decor với Island Map 1.
    /// Shop, NPC trưởng làng và các SpawnPoint được COPY script từ scene 2D (giữ nguyên ShopData, quest, spawn id).
    /// Chỉ tạo asset/scene mới, không sửa NoviceMap.unity.
    /// </summary>
    public static partial class World3DIslandBuilder
    {
        private const string NoviceDataPath = "Assets/Features/World/Data/NoviceMap_3D.json";
        private const string NoviceSource2D = "Assets/Scenes/NoviceMap.unity";
        private const string NoviceScenePath = "Assets/Scenes/NoviceMap_3D.unity";
        private const string VisualPrefabPath = "Assets/Features/Character/Resources/Player3DVisual.prefab";

        // Vị trí (x, z) lấy từ các object trong scene 2D (2D x -> 3D x, 2D y -> 3D z).
        private static readonly Vector2 NvStart = new Vector2(-6.76f, 1.84f);
        private static readonly Vector2 NvShop = new Vector2(-7.69f, 4.26f);
        private static readonly Vector2 NvElder = new Vector2(-3.36f, 7.9f);
        private static readonly Vector2 NvTemple = new Vector2(1.59f, 4.98f);
        private static readonly Vector2 NvShip = new Vector2(5.96f, -2.92f);
        private static readonly Vector2 NvShipLanding = new Vector2(4.6f, 1.6f);

        private static readonly string[] SkipScripts = { "YSort", "SpriteFlasher", "Boat" };

        [MenuItem("Tools/World/Build 3D Novice Map")]
        public static void BuildNovice()
        {
            if (GraphicsSettings.currentRenderPipeline == null)
            {
                EditorUtility.DisplayDialog("World 3D", "Project chưa dùng URP. Gán URP Asset trong Project Settings > Graphics rồi chạy lại.", "OK");
                return;
            }

            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(NoviceDataPath);
            if (json == null)
            {
                Debug.LogError("[World3D] Không tìm thấy " + NoviceDataPath);
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            IslandData data = JsonUtility.FromJson<IslandData>(json.text);
            EnsureFolder(OutDir);
            MeasCache.Clear();

            Material terrainMat = GetOrCreateMaterial("Terrain3D", "World/VertexColorLit");
            Material waterMat = GetOrCreateMaterial("Water3D", "World/Water");

            float[] heights = BuildHeights(data, out int vw, out int vh);
            Mesh mesh = BuildTerrainMesh(data, heights, vw, vh);
            mesh.name = "NoviceTerrain3D";
            string meshPath = OutDir + "/NoviceTerrain3D.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLightAndCamera(false);

            var root = new GameObject("World3D");
            AddWorld3DMarker(root);

            var terrain = new GameObject("Terrain");
            terrain.transform.SetParent(root.transform, false);
            terrain.AddComponent<MeshFilter>().sharedMesh = mesh;
            terrain.AddComponent<MeshRenderer>().sharedMaterial = terrainMat;
            terrain.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(terrain, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);

            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Water";
            water.transform.SetParent(root.transform, false);
            water.transform.position = new Vector3(data.x0 + data.w * 0.5f, WaterLevel, data.y0 + data.h * 0.5f);
            water.transform.localScale = new Vector3(120f, 1f, 120f);
            water.GetComponent<MeshRenderer>().sharedMaterial = waterMat;
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            UnityEngine.Object.DestroyImmediate(water.GetComponent<MeshCollider>());

            var exclusion = new List<Rect>
            {
                Around(NvStart, 3.2f),
                Around(NvShop, 3.4f),
                Around(NvElder, 2.8f),
                Around(NvTemple, 6.5f),
                Around(NvShipLanding, 2.5f),
            };

            PlaceTrees(data, heights, vw, exclusion, root.transform);
            PlaceRocks(data, heights, vw, exclusion, root.transform);
            PlaceDecor(data, heights, vw, exclusion, root.transform);

            var landmarks = new GameObject("Landmarks");
            landmarks.transform.SetParent(root.transform, false);

            GameObject startGo = AddSpawnPoint(landmarks.transform, "PlayerStart", Ground3D(heights, vw, data, NvStart, 0.3f));
            GameObject landingGo = AddSpawnPoint(landmarks.transform, "Map2", Ground3D(heights, vw, data, NvShipLanding, 0.3f));
            startGo.name = "PlayerStart";
            landingGo.name = "ShipLanding_Map2";

            GameObject shopGo = BuildShop(landmarks.transform, heights, vw, data);
            GameObject elderGo = BuildElder(landmarks.transform, heights, vw, data);
            BuildTemple(landmarks.transform, Ground3D(heights, vw, data, NvTemple, 0f));
            BuildShip(landmarks.transform);

            CopyFromScene2D(startGo, shopGo, elderGo, landingGo);

            EditorSceneManager.SaveScene(scene, NoviceScenePath);
            AddToBuildSettings(NoviceScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[World3D] Đã dựng xong " + NoviceScenePath + " và thêm vào Build Settings.");
        }

        // ---------- Marker, spawn ----------

        // Game.World.Editor không tham chiếu assembly runtime, nên tìm component theo tên kiểu.
        private static void AddWorld3DMarker(GameObject root)
        {
            Type type = Type.GetType("Game.Features.Character.Systems.World3DScene, Game.Character");
            if (type == null)
            {
                Debug.LogError("[World3D] Không tìm thấy kiểu World3DScene (Game.Character). Map sẽ không chuyển nhân vật sang 3D.");
                return;
            }
            root.AddComponent(type);
        }

        private static GameObject AddSpawnPoint(Transform parent, string spawnId, Vector3 position)
        {
            var go = new GameObject("SpawnPoint_" + spawnId);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            Type type = Type.GetType("Game.Features.World.SpawnPoint, Game.World");
            if (type == null)
            {
                Debug.LogError("[World3D] Không tìm thấy kiểu SpawnPoint (Game.World).");
                return go;
            }

            Component spawn = go.AddComponent(type);
            var so = new SerializedObject(spawn);
            SerializedProperty prop = so.FindProperty("_spawnId");
            if (prop != null)
            {
                prop.stringValue = spawnId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return go;
        }

        private static Vector3 Ground3D(float[] heights, int vw, IslandData d, Vector2 xz, float lift)
        {
            return new Vector3(xz.x, SampleHeight(heights, vw, d, xz.x, xz.y) + lift, xz.y);
        }

        private static Rect Around(Vector2 c, float r)
        {
            return new Rect(c.x - r, c.y - r, r * 2f, r * 2f);
        }

        private static void AddInteractionTrigger(GameObject go, float radius)
        {
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = radius;
            col.center = new Vector3(0f, 1f, 0f);
        }

        // ---------- Shop, NPC ----------

        private static GameObject BuildShop(Transform parent, float[] heights, int vw, IslandData d)
        {
            Vector2 toStart = NvStart - NvShop;
            float yaw = Mathf.Atan2(toStart.x, toStart.y) * Mathf.Rad2Deg;
            GameObject stall = PlaceProp(Structures + "MarketStall_A.prefab", parent, NvShop.x, NvShop.y, 0f, yaw, heights, vw, d, "Shop_Stall");

            var go = new GameObject("Shop");
            go.transform.SetParent(parent, false);
            go.transform.position = Ground3D(heights, vw, d, NvShop, 0f);
            AddInteractionTrigger(go, 2.6f);
            return go;
        }

        private static GameObject BuildElder(Transform parent, float[] heights, int vw, IslandData d)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefabPath);
            GameObject npc;
            if (prefab != null)
            {
                // Bản sao thường (không link prefab) của model nhân vật: bỏ camera và mọi script để chỉ còn tạo dáng đứng.
                npc = UnityEngine.Object.Instantiate(prefab);
                foreach (Camera c in npc.GetComponentsInChildren<Camera>(true))
                    UnityEngine.Object.DestroyImmediate(c.gameObject);
                foreach (MonoBehaviour mb in npc.GetComponentsInChildren<MonoBehaviour>(true))
                    UnityEngine.Object.DestroyImmediate(mb);
            }
            else
            {
                Debug.LogWarning("[World3D] Chưa có Player3DVisual.prefab. Chạy Tools > Character > Build Player 3D trước; NPC tạm dùng viên nang.");
                npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                UnityEngine.Object.DestroyImmediate(npc.GetComponent<Collider>());
            }

            npc.name = "Npc_elder";
            npc.transform.SetParent(parent, false);
            npc.transform.position = Ground3D(heights, vw, d, NvElder, 0f);
            Vector2 toStart = NvStart - NvElder;
            npc.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(toStart.x, toStart.y) * Mathf.Rad2Deg, 0f);
            AddInteractionTrigger(npc, 2.2f);
            return npc;
        }

        // ---------- Đền, tàu (khối tạm bằng primitive, thay bằng model thật sau) ----------

        private static Material LitColor(string name, Color color)
        {
            Material m = GetOrCreateMaterial(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject Block(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void BuildTemple(Transform parent, Vector3 basePos)
        {
            Material stone = LitColor("Novice_TempleStone", new Color(0.36f, 0.42f, 0.35f));
            Material moss = LitColor("Novice_TempleMoss", new Color(0.24f, 0.40f, 0.22f));

            var temple = new GameObject("Temple");
            temple.transform.SetParent(parent, false);
            temple.transform.position = basePos;

            // Ba tầng bậc thang + tháp trên đỉnh; mặt trước quay về phía -Z (phía điểm xuất phát).
            Block(temple.transform, "Tier1", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), new Vector3(7f, 0.9f, 6.2f), stone);
            Block(temple.transform, "Tier2", PrimitiveType.Cube, new Vector3(0f, 1.35f, 0.3f), new Vector3(5.4f, 0.9f, 4.8f), stone);
            Block(temple.transform, "Tier3", PrimitiveType.Cube, new Vector3(0f, 2.3f, 0.6f), new Vector3(3.8f, 1.0f, 3.2f), stone);
            Block(temple.transform, "Tower", PrimitiveType.Cube, new Vector3(0f, 3.55f, 0.8f), new Vector3(1.8f, 1.5f, 1.8f), moss);
            Block(temple.transform, "Moss", PrimitiveType.Cube, new Vector3(-2.2f, 0.95f, -1.0f), new Vector3(2.2f, 0.12f, 2.0f), moss, false);

            for (int i = 0; i < 5; i++)
            {
                float h = 0.18f * (i + 1);
                Block(temple.transform, "Step" + i, PrimitiveType.Cube,
                    new Vector3(0f, h * 0.5f, -3.1f - (4 - i) * 0.35f), new Vector3(2.4f, h, 0.35f), stone);
            }

            foreach (float x in new[] { -3.0f, 3.0f })
                Block(temple.transform, "Pillar", PrimitiveType.Cylinder, new Vector3(x, 1.1f, -3.4f), new Vector3(0.7f, 1.1f, 0.7f), stone);
        }

        private static void BuildShip(Transform parent)
        {
            Material wood = LitColor("Novice_ShipWood", new Color(0.36f, 0.22f, 0.13f));
            Material sail = LitColor("Novice_ShipSail", new Color(0.88f, 0.84f, 0.72f));

            var ship = new GameObject("Ship");
            ship.transform.SetParent(parent, false);
            ship.transform.position = new Vector3(NvShip.x, WaterLevel + 0.15f, NvShip.y);

            Block(ship.transform, "Hull", PrimitiveType.Cube, new Vector3(0f, 0.2f, 0f), new Vector3(1.8f, 0.8f, 4.6f), wood, false);
            Block(ship.transform, "Bow", PrimitiveType.Cube, new Vector3(0f, 0.3f, -2.5f), new Vector3(1.0f, 0.6f, 0.9f), wood, false);
            Block(ship.transform, "Cabin", PrimitiveType.Cube, new Vector3(0f, 0.95f, 1.2f), new Vector3(1.4f, 0.8f, 1.4f), wood, false);
            Block(ship.transform, "Mast", PrimitiveType.Cylinder, new Vector3(0f, 2.2f, -0.2f), new Vector3(0.12f, 1.9f, 0.12f), wood, false);
            Block(ship.transform, "Sail", PrimitiveType.Cube, new Vector3(0f, 2.3f, -0.2f), new Vector3(1.5f, 1.5f, 0.05f), sail, false);
        }

        // ---------- Copy script từ scene 2D ----------

        private static void CopyFromScene2D(GameObject start, GameObject shop, GameObject elder, GameObject landing)
        {
            var source = EditorSceneManager.OpenScene(NoviceSource2D, OpenSceneMode.Additive);
            try
            {
                int copied = 0;
                copied += CopyScripts(FindInScene(source, "PlayerStart"), start);
                copied += CopyScripts(FindInScene(source, "Shop"), shop);
                copied += CopyScripts(FindInScene(source, "Npc_elder"), elder);

                GameObject ship = FindInScene(source, "ship_0");
                Transform spawn = ship != null ? ship.transform.Find("Spawn") : null;
                copied += CopyScripts(spawn != null ? spawn.gameObject : null, landing);

                Debug.Log("[World3D] Đã copy " + copied + " script từ NoviceMap 2D (PlayerStart, Shop, Npc_elder, Spawn của tàu).");
            }
            finally
            {
                EditorSceneManager.CloseScene(source, true);
            }
        }

        private static GameObject FindInScene(UnityEngine.SceneManagement.Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.Trim() == name) return root;
            }
            Debug.LogWarning("[World3D] Không thấy '" + name + "' trong NoviceMap 2D.");
            return null;
        }

        private static int CopyScripts(GameObject from, GameObject to)
        {
            if (from == null || to == null) return 0;

            // SpawnPoint dựng sẵn ở bước trên sẽ bị thay bằng bản copy (cùng spawn id) để không bị trùng.
            int copied = 0;
            foreach (MonoBehaviour mb in from.GetComponents<MonoBehaviour>())
            {
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (Array.IndexOf(SkipScripts, typeName) >= 0) continue;

                if (typeName == "SpawnPoint")
                {
                    foreach (MonoBehaviour existing in to.GetComponents<MonoBehaviour>())
                        if (existing != null && existing.GetType().Name == "SpawnPoint")
                            UnityEngine.Object.DestroyImmediate(existing);
                }

                if (!ComponentUtility.CopyComponent(mb)) continue;
                if (ComponentUtility.PasteComponentAsNew(to)) copied++;
            }
            return copied;
        }

        private static void AddToBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in list)
            {
                if (s.path == scenePath)
                {
                    if (!s.enabled) s.enabled = true;
                    EditorBuildSettings.scenes = list.ToArray();
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ---------- Cây / đá chặt được ----------

        private const string TreeLootPath = "Assets/Features/Loot/Tables/Loot_Tree.asset";
        private const string RockLootPath = "Assets/Features/Loot/Tables/Loot_Rock.asset";

        /// <summary>
        /// Gắn collider + Destructible3D (qua reflection vì asmdef Editor này không tham chiếu Game.Combat)
        /// để cây bị rìu chặt, đá bị cuốc đập. Số liệu chỉnh sau trong Inspector của từng object.
        /// </summary>
        private static void MakeBreakable(GameObject inst, bool tree)
        {
            Type type = Type.GetType("Game.Features.Combat.Systems.Destructible3D, Game.Combat");
            if (type == null) return;

            if (inst.GetComponentInChildren<Collider>() == null)
            {
                if (tree)
                {
                    var capsule = inst.AddComponent<CapsuleCollider>();
                    capsule.radius = 0.3f;
                    capsule.height = 2.6f;
                    capsule.center = new Vector3(0f, 1.3f, 0f);
                }
                else
                {
                    var sphere = inst.AddComponent<SphereCollider>();
                    sphere.radius = 0.7f;
                    sphere.center = new Vector3(0f, 0.5f, 0f);
                }
            }

            Component d = inst.AddComponent(type);
            var so = new SerializedObject(d);
            so.FindProperty("_maxHealth").floatValue = tree ? 30f : 40f;
            so.FindProperty("_tool._type").enumValueIndex = tree ? 1 : 2;   // 1 = Axe, 2 = Pickaxe
            so.FindProperty("_tool._minTier").intValue = 0;
            so.FindProperty("_lootTable").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(tree ? TreeLootPath : RockLootPath);
            so.FindProperty("_style").enumValueIndex = tree ? 0 : 1;        // 0 = Fall, 1 = Pop
            so.FindProperty("_respawnSeconds").floatValue = 60f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
