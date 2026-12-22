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
    /// Dựng scene 3D thử nghiệm của Island Map 1 từ dữ liệu Island1_3D.json:
    /// địa hình, biển, nhà (Medieval houses, CountryHouse), hàng rào (EmaceArt),
    /// cây/đá/decor (Stylized Worlds Sampler) và vài props.
    /// Chạy qua menu Tools/World/Build 3D Island Map 1. Chỉ tạo asset mới, không sửa scene 2D.
    /// </summary>
    public static class World3DIslandBuilder
    {
        private const string DataPath = "Assets/Features/World/Data/Island1_3D.json";
        private const string OutDir = "Assets/Features/World/Generated3D";
        private const string ScenePath = "Assets/Scenes/IslandMap1_3D.unity";

        private const string Nature = "Assets/StylizedWorldsSampler/Nature/Temperate/Prefabs/";
        private const string Detail = Nature + "Detail/";
        private const string Structures = "Assets/StylizedWorldsSampler/Structures/Temperate/Prefabs/";
        private const string FencePath = "Assets/EmaceArt/Fences 2026/Prefabs/Fence/Plank/PRE/";
        private const string PropsPath = "Assets/Medieval_House_Props_V2/Built-in/Prefabs/";
        private const string SkyMaterial = "Assets/StylizedWorldsSampler/Nature/Temperate/Materials/Sky_Temperate.mat";

        private const string HouseLog = "Assets/Medieval houses/Log house/Log house.fbx";
        private const string HouseStone = "Assets/Medieval houses/Stone house/Stone house.fbx";
        private const string HouseTimber = "Assets/Medieval houses/Timber house/Timber house.fbx";
        private const string HouseCountry = "Assets/MaximeBrunoni/CountryHouse/Art/Meshes/CountryHouse.fbx";

        private const string PlayerPrefabPath = "Assets/Features/Character/Player3D/Player3D.prefab";
        private static readonly Vector2 PlayerSpawn = new Vector2(-6f, 7f);

        private const float WaterLevel = -0.7f;
        private const float SeaDepth = -2.6f;
        private const float LakeDepth = -1.5f;
        private const float FenceHeight = 1.1f;

        // Tên prefab cây/đá của Stylized Worlds Sampler cho từng loại cây 2D.
        private static readonly Dictionary<string, string[]> TreePrefabs = new Dictionary<string, string[]>
        {
            { "Tree_Large", new[] { "BroadleafTree_A", "BroadleafTree_B", "OldTree_A" } },
            { "Tree_Round", new[] { "BirchTree_A", "BroadleafTree_A", "BroadleafTree_B" } },
            { "Tree_Pine", new[] { "PineTree_A" } },
        };

        private static readonly string[] RockPrefabs = { "Boulder_A", "Rock_A", "Rock_C" };

        // Decor: (đường dẫn prefab, trọng số)
        private static readonly (string path, float weight, float minScale, float maxScale)[] DecorTable =
        {
            (Detail + "MeadowGrass_A_Detail.prefab", 24f, 0.8f, 1.3f),
            (Detail + "MeadowGrass_B_Detail.prefab", 24f, 0.8f, 1.3f),
            (Detail + "GrassClump_B_Detail.prefab", 14f, 0.8f, 1.3f),
            (Detail + "FlowerClump_Red_Detail.prefab", 4f, 0.9f, 1.2f),
            (Detail + "FlowerClump_White_Detail.prefab", 4f, 0.9f, 1.2f),
            (Detail + "FlowerClump_Yellow_Detail.prefab", 4f, 0.9f, 1.2f),
            (Detail + "Wildflowers_White_Detail.prefab", 5f, 0.9f, 1.2f),
            (Detail + "Fern_A_Detail.prefab", 6f, 0.8f, 1.3f),
            (Detail + "Pebble_Temperate_Detail.prefab", 5f, 0.8f, 1.5f),
            (Nature + "Bush_A.prefab", 3f, 0.8f, 1.3f),
            (Nature + "Bush_B.prefab", 3f, 0.8f, 1.3f),
            (Nature + "Mushrooms_Red.prefab", 2f, 0.9f, 1.3f),
            (Nature + "Stump_A.prefab", 1.5f, 0.8f, 1.2f),
            (Nature + "Log_A.prefab", 1.5f, 0.8f, 1.2f),
        };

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
        public sealed class HouseEntry
        {
            public string n;
            public float x;
            public float y;
        }

        [Serializable]
        public sealed class PropEntry
        {
            public string k;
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
            public HouseEntry[] houses;
            public PropEntry[] props;
            public CellPos[] fence;
            public CellPos[] decor;
        }

        private sealed class Meas
        {
            public Bounds Box;
            public bool HasDoor;
            public Vector3 DoorDir;
            public Quaternion RootRot = Quaternion.identity;
            public Vector3 RootScale = Vector3.one;
        }

        private sealed class HousePlan
        {
            public string Name;
            public GameObject Prefab;
            public Meas M;
            public float Yaw;
            public float Scale;
            public Vector2 Center;
            public Vector2 Size;
            public Vector2 Facing;
            public FenceStyle Fence;
        }

        private static readonly Dictionary<GameObject, Meas> MeasCache = new Dictionary<GameObject, Meas>();

        [MenuItem("Tools/World/Build 3D Island Map 1")]
        public static void Build()
        {
            if (GraphicsSettings.currentRenderPipeline == null)
            {
                EditorUtility.DisplayDialog("World 3D", "Project chưa dùng URP. Hãy gán URP Asset trong Project Settings > Graphics (và Quality) rồi chạy lại.", "OK");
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
            MeasCache.Clear();

            ConvertStandardMaterials("Assets/Medieval houses", "Assets/Medieval_House_Props_V2");

            Material terrainMat = GetOrCreateMaterial("Terrain3D", "World/VertexColorLit");
            Material waterMat = GetOrCreateMaterial("Water3D", "World/Water");

            List<HousePlan> houses = PlanHouses();
            PaintVillage(data, houses);

            float[] heights = BuildHeights(data, out int vw, out int vh);
            Flatten(heights, vw, data, VillageZone.center, VillageZone.size * 0.5f, 6f, VillageHeight);

            Mesh mesh = BuildTerrainMesh(data, heights, vw, vh);
            string meshPath = OutDir + "/IslandTerrain3D.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            BuildLightAndCamera(playerPrefab == null);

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

            List<Rect> exclusion = BuildExclusion(houses);

            PlaceHouses(houses, heights, vw, data, root.transform);
            PlaceFences(houses, heights, vw, data, root.transform);
            PlaceProps(data, heights, vw, houses, root.transform);
            PlacePlazaTrees(data, heights, vw, houses, root.transform);
            PlaceVillageDecor(data, heights, vw, houses, root.transform);
            PlaceTrees(data, heights, vw, exclusion, root.transform);
            PlaceRocks(data, heights, vw, exclusion, root.transform);
            PlaceDecor(data, heights, vw, exclusion, root.transform);

            if (playerPrefab != null)
            {
                var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                player.name = "Player3D";
                float py = SampleHeight(heights, vw, data, PlayerSpawn.x, PlayerSpawn.y);
                player.transform.position = new Vector3(PlayerSpawn.x, py + 0.3f, PlayerSpawn.y);
            }
            else
            {
                Debug.LogWarning("[World3D] Chưa có nhân vật 3D. Chạy Tools > Character > Build Player 3D rồi dựng lại map để thêm nhân vật.");
            }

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

        private static bool IsSoft(IslandData d, int cx, int cy)
        {
            if (cx < 0 || cy < 0 || cx >= d.w || cy >= d.h) return false;
            char g = d.ground[cy][cx];
            return g == 'g' || g == 'd';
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
                    bool soft = IsSoft(d, i - 1, j - 1) && IsSoft(d, i, j - 1) && IsSoft(d, i - 1, j) && IsSoft(d, i, j);
                    if (soft && h > -0.2f)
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

        /// <summary>San phẳng nền quanh một hình chữ nhật (đặt nhà), mờ dần ra ngoài trong khoảng blend.</summary>
        private static void Flatten(float[] heights, int vw, IslandData d, Vector2 center, Vector2 half, float blend, float fixedHeight)
        {
            int vh = heights.Length / vw;
            float sum = 0f;
            int count = 0;
            for (int j = 0; j < vh; j++)
            {
                for (int i = 0; i < vw; i++)
                {
                    float wx = d.x0 + i;
                    float wz = d.y0 + j;
                    if (Mathf.Abs(wx - center.x) <= half.x && Mathf.Abs(wz - center.y) <= half.y)
                    {
                        sum += heights[j * vw + i];
                        count++;
                    }
                }
            }
            if (count == 0) return;
            float baseH = fixedHeight;

            for (int j = 0; j < vh; j++)
            {
                for (int i = 0; i < vw; i++)
                {
                    float wx = d.x0 + i;
                    float wz = d.y0 + j;
                    float dx = Mathf.Max(Mathf.Abs(wx - center.x) - half.x, 0f);
                    float dz = Mathf.Max(Mathf.Abs(wz - center.y) - half.y, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist >= blend) continue;
                    float w = 1f - Mathf.SmoothStep(0f, 1f, dist / blend);
                    int idx = j * vw + i;
                    heights[idx] = Mathf.Lerp(heights[idx], baseH, w);
                }
            }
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

        private static char GroundAt(IslandData d, float wx, float wz)
        {
            int cx = Mathf.FloorToInt(wx) - d.x0;
            int cy = Mathf.FloorToInt(wz) - d.y0;
            if (cx < 0 || cy < 0 || cx >= d.w || cy >= d.h) return '.';
            return d.ground[cy][cx];
        }

        private static bool IsLand(IslandData d, float wx, float wz)
        {
            char g = GroundAt(d, wx, wz);
            return g != '.' && g != 'w';
        }

        private static bool Excluded(List<Rect> rects, float x, float z)
        {
            var p = new Vector2(x, z);
            foreach (Rect r in rects)
                if (r.Contains(p)) return true;
            return false;
        }

        // ---------- Bố cục làng (thiết kế riêng cho 3D) ----------

        private const float VillageHeight = 0.5f;
        private static readonly Vector2 PlazaCenter = new Vector2(-6f, 22f);
        private const float PlazaRadius = 11f;

        private sealed class LotDef
        {
            public string Name;
            public float X;
            public float Z;
            public float Fx;
            public float Fz;
            public string Model;
            public float Width;
            public FenceStyle Fence;
        }

        private static LotDef Lot(string name, float x, float z, float fx, float fz, string model, float width, FenceStyle fence)
        {
            return new LotDef { Name = name, X = x, Z = z, Fx = fx, Fz = fz, Model = model, Width = width, Fence = fence };
        }

        private sealed class FenceStyle
        {
            public string[] Straight;
            public string Gate;
        }

        private const string FenceRoot = "Assets/EmaceArt/Fences 2026/Prefabs/Fence/";

        private static FenceStyle Style(string folder, string prefix, string[] letters, string gate)
        {
            var list = new string[letters.Length];
            for (int i = 0; i < letters.Length; i++)
                list[i] = FenceRoot + folder + "/PRE/EA03_Fence_" + prefix + "_" + letters[i] + "_PRE.prefab";
            return new FenceStyle { Straight = list, Gate = gate };
        }

        private static readonly FenceStyle Plank = Style("Plank", "Plank", new[] { "01a", "01b", "01c", "01d", "01e" },
            FenceRoot + "Plank/Gate/EA03_Fence_Plank_Gate_01a_PRE.prefab");
        private static readonly FenceStyle Stick = Style("Stick", "Stick", new[] { "01a", "01b" },
            FenceRoot + "Stick/Gate/EA03_Fence_Stick_Gate_01a_PRE.prefab");
        private static readonly FenceStyle Beam = Style("Beam", "Beam", new[] { "01a", "01b", "01c", "01d", "01e" },
            FenceRoot + "Beam/Gate/EA03_Fence_Beam_Gate_01a_PRE.prefab");
        private static readonly FenceStyle SolidBeam = Style("SolidBeam", "SolidBeam", new[] { "01a", "01b", "01c", "01d", "01e", "01f" }, null);
        private static readonly FenceStyle Cobble = Style("Cobble", "Cobble", new[] { "01a", "01b", "01c", "01d" }, null);
        private static readonly FenceStyle Veg = Style("VegetablePatch", "VegetablePatch", new[] { "01a", "01b", "02a", "02b" }, null);

        // Trục: đường chính x = -6, đường ngang z = 22, đường nông trại x = 27.5.
        private static readonly LotDef[] Lots =
        {
            Lot("Tavern", -17.5f, 43f, 1f, 0f, HouseLog, 14f, Cobble),
            Lot("House_W1", -17.5f, 60f, 1f, 0f, HouseCountry, 9.5f, Plank),
            Lot("House_W2", -17.5f, 2f, 1f, 0f, HouseTimber, 9f, Stick),
            Lot("House_W3", -17.5f, -13f, 1f, 0f, HouseLog, 10f, Plank),
            Lot("House_E1", 5.5f, 43f, -1f, 0f, HouseCountry, 9.5f, Beam),
            Lot("House_E2", 5.5f, 60f, -1f, 0f, HouseTimber, 9f, Plank),
            Lot("Forge", 5.5f, 2f, -1f, 0f, HouseStone, 10f, Cobble),
            Lot("House_N1", -33f, 33.5f, 0f, -1f, HouseTimber, 9f, Stick),
            Lot("House_N2", -47f, 33.5f, 0f, -1f, HouseCountry, 9.5f, Plank),
            Lot("House_N3", 19f, 33.5f, 0f, -1f, HouseStone, 9f, Plank),
            Lot("House_N4", 33f, 33.5f, 0f, -1f, HouseLog, 10f, Beam),
            Lot("House_S1", -33f, 10.5f, 0f, 1f, HouseLog, 10f, Plank),
            Lot("House_S2", -47f, 10.5f, 0f, 1f, HouseStone, 9f, Stick),
            Lot("House_S3", 19f, 10.5f, 0f, 1f, HouseCountry, 9.5f, Stick),
            Lot("House_S4", 33f, 10.5f, 0f, 1f, HouseTimber, 9f, Plank),
            Lot("Barn", 18f, -2f, 1f, 0f, HouseTimber, 14f, null),
        };

        private static readonly Rect MainStreet = new Rect(-8.5f, -17f, 5f, 80f);
        private static readonly Rect CrossStreet = new Rect(-52f, 19.5f, 94f, 5f);
        private static readonly Rect FarmLane = new Rect(26f, -17f, 3f, 36.5f);
        private static readonly Rect Field1 = new Rect(30f, -16f, 12f, 10f);
        private static readonly Rect Field2 = new Rect(30f, -4f, 12f, 7f);
        private static readonly Rect VillageZone = Rect.MinMaxRect(-52f, -18f, 42f, 62f);

        private static float FrontAngleOf(string path, Meas m)
        {
            if (path.StartsWith("Assets/Medieval houses")) return 90f;
            if (m.HasDoor) return Mathf.Atan2(m.DoorDir.x, m.DoorDir.z) * Mathf.Rad2Deg;
            return 0f;
        }

        private static Rect LotRect(HousePlan h)
        {
            float side = 2.4f;
            float minX = h.Center.x - h.Size.x * 0.5f - side;
            float maxX = h.Center.x + h.Size.x * 0.5f + side;
            float minZ = h.Center.y - h.Size.y * 0.5f - side;
            float maxZ = h.Center.y + h.Size.y * 0.5f + side;
            if (h.Facing.x > 0f) { minX -= 0.5f; maxX -= 0.5f; }
            if (h.Facing.x < 0f) { maxX += 0.5f; minX += 0.5f; }
            if (h.Facing.y > 0f) { minZ -= 0.5f; maxZ -= 0.5f; }
            if (h.Facing.y < 0f) { maxZ += 0.5f; minZ += 0.5f; }
            return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
        }

        private static Rect FootRect(HousePlan h, float pad)
        {
            return new Rect(h.Center.x - h.Size.x * 0.5f - pad, h.Center.y - h.Size.y * 0.5f - pad,
                h.Size.x + pad * 2f, h.Size.y + pad * 2f);
        }

        private static List<HousePlan> PlanHouses()
        {
            var plans = new List<HousePlan>();
            foreach (LotDef l in Lots)
            {
                GameObject prefab = LoadPrefab(l.Model);
                if (prefab == null) continue;

                Meas m = Measure(prefab);
                float longest = Mathf.Max(m.Box.size.x, m.Box.size.z);
                if (longest < 0.01f) continue;

                float want = Mathf.Atan2(l.Fx, l.Fz) * Mathf.Rad2Deg;
                float yaw = Mathf.Round((want - FrontAngleOf(l.Model, m)) / 90f) * 90f;
                float scale = l.Width / longest;
                bool swapped = Mathf.Abs(Mathf.Repeat(yaw, 180f) - 90f) < 1f;
                Vector2 size = swapped
                    ? new Vector2(m.Box.size.z, m.Box.size.x) * scale
                    : new Vector2(m.Box.size.x, m.Box.size.z) * scale;

                plans.Add(new HousePlan
                {
                    Name = l.Name,
                    Prefab = prefab,
                    M = m,
                    Yaw = yaw,
                    Scale = scale,
                    Size = size,
                    Center = new Vector2(l.X, l.Z),
                    Facing = new Vector2(l.Fx, l.Fz),
                    Fence = l.Fence,
                });
            }
            return plans;
        }

        /// <summary>Sơn lại nền khu làng: đường đất, quảng trường đá, sân, ruộng; xóa dấu vết bố cục 2D cũ.</summary>
        private static void PaintVillage(IslandData d, List<HousePlan> houses)
        {
            int w = d.w;
            var g = new char[d.h][];
            var lv = new char[d.h][];
            for (int j = 0; j < d.h; j++)
            {
                g[j] = d.ground[j].ToCharArray();
                lv[j] = d.level[j].ToCharArray();
            }

            void Cell(int wx, int wz, char ch)
            {
                int i = wx - d.x0;
                int j = wz - d.y0;
                if (i < 0 || j < 0 || i >= w || j >= d.h) return;
                if (g[j][i] == '.' || g[j][i] == 'w') return;
                g[j][i] = ch;
            }

            void PaintRect(float minX, float minZ, float maxX, float maxZ, char ch)
            {
                for (int z = Mathf.FloorToInt(minZ); z < Mathf.CeilToInt(maxZ); z++)
                    for (int x = Mathf.FloorToInt(minX); x < Mathf.CeilToInt(maxX); x++)
                        Cell(x, z, ch);
            }

            // 1. Xóa nền cũ trong khu làng.
            for (int z = Mathf.FloorToInt(VillageZone.yMin); z < Mathf.CeilToInt(VillageZone.yMax); z++)
            {
                for (int x = Mathf.FloorToInt(VillageZone.xMin); x < Mathf.CeilToInt(VillageZone.xMax); x++)
                {
                    int i = x - d.x0;
                    int j = z - d.y0;
                    if (i < 0 || j < 0 || i >= w || j >= d.h) continue;
                    if (g[j][i] == '.' || g[j][i] == 'w') continue;
                    g[j][i] = 'g';
                    lv[j][i] = '0';
                }
            }

            // 2. Sân từng nhà (cỏ đậm), ruộng.
            foreach (HousePlan h in houses)
            {
                Rect r = LotRect(h);
                PaintRect(r.xMin, r.yMin, r.xMax, r.yMax, 'd');
            }
            PaintRect(Field1.xMin, Field1.yMin, Field1.xMax, Field1.yMax, 's');

            // 3. Đường.
            PaintRect(MainStreet.xMin, MainStreet.yMin, MainStreet.xMax, MainStreet.yMax, 'r');
            PaintRect(CrossStreet.xMin, CrossStreet.yMin, CrossStreet.xMax, CrossStreet.yMax, 'r');
            PaintRect(FarmLane.xMin, FarmLane.yMin, FarmLane.xMax, FarmLane.yMax, 'r');

            // 4. Lối từ cửa nhà ra đường.
            foreach (HousePlan h in houses)
            {
                Rect r = LotRect(h);
                bool farm = h.Name == "Barn";
                if (Mathf.Abs(h.Facing.x) > 0.5f)
                {
                    float edge = h.Facing.x > 0f ? r.xMax : r.xMin;
                    float axis = farm ? FarmLane.center.x : MainStreet.center.x;
                    PaintRect(Mathf.Min(edge, axis), h.Center.y - 0.9f, Mathf.Max(edge, axis), h.Center.y + 0.9f, 'r');
                }
                else
                {
                    float edge = h.Facing.y > 0f ? r.yMax : r.yMin;
                    float axis = CrossStreet.center.y;
                    PaintRect(h.Center.x - 0.9f, Mathf.Min(edge, axis), h.Center.x + 0.9f, Mathf.Max(edge, axis), 'r');
                }
            }

            // 5. Quảng trường đá.
            for (int z = Mathf.FloorToInt(PlazaCenter.y - PlazaRadius); z <= Mathf.CeilToInt(PlazaCenter.y + PlazaRadius); z++)
            {
                for (int x = Mathf.FloorToInt(PlazaCenter.x - PlazaRadius); x <= Mathf.CeilToInt(PlazaCenter.x + PlazaRadius); x++)
                {
                    float dx = x + 0.5f - PlazaCenter.x;
                    float dz = z + 0.5f - PlazaCenter.y;
                    if (dx * dx + dz * dz <= PlazaRadius * PlazaRadius) Cell(x, z, 't');
                }
            }

            for (int j = 0; j < d.h; j++)
            {
                d.ground[j] = new string(g[j]);
                d.level[j] = new string(lv[j]);
            }
        }

        private static bool OnRoadOrPlaza(float x, float z)
        {
            var p = new Vector2(x, z);
            if (MainStreet.Contains(p) || CrossStreet.Contains(p) || FarmLane.Contains(p)) return true;
            return (p - PlazaCenter).sqrMagnitude < (PlazaRadius + 0.5f) * (PlazaRadius + 0.5f);
        }

        private static List<Rect> BuildExclusion(List<HousePlan> houses)
        {
            var list = new List<Rect>();
            foreach (HousePlan h in houses)
            {
                Rect r = LotRect(h);
                list.Add(Rect.MinMaxRect(r.xMin - 0.5f, r.yMin - 0.5f, r.xMax + 0.5f, r.yMax + 0.5f));
            }
            list.Add(MainStreet);
            list.Add(CrossStreet);
            list.Add(FarmLane);
            list.Add(new Rect(Field1.xMin - 1f, Field1.yMin - 1f, Field1.width + 2f, Field1.height + 2f));
            list.Add(new Rect(Field2.xMin - 1f, Field2.yMin - 1f, Field2.width + 2f, Field2.height + 2f));
            list.Add(new Rect(PlazaCenter.x - PlazaRadius, PlazaCenter.y - PlazaRadius, PlazaRadius * 2f, PlazaRadius * 2f));
            return list;
        }

        private static void PlaceHouses(List<HousePlan> houses, float[] heights, int vw, IslandData d, Transform parent)
        {
            var group = new GameObject("Houses");
            group.transform.SetParent(parent, false);

            foreach (HousePlan hp in houses)
            {
                float ground = SampleHeight(heights, vw, d, hp.Center.x, hp.Center.y);
                var rootGo = new GameObject(hp.Name);
                rootGo.transform.SetParent(group.transform, false);
                rootGo.transform.position = new Vector3(hp.Center.x, ground, hp.Center.y);

                GameObject inst = SpawnCentered(hp.Prefab, hp.M, rootGo.transform,
                    hp.Center, ground, hp.Yaw, Vector3.one * hp.Scale);

                Bounds wb = WorldBounds(inst);
                var col = rootGo.AddComponent<BoxCollider>();
                col.center = wb.center - rootGo.transform.position;
                col.size = wb.size;
            }
        }

        // ---------- Hàng rào ----------

        private static void PlaceFences(List<HousePlan> houses, float[] heights, int vw, IslandData d, Transform parent)
        {
            var group = new GameObject("Fences");
            group.transform.SetParent(parent, false);
            var rng = new System.Random(99);

            foreach (HousePlan h in houses)
            {
                if (h.Fence == null) continue;
                var sub = new GameObject("Fence_" + h.Name);
                sub.transform.SetParent(group.transform, false);
                FenceRect(LotRect(h), h.Facing, h.Fence, rng, sub.transform, heights, vw, d);
            }

            var f1 = new GameObject("Fence_Field1");
            f1.transform.SetParent(group.transform, false);
            FenceRect(Field1, new Vector2(-1f, 0f), Veg, rng, f1.transform, heights, vw, d);

            var f2 = new GameObject("Fence_Paddock");
            f2.transform.SetParent(group.transform, false);
            FenceRect(Field2, new Vector2(-1f, 0f), SolidBeam, rng, f2.transform, heights, vw, d);
        }

        private static readonly Dictionary<string, GameObject> FenceCache = new Dictionary<string, GameObject>();

        private static GameObject LoadFence(string path)
        {
            if (FenceCache.TryGetValue(path, out GameObject go)) return go;
            go = LoadPrefab(path);
            FenceCache[path] = go;
            return go;
        }

        /// <summary>Rào quanh hình chữ nhật. Cổng ở cạnh phía trước: dùng cổng của kiểu rào nếu có, không thì chừa lối.</summary>
        private static void FenceRect(Rect r, Vector2 facing, FenceStyle style, System.Random rng, Transform parent,
            float[] heights, int vw, IslandData d)
        {
            var prefabs = new List<GameObject>();
            foreach (string path in style.Straight)
            {
                GameObject p = LoadFence(path);
                if (p != null) prefabs.Add(p);
            }
            if (prefabs.Count == 0) return;

            GameObject gatePrefab = style.Gate != null ? LoadFence(style.Gate) : null;
            float gateHalf = 1.8f;

            Meas fm = Measure(prefabs[0]);
            float baseLen = Mathf.Max(Mathf.Max(fm.Box.size.x, fm.Box.size.z), 0.5f);

            var corners = new[]
            {
                new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin),
                new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax),
            };

            for (int e = 0; e < 4; e++)
            {
                Vector2 a = corners[e];
                Vector2 b = corners[(e + 1) % 4];
                Vector2 mid = (a + b) * 0.5f;
                Vector2 dir = b - a;
                bool horizontal = Mathf.Abs(dir.x) > Mathf.Abs(dir.y);

                bool frontEdge =
                    (facing.x > 0f && !horizontal && mid.x > r.center.x) ||
                    (facing.x < 0f && !horizontal && mid.x < r.center.x) ||
                    (facing.y > 0f && horizontal && mid.y > r.center.y) ||
                    (facing.y < 0f && horizontal && mid.y < r.center.y);

                float len = dir.magnitude;
                int n = Mathf.Max(1, Mathf.RoundToInt(len / baseLen));

                for (int i = 0; i < n; i++)
                {
                    Vector2 c = a + dir * ((i + 0.5f) / n);
                    if (frontEdge)
                    {
                        float along = horizontal ? c.x - r.center.x : c.y - r.center.y;
                        if (Mathf.Abs(along) < gateHalf) continue;
                    }
                    if (!IsLand(d, c.x, c.y)) continue;
                    float ground = SampleHeight(heights, vw, d, c.x, c.y);
                    SpawnFence(prefabs[rng.Next(prefabs.Count)], parent, c.x, c.y, ground, !horizontal, len / n);
                }

                if (frontEdge && gatePrefab != null)
                {
                    float ground = SampleHeight(heights, vw, d, mid.x, mid.y);
                    SpawnFence(gatePrefab, parent, mid.x, mid.y, ground, !horizontal, gateHalf * 2f);
                }
            }
        }

        private static void SpawnFence(GameObject prefab, Transform parent, float cx, float cz, float ground,
            bool vertical, float segmentLength)
        {
            Meas m = Measure(prefab);
            bool longIsX = m.Box.size.x >= m.Box.size.z;
            float longSize = longIsX ? m.Box.size.x : m.Box.size.z;
            if (m.Box.size.y < 0.01f || longSize < 0.01f) return;

            float stretch = Mathf.Clamp(segmentLength / longSize, 0.5f, 2f);
            Vector3 scale = longIsX ? new Vector3(stretch, 1f, 1f) : new Vector3(1f, 1f, stretch);

            float yaw = vertical ? (longIsX ? 90f : 0f) : (longIsX ? 0f : 90f);
            GameObject inst = SpawnCentered(prefab, m, parent, new Vector2(cx, cz), ground, yaw, scale);

            // Prefab có LOD Group: ở xa Unity sẽ ẩn hẳn rào nhỏ. Khóa ở LOD0 để luôn hiển thị.
            LODGroup lod = inst.GetComponentInChildren<LODGroup>();
            if (lod != null)
            {
                LOD[] lods = lod.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (Renderer r in lods[i].renderers)
                        if (r != null) r.enabled = false;
                lod.enabled = false;
            }
        }

        // ---------- Props ----------

        private static GameObject PlaceProp(string path, Transform parent, float x, float z, float targetHeight,
            float yaw, float[] heights, int vw, IslandData d, string name)
        {
            GameObject prefab = LoadPrefab(path);
            if (prefab == null) return null;
            Meas m = Measure(prefab);
            float s = targetHeight > 0f && m.Box.size.y > 0.01f ? targetHeight / m.Box.size.y : 1f;
            float ground = SampleHeight(heights, vw, d, x, z);
            GameObject go = SpawnCentered(prefab, m, parent, new Vector2(x, z), ground, yaw, Vector3.one * s);
            go.name = name;
            return go;
        }

        private static void PlaceProps(IslandData d, float[] heights, int vw, List<HousePlan> houses, Transform parent)
        {
            var group = new GameObject("Props");
            group.transform.SetParent(parent, false);
            var rng = new System.Random(55);

            // Giếng giữa quảng trường.
            PlaceProp(Structures + "Well_A.prefab", group.transform, PlazaCenter.x, PlazaCenter.y, 0f, 0f, heights, vw, d, "Well");

            // Quầy chợ quanh quảng trường, quay mặt vào giữa; thùng hàng bên cạnh.
            for (int i = 0; i < 4; i++)
            {
                float ang = (45f + 90f * i) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                Vector2 tan = new Vector2(dir.y, -dir.x);
                float x = PlazaCenter.x + dir.x * 7.5f;
                float z = PlazaCenter.y + dir.y * 7.5f;
                float yaw = Mathf.Atan2(-dir.x, -dir.y) * Mathf.Rad2Deg;
                PlaceProp(Structures + "MarketStall_A.prefab", group.transform, x, z, 0f, yaw, heights, vw, d, "MarketStall_" + i);
                PlaceProp(Structures + "Barrels_A.prefab", group.transform, x + tan.x * 3.2f, z + tan.y * 3.2f, 0f,
                    (float)rng.NextDouble() * 360f, heights, vw, d, "Barrels");
            }

            // Cột đèn dọc đường chính và đường ngang, bỏ qua quảng trường.
            for (float z = -14f; z <= 60f; z += 10f)
            {
                if (Mathf.Abs(z - PlazaCenter.y) < PlazaRadius + 1.5f) continue;
                float x = (Mathf.RoundToInt((z + 14f) / 10f) % 2 == 0) ? MainStreet.xMin - 0.7f : MainStreet.xMax + 0.7f;
                PlaceProp(PropsPath + "SM_Wooden_Streetpole.prefab", group.transform, x, z, 3.4f, 0f, heights, vw, d, "Lamp");
            }
            for (float x = -50f; x <= 40f; x += 10f)
            {
                if (Mathf.Abs(x - PlazaCenter.x) < PlazaRadius + 1.5f) continue;
                if (FarmLane.Contains(new Vector2(x, CrossStreet.center.y))) continue;
                float z = (Mathf.RoundToInt((x + 50f) / 10f) % 2 == 0) ? CrossStreet.yMin - 0.7f : CrossStreet.yMax + 0.7f;
                PlaceProp(PropsPath + "SM_Wooden_Streetpole.prefab", group.transform, x, z, 3.4f, 0f, heights, vw, d, "Lamp");
            }

            // Rơm sau chuồng, thùng và rương trước quán rượu và lò rèn.
            Vector2[] hay = { new Vector2(8.5f, 0f), new Vector2(9f, -4.5f), new Vector2(11f, 3.5f) };
            foreach (Vector2 h in hay)
                PlaceProp(PropsPath + "SM_Haystack.prefab", group.transform, h.x, h.y, 1.8f,
                    (float)rng.NextDouble() * 360f, heights, vw, d, "Haystack");

            foreach (HousePlan hp in houses)
            {
                if (hp.Name != "Tavern" && hp.Name != "Forge") continue;
                Vector2 f = hp.Facing;
                Vector2 side = new Vector2(f.y, -f.x);
                float frontDist = (Mathf.Abs(f.x) > 0.5f ? hp.Size.x : hp.Size.y) * 0.5f + 1.2f;
                float sideDist = (Mathf.Abs(f.x) > 0.5f ? hp.Size.y : hp.Size.x) * 0.5f - 1.5f;
                Vector2 pos = hp.Center + f * frontDist + side * sideDist;
                PlaceProp(Structures + "Barrels_A.prefab", group.transform, pos.x, pos.y, 0f, 30f, heights, vw, d, "Barrels_" + hp.Name);
                Vector2 pos2 = hp.Center + f * frontDist - side * sideDist;
                PlaceProp(PropsPath + "SM_Chest_01.prefab", group.transform, pos2.x, pos2.y, 0.8f,
                    Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg, heights, vw, d, "Chest_" + hp.Name);
            }
        }

        // Cây cảnh quanh quảng trường.
        private static void PlacePlazaTrees(IslandData d, float[] heights, int vw, List<HousePlan> houses, Transform parent)
        {
            var group = new GameObject("PlazaTrees");
            group.transform.SetParent(parent, false);
            string[] names = { "BirchTree_A", "BroadleafTree_A", "BroadleafTree_B" };
            var rng = new System.Random(5);

            for (int i = 0; i < 12; i++)
            {
                float ang = (15f + 30f * i) * Mathf.Deg2Rad;
                float x = PlazaCenter.x + Mathf.Sin(ang) * (PlazaRadius + 2.8f);
                float z = PlazaCenter.y + Mathf.Cos(ang) * (PlazaRadius + 2.8f);
                if (MainStreet.Contains(new Vector2(x, z)) || CrossStreet.Contains(new Vector2(x, z))) continue;
                if (InsideAnyLot(houses, x, z)) continue;

                GameObject prefab = LoadPrefab(Nature + names[rng.Next(names.Length)] + ".prefab");
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                inst.transform.SetPositionAndRotation(new Vector3(x, SampleHeight(heights, vw, d, x, z), z),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                inst.transform.localScale = Vector3.one * (0.8f + (float)rng.NextDouble() * 0.3f);
            }
        }

        private static bool InsideAnyLot(List<HousePlan> houses, float x, float z)
        {
            var p = new Vector2(x, z);
            foreach (HousePlan h in houses)
                if (LotRect(h).Contains(p)) return true;
            return false;
        }

        // ---------- Decor riêng cho làng ----------

        private static void PlaceVillageDecor(IslandData d, float[] heights, int vw, List<HousePlan> houses, Transform parent)
        {
            var group = new GameObject("VillageDecor");
            group.transform.SetParent(parent, false);
            var rng = new System.Random(77);

            string[] flowers =
            {
                Detail + "FlowerClump_Red_Detail.prefab", Detail + "FlowerClump_White_Detail.prefab",
                Detail + "FlowerClump_Yellow_Detail.prefab", Detail + "Wildflowers_White_Detail.prefab",
            };
            string[] grass =
            {
                Detail + "MeadowGrass_A_Detail.prefab", Detail + "MeadowGrass_B_Detail.prefab", Detail + "GrassClump_B_Detail.prefab",
            };
            string[] bushes = { Nature + "Bush_A.prefab", Nature + "Bush_B.prefab" };
            string[] misc = { Nature + "Stump_A.prefab", Nature + "Log_A.prefab", Nature + "Mushrooms_Red.prefab", Detail + "Fern_A_Detail.prefab" };

            void Put(string path, float x, float z, float minS, float maxS)
            {
                if (!IsLand(d, x, z)) return;
                GameObject prefab = LoadPrefab(path);
                if (prefab == null) return;
                float h = SampleHeight(heights, vw, d, x, z);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                inst.transform.SetPositionAndRotation(new Vector3(x, h, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                inst.transform.localScale = Vector3.one * Mathf.Lerp(minS, maxS, (float)rng.NextDouble());
            }

            string Pick(string[] arr) { return arr[rng.Next(arr.Length)]; }

            foreach (HousePlan h in houses)
            {
                Rect lot = LotRect(h);
                Rect foot = FootRect(h, 0.8f);
                bool farm = h.Name == "Barn";

                // Bụi cây ở hai góc sau sân, hoa dọc hàng rào, cỏ rải trong sân.
                Vector2 f = h.Facing;
                Vector2 side = new Vector2(f.y, -f.x);
                Vector2 backCenter = h.Center - f * ((Mathf.Abs(f.x) > 0.5f ? h.Size.x : h.Size.y) * 0.5f + 1.6f);
                float half = (Mathf.Abs(f.x) > 0.5f ? h.Size.y : h.Size.x) * 0.5f + 1.2f;

                if (!farm)
                {
                    Put(Pick(bushes), backCenter.x + side.x * half, backCenter.y + side.y * half, 0.9f, 1.3f);
                    Put(Pick(bushes), backCenter.x - side.x * half, backCenter.y - side.y * half, 0.9f, 1.3f);
                }

                int tufts = farm ? 6 : 14;
                for (int i = 0; i < tufts; i++)
                {
                    float x = Mathf.Lerp(lot.xMin + 0.7f, lot.xMax - 0.7f, (float)rng.NextDouble());
                    float z = Mathf.Lerp(lot.yMin + 0.7f, lot.yMax - 0.7f, (float)rng.NextDouble());
                    if (foot.Contains(new Vector2(x, z))) continue;
                    Put(Pick(grass), x, z, 0.9f, 1.4f);
                }

                if (!farm)
                {
                    int fl = 5 + rng.Next(4);
                    for (int i = 0; i < fl; i++)
                    {
                        float x = Mathf.Lerp(lot.xMin + 0.9f, lot.xMax - 0.9f, (float)rng.NextDouble());
                        float z = Mathf.Lerp(lot.yMin + 0.9f, lot.yMax - 0.9f, (float)rng.NextDouble());
                        if (foot.Contains(new Vector2(x, z))) continue;
                        Put(Pick(flowers), x, z, 0.9f, 1.3f);
                    }
                    if (rng.NextDouble() < 0.5)
                    {
                        float x = Mathf.Lerp(lot.xMin + 1f, lot.xMax - 1f, (float)rng.NextDouble());
                        float z = Mathf.Lerp(lot.yMin + 1f, lot.yMax - 1f, (float)rng.NextDouble());
                        if (!foot.Contains(new Vector2(x, z))) Put(Pick(misc), x, z, 0.8f, 1.2f);
                    }
                }
            }

            // Bồn hoa quanh quảng trường.
            for (int i = 0; i < 24; i++)
            {
                float ang = (7.5f + 15f * i) * Mathf.Deg2Rad;
                float r = PlazaRadius + 0.9f;
                float x = PlazaCenter.x + Mathf.Sin(ang) * r;
                float z = PlazaCenter.y + Mathf.Cos(ang) * r;
                if (MainStreet.Contains(new Vector2(x, z)) || CrossStreet.Contains(new Vector2(x, z))) continue;
                if (InsideAnyLot(houses, x, z)) continue;
                Put(Pick(flowers), x, z, 1.0f, 1.4f);
            }

            // Cỏ và hoa dọc mép đường.
            for (float z = -16f; z <= 61f; z += 1.8f)
            {
                if (Mathf.Abs(z - PlazaCenter.y) < PlazaRadius + 1f) continue;
                float zz = z + (float)rng.NextDouble() * 1.0f;
                float xl = MainStreet.xMin - 0.5f - (float)rng.NextDouble() * 1.0f;
                float xr = MainStreet.xMax + 0.5f + (float)rng.NextDouble() * 1.0f;
                if (!InsideAnyLot(houses, xl, zz)) Put(rng.NextDouble() < 0.2 ? Pick(flowers) : Pick(grass), xl, zz, 0.9f, 1.4f);
                if (!InsideAnyLot(houses, xr, zz)) Put(rng.NextDouble() < 0.2 ? Pick(flowers) : Pick(grass), xr, zz, 0.9f, 1.4f);
            }
            for (float x = -52f; x <= 41f; x += 1.8f)
            {
                if (Mathf.Abs(x - PlazaCenter.x) < PlazaRadius + 1f) continue;
                if (MainStreet.xMin - 1f < x && x < MainStreet.xMax + 1f) continue;
                float xx = x + (float)rng.NextDouble() * 1.0f;
                float zl = CrossStreet.yMin - 0.5f - (float)rng.NextDouble() * 1.0f;
                float zu = CrossStreet.yMax + 0.5f + (float)rng.NextDouble() * 1.0f;
                if (!InsideAnyLot(houses, xx, zl)) Put(rng.NextDouble() < 0.2 ? Pick(flowers) : Pick(grass), xx, zl, 0.9f, 1.4f);
                if (!InsideAnyLot(houses, xx, zu)) Put(rng.NextDouble() < 0.2 ? Pick(flowers) : Pick(grass), xx, zu, 0.9f, 1.4f);
            }

            // Quanh ruộng: gốc cây, khúc gỗ, cỏ dại.
            for (int i = 0; i < 18; i++)
            {
                float x = Mathf.Lerp(Field1.xMin - 2f, Field2.xMax + 2f, (float)rng.NextDouble());
                float z = Mathf.Lerp(Field1.yMin - 2f, Field2.yMax + 2f, (float)rng.NextDouble());
                if (new Rect(Field1.xMin - 0.5f, Field1.yMin - 0.5f, Field1.width + 1f, Field1.height + 1f).Contains(new Vector2(x, z))) continue;
                if (new Rect(Field2.xMin - 0.5f, Field2.yMin - 0.5f, Field2.width + 1f, Field2.height + 1f).Contains(new Vector2(x, z))) continue;
                if (OnRoadOrPlaza(x, z) || InsideAnyLot(houses, x, z)) continue;
                Put(i % 4 == 0 ? Pick(misc) : Pick(grass), x, z, 0.9f, 1.4f);
            }
        }

        // ---------- Cây, đá, decor ----------

        private static void PlaceTrees(IslandData d, float[] heights, int vw, List<Rect> exclusion, Transform parent)
        {
            var group = new GameObject("Trees");
            group.transform.SetParent(parent, false);
            var subGroups = new Dictionary<string, Transform>();
            var rng = new System.Random(20261216);
            var loaded = new Dictionary<string, GameObject>();
            int placed = 0;

            foreach (TreeEntry tree in d.trees)
            {
                if (!TreePrefabs.TryGetValue(tree.t, out string[] names)) continue;
                if (!IsLand(d, tree.x, tree.y) || Excluded(exclusion, tree.x, tree.y)) continue;

                float h = SampleHeight(heights, vw, d, tree.x, tree.y);
                if (h < WaterLevel + 0.1f) continue;

                string name = names[rng.Next(names.Length)];
                if (!loaded.TryGetValue(name, out GameObject prefab))
                {
                    prefab = LoadPrefab(Nature + name + ".prefab");
                    loaded[name] = prefab;
                }
                if (prefab == null) continue;

                if (!subGroups.TryGetValue(tree.t, out Transform sub))
                {
                    var go = new GameObject(tree.t + "s");
                    go.transform.SetParent(group.transform, false);
                    sub = go.transform;
                    subGroups[tree.t] = sub;
                }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, sub);
                float s = 0.8f + (float)rng.NextDouble() * 0.4f;
                inst.transform.SetPositionAndRotation(new Vector3(tree.x, h, tree.y),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                inst.transform.localScale = Vector3.one * s;
                placed++;
            }
            Debug.Log("[World3D] Đã đặt " + placed + " cây.");
        }

        private static void PlaceRocks(IslandData d, float[] heights, int vw, List<Rect> exclusion, Transform parent)
        {
            if (d.rocks == null) return;
            var group = new GameObject("Rocks");
            group.transform.SetParent(parent, false);
            var rng = new System.Random(7);
            var loaded = new List<GameObject>();
            foreach (string n in RockPrefabs)
            {
                GameObject p = LoadPrefab(Nature + n + ".prefab");
                if (p != null) loaded.Add(p);
            }
            if (loaded.Count == 0) return;

            foreach (CellPos cell in d.rocks)
            {
                float x = cell.x + 0.2f + (float)rng.NextDouble() * 0.6f;
                float z = cell.y + 0.2f + (float)rng.NextDouble() * 0.6f;
                if (!IsLand(d, x, z) || Excluded(exclusion, x, z)) continue;
                float h = SampleHeight(heights, vw, d, x, z);
                if (h < WaterLevel + 0.1f) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(loaded[rng.Next(loaded.Count)], group.transform);
                inst.transform.SetPositionAndRotation(new Vector3(x, h, z),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                inst.transform.localScale = Vector3.one * (0.8f + (float)rng.NextDouble() * 0.8f);
            }
        }

        private static void PlaceDecor(IslandData d, float[] heights, int vw, List<Rect> exclusion, Transform parent)
        {
            if (d.decor == null) return;
            var group = new GameObject("Decor");
            group.transform.SetParent(parent, false);
            var rng = new System.Random(31);

            var prefabs = new GameObject[DecorTable.Length];
            float total = 0f;
            for (int i = 0; i < DecorTable.Length; i++)
            {
                prefabs[i] = LoadPrefab(DecorTable[i].path);
                if (prefabs[i] != null) total += DecorTable[i].weight;
            }
            if (total <= 0f) return;

            foreach (CellPos cell in d.decor)
            {
                float x = cell.x + 0.15f + (float)rng.NextDouble() * 0.7f;
                float z = cell.y + 0.15f + (float)rng.NextDouble() * 0.7f;
                char g = GroundAt(d, x, z);
                if (g != 'g' && g != 'd') continue;
                if (Excluded(exclusion, x, z)) continue;
                float h = SampleHeight(heights, vw, d, x, z);
                if (h < WaterLevel + 0.15f) continue;

                float roll = (float)rng.NextDouble() * total;
                int pick = -1;
                for (int i = 0; i < DecorTable.Length; i++)
                {
                    if (prefabs[i] == null) continue;
                    roll -= DecorTable[i].weight;
                    pick = i;
                    if (roll <= 0f) break;
                }
                if (pick < 0) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[pick], group.transform);
                float s = Mathf.Lerp(DecorTable[pick].minScale, DecorTable[pick].maxScale, (float)rng.NextDouble());
                inst.transform.SetPositionAndRotation(new Vector3(x, h, z),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                inst.transform.localScale = Vector3.one * s;
            }
        }

        // ---------- Đo và đặt prefab ----------

        private static Meas Measure(GameObject prefab)
        {
            if (MeasCache.TryGetValue(prefab, out Meas cached)) return cached;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            // Giữ nguyên xoay/scale gốc của model (FBX từ Blender thường có root xoay -90 độ quanh X).
            inst.transform.position = Vector3.zero;

            Renderer[] renderers = inst.GetComponentsInChildren<Renderer>();
            var m = new Meas { RootRot = inst.transform.localRotation, RootScale = inst.transform.localScale };
            bool init = false;
            Bounds doorBounds = default;
            bool hasDoor = false;

            foreach (Renderer r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!init) { m.Box = r.bounds; init = true; }
                else m.Box.Encapsulate(r.bounds);

                foreach (Material mat in r.sharedMaterials)
                {
                    if (mat == null || !mat.name.ToLowerInvariant().Contains("door")) continue;
                    if (!hasDoor) { doorBounds = r.bounds; hasDoor = true; }
                    else doorBounds.Encapsulate(r.bounds);
                }
            }

            if (hasDoor)
            {
                Vector3 dir = doorBounds.center - m.Box.center;
                float ex = Mathf.Abs(dir.x) / Mathf.Max(m.Box.extents.x, 0.01f);
                float ez = Mathf.Abs(dir.z) / Mathf.Max(m.Box.extents.z, 0.01f);
                if (Mathf.Max(ex, ez) > 0.15f)
                {
                    m.HasDoor = true;
                    m.DoorDir = ex > ez ? new Vector3(Mathf.Sign(dir.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(dir.z));
                }
            }

            UnityEngine.Object.DestroyImmediate(inst);
            MeasCache[prefab] = m;
            return m;
        }

        private static GameObject SpawnCentered(GameObject prefab, Meas m, Transform parent, Vector2 centerXZ,
            float ground, float yaw, Vector3 scale)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 c = new Vector3(m.Box.center.x * scale.x, 0f, m.Box.center.z * scale.z);
            Vector3 off = rot * c;
            float minY = m.Box.min.y * scale.y;
            inst.transform.SetPositionAndRotation(new Vector3(centerXZ.x - off.x, ground - minY, centerXZ.y - off.z), rot * m.RootRot);
            inst.transform.localScale = Vector3.Scale(m.RootScale, scale);
            return inst;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            bool init = false;
            Bounds b = new Bounds(go.transform.position, Vector3.one);
            foreach (Renderer r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!init) { b = r.bounds; init = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static GameObject LoadPrefab(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) Debug.LogWarning("[World3D] Không tìm thấy " + path);
            return go;
        }

        // ---------- Ánh sáng, camera ----------

        private static void BuildLightAndCamera(bool withCamera)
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

            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterial);
            if (sky != null) RenderSettings.skybox = sky;

            if (!withCamera) return;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.36f, 0.58f);
            cam.fieldOfView = 40f;
            cam.farClipPlane = 600f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(-6f, 52f, -8f);
            camGo.transform.rotation = Quaternion.Euler(55f, 0f, 0f);
        }

        // ---------- Asset helpers ----------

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

        /// <summary>Đổi material Standard (Built-in) trong các thư mục gói sang URP/Lit, giữ texture và màu.</summary>
        private static void ConvertStandardMaterials(params string[] folders)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;

            foreach (string guid in AssetDatabase.FindAssets("t:Material", folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null || !m.shader.name.StartsWith("Standard")) continue;

                Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                float bumpScale = m.HasProperty("_BumpScale") ? m.GetFloat("_BumpScale") : 1f;
                Texture metalMap = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;
                float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.3f;
                bool emission = m.IsKeywordEnabled("_EMISSION");
                Color emissionColor = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                Texture emissionMap = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
                float mode = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : 0f;
                float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;

                m.shader = lit;
                m.SetTexture("_BaseMap", main);
                m.SetColor("_BaseColor", col);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", gloss);

                if (bump != null)
                {
                    m.SetTexture("_BumpMap", bump);
                    m.SetFloat("_BumpScale", bumpScale);
                    m.EnableKeyword("_NORMALMAP");
                }

                if (metalMap != null)
                {
                    m.SetTexture("_MetallicGlossMap", metalMap);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                }

                if (emission)
                {
                    m.SetColor("_EmissionColor", emissionColor);
                    m.SetTexture("_EmissionMap", emissionMap);
                    m.EnableKeyword("_EMISSION");
                }

                if (Mathf.Approximately(mode, 1f))
                {
                    m.SetFloat("_AlphaClip", 1f);
                    m.SetFloat("_Cutoff", cutoff);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.renderQueue = 2450;
                }
                else if (mode >= 2f)
                {
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_SrcBlend", 5f);
                    m.SetFloat("_DstBlend", 10f);
                    m.SetFloat("_ZWrite", 0f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = 3000;
                }

                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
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
