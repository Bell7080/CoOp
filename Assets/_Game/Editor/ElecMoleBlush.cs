using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // The mole's cheek blush, painted on its own skin. The FBX has two flat blush cards standing in front of the
    // cheeks (paint_mole.py); a card shows its edges and floats off the curved face. Here each card is replaced by
    // the face's own triangles under it: the same vertices, nudged a hair out along the normal, with the same bone
    // weights, so the blush lies on the skin and bends with it in every pose. Its UVs are the card's projection, so
    // the soft pink oval (Blush.asset) sits where the card's did, and it is lit like the skin around it.
    public static partial class ElecMolePrototypeSetup
    {
        private const string BlushMeshPath = CharacterDir + "/MoleAlien/MoleBlushSkinned.asset";
        private const float BlushLift = 0.0008f;   // metres out from the skin, so the two never fight for a pixel

        private static void PaintBlushOnSkin(GameObject model)
        {
            SkinnedMeshRenderer body = null, blush = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "MoleAlien") body = r;
                if (r.name == "MoleBlush") blush = r;
            }
            if (body == null || blush == null || body.sharedMesh == null || blush.sharedMesh == null) return;
            // the cards (the FBX's own mesh, not an earlier build of this one)
            var cards = blush.sharedMesh.name == "MoleBlushSkinned" ? null : blush.sharedMesh;
            if (cards == null) { Debug.LogWarning("[ElecMole] blush already painted on the skin"); return; }

            var source = body.sharedMesh;
            var verts = source.vertices;
            var normals = source.normals;
            var weights = source.boneWeights;
            var toBody = body.transform.worldToLocalMatrix * blush.transform.localToWorldMatrix;
            var corners = new List<Vector3>();
            foreach (var v in cards.vertices) corners.Add(toBody.MultiplyPoint3x4(v));

            // per cheek: the card's centre, its across and up directions on the face, and its half sizes
            var cheeks = new List<(Vector3 c, Vector3 u, Vector3 v, float ru, float rv)>();
            foreach (var side in new[] { -1f, 1f })
            {
                var pts = corners.FindAll(p => Mathf.Sign(p.x) == side);
                if (pts.Count == 0) continue;
                var c = Vector3.zero;
                foreach (var p in pts) c += p;
                c /= pts.Count;
                var nearest = 0;
                for (var i = 1; i < verts.Length; i++)
                    if ((verts[i] - c).sqrMagnitude < (verts[nearest] - c).sqrMagnitude) nearest = i;
                var n = normals[nearest].normalized;
                var u = Vector3.Cross(n, Vector3.forward).normalized;   // the model's up is +Z
                var v = Vector3.Cross(u, n).normalized;
                float ru = 0f, rv = 0f;
                foreach (var p in pts) { ru = Mathf.Max(ru, Mathf.Abs(Vector3.Dot(p - c, u))); rv = Mathf.Max(rv, Mathf.Abs(Vector3.Dot(p - c, v))); }
                cheeks.Add((c, u, v, ru, rv));
            }

            // every face triangle under a card (all three corners inside it, facing the same way)
            var map = new Dictionary<int, int>();
            var outV = new List<Vector3>(); var outN = new List<Vector3>(); var outW = new List<BoneWeight>(); var outUV = new List<Vector2>();
            var tris = new List<int>();
            int Add(int i, (Vector3 c, Vector3 u, Vector3 v, float ru, float rv) k)
            {
                if (map.TryGetValue(i, out var j)) return j;
                j = outV.Count;
                map[i] = j;
                outV.Add(verts[i] + normals[i] * BlushLift);
                outN.Add(normals[i]);
                outW.Add(weights[i]);
                var d = verts[i] - k.c;
                outUV.Add(new Vector2(0.5f + 0.5f * Vector3.Dot(d, k.u) / k.ru, 0.5f + 0.5f * Vector3.Dot(d, k.v) / k.rv));
                return j;
            }
            // a face triangle is under a card when its middle is on the card, facing out the card's way
            bool Under(int[] t, int i, (Vector3 c, Vector3 u, Vector3 v, float ru, float rv) k)
            {
                var n = Vector3.Cross(k.v, k.u);   // the face normal at the card (u = n x up, v = u x n)
                var m = (verts[t[i]] + verts[t[i + 1]] + verts[t[i + 2]]) / 3f - k.c;
                if (Mathf.Abs(Vector3.Dot(m, n)) > 0.08f || Vector3.Dot((normals[t[i]] + normals[t[i + 1]] + normals[t[i + 2]]).normalized, n) < 0.3f) return false;
                return Mathf.Abs(Vector3.Dot(m, k.u)) <= k.ru * 1.1f && Mathf.Abs(Vector3.Dot(m, k.v)) <= k.rv * 1.1f;
            }
            foreach (var k in cheeks)
            {
                map.Clear();
                for (var sub = 0; sub < source.subMeshCount; sub++)
                {
                    var t = source.GetTriangles(sub);
                    for (var i = 0; i < t.Length; i += 3)
                        if (Under(t, i, k)) { tris.Add(Add(t[i], k)); tris.Add(Add(t[i + 1], k)); tris.Add(Add(t[i + 2], k)); }
                }
            }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BlushMeshPath);
            var created = mesh == null;
            if (created) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "MoleBlushSkinned";
            mesh.SetVertices(outV);
            mesh.SetNormals(outN);
            mesh.SetUVs(0, outUV);
            mesh.boneWeights = outW.ToArray();
            mesh.bindposes = source.bindposes;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, BlushMeshPath);
            EditorUtility.SetDirty(mesh);

            blush.sharedMesh = mesh;
            blush.bones = body.bones;
            blush.rootBone = body.rootBone;
            blush.localBounds = body.localBounds;
            blush.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
            Debug.Log($"[ElecMole] MoleBlush: {tris.Count / 3} face triangles under the two cheeks, {outV.Count} vertices");
        }
    }
}
