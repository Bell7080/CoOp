using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // The nose as its owner sees it drawn out (MoleOwnNose). Its closed root end (WeldNose) hangs on many of its
    // segments: drawn out it becomes a long strip of the nose's underside, lit by normals that still face backward -
    // teeth of light and shade right before the eye. This is the same mesh with the normals it has stretched out straight.
    // Only drawn, never a hitbox. Made with the weld; by hand after the nose changed: CoOp/Characters/Bake own nose.
    public static partial class ElecMolePrototypeSetup
    {
        private const string OwnNosePath = "Assets/_Game/Resources/MoleNoseOwn.asset";

        [MenuItem("CoOp/Characters/Bake own nose")]
        public static void BakeOwnNose()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Characters/MoleAlien/MoleAlien.fbx");
            var welded = AssetDatabase.LoadAssetAtPath<Mesh>(WeldedNosePath);
            var nose = model != null ? model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "MoleNose") : null;
            if (nose == null || welded == null) { Debug.LogError("[ElecMole] own nose: no nose to bake"); return; }
            BakeOwnNose(welded, nose.bones);
        }

        private static void BakeOwnNose(Mesh welded, Transform[] bones)
        {
            var mesh = Object.Instantiate(welded);
            mesh.name = "MoleNoseOwn";
            var readable = new SerializedObject(mesh);
            readable.FindProperty("m_IsReadable").boolValue = true;
            readable.ApplyModifiedPropertiesWithoutUndo();
            var segments = bones.Where(b => b != null && b.name.StartsWith("NoseSeg")).OrderBy(b => b.name).ToList();
            const float step = 0.13f; // about the length of a segment of the stretched nose
            var bind = mesh.bindposes;
            var straight = new Matrix4x4[bones.Length];
            for (var b = 0; b < bones.Length; b++)
            {
                var k = Mathf.Max(0, segments.IndexOf(bones[b]));
                straight[b] = Matrix4x4.TRS(new Vector3(0f, k * step, 0f), Quaternion.identity, Vector3.one * segments[0].lossyScale.x) * bind[b];
            }
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var pose = new Matrix4x4[vertices.Length];
            var at = new Vector3[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var w = weights[i];
                var m = new Matrix4x4();
                for (var e = 0; e < 16; e++)
                    m[e] = straight[w.boneIndex0][e] * w.weight0 + straight[w.boneIndex1][e] * w.weight1
                         + straight[w.boneIndex2][e] * w.weight2 + straight[w.boneIndex3][e] * w.weight3;
                pose[i] = m;
                at[i] = m.MultiplyPoint3x4(vertices[i]);
            }
            // (vertices in one place share theirs: no seams)
            static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 20000f);
            var sums = new Dictionary<Vector3Int, Vector3>();
            var triangles = mesh.triangles;
            for (var t = 0; t < triangles.Length; t += 3)
            {
                var face = Vector3.Cross(at[triangles[t + 1]] - at[triangles[t]], at[triangles[t + 2]] - at[triangles[t]]);
                for (var c = 0; c < 3; c++)
                {
                    var key = Key(vertices[triangles[t + c]]);
                    sums[key] = sums.TryGetValue(key, out var sum) ? sum + face : face;
                }
            }
            var normals = mesh.normals;
            for (var i = 0; i < normals.Length; i++)
                if (sums.TryGetValue(Key(vertices[i]), out var sum) && sum.sqrMagnitude > 0f)
                    normals[i] = pose[i].inverse.MultiplyVector(sum.normalized).normalized;
            mesh.normals = normals;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(OwnNosePath);
            if (old != null) { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); }
            else AssetDatabase.CreateAsset(mesh, OwnNosePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ElecMole] own nose: {normals.Length} vertices, {segments.Count} segments");
        }
    }
}
