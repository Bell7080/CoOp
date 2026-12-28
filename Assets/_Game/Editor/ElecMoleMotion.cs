using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // The player mole's clips (tools/blender/make_mole_motion.py). A new export changes only the clips and the skin
    // texture, never the mesh or the bones, so the player prefab, its welded meshes, its hulls and its network identity
    // stay as they are: "Refresh mole motion" imports the clips and puts them into the existing animator controller.
    public static partial class ElecMolePrototypeSetup
    {
        private static readonly string[] MoleOneShots = { "Jump", "Land", "Climb", "Revive" };
        private static readonly string[] MoleClips = { "Idle", "Walk", "Run", "Crouch", "CrouchWalk", "Jump", "Fall", "Land", "Hang", "Climb", "Revive" };

        [MenuItem("CoOp/Setup/Refresh mole motion")]
        public static string RefreshMoleMotion()
        {
            AssetDatabase.ImportAsset(CharacterFbx("MoleAlien"), ImportAssetOptions.ForceUpdate);
            PrepareCharacter("MoleAlien", 512, MoleOneShots);
            var clips = CharacterClips("MoleAlien");
            var missing = MoleClips.Where(n => clips.All(c => c.name != n)).ToArray();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{CharacterDir}/MoleAlien/MoleAlien.controller");
            if (controller == null) return "[ElecMole] no MoleAlien.controller";
            // the same asset, so the prefab keeps pointing at it
            var machine = controller.layers[0].stateMachine;
            foreach (var clip in clips)
            {
                var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == clip.name) ?? machine.AddState(clip.name);
                state.motion = clip;
                if (clip.name == "Idle") machine.defaultState = state;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            var report = $"[ElecMole] mole motion: {string.Join(", ", clips.Select(c => $"{c.name} {c.length:0.00}s{(c.isLooping ? " loop" : "")}"))}"
                + (missing.Length > 0 ? $"; MISSING {string.Join(", ", missing)}" : "");
            Debug.Log(report);
            return report;
        }
    }
}
