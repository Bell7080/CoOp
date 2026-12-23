using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CoOpHorror.Gameplay;
using CoOpHorror.Player;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // HIGHEST RULE check (AGENTS.md, "hitboxes match the models exactly"). On a voxel grid around each object:
    // model = the solid space of its visible meshes, hit = the solid space of its solid colliders.
    // empty = hit space with no model in it (invisible collision); missing = model space with no collider.
    // The shell of the model counts as model (one cell), so a hull lying on the surface is not "empty".
    // Characters and monsters get their runtime bone hulls built for the check. Writes Logs/HitboxAudit.tsv.
    public static class ElecMoleHitboxAudit
    {
        public const float FlagShare = 0.10f;   // more than this share empty or missing ...
        public const float FlagLitres = 0.5f;   // ... and more than this much of it: flagged

        public struct Result { public string Name; public float HitL, ModelL, EmptyL, MissL; public int Colliders; public string Kinds; }

        [MenuItem("CoOp/Audit/Hitboxes")]
        public static string Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("object\tcolliders\tkinds\thitL\tmodelL\temptyL\temptyPct\tmissL\tmissPct\tflag");
            var flagged = new List<string>();
            // Prefabs are measured in a scratch scene, so the audit never leaves the open scene modified (a dirty
            // scene stops the 2-player test scenario at Unity's "save changes?" dialog).
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scratch = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scratch);
            try
            {
            foreach (var folder in new[] { "Assets/_Game/Map/Net", "Assets/_Game/Map/Furniture", "Assets/_Game/Map/Decor", "Assets/_Game/Prefabs" })
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                // a film of light on the floor, nothing you could bump into: a trigger on purpose
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<CoOpHorror.Gameplay.PowerPuddle>() != null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                go.hideFlags = HideFlags.DontSave;
                go.transform.position = new Vector3(5000f, 5000f, 5000f);
                try
                {
                    var bodyRoot = PrepareCharacter(go);
                    Line(sb, flagged, Measure(go, Path.GetFileNameWithoutExtension(path), bodyRoot));
                }
                finally { Object.DestroyImmediate(go); }
            }
            }
            finally
            {
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(active);
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scratch, true);
            }
            foreach (var name in ElecMoleHitboxes.ShipRoots.Concat(new[] { "Proto_ShipDoor", "Proto_Map" }))
            {
                var go = GameObject.Find(name);
                if (go == null) continue;
                if (name == "Proto_Map")
                {
                    // the cabin's own walls, floor and hull plates: each box on its own
                    foreach (var c in go.GetComponentsInChildren<Collider>())
                    {
                        if (c.isTrigger || c.transform.parent != go.transform) continue;
                        Line(sb, flagged, RunOn(c.name, new List<Collider> { c }, Visible(c.transform)));
                    }
                    continue;
                }
                Line(sb, flagged, Measure(go, name, null));
            }
            // the shop between stages: its room and every machine in it
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (!root.name.StartsWith("Proto_Shop", System.StringComparison.Ordinal)) continue;
                if (root.GetComponent<ShopArea>() == null) { Line(sb, flagged, Measure(root, root.name, null)); continue; }
                foreach (Transform child in root.transform)
                {
                    var solid = child.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToList();
                    if (solid.Count == 0 && child.GetComponentInChildren<Renderer>() == null) continue;
                    Line(sb, flagged, RunOn(root.name + "/" + child.name, solid, Visible(child)));
                }
            }
            foreach (var guid in AssetDatabase.FindAssets("t:HullSet", new[] { ElecMoleHitboxes.SkinnedDir }))
            {
                var set = AssetDatabase.LoadAssetAtPath<HullSet>(AssetDatabase.GUIDToAssetPath(guid));
                var stale = !CurrentMeshes().TryGetValue(set.Source, out var mesh) || !set.Matches(mesh);
                if (stale) { flagged.Add(set.Source + " (baked hulls out of date)"); sb.AppendLine($"{set.Source}\t\t\t\t\t\t\t\t\tSTALE"); }
            }
            var file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "HitboxAudit.tsv"));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, sb.ToString());
            var summary = flagged.Count == 0 ? "[Hitboxes] audit clean" : $"[Hitboxes] {flagged.Count} flagged: " + string.Join(", ", flagged);
            if (flagged.Count == 0) Debug.Log(summary + " -> " + file); else Debug.LogWarning(summary + " -> " + file);
            return summary;
        }

        private static Dictionary<string, Mesh> CurrentMeshes()
        {
            var d = new Dictionary<string, Mesh>();
            foreach (var path in ElecMoleHitboxes.CharacterPrefabs())
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (p == null) continue;
                foreach (var smr in p.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.sharedMesh != null) d[smr.sharedMesh.name] = smr.sharedMesh;
            }
            return d;
        }

        // What Awake does at runtime for characters: the capsule / box goes, bone hulls come. Returns the
        // renderers' root to measure (a player: only its body, not the first-person arms).
        private static Transform PrepareCharacter(GameObject go)
        {
            if (go.GetComponent<TempMonster>() != null)
            {
                foreach (var c in go.GetComponents<CapsuleCollider>()) Object.DestroyImmediate(c);
                SkinnedHitboxes.Ensure(go);
                return null;
            }
            if (go.GetComponent<Corpse>() != null)
            {
                foreach (var c in go.GetComponents<BoxCollider>()) Object.DestroyImmediate(c);
                var model = go.GetComponent<Corpse>().Model;
                SkinnedHitboxes.Ensure(go, model != null ? model : go.transform);
                return model;
            }
            if (go.GetComponent<FirstPersonController>() != null)
            {
                var visual = go.GetComponent<PlayerAvatarVisual>();
                var body = visual != null && visual.BodyRoot != null ? visual.BodyRoot : go.transform;
                SkinnedHitboxes.Ensure(go, body);
                return body;
            }
            return null;
        }

        private static void Line(StringBuilder sb, List<string> flagged, Result r)
        {
            var emptyPct = r.HitL > 0 ? r.EmptyL / r.HitL : 0f;
            var missPct = r.ModelL > 0 ? r.MissL / r.ModelL : 0f;
            var flag = (emptyPct > FlagShare && r.EmptyL > FlagLitres ? "EMPTY " : "") + (missPct > FlagShare && r.MissL > FlagLitres ? "MISSING" : "");
            if (flag.Length > 0) flagged.Add(r.Name + " " + flag.Trim());
            sb.AppendLine($"{r.Name}\t{r.Colliders}\t{r.Kinds}\t{r.HitL:0.0}\t{r.ModelL:0.0}\t{r.EmptyL:0.0}\t{emptyPct * 100f:0}\t{r.MissL:0.0}\t{missPct * 100f:0}\t{flag.Trim()}");
        }

        public static Result Measure(GameObject root, string name, Transform bodyRoot)
        {
            var cols = root.GetComponentsInChildren<Collider>(false).Where(c => c.enabled && !c.isTrigger && !(c is CharacterController)).ToList();
            return RunOn(name, cols, Visible(bodyRoot != null ? bodyRoot : root.transform));
        }

        public static List<(Mesh mesh, Matrix4x4 m)> Visible(Transform root)
        {
            var list = new List<(Mesh, Matrix4x4)>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                    list.Add((mf.sharedMesh, r.transform.localToWorldMatrix));
                else if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null)
                {
                    var baked = new Mesh(); sk.BakeMesh(baked, true);
                    list.Add((baked, sk.transform.localToWorldMatrix));
                }
            }
            return list;
        }

        public static Result RunOn(string name, List<Collider> cols, List<(Mesh mesh, Matrix4x4 m)> meshes)
        {
            Physics.SyncTransforms();
            var res = new Result { Name = name, Colliders = cols.Count, Kinds = string.Join(",", cols.GroupBy(c => Kind(c)).Select(g => g.Key + g.Count())) };
            if (cols.Count == 0 && meshes.Count == 0) return res;
            var b = new Bounds();
            var first = true;
            foreach (var c in cols) { if (first) { b = c.bounds; first = false; } else b.Encapsulate(c.bounds); }
            foreach (var (mesh, m) in meshes) foreach (var vv in mesh.vertices) { var w = m.MultiplyPoint3x4(vv); if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w); }
            var cell = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / 44f;
            cell = Mathf.Max(cell, 0.008f);
            b.Expand(cell * 4f);
            var n = new Vector3Int(Mathf.CeilToInt(b.size.x / cell), Mathf.CeilToInt(b.size.y / cell), Mathf.CeilToInt(b.size.z / cell));
            var model = Solid(meshes, b.min, cell, n);
            // for MISSING, each part on its own: a hollow that only parts together close (an oven behind its door, a
            // door that opens) is a real hollow, not solid that lacks a hitbox
            var own = new bool[model.Length];
            // (a cube with its own unit BoxCollider is exact by construction; a rug is thinner than a cell)
            bool Exact((Mesh mesh, Matrix4x4 m) part) => part.mesh.name == "Cube" && cols.OfType<BoxCollider>().Any(bc => bc.size == Vector3.one && bc.center == Vector3.zero && bc.transform.localToWorldMatrix == part.m);
            if (meshes.Count == 1 && !Exact(meshes[0])) own = model;
            else foreach (var part in meshes.Where(p => !Exact(p))) { var s = Solid(new List<(Mesh, Matrix4x4)> { part }, b.min, cell, n); for (var i = 0; i < own.Length; i++) own[i] |= s[i]; }
            // collider solid
            var hitSurface = new bool[n.x * n.y * n.z];
            var hit = new bool[n.x * n.y * n.z];
            var concave = cols.OfType<MeshCollider>().Where(mc => !mc.convex && mc.sharedMesh != null).ToList();
            if (concave.Count > 0)
            {
                var cm = Solid(concave.Select(mc => (mc.sharedMesh, mc.transform.localToWorldMatrix)).ToList(), b.min, cell, n);
                for (var i = 0; i < hit.Length; i++) hit[i] |= cm[i];
            }
            var prim = cols.Where(c => !(c is MeshCollider mc && !mc.convex)).ToList();
            if (prim.Count > 0)
            {
                for (var x = 0; x < n.x; x++) for (var y = 0; y < n.y; y++) for (var z = 0; z < n.z; z++)
                {
                    var p = b.min + new Vector3((x + 0.5f) * cell, (y + 0.5f) * cell, (z + 0.5f) * cell);
                    foreach (var c in prim)
                    {
                        var cb = c.bounds; cb.Expand(cell);
                        if (!cb.Contains(p)) continue;
                        if (Inside(c, p, cell * 0.5f)) { hit[(x * n.y + y) * n.z + z] = true; break; }
                    }
                }
            }
            // model dilated by one cell so the rasterized shell does not count as empty
            var dil = Dilate(model, n);
            var hitDil = Dilate(hit, n);
            int hc = 0, mcnt = 0, empty = 0, miss = 0;
            for (var i = 0; i < hit.Length; i++)
            {
                if (hit[i]) { hc++; if (!dil[i]) empty++; }
                if (model[i]) mcnt++;
                if (own[i] && !hitDil[i]) miss++;
            }
            var v = cell * cell * cell * 1000f;
            res.HitL = hc * v; res.ModelL = mcnt * v; res.EmptyL = empty * v; res.MissL = miss * v;
            return res;
        }

        static string Kind(Collider c) => c switch
        {
            BoxCollider => "Box", SphereCollider => "Sphere", CapsuleCollider => "Capsule", CharacterController => "CC",
            MeshCollider mc => mc.convex ? "Hull" : "Mesh", _ => c.GetType().Name,
        };

        // within reach of the cell centre: a collider thinner than a cell (a rug) still fills its cells
        static bool Inside(Collider c, Vector3 p, float reach)
        {
            if (c is CharacterController cc)
            {
                var t = cc.transform; var center = t.TransformPoint(cc.center);
                var s = t.lossyScale; var r = cc.radius * Mathf.Max(s.x, s.z); var h = Mathf.Max(cc.height * s.y, 2 * r);
                var a = center + Vector3.up * (h / 2 - r); var bb = center - Vector3.up * (h / 2 - r);
                var ab = a - bb; var tt = Mathf.Clamp01(Vector3.Dot(p - bb, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                return (p - (bb + ab * tt)).sqrMagnitude <= (r + reach) * (r + reach);
            }
            var q = c.ClosestPoint(p);
            return (q - p).sqrMagnitude <= reach * reach;
        }

        static bool[] Dilate(bool[] a, Vector3Int n)
        {
            var o = (bool[])a.Clone();
            for (var x = 0; x < n.x; x++) for (var y = 0; y < n.y; y++) for (var z = 0; z < n.z; z++)
            {
                if (!a[(x * n.y + y) * n.z + z]) continue;
                for (var dx = -1; dx <= 1; dx++) for (var dy = -1; dy <= 1; dy++) for (var dz = -1; dz <= 1; dz++)
                {
                    int X = x + dx, Y = y + dy, Z = z + dz;
                    if (X < 0 || Y < 0 || Z < 0 || X >= n.x || Y >= n.y || Z >= n.z) continue;
                    o[(X * n.y + Y) * n.z + Z] = true;
                }
            }
            return o;
        }

        // rasterize triangles into cells, flood the outside from the border, solid = not outside
        public static bool[] Solid(List<(Mesh mesh, Matrix4x4 m)> meshes, Vector3 min, float cell, Vector3Int n)
        {
            var surf = new bool[n.x * n.y * n.z];
            foreach (var (mesh, m) in meshes)
            {
                var vs = mesh.vertices; var tris = mesh.triangles;
                for (var i = 0; i < tris.Length; i += 3)
                {
                    var a = m.MultiplyPoint3x4(vs[tris[i]]); var bq = m.MultiplyPoint3x4(vs[tris[i + 1]]); var c = m.MultiplyPoint3x4(vs[tris[i + 2]]);
                    var len = Mathf.Max((bq - a).magnitude, Mathf.Max((c - a).magnitude, (c - bq).magnitude));
                    var steps = Mathf.Clamp(Mathf.CeilToInt(len / (cell * 0.5f)), 1, 400);
                    for (var u = 0; u <= steps; u++) for (var w = 0; w <= steps - u; w++)
                    {
                        var p = a + (bq - a) * (u / (float)steps) + (c - a) * (w / (float)steps);
                        var x = Mathf.FloorToInt((p.x - min.x) / cell); var y = Mathf.FloorToInt((p.y - min.y) / cell); var z = Mathf.FloorToInt((p.z - min.z) / cell);
                        if (x < 0 || y < 0 || z < 0 || x >= n.x || y >= n.y || z >= n.z) continue;
                        surf[(x * n.y + y) * n.z + z] = true;
                    }
                }
            }
            var outside = ElecMoleHitboxes.Outside(surf, n);
            for (var i = 0; i < outside.Length; i++) outside[i] = !outside[i];
            return outside;
        }
    }
}
