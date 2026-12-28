using System.Collections.Generic;
using System.Linq;
using CoOpHorror.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // Rigged characters made with Tripo (paid credits, commercial use) and rigged/animated in Blender by
    // GameAssets/Tripo/scripts/rig_animate.py: the mole alien player and two monsters. Each FBX carries its
    // clips as takes; this sets the importer up (generic rig, looping clips, no imported materials), builds an
    // Animator Controller with one state per clip and spawns the model with a point-filtered PS1 material.
    public static partial class ElecMolePrototypeSetup
    {
        private const string CharacterDir = "Assets/_Game/Art/Characters";

        private static string CharacterFbx(string name) => $"{CharacterDir}/{name}/{name}.fbx";

        private static void PrepareCharacter(string name, params string[] oneShots) => PrepareCharacter(name, 256, oneShots);

        // textureSize: the albedo's import size (point filtered, PS1 look). The player's v2 model keeps 512.
        private static void PrepareCharacter(string name, int textureSize, params string[] oneShots)
        {
            var path = CharacterFbx(name);
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) return;
            var changed = false;
            if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; changed = true; }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (!importer.importAnimation) { importer.importAnimation = true; changed = true; }
            // Always rebuild the clip list from the file's takes (a re-export can change clip lengths).
            var clips = importer.defaultClipAnimations.ToArray();
            var old = importer.clipAnimations;
            if (old.Length != clips.Length) changed = true;
            else for (var i = 0; i < old.Length; i++)
                if (!Mathf.Approximately(old[i].lastFrame, clips[i].lastFrame) || !Mathf.Approximately(old[i].firstFrame, clips[i].firstFrame)) changed = true;
            foreach (var clip in clips)
            {
                var shortName = clip.name.Contains("|") ? clip.name.Substring(clip.name.LastIndexOf('|') + 1) : clip.name;
                var loop = !oneShots.Contains(shortName);
                if (clip.name != shortName || clip.loopTime != loop || !clip.lockRootRotation)
                {
                    clip.name = shortName;
                    clip.loopTime = loop;
                    clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                    changed = true;
                }
            }
            if (changed)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }

            var texPath = $"{CharacterDir}/{name}/{name}_Albedo.png";
            if (AssetImporter.GetAtPath(texPath) is TextureImporter tex &&
                (tex.filterMode != FilterMode.Point || tex.maxTextureSize != textureSize || tex.mipmapEnabled))
            {
                tex.filterMode = FilterMode.Point;
                tex.maxTextureSize = textureSize;
                tex.mipmapEnabled = false;
                tex.textureCompression = TextureImporterCompression.Uncompressed;
                tex.SaveAndReimport();
            }
        }

        private static AnimationClip[] CharacterClips(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(CharacterFbx(name)).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();

        private static RuntimeAnimatorController CharacterController(string name)
        {
            var path = $"{CharacterDir}/{name}/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            AnimatorState idle = null;
            foreach (var clip in CharacterClips(name))
            {
                var state = machine.AddState(clip.name);
                state.motion = clip;
                if (clip.name == "Idle") idle = state;
            }
            if (idle != null) machine.defaultState = idle;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static Material CharacterMaterial(string name, Color tint)
        {
            var material = Mat("Char_" + name, tint, tex: AssetDatabase.LoadAssetAtPath<Texture2D>($"{CharacterDir}/{name}/{name}_Albedo.png"));
            material.SetFloat("_Smoothness", 0.12f);
            return material;
        }

        // Instantiates the rigged model (feet at the parent's origin, facing +Z) with its animator.
        private static GameObject SpawnCharacter(Transform parent, string name, Color tint, Transform motionRoot, out RigAnimator rig)
        {
            rig = null;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFbx(name));
            if (source == null)
            {
                Debug.LogWarning($"[ElecMole] Missing character model {name}");
                return null;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            var material = CharacterMaterial(name, tint);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = CharacterController(name);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig = instance.AddComponent<RigAnimator>();
            rig.Animator = animator;
            rig.MotionRoot = motionRoot;
            return instance;
        }

        private static Transform[] Bones(GameObject model, params string[] names)
        {
            var all = model.GetComponentsInChildren<Transform>(true);
            return names.Select(n => all.FirstOrDefault(t => t.name == n)).Where(t => t != null).ToArray();
        }

        private static Material BlushMaterial()
        {
            const string texPath = CharacterDir + "/MoleAlien/Blush.asset";
            // a soft oval, a bit wider than tall, fading out smoothly into the skin (painted on it: ElecMoleBlush)
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var created = tex == null || tex.width != 64;
            if (created) tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "Blush" };
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                var d = new Vector2((x - 31.5f) / 31.5f, (y - 31.5f) / 22f).magnitude;
                var a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, d));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * 0.8f));
            }
            tex.Apply();
            if (created)
            {
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) != null) AssetDatabase.DeleteAsset(texPath);
                AssetDatabase.CreateAsset(tex, texPath);
            }
            EditorUtility.SetDirty(tex);
            var path = MaterialDir + "/MoleBlush.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            // lit like the skin it is painted on, not a flat sticker
            if (material.shader.name != "Universal Render Pipeline/Lit") material.shader = Shader.Find("Universal Render Pipeline/Lit");
            material.SetFloat("_Smoothness", 0.15f);
            material.SetFloat("_Surface", 1f); // transparent
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetTexture("_BaseMap", tex);
            material.SetColor("_BaseColor", new Color(1f, 0.45f, 0.55f, 0.75f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void PrepareCharacters()
        {
            PrepareCharacter("MoleAlien", 512, MoleOneShots); // v2 model (2026-11-30): more painted detail than the monsters
            PrepareCharacter("TvWalker", TvOneShots);
            PrepareCharacter("FanCrawler");
            PrepareCharacter("ClockSpider");
            foreach (var name in NewCreatures) PrepareCharacter(name);
        }
    }
}
