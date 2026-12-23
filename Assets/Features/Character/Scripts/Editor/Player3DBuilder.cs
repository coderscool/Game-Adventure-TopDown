using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Game.Features.Character.Systems;

namespace Game.Features.Character.EditorTools
{
    /// <summary>
    /// Builds the 3D player prefab (Quaternius Superhero + Universal Animation Library):
    /// URP materials, an Animator Controller with locomotion/attack/hit/death, CharacterController and a follow camera.
    /// </summary>
    internal static class Player3DBuilder
    {
        private const string BaseDir = "Assets/Features/Character/Universal Base Characters[Standard]/Universal Base Characters[Standard]/Base Characters/";
        private const string BodyFbx = BaseDir + "Unity/Superhero_Male_FullBody.fbx";
        private const string TextureDir = BaseDir + "Textures/";
        private const string NormalDir = BaseDir + "Textures/Normals Unity - Godot/";
        private const string AnimationFbx = "Assets/Features/Character/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx";

        private const string OutDir = "Assets/Features/Character/Player3D";
        private const string ControllerPath = OutDir + "/Player3D.controller";
        private const string ResourcesDir = "Assets/Features/Character/Resources";
        private const string PrefabPath = ResourcesDir + "/Player3DVisual.prefab";

        [MenuItem("Tools/Character/Build Player 3D")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BodyFbx) == null)
            {
                Debug.LogError("[Player3D] Không tìm thấy " + BodyFbx);
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(AnimationFbx) == null)
            {
                Debug.LogError("[Player3D] Không tìm thấy " + AnimationFbx);
                return;
            }

            EnsureFolder(OutDir);
            ConfigureAnimationImport();
            MarkNormalMaps();

            AnimatorController controller = BuildController();
            if (controller == null) return;

            BuildPrefab(controller);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Player3D] Đã dựng " + PrefabPath + ". Tiếp theo chạy Tools > Character > Setup Held Weapons 3D để gắn socket vũ khí vào prefab mới.");
        }

        private static void ConfigureAnimationImport()
        {
            var importer = AssetImporter.GetAtPath(AnimationFbx) as ModelImporter;
            if (importer == null) return;

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                string shortName = ShortName(clip.name);
                bool loop = shortName.EndsWith("_Loop") || shortName == "Sword_Idle";
                clip.loopTime = loop;
                clip.loopPose = loop;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static void MarkNormalMaps()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { NormalDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null || importer.textureType == TextureImporterType.NormalMap) continue;
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static string ShortName(string clipName)
        {
            int bar = clipName.LastIndexOf('|');
            return bar >= 0 ? clipName.Substring(bar + 1) : clipName;
        }

        private static AnimationClip FindClip(List<AnimationClip> clips, string name)
        {
            AnimationClip clip = clips.FirstOrDefault(c => ShortName(c.name) == name);
            if (clip == null)
                Debug.LogError("[Player3D] Không thấy animation '" + name + "'. Có: " + string.Join(", ", clips.Select(c => c.name)));
            return clip;
        }

        private static AnimatorController BuildController()
        {
            List<AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(AnimationFbx)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();

            AnimationClip idle = FindClip(clips, "Idle_Loop");
            AnimationClip walk = FindClip(clips, "Walk_Loop");
            AnimationClip jog = FindClip(clips, "Jog_Fwd_Loop");
            AnimationClip sprint = FindClip(clips, "Sprint_Loop");
            AnimationClip attack = FindClip(clips, "Sword_Attack");
            AnimationClip hit = FindClip(clips, "Hit_Chest");
            AnimationClip death = FindClip(clips, "Death01");
            if (idle == null || walk == null || jog == null || sprint == null || attack == null || hit == null || death == null)
                return null;

            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 1.6f);
            tree.AddChild(jog, 4.5f);
            tree.AddChild(sprint, 7f);

            machine.defaultState = locomotion;

            AddOneShot(machine, locomotion, "Attack", attack, "Attack", 0.85f);
            AddOneShot(machine, locomotion, "Hit", hit, "Hit", 0.85f);

            AnimatorState dead = machine.AddState("Die");
            dead.motion = death;
            AnimatorStateTransition toDead = machine.AddAnyStateTransition(dead);
            toDead.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            toDead.hasExitTime = false;
            toDead.duration = 0.1f;
            toDead.canTransitionToSelf = false;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void AddOneShot(AnimatorStateMachine machine, AnimatorState back, string stateName,
            AnimationClip clip, string trigger, float exitTime)
        {
            AnimatorState state = machine.AddState(stateName);
            state.motion = clip;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.hasExitTime = false;
            enter.duration = 0.08f;
            enter.canTransitionToSelf = false;

            AnimatorStateTransition leave = state.AddTransition(back);
            leave.hasExitTime = true;
            leave.exitTime = exitTime;
            leave.duration = 0.15f;
        }

        private static void BuildPrefab(AnimatorController controller)
        {
            var body = AssetDatabase.LoadAssetAtPath<GameObject>(BodyFbx);

            // Only the look (model + camera). Player3DMode adds it to the game's Player at runtime,
            // together with the CharacterController and Player3DMovement.
            var root = new GameObject("Player3DVisual");

            var model = (GameObject)PrefabUtility.InstantiatePrefab(body);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);

            // This FBX is authored facing the opposite way to Unity's forward (+Z); turn it half a circle
            // so the character looks where it walks. If it ever faces backwards, change this to 0.
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            if (animator.avatar == null)
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(BodyFbx).OfType<Avatar>().FirstOrDefault();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            Material skin = MakeMaterial("Player3D_Skin", TextureDir + "T_Superhero_Male_Dark.png", NormalDir + "T_Superhero_Male_Normal.png", 0.25f);
            Material eyes = MakeMaterial("Player3D_Eyes", TextureDir + "T_Eye_Brown.png", NormalDir + "T_Eye_Normal.png", 0.8f);
            Material hair = MakeMaterial("Player3D_Hair", TextureDir + "T_Hair_1_BaseColor.png", NormalDir + "T_Hair_1_Normal.png", 0.3f);

            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : string.Empty;
                    if (n.Contains("Eye")) mats[i] = eyes;
                    else if (n.Contains("Hair")) mats[i] = hair;
                    else mats[i] = skin;
                }
                renderer.sharedMaterials = mats;
                renderer.updateWhenOffscreen = true;
            }

            var camGo = new GameObject("Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 52f;
            cam.farClipPlane = 600f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraFollow3D>();

            if (!AssetDatabase.IsValidFolder(ResourcesDir))
                AssetDatabase.CreateFolder("Assets/Features/Character", "Resources");

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }

        private static Material MakeMaterial(string name, string basePath, string normalPath, float smoothness)
        {
            string path = OutDir + "/" + name + ".mat";
            AssetDatabase.DeleteAsset(path);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader);

            var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
            if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", Color.white);

            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normalTex != null)
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.EnableKeyword("_NORMALMAP");
            }

            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);

            AssetDatabase.CreateAsset(mat, path);
            return mat;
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
