using System.Collections.Generic;
using System.Linq;
using CoOpHorror.Gameplay;
using CoOpHorror.Player;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // The dead mole as a lump of slime (2026-12-24, 우성: the body should be floppy like a slime). The mole's own
    // meshes (skin, eyes, nose, blush: same triangles, UVs and texture) are tipped on their back and melted: over
    // every spot of the floor the body is let down until its underside lies on the ground, what was thick stays a
    // dome, arms and feet run out flat, and the rim spreads in lobes. The result is saved as meshes of its own,
    // skinned to a flat set of jelly bones that Corpse wobbles. The bones only ever move (no squashed scales), so
    // the hulls cut from this mesh (HIGHEST RULE, AGENTS.md; ElecMoleHitboxes.BakeMelted) follow every wobble without
    // being cooked again.
    public static partial class ElecMolePrototypeSetup
    {
        private const float MeltTilt = 48f;       // degrees onto its back: the face looks up out of the lump
        private const float MeltHeight = 0.36f;   // of the lump, on the mole at its modelled size (then BodyScale)
        private const float MeltCell = 0.02f;
        private const int MeltCells = 110;
        private const float JellyInner = 0.24f, JellyOuter = 0.47f; // bone rings

        private static void MeltMole(GameObject root, Corpse corpse, GameObject source)
        {
            var mole = (GameObject)Object.Instantiate(source);
            try
            {
                mole.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                mole.transform.localScale = Vector3.one;
                WeldNose(mole.transform);
                PaintBlushOnSkin(mole);

                // every mesh as it stands, in the mole's own space (y up, z forward), tipped back
                var tilt = Quaternion.Euler(-MeltTilt, 0f, 0f);
                var parts = new List<(string name, Mesh mesh, Vector3[] at)>();
                var bounds = new Bounds();
                foreach (var smr in mole.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    var at = baked.vertices;
                    Object.DestroyImmediate(baked);
                    var m = smr.transform.localToWorldMatrix;
                    for (var i = 0; i < at.Length; i++)
                    {
                        at[i] = tilt * m.MultiplyPoint3x4(at[i]);
                        if (parts.Count == 0 && i == 0) bounds = new Bounds(at[i], Vector3.zero);
                        else bounds.Encapsulate(at[i]);
                    }
                    parts.Add((smr.name, smr.sharedMesh, at));
                }
                foreach (var part in parts)
                    for (var i = 0; i < part.at.Length; i++) part.at[i] -= new Vector3(bounds.center.x, 0f, bounds.center.z);

                var field = new MeltField(parts);
                Vector3? noseTip = null, noseRoot = null;
                foreach (var part in parts)
                {
                    var nose = part.name == "MoleNose";
                    for (var i = 0; i < part.at.Length; i++)
                    {
                        part.at[i] = field.Melt(part.at[i], nose) * FirstPersonController.BodyScale;
                        if (!nose) continue;
                        if (noseTip == null || part.at[i].z > noseTip.Value.z) noseTip = part.at[i];
                        if (noseRoot == null || part.at[i].z < noseRoot.Value.z) noseRoot = part.at[i];
                    }
                }
                var normals = MeltNormals(parts);

                var model = new GameObject("MoleMelted").transform;
                model.SetParent(root.transform, false);
                // the jelly bones: the middle, two rings, and the nose
                var bones = new List<Transform>();
                void Bone(string name, Vector3 at)
                {
                    var b = new GameObject(name).transform;
                    b.SetParent(model, false);
                    b.localPosition = at;
                    bones.Add(b);
                }
                Bone("Jelly00", new Vector3(0f, 0.12f, 0f));
                for (var i = 0; i < 6; i++) Bone($"Jelly{i + 1:00}", Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, 0.1f, JellyInner));
                for (var i = 0; i < 9; i++) Bone($"Jelly{i + 7:00}", Quaternion.Euler(0f, i * 40f + 20f, 0f) * new Vector3(0f, 0.04f, JellyOuter));
                if (!noseTip.HasValue) throw new System.InvalidOperationException("The mole has no nose (MoleNose)."); // (its bone is the last one)
                Bone("JellyNose", Vector3.Lerp(noseRoot.Value, noseTip.Value, 0.7f));
                var array = bones.ToArray();
                var binds = new Matrix4x4[array.Length];
                for (var i = 0; i < array.Length; i++) binds[i] = Matrix4x4.Translate(-array[i].localPosition);

                var skin = Mat("Char_MoleSlime", Color.white, tex: AssetDatabase.LoadAssetAtPath<Texture2D>($"{CharacterDir}/MoleAlien/MoleAlien_Albedo.png"));
                skin.SetFloat("_Smoothness", 0.82f);   // wet
                EditorUtility.SetDirty(skin);
                corpse.Model = model;
                corpse.Jelly = array;
                corpse.NoseFrom = noseRoot.Value.z;
                corpse.NoseTo = noseTip.Value.z;
                var rest = array.Select(b => b.localPosition).ToArray();
                for (var p = 0; p < parts.Count; p++)
                {
                    var (name, original, at) = parts[p];
                    var weights = new BoneWeight[at.Length];
                    for (var i = 0; i < at.Length; i++)
                    {
weights[i] = Corpse.JellyWeight(at[i], rest, name == "MoleNose" ? Corpse.NoseWay(at[i].z, corpse.NoseFrom, corpse.NoseTo) : 0f);
                    }
                    var melted = Object.Instantiate(original);
                    melted.name = name == "MoleAlien" ? "MoleBodyMelted" : name + "Melted";
                    melted.vertices = at;
                    melted.normals = normals[p];
                    melted.boneWeights = weights;
                    melted.bindposes = binds;
                    melted.RecalculateBounds();
                    melted.RecalculateTangents();
                    melted = Keep(melted, $"{CharacterDir}/MoleAlien/{melted.name}.asset");
                    var renderer = new GameObject(name).AddComponent<SkinnedMeshRenderer>();
                    renderer.transform.SetParent(model, false);
                    renderer.sharedMesh = melted;
                    renderer.bones = array;
                    renderer.rootBone = array[0];
                    renderer.updateWhenOffscreen = true;
                    renderer.sharedMaterial = name == "MoleBlush" ? BlushMaterial() : skin;
                    if (name == "MoleBlush") renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (name == "MoleAlien") corpse.BodyRenderer = renderer;
                    if (name == "MoleNose") corpse.HeadRenderer = renderer;
                }
            }
            finally { Object.DestroyImmediate(mole); }
        }

        // Saved over the asset that is already there, so whatever points at it still does.
        private static Mesh Keep(Mesh mesh, string path)
        {
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, saved);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(saved);
            return saved;
        }

        // Smooth normals of the melted shape, shared by every vertex on one spot (texture seams, the nose's weld).
        private static List<Vector3[]> MeltNormals(List<(string name, Mesh mesh, Vector3[] at)> parts)
        {
            // (by where the vertices were on the standing mole: melted flat, different spots may touch)
            var sum = new Dictionary<Vector3Int, Vector3>();
            var keys = new List<Vector3Int[]>();
            foreach (var (name, mesh, at) in parts)
            {
                var original = mesh.vertices;
                var key = new Vector3Int[at.Length];
                for (var i = 0; i < at.Length; i++) key[i] = name == "MoleBlush" ? Key(at[i]) : Key(original[i]);
                keys.Add(key);
                if (name == "MoleBlush") continue;
                var t = mesh.triangles;
                for (var i = 0; i < t.Length; i += 3)
                {
                    var n = Vector3.Cross(at[t[i + 1]] - at[t[i]], at[t[i + 2]] - at[t[i]]);
                    for (var k = 0; k < 3; k++) sum[key[t[i + k]]] = (sum.TryGetValue(key[t[i + k]], out var s) ? s : Vector3.zero) + n;
                }
            }
            var result = new List<Vector3[]>();
            for (var p = 0; p < parts.Count; p++)
            {
                var normals = new Vector3[parts[p].at.Length];
                if (parts[p].name == "MoleBlush")
                {
                    var t = parts[p].mesh.triangles;
                    for (var i = 0; i < t.Length; i += 3)
                    {
                        var n = Vector3.Cross(parts[p].at[t[i + 1]] - parts[p].at[t[i]], parts[p].at[t[i + 2]] - parts[p].at[t[i]]);
                        for (var k = 0; k < 3; k++) normals[t[i + k]] += n;
                    }
                    for (var i = 0; i < normals.Length; i++) normals[i] = normals[i].normalized;
                    // melted down, the thin film would sink into the skin it lies on: a hair out again
                    for (var i = 0; i < normals.Length; i++) parts[p].at[i] += normals[i] * BlushLift;
                }
                else
                    for (var i = 0; i < normals.Length; i++)
                        normals[i] = sum.TryGetValue(keys[p][i], out var n) && n.sqrMagnitude > 1e-16f ? n.normalized : Vector3.up;
                result.Add(normals);
            }
            return result;
        }

        // The underside and the top of the tipped mole over every cell of the floor (the nose left out: it lies on top).
        private sealed class MeltField
        {
            private readonly float[] low = new float[MeltCells * MeltCells], high = new float[MeltCells * MeltCells], thick = new float[MeltCells * MeltCells];
            private readonly float thickest;

            public MeltField(List<(string name, Mesh mesh, Vector3[] at)> parts)
            {
                const int n = MeltCells;
                for (var i = 0; i < low.Length; i++) { low[i] = 9f; high[i] = -9f; }
                foreach (var (name, mesh, at) in parts)
                {
                    if (name is "MoleNose" or "MoleBlush") continue;
                    var t = mesh.triangles;
                    for (var i = 0; i < t.Length; i += 3)
                        for (var u = 0; u <= 8; u++)
                            for (var v = 0; v <= 8 - u; v++)
                            {
                                var p = at[t[i]] + (at[t[i + 1]] - at[t[i]]) * (u / 8f) + (at[t[i + 2]] - at[t[i]]) * (v / 8f);
                                var c = Cell(p.x) * n + Cell(p.z);
                                low[c] = Mathf.Min(low[c], p.y);
                                high[c] = Mathf.Max(high[c], p.y);
                            }
                }
                var on = new bool[low.Length];
                for (var i = 0; i < on.Length; i++) on[i] = high[i] > -9f;
                // close the hole under the nose
                for (var k = 0; k < 6; k++) { Around(high, Mathf.Max); Around(low, Mathf.Min); }
                for (var k = 0; k < 5; k++) { Around(high, Mathf.Min); Around(low, Mathf.Max); }
                var empty = new bool[low.Length];
                var reach = new float[low.Length];
                for (var i = 0; i < on.Length; i++)
                {
                    empty[i] = high[i] < -8f || low[i] > 8f;
                    reach[i] = on[i] && !empty[i] ? high[i] - low[i] : 0f;
                }
                for (var k = 0; k < 5; k++) Around(reach, Mathf.Max);
                for (var i = 0; i < on.Length; i++) thick[i] = !empty[i] && (on[i] || reach[i] > 0.3f) ? Mathf.Max(0f, high[i] - low[i]) : 0f;
                // carry both surfaces outward, so sampling between cells never meets an empty one
                for (var k = 0; k < 12; k++)
                {
                    var filled = new List<(int cell, float low, float high)>();
                    for (var x = 1; x < n - 1; x++) for (var z = 1; z < n - 1; z++)
                    {
                        var c = x * n + z;
                        if (!empty[c]) continue;
                        float l = 0f, h = 0f;
                        var count = 0;
                        foreach (var o in new[] { c - n, c + n, c - 1, c + 1 }) if (!empty[o]) { l += low[o]; h += high[o]; count++; }
                        if (count > 0) filled.Add((c, l / count, h / count));
                    }
                    foreach (var (c, l, h) in filled) { low[c] = l; high[c] = h; empty[c] = false; }
                }
                for (var i = 0; i < empty.Length; i++) if (empty[i]) low[i] = high[i] = 0f;
                for (var k = 0; k < 3; k++) { Soften(low); Soften(high); }
                for (var k = 0; k < 4; k++) Soften(thick);
                foreach (var t in thick) thickest = Mathf.Max(thickest, t);
            }

            private static int Cell(float x) => Mathf.Clamp(Mathf.FloorToInt(x / MeltCell + MeltCells / 2f), 0, MeltCells - 1);

            private static void Around(float[] a, System.Func<float, float, float> pick)
            {
                const int n = MeltCells;
                var was = (float[])a.Clone();
                for (var x = 0; x < n; x++) for (var z = 0; z < n; z++)
                {
                    var c = x * n + z;
                    var v = was[c];
                    if (x > 0) v = pick(v, was[c - n]);
                    if (x < n - 1) v = pick(v, was[c + n]);
                    if (z > 0) v = pick(v, was[c - 1]);
                    if (z < n - 1) v = pick(v, was[c + 1]);
                    a[c] = v;
                }
            }

            private static void Soften(float[] a)
            {
                const int n = MeltCells;
                var was = (float[])a.Clone();
                for (var x = 0; x < n; x++) for (var z = 0; z < n; z++)
                {
                    var c = x * n + z;
                    a[c] = (was[x > 0 ? c - n : c] + was[x < n - 1 ? c + n : c] + was[z > 0 ? c - 1 : c] + was[z < n - 1 ? c + 1 : c] + 2f * was[c]) / 6f;
                }
            }

            private static float At(float[] a, float x, float z)
            {
                const int n = MeltCells;
                var fx = Mathf.Clamp(x / MeltCell + n / 2f - 0.5f, 0f, n - 1.001f);
                var fz = Mathf.Clamp(z / MeltCell + n / 2f - 0.5f, 0f, n - 1.001f);
                int i = (int)fx, j = (int)fz;
                var c = i * n + j;
                return Mathf.Lerp(Mathf.Lerp(a[c], a[c + n], fx - i), Mathf.Lerp(a[c + 1], a[c + n + 1], fx - i), fz - j);
            }

            public Vector3 Melt(Vector3 p, bool nose)
            {
                float bottom = At(low, p.x, p.z), top = At(high, p.x, p.z);
                var share = Mathf.Clamp01((p.y - bottom) / Mathf.Max(top - bottom, 0.05f));
                var dome = MeltHeight * Mathf.Pow(Mathf.Clamp01(At(thick, p.x, p.z) / thickest), 0.75f) + 0.012f;
                var y = share * dome + (nose ? Mathf.Clamp(p.y - top, 0f, 0.3f) * 0.4f : 0f); // (the nose lies on the lump)
                var r = new Vector2(p.x, p.z).magnitude;
                var a = Mathf.Atan2(p.z, p.x);
                var lobes = 1f + 0.35f * Mathf.Sin(3f * a + 0.6f) + 0.3f * Mathf.Sin(5f * a + 2.1f);
                var run = 1.12f + 0.22f * Mathf.Exp(-(y / 0.07f) * (y / 0.07f)) * Mathf.Clamp01(r / 0.35f) * lobes;
                return new Vector3(p.x * run, y, p.z * run * 0.95f);
            }
        }
    }
}
