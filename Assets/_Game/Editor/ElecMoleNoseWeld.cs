using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // The mole's nose is its own mesh (MoleNose, cut off the body by tools/blender/paint_mole.py so it can be
    // tinted and stretched). Where it was cut, the two meshes met only by position: their vertices there had
    // different skin weights and normals, so the joint tore open a little when the nose moved or stretched and
    // showed a shading line and the outline's black inside ("the nose looks subtly broken"); and in first person,
    // where only the nose is drawn, its open end showed as a cross-section.
    // Here, at build time, the two are welded: the body's vertices on the cut take the nose's skin weights, both
    // sides share one averaged normal, and the nose's open end gets a skin-coloured, slightly domed cap (inside
    // the head, so only the owner's first-person view can ever see it). Saved as mesh assets next to the model.
    public static partial class ElecMolePrototypeSetup
    {
        private const string WeldedBodyPath = "Assets/_Game/Art/Characters/MoleAlien/MoleBodyWelded.asset";
        private const string WeldedNosePath = "Assets/_Game/Art/Characters/MoleAlien/MoleNoseWelded.asset";
        private static Mesh weldedBody, weldedNose;

        private static void WeldNose(Transform model)
        {
            SkinnedMeshRenderer body = null, nose = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "MoleAlien") body = r;
                if (r.name == "MoleNose") nose = r;
            }
            if (body == null || nose == null || body.sharedMesh == null || nose.sharedMesh == null) return;
            if (weldedBody == null || weldedNose == null) BuildWeld(body, nose);
            if (weldedBody == null || weldedNose == null) return;
            body.sharedMesh = weldedBody;
            nose.sharedMesh = weldedNose;
        }

        private static Vector3Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x * 20000f), Mathf.RoundToInt(p.y * 20000f), Mathf.RoundToInt(p.z * 20000f));

        private static void BuildWeld(SkinnedMeshRenderer bodyR, SkinnedMeshRenderer noseR)
        {
            // the FBX meshes, not an earlier weld
            var bodySrc = bodyR.sharedMesh.name.Contains("Welded") ? null : bodyR.sharedMesh;
            var noseSrc = noseR.sharedMesh.name.Contains("Welded") ? null : noseR.sharedMesh;
            if (bodySrc == null || noseSrc == null) { Debug.LogWarning("[ElecMole] nose weld: model already welded"); return; }
            var body = Object.Instantiate(bodySrc);
            var nose = Object.Instantiate(noseSrc);
            body.name = "MoleBodyWelded";
            nose.name = "MoleNoseWelded";

            // both meshes in the model's space (rest pose)
            var toBody = bodyR.transform.worldToLocalMatrix * noseR.transform.localToWorldMatrix;
            var bv = body.vertices; var nv = nose.vertices;
            var bn = body.normals; var nn = nose.normals;
            var bw = body.boneWeights; var nw = nose.boneWeights;
            var nuv = nose.uv;
            var nvInBody = nv.Select(p => toBody.MultiplyPoint3x4(p)).ToArray();

            // nose vertices by position (UV seams duplicate them), and its open edges
            var noseIds = new Dictionary<Vector3Int, int>();
            var idOf = new int[nv.Length];
            for (var i = 0; i < nv.Length; i++)
            {
                var k = Key(nvInBody[i]);
                if (!noseIds.TryGetValue(k, out var id)) { id = noseIds.Count; noseIds[k] = id; }
                idOf[i] = id;
            }
            var edges = new Dictionary<(int, int), int>();
            for (var sub = 0; sub < nose.subMeshCount; sub++)
            {
                var t = nose.GetTriangles(sub);
                for (var i = 0; i < t.Length; i += 3)
                    for (var e = 0; e < 3; e++)
                    {
                        int a = idOf[t[i + e]], b = idOf[t[i + (e + 1) % 3]];
                        var key = a < b ? (a, b) : (b, a);
                        edges[key] = edges.TryGetValue(key, out var c) ? c + 1 : 1;
                    }
            }
            var open = edges.Where(e => e.Value == 1).Select(e => e.Key).ToList();
            var rim = new HashSet<int>();
            foreach (var (a, b) in open) { rim.Add(a); rim.Add(b); }

            // bone indices: nose -> body
            var bodyBones = bodyR.bones.ToList();
            var map = noseR.bones.Select(b => bodyBones.IndexOf(b)).ToArray();
            BoneWeight ToBody(BoneWeight w)
            {
                int M(int i) => i >= 0 && i < map.Length && map[i] >= 0 ? map[i] : 0;
                var o = w;
                o.boneIndex0 = M(w.boneIndex0); o.boneIndex1 = M(w.boneIndex1); o.boneIndex2 = M(w.boneIndex2); o.boneIndex3 = M(w.boneIndex3);
                // a nose bone missing from the body's skeleton list: drop that weight
                if (map.Length > w.boneIndex0 && map[w.boneIndex0] < 0) o.weight0 = 0f;
                if (map.Length > w.boneIndex1 && map[w.boneIndex1] < 0) o.weight1 = 0f;
                if (map.Length > w.boneIndex2 && map[w.boneIndex2] < 0) o.weight2 = 0f;
                if (map.Length > w.boneIndex3 && map[w.boneIndex3] < 0) o.weight3 = 0f;
                var sum = o.weight0 + o.weight1 + o.weight2 + o.weight3;
                if (sum > 1e-5f) { o.weight0 /= sum; o.weight1 /= sum; o.weight2 /= sum; o.weight3 /= sum; }
                return o;
            }

            // body vertices sitting on the nose's rim (nearest rim point within half a millimetre): the nose's
            // weights, and one normal shared by every vertex at that point
            var rimIds = rim.ToList();
            var rimVertex = new Dictionary<int, int>();
            for (var i = 0; i < nv.Length; i++) if (rim.Contains(idOf[i]) && !rimVertex.ContainsKey(idOf[i])) rimVertex[idOf[i]] = i;
            var bodyRim = new Dictionary<int, int>(); // body vertex -> rim id
            for (var i = 0; i < bv.Length; i++)
            {
                var best = 0.0005f * 0.0005f;
                var hit = -1;
                foreach (var id in rimIds)
                {
                    var d = (nvInBody[rimVertex[id]] - bv[i]).sqrMagnitude;
                    if (d < best) { best = d; hit = id; }
                }
                if (hit >= 0) bodyRim[i] = hit;
            }
            var normalSum = new Dictionary<int, Vector3>();
            void AddNormal(int id, Vector3 n) => normalSum[id] = (normalSum.TryGetValue(id, out var s) ? s : Vector3.zero) + n;
            foreach (var pair in bodyRim)
            {
                bw[pair.Key] = ToBody(nw[rimVertex[pair.Value]]);
                AddNormal(pair.Value, bn[pair.Key]);
            }
            var welded = bodyRim.Count;
            var weldedRim = bodyRim.Values.Distinct().Count();
            for (var i = 0; i < nv.Length; i++)
                if (rim.Contains(idOf[i])) AddNormal(idOf[i], toBody.MultiplyVector(nn[i]).normalized);
            foreach (var pair in bodyRim) bn[pair.Key] = normalSum[pair.Value].normalized;
            var fromBody = toBody.inverse;
            for (var i = 0; i < nv.Length; i++)
                if (rim.Contains(idOf[i]) && bodyRim.ContainsValue(idOf[i])) nn[i] = fromBody.MultiplyVector(normalSum[idOf[i]]).normalized;

            // the open end(s): ordered loops of rim positions; the biggest is where the nose leaves the face
            var next = new Dictionary<int, List<int>>();
            foreach (var (a, b) in open)
            {
                if (!next.ContainsKey(a)) next[a] = new List<int>();
                if (!next.ContainsKey(b)) next[b] = new List<int>();
                next[a].Add(b); next[b].Add(a);
            }
            var loops = new List<List<int>>();
            var seen = new HashSet<int>();
            foreach (var startId in next.Keys)
            {
                if (seen.Contains(startId)) continue;
                var loop = new List<int>();
                int prev = -1, cur = startId;
                while (cur >= 0 && seen.Add(cur))
                {
                    loop.Add(cur);
                    var step = next[cur].FirstOrDefault(x => x != prev && !seen.Contains(x));
                    prev = cur;
                    cur = next[cur].Any(x => x != prev && !seen.Contains(x)) ? step : -1;
                }
                loops.Add(loop);
            }
            var vertexOf = new Dictionary<int, int>();
            for (var i = 0; i < nv.Length; i++) if (!vertexOf.ContainsKey(idOf[i])) vertexOf[idOf[i]] = i;
            foreach (var l in loops)
            {
                var c0 = l.Aggregate(Vector3.zero, (s2, id) => s2 + nvInBody[vertexOf[id]]) / l.Count;
                var r0 = l.Average(id => (nvInBody[vertexOf[id]] - c0).magnitude);
                Debug.Log($"[ElecMole] nose rim loop: {l.Count} points, centre {c0.x:F3},{c0.y:F3},{c0.z:F3} radius {r0:F3}");
            }
            var capped = 0;
            var verts = nv.ToList(); var norms = nn.ToList(); var uvs = nuv.ToList(); var weights = nw.ToList();
            var tris0 = nose.GetTriangles(0).ToList();
            var noseMid = nv.Aggregate(Vector3.zero, (s2, p) => s2 + p) / nv.Length;
            // every open end is closed: the root (where the nose leaves the face, seen from inside the head in
            // first person) and the small holes the body's snout used to fill
            foreach (var loop in loops)
            {
                if (loop.Count < 3) continue;
                var ring = loop.Select(id => vertexOf[id]).ToList();
                var centre = ring.Aggregate(Vector3.zero, (s2, i) => s2 + nv[i]) / ring.Count;
                var radius = ring.Average(i => (nv[i] - centre).magnitude);
                var capNormal = (centre - noseMid).normalized; // out of the nose
                // one skin sample for the whole cap (the ring's UVs straddle texture islands: their average
                // lands anywhere in the atlas)
                var uvMid = BrightestUv(ring.Select(i => nuv[i]));
                var sum = new Dictionary<int, float>();
                foreach (var i in ring)
                {
                    var w = nw[i];
                    void Acc(int bone, float x) { if (x > 0f) sum[bone] = (sum.TryGetValue(bone, out var y) ? y : 0f) + x; }
                    Acc(w.boneIndex0, w.weight0); Acc(w.boneIndex1, w.weight1); Acc(w.boneIndex2, w.weight2); Acc(w.boneIndex3, w.weight3);
                }
                var top = sum.OrderByDescending(p => p.Value).Take(4).ToList();
                var total = top.Sum(p => p.Value);
                var cw = new BoneWeight();
                if (top.Count > 0) { cw.boneIndex0 = top[0].Key; cw.weight0 = top[0].Value / total; }
                if (top.Count > 1) { cw.boneIndex1 = top[1].Key; cw.weight1 = top[1].Value / total; }
                if (top.Count > 2) { cw.boneIndex2 = top[2].Key; cw.weight2 = top[2].Value / total; }
                if (top.Count > 3) { cw.boneIndex3 = top[3].Key; cw.weight3 = top[3].Value / total; }
                var c = verts.Count;
                verts.Add(centre + capNormal * radius * 0.1f); norms.Add(capNormal); uvs.Add(uvMid); weights.Add(cw);
                var first = verts.Count;
                foreach (var i in ring)
                {
                    verts.Add(nv[i]);
                    norms.Add(capNormal); // one flat, evenly lit skin disc
                    uvs.Add(uvMid);
                    weights.Add(nw[i]);
                }
                for (var k = 0; k < ring.Count; k++)
                {
                    int a = first + k, b = first + (k + 1) % ring.Count;
                    var n = Vector3.Cross(verts[a] - verts[c], verts[b] - verts[c]);
                    if (Vector3.Dot(n, capNormal) >= 0f) { tris0.Add(c); tris0.Add(a); tris0.Add(b); }
                    else { tris0.Add(c); tris0.Add(b); tris0.Add(a); }
                }
                capped++;
            }
            body.boneWeights = bw;
            body.normals = bn;
            var tangents = nose.tangents.ToList();
            nose.SetVertices(verts);
            if (tangents.Count > 0)
            {
                while (tangents.Count < verts.Count) tangents.Add(new Vector4(1f, 0f, 0f, 1f));
                nose.SetTangents(tangents);
            }
            nose.SetNormals(norms);
            nose.SetUVs(0, uvs);
            nose.boneWeights = weights.ToArray();
            nose.SetTriangles(tris0, 0);
            nose.RecalculateBounds();
            Debug.Log($"[ElecMole] nose weld: rim {rim.Count} points in {loops.Count} loop(s); {welded} body vertices on {weldedRim} of them welded; {capped} caps");

            Save(ref body, WeldedBodyPath);
            Save(ref nose, WeldedNosePath);
            BakeOwnNose(nose, noseR.bones);
            weldedBody = body;
            weldedNose = nose;
        }

        // The skin colour for a cap: the brightest texel under the rim (the painted nose darkens in stripes and
        // toward the tip; a dark sample made the cap a black blot).
        private static Vector2 BrightestUv(IEnumerable<Vector2> uvs)
        {
            var list = uvs.ToList();
            var path = CharacterDir + "/MoleAlien/MoleAlien_Albedo.png";
            var tex = new Texture2D(2, 2);
            if (!System.IO.File.Exists(path) || !tex.LoadImage(System.IO.File.ReadAllBytes(path))) { Object.DestroyImmediate(tex); return list[0]; }
            var best = list[0];
            var lum = -1f;
            foreach (var uv in list)
            {
                var c = tex.GetPixelBilinear(uv.x, uv.y);
                var l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                if (l > lum) { lum = l; best = uv; }
            }
            Object.DestroyImmediate(tex);
            return best;
        }

        private static void Save(ref Mesh mesh, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }
    }
}
