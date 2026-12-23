using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Game.Features.Equipment.Data;
using Game.Features.Equipment.Systems;
using Game.Features.Tools.Data;

namespace Game.Features.Character.EditorTools
{
    /// <summary>
    /// Puts MegaKit weapons into the 3D player's hand through the Equipment system:
    /// URP materials, one grip-pivot prefab per weapon, a socket on the right hand bone and a HeldItem3DView on Player3D.
    /// </summary>
    internal static class HeldWeaponBuilder
    {
        private const string PackDir = "Assets/Features/Equipment/Fantasy Props MegaKit[Standard]/";
        private const string FbxDir = PackDir + "Exports/FBX/";
        private const string TextureDir = PackDir + "Textures/";

        private const string OutDir = "Assets/Features/Equipment/Weapons3D";
        private const string PlayerPrefabPath = "Assets/Features/Character/Resources/Player3DVisual.prefab";
        private const string RightSocketName = "WeaponSocket_R";
        private const string LeftSocketName = "ShieldSocket_L";
        private const string ItemsDir = "Assets/Features/Items/Resources/Items";
        private const string PlaceholderIconItem = ItemsDir + "/Sword.asset";

        private static readonly string[] Trims = { "Props", "Metal", "Furniture", "Cloth" };

        private sealed class WeaponDef
        {
            public string File;
            public float GripFromBottom;

            public WeaponDef(string file, float gripFromBottom)
            {
                File = file;
                GripFromBottom = gripFromBottom;
            }
        }

        // GripFromBottom: how far up from the bottom of the model (the butt of the handle) your hand holds it, in metres.
        // Every MegaKit weapon is authored standing upright with its head up.
        private static readonly WeaponDef[] Weapons =
        {
            new WeaponDef("Sword_Bronze", 0.12f),
            new WeaponDef("Axe_Bronze", 0.18f),
            new WeaponDef("Pickaxe_Bronze", 0.22f),
            new WeaponDef("Shield_Wooden", 0.31f),
        };

        private enum ItemKind
        {
            Weapon,
            Tool,
            Shield
        }

        private sealed class ItemDef
        {
            public string File;
            public ItemKind Kind;
            public string Id;
            public string Name;
            public ToolType Tool;

            public ItemDef(string file, ItemKind kind, string id, string name, ToolType tool = ToolType.None)
            {
                File = file;
                Kind = kind;
                Id = id;
                Name = name;
                Tool = tool;
            }
        }

        // The sword already has an item asset (Sword.asset); the others are created here if missing.
        private static readonly ItemDef[] ItemDefs =
        {
            new ItemDef("Axe_Bronze", ItemKind.Tool, "Axe_Bronze", "Rìu đồng", ToolType.Axe),
            new ItemDef("Pickaxe_Bronze", ItemKind.Tool, "Pickaxe_Bronze", "Cuốc chim đồng", ToolType.Pickaxe),
            new ItemDef("Shield_Wooden", ItemKind.Shield, "Shield_Wooden", "Khiên gỗ"),
        };

        [MenuItem("Tools/Character/Setup Held Weapons 3D")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Debug.LogError("[Weapon] Chưa có " + PlayerPrefabPath + ". Chạy Tools > Character > Build Player 3D trước.");
                return;
            }

            EnsureFolder(OutDir);
            MarkNormalMaps();
            Dictionary<string, Material> materials = MakeTrimMaterials();

            foreach (WeaponDef def in Weapons)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxDir + def.File + ".fbx") == null)
                {
                    Debug.LogWarning("[Weapon] Bỏ qua " + def.File + ": không thấy FBX.");
                    continue;
                }

                BuildWeaponPrefab(def, materials);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            SetupPlayerSockets();
            LinkSword();
            CreateItems();

            AssetDatabase.SaveAssets();
            Debug.Log("[Weapon] Xong. Prefab vũ khí ở " + OutDir + ". Gán vào item bằng ô 'Held Prefab 3D'.");
        }

        // ---------- materials ----------

        private static void MarkNormalMaps()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith("_Normal.png") || path.Contains("UnrealEngine")) continue;

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null || importer.textureType == TextureImporterType.NormalMap) continue;
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static Dictionary<string, Material> MakeTrimMaterials()
        {
            var result = new Dictionary<string, Material>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");

            foreach (string trim in Trims)
            {
                string path = OutDir + "/MegaKit_Trim_" + trim + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, path);
                }

                var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "T_Trim_" + trim + "_BaseColor.png");
                if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);

                var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "T_Trim_" + trim + "_Normal.png");
                if (normalTex != null)
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    mat.EnableKeyword("_NORMALMAP");
                }

                bool metal = trim == "Metal";
                mat.SetFloat("_Metallic", metal ? 0.7f : 0f);
                mat.SetFloat("_Smoothness", metal ? 0.5f : 0.2f);
                EditorUtility.SetDirty(mat);
                result[trim] = mat;
            }

            return result;
        }

        private static Material PickMaterial(string sourceName, Dictionary<string, Material> materials)
        {
            // Order matters: "MI_Trim_Metal_Vertex" must not fall through to another trim.
            foreach (string trim in new[] { "Metal", "Furniture", "Cloth", "Props" })
                if (sourceName.Contains(trim)) return materials[trim];
            return materials["Props"];
        }

        // ---------- weapon prefab ----------

        private static void BuildWeaponPrefab(WeaponDef def, Dictionary<string, Material> materials)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxDir + def.File + ".fbx");

            var wrapper = new GameObject("Weapon_" + def.File);
            GameObject model = Object.Instantiate(fbx, wrapper.transform);
            model.name = "Model";

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = PickMaterial(mats[i] != null ? mats[i].name : string.Empty, materials);
                renderer.sharedMaterials = mats;
            }

            // Mesh points in wrapper space (the wrapper sits at the origin with no rotation).
            List<Vector3> points = CollectPoints(model);
            if (points.Count == 0)
            {
                Debug.LogError("[Weapon] " + def.File + " không có mesh.");
                Object.DestroyImmediate(wrapper);
                return;
            }

            GetRangeY(points, out float minY, out float maxY);
            float height = Mathf.Max(0.01f, maxY - minY);

            // Which way the head sticks out sideways. Turn the weapon so that side is +X (the way the fingers point),
            // so an axe is held with its cutting edge forward. Symmetric weapons (sword) are left alone.
            Vector2 headCenter = CentroidXZ(points, maxY - height * 0.3f, maxY);
            Vector2 handleCenter = CentroidXZ(points, minY + height * 0.05f, minY + height * 0.45f);
            Vector2 offset = headCenter - handleCenter;
            if (offset.magnitude > 0.02f)
            {
                float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
                Quaternion turn = Quaternion.Euler(0f, angle, 0f);
                model.transform.rotation = turn * model.transform.rotation;
                for (int i = 0; i < points.Count; i++) points[i] = turn * points[i];
            }

            float gripY = minY + def.GripFromBottom;
            Vector2 grip = CentroidXZ(points, gripY - 0.03f, gripY + 0.03f);
            model.transform.position = new Vector3(-grip.x, -gripY, -grip.y);

            string path = OutDir + "/Weapon_" + def.File + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(wrapper, path);
            Object.DestroyImmediate(wrapper);

            Debug.Log("[Weapon] " + def.File + ": cao " + height.ToString("0.00") + " m, lệch đầu " + offset.ToString("0.00"));
        }

        private static List<Vector3> CollectPoints(GameObject model)
        {
            var points = new List<Vector3>();
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null) continue;

                Matrix4x4 matrix = filter.transform.localToWorldMatrix;
                foreach (Vector3 vertex in mesh.vertices)
                    points.Add(matrix.MultiplyPoint3x4(vertex));
            }
            return points;
        }

        private static void GetRangeY(List<Vector3> points, out float min, out float max)
        {
            min = float.MaxValue;
            max = float.MinValue;
            foreach (Vector3 p in points)
            {
                if (p.y < min) min = p.y;
                if (p.y > max) max = p.y;
            }
        }

        private static Vector2 CentroidXZ(List<Vector3> points, float fromY, float toY)
        {
            Vector2 sum = Vector2.zero;
            int count = 0;
            foreach (Vector3 p in points)
            {
                if (p.y < fromY || p.y > toY) continue;
                sum += new Vector2(p.x, p.z);
                count++;
            }
            return count > 0 ? sum / count : Vector2.zero;
        }

        // ---------- player ----------

        private static void SetupPlayerSockets()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform right = EnsureSocket(root.transform, 'r', RightSocketName, false);
                Transform left = EnsureSocket(root.transform, 'l', LeftSocketName, true);
                if (right == null || left == null) return;

                // Anything baked in earlier (the sample sword) is removed: the Equipment system decides what shows now.
                ClearChildren(right);
                ClearChildren(left);

                var view = root.GetComponent<HeldItem3DView>();
                if (view == null) view = root.AddComponent<HeldItem3DView>();

                var so = new SerializedObject(view);
                so.FindProperty("_rightSocket").objectReferenceValue = right;
                so.FindProperty("_leftSocket").objectReferenceValue = left;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Weapon socket (backOfHand = false): blade along the thumb side, cutting edge toward the fingers.
        /// Shield socket (backOfHand = true): shield face toward the back of the hand (the character's rest pose has palms down).
        /// </summary>
        private static Transform EnsureSocket(Transform root, char side, string socketName, bool backOfHand)
        {
            Transform hand = FindDeep(root, "hand_" + side);
            Transform middle = FindDeep(root, "middle_01_" + side);
            Transform thumb = FindDeep(root, "thumb_01_" + side);
            Transform pinky = FindDeep(root, "pinky_01_" + side);
            if (hand == null || middle == null || thumb == null || pinky == null)
            {
                Debug.LogError("[Weapon] Không tìm thấy xương bàn tay '" + side + "' trong Player3D.");
                return null;
            }

            Transform socket = hand.Find(socketName);
            if (socket != null) return socket;

            Vector3 fingers = (middle.position - hand.position).normalized;
            Vector3 thumbSide = Vector3.ProjectOnPlane(thumb.position - pinky.position, fingers).normalized;

            Vector3 y = thumbSide;
            Vector3 z;
            Vector3 position = hand.position + (middle.position - hand.position) * 0.45f;

            if (backOfHand)
            {
                z = Vector3.ProjectOnPlane(Vector3.up, fingers).normalized;
                position -= fingers * 0.04f;
            }
            else
            {
                z = Vector3.Cross(fingers, thumbSide).normalized;
                if (Vector3.Dot(Vector3.Cross(y, z), fingers) < 0f)
                    z = -z;
            }

            socket = new GameObject(socketName).transform;
            socket.SetParent(hand, false);
            socket.SetPositionAndRotation(position, Quaternion.LookRotation(z, y));
            return socket;
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }

        // ---------- items ----------

        private static GameObject WeaponPrefab(string file)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(OutDir + "/Weapon_" + file + ".prefab");
        }

        private static void LinkSword()
        {
            var item = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ItemsDir + "/Sword.asset");
            GameObject prefab = WeaponPrefab("Sword_Bronze");
            if (item == null || prefab == null) return;

            Apply(item, prefab, HeldHand.Right);
        }

        private static void CreateItems()
        {
            var iconSource = AssetDatabase.LoadAssetAtPath<ScriptableObject>(PlaceholderIconItem);
            Object placeholderIcon = null;
            if (iconSource != null)
                placeholderIcon = new SerializedObject(iconSource).FindProperty("_icon").objectReferenceValue;

            foreach (ItemDef def in ItemDefs)
            {
                GameObject prefab = WeaponPrefab(def.File);
                if (prefab == null) continue;

                string path = ItemsDir + "/" + def.Id + ".asset";
                var item = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                HeldHand hand = def.Kind == ItemKind.Shield ? HeldHand.Left : HeldHand.Right;

                if (item == null)
                {
                    item = CreateAsset(def);
                    AssetDatabase.CreateAsset(item, path);

                    var created = new SerializedObject(item);
                    created.FindProperty("_itemId").stringValue = def.Id;
                    created.FindProperty("_itemName").stringValue = def.Name;
                    created.FindProperty("_icon").objectReferenceValue = placeholderIcon;
                    created.FindProperty("_stackable").boolValue = false;
                    created.FindProperty("_maxStack").intValue = 1;
                    if (def.Kind == ItemKind.Tool)
                        created.FindProperty("_toolType").intValue = (int)def.Tool;
                    created.ApplyModifiedPropertiesWithoutUndo();
                }

                Apply(item, prefab, hand);
            }
        }

        private static ScriptableObject CreateAsset(ItemDef def)
        {
            switch (def.Kind)
            {
                case ItemKind.Tool: return ScriptableObject.CreateInstance<ToolItem>();
                case ItemKind.Shield: return ScriptableObject.CreateInstance<ShieldItem>();
                default: return ScriptableObject.CreateInstance<WeaponItem>();
            }
        }

        private static void Apply(ScriptableObject item, GameObject prefab, HeldHand hand)
        {
            var so = new SerializedObject(item);
            SerializedProperty prefabProperty = so.FindProperty("_heldPrefab3D");
            SerializedProperty handProperty = so.FindProperty("_hand");
            if (prefabProperty == null || handProperty == null)
            {
                Debug.LogWarning("[Weapon] " + item.name + " chưa có trường Held Prefab 3D (đợi Unity compile xong rồi chạy lại).");
                return;
            }

            prefabProperty.objectReferenceValue = prefab;
            handProperty.intValue = (int)hand;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
