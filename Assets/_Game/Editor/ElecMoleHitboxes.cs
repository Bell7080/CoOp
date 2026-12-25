using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoOpHorror.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // HIGHEST RULE (AGENTS.md, "hitboxes match the models exactly"). Every visible model gets colliders cut from
    // its own meshes and nothing else:
    // - a unit cube primitive: its BoxCollider (exact); other primitives and every model mesh on a still object:
    //   a concave MeshCollider of that mesh (exact);
    // - a mesh on something that moves (a rigidbody, a monster): convex pieces (PhysX only moves convex shapes).
    //   Each connected piece of the mesh is cut along its narrowest waists until every piece's hull hugs it
    //   (checked on a voxel grid, ElecMoleHitboxAudit's measure). The pieces are baked into
    //   Art/Hitboxes/<mesh>.asset and reused;
    // - a skinned mesh: one hull per bone (SkinnedHitboxes at runtime; the bake for builds goes to
    //   Resources/Hitboxes).
    // Solid colliders that stand in for a model (a box "around" it, a capsule on a monster, a hidden primitive's
    // collider) are removed. Triggers stay: an interaction-only volume must be a trigger, never solid.
    public static class ElecMoleHitboxes
    {
        public const string RigidDir = "Assets/_Game/Art/Hitboxes";
        public const string SkinnedDir = "Assets/_Game/Resources/Hitboxes";
        public const string HullName = "Hitbox";

        private const int GridCells = 28;          // voxel cells along an island's longest side
        // Models full of small open detail (a sewing machine's arm over its bed, a VCR's slot and feet) that the
        // default grid and budget leave too airy: cut on a finer grid with more pieces. Key: RigidKey(mesh).
        private static readonly Dictionary<string, (int cells, int perMesh, int perIsland, int depth)> Fine = new()
        {
            ["pp_sewingmachine_pp_sewingmachine"] = (64, 256, 96, MaxDepth),
            ["ap_vcr_vcr"] = (64, 256, 96, MaxDepth),
        };
        private static int gridCells = GridCells;
        private static int maxDepth = MaxDepth;
        private const int MaxPiecesPerIsland = 32;
        private const int MaxPiecesPerMesh = 96;
        private const int BonePieces = 6;
        private const int MaxDepth = 8;
        private const float ExcessShare = 0.05f;   // a hull may cover this share of its piece's volume as air

        // ---------------- fitting ----------------

        public static bool IsHull(Transform t) => t != null && t.name.StartsWith(HullName, System.StringComparison.Ordinal);

        // moving: the object moves (rigidbody, monster, door leaf on a rigidbody): convex pieces only.
        public static int Fit(GameObject root, bool moving)
        {
            var visible = new List<MeshRenderer>();
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!mr.enabled || IsHull(mr.transform)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                visible.Add(mr);
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(IsHull).ToArray())
                if (t != null) Object.DestroyImmediate(t.gameObject);
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                if (c is CharacterController || c.isTrigger) continue;
                Object.DestroyImmediate(c);
            }
            var count = 0;
            foreach (var mr in visible) count += AddExact(mr.gameObject, mr.GetComponent<MeshFilter>().sharedMesh, moving);
            return count;
        }

        private static int AddExact(GameObject go, Mesh mesh, bool moving)
        {
            var builtin = AssetDatabase.GetAssetPath(mesh) == "Library/unity default resources";
            if (builtin && mesh.name == "Cube") { go.AddComponent<BoxCollider>(); return 1; }
            if (builtin && mesh.name == "Quad" || builtin && mesh.name == "Plane")
            {
                if (moving) return 0; // a flat face on something moving: lies on a solid part anyway
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return 1;
            }
            if (builtin) // sphere, cylinder, capsule: convex already, exact under any scale as a mesh
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = true;
                return 1;
            }
            if (!moving)
            {
                MakeReadable(mesh);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return 1;
            }
            var set = RigidPieces(mesh);
            var n = 0;
            foreach (var e in set.Hulls)
            {
                if (e.Hull == null) continue;
                var hull = new GameObject(HullName);
                hull.layer = go.layer;
                hull.isStatic = go.isStatic;
                hull.transform.SetParent(go.transform, false);
                var mc = hull.AddComponent<MeshCollider>();
                mc.sharedMesh = e.Hull;
                mc.convex = true;
                n++;
            }
            return n;
        }

        // The stage NavMesh is built at runtime from physics colliders, which needs the collider meshes readable
        // in a player (otherwise: "RuntimeNavMeshBuilder: Source mesh ... does not allow read access").
        public static void MakeReadable(Mesh mesh)
        {
            if (mesh == null || mesh.isReadable) return;
            var path = AssetDatabase.GetAssetPath(mesh);
            if (AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
        }

        // ---------------- rigid convex pieces (baked, cached per mesh) ----------------

        public static string RigidKey(Mesh mesh)
        {
            var path = AssetDatabase.GetAssetPath(mesh);
            var file = string.IsNullOrEmpty(path) ? "scene" : Path.GetFileNameWithoutExtension(path);
            return HullSet.Sanitize(file + "_" + mesh.name);
        }

        public static HullSet RigidPieces(Mesh mesh, bool force = false)
        {
            Directory.CreateDirectory(RigidDir);
            var path = $"{RigidDir}/{RigidKey(mesh)}.asset";
            var set = AssetDatabase.LoadAssetAtPath<HullSet>(path);
            if (set != null && set.Matches(mesh) && !force) return set;
            List<List<Vector3>> pieces;
            if (Fine.TryGetValue(RigidKey(mesh), out var fine))
            {
                gridCells = fine.cells;
                maxDepth = fine.depth;
                try { pieces = ConvexPieces(mesh, fine.perMesh, fine.perIsland); }
                finally { gridCells = GridCells; maxDepth = MaxDepth; }
            }
            else pieces = ConvexPieces(mesh);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<HullSet>();
                AssetDatabase.CreateAsset(set, path);
            }
            foreach (var old in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()) Object.DestroyImmediate(old, true);
            var entries = new List<HullSet.Entry>();
            for (var i = 0; i < pieces.Count; i++)
            {
                var hull = SkinnedHitboxes.HullMesh(pieces[i], mesh.name + "_" + i);
                if (hull == null) continue;
                AssetDatabase.AddObjectToAsset(hull, set);
                entries.Add(new HullSet.Entry { Bone = string.Empty, Hull = hull });
            }
            set.Source = mesh.name;
            set.SourceVertexCount = mesh.vertexCount;
            set.SourceBoundsSize = mesh.bounds.size;
            set.Hulls = entries.ToArray();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return set;
        }

        private struct Tri { public Vector3 A, B, C; }

        // Convex pieces (point sets in mesh space) whose hulls together follow the mesh's solid.
        public static List<List<Vector3>> ConvexPieces(Mesh mesh, int perMesh = MaxPiecesPerMesh, int perIsland = MaxPiecesPerIsland)
        {
            var verts = mesh.vertices;
            var tris = new List<int>();
            for (var s = 0; s < mesh.subMeshCount; s++)
            {
                var topo = mesh.GetTopology(s);
                if (topo == MeshTopology.Triangles) tris.AddRange(mesh.GetTriangles(s));
            }
            return ConvexPieces(verts, tris, null, perMesh, perIsland);
        }

        // tris: the part to cut. wholeTris (optional, same space): the closed body that part belongs to (a bone's share
        // of a skinned mesh is an open band; the whole mesh says what is inside).
        public static List<List<Vector3>> ConvexPieces(Vector3[] verts, List<int> tris, List<int> wholeTris,
            int perMesh = MaxPiecesPerMesh, int perIsland = MaxPiecesPerIsland, int overBudget = 4)
        {
            if (tris.Count < 3) return new List<List<Vector3>>();
            var partBounds = new Bounds(verts[tris[0]], Vector3.zero);
            foreach (var i in tris) partBounds.Encapsulate(verts[i]);
            var diag = partBounds.size.magnitude;
            var islands = Islands(verts, tris, Mathf.Max(diag * 1e-5f, 1e-7f));
            // largest first; tiny bits inside a bigger island's box are surface detail
            islands.Sort((a, b) => Volume(b.bounds).CompareTo(Volume(a.bounds)));
            var kept = new List<(List<Tri> tris, Bounds bounds)>();
            foreach (var isl in islands)
            {
                var small = isl.bounds.size.magnitude < diag * 0.04f;
                if (small && kept.Any(k => Contains(k.bounds, isl.bounds, diag * 0.01f))) continue;
                kept.Add(isl);
            }
            var result = new List<List<Vector3>>();
            var probe = new GameObject("~HullProbe") { hideFlags = HideFlags.HideAndDontSave };
            probe.transform.position = new Vector3(-20000f, -20000f, -20000f);
            var collider = probe.AddComponent<MeshCollider>();
            collider.convex = true;
            try
            {
                var everything = kept.SelectMany(k => k.tris).ToList();
                Grid whole = null;
                if (wholeTris != null)
                {
                    if (!ReferenceEquals(gridOf, wholeTris))
                    {
                    var all = new List<Tri>();
                    var wb = new Bounds(verts[wholeTris[0]], Vector3.zero);
                    for (var t = 0; t < wholeTris.Count; t += 3)
                    {
                        var tri = new Tri { A = verts[wholeTris[t]], B = verts[wholeTris[t + 1]], C = verts[wholeTris[t + 2]] };
                        all.Add(tri); wb.Encapsulate(tri.A); wb.Encapsulate(tri.B); wb.Encapsulate(tri.C);
                    }
                    // fine enough that a bone's band of a slim limb still has cells inside it
                    wholeGrid = MakeGrid(all, wb, 64);
                    gridOf = wholeTris;
                    }
                    whole = wholeGrid; // (the same body for every one of its bones: worked out once)
                }
                else if (kept.Count > 1) whole = MakeGrid(everything, partBounds, 40);
                foreach (var isl in kept)
                {
                    // past the mesh budget the smaller rest still gets a few pieces each, never one hull over its gaps
                    var budget = result.Count >= perMesh ? overBudget : Mathf.Max(overBudget, Mathf.Min(perIsland, perMesh - result.Count));
                    if (isl.bounds.size.magnitude < diag * 0.05f) budget = Mathf.Min(budget, 3); // a knob, a screw head
                    result.AddRange(Decompose(isl.tris, isl.bounds, collider, budget, whole, diag));
                }
            }
            finally { Object.DestroyImmediate(probe); }
            return result;
        }

        private static List<int> gridOf;
        private static Grid wholeGrid;

        private static float Volume(Bounds b) => b.size.x * b.size.y * b.size.z;

        private static bool Contains(Bounds outer, Bounds inner, float slack)
        {
            outer.Expand(slack * 2f);
            return outer.Contains(inner.min) && outer.Contains(inner.max);
        }

        // connected pieces (by welded vertex position)
        private static List<(List<Tri> tris, Bounds bounds)> Islands(Vector3[] v, List<int> tris, float weld)
        {
            var key = new Dictionary<Vector3Int, int>();
            var id = new int[v.Length];
            for (var i = 0; i < v.Length; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v[i].x / weld), Mathf.RoundToInt(v[i].y / weld), Mathf.RoundToInt(v[i].z / weld));
                if (!key.TryGetValue(k, out var j)) key[k] = j = key.Count;
                id[i] = j;
            }
            var parent = Enumerable.Range(0, key.Count).ToArray();
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            for (var t = 0; t < tris.Count; t += 3)
            {
                int a = Find(id[tris[t]]), b = Find(id[tris[t + 1]]), c = Find(id[tris[t + 2]]);
                parent[b] = a; parent[Find(c)] = Find(a);
            }
            var groups = new Dictionary<int, (List<Tri> tris, Bounds bounds)>();
            for (var t = 0; t < tris.Count; t += 3)
            {
                var r = Find(id[tris[t]]);
                var tri = new Tri { A = v[tris[t]], B = v[tris[t + 1]], C = v[tris[t + 2]] };
                if (!groups.TryGetValue(r, out var g)) g = (new List<Tri>(), new Bounds(tri.A, Vector3.zero));
                g.tris.Add(tri);
                var bb = g.bounds; bb.Encapsulate(tri.A); bb.Encapsulate(tri.B); bb.Encapsulate(tri.C);
                groups[r] = (g.tris, bb);
            }
            return groups.Values.ToList();
        }

        private sealed class Grid
        {
            public Vector3 Min;
            public float Cell;
            public Vector3Int N;
            public bool[] Solid;   // inside the mesh (dilated by one cell: the shell counts as solid)
            public bool[] Inside;  // wholly inside the mesh: no surface passes through the cell
            public bool[] Surf;    // a surface passes through the cell
            public bool[] Filled;  // surface or inside (not dilated): what a hull may cover
            public int Lookup(Vector3 p)
            {
                int x = Mathf.FloorToInt((p.x - Min.x) / Cell), y = Mathf.FloorToInt((p.y - Min.y) / Cell), z = Mathf.FloorToInt((p.z - Min.z) / Cell);
                return x < 0 || y < 0 || z < 0 || x >= N.x || y >= N.y || z >= N.z ? -1 : Index(x, y, z);
            }
            public int Index(int x, int y, int z) => (x * N.y + y) * N.z + z;
            public Vector3 Center(int x, int y, int z) => Min + new Vector3((x + 0.5f) * Cell, (y + 0.5f) * Cell, (z + 0.5f) * Cell);
        }

        private static Grid MakeGrid(List<Tri> tris, Bounds bounds, int cells)
        {
            var size = bounds.size;
            var cell = Mathf.Max(Mathf.Max(size.x, Mathf.Max(size.y, size.z)) / cells, 1e-5f);
            var grid = new Grid { Cell = cell, Min = bounds.min - Vector3.one * cell * 2f };
            grid.N = new Vector3Int(Mathf.CeilToInt(size.x / cell) + 4, Mathf.CeilToInt(size.y / cell) + 4, Mathf.CeilToInt(size.z / cell) + 4);
            grid.Solid = SolidCells(tris, grid);
            return grid;
        }

        // whole: the grid of the whole mesh. A piece that only closes together with others (a cabinet shell whose
        // front panel is a separate piece) is solid inside: its own grid alone would see it open and hollow.
        private static List<List<Vector3>> Decompose(List<Tri> tris, Bounds bounds, MeshCollider probe, int budget, Grid whole, float meshSize)
        {
            var grid = MakeGrid(tris, bounds, gridCells);
            var cell = grid.Cell;
            if (whole != null)
                for (var x = 0; x < grid.N.x; x++) for (var y = 0; y < grid.N.y; y++) for (var z = 0; z < grid.N.z; z++)
                {
                    var i = grid.Index(x, y, z);
                    var j = whole.Lookup(grid.Center(x, y, z));
                    if (j < 0 || !whole.Inside[j]) continue;
                    grid.Solid[i] = grid.Filled[i] = true;
                    if (!grid.Surf[i]) grid.Inside[i] = true;
                }
            // Worst piece first: the budget goes where the most air would be covered, not to whichever corner the
            // cutting happened to start in.
            var pieces = new List<(Vector3Int lo, Vector3Int hi, int depth, List<Vector3> points, int excess, bool done)>();
            void Add(Vector3Int lo, Vector3Int hi, int depth)
            {
                var solid = CountSolid(grid, lo, hi);
                if (solid == 0) return;
                var region = new Bounds();
                region.SetMinMax(grid.Min + (Vector3)lo * cell, grid.Min + (Vector3)hi * cell);
                var points = Clip(tris, region);
                InsideCorners(grid, lo, hi, points); // a piece deep inside a closed shell is solid too, not hollow
                if (points.Count < 4) return;
                var excess = Excess(grid, lo, hi, points, probe);
                // air under a cube of 1.5 % of the whole model is below what anyone can see or bump into
                var air = excess * cell * cell * cell;
                var fine = excess <= Mathf.Max(2, solid * ExcessShare) || air <= Mathf.Pow(meshSize * 0.015f, 3f) || depth >= maxDepth;
                pieces.Add((lo, hi, depth, points, fine ? 0 : excess, fine));
            }
            Add(Vector3Int.zero, grid.N, 0);
            while (pieces.Count < budget)
            {
                var worst = -1;
                for (var i = 0; i < pieces.Count; i++)
                    if (!pieces[i].done && (worst < 0 || pieces[i].excess > pieces[worst].excess)) worst = i;
                if (worst < 0) break;
                var p = pieces[worst];
                if (!Split(grid, p.lo, p.hi, out var a, out var b)) { p.done = true; pieces[worst] = p; continue; }
                pieces.RemoveAt(worst);
                Add(a.lo, a.hi, p.depth + 1);
                Add(b.lo, b.hi, p.depth + 1);
            }
            return pieces.Select(p => p.points).ToList();
        }

        // Corners of the cells wholly inside the mesh, on the rim of that inside set within the region (the hull
        // only needs its outermost points). They lie inside the model, so they add no air.
        private static void InsideCorners(Grid g, Vector3Int lo, Vector3Int hi, List<Vector3> points)
        {
            bool In(int x, int y, int z) => x >= lo.x && y >= lo.y && z >= lo.z && x < hi.x && y < hi.y && z < hi.z && g.Inside[g.Index(x, y, z)];
            for (var x = lo.x; x < hi.x; x++)
            for (var y = lo.y; y < hi.y; y++)
            for (var z = lo.z; z < hi.z; z++)
            {
                if (!In(x, y, z)) continue;
                if (In(x - 1, y, z) && In(x + 1, y, z) && In(x, y - 1, z) && In(x, y + 1, z) && In(x, y, z - 1) && In(x, y, z + 1)) continue;
                var m = g.Min + new Vector3(x, y, z) * g.Cell;
                for (var c = 0; c < 8; c++) points.Add(m + new Vector3(c & 1, (c >> 1) & 1, (c >> 2) & 1) * g.Cell);
            }
        }

        // The triangles' parts inside the region: the vertices of each triangle clipped to the box.
        private static List<Vector3> Clip(List<Tri> tris, Bounds r)
        {
            var points = new List<Vector3>();
            var poly = new List<Vector3>(9);
            var next = new List<Vector3>(9);
            var eps = r.size.magnitude * 1e-4f;
            var min = r.min - Vector3.one * eps;
            var max = r.max + Vector3.one * eps;
            foreach (var t in tris)
            {
                var tb = new Bounds(t.A, Vector3.zero); tb.Encapsulate(t.B); tb.Encapsulate(t.C);
                if (tb.max.x < min.x || tb.max.y < min.y || tb.max.z < min.z || tb.min.x > max.x || tb.min.y > max.y || tb.min.z > max.z) continue;
                poly.Clear(); poly.Add(t.A); poly.Add(t.B); poly.Add(t.C);
                for (var axis = 0; axis < 3 && poly.Count > 0; axis++)
                {
                    ClipPlane(poly, next, axis, min[axis], true); (poly, next) = (next, poly);
                    ClipPlane(poly, next, axis, max[axis], false); (poly, next) = (next, poly);
                }
                points.AddRange(poly);
            }
            return points;
        }

        private static void ClipPlane(List<Vector3> input, List<Vector3> output, int axis, float value, bool keepAbove)
        {
            output.Clear();
            for (var i = 0; i < input.Count; i++)
            {
                var a = input[i];
                var b = input[(i + 1) % input.Count];
                var ina = keepAbove ? a[axis] >= value : a[axis] <= value;
                var inb = keepAbove ? b[axis] >= value : b[axis] <= value;
                if (ina) output.Add(a);
                if (ina != inb)
                {
                    var t = (value - a[axis]) / (b[axis] - a[axis]);
                    output.Add(Vector3.Lerp(a, b, t));
                }
            }
        }

        // air cells of the region that the hull of these points would fill
        private static int Excess(Grid g, Vector3Int lo, Vector3Int hi, List<Vector3> points, MeshCollider probe)
        {
            var hull = SkinnedHitboxes.HullMesh(points, "probe", false);
            if (hull == null) return 0;
            probe.sharedMesh = hull;
            Physics.SyncTransforms();
            var offset = probe.transform.position;
            var hb = hull.bounds;
            var excess = 0;
            var tol = g.Cell * 0.01f;
            for (var x = lo.x; x < hi.x; x++)
            for (var y = lo.y; y < hi.y; y++)
            for (var z = lo.z; z < hi.z; z++)
            {
                if (g.Filled[g.Index(x, y, z)]) continue;
                var p = g.Center(x, y, z);
                if (!hb.Contains(p)) continue;
                var w = p + offset;
                if ((probe.ClosestPoint(w) - w).sqrMagnitude <= tol * tol) excess++;
            }
            probe.sharedMesh = null;
            Object.DestroyImmediate(hull);
            return excess;
        }

        private static int CountSolid(Grid g, Vector3Int lo, Vector3Int hi)
        {
            var n = 0;
            for (var x = lo.x; x < hi.x; x++) for (var y = lo.y; y < hi.y; y++) for (var z = lo.z; z < hi.z; z++) if (g.Solid[g.Index(x, y, z)]) n++;
            return n;
        }

        // Cut at the narrowest waist (fewest solid cells in a slice) in the middle of the region, on the axis where
        // that waist is narrowest compared with the widest slice; with no waist, halve the longest side.
        private static bool Split(Grid g, Vector3Int lo, Vector3Int hi, out (Vector3Int lo, Vector3Int hi) a, out (Vector3Int lo, Vector3Int hi) b)
        {
            a = b = default;
            var bestAxis = -1;
            var bestCut = 0;
            var bestRatio = float.MaxValue;
            for (var axis = 0; axis < 3; axis++)
            {
                var len = hi[axis] - lo[axis];
                if (len < 3) continue;
                var counts = new int[len];
                for (var x = lo.x; x < hi.x; x++) for (var y = lo.y; y < hi.y; y++) for (var z = lo.z; z < hi.z; z++)
                    if (g.Filled[g.Index(x, y, z)]) counts[(axis == 0 ? x : axis == 1 ? y : z) - lo[axis]]++;
                var max = counts.Max();
                if (max == 0) continue;
                int from = Mathf.Max(1, Mathf.FloorToInt(len * 0.15f)), to = Mathf.Min(len - 1, Mathf.CeilToInt(len * 0.85f));
                for (var i = from; i < to; i++)
                {
                    var ratio = counts[i] / (float)max + Mathf.Abs(i - len / 2f) / len * 0.05f; // ties: nearer the middle
                    if (ratio < bestRatio) { bestRatio = ratio; bestAxis = axis; bestCut = lo[axis] + i; }
                }
            }
            if (bestAxis < 0) return false;
            if (bestRatio > 0.35f)
            {
                // no clear waist: cut where the solid steps the most from one slice to the next (the inner face of
                // a wall of something hollow, a shelf, a lip), so the walls peel off and the hollow stays empty
                var jumpAxis = -1;
                var jumpCut = 0;
                var bestJump = 0.25f;
                for (var axis = 0; axis < 3; axis++)
                {
                    var len = hi[axis] - lo[axis];
                    if (len < 2) continue;
                    var counts = new int[len];
                    for (var x = lo.x; x < hi.x; x++) for (var y = lo.y; y < hi.y; y++) for (var z = lo.z; z < hi.z; z++)
                        if (g.Filled[g.Index(x, y, z)]) counts[(axis == 0 ? x : axis == 1 ? y : z) - lo[axis]]++;
                    var max = counts.Max();
                    if (max == 0) continue;
                    for (var i = 1; i < len; i++)
                    {
                        var jump = Mathf.Abs(counts[i] - counts[i - 1]) / (float)max;
                        if (jump > bestJump) { bestJump = jump; jumpAxis = axis; jumpCut = lo[axis] + i; }
                    }
                }
                if (jumpAxis >= 0) { bestAxis = jumpAxis; bestCut = jumpCut; bestRatio = 0f; }
            }
            if (bestRatio > 0.85f)
            {
                var size = hi - lo;
                bestAxis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                bestCut = lo[bestAxis] + (hi[bestAxis] - lo[bestAxis]) / 2;
            }
            var hiA = hi; hiA[bestAxis] = bestCut;
            var loB = lo; loB[bestAxis] = bestCut;
            a = (lo, hiA);
            b = (loB, hi);
            return true;
        }

        // The cells outside a rasterized surface (cell index (x * n.y + y) * n.z + z). The flood from the border
        // does not squeeze through cracks of about a cell (seams, vents, a door's gap): a body that looks closed
        // counts as solid inside. A real opening, wider than that, still lets the outside in.
        public static bool[] Outside(bool[] surf, Vector3Int n)
        {
            int Id(int x, int y, int z) => (x * n.y + y) * n.z + z;
            var wall = (bool[])surf.Clone();
            for (var x = 0; x < n.x; x++) for (var y = 0; y < n.y; y++) for (var z = 0; z < n.z; z++)
            {
                if (!surf[Id(x, y, z)]) continue;
                if (x > 0) wall[Id(x - 1, y, z)] = true; if (x < n.x - 1) wall[Id(x + 1, y, z)] = true;
                if (y > 0) wall[Id(x, y - 1, z)] = true; if (y < n.y - 1) wall[Id(x, y + 1, z)] = true;
                if (z > 0) wall[Id(x, y, z - 1)] = true; if (z < n.z - 1) wall[Id(x, y, z + 1)] = true;
            }
            var flood = new bool[surf.Length];
            var q = new Queue<int>();
            for (var x = 0; x < n.x; x++) for (var y = 0; y < n.y; y++) for (var z = 0; z < n.z; z++)
            {
                if (x != 0 && y != 0 && z != 0 && x != n.x - 1 && y != n.y - 1 && z != n.z - 1) continue;
                var i = Id(x, y, z);
                if (wall[i] || flood[i]) continue;
                flood[i] = true; q.Enqueue(i);
            }
            while (q.Count > 0)
            {
                var i = q.Dequeue();
                int z = i % n.z, y = i / n.z % n.y, x = i / (n.y * n.z);
                void Try(int X, int Y, int Z)
                {
                    if (X < 0 || Y < 0 || Z < 0 || X >= n.x || Y >= n.y || Z >= n.z) return;
                    var j = Id(X, Y, Z);
                    if (wall[j] || flood[j]) return;
                    flood[j] = true; q.Enqueue(j);
                }
                Try(x - 1, y, z); Try(x + 1, y, z); Try(x, y - 1, z); Try(x, y + 1, z); Try(x, y, z - 1); Try(x, y, z + 1);
            }
            // grow the flood back over the thickened wall, up to the surface itself
            var outside = (bool[])flood.Clone();
            for (var x = 0; x < n.x; x++) for (var y = 0; y < n.y; y++) for (var z = 0; z < n.z; z++)
            {
                var i = Id(x, y, z);
                if (flood[i] || surf[i] || !wall[i]) continue;
                if (x > 0 && flood[Id(x - 1, y, z)] || x < n.x - 1 && flood[Id(x + 1, y, z)] || y > 0 && flood[Id(x, y - 1, z)]
                    || y < n.y - 1 && flood[Id(x, y + 1, z)] || z > 0 && flood[Id(x, y, z - 1)] || z < n.z - 1 && flood[Id(x, y, z + 1)])
                    outside[i] = true;
            }
            return outside;
        }

        // Solid cells: triangles rasterized into the grid, the outside flooded from the border; the rest is inside.
        private static bool[] SolidCells(List<Tri> tris, Grid g)
        {
            var n = g.N;
            var surf = new bool[n.x * n.y * n.z];
            foreach (var t in tris)
            {
                var len = Mathf.Max((t.B - t.A).magnitude, Mathf.Max((t.C - t.A).magnitude, (t.C - t.B).magnitude));
                var steps = Mathf.Clamp(Mathf.CeilToInt(len / (g.Cell * 0.5f)), 1, 512);
                for (var u = 0; u <= steps; u++)
                for (var w = 0; w <= steps - u; w++)
                {
                    var p = t.A + (t.B - t.A) * (u / (float)steps) + (t.C - t.A) * (w / (float)steps);
                    var x = Mathf.FloorToInt((p.x - g.Min.x) / g.Cell);
                    var y = Mathf.FloorToInt((p.y - g.Min.y) / g.Cell);
                    var z = Mathf.FloorToInt((p.z - g.Min.z) / g.Cell);
                    if (x < 0 || y < 0 || z < 0 || x >= n.x || y >= n.y || z >= n.z) continue;
                    surf[g.Index(x, y, z)] = true;
                }
            }
            var outside = Outside(surf, n);
            g.Surf = surf;
            g.Filled = new bool[surf.Length];
            for (var i = 0; i < surf.Length; i++) g.Filled[i] = !outside[i];
            g.Inside = new bool[surf.Length];
            for (var i = 0; i < surf.Length; i++) g.Inside[i] = !outside[i] && !surf[i];
            // solid = not outside, dilated one cell so the hull's own surface layer never counts as air
            var solid = new bool[surf.Length];
            for (var x = 0; x < n.x; x++) for (var y = 0; y < n.y; y++) for (var z = 0; z < n.z; z++)
            {
                if (outside[g.Index(x, y, z)]) continue;
                for (var dx = -1; dx <= 1; dx++) for (var dy = -1; dy <= 1; dy++) for (var dz = -1; dz <= 1; dz++)
                {
                    int X = x + dx, Y = y + dy, Z = z + dz;
                    if (X < 0 || Y < 0 || Z < 0 || X >= n.x || Y >= n.y || Z >= n.z) continue;
                    solid[g.Index(X, Y, Z)] = true;
                }
            }
            return solid;
        }

        // ---------------- skinned: per-bone hulls baked for builds ----------------

        public static HullSet BakeSkinned(SkinnedMeshRenderer smr)
        {
            var mesh = smr.sharedMesh;
            var melted = mesh.name == MeltedBody;
            Directory.CreateDirectory(SkinnedDir);
            var path = $"{SkinnedDir}/{HullSet.Sanitize(mesh.name)}.asset";
            var set = AssetDatabase.LoadAssetAtPath<HullSet>(path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<HullSet>();
                AssetDatabase.CreateAsset(set, path);
            }
            foreach (var old in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()) Object.DestroyImmediate(old, true);
            var entries = new List<HullSet.Entry>();
            // Each bone's share of the skin, cut at its waists like a rigid model (one hull per bone would bridge the
            // gap between legs, under an arm, around the nose), with the whole closed body telling what is inside.
            // Cut in bind-pose mesh space, then carried into the bone's space.
            var verts = mesh.vertices;
            var binds = mesh.bindposes;
            var bones = smr.bones;
            var perVertex = mesh.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            var owned = new Dictionary<int, HashSet<int>>();
            var w = 0;
            for (var v = 0; v < verts.Length; v++)
            {
                int n = perVertex[v], best = -1;
                var top = 0f;
                for (var k = 0; k < n; k++) if (weights[w + k].weight > top) { top = weights[w + k].weight; best = weights[w + k].boneIndex; }
                for (var k = 0; k < n; k++)
                {
                    var bw = weights[w + k];
                    if (bw.boneIndex != best && bw.weight < SkinnedHitboxes.SharedWeight) continue;
                    if (bw.boneIndex < 0 || bw.boneIndex >= bones.Length || bones[bw.boneIndex] == null) continue;
                    if (!owned.TryGetValue(bw.boneIndex, out var set2)) owned[bw.boneIndex] = set2 = new HashSet<int>();
                    set2.Add(v);
                }
                w += n;
            }
            var all = new List<int>();
            for (var s = 0; s < mesh.subMeshCount; s++)
                if (mesh.GetTopology(s) == MeshTopology.Triangles) all.AddRange(mesh.GetTriangles(s));
            void Store(int b, List<Vector3> piece, int number)
            {
                var hull = SkinnedHitboxes.HullMesh(piece.Select(p => binds[b].MultiplyPoint3x4(p)).ToList(), mesh.name + "_" + bones[b].name + "_" + number);
                if (hull == null) return;
                AssetDatabase.AddObjectToAsset(hull, set);
                entries.Add(new HullSet.Entry { Bone = bones[b].name, Hull = hull });
            }
            if (melted)
            {
                owned.Clear();
                var rest = binds.Select(b => (Vector3)b.inverse.GetColumn(3)).ToArray();
                var number = 0;
                foreach (var piece in MeltedPieces(verts, all))
                {
                    var b = new Bounds(piece[0], Vector3.zero);
                    foreach (var p in piece) b.Encapsulate(p);
                    Store(Corpse.JellyWeight(b.center, rest, 0f).boneIndex0, piece, number++);
                }
            }
            foreach (var kv in owned)
            {
                var mine = new List<int>();
                for (var t = 0; t < all.Count; t += 3)
                    if (kv.Value.Contains(all[t]) || kv.Value.Contains(all[t + 1]) || kv.Value.Contains(all[t + 2]))
                    { mine.Add(all[t]); mine.Add(all[t + 1]); mine.Add(all[t + 2]); }
                // few pieces a bone: they move every frame with the pose
                var pieces = ConvexPieces(verts, mine, all, BonePieces, BonePieces, 1);
                for (var i = 0; i < pieces.Count; i++) Store(kv.Key, pieces[i], i);
            }
            set.Source = mesh.name;
            set.SourceVertexCount = mesh.vertexCount;
            set.SourceBoundsSize = mesh.bounds.size;
            set.Hulls = entries.ToArray();
            EditorUtility.SetDirty(set);
            return set;
        }

        // ---------------- the melted corpse ----------------

        private const string MeltedBody = "MoleBodyMelted";
        private const float MeltedTile = 0.11f, MeltedLeast = 0.05f, MeltedSample = 0.013f, MeltedAir = 0.012f;

        // The slime lies flat on the floor and is solid all through: cut into upright blocks from its underside to its
        // top, smaller where the top is curved or the rim runs in. (Cut like a limb, only its skin got hulls: the hole
        // where the nose sits makes the body an open shell.) Small blocks also bend with the lump (Corpse.MoveHulls).
        private static List<List<Vector3>> MeltedPieces(Vector3[] verts, List<int> tris)
        {
            var skin = new List<Tri>();
            for (var i = 0; i < tris.Count; i += 3) skin.Add(new Tri { A = verts[tris[i]], B = verts[tris[i + 1]], C = verts[tris[i + 2]] });
            skin.AddRange(Lids(verts, tris));
            var bounds = new Bounds(verts[0], Vector3.zero);
            foreach (var v in verts) bounds.Encapsulate(v);
            // the top over every spot of the floor (none: nothing lies there)
            int nx = Mathf.CeilToInt(bounds.size.x / MeltedSample) + 1, nz = Mathf.CeilToInt(bounds.size.z / MeltedSample) + 1;
            var top = new float[nx * nz];
            for (var i = 0; i < top.Length; i++) top[i] = float.MinValue;
            foreach (var t in skin)
            {
                var steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((t.B - t.A).magnitude, (t.C - t.A).magnitude, (t.C - t.B).magnitude) / (MeltedSample * 0.4f)), 1, 400);
                for (var u = 0; u <= steps; u++) for (var w = 0; w <= steps - u; w++)
                {
                    var p = t.A + (t.B - t.A) * (u / (float)steps) + (t.C - t.A) * (w / (float)steps);
                    var c = Mathf.Clamp((int)((p.x - bounds.min.x) / MeltedSample), 0, nx - 1) * nz + Mathf.Clamp((int)((p.z - bounds.min.z) / MeltedSample), 0, nz - 1);
                    top[c] = Mathf.Max(top[c], p.y);
                }
            }
            var go = new GameObject("MeltProbe") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.position = new Vector3(7000f, 7000f, 7000f);
            var probe = go.AddComponent<MeshCollider>();
            probe.convex = true;
            var pieces = new List<List<Vector3>>();
            try
            {
                void Cut(float x, float z, float size)
                {
                    var region = new Bounds(new Vector3(x + size / 2f, bounds.center.y, z + size / 2f), new Vector3(size, bounds.size.y + 0.02f, size));
                    var points = Clip(skin, region);
                    if (points.Count < 4) return;
                    if (size / 2f >= MeltedLeast)
                    {
                        // air under this block's hull: over the top, or where there is no slime at all
                        var hull = SkinnedHitboxes.HullMesh(points, "probe", false);
                        if (hull == null) return;
                        probe.sharedMesh = hull;
                        Physics.SyncTransforms();
                        int air = 0, all = 0;
                        for (var i = 0; i < nx; i++) for (var j = 0; j < nz; j++)
                        {
                            var p = new Vector3(bounds.min.x + (i + 0.5f) * MeltedSample, 0f, bounds.min.z + (j + 0.5f) * MeltedSample);
                            if (p.x < x || p.x >= x + size || p.z < z || p.z >= z + size) continue;
                            all++;
                            p.y = top[i * nz + j] > -1f ? top[i * nz + j] + MeltedAir : bounds.min.y + 0.006f;
                            p += go.transform.position;
                            if ((probe.ClosestPoint(p) - p).sqrMagnitude < 1e-8f) air++;
                        }
                        probe.sharedMesh = null;
                        Object.DestroyImmediate(hull);
                        if (air > all * 0.04f)
                        {
                            var half = size / 2f;
                            Cut(x, z, half); Cut(x + half, z, half); Cut(x, z + half, half); Cut(x + half, z + half, half);
                            return;
                        }
                    }
                    pieces.Add(points);
                }
                int kx = Mathf.CeilToInt(bounds.size.x / MeltedTile), kz = Mathf.CeilToInt(bounds.size.z / MeltedTile);
                var from = bounds.center - new Vector3(kx, 0f, kz) * (MeltedTile / 2f);
                for (var i = 0; i < kx; i++) for (var j = 0; j < kz; j++) Cut(from.x + i * MeltedTile, from.z + j * MeltedTile, MeltedTile);
            }
            finally { Object.DestroyImmediate(go); }
            return pieces;
        }

        // Every open edge of the mesh closed with a fan to the middle of its loop (the nose sits on the hole in the face).
        private static List<Tri> Lids(Vector3[] verts, List<int> tris)
        {
            var spots = new Dictionary<Vector3Int, int>();
            var id = new int[verts.Length];
            var at = new List<Vector3>();
            for (var i = 0; i < verts.Length; i++)
            {
                var key = Vector3Int.RoundToInt(verts[i] * 20000f);
                if (!spots.TryGetValue(key, out id[i])) { spots[key] = id[i] = at.Count; at.Add(verts[i]); }
            }
            var edges = new Dictionary<(int, int), int>();
            for (var i = 0; i < tris.Count; i += 3)
                for (var e = 0; e < 3; e++)
                {
                    int a = id[tris[i + e]], b = id[tris[i + (e + 1) % 3]];
                    if (a == b) continue;
                    var key = a < b ? (a, b) : (b, a);
                    edges[key] = edges.TryGetValue(key, out var n) ? n + 1 : 1;
                }
            var open = edges.Where(e => e.Value == 1).Select(e => e.Key).ToList();
            var loop = Enumerable.Range(0, at.Count).ToArray();
            int Root(int i) { while (loop[i] != i) i = loop[i] = loop[loop[i]]; return i; }
            foreach (var (a, b) in open) loop[Root(a)] = Root(b);
            var lids = new List<Tri>();
            foreach (var hole in open.GroupBy(e => Root(e.Item1)))
            {
                if (hole.Count() < 3) continue;
                var middle = Vector3.zero;
                foreach (var (a, b) in hole) middle += (at[a] + at[b]) / 2f;
                middle /= hole.Count();
                foreach (var (a, b) in hole) lids.Add(new Tri { A = at[a], B = at[b], C = middle });
            }
            return lids;
        }

        [MenuItem("CoOp/Hitboxes/Bake character hulls")]
        public static string BakeCharacters()
        {
            var baked = new List<string>();
            foreach (var path in CharacterPrefabs())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh == null || baked.Contains(smr.sharedMesh.name)) continue;
                    BakeSkinned(smr);
                    baked.Add(smr.sharedMesh.name);
                }
            }
            AssetDatabase.SaveAssets();
            return string.Join(", ", baked);
        }

        public static IEnumerable<string> CharacterPrefabs()
        {
            yield return "Assets/_Game/Prefabs/ConnectionAvatar.prefab";
            yield return "Assets/_Game/Prefabs/PlayerCorpse.prefab";
            foreach (var guid in AssetDatabase.FindAssets("Creature_ t:Prefab", new[] { "Assets/_Game/Map/Net" }))
                yield return AssetDatabase.GUIDToAssetPath(guid);
        }

        // ---------------- applying to the project ----------------

        // Whether a prefab's model moves (then it only gets convex pieces).
        public static bool Moves(GameObject root) =>
            root.GetComponentInChildren<Rigidbody>(true) != null || root.GetComponent<UnityEngine.AI.NavMeshAgent>() != null || root.GetComponent<TempMonster>() != null;

        // Every prefab of the map kit plus the player corpse.
        [MenuItem("CoOp/Hitboxes/Fit map prefabs")]
        public static string FitPrefabs()
        {
            var report = new List<string>();
            foreach (var folder in new[] { "Assets/_Game/Map/Net", "Assets/_Game/Map/Furniture", "Assets/_Game/Map/Decor" })
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var n = FitPrefabRoot(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    report.Add($"{Path.GetFileNameWithoutExtension(path)}:{n}");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            return string.Join(" ", report);
        }

        public static int FitPrefabRoot(GameObject root)
        {
            // a monster: its skinned body gets bone hulls at runtime; here only its rigid disguise is fitted
            return Fit(root, Moves(root));
        }

        // The fixed ship: every visible piece under these scene roots. Interaction-only volumes stay as triggers.
        [MenuItem("CoOp/Hitboxes/Fit ship scene")]
        public static string FitShip()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play Mode first.");
            var report = new List<string>();
            foreach (var name in ShipRoots)
            {
                var go = GameObject.Find(name);
                if (go == null) { report.Add(name + ":missing"); continue; }
                foreach (var keep in KeepAsTrigger)
                {
                    var t = go.transform.Find(keep);
                    if (t != null && t.TryGetComponent<Collider>(out var c)) c.isTrigger = true;
                }
                report.Add($"{name}:{Fit(go, Moves(go))}");
            }
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            return string.Join(" ", report);
        }

        // (Proto_Map's own walls, floor and hull boxes and the ship door are cubes with their box colliders: exact
        // already; the door's button colliders are referenced by PoweredDoor)
        public static readonly string[] ShipRoots =
        {
            "Proto_Map/Room_Ship", "Proto_LaunchButton", "Proto_ShipMic", "Proto_Transmitter", "Proto_SupplyTerminal",
            "Proto_CctvPanel",
        };

        // invisible look-ray targets: kept as triggers (PlayerInteractor's look ray also hits triggers)
        public static readonly string[] KeepAsTrigger = { "ScreenHit" };
    }
}
