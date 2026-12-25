using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Features.World.EditorTools
{
    /// <summary>
    /// Dựng 3 map 3D theo vùng: sa mạc, tuyết, núi cao nối nhau bằng cầu.
    /// Địa hình tính bằng công thức (không cần file JSON); cây, đá, nhà dùng tạm prefab đang có,
    /// đổi màu bằng bản sao material trong Generated3D/Biomes nên prefab gốc không bị đụng.
    /// Bố cục (vị trí, bán kính, độ cao) nằm trong các bảng ở đầu mỗi phần.
    /// </summary>
    public static partial class World3DIslandBuilder
    {
        private const string BiomeMatDir = OutDir + "/Biomes";
        private const string DesertScenePath = "Assets/Scenes/DesertMap_3D.unity";
        private const string SnowScenePath = "Assets/Scenes/SnowMap_3D.unity";
        private const string MountainScenePath = "Assets/Scenes/MountainMap_3D.unity";

        private enum Look
        {
            Original,
            DesertDry,
            DesertDead,
            Snow,
            Spring,
        }

        private enum Kind
        {
            Decor,
            Tree,
            Rock,
        }

        /// <summary>Một map đang dựng: địa hình, gốc scene và các chỗ đã có vật đứng.</summary>
        private sealed class Biome
        {
            public string Key;
            public IslandData Grid;
            public float[] Heights;
            public int Vw;
            public string MeshPath;
            public Transform Root;
            public System.Random Rng;
            public readonly List<Vector3> Taken = new List<Vector3>();   // x, z, bán kính

            public float Ground(float x, float z)
            {
                return SampleHeight(Heights, Vw, Grid, x, z);
            }

            public float Slope(float x, float z)
            {
                float dx = Ground(x + 1f, z) - Ground(x - 1f, z);
                float dz = Ground(x, z + 1f) - Ground(x, z - 1f);
                return Mathf.Sqrt(dx * dx + dz * dz) * 0.5f;
            }

            public bool IsFree(float x, float z, float radius)
            {
                foreach (Vector3 t in Taken)
                {
                    float dx = t.x - x;
                    float dz = t.y - z;
                    float r = t.z + radius;
                    if (dx * dx + dz * dz < r * r) return false;
                }
                return true;
            }

            public void Take(float x, float z, float radius)
            {
                Taken.Add(new Vector3(x, z, radius));
            }

            public float Range(float min, float max)
            {
                return Mathf.Lerp(min, max, (float)Rng.NextDouble());
            }
        }

        // ==================== SA MẠC ====================
        // Mỗi cạnh dài hơn bản đầu khoảng 3,2 lần (diện tích gấp 10). Muốn dời địa điểm thì sửa các bảng dưới đây.

        private static readonly Vector2 DsStart = new Vector2(0f, -125f);

        // x, z, bán kính mặt nước.
        private static readonly Vector3[] DsOases =
        {
            new Vector3(20f, 0f, 20f), new Vector3(-110f, -65f, 10f), new Vector3(120f, 62f, 12f), new Vector3(-75f, 88f, 9f),
        };

        // x, z, bán kính vòng cột. Sân đầu là sân boss chính.
        private static readonly Vector3[] DsArenas =
        {
            new Vector3(0f, 122f, 14f), new Vector3(-132f, 20f, 10f), new Vector3(132f, -20f, 10f),
        };

        private static readonly Vector2[] DsTombs = { new Vector2(75f, -75f), new Vector2(-60f, 30f), new Vector2(60f, 95f) };
        private static readonly Vector2[] DsCamps = { DsStart, new Vector2(15f, -36f), new Vector2(-92f, -48f), new Vector2(95f, 45f) };

        private static readonly Vector2[][] DsPaths =
        {
            new[] { DsStart, new Vector2(-10f, -90f), new Vector2(5f, -60f), new Vector2(15f, -36f) },
            new[] { new Vector2(15f, -36f), new Vector2(-12f, -10f), new Vector2(-14f, 20f), new Vector2(0f, 60f), new Vector2(-8f, 95f), new Vector2(0f, 122f) },
            new[] { new Vector2(5f, -60f), new Vector2(40f, -80f), new Vector2(75f, -84f), new Vector2(110f, -50f), new Vector2(132f, -20f) },
            new[] { new Vector2(132f, -20f), new Vector2(116f, 18f), new Vector2(95f, 45f), new Vector2(72f, 68f), new Vector2(60f, 86f), new Vector2(0f, 60f) },
            new[] { new Vector2(-10f, -90f), new Vector2(-55f, -72f), new Vector2(-92f, -48f), new Vector2(-122f, -15f), new Vector2(-132f, 20f) },
            new[] { new Vector2(-132f, 20f), new Vector2(-95f, 18f), new Vector2(-60f, 21f), new Vector2(-14f, 20f) },
            new[] { new Vector2(0f, 60f), new Vector2(-50f, 68f) },
        };

        // Núi đá bàn: x, z, bán kính, độ cao. Tính lại mỗi lần dựng.
        private static Vector4[] _dsMesas = new Vector4[0];

        [MenuItem("Tools/World/Build 3D Desert Map")]
        public static void BuildDesert()
        {
            if (!CanBuild()) return;

            var keep = new List<Vector3>();
            foreach (Vector3 o in DsOases) keep.Add(new Vector3(o.x, o.y, o.z + 8f));
            foreach (Vector3 a in DsArenas) keep.Add(new Vector3(a.x, a.y, a.z + 5f));
            foreach (Vector2 c in DsCamps) keep.Add(new Vector3(c.x, c.y, 14f));
            var fixedMesas = new List<Vector4>();
            foreach (Vector2 t in DsTombs)
            {
                fixedMesas.Add(new Vector4(t.x, t.y + 11.4f, 9f, 9f));   // núi ngay sau cổng lăng mộ
                keep.Add(new Vector3(t.x, t.y, 9f));
            }
            _dsMesas = RandomHills(1011, 34, 7f, 17f, 6f, 20f, 196f, 164f, 0.8f, keep, DsPaths, fixedMesas, null);

            Biome b = StartBiome("Desert", DesertScenePath, -230, -198, 460, 396, 101, DesertHeight, DesertColor, 0f, out var scene);
            AddWater(b, "Water_Desert", new Color(0.10f, 0.56f, 0.62f, 0.72f), WaterLevel);
            SetMood(new Color(1f, 0.90f, 0.70f), 1.3f, new Color(0.66f, 0.58f, 0.50f), new Color(0.93f, 0.80f, 0.60f), 90f, 380f);

            Transform marks = Group(b.Root, "Landmarks");
            AddSpawnPoint(marks, "PlayerStart", At(b, DsStart, 0.3f));
            b.Take(DsStart.x, DsStart.y, 4f);

            foreach (Vector2 c in DsCamps)
            {
                Transform camp = Group(marks, "Trader_Camp");
                Prop(b, camp, Structures + "MarketStall_A.prefab", c.x - 7f, c.y + 3f, 0f, 110f, 2.6f, Look.DesertDry);
                Prop(b, camp, Structures + "MarketStall_A.prefab", c.x + 7f, c.y + 4f, 0f, 250f, 2.6f, Look.DesertDry);
                Prop(b, camp, Structures + "Barrels_A.prefab", c.x - 8f, c.y - 1f, 0f, 30f, 1.4f, Look.DesertDry);
                Prop(b, camp, Structures + "Cart_A.prefab", c.x + 8f, c.y - 2f, 0f, 200f, 2.2f, Look.DesertDry);
                Prop(b, camp, Structures + "Signpost_A.prefab", c.x + 3f, c.y + 7f, 0f, 180f, 0.8f, Look.DesertDry);
            }
            Prop(b, marks, Structures + "Well_A.prefab", -10f, 6f, 0f, 0f, 2f, Look.DesertDry);

            Material stone = BiomeLit("Desert_Stone", new Color(0.74f, 0.60f, 0.40f));
            Material dark = BiomeLit("Desert_Dark", new Color(0.10f, 0.08f, 0.07f));
            for (int i = 0; i < DsArenas.Length; i++)
                BuildPillarRing(b, marks, i == 0 ? "Arena_Boss" : "Arena_Ruins_" + i, new Vector2(DsArenas[i].x, DsArenas[i].y), DsArenas[i].z, i == 0 ? 16 : 12, stone, 180f);
            for (int i = 0; i < DsTombs.Length; i++)
                BuildGate(b, marks, "Tomb_Entrance_" + (i + 1), DsTombs[i], 180f, stone, dark);

            var paths = PathTaken(b, DsPaths, 1.8f);
            Func<float, float, float, bool> oasis = (x, z, h) => h > -0.1f && OasisDistance(x, z) < 7f && paths(x, z);
            Func<float, float, float, bool> open = (x, z, h) => h > 0.1f && OasisDistance(x, z) > 7f && paths(x, z);

            Scatter(b, "Oasis_Trees", new[] { "BroadleafTree_A", "BroadleafTree_B", "BirchTree_A" }, Kind.Tree, Look.Original, 80, 1.6f, 0.7f, 1.0f, 0.5f, oasis);
            Scatter(b, "Oasis_Plants", new[] { "Bush_A", "Bush_B", "Fern_A", "GrassClump_A", "MeadowGrass_A", "FlowerClump_Red" }, Kind.Decor, Look.Original, 400, 0.5f, 0.8f, 1.3f, 0.6f, oasis);
            Scatter(b, "Dead_Trees", new[] { "OldTree_A", "BirchTree_A" }, Kind.Tree, Look.DesertDead, 220, 2.2f, 0.7f, 1.1f, 0.5f, open);
            Scatter(b, "Rocks", new[] { "Boulder_A", "Rock_A", "Rock_C" }, Kind.Rock, Look.DesertDry, 450, 1.6f, 0.8f, 2.4f, 0.7f, open);
            ScatterCacti(b, 320, open);
            Scatter(b, "Dry_Plants", new[] { "Detail/GrassClump_B_Detail", "Bush_B", "Detail/Pebble_Temperate_Detail" }, Kind.Decor, Look.DesertDry, 1500, 0.4f, 0.7f, 1.3f, 0.8f, open);

            FinishBiome(b, scene, DesertScenePath);
        }

        // Khoảng cách tới mép nước của ốc đảo gần nhất (âm = đang ở trong hồ).
        private static float OasisDistance(float x, float z)
        {
            float best = float.MaxValue;
            foreach (Vector3 o in DsOases)
                best = Mathf.Min(best, Vector2.Distance(new Vector2(x, z), new Vector2(o.x, o.y)) - o.z);
            return best;
        }

        private static float DesertHeight(float x, float z)
        {
            float r = Oval(x, z, 0f, 0f, 196f, 164f) + (Noise(x, z, 0.016f, 11f) - 0.5f) * 0.3f;
            float h = Mathf.Lerp(0.9f, SeaDepth, Ease(0.93f, 1.0f, r));

            // Cồn cát lớn + gợn nhỏ, thoải dần khi ra bờ.
            float inland = 1f - Ease(0.72f, 0.9f, r);
            float big = 1f - Mathf.Abs(2f * Noise(x, z, 0.02f, 37f) - 1f);
            float small = 1f - Mathf.Abs(2f * Noise(x, z, 0.05f, 137f) - 1f);
            // Dọc đường đi thì cồn thấp lại, để đường không leo dốc gắt.
            float offRoad = Mathf.Lerp(0.35f, 1f, Ease(3f, 16f, PathDistance(DsPaths, x, z)));
            h += (big * big * 5.5f + small * small * 1.6f) * inland * offRoad;

            foreach (Vector2 c in DsCamps) h = Pad(h, x, z, c, 10f, 9f, 1.2f);
            foreach (Vector3 a in DsArenas) h = Pad(h, x, z, new Vector2(a.x, a.y), a.z + 2f, 9f, 1.6f);
            foreach (Vector2 t in DsTombs) h = Pad(h, x, z, new Vector2(t.x, t.y - 3.6f), 7f, 8f, 1.2f);
            foreach (Vector3 o in DsOases)
            {
                var center = new Vector2(o.x, o.y);
                h = Pad(h, x, z, center, o.z + 3f, 9f, 0.6f);
                h = Mathf.Lerp(-1.7f, h, Ease(o.z - 5f, o.z, Vector2.Distance(new Vector2(x, z), center)));
            }

            float wobble = (Noise(x, z, 0.16f, 71f) - 0.5f) * 0.3f;
            foreach (Vector4 m in _dsMesas)
            {
                float d = Oval(x, z, m.x, m.y, m.z, m.z) + wobble;
                if (d > 1.1f) continue;
                // Hai bậc đá cho giống núi bàn bị bào mòn.
                h += m.w * 0.55f * (1f - Ease(0.92f, 1.08f, d)) + m.w * 0.45f * (1f - Ease(0.62f, 0.78f, d));
            }
            return h;
        }

        private static Color DesertColor(float x, float z, float h, float slope)
        {
            Color sand = Color.Lerp(new Color(0.86f, 0.70f, 0.43f), new Color(0.93f, 0.80f, 0.54f), Noise(x, z, 0.05f, 5f));
            Color c = Color.Lerp(sand, new Color(0.72f, 0.56f, 0.36f), PathWeight(DsPaths, x, z, 1.8f) * 0.7f);
            c = Color.Lerp(c, new Color(0.45f, 0.62f, 0.26f), (1f - Ease(2f, 7f, OasisDistance(x, z))) * 0.85f);

            // Vách đá có vân ngang theo độ cao.
            Color rock = Mathf.Repeat(h * 0.55f, 1f) > 0.5f ? new Color(0.74f, 0.42f, 0.25f) : new Color(0.84f, 0.55f, 0.33f);
            c = Color.Lerp(c, rock, Ease(0.75f, 1.2f, slope));
            return Color.Lerp(c, new Color(0.88f, 0.77f, 0.54f), 1f - Ease(-0.7f, 0f, h));
        }

        private static void ScatterCacti(Biome b, int count, Func<float, float, float, bool> allowed)
        {
            Transform group = Group(b.Root, "Cacti");
            Material green = BiomeLit("Desert_Cactus", new Color(0.30f, 0.50f, 0.24f));

            for (int placed = 0, tries = 0; placed < count && tries < count * 40; tries++)
            {
                if (!TrySpot(b, 1.2f, 0.7f, allowed, out Vector3 p)) continue;
                placed++;

                var cactus = new GameObject("Cactus");
                cactus.transform.SetParent(group, false);
                cactus.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, b.Range(0f, 360f), 0f));
                cactus.transform.localScale = Vector3.one * b.Range(0.8f, 1.6f);

                Block(cactus.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 1.0f, 0f), new Vector3(0.5f, 1.15f, 0.5f), green);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (b.Rng.NextDouble() < 0.25) continue;
                    float y = b.Range(0.85f, 1.3f);
                    GameObject arm = Block(cactus.transform, "Arm", PrimitiveType.Capsule, new Vector3(side * 0.35f, y, 0f), new Vector3(0.26f, 0.32f, 0.26f), green, false);
                    arm.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    Block(cactus.transform, "ArmTip", PrimitiveType.Capsule, new Vector3(side * 0.58f, y + 0.3f, 0f), new Vector3(0.26f, 0.42f, 0.26f), green, false);
                }
                HideWhenSmall(cactus, 0.012f);
            }
        }

        // ==================== TUYẾT ====================

        private static readonly Vector2 SnStart = new Vector2(-10f, -108f);
        private static readonly Vector2[] SnVillages = { SnStart, new Vector2(95f, 10f), new Vector2(-95f, 50f) };

        // x, z, bán kính mặt băng.
        private static readonly Vector3[] SnLakes =
        {
            new Vector3(35f, -20f, 30f), new Vector3(-100f, -40f, 16f), new Vector3(112f, -76f, 13f), new Vector3(62f, 76f, 15f),
        };

        private static readonly Vector3[] SnArenas =
        {
            new Vector3(-15f, 95f, 13f), new Vector3(-140f, -8f, 9f), new Vector3(142f, 48f, 9f),
        };

        private static readonly Vector2[] SnCaves = { new Vector2(-55f, 0f), new Vector2(80f, -60f), new Vector2(10f, 50f) };

        private static readonly Vector2[][] SnPaths =
        {
            new[] { SnStart, new Vector2(-14f, -80f), new Vector2(-20f, -50f), new Vector2(-18f, -10f), new Vector2(-22f, 30f), new Vector2(-30f, 65f), new Vector2(-15f, 95f) },
            new[] { new Vector2(-18f, -10f), new Vector2(-40f, -14f), new Vector2(-55f, -8f) },
            new[] { new Vector2(-14f, -80f), new Vector2(40f, -78f), new Vector2(80f, -69f), new Vector2(108f, -50f), new Vector2(112f, -20f), new Vector2(95f, 10f) },
            new[] { new Vector2(95f, 10f), new Vector2(125f, 30f), new Vector2(142f, 48f) },
            new[] { new Vector2(95f, 10f), new Vector2(50f, 32f), new Vector2(10f, 41f), new Vector2(-22f, 30f) },
            new[] { new Vector2(-22f, 30f), new Vector2(-60f, 46f), new Vector2(-95f, 50f), new Vector2(-125f, 20f), new Vector2(-140f, -8f) },
            new[] { SnStart, new Vector2(-60f, -88f), new Vector2(-95f, -64f) },
        };

        private static Vector4[] _snPeaks = new Vector4[0];

        [MenuItem("Tools/World/Build 3D Snow Map")]
        public static void BuildSnow()
        {
            if (!CanBuild()) return;

            var keep = new List<Vector3>();
            foreach (Vector2 v in SnVillages) keep.Add(new Vector3(v.x, v.y, 18f));
            foreach (Vector3 l in SnLakes) keep.Add(new Vector3(l.x, l.y, l.z + 3f));
            foreach (Vector3 a in SnArenas) keep.Add(new Vector3(a.x, a.y, a.z + 4f));
            var caveHills = new List<Vector4>();
            foreach (Vector2 c in SnCaves)
            {
                caveHills.Add(new Vector4(c.x, c.y + 14f, 18f, 16f));
                keep.Add(new Vector3(c.x, c.y, 8f));
            }
            // Núi mọc dày hơn ở nửa bắc để tạo thành dãy.
            _snPeaks = RandomHills(2022, 34, 16f, 36f, 14f, 40f, 193f, 166f, 0.86f, keep, SnPaths, caveHills, (x, z) => z > 30f ? 1f : 0.35f);

            Biome b = StartBiome("Snow", SnowScenePath, -230, -198, 460, 396, 202, SnowHeight, SnowColorAt, 0f, out var scene);
            AddWater(b, "Water_Snow", new Color(0.28f, 0.48f, 0.62f, 0.88f), WaterLevel);
            SetMood(new Color(0.90f, 0.95f, 1f), 1.0f, new Color(0.60f, 0.68f, 0.80f), new Color(0.80f, 0.87f, 0.94f), 45f, 230f);

            Transform marks = Group(b.Root, "Landmarks");
            AddSpawnPoint(marks, "PlayerStart", At(b, SnStart, 0.3f));
            b.Take(SnStart.x, SnStart.y, 3.5f);

            foreach (Vector2 v in SnVillages)
            {
                Transform village = Group(marks, "Village");
                Prop(b, village, Structures + "Cottage_A.prefab", v.x - 12f, v.y + 2f, 0f, 90f, 5f, Look.Snow);
                Prop(b, village, Structures + "TimberHouse_A.prefab", v.x + 13f, v.y + 1f, 0f, 270f, 5.5f, Look.Snow);
                Prop(b, village, HouseLog, v.x + 3f, v.y - 12f, 5f, 0f, 5f, Look.Snow, true);
                Prop(b, village, PropsPath + "SM_Fire_Calderon.prefab", v.x + 4.5f, v.y + 3f, 0f, 0f, 1.2f, Look.Original, true);
                Prop(b, village, Structures + "Well_A.prefab", v.x - 5f, v.y + 6f, 0f, 0f, 2f, Look.Snow);
                Prop(b, village, Structures + "LanternPost_A.prefab", v.x + 3f, v.y + 10f, 0f, 0f, 0.6f, Look.Snow);
            }
            Prop(b, marks, Structures + "Signpost_A.prefab", -15f, -8f, 0f, 180f, 0.8f, Look.Snow);
            Prop(b, marks, Structures + "Signpost_A.prefab", -11f, -77f, 0f, 180f, 0.8f, Look.Snow);
            Prop(b, marks, Structures + "Signpost_A.prefab", -19f, 33f, 0f, 180f, 0.8f, Look.Snow);

            Material stone = BiomeLit("Snow_Stone", new Color(0.55f, 0.62f, 0.70f));
            Material dark = BiomeLit("Snow_Dark", new Color(0.07f, 0.09f, 0.13f));
            for (int i = 0; i < SnArenas.Length; i++)
                BuildPillarRing(b, marks, i == 0 ? "Arena_Boss" : "Arena_Ice_" + i, new Vector2(SnArenas[i].x, SnArenas[i].y), SnArenas[i].z, i == 0 ? 14 : 10, stone, 180f);
            for (int i = 0; i < SnCaves.Length; i++)
                BuildGate(b, marks, "Cave_Entrance_" + (i + 1), SnCaves[i], 180f, stone, dark);

            var paths = PathTaken(b, SnPaths, 1.8f);
            Func<float, float, float, bool> open = (x, z, h) => h > 0.1f && LakeDistance(x, z) > 1.5f && paths(x, z);
            // Rừng thông mọc thành cụm: chỗ dày, chỗ thưa.
            Func<float, float, float, bool> forest = (x, z, h) => open(x, z, h) && Noise(x, z, 0.03f, 151f) > 0.45f;

            Scatter(b, "Pine_Forest", new[] { "PineTree_A" }, Kind.Tree, Look.Snow, 950, 1.7f, 0.8f, 1.4f, 0.75f, forest);
            Scatter(b, "Pines", new[] { "PineTree_A" }, Kind.Tree, Look.Snow, 200, 1.7f, 0.8f, 1.35f, 0.75f, open);
            Scatter(b, "Bare_Trees", new[] { "BirchTree_A", "OldTree_A" }, Kind.Tree, Look.Snow, 180, 2f, 0.8f, 1.1f, 0.5f, open);
            Scatter(b, "Rocks", new[] { "Boulder_A", "Rock_A", "Rock_C" }, Kind.Rock, Look.Snow, 420, 1.4f, 0.8f, 2.2f, 0.9f, open);
            Scatter(b, "Decor", new[] { "Stump_A", "Log_A", "Detail/Pebble_Temperate_Detail", "Detail/GrassClump_B_Detail" }, Kind.Decor, Look.Snow, 800, 0.7f, 0.8f, 1.3f, 0.6f, open);
            BuildSnowfall(b);

            FinishBiome(b, scene, SnowScenePath);
        }

        private static float LakeDistance(float x, float z)
        {
            float best = float.MaxValue;
            foreach (Vector3 l in SnLakes)
                best = Mathf.Min(best, Vector2.Distance(new Vector2(x, z), new Vector2(l.x, l.y)) - l.z);
            return best;
        }

        private static float SnowHeight(float x, float z)
        {
            float r = Oval(x, z, 0f, 0f, 193f, 166f) + (Noise(x, z, 0.017f, 23f) - 0.5f) * 0.3f;
            float land = 1f - Ease(0.93f, 1.0f, r);
            float h = Mathf.Lerp(SeaDepth, 0.9f, land);
            float inland = 1f - Ease(0.72f, 0.9f, r);
            h += (Noise(x, z, 0.018f, 61f) * 5f + Noise(x, z, 0.06f, 161f) * 1.4f) * inland;

            float rough = 0.75f + 0.5f * Noise(x, z, 0.1f, 91f);
            float ridge = 0f;
            foreach (Vector4 p in _snPeaks)
            {
                float d = Oval(x, z, p.x, p.y, p.z, p.z);
                // Lấy đỉnh cao nhất chứ không cộng dồn, để hai núi sát nhau không chồng thành tháp.
                if (d < 1f) ridge = Mathf.Max(ridge, p.w * Mathf.Pow(1f - d, 1.25f));
            }
            h += ridge * rough * land;

            foreach (Vector2 v in SnVillages) h = Pad(h, x, z, v, 17f, 10f, 1.4f);
            foreach (Vector3 a in SnArenas) h = Pad(h, x, z, new Vector2(a.x, a.y), a.z + 2f, 9f, 2.4f);
            foreach (Vector2 c in SnCaves) h = Pad(h, x, z, new Vector2(c.x, c.y - 5f), 5.5f, 6f, 1.8f);
            foreach (Vector3 l in SnLakes) h = Pad(h, x, z, new Vector2(l.x, l.y), l.z, 9f, 0.35f);
            return h;
        }

        private static Color SnowColorAt(float x, float z, float h, float slope)
        {
            Color snow = Color.Lerp(new Color(0.84f, 0.89f, 0.95f), new Color(0.96f, 0.97f, 0.99f), Noise(x, z, 0.05f, 13f));
            Color c = Color.Lerp(snow, new Color(0.66f, 0.66f, 0.68f), PathWeight(SnPaths, x, z, 1.8f) * 0.75f);

            // Mặt hồ đóng băng: chính là địa hình phẳng, đi lên được.
            Color iceColor = Color.Lerp(new Color(0.50f, 0.75f, 0.88f), new Color(0.72f, 0.89f, 0.95f), Noise(x, z, 0.22f, 47f));
            c = Color.Lerp(c, iceColor, 1f - Ease(-1.5f, 0f, LakeDistance(x, z)));

            c = Color.Lerp(c, new Color(0.43f, 0.47f, 0.54f), Ease(1.0f, 1.6f, slope));
            return Color.Lerp(c, new Color(0.60f, 0.68f, 0.74f), 1f - Ease(-0.8f, -0.1f, h));
        }

        // Map quá rộng để thả tuyết khắp nơi, nên đám tuyết chỉ phủ quanh camera và đi theo nó (WeatherFollow).
        private static void BuildSnowfall(Biome b)
        {
            Material flake = BiomeMaterial("Snow_Flake", "Universal Render Pipeline/Particles/Unlit");
            flake.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(flake);

            var go = new GameObject("Snowfall");
            go.transform.SetParent(b.Root, false);
            go.transform.position = At(b, SnStart, 14f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = 10f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.maxParticles = 5000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 450f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(80f, 1f, 80f);

            // Ba trục của module này phải cùng kiểu (đều là khoảng ngẫu nhiên), nếu không Unity báo lỗi.
            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.2f);
            velocity.y = new ParticleSystem.MinMaxCurve(-2.8f, -1.8f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = flake;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            Type follow = Type.GetType("Game.Features.World.WeatherFollow, Game.World");
            if (follow != null) go.AddComponent(follow);
            else Debug.LogWarning("[World3D] Không tìm thấy WeatherFollow (Game.World); tuyết sẽ chỉ rơi quanh chỗ xuất phát.");
        }

        // ==================== NÚI CAO + CẦU ====================

        private const float CloudLevel = -9f;
        private const float ValleyFloor = -30f;

        // x, z, bán kính, độ cao mép. Hai núi nhỏ có bán kính = núi to / căn 3, tức diện tích bằng 1/3.
        private static readonly Vector4[] MtPeaks =
        {
            new Vector4(-78.5f, -112f, 63.5f, 12f),   // 0: núi nhỏ phía tây, chỗ xuất phát
            new Vector4(78.5f, -112f, 63.5f, 15f),    // 1: núi nhỏ phía đông, cối xay gió
            new Vector4(0f, 75f, 110f, 20f),          // 2: núi to
        };

        private static readonly Vector2Int[] MtBridges = { new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(0, 1) };

        // Tầng bậc chồng lên mặt núi: x, z, bán kính, độ cao cộng thêm. Chỗ có đường đi qua thì vách thành dốc thoải.
        private static readonly Vector4[] MtTiers =
        {
            new Vector4(0f, 95f, 62f, 9f),       // núi to, tầng 2
            new Vector4(0f, 115f, 30f, 9f),      // núi to, tầng 3 (đỉnh)
            new Vector4(100f, -130f, 22f, 7f),   // núi đông, mỏm đá có hang
        };

        // Cửa hang dựa vào vách tầng: x = chỉ số trong MtTiers, y = hướng cửa nhìn ra (độ, 0 = +Z).
        private static readonly Vector2Int[] MtGates = { new Vector2Int(0, 130), new Vector2Int(1, 235), new Vector2Int(2, 350) };

        private static readonly Vector2 MtStart = new Vector2(-78.5f, -152f);
        private static readonly Vector2 MtSummit = new Vector2(0f, 117f);

        // x, z, bán kính vòng cột của hai sân đấu nhỏ.
        private static readonly Vector3[] MtArenas = { new Vector3(56f, -140f, 9f), new Vector3(-80f, 95f, 9f) };

        private static readonly Vector2[][] MtPaths =
        {
            new[] { MtStart, new Vector2(-78.5f, -112f), new Vector2(-56f, -58f) },
            new[] { new Vector2(-78.5f, -112f), new Vector2(-20f, -112f) },
            new[] { new Vector2(20f, -112f), new Vector2(78.5f, -112f), new Vector2(56f, -58f) },
            new[] { new Vector2(66f, -112f), new Vector2(56f, -130f) },
            new[] { new Vector2(-41f, -23f), new Vector2(0f, 8f), new Vector2(0f, 117f) },
            new[] { new Vector2(41f, -23f), new Vector2(0f, 8f) },
            new[] { new Vector2(0f, 8f), new Vector2(-45f, 18f), new Vector2(-76f, 50f), new Vector2(-80f, 85f) },
            new[] { new Vector2(0f, 8f), new Vector2(48f, 14f), new Vector2(80f, 60f), new Vector2(82f, 105f) },
        };

        [MenuItem("Tools/World/Build 3D Mountain Map")]
        public static void BuildMountain()
        {
            if (!CanBuild()) return;

            Biome b = StartBiome("Mountain", MountainScenePath, -170, -205, 340, 420, 303, MountainHeight, MountainColor, 0.45f, out var scene);
            AddWater(b, "Cloud_Sea", new Color(0.90f, 0.94f, 0.98f, 0.93f), CloudLevel);
            SetMood(new Color(1f, 0.96f, 0.86f), 1.25f, new Color(0.62f, 0.68f, 0.74f), new Color(0.82f, 0.90f, 0.96f), 100f, 420f);
            BuildClouds(b);

            Transform marks = Group(b.Root, "Landmarks");
            Transform bridges = Group(b.Root, "Bridges");
            Material wood = BiomeLit("Bridge_Wood", new Color(0.46f, 0.30f, 0.18f));
            Material rope = BiomeLit("Bridge_Rope", new Color(0.72f, 0.60f, 0.40f));
            foreach (Vector2Int link in MtBridges)
                BuildBridge(b, bridges, link, wood, rope);

            AddSpawnPoint(marks, "PlayerStart", At(b, MtStart, 0.3f));
            b.Take(MtStart.x, MtStart.y, 3f);

            // Núi tây: làng nhỏ. Núi to: làng chính ở tầng 1, nhà lẻ ở tầng 2.
            MountainVillage(b, Group(marks, "Village_West"), -78.5f, -112f);
            MountainVillage(b, Group(marks, "Village_Main"), -45f, 18f);
            Prop(b, marks, Structures + "Windmill_A.prefab", 114f, -88f, 0f, 220f, 5f, Look.Spring);
            Prop(b, marks, Structures + "Windmill_A.prefab", 58f, 26f, 0f, 200f, 5f, Look.Spring);
            Prop(b, marks, Structures + "Cottage_A.prefab", 88f, -74f, 0f, 200f, 5f, Look.Spring);
            Prop(b, marks, Structures + "Cottage_A.prefab", -36f, 82f, 0f, 120f, 5f, Look.Spring);
            Prop(b, marks, Structures + "Cottage_A.prefab", 90f, 80f, 0f, 250f, 5f, Look.Spring);
            Prop(b, marks, Structures + "Signpost_A.prefab", 4f, 5f, 0f, 180f, 0.8f, Look.Spring);
            Prop(b, marks, Structures + "Signpost_A.prefab", -74.5f, -124f, 0f, 180f, 0.8f, Look.Spring);

            Material stone = BiomeLit("Mountain_Stone", new Color(0.55f, 0.55f, 0.56f));
            Material dark = BiomeLit("Mountain_Dark", new Color(0.09f, 0.09f, 0.11f));
            for (int i = 0; i < MtGates.Length; i++)
                BuildGate(b, marks, "Cave_Entrance_" + (i + 1), GateSpot(MtGates[i]), MtGates[i].y, stone, dark);

            BuildPillarRing(b, marks, "Arena_Boss", MtSummit, 12f, 14, stone, 180f);
            BuildPillarRing(b, marks, "Arena_East", new Vector2(MtArenas[0].x, MtArenas[0].y), MtArenas[0].z, 10, stone, 18f);
            BuildPillarRing(b, marks, "Arena_West", new Vector2(MtArenas[1].x, MtArenas[1].y), MtArenas[1].z, 10, stone, 180f);

            var paths = PathTaken(b, MtPaths, 1.8f);
            Func<float, float, float, bool> open = (x, z, h) => h > 11f && paths(x, z);
            Func<float, float, float, bool> forest = (x, z, h) => open(x, z, h) && Noise(x, z, 0.03f, 151f) > 0.52f;

            Scatter(b, "Spring_Forest", new[] { "BroadleafTree_A", "BroadleafTree_B", "BirchTree_A", "BirchTree_A" }, Kind.Tree, Look.Spring, 330, 1.9f, 0.8f, 1.2f, 0.45f, forest);
            Scatter(b, "Trees", new[] { "BroadleafTree_A", "BirchTree_A", "OldTree_A", "PineTree_A" }, Kind.Tree, Look.Spring, 200, 2f, 0.75f, 1.1f, 0.45f, open);
            Scatter(b, "Rocks", new[] { "Boulder_A", "Rock_A", "Rock_C" }, Kind.Rock, Look.Spring, 200, 1.4f, 0.7f, 1.7f, 0.45f, open);
            Scatter(b, "Flowers", new[] { "Detail/FlowerClump_Red_Detail", "Detail/FlowerClump_White_Detail", "Detail/FlowerClump_Yellow_Detail", "Detail/Wildflowers_White_Detail" },
                Kind.Decor, Look.Spring, 1100, 0.3f, 0.9f, 1.4f, 0.6f, open);
            Scatter(b, "Grass", new[] { "Detail/MeadowGrass_A_Detail", "Detail/MeadowGrass_B_Detail", "Detail/GrassClump_B_Detail", "Detail/Fern_A_Detail", "Bush_A", "Bush_B" },
                Kind.Decor, Look.Spring, 1700, 0.3f, 0.8f, 1.3f, 0.6f, open);

            FinishBiome(b, scene, MountainScenePath);
        }

        private static void MountainVillage(Biome b, Transform village, float x, float z)
        {
            Prop(b, village, Structures + "TimberHouse_A.prefab", x - 12f, z + 9f, 0f, 140f, 5.5f, Look.Spring);
            Prop(b, village, Structures + "Cottage_A.prefab", x - 13f, z - 8f, 0f, 70f, 5f, Look.Spring);
            Prop(b, village, Structures + "Cottage_A.prefab", x + 2f, z + 15f, 0f, 190f, 5f, Look.Spring);
            Prop(b, village, Structures + "MarketStall_A.prefab", x + 9f, z - 7f, 0f, 300f, 2.4f, Look.Spring);
            Prop(b, village, Structures + "Well_A.prefab", x - 5f, z + 3f, 0f, 0f, 1.8f, Look.Spring);
            Prop(b, village, Structures + "LanternPost_A.prefab", x + 4f, z + 4.5f, 0f, 0f, 0.6f, Look.Spring);
        }

        private static Vector2 GateSpot(Vector2Int gate)
        {
            Vector4 tier = MtTiers[gate.x];
            float rad = gate.y * Mathf.Deg2Rad;
            float reach = tier.z + 3f;
            return new Vector2(tier.x + Mathf.Sin(rad) * reach, tier.y + Mathf.Cos(rad) * reach);
        }

        private static float MountainHeight(float x, float z)
        {
            float wobble = (Noise(x, z, 0.03f, 17f) - 0.5f) * 14f + (Noise(x, z, 0.12f, 117f) - 0.5f) * 3f;
            float hills = Noise(x, z, 0.035f, 53f) * 3f;

            float ramp = 1f - Ease(3f, 8f, PathDistance(MtPaths, x, z));
            float half = Mathf.Lerp(2.5f, 16f, ramp);   // nửa bề rộng của vách: có đường thì kéo dài thành dốc

            // Mép tầng lồi lõm cho tự nhiên, trừ dốc lên (giữ độ dốc đều) và chỗ cửa hang (phải áp sát vách).
            float bend = (Noise(x, z, 0.045f, 401f) - 0.5f) * 14f * (1f - ramp);
            foreach (Vector2Int gate in MtGates)
                bend *= Ease(7f, 20f, Vector2.Distance(new Vector2(x, z), GateSpot(gate)));

            float tiers = 0f;
            foreach (Vector4 t in MtTiers)
            {
                float d = Vector2.Distance(new Vector2(x, z), new Vector2(t.x, t.y)) + bend;
                tiers += t.w * (1f - Ease(t.z - half, t.z + half, d));
            }

            float best = ValleyFloor;
            foreach (Vector4 p in MtPeaks)
            {
                // Số mét tính từ mép núi ra ngoài (âm = đang ở trên mặt núi).
                float outside = Vector2.Distance(new Vector2(x, z), new Vector2(p.x, p.y)) - p.z + wobble;
                if (outside > 24f) continue;

                float h = p.w + (hills + tiers) * (1f - Ease(-14f, -3f, outside));
                h = Mathf.Lerp(h, -4f, Ease(-1f, 5f, outside));             // vách dựng đứng
                h = Mathf.Lerp(h, ValleyFloor, Ease(4f, 24f, outside));     // chân núi xoè ra dưới mây
                best = Mathf.Max(best, h);
            }

            foreach (Vector3 a in MtArenas)
                best = Pad(best, x, z, new Vector2(a.x, a.y), a.z + 1f, 7f, a.x > 0f ? 16f : 21f);
            return best;
        }

        private static Color MountainColor(float x, float z, float h, float slope)
        {
            // Xanh non mùa xuân, lốm đốm thảm hoa hồng và vàng.
            Color c = Color.Lerp(new Color(0.42f, 0.68f, 0.26f), new Color(0.62f, 0.82f, 0.36f), Noise(x, z, 0.06f, 5f));
            c = Color.Lerp(c, new Color(0.93f, 0.70f, 0.78f), Ease(0.68f, 0.82f, Noise(x, z, 0.09f, 211f)) * 0.45f);
            c = Color.Lerp(c, new Color(0.95f, 0.88f, 0.45f), Ease(0.70f, 0.84f, Noise(x, z, 0.08f, 307f)) * 0.40f);
            c = Color.Lerp(c, new Color(0.68f, 0.54f, 0.36f), PathWeight(MtPaths, x, z, 1.7f) * 0.8f);

            Color rock = Color.Lerp(new Color(0.42f, 0.41f, 0.42f), new Color(0.58f, 0.56f, 0.54f), Noise(x + z, h * 3f, 0.13f, 7f));
            return Color.Lerp(c, rock, Ease(0.7f, 1.15f, slope));
        }

        private static void BuildClouds(Biome b)
        {
            Transform group = Group(b.Root, "Clouds");
            Material white = BiomeLit("Cloud_Puff", new Color(0.96f, 0.98f, 1f));
            for (int i = 0; i < 170; i++)
            {
                float x = b.Range(-280f, 280f);
                float z = b.Range(-320f, 320f);
                float s = b.Range(12f, 34f);
                GameObject puff = Block(group, "Cloud", PrimitiveType.Sphere, new Vector3(x, CloudLevel - 0.5f, z),
                    new Vector3(s, s * 0.28f, s * b.Range(0.6f, 1f)), white, false);
                puff.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// Cầu treo nối hai đỉnh: ván gỗ rời để nhìn, còn collider là các hộp liền mạch bên dưới
        /// (nếu dùng collider của từng tấm ván thì tia dò mặt đất sẽ lọt qua khe và nhân vật bị khựng).
        /// Ván, trụ, dây được gộp thành 2 mesh (gỗ, dây) để cả trăm khối của một cây cầu chỉ còn 2 object.
        /// </summary>
        private static void BuildBridge(Biome b, Transform parent, Vector2Int link, Material wood, Material rope)
        {
            const float width = 3.2f;
            const float thickness = 0.16f;

            Vector4 from = MtPeaks[link.x];
            Vector4 to = MtPeaks[link.y];
            var fromXZ = new Vector2(from.x, from.y);
            var toXZ = new Vector2(to.x, to.y);
            Vector3 a = BridgeAnchor(b, fromXZ, toXZ, from);
            Vector3 c = BridgeAnchor(b, toXZ, fromXZ, to);
            float length = Vector3.Distance(a, c);
            float sag = Mathf.Min(1.1f, length * 0.045f);

            Func<float, Vector3> curve = t => Vector3.Lerp(a, c, t) + Vector3.down * (sag * 4f * t * (1f - t));

            var bridge = new GameObject("Bridge_" + link.x + "_" + link.y);
            bridge.transform.SetParent(parent, false);
            Transform parts = Group(bridge.transform, "Parts");

            int planks = Mathf.CeilToInt(length / 0.5f);
            for (int i = 0; i < planks; i++)
            {
                Vector3 p0 = curve(i / (float)planks);
                Vector3 p1 = curve((i + 1f) / planks);
                GameObject plank = Block(parts, "Plank", PrimitiveType.Cube, Vector3.zero,
                    new Vector3(width + b.Range(-0.12f, 0.12f), thickness, Vector3.Distance(p0, p1) * 0.86f), wood, false);
                Quaternion rot = Quaternion.LookRotation(p1 - p0, Vector3.up);
                plank.transform.SetPositionAndRotation((p0 + p1) * 0.5f - rot * Vector3.up * (thickness * 0.5f), rot);
            }

            int decks = Mathf.Max(8, Mathf.CeilToInt(length / 2f));
            for (int i = 0; i < decks; i++)
            {
                Vector3 p0 = curve(i / (float)decks);
                Vector3 p1 = curve((i + 1f) / decks);
                var deck = new GameObject("DeckCollider");
                deck.transform.SetParent(bridge.transform, false);
                Quaternion rot = Quaternion.LookRotation(p1 - p0, Vector3.up);
                deck.transform.SetPositionAndRotation((p0 + p1) * 0.5f - rot * Vector3.up * 0.15f, rot);
                deck.AddComponent<BoxCollider>().size = new Vector3(width, 0.3f, Vector3.Distance(p0, p1) + 0.2f);
            }

            Vector3 side = Vector3.Cross(Vector3.up, c - a).normalized * (width * 0.5f - 0.08f);
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 2.5f));
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i <= posts; i++)
                {
                    bool end = i == 0 || i == posts;
                    float height = end ? 1.7f : 1.1f;
                    float thick = end ? 0.22f : 0.12f;
                    Vector3 foot = curve(i / (float)posts) + side * s;
                    GameObject post = Block(parts, "Post", PrimitiveType.Cube, Vector3.zero, new Vector3(thick, height + 0.3f, thick), wood, false);
                    post.transform.position = foot + Vector3.up * (height * 0.5f - 0.15f);

                    if (i == posts) continue;
                    Vector3 next = curve((i + 1f) / posts) + side * s;
                    float nextHeight = i + 1 == posts ? 1.7f : 1.1f;
                    AddRope(parts, foot + Vector3.up * (height - 0.1f), next + Vector3.up * (nextHeight - 0.1f), rope);
                    AddRope(parts, foot + Vector3.up * 0.5f, next + Vector3.up * 0.5f, rope);
                }
            }

            MergeParts(b, parts, bridge.transform, wood, bridge.name + "_Wood");
            MergeParts(b, parts, bridge.transform, rope, bridge.name + "_Rope");
            UnityEngine.Object.DestroyImmediate(parts.gameObject);

            // Giữ lối lên cầu thông thoáng: không cho cây, đá mọc từ mép vào tới giữa đỉnh.
            KeepClear(b, a, fromXZ);
            KeepClear(b, c, toXZ);
        }

        // Gộp các khối cùng material thành một mesh, lưu chung file với mesh địa hình của map.
        private static void MergeParts(Biome b, Transform parts, Transform parent, Material mat, string name)
        {
            var pieces = new List<CombineInstance>();
            foreach (MeshRenderer r in parts.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.sharedMaterial != mat) continue;
                pieces.Add(new CombineInstance
                {
                    mesh = r.GetComponent<MeshFilter>().sharedMesh,
                    transform = parent.worldToLocalMatrix * r.transform.localToWorldMatrix,
                });
            }
            if (pieces.Count == 0) return;

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(pieces.ToArray(), true, true);
            AssetDatabase.AddObjectToAsset(mesh, b.MeshPath);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddRope(Transform parent, Vector3 p0, Vector3 p1, Material mat)
        {
            GameObject go = Block(parent, "Rope", PrimitiveType.Cube, Vector3.zero, new Vector3(0.06f, 0.06f, Vector3.Distance(p0, p1)), mat, false);
            go.transform.SetPositionAndRotation((p0 + p1) * 0.5f, Quaternion.LookRotation(p1 - p0, Vector3.up));
        }

        // Đi từ tâm đỉnh ra phía đỉnh kia đến khi mặt đất bắt đầu tụt, rồi lùi lại một chút làm chỗ bắt cầu.
        private static Vector3 BridgeAnchor(Biome b, Vector2 center, Vector2 target, Vector4 peak)
        {
            Vector2 dir = (target - center).normalized;
            float edge = peak.z * 0.6f;
            while (edge < peak.z * 1.3f)
            {
                Vector2 q = center + dir * edge;
                if (b.Ground(q.x, q.y) < peak.w - 0.6f) break;
                edge += 0.2f;
            }

            Vector2 p = center + dir * (edge - 0.9f);
            return new Vector3(p.x, b.Ground(p.x, p.y) + 0.18f, p.y);
        }

        private static void KeepClear(Biome b, Vector3 anchor, Vector2 center)
        {
            for (float t = 0f; t <= 0.6f; t += 0.05f)
                b.Take(Mathf.Lerp(anchor.x, center.x, t), Mathf.Lerp(anchor.z, center.y, t), 1.8f);
        }

        // ==================== DÙNG CHUNG ====================

        [MenuItem("Tools/World/Build 3 Biome Maps (Desert, Snow, Mountain)")]
        public static void BuildAllBiomes()
        {
            BuildDesert();
            BuildSnow();
            BuildMountain();
        }

        private static bool CanBuild()
        {
            if (GraphicsSettings.currentRenderPipeline == null)
            {
                EditorUtility.DisplayDialog("World 3D", "Project chưa dùng URP. Gán URP Asset trong Project Settings > Graphics rồi chạy lại.", "OK");
                return false;
            }
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        private static Biome StartBiome(string key, string scenePath, int x0, int z0, int w, int h, int seed,
            Func<float, float, float> heightAt, Func<float, float, float, float, Color> colorAt, float maxLedgeDrop,
            out UnityEngine.SceneManagement.Scene scene)
        {
            EnsureFolder(OutDir);
            EnsureFolder(BiomeMatDir);
            MeasCache.Clear();
            VariantCache.Clear();
            ConvertStandardMaterials("Assets/Medieval houses", "Assets/Medieval_House_Props_V2");

            var b = new Biome
            {
                Key = key,
                Grid = new IslandData { x0 = x0, y0 = z0, w = w, h = h },
                Vw = w + 1,
                Rng = new System.Random(seed),
            };

            int vh = h + 1;
            b.Heights = new float[b.Vw * vh];
            for (int j = 0; j < vh; j++)
                for (int i = 0; i < b.Vw; i++)
                    b.Heights[j * b.Vw + i] = heightAt(x0 + i, z0 + j);

            b.MeshPath = OutDir + "/" + key + "Terrain3D.asset";
            AssetDatabase.DeleteAsset(b.MeshPath);
            Material terrainMat = GetOrCreateMaterial("Terrain3D", "World/VertexColorLit");

            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLightAndCamera(false);

            var root = new GameObject("World3D");
            b.Root = root.transform;
            AddWorld3DMarker(root);
            SetLedgeDrop(root, maxLedgeDrop);

            BuildTerrainChunks(b, colorAt, terrainMat);
            return b;
        }

        private static void FinishBiome(Biome b, UnityEngine.SceneManagement.Scene scene, string scenePath)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            AddToBuildSettings(scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[World3D] Đã dựng xong " + scenePath + " và thêm vào Build Settings.");
        }

        private static void SetLedgeDrop(GameObject root, float maxDrop)
        {
            Component marker = root.GetComponent("World3DScene");
            if (marker == null) return;
            var so = new SerializedObject(marker);
            SerializedProperty prop = so.FindProperty("_maxLedgeDrop");
            if (prop == null) return;
            prop.floatValue = maxDrop;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Chia địa hình thành ô vuông để camera chỉ phải vẽ những ô đang nhìn thấy.
        private const int ChunkCells = 46;

        private static void BuildTerrainChunks(Biome b, Func<float, float, float, float, Color> colorAt, Material mat)
        {
            Transform group = Group(b.Root, "Terrain");
            bool first = true;
            for (int cz = 0; cz < b.Grid.h; cz += ChunkCells)
            {
                for (int cx = 0; cx < b.Grid.w; cx += ChunkCells)
                {
                    int w = Mathf.Min(ChunkCells, b.Grid.w - cx);
                    int h = Mathf.Min(ChunkCells, b.Grid.h - cz);
                    Mesh mesh = BuildChunkMesh(b, cx, cz, w, h, colorAt);

                    if (first) AssetDatabase.CreateAsset(mesh, b.MeshPath);
                    else AssetDatabase.AddObjectToAsset(mesh, b.MeshPath);
                    first = false;

                    var chunk = new GameObject(mesh.name);
                    chunk.transform.SetParent(group, false);
                    chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
                    chunk.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    chunk.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
        }

        private static Mesh BuildChunkMesh(Biome b, int cx, int cz, int w, int h, Func<float, float, float, float, Color> colorAt)
        {
            int vw = w + 1;
            var verts = new Vector3[vw * (h + 1)];
            var normals = new Vector3[verts.Length];
            var colors = new Color[verts.Length];
            var uvs = new Vector2[verts.Length];
            bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;

            for (int j = 0; j <= h; j++)
            {
                for (int i = 0; i <= w; i++)
                {
                    int idx = j * vw + i;
                    float x = b.Grid.x0 + cx + i;
                    float z = b.Grid.y0 + cz + j;
                    float y = b.Heights[(cz + j) * b.Vw + cx + i];
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(cx + i, cz + j);

                    // Pháp tuyến tính từ lưới độ cao chung, để chỗ giáp hai ô không lộ đường nối.
                    normals[idx] = new Vector3(b.Ground(x - 1f, z) - b.Ground(x + 1f, z), 2f, b.Ground(x, z - 1f) - b.Ground(x, z + 1f)).normalized;

                    Color c = colorAt(x, z, y, b.Slope(x, z));
                    c.a = 1f;
                    colors[idx] = linear ? c.linear : c;
                }
            }

            var tris = new int[w * h * 6];
            int t = 0;
            for (int j = 0; j < h; j++)
            {
                for (int i = 0; i < w; i++)
                {
                    int p00 = j * vw + i;
                    int p10 = p00 + 1;
                    int p01 = p00 + vw;
                    int p11 = p01 + 1;
                    tris[t++] = p00; tris[t++] = p01; tris[t++] = p10;
                    tris[t++] = p10; tris[t++] = p01; tris[t++] = p11;
                }
            }

            var mesh = new Mesh { name = "Terrain_" + cx / ChunkCells + "_" + cz / ChunkCells };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddWater(Biome b, string materialName, Color color, float level)
        {
            Material mat = BiomeMaterial(materialName, "World/Water");
            mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);

            GameObject water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = materialName;
            water.transform.SetParent(b.Root, false);
            water.transform.position = new Vector3(b.Grid.x0 + b.Grid.w * 0.5f, level, b.Grid.y0 + b.Grid.h * 0.5f);
            water.transform.localScale = new Vector3(120f, 1f, 120f);
            water.GetComponent<MeshRenderer>().sharedMaterial = mat;
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            UnityEngine.Object.DestroyImmediate(water.GetComponent<MeshCollider>());
        }

        private static void SetMood(Color sun, float intensity, Color ambient, Color fog, float fogStart, float fogEnd)
        {
            RenderSettings.sun.color = sun;
            RenderSettings.sun.intensity = intensity;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
        }

        // ---------- Công thức địa hình ----------

        private static float Ease(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        // PerlinNoise đối xứng qua 0, nên dời hẳn sang vùng dương để hai nửa bản đồ không soi gương nhau.
        private static float Noise(float x, float z, float scale, float seed)
        {
            return Mathf.Clamp01(Mathf.PerlinNoise((x + 500f) * scale + seed, (z + 500f) * scale + seed * 1.7f));
        }

        private static float Oval(float x, float z, float cx, float cz, float rx, float rz)
        {
            float dx = (x - cx) / rx;
            float dz = (z - cz) / rz;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>San phẳng một khoảng tròn về độ cao cho trước, hoà dần ra ngoài trong khoảng blend.</summary>
        private static float Pad(float h, float x, float z, Vector2 center, float radius, float blend, float height)
        {
            return Mathf.Lerp(height, h, Ease(radius, radius + blend, Vector2.Distance(new Vector2(x, z), center)));
        }

        /// <summary>
        /// Rải đồi / núi ngẫu nhiên (x, z, bán kính, độ cao) trong hình bầu dục của đảo, tránh các địa điểm (x, z, bán kính)
        /// và tránh đường đi. density trả về xác suất giữ lại một chỗ; null = đều khắp.
        /// </summary>
        private static Vector4[] RandomHills(int seed, int count, float minRadius, float maxRadius, float minHeight, float maxHeight,
            float ovalX, float ovalZ, float maxOval, List<Vector3> keepOut, Vector2[][] paths, List<Vector4> always, Func<float, float, float> density)
        {
            var rng = new System.Random(seed);
            var hills = new List<Vector4>(always);
            int target = always.Count + count;

            for (int tries = 0; hills.Count < target && tries < count * 200; tries++)
            {
                float x = Mathf.Lerp(-ovalX, ovalX, (float)rng.NextDouble());
                float z = Mathf.Lerp(-ovalZ, ovalZ, (float)rng.NextDouble());
                float size = (float)rng.NextDouble();
                float radius = Mathf.Lerp(minRadius, maxRadius, size);
                if (Oval(x, z, 0f, 0f, ovalX, ovalZ) > maxOval) continue;
                if (density != null && rng.NextDouble() > density(x, z)) continue;
                if (PathDistance(paths, x, z) < radius * 1.15f + 3f) continue;

                bool free = true;
                foreach (Vector3 k in keepOut)
                    free &= Vector2.Distance(new Vector2(x, z), new Vector2(k.x, k.y)) > radius * 1.15f + k.z;
                foreach (Vector4 other in hills)
                    free &= Vector2.Distance(new Vector2(x, z), new Vector2(other.x, other.y)) > (radius + other.z) * 0.8f;
                if (free) hills.Add(new Vector4(x, z, radius, Mathf.Lerp(minHeight, maxHeight, size)));
            }
            return hills.ToArray();
        }

        private static float PathDistance(Vector2[][] paths, float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            foreach (Vector2[] path in paths)
            {
                for (int i = 0; i + 1 < path.Length; i++)
                {
                    Vector2 ab = path[i + 1] - path[i];
                    float t = Mathf.Clamp01(Vector2.Dot(p - path[i], ab) / ab.sqrMagnitude);
                    best = Mathf.Min(best, Vector2.Distance(p, path[i] + ab * t));
                }
            }
            return best;
        }

        private static float PathWeight(Vector2[][] paths, float x, float z, float halfWidth)
        {
            float wobble = (Noise(x, z, 0.2f, 83f) - 0.5f) * 1.2f;
            return 1f - Ease(halfWidth * 0.6f, halfWidth * 1.4f, PathDistance(paths, x, z) + wobble);
        }

        private static Func<float, float, bool> PathTaken(Biome b, Vector2[][] paths, float halfWidth)
        {
            return (x, z) => PathDistance(paths, x, z) > halfWidth;
        }

        // ---------- Đặt vật ----------

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Vector3 At(Biome b, Vector2 xz, float lift)
        {
            return new Vector3(xz.x, b.Ground(xz.x, xz.y) + lift, xz.y);
        }

        private static void Prop(Biome b, Transform parent, string path, float x, float z, float targetHeight, float yaw,
            float keepRadius, Look look, bool addCollider = false)
        {
            b.Take(x, z, keepRadius);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            GameObject go = PlaceProp(path, parent, x, z, targetHeight, yaw, b.Heights, b.Vw, b.Grid, name);
            if (go == null) return;
            ApplyLook(go, look);

            if (!addCollider || go.GetComponentInChildren<Collider>() != null) return;
            Bounds wb = WorldBounds(go);
            var box = new GameObject(name + "_Collider");
            box.transform.SetParent(parent, false);
            box.transform.position = wb.center;
            box.AddComponent<BoxCollider>().size = wb.size;
        }

        private static bool TrySpot(Biome b, float radius, float maxSlope, Func<float, float, float, bool> allowed, out Vector3 spot)
        {
            float x = b.Grid.x0 + b.Range(2f, b.Grid.w - 2f);
            float z = b.Grid.y0 + b.Range(2f, b.Grid.h - 2f);
            float h = b.Ground(x, z);
            spot = new Vector3(x, h, z);
            if (!allowed(x, z, h) || b.Slope(x, z) > maxSlope || !b.IsFree(x, z, radius)) return false;
            b.Take(x, z, radius);
            return true;
        }

        private static void Scatter(Biome b, string groupName, string[] names, Kind kind, Look look, int count,
            float radius, float minScale, float maxScale, float maxSlope, Func<float, float, float, bool> allowed)
        {
            Transform group = Group(b.Root, groupName);
            var prefabs = new List<GameObject>();
            foreach (string n in names)
            {
                GameObject p = LoadPrefab(Nature + n + ".prefab");
                if (p != null) prefabs.Add(p);
            }
            if (prefabs.Count == 0) return;

            int placed = 0;
            for (int tries = 0; placed < count && tries < count * 400; tries++)
            {
                if (!TrySpot(b, radius, maxSlope, allowed, out Vector3 spot)) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[b.Rng.Next(prefabs.Count)], group);
                inst.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, b.Range(0f, 360f), 0f));
                inst.transform.localScale = Vector3.one * b.Range(minScale, maxScale);
                ApplyLook(inst, look);
                if (kind != Kind.Decor) MakeBreakable(inst, kind == Kind.Tree);
                HideWhenSmall(inst, kind == Kind.Decor ? 0.012f : 0.008f);
                placed++;
            }
            Debug.Log("[World3D] " + b.Key + "/" + groupName + ": " + placed + "/" + count);
        }

        /// <summary>Không vẽ vật khi nó chiếm ít hơn tỉ lệ này của chiều cao màn hình (đứng xa), để map lớn vẫn mượt.</summary>
        private static void HideWhenSmall(GameObject go, float screenHeight)
        {
            if (go.GetComponentInChildren<LODGroup>() != null) return;
            LODGroup group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(screenHeight, go.GetComponentsInChildren<Renderer>()) });
            group.RecalculateBounds();
        }

        /// <summary>Vòng cột đá đổ nát quanh sân đấu, chừa lối vào ở hướng entranceYaw (0 = +Z).</summary>
        private static void BuildPillarRing(Biome b, Transform parent, string name, Vector2 center, float radius, int count, Material mat, float entranceYaw)
        {
            Transform ring = Group(parent, name);
            b.Take(center.x, center.y, radius + 1.5f);

            for (int i = 0; i < count; i++)
            {
                float yaw = 360f * (i + 0.5f) / count;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, entranceYaw)) < 180f / count + 1f) continue;

                float rad = yaw * Mathf.Deg2Rad;
                float x = center.x + Mathf.Sin(rad) * radius;
                float z = center.y + Mathf.Cos(rad) * radius;
                float height = b.Range(1.4f, 4.2f);
                float y = b.Ground(x, z);

                Block(ring, "Base", PrimitiveType.Cube, new Vector3(x, y + 0.2f, z), new Vector3(1.5f, 0.6f, 1.5f), mat);
                Block(ring, "Pillar", PrimitiveType.Cylinder, new Vector3(x, y + 0.4f + height * 0.5f, z), new Vector3(0.95f, height * 0.5f, 0.95f), mat);
                if (height > 3f)
                    Block(ring, "Cap", PrimitiveType.Cube, new Vector3(x, y + 0.5f + height, z), new Vector3(1.3f, 0.35f, 1.3f), mat);
            }
        }

        /// <summary>Cổng hang / lăng mộ bằng khối tạm. Chỉ là hình, chưa gắn Portal. yaw là hướng cửa nhìn ra.</summary>
        private static void BuildGate(Biome b, Transform parent, string name, Vector2 xz, float yaw, Material stone, Material dark)
        {
            b.Take(xz.x, xz.y, 4f);
            Transform gate = Group(parent, name);
            gate.SetPositionAndRotation(At(b, xz, 0f), Quaternion.Euler(0f, yaw, 0f));

            Block(gate, "Left", PrimitiveType.Cube, new Vector3(-1.9f, 1.7f, 0f), new Vector3(1.2f, 4.0f, 2.4f), stone);
            Block(gate, "Right", PrimitiveType.Cube, new Vector3(1.9f, 1.7f, 0f), new Vector3(1.2f, 4.0f, 2.4f), stone);
            Block(gate, "Lintel", PrimitiveType.Cube, new Vector3(0f, 4.0f, 0f), new Vector3(5.6f, 1.0f, 2.8f), stone);
            Block(gate, "Crown", PrimitiveType.Cube, new Vector3(0f, 4.8f, 0f), new Vector3(3.4f, 0.7f, 2.2f), stone);
            Block(gate, "Darkness", PrimitiveType.Cube, new Vector3(0f, 1.7f, -0.6f), new Vector3(2.8f, 3.8f, 0.8f), dark);
            Block(gate, "Step", PrimitiveType.Cube, new Vector3(0f, 0f, 1.5f), new Vector3(3.6f, 0.3f, 1.2f), stone);
        }

        // ---------- Material theo vùng ----------

        private static readonly Dictionary<string, Material> VariantCache = new Dictionary<string, Material>();

        private static Material BiomeMaterial(string name, string shaderName)
        {
            return GetOrCreateMaterial("Biomes/" + name, shaderName);
        }

        private static Material BiomeLit(string name, Color color)
        {
            return LitColor("Biomes/" + name, color);
        }

        private static void ApplyLook(GameObject go, Look look)
        {
            if (look == Look.Original) return;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null) mats[i] = Variant(mats[i], look);
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Bản sao của material gốc, chỉnh mùa / màu cho vùng. Shader của gói cây có sẵn tham số tuyết phủ.</summary>
        private static Material Variant(Material source, Look look)
        {
            string key = source.name + "_" + look;
            if (VariantCache.TryGetValue(key, out Material cached) && cached != null) return cached;

            string path = BiomeMatDir + "/" + key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = source.shader;
                mat.CopyPropertiesFromMaterial(source);
            }
            mat.name = key;

            bool foliage = mat.HasProperty("_Fallen");
            bool rock = source.name.StartsWith("Rock", StringComparison.Ordinal);
            SetFloat(mat, "_FixedSeason", 1f);

            switch (look)
            {
                case Look.Snow:
                    SetFloat(mat, "_Season", 3f);
                    SetFloat(mat, "_SnowCover", 0.85f);
                    SetFloat(mat, "_SnowReach", -0.45f);
                    SetFloat(mat, "_CoverAmount", 0f);
                    break;

                case Look.Spring:
                    // Shader lá có sẵn màu mùa xuân, gồm một phần tán hoa hồng nhạt.
                    SetFloat(mat, "_Season", 0f);
                    break;

                case Look.DesertDry:
                    SetFloat(mat, "_Season", 1f);
                    SetFloat(mat, "_CoverAmount", 0f);
                    SetColor(mat, "_SummerDark", new Color(0.40f, 0.34f, 0.14f));
                    SetColor(mat, "_SummerLight", new Color(0.80f, 0.70f, 0.36f));
                    SetColor(mat, "_SummerAlt", new Color(0.62f, 0.50f, 0.22f));
                    if (rock) SetColor(mat, "_Tint", new Color(1f, 0.76f, 0.52f));
                    break;

                case Look.DesertDead:
                    // Mùa đông = rụng hết lá; thân cây thì giữ mùa hè để không bị phủ tuyết.
                    SetFloat(mat, "_Season", foliage ? 3f : 1f);
                    SetFloat(mat, "_CoverAmount", 0f);
                    if (!foliage) SetColor(mat, "_Tint", new Color(1f, 0.88f, 0.70f));
                    break;
            }

            EditorUtility.SetDirty(mat);
            VariantCache[key] = mat;
            return mat;
        }

        private static void SetFloat(Material mat, string property, float value)
        {
            if (mat.HasProperty(property)) mat.SetFloat(property, value);
        }

        private static void SetColor(Material mat, string property, Color value)
        {
            if (mat.HasProperty(property)) mat.SetColor(property, value);
        }
    }
}
