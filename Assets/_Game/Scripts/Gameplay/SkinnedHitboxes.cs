using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // HIGHEST RULE (AGENTS.md, "hitboxes match the models exactly"): a skinned character or monster is hit and
    // bumped through one convex hull per bone, cut from its own skinned mesh: every vertex goes to the bone that
    // carries it (and to any other bone weighing on it, so bends overlap instead of opening gaps). Each hull sits on
    // a child of its bone, so it follows every animated pose, the stretching nose, squash and the death collapse,
    // and covers nothing the mesh does not. A renderer that is switched off (a dead player) switches its hulls off.
    // The hulls are baked per mesh into Resources/Hitboxes (CoOp/Hitboxes/Bake, so they also work for meshes
    // that are not readable in a build); without a matching bake they are cut live where the mesh can be read.
    [DisallowMultipleComponent]
    public sealed class SkinnedHitboxes : MonoBehaviour
    {
        public const string HullName = "Hitbox";
        public const float SharedWeight = 0.3f;   // a bone weighing at least this much on a vertex also wraps it

        // Renderers under these (default: this object) get hulls; anything else (first-person arms) does not.
        public Transform[] Sources;
        // Renderer names left out (flat decal quads inside a hull anyway).
        public string[] Exclude = { "MoleBlush" };

        public readonly List<MeshCollider> Hulls = new();
        private readonly List<Renderer> owners = new();
        private bool built;
        private bool trigger;

        public static SkinnedHitboxes Ensure(GameObject root, params Transform[] sources)
        {
            var h = root.GetComponent<SkinnedHitboxes>();
            if (h == null)
            {
                pendingSources = sources; // (Awake runs inside AddComponent)
                try { h = root.AddComponent<SkinnedHitboxes>(); }
                finally { pendingSources = null; }
            }
            if (!h.built && sources != null && sources.Length > 0) h.Sources = sources;
            h.Build();
            return h;
        }

        private static Transform[] pendingSources;

        private void Awake()
        {
            if ((Sources == null || Sources.Length == 0) && pendingSources != null && pendingSources.Length > 0) Sources = pendingSources;
            Build();
        }

        public void Build()
        {
            if (built) return;
            built = true;
            var roots = Sources != null && Sources.Length > 0 ? Sources : new[] { transform };
            foreach (var root in roots)
            {
                if (root == null) continue;
                foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh == null || System.Array.IndexOf(Exclude, smr.name) >= 0) continue;
                    AddHulls(smr);
                }
            }
        }

        private void AddHulls(SkinnedMeshRenderer smr)
        {
            var mesh = smr.sharedMesh;
            var bones = smr.bones;
            var set = Resources.Load<HullSet>(HullSet.ResourceKey(mesh));
            if (set != null && set.Matches(mesh))
            {
                foreach (var e in set.Hulls)
                {
                    var bone = FindBone(bones, e.Bone);
                    if (bone != null && e.Hull != null) Attach(bone, e.Hull, smr);
                }
                return;
            }
            if (!mesh.isReadable && !Application.isEditor)
            {
                Debug.LogError($"[Hitboxes] {mesh.name}: no baked hulls (CoOp/Hitboxes/Bake) and the mesh is not readable");
                return;
            }
            if (Application.isEditor && set != null) Debug.LogWarning($"[Hitboxes] {mesh.name}: baked hulls are out of date, cut live (run CoOp/Hitboxes/Bake)");
            foreach (var (bone, points) in BonePoints(smr))
            {
                var hull = HullMesh(points, bone.name);
                if (hull != null) Attach(bone, hull, smr);
            }
        }

        // The hulls cut from this renderer's mesh.
        public IEnumerable<MeshCollider> HullsOf(Renderer owner)
        {
            for (var i = 0; i < Hulls.Count; i++) if (owners[i] == owner) yield return Hulls[i];
        }

        private static Transform FindBone(Transform[] bones, string name)
        {
            foreach (var b in bones) if (b != null && b.name == name) return b;
            return null;
        }

        private void Attach(Transform bone, Mesh hull, Renderer owner)
        {
            var go = new GameObject(HullName);
            go.layer = gameObject.layer == 2 ? 0 : gameObject.layer; // (a player's root is on Ignore Raycast: its hulls are not)
            go.transform.SetParent(bone, false);
            var mc = go.AddComponent<MeshCollider>();
            mc.convex = true;
            mc.sharedMesh = hull;
            mc.isTrigger = trigger;
            Hulls.Add(mc);
            owners.Add(owner);
        }

        // Every vertex of the skinned mesh, in the space of each bone that carries it (bind pose).
        public static List<(Transform bone, List<Vector3> points)> BonePoints(SkinnedMeshRenderer smr)
        {
            var mesh = smr.sharedMesh;
            var bones = smr.bones;
            var binds = mesh.bindposes;
            var verts = mesh.vertices;
            var perVertex = mesh.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            var byBone = new Dictionary<int, List<Vector3>>();
            var w = 0;
            for (var v = 0; v < verts.Length; v++)
            {
                int n = perVertex[v], best = -1;
                var top = 0f;
                for (var k = 0; k < n; k++) if (weights[w + k].weight > top) { top = weights[w + k].weight; best = weights[w + k].boneIndex; }
                for (var k = 0; k < n; k++)
                {
                    var bw = weights[w + k];
                    if (bw.boneIndex != best && bw.weight < SharedWeight) continue;
                    if (bw.boneIndex < 0 || bw.boneIndex >= bones.Length || bones[bw.boneIndex] == null) continue;
                    if (!byBone.TryGetValue(bw.boneIndex, out var list)) byBone[bw.boneIndex] = list = new List<Vector3>();
                    list.Add(binds[bw.boneIndex].MultiplyPoint3x4(verts[v]));
                }
                w += n;
            }
            var result = new List<(Transform, List<Vector3>)>();
            foreach (var kv in byBone) result.Add((bones[kv.Key], kv.Value));
            return result;
        }

        // A mesh PhysX turns into the convex hull of these points (it only reads the vertices). Near-duplicate
        // points are merged; a flat set gets a hair of thickness so the hull can be cooked.
        // compact: keep only the hull's own corners (stored hulls); a throwaway probe hands PhysX every point.
        public static Mesh HullMesh(List<Vector3> points, string name, bool compact = true)
        {
            if (points == null || points.Count < 4) return null;
            var b = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) b.Encapsulate(p);
            var step = Mathf.Max(b.size.magnitude / 400f, 1e-5f);
            var seen = new HashSet<Vector3Int>();
            var unique = new List<Vector3>();
            foreach (var p in points)
                if (seen.Add(new Vector3Int(Mathf.RoundToInt(p.x / step), Mathf.RoundToInt(p.y / step), Mathf.RoundToInt(p.z / step)))) unique.Add(p);
            if (unique.Count < 4) return null;
            if (unique.Count > 300)
            {
                // very many points: merge on a coarser grid (a few millimetres) so the hull stays within PhysX's
                // polygon limit instead of being cut short
                var coarse = b.size.magnitude / 100f;
                seen.Clear();
                var fewer = new List<Vector3>();
                foreach (var p in unique)
                    if (seen.Add(new Vector3Int(Mathf.RoundToInt(p.x / coarse), Mathf.RoundToInt(p.y / coarse), Mathf.RoundToInt(p.z / coarse)))) fewer.Add(p);
                unique = fewer;
            }
            var thin = Mathf.Max(0.0005f, b.size.magnitude * 0.003f);
            // flat (in any direction) or on one line: PhysX cannot cook that, so give it a hair of thickness along
            // the principal directions it lacks
            var mean = Vector3.zero;
            foreach (var p in unique) mean += p;
            mean /= unique.Count;
            float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            var unit = 1f / Mathf.Max(b.size.magnitude, 1e-6f); // (in units of the size: tiny pieces stay well within float)
            foreach (var p in unique)
            {
                var d = (p - mean) * unit;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z; yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
            }
            Vector3 Mul(Vector3 v) => new Vector3(xx * v.x + xy * v.y + xz * v.z, xy * v.x + yy * v.y + yz * v.z, xz * v.x + yz * v.y + zz * v.z);
            var axis1 = new Vector3(1f, 0.7f, 0.4f).normalized;
            for (var i = 0; i < 40; i++) { var m = Mul(axis1); var len = m.magnitude; if (len < 1e-20f) break; axis1 = m / len; }
            var axis2 = Vector3.Cross(axis1, Mathf.Abs(axis1.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            for (var i = 0; i < 40; i++)
            {
                var m = Mul(axis2);
                m -= axis1 * Vector3.Dot(m, axis1);
                if (m.sqrMagnitude < 1e-30f) break;
                axis2 = m / Mathf.Sqrt(m.sqrMagnitude);
            }
            var axis3 = Vector3.Cross(axis1, axis2);
            axis3 /= Mathf.Max(axis3.magnitude, 1e-20f);
            float Width(Vector3 axis)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var p in unique) { var t = Vector3.Dot(p, axis); lo = Mathf.Min(lo, t); hi = Mathf.Max(hi, t); }
                return hi - lo;
            }
            var pads = new List<Vector3>();
            if (Width(axis3) < thin * 2f) pads.Add(axis3);
            if (Width(axis2) < thin * 2f) pads.Add(axis2);
            foreach (var pad in pads)
            {
                var count = unique.Count;
                for (var i = 0; i < count; i++) { unique.Add(unique[i] + pad * thin); unique[i] -= pad * thin; }
            }
            var mesh = new Mesh { name = "Hull_" + name };
            List<Vector3> hullVerts = null;
            List<int> hullTris = null;
            var ok = compact && ConvexHull(unique, out hullVerts, out hullTris);
            // PhysX keeps at most 255 faces: a rounder hull is merged onto a slightly coarser grid until it fits
            foreach (var div in new[] { 80f, 50f, 30f })
            {
                if (!ok || hullVerts.Count <= 120) break;
                var coarse = b.size.magnitude / div;
                var keys = new HashSet<Vector3Int>();
                var merged = new List<Vector3>();
                foreach (var p in hullVerts)
                    if (keys.Add(new Vector3Int(Mathf.RoundToInt(p.x / coarse), Mathf.RoundToInt(p.y / coarse), Mathf.RoundToInt(p.z / coarse)))) merged.Add(p);
                if (!ConvexHull(merged, out var v2, out var t2)) break;
                hullVerts = v2; hullTris = t2;
            }
            if (ok)
            {
                // only the hull's own corners and faces: the same shape, a fraction of the data
                mesh.SetVertices(hullVerts);
                mesh.SetTriangles(hullTris, 0);
            }
            else
            {
                if (unique.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(unique);
                var tris = new int[(unique.Count - 2) * 3];
                for (var i = 0; i < unique.Count - 2; i++) { tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }
                mesh.SetTriangles(tris, 0);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        // Incremental 3D convex hull: its corner points and outward triangles. False when the points give no solid
        // start (the caller then hands PhysX every point).
        private static bool ConvexHull(List<Vector3> pts, out List<Vector3> verts, out List<int> tris)
        {
            if (pts.Count > 64)
            {
                // Throw away the points inside the hull of the extreme points along 26 directions first: they can
                // not be corners, and they are most of a filled piece. What is left is cut exactly below.
                var extreme = new List<Vector3>();
                for (var x = -1; x <= 1; x++) for (var y = -1; y <= 1; y++) for (var z = -1; z <= 1; z++)
                {
                    if (x == 0 && y == 0 && z == 0) continue;
                    var dir = new Vector3(x, y, z);
                    var best = pts[0];
                    var top = float.MinValue;
                    foreach (var q in pts) { var d = Vector3.Dot(q, dir); if (d > top) { top = d; best = q; } }
                    if (!extreme.Contains(best)) extreme.Add(best);
                }
                if (extreme.Count >= 4 && Hull(extreme, out var ev, out var et))
                {
                    var planes = new List<(Vector3 n, float d)>();
                    for (var t = 0; t < et.Count; t += 3)
                    {
                        var n = Vector3.Cross(ev[et[t + 1]] - ev[et[t]], ev[et[t + 2]] - ev[et[t]]);
                        if (n.sqrMagnitude < 1e-20f) continue;
                        n.Normalize();
                        planes.Add((n, Vector3.Dot(n, ev[et[t]])));
                    }
                    var span = 0f;
                    foreach (var q in ev) span = Mathf.Max(span, (q - ev[0]).magnitude);
                    var keep = new List<Vector3>(ev);
                    foreach (var q in pts)
                    {
                        var outside = false;
                        foreach (var (n, d) in planes) if (Vector3.Dot(n, q) - d > -span * 1e-5f) { outside = true; break; }
                        if (outside) keep.Add(q);
                    }
                    return Hull(keep, out verts, out tris);
                }
            }
            return Hull(pts, out verts, out tris);
        }

        // Many points on the same flat or evenly round surface can leave the cut undecided (faces that fold over each
        // other and multiply without end): then again with every point moved by a millionth of the size.
        private static bool Hull(List<Vector3> pts, out List<Vector3> verts, out List<int> tris)
        {
            if (TryHull(pts, out verts, out tris, out var tangled)) return true;
            if (!tangled) return false;
            var size = new Bounds(pts[0], Vector3.zero);
            foreach (var q in pts) size.Encapsulate(q);
            for (var attempt = 1; attempt <= 4; attempt++)
            {
                var random = new System.Random(attempt);
                var nudge = size.size.magnitude * 1e-6f * attempt * attempt;
                var moved = new List<Vector3>(pts.Count);
                foreach (var q in pts) moved.Add(q + new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * nudge);
                if (TryHull(moved, out verts, out tris, out _)) return true;
            }
            return false;
        }

        private static bool TryHull(List<Vector3> pts, out List<Vector3> verts, out List<int> tris, out bool tangled)
        {
            tangled = false;
            verts = null; tris = null;
            var n = pts.Count;
            if (n < 4) return false;
            var p = new Vector3d[n];
            var lo = new Vector3d(double.MaxValue, double.MaxValue, double.MaxValue);
            var hi = new Vector3d(double.MinValue, double.MinValue, double.MinValue);
            for (var i = 0; i < n; i++)
            {
                p[i] = new Vector3d(pts[i]);
                lo = Vector3d.Min(lo, p[i]); hi = Vector3d.Max(hi, p[i]);
            }
            var eps = (hi - lo).Length * 1e-9;
            // start: two far points, the point farthest from their line, the point farthest from that plane
            int a = 0, b = 0;
            for (var i = 0; i < n; i++) { if (p[i].X < p[a].X) a = i; if (p[i].X > p[b].X) b = i; }
            if (a == b) return false;
            var c = -1; var best = 0.0;
            for (var i = 0; i < n; i++) { var d = Vector3d.Cross(p[i] - p[a], p[b] - p[a]).Length; if (d > best) { best = d; c = i; } }
            if (c < 0 || best <= eps) return false;
            var nrm = Vector3d.Cross(p[b] - p[a], p[c] - p[a]);
            var dd = -1; best = 0.0;
            for (var i = 0; i < n; i++) { var d = System.Math.Abs(Vector3d.Dot(p[i] - p[a], nrm)); if (d > best) { best = d; dd = i; } }
            if (dd < 0 || best / nrm.Length <= eps) return false;
            var faces = new List<int[]>();
            void AddFace(int i, int j, int k, Vector3d inside)
            {
                var fn = Vector3d.Cross(p[j] - p[i], p[k] - p[i]);
                if (Vector3d.Dot(fn, inside - p[i]) > 0) faces.Add(new[] { i, k, j }); else faces.Add(new[] { i, j, k });
            }
            var centre = (p[a] + p[b] + p[c] + p[dd]) * 0.25;
            AddFace(a, b, c, centre); AddFace(a, b, dd, centre); AddFace(a, c, dd, centre); AddFace(b, c, dd, centre);
            var visible = new List<int>();
            var edges = new HashSet<long>();
            for (var i = 0; i < n; i++)
            {
                if (i == a || i == b || i == c || i == dd) continue;
                visible.Clear();
                for (var f = 0; f < faces.Count; f++)
                {
                    var t = faces[f];
                    var fn = Vector3d.Cross(p[t[1]] - p[t[0]], p[t[2]] - p[t[0]]);
                    var len = fn.Length;
                    if (len <= 0) continue;
                    if (Vector3d.Dot(fn, p[i] - p[t[0]]) / len > eps) visible.Add(f);
                }
                if (visible.Count == 0) continue;
                if (faces.Count > 2 * n) { tangled = true; return false; } // (a hull of n points has at most 2n - 4)
                edges.Clear();
                foreach (var f in visible)
                {
                    var t = faces[f];
                    for (var e = 0; e < 3; e++) edges.Add(((long)t[e] << 32) | (uint)t[(e + 1) % 3]);
                }
                var horizon = new List<(int, int)>();
                foreach (var key in edges)
                {
                    int u = (int)(key >> 32), v = (int)(key & 0xffffffff);
                    if (!edges.Contains(((long)v << 32) | (uint)u)) horizon.Add((u, v));
                }
                for (var k = visible.Count - 1; k >= 0; k--) faces.RemoveAt(visible[k]);
                foreach (var (u, v) in horizon) faces.Add(new[] { u, v, i });
            }
            var map = new Dictionary<int, int>();
            verts = new List<Vector3>();
            tris = new List<int>();
            foreach (var t in faces)
                foreach (var idx in t)
                {
                    if (!map.TryGetValue(idx, out var m)) { m = map[idx] = verts.Count; verts.Add(pts[idx]); }
                    tris.Add(m);
                }
            if (tris.Count / 3 > 2 * verts.Count) { tangled = true; return false; }   // (corners c have at most 2c - 4 faces: these fold over each other)
            return verts.Count >= 4;
        }

        private readonly struct Vector3d
        {
            public readonly double X, Y, Z;
            public Vector3d(double x, double y, double z) { X = x; Y = y; Z = z; }
            public Vector3d(Vector3 v) { X = v.x; Y = v.y; Z = v.z; }
            public double Length => System.Math.Sqrt(X * X + Y * Y + Z * Z);
            public static Vector3d operator -(Vector3d a, Vector3d b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static Vector3d operator +(Vector3d a, Vector3d b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static Vector3d operator *(Vector3d a, double s) => new(a.X * s, a.Y * s, a.Z * s);
            public static double Dot(Vector3d a, Vector3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            public static Vector3d Cross(Vector3d a, Vector3d b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
            public static Vector3d Min(Vector3d a, Vector3d b) => new(System.Math.Min(a.X, b.X), System.Math.Min(a.Y, b.Y), System.Math.Min(a.Z, b.Z));
            public static Vector3d Max(Vector3d a, Vector3d b) => new(System.Math.Max(a.X, b.X), System.Math.Max(a.Y, b.Y), System.Math.Max(a.Z, b.Z));
        }

        // A clinging monster must not shove its victim around: its hulls stop being solid (look rays still find it).
        public void SetTrigger(bool on)
        {
            trigger = on;
            foreach (var h in Hulls) if (h != null) h.isTrigger = on;
        }

        // This body never collides with that collider (its own CharacterController, what its owner carries).
        public void IgnoreWith(Collider other, bool ignore = true)
        {
            if (other == null) return;
            foreach (var h in Hulls) if (h != null) Physics.IgnoreCollision(h, other, ignore);
        }

        private static RaycastHit[] Buffer = new RaycastHit[64];

        // The nearest solid hit that is not part of `self` or `other` (a body's own hulls sit around its eyes,
        // so a single-hit ray from inside a character would stop at its own nose). radius > 0: a sphere cast.
        // A ray out of a body crosses dozens of its own hulls: the buffer grows until nothing is cut off, so a
        // wall behind them is never missed.
        public static bool Cast(Vector3 from, Vector3 direction, float distance, Transform self, Transform other, out RaycastHit best, float radius = 0f)
        {
            best = default;
            if (distance <= 0f) return false;
            int count;
            while (true)
            {
                count = radius > 0f
                    ? Physics.SphereCastNonAlloc(from, radius, direction, Buffer, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    : Physics.RaycastNonAlloc(from, direction, Buffer, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (count < Buffer.Length || Buffer.Length >= 4096) break;
                Buffer = new RaycastHit[Buffer.Length * 2];
            }
            var found = false;
            for (var i = 0; i < count; i++)
            {
                var c = Buffer[i].collider;
                if (c == null) continue;
                if (self != null && c.transform.IsChildOf(self)) continue;
                if (other != null && c.transform.IsChildOf(other)) continue;
                if (!found || Buffer[i].distance < best.distance) { best = Buffer[i]; found = true; }
            }
            return found;
        }

        public static bool Linecast(Vector3 from, Vector3 to, Transform self, Transform other, out RaycastHit best)
        {
            var d = to - from;
            return Cast(from, d.normalized, d.magnitude, self, other, out best);
        }

        // A point on the body nearest `from` (the nose latches there), or null without enabled hulls.
        public Vector3? ClosestPoint(Vector3 from)
        {
            Vector3? best = null;
            var bestD = float.MaxValue;
            foreach (var h in Hulls)
            {
                if (h == null || !h.enabled || !h.gameObject.activeInHierarchy) continue;
                var p = h.ClosestPoint(from);
                var d = (p - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        // Collider.ClosestPoint only answers for convex shapes: for a concave mesh it logs a warning and hands `from`
        // straight back, as if the thing were touching you. Those answer with their bounds' point.
        public static Vector3 PointOn(Collider c, Vector3 from) =>
            c is MeshCollider { convex: false } ? c.bounds.ClosestPoint(from) : c.ClosestPoint(from);

        // The enabled solid collider nearest `from` and its closest point (concave meshes: their bounds' point).
        public static Collider Nearest(Collider[] colliders, Vector3 from, out Vector3 point)
        {
            point = from;
            Collider best = null;
            var bestD = float.MaxValue;
            if (colliders == null) return null;
            foreach (var c in colliders)
            {
                if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                var p = PointOn(c, from);
                var d = (p - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; point = p; }
            }
            return best;
        }

        // A collider that belongs to a living player's body (hull or controller): blood and drips skip it.
        public static bool IsPlayerBody(Collider c) =>
            c is CharacterController || (c != null && c.GetComponentInParent<CoOpHorror.Player.PlayerHealth>() != null);

        private void LateUpdate()
        {
            for (var i = 0; i < Hulls.Count; i++)
            {
                var h = Hulls[i];
                if (h == null) continue;
                var on = owners[i] != null && owners[i].enabled;
                if (h.enabled != on) h.enabled = on;
            }
        }
    }
}
