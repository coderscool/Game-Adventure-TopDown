using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Features.Character.EditorTools
{
    /// <summary>
    /// Takes the inventory/shop icon of every item that has a 3D held model (EquippableItem._heldPrefab3D)
    /// from that model: it is rendered once from a fixed angle on a transparent background, saved as a PNG
    /// in Assets/Features/Items/Icons3D and assigned to the item's Icon. Run it again after changing a model or a pose.
    /// Menu: Tools > Items > Bake Icons From 3D Models.
    /// </summary>
    internal static class ItemIconBaker
    {
        private const string ItemsDir = "Assets/Features/Items/Resources/Items";
        private const string IconDir = "Assets/Features/Items/Icons3D";
        private const string StudioPath = "Assets/Scenes/Tools/IconStudio.unity";
        private const string StudioPrefix = "Icon_";
        private const int Size = 256;
        private const float Margin = 1.18f;   // empty border around the model (1 = touching the edge)

        // How each model is turned before the picture is taken (Euler degrees: x tilt, y turn, z roll).
        // The first entry whose key is contained in the prefab name wins. Edit here if an icon looks wrong.
        private static readonly (string key, Vector3 euler)[] Poses =
        {
            ("Sword", new Vector3(12f, -30f, -45f)),
            ("Axe", new Vector3(12f, -30f, -40f)),
            ("Pickaxe", new Vector3(12f, -30f, -40f)),
            ("Shield", new Vector3(8f, -28f, 0f)),
        };

        private static readonly Vector3 DefaultPose = new Vector3(15f, -30f, 0f);

        [MenuItem("Tools/Items/Bake Icons From 3D Models")]
        public static void BakeAll()
        {
            var jobs = new List<(string itemPath, GameObject prefab, Quaternion rotation)>();
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { ItemsDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = HeldPrefabOf(path);
                if (prefab != null)
                    jobs.Add((path, prefab, Quaternion.Euler(PoseFor(prefab.name))));
            }
            Bake(jobs);
        }

        /// <summary>Same, but the angle of each model is the one you set by hand in IconStudio.unity.</summary>
        [MenuItem("Tools/Items/Bake Icons From Icon Studio Scene")]
        public static void BakeFromStudio()
        {
            Scene scene = SceneManager.GetSceneByPath(StudioPath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen)
            {
                if (!File.Exists(StudioPath))
                {
                    EditorUtility.DisplayDialog("Icon Studio", "Chưa có scene. Chạy Tools > Items > Create Icon Studio Scene trước.", "OK");
                    return;
                }
                scene = EditorSceneManager.OpenScene(StudioPath, OpenSceneMode.Additive);
            }

            var jobs = new List<(string itemPath, GameObject prefab, Quaternion rotation)>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.name.StartsWith(StudioPrefix)) continue;

                string itemPath = ItemsDir + "/" + root.name.Substring(StudioPrefix.Length) + ".asset";
                GameObject prefab = HeldPrefabOf(itemPath);
                if (prefab == null)
                {
                    Debug.LogWarning("[Icon] Bỏ qua " + root.name + ": không thấy item hoặc item chưa có model 3D.");
                    continue;
                }
                jobs.Add((itemPath, prefab, root.transform.rotation));
            }

            if (!wasOpen)
                EditorSceneManager.CloseScene(scene, true);

            Bake(jobs);
        }

        /// <summary>Builds Assets/Scenes/Tools/IconStudio.unity: every held model in a row, ready to be turned by hand.</summary>
        [MenuItem("Tools/Items/Create Icon Studio Scene")]
        public static void CreateStudio()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var items = new List<(string name, GameObject prefab)>();
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { ItemsDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = HeldPrefabOf(path);
                if (prefab != null) items.Add((Path.GetFileNameWithoutExtension(path), prefab));
            }
            if (items.Count == 0)
            {
                Debug.LogWarning("[Icon] Chưa có item nào có model 3D.");
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(StudioPath));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            const float spacing = 2.4f;
            float width = items.Count * spacing;

            var camGo = new GameObject("Studio Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(2.2f, width / (2f * (16f / 9f)));
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.35f, 0.42f, 0.5f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.tag = "MainCamera";

            CreateLight("Key Light", Quaternion.Euler(35f, -35f, 0f), 1.25f);
            CreateLight("Fill Light", Quaternion.Euler(-20f, 150f, 0f), 0.55f);

            for (int i = 0; i < items.Count; i++)
            {
                var root = new GameObject(StudioPrefix + items[i].name);
                root.transform.position = new Vector3((i - (items.Count - 1) * 0.5f) * spacing, 0f, 0f);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(items[i].prefab, root.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                // Pivot at the middle of the model, so turning the root spins it around its own centre.
                Bounds bounds = BoundsOf(model);
                model.transform.position -= bounds.center - root.transform.position;

                root.transform.rotation = Quaternion.Euler(PoseFor(items[i].prefab.name));
            }

            EditorSceneManager.SaveScene(scene, StudioPath);
            Debug.Log("[Icon] Đã tạo " + StudioPath + ". Xoay các object Icon_* rồi chạy Tools > Items > Bake Icons From Icon Studio Scene.");
        }

        private static void CreateLight(string name, Quaternion rotation, float intensity)
        {
            var go = new GameObject(name);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            go.transform.rotation = rotation;
        }

        private static GameObject HeldPrefabOf(string itemPath)
        {
            Object asset = AssetDatabase.LoadAssetAtPath<Object>(itemPath);
            if (asset == null) return null;

            SerializedProperty prop = new SerializedObject(asset).FindProperty("_heldPrefab3D");
            return prop != null ? prop.objectReferenceValue as GameObject : null;
        }

        private static void Bake(List<(string itemPath, GameObject prefab, Quaternion rotation)> jobs)
        {
            if (!Directory.Exists(IconDir))
                Directory.CreateDirectory(IconDir);
            AssetDatabase.Refresh();

            int baked = 0;
            var preview = new PreviewRenderUtility();
            try
            {
                foreach ((string itemPath, GameObject prefab, Quaternion rotation) in jobs)
                {
                    Object asset = AssetDatabase.LoadAssetAtPath<Object>(itemPath);
                    var so = new SerializedObject(asset);
                    SerializedProperty iconProp = so.FindProperty("_icon");
                    if (iconProp == null) continue;

                    string pngPath = IconDir + "/" + asset.name + ".png";
                    Texture2D picture = TakePicture(preview, prefab, rotation);
                    File.WriteAllBytes(pngPath, picture.EncodeToPNG());
                    Object.DestroyImmediate(picture);

                    AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
                    SetupSpriteImport(pngPath);

                    iconProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(asset);
                    baked++;
                    Debug.Log("[Icon] " + asset.name + " <- " + prefab.name + " (" + pngPath + ")");
                }
            }
            finally
            {
                preview.Cleanup();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Icon] Đã làm " + baked + " icon từ model 3D.");
        }

        private static Vector3 PoseFor(string prefabName)
        {
            foreach ((string key, Vector3 euler) in Poses)
                if (prefabName.Contains(key)) return euler;
            return DefaultPose;
        }

        private static void SetupSpriteImport(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        // The model is rendered twice (on black and on white); the difference gives a clean transparent
        // background whatever the render pipeline does with alpha.
        private static Texture2D TakePicture(PreviewRenderUtility preview, GameObject prefab, Quaternion rotation)
        {
            GameObject model = Object.Instantiate(prefab);
            preview.AddSingleGO(model);
            model.transform.SetPositionAndRotation(Vector3.zero, rotation);

            Bounds bounds = BoundsOf(model);
            model.transform.position -= bounds.center;   // centre on the origin
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.y) * Margin;

            Camera cam = preview.camera;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(radius, 0.01f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);

            preview.lights[0].transform.rotation = Quaternion.Euler(35f, -35f, 0f);
            preview.lights[0].intensity = 1.25f;
            preview.lights[1].transform.rotation = Quaternion.Euler(-20f, 150f, 0f);
            preview.lights[1].intensity = 0.55f;

            Texture2D onBlack = Render(preview, Color.black);
            Texture2D onWhite = Render(preview, Color.white);

            Color32[] a = onBlack.GetPixels32();
            Color32[] b = onWhite.GetPixels32();
            var result = new Color32[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                float diff = ((b[i].r - a[i].r) + (b[i].g - a[i].g) + (b[i].b - a[i].b)) / (3f * 255f);
                float alpha = Mathf.Clamp01(1f - diff);
                if (alpha < 0.02f)
                {
                    result[i] = new Color32(0, 0, 0, 0);
                    continue;
                }

                result[i] = new Color32(
                    (byte)Mathf.Clamp(a[i].r / alpha, 0f, 255f),
                    (byte)Mathf.Clamp(a[i].g / alpha, 0f, 255f),
                    (byte)Mathf.Clamp(a[i].b / alpha, 0f, 255f),
                    (byte)Mathf.RoundToInt(alpha * 255f));
            }

            Object.DestroyImmediate(onBlack);
            Object.DestroyImmediate(onWhite);
            Object.DestroyImmediate(model);

            var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            picture.SetPixels32(result);
            picture.Apply();
            return picture;
        }

        private static Texture2D Render(PreviewRenderUtility preview, Color background)
        {
            Camera cam = preview.camera;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;

            preview.BeginStaticPreview(new Rect(0f, 0f, Size, Size));
            cam.Render();
            return preview.EndStaticPreview();
        }

        private static Bounds BoundsOf(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }
    }
}
