using System.Linq;
using CoOpHorror.Gameplay;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // The TV walker's model (tools/blender/make_tvwalker.py): its clips, its two materials (the set, and the glass that
    // shows TvFace.png) and how its feet keep up with the floor. "Refresh TV walker" puts a re-exported model into the
    // existing creature prefab, whose network identity stays as it is.
    public static partial class ElecMolePrototypeSetup
    {
        private static readonly string[] TvOneShots = { "Notice", "Windup", "Attack", "Crash", "Leap", "Land", "Peek", "Kick", "Die" };

        private static void SetUpTvRig(RigAnimator rig)
        {
            rig.MoveState = "Walk";
            rig.FastState = "Chase";
            rig.AttackState = "Attack";
            rig.AttackLead = 0.3f;               // knocking on things: straight to the blow
            rig.FastSpeed = 99f;
            rig.ClipSpeedPerMetre = 0.8f;        // 1.0 m per walk cycle of 0.8 s
            rig.FastClipSpeedPerMetre = 0.23f;   // about 2.3 m of ground per run cycle of 0.54 s (measured)
            rig.StepsPerCycle = 2;
            rig.StepVolume = 0.45f;
            var glass = FxMaterial("TvFace", "TvFace", false, new Vector2(1f / 8f, 1f / 4f));
            foreach (var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null || renderer.sharedMesh.subMeshCount < 2) continue;
                var materials = renderer.sharedMaterials;
                materials[1] = glass;            // 0: the set, 1: the glass
                renderer.sharedMaterials = materials;
            }
        }

        [MenuItem("CoOp/Setup/Refresh TV walker")]
        public static string RefreshTvWalker()
        {
            PrepareCharacter("TvWalker", TvOneShots);
            var path = $"{KitNetDir}/Creature_TvWalker.prefab";
            var before = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<NetworkObject>().PrefabIdHash;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var visual = root.transform.Find("Visual");
                foreach (var old in visual.Cast<Transform>().ToArray()) Object.DestroyImmediate(old.gameObject);
                if (SpawnCharacter(visual, "TvWalker", Color.white, root.transform, out var rig) == null) return "no model";
                SetUpTvRig(rig);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            ElecMoleHitboxes.BakeSkinned(prefab.GetComponentInChildren<SkinnedMeshRenderer>(true));
            AssetDatabase.SaveAssets();
            var after = prefab.GetComponent<NetworkObject>().PrefabIdHash;
            var report = $"[ElecMole] TV walker refreshed, network id {before} -> {after}{(before == after ? "" : " CHANGED")}";
            Debug.Log(report);
            return report;
        }
    }
}
