using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Player
{
    // Optional 1-pixel black outline around a character (look test, 2026-11-30). Adds the CharacterOutline
    // shader (inverted hull, fixed pixel width) as an extra material on every opaque renderer under this
    // object, and takes it off again when switched off. One switch for every character: CharacterOutline.On
    // (remembered on this PC). Toggle it with F2, or the button in the F1 dev panel. To drop the look for good,
    // set DefaultOn to false (or remove the AddComponent line in PlayerAvatarVisual.Awake).
    public sealed class CharacterOutline : MonoBehaviour
    {
        public const bool DefaultOn = true;
        public const float WidthPixels = 1f;
        private const string PrefKey = "CoOp.CharacterOutline";

        private static readonly List<CharacterOutline> All = new();
        private static Material shared;
        private static bool? on;

        // Renderers left without a line (the owner's first-person arms: an open cut-out, the hull would show
        // its black inside at the shoulder cut).
        public Renderer Skip;

        private readonly List<Renderer> outlined = new();

        public static bool On
        {
            get
            {
                on ??= PlayerPrefs.GetInt(PrefKey, DefaultOn ? 1 : 0) != 0;
                return on.Value;
            }
            set
            {
                on = value;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                foreach (var outline in All) if (outline != null) outline.Apply();
            }
        }

        public static void Toggle() => On = !On;

        private static Material Material
        {
            get
            {
                if (shared != null) return shared;
                var shader = Resources.Load<Shader>("CharacterOutline");
                if (shader == null) return null;
                shared = new Material(shader) { name = "CharacterOutline (runtime)" };
                shared.SetColor("_OutlineColor", Color.black);
                shared.SetFloat("_WidthPx", WidthPixels);
                return shared;
            }
        }

        private void OnEnable()
        {
            All.Add(this);
            Apply();
        }

        private void OnDisable()
        {
            All.Remove(this);
            Remove();
        }

        // Call again if renderers under this object change.
        public void Apply()
        {
            Remove();
            if (!On || !isActiveAndEnabled || Material == null) return;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is not (MeshRenderer or SkinnedMeshRenderer) || r == Skip) continue;
                var mats = r.sharedMaterials;
                if (mats.Length == 0 || !AllOpaque(mats)) continue; // blush decals and other see-through parts
                var list = new List<Material>(mats) { Material };
                r.sharedMaterials = list.ToArray();
                outlined.Add(r);
            }
        }

        private void Remove()
        {
            foreach (var r in outlined)
            {
                if (r == null) continue;
                var list = new List<Material>(r.sharedMaterials);
                list.RemoveAll(m => m == shared);
                r.sharedMaterials = list.ToArray();
            }
            outlined.Clear();
        }

        private static bool AllOpaque(Material[] mats)
        {
            foreach (var m in mats)
                if (m == null || m == shared || m.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.AlphaTest + 50) return false;
            return true;
        }
    }
}
