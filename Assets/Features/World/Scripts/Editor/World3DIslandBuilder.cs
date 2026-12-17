using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Features.World.EditorTools
{
    /// <summary>
    /// Dựng scene 3D thử nghiệm của Island Map 1 từ dữ liệu đã xuất ra Island1_3D.json
    /// (mặt đất, đồi, hồ, biển, cây, đá). Chạy qua menu Tools/World/Build 3D Island Map 1.
    /// Chỉ tạo asset mới (mesh, material, prefab cây, scene IslandMap1_3D), không sửa scene 2D.
    /// </summary>
    public static class World3DIslandBuilder
    {
        private const string DataPath = "Assets/Features/World/Data/Island1_3D.json";
        private const string ModelDir = "Assets/Features/World/Models/Nature/fbx(unity)/";
        private const string TexturePath = ModelDir + "forest_texture.png";
        private const string OutDir = "Assets/Features/World/Generated3D";
        private const string PrefabDir = "Assets/Features/World/Prefabs/Nature3D";
        private const string ScenePath = "Assets/Scenes/IslandMap1_3D.unity";

        private const float WaterLevel = -0.7f;
        private const float SeaDepth = -2.6f;
        private const float LakeDepth = -1.5f;
        private const float TreeScale = 0.7f;

        private static readonly Dictionary<string, string[]> TreeModels = new Dictionary<string, string[]>
        {
            { "Tree_Large", new[] { "Tree_2_A", "Tree_2_B", "Tree_2_C", "Tree_2_D" } },
            { "Tree_Round", new[] { "Tree_1_A", "Tree_1_B", "Tree_1_C", "Tree_3_A", "Tree_3_B", "Tree_3_C" } },
            { "Tree_Pine", new[] { "Tree_4_A", "Tree_4_B", "Tree_4_C" } },
        };

        private static readonly string[] RockModels = { "Rock_1_A", "Rock_1_B", "Rock_1_C", "Rock_1_D", "Rock_1_E", "Rock_1_F" };

        [Serializable]
        public sealed class CellPos
        {
            public int x;
            public int y;
        }

        [Serializable]
        public sealed class TreeEntry
        {
            public string t;
            public float x;
            public float y;
        }

        [Serializable]
        public sealed class IslandData
        {
            public int x0;
            public int y0;
            public int w;
            public int h;
            public string[] ground;
            public string[] level;
            public CellPos[] rocks;
            public TreeEntry[] trees;
        }

        [MenuItem("Tools/World/Build 3D Island Map 1")]
        public static void Build()
        {
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                EditorUtility.DisplayDialog("World 3D", "Project đang dùng SRP (URP/HDRP). Shader trong script này viết cho Built-in nên cần chỉnh lại.", "OK");
                return;
            }

            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            if (json == null)
            {
                Debug.LogError("[World3D] Không tìm thấy " + DataPath);
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            IslandData data = JsonUtility.FromJson<IslandData>(json.text);
            EnsureFolder(OutDir);
            EnsureFolder(PrefabDir);

            Material terrainMat = GetOrCreateMaterial("Terrain3D", "World/VertexColorLit");
            Material waterMat = GetOrCreateMaterial("Water3D", "World/Water");
            Material natureMat = GetOrCreateMaterial("Nature3D", "Standard");
            natureMat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            natureMat.SetFloat("_Glossiness", 0f);
            natureMat.enableInstancing = true;
            EditorUtility.SetDirty(natureMat);

            var wrappers = new Dictionary<string, GameObject>();
            foreach (KeyValuePair<string, string[]> pair in TreeModels)
                foreach (string model in pair.Value)
                    wrappers[model] = MakeWrapper(model, natureMat, true);
            foreach (string model in RockModels)
                wrappers[model] = MakeWrapper(model, natureMat, false);

            float[] heights = BuildHeights(data, out int vw, out int vh);
            Mesh mesh = BuildTerrainMesh(data, heights, vw, vh);
            string meshPath = OutDir + "/IslandTerrain3D.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLightAndCamera(data);

            var root = new GameObject("World3D");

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

            PlaceTrees(data, heights, vw, wrappers, root.transform);
            PlaceRocks(data, heights, vw, wrappers, root.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[World3D] Đã dựng xong " + ScenePath);
        }

        // ---------- Địa hình ----------

        private static float CellHeight(IslandData d, int cx, int cy)
        {
            if (cx < 0 || cy < 0 || cx >= d.w || cy >= d.h) return SeaDepth;
            char g = d.ground[cy][cx];
            if (g == '.') return SeaDepth;
            if (g == 'w') return LakeDepth;
            switch (d.level[cy][cx])
            {
                case '1': return 1.2f;
                case '2': return 2.6f;
                case '3': return 4.6f;
                default: return 0f;
            }
        }

        private static float[] BuildHeights(IslandData d, out int vw, out int vh)
        {
            vw = d.w + 1;
            vh = d.h + 1;
            var raw = new float[vw * vh];
            for (int j = 0; j < vh; j++)
            {
                for (int i = 0; i < vw; i++)
                {
                    float h = (CellHeight(d, i - 1, j - 1) + CellHeight(d, i, j - 1) +
                               CellHeight(d, i - 1, j) + CellHeight(d, i, j)) * 0.25f;
                    if (h > -0.2f)
                        h += (Mathf.PerlinNoise((d.x0 + i) * 0.13f, (d.y0 + j) * 0.13f) - 0.5f) * 0.45f;
                    raw[j * vw + i] = h;
                }
            }

            var smooth = new float[raw.Length];
            for (int j = 0; j < vh; j++)
            {
                for (int i = 0; i < vw; i++)
                {
                    float sum = raw[j * vw + i] * 4f;
                    sum += raw[j * vw + Mathf.Max(i - 1, 0)];
                    sum += raw[j * vw + Mathf.Min(i + 1, vw - 1)];
                    sum += raw[Mathf.Max(j - 1, 0) * vw + i];
                    sum += raw[Mathf.Min(j + 1, vh - 1) * vw + i];
                    smooth[j * vw + i] = sum / 8f;
                }
            }
            return smooth;
        }

        private static Color CellColor(IslandData d, int cx, int cy)
        {
            Color sand = new Color(0.80f, 0.72f, 0.48f);
            if (cx < 0 || cy < 0 || cx >= d.w || cy >= d.h) return sand;

            Color c;
            switch (d.ground[cy][cx])
            {
                case 'd': c = new Color(0.27f, 0.50f, 0.22f); break;
                case 'r': c = new Color(0.60f, 0.45f, 0.29f); break;
                case 's': c = new Color(0.38f, 0.26f, 0.17f); break;
                case 't': c = new Color(0.62f, 0.62f, 0.60f); break;
                case 'w': c = sand; break;
                case '.': c = sand; break;
                default: c = new Color(0.42f, 0.68f, 0.26f); break;
            }

            char lv = d.level[cy][cx];
            if (lv == '2') c = Color.Lerp(c, new Color(0.50f, 0.52f, 0.46f), 0.30f);
            else if (lv == '3') c = Color.Lerp(c, new Color(0.55f, 0.55f, 0.52f), 0.55f);
            return c;
        }

        private static Mesh BuildTerrainMesh(IslandData d, float[] heights, int vw, int vh)
        {
            var verts = new Vector3[vw * vh];
            var colors = new Color[vw * vh];
            var uvs = new Vector2[vw * vh];
            bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;
            Color sand = new Color(0.80f, 0.72f, 0.48f);

            for (int j = 0; j < vh; j++)
            {
                for (int i = 0; i < vw; i++)
                {
                    int idx = j * vw + i;
                    float h = heights[idx];
                    verts[idx] = new Vector3(d.x0 + i, h, d.y0 + j);
                    uvs[idx] = new Vector2(i, j);

                    Color c = (CellColor(d, i - 1, j - 1) + CellColor(d, i, j - 1) +
                               CellColor(d, i - 1, j) + CellColor(d, i, j)) * 0.25f;
                    float under = Mathf.Clamp01((WaterLevel + 0.15f - h) / 0.5f);
                    c = Color.Lerp(c, sand, under);
                    c.a = 1f;
                    colors[idx] = linear ? c.linear : c;
                }
            }

            var tris = new int[d.w * d.h * 6];
            int t = 0;
            for (int j = 0; j < d.h; j++)
            {
                for (int i = 0; i < d.w; i++)
                {
                    int a = j * vw + i;
                    int b = a + 1;
                    int c = a + vw;
                    int e = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = e;
                }
            }

            var mesh = new Mesh { name = "IslandTerrain3D", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float SampleHeight(float[] heights, int vw, IslandData d, float wx, float wz)
        {
            int vh = heights.Length / vw;
            float u = Mathf.Clamp(wx - d.x0, 0f, vw - 1.001f);
            float v = Mathf.Clamp(wz - d.y0, 0f, vh - 1.001f);
            int i = (int)u;
            int j = (int)v;
            float fu = u - i;
            float fv = v - j;
            float h00 = heights[j * vw + i];
            float h10 = heights[j * vw + i + 1];
            float h01 = heights[(j + 1) * vw + i];
            float h11 = heights[(j + 1) * vw + i + 1];
            return Mathf.Lerp(Mathf.Lerp(h00, h10, fu), Mathf.Lerp(h01, h11, fu), fv);
        }

        private static bool IsLand(IslandData d, float wx, float wz)
        {
            int cx = Mathf.FloorToInt(wx) - d.x0;
            int cy = Mathf.FloorToInt(wz) - d.y0;
            if (cx < 0 || cy < 0 || cx >= d.w || cy >= d.h) return false;
            char g = d.ground[cy][cx];
            return g != '.' && g != 'w';
        }

        // ---------- Cây và đá ----------

        private static void PlaceTrees(IslandData d, float[] heights, int vw, Dictionary<string, GameObject> wrappers, Transform parent)
        {
            var group = new GameObject("Trees");
            group.transform.SetParent(parent, false);
            var subGroups = new Dictionary<string, Transform>();
            var rng = new System.Random(20261216);
            int placed = 0;

            foreach (TreeEntry tree in d.trees)
            {
                if (!TreeModels.TryGetValue(tree.t, out string[] models)) continue;
                if (!IsLand(d, tree.x, tree.y)) continue;

                float h = SampleHeight(heights, vw, d, tree.x, tree.y);
                if (h < WaterLevel + 0.1f) continue;

                if (!subGroups.TryGetValue(tree.t, out Transform sub))
                {
                    var go = new GameObject(tree.t + "s");
                    go.transform.SetParent(group.transform, false);
                    sub = go.transform;
                    subGroups[tree.t] = sub;
                }

                string model = models[rng.Next(models.Length)];
                GameObject prefab = wrappers[model];
                if (prefab == null) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, sub);
                float s = TreeScale * (0.8f + (float)rng.NextDouble() * 0.4f);
                inst.transform.position = new Vector3(tree.x, h, tree.y);
                inst.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                inst.transform.localScale = Vector3.one * s;
                placed++;
            }
            Debug.Log("[World3D] Đã đặt " + placed + " cây.");
        }

        private static void PlaceRocks(IslandData d, float[] heights, int vw, Dictionary<string, GameObject> wrappers, Transform parent)
        {
            var group = new GameObject("Rocks");
            group.transform.SetParent(parent, false);
            var rng = new System.Random(7);

            foreach (CellPos cell in d.rocks)
            {
                float x = cell.x + 0.2f + (float)rng.NextDouble() * 0.6f;
                float z = cell.y + 0.2f + (float)rng.NextDouble() * 0.6f;
                if (!IsLand(d, x, z)) continue;
                float h = SampleHeight(heights, vw, d, x, z);
                if (h < WaterLevel + 0.1f) continue;

                GameObject prefab = wrappers[RockModels[rng.Next(RockModels.Length)]];
                if (prefab == null) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                inst.transform.position = new Vector3(x, h, z);
                inst.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                inst.transform.localScale = Vector3.one * (1.6f + (float)rng.NextDouble() * 1.4f);
            }
        }

        // ---------- Ánh sáng, camera ----------

        private static void BuildLightAndCamera(IslandData d)
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.96f, 0.88f);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.60f, 0.70f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.36f, 0.58f);
            cam.fieldOfView = 40f;
            cam.farClipPlane = 600f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(-8f, 32f, 0f);
            camGo.transform.rotation = Quaternion.Euler(55f, 0f, 0f);
        }

        // ---------- Asset helpers ----------

        private static GameObject MakeWrapper(string model, Material mat, bool addCollider)
        {
            string src = ModelDir + model + "_Color1.fbx";
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(src);
            if (fbx == null)
            {
                Debug.LogWarning("[World3D] Thiếu model " + src);
                return null;
            }

            var root = new GameObject(model + "_3D");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.transform.SetParent(root.transform, false);
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }

            if (addCollider)
            {
                var col = root.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 1f, 0f);
                col.radius = 0.35f;
                col.height = 2f;
            }

            string path = PrefabDir + "/" + model + "_3D.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static Material GetOrCreateMaterial(string name, string shaderName)
        {
            string path = OutDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Không tìm thấy shader " + shaderName);

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
