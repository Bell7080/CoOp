using System.Collections.Generic;
using CoOpHorror.Map;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Gameplay
{
    // Spilled blood as a thin liquid on whatever is under it (presentation only; every peer runs its own).
    // A square grid of cells is laid over the ground: each cell's height comes from a ray straight down, so
    // the blood lies on floors, steps, ramps, table tops and around furniture legs and walls (cells inside a
    // solid are walls). Blood is poured in at the wound and flows from each cell to lower neighbours (by the
    // height of the ground plus the blood on it), so it spreads into a puddle on the flat, runs down slopes in
    // a trail, falls off edges onto the floor below and stops at a thin film (a little thicker or thinner from
    // cell to cell, which gives it a ragged edge). The surface is a mesh lying on the cells, drawn with a
    // smooth, wet edge by the CoOp/BloodPool shader. Small pools (splats from drips) are the same thing on a
    // finer, smaller grid; a drip landing on blood already there just adds to it.
    // The pool is its own object: it stays where it was spilled whatever happens to the body.
    public sealed class BloodPool : MonoBehaviour
    {
        private const float Film = 0.0011f;        // m of blood a cell keeps (it stops flowing below this)
        private const float FlowRate = 9f;         // per second: share of a height difference that flows on
        private const float MaxStep = 0.06f;       // ground steps up to this are drawn as one bent surface
        private const float SimStep = 1f / 60f;
        private const int MaxBigPools = 8, MaxSplats = 140;

        private static readonly List<BloodPool> All = new();
        private static Material material;
        private static readonly RaycastHit[] Hits = new RaycastHit[128];
        private static readonly Collider[] Overlaps = new Collider[128];

        private int n;
        private float cell;
        private Vector3 corner;                 // world position of cell (0,0)'s lower corner, at the reference height
        private float[] ground;                 // ground height per cell; NaN = nothing below; +inf = inside a wall
        private Vector3[] normal;
        private float[] blood, retain, flow, rough;
        private int sourceCell;
        private float sourceLeft, sourceRate, sourceRadius;
        private float quietFor, rebuildIn, age;
        private bool isSplat;
        private float stays;                    // a hurt mole's trail: gone after this many seconds (0: it stays)
        private const float FadeSeconds = 6f;   // drying away at the end of that
        private float Fade => stays > 0f ? Mathf.Clamp01((stays - age) / FadeSeconds) : 1f;
        public static int TrailCount { get { var c = 0; foreach (var p in All) if (p != null && p.stays > 0f) c++; return c; } }
        private Mesh mesh;
        private MeshFilter filter;
        private readonly List<Vector3> verts = new();
        private readonly List<Vector3> norms = new();
        private readonly List<Color> colors = new();
        private readonly List<int> tris = new();

        static BloodPool()
        {
            StageMap.Rebuilt += ClearAll;
        }

        // A pool spilled at a point on the ground: `litres` poured in at the centre over `seconds`.
        public static BloodPool Spill(Vector3 at, float litres, float seconds, Transform ignore, int seed)
            => Create(at, 64, 0.045f, litres, seconds, 0.12f, ignore, seed, false);

        // A drip landed: added to blood already there, else a small splat of its own.
        public static void Drip(Vector3 at, float litres, Transform ignore, float stays = 0f)
        {
            foreach (var pool in All)
                if (pool != null && pool.Catch(at, litres)) return;
            var splat = Create(at, 12, 0.02f, litres, 0.05f, 0.015f, ignore, Random.Range(0, 100000), true);
            if (splat != null) splat.stays = stays;
        }

        public static void ClearAll()
        {
            foreach (var pool in All) if (pool != null) Destroy(pool.gameObject);
            All.Clear();
            BloodDrips.ClearAll();
        }

        private static BloodPool Create(Vector3 at, int size, float cellSize, float litres, float seconds, float radius, Transform ignore, int seed, bool splat)
        {
            var go = new GameObject(splat ? "BloodSplat" : "BloodPool");
            var pool = go.AddComponent<BloodPool>();
            pool.isSplat = splat;
            pool.Sample(at, size, cellSize, ignore, seed);
            pool.sourceLeft = litres * 0.001f; // m³
            pool.sourceRate = pool.sourceLeft / Mathf.Max(0.01f, seconds);
            pool.sourceRadius = radius;
            All.Add(pool);
            Trim(splat);
            return pool;
        }

        private static void Trim(bool splats)
        {
            var count = 0;
            for (var i = All.Count - 1; i >= 0; i--)
            {
                var p = All[i];
                if (p == null) { All.RemoveAt(i); continue; }
                if (p.isSplat != splats) continue;
                count++;
                if (count > (splats ? MaxSplats : MaxBigPools)) { Destroy(p.gameObject); All.RemoveAt(i); }
            }
        }

        // ---------- the ground under the grid ----------
        private void Sample(Vector3 at, int size, float cellSize, Transform ignore, int seed)
        {
            n = size;
            cell = cellSize;
            corner = new Vector3(at.x - n * cell * 0.5f, at.y, at.z - n * cell * 0.5f);
            ground = new float[n * n];
            normal = new Vector3[n * n];
            blood = new float[n * n];
            flow = new float[n * n];
            retain = new float[n * n];
            rough = new float[n * n];
            var top = at.y + (isSplat ? 0.12f : 0.4f);
            var reach = isSplat ? 0.4f : 3f;
            var ox = (seed % 1000) * 0.37f;
            var oz = (seed / 1000 % 1000) * 0.41f;
            for (var z = 0; z < n; z++)
            for (var x = 0; x < n; x++)
            {
                var i = z * n + x;
                var p = new Vector3(corner.x + (x + 0.5f) * cell, top, corner.z + (z + 0.5f) * cell);
                // a little more or less blood stays on each cell: a ragged, natural edge
                var noise = Mathf.PerlinNoise(ox + x * cell * 4.5f, oz + z * cell * 4.5f) * 0.7f
                          + Mathf.PerlinNoise(ox * 2f + x * cell * 13f, oz * 2f + z * cell * 13f) * 0.3f;
                retain[i] = Film * Mathf.Lerp(0.55f, 1.6f, noise);
                // no floor is perfectly flat: a millimetre or two of unevenness makes a running stream wander
                // and split into rivulets instead of sliding down as one straight band
                rough[i] = (Mathf.PerlinNoise(oz + x * cell * 7f, ox + z * cell * 7f) - 0.5f) * 0.009f
                         + (Mathf.PerlinNoise(oz * 3f + x * cell * 23f, ox * 3f + z * cell * 23f) - 0.5f) * 0.003f;
                if (Inside(p, ignore)) { ground[i] = float.PositiveInfinity; continue; }
                if (Down(p, reach, ignore, out var hit))
                {
                    ground[i] = hit.point.y;
                    normal[i] = hit.normal;
                }
                else ground[i] = float.NaN;
            }
            sourceCell = (n / 2) * n + n / 2;
            // the wound is where the body lies, even if the centre cell is a hole: the nearest ground cell
            if (!Ground(sourceCell))
                for (var r = 1; r < n / 2 && !Ground(sourceCell); r++)
                    for (var dz = -r; dz <= r; dz++)
                    for (var dx = -r; dx <= r; dx++)
                    {
                        var c = (n / 2 + dz) * n + n / 2 + dx;
                        if (Ground(c)) { sourceCell = c; dz = r + 1; break; }
                    }
            var origin = sourceCell;
            if (Ground(origin)) corner.y = ground[origin];
        }

        private bool Ground(int i) => !float.IsNaN(ground[i]) && !float.IsPositiveInfinity(ground[i]);

        private static bool Skip(Collider c, Transform ignore)
        {
            if (c == null || c.isTrigger) return true;
            if (ignore != null && c.transform.IsChildOf(ignore)) return true;
            if (SkinnedHitboxes.IsPlayerBody(c)) return true; // (a living player's hulls are not ground)
            var body = c.attachedRigidbody;
            return body != null && !body.isKinematic; // loose things (bodies, props) are not ground
        }

        private static bool Down(Vector3 from, float reach, Transform ignore, out RaycastHit best)
        {
            best = default;
            var count = Physics.RaycastNonAlloc(from, Vector3.down, Hits, reach, ~0, QueryTriggerInteraction.Ignore);
            var found = false;
            for (var k = 0; k < count; k++)
            {
                if (Skip(Hits[k].collider, ignore)) continue;
                if (!found || Hits[k].distance < best.distance) { best = Hits[k]; found = true; }
            }
            return found;
        }

        private static bool Inside(Vector3 p, Transform ignore)
        {
            var count = Physics.OverlapSphereNonAlloc(p, 0.005f, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (var k = 0; k < count; k++) if (!Skip(Overlaps[k], ignore)) return true;
            return false;
        }

        // A drip at `at`: kept if it falls on this pool's blood.
        private bool Catch(Vector3 at, float litres)
        {
            var x = Mathf.FloorToInt((at.x - corner.x) / cell);
            var z = Mathf.FloorToInt((at.z - corner.z) / cell);
            if (x < 0 || z < 0 || x >= n || z >= n) return false;
            var i = z * n + x;
            if (!Ground(i) || blood[i] < retain[i] * 0.5f || Mathf.Abs(at.y - ground[i]) > 0.04f) return false;
            blood[i] += litres * 0.001f / (cell * cell);
            quietFor = 0f;
            return true;
        }

        // ---------- flowing ----------
        private float simTime;

        private void Update()
        {
            age += Time.deltaTime;
            if (stays > 0f && age >= stays) { Destroy(gameObject); return; }
            if (stays > 0f && age > stays - FadeSeconds && (rebuildIn -= Time.deltaTime) <= 0f) { rebuildIn = 0.25f; Rebuild(); return; }
            if (quietFor > 1.5f && sourceLeft <= 0f) return; // settled: nothing to do
            simTime += Mathf.Min(Time.deltaTime, 0.1f);
            var moved = 0f;
            while (simTime >= SimStep)
            {
                simTime -= SimStep;
                moved += Step(SimStep);
            }
            quietFor = moved > 1e-7f || sourceLeft > 0f ? 0f : quietFor + Time.deltaTime;
            rebuildIn -= Time.deltaTime;
            if (rebuildIn <= 0f)
            {
                rebuildIn = isSplat ? 0.1f : 1f / 15f;
                Rebuild();
            }
        }

        private static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        private static readonly float[] Weight = { 1f, 1f, 1f, 1f, 0.7071f, 0.7071f, 0.7071f, 0.7071f };
        private readonly float[] share = new float[8];

        private float Step(float dt)
        {
            // pour from the wound (a little disc of cells)
            if (sourceLeft > 0f)
            {
                var amount = Mathf.Min(sourceLeft, sourceRate * dt);
                sourceLeft -= amount;
                // flow slows down as the body empties
                sourceRate = Mathf.Max(sourceRate * Mathf.Exp(-0.25f * dt), 0.00002f);
                var sx = sourceCell % n;
                var sz = sourceCell / n;
                var r = Mathf.Max(1, Mathf.RoundToInt(sourceRadius / cell));
                var cells = 0;
                for (var dz = -r; dz <= r; dz++) for (var dx = -r; dx <= r; dx++)
                    if (dx * dx + dz * dz <= r * r && In(sx + dx, sz + dz) && Ground((sz + dz) * n + sx + dx)) cells++;
                if (cells > 0)
                    for (var dz = -r; dz <= r; dz++) for (var dx = -r; dx <= r; dx++)
                        if (dx * dx + dz * dz <= r * r && In(sx + dx, sz + dz) && Ground((sz + dz) * n + sx + dx))
                            blood[(sz + dz) * n + sx + dx] += amount / cells / (cell * cell);
            }

            System.Array.Clear(flow, 0, flow.Length);
            var moved = 0f;
            var k = Mathf.Min(0.24f, FlowRate * dt);
            for (var z = 0; z < n; z++)
            for (var x = 0; x < n; x++)
            {
                var i = z * n + x;
                var w = blood[i];
                if (w <= retain[i] || !Ground(i)) continue;
                var level = ground[i] + rough[i] + w;
                var total = 0f;
                var drop = 0f;
                for (var d = 0; d < 8; d++)
                {
                    share[d] = 0f;
                    var nx = x + Dx[d];
                    var nz = z + Dz[d];
                    if (!In(nx, nz)) { share[d] = 0f; continue; } // the grid's edge holds it (it is big enough)
                    var j = nz * n + nx;
                    if (float.IsPositiveInfinity(ground[j])) continue; // wall
                    var other = float.IsNaN(ground[j]) ? ground[i] - 1f : ground[j] + rough[j] + blood[j];
                    var diff = level - other;
                    if (diff <= 0f) continue;
                    // most of it goes the steepest way down (a stream keeps narrow instead of fanning out)
                    share[d] = diff * Mathf.Min(diff, 0.02f) * Weight[d];
                    total += share[d];
                    drop += diff * Weight[d];
                }
                if (total <= 0f) continue;
                // thin blood barely moves, a thicker run moves freely: a spill on a slope breaks into a few
                // runs (fingers) instead of sliding down as one sheet
                var excess = w - retain[i];
                var mobility = Mathf.Clamp01(excess / (Film * 3f));
                var outflow = Mathf.Min(excess, drop * k * mobility);
                if (outflow <= 0f) continue;
                flow[i] -= outflow;
                moved += outflow;
                for (var d = 0; d < 8; d++)
                {
                    if (share[d] <= 0f) continue;
                    var j = (z + Dz[d]) * n + x + Dx[d];
                    var part = outflow * share[d] / total;
                    if (float.IsNaN(ground[j])) continue; // off the edge into nothing: gone
                    flow[j] += part;
                    // a drop of more than a step: it falls, so the fall shows as drips
                    if (ground[i] - ground[j] > 0.12f && part > 0.00002f)
                        BloodDrips.Fall(new Vector3(corner.x + (x + 0.5f + Dx[d] * 0.8f) * cell, ground[i] + 0.005f, corner.z + (z + 0.5f + Dz[d] * 0.8f) * cell), part * cell * cell * 1000f);
                }
            }
            for (var i = 0; i < blood.Length; i++) blood[i] = Mathf.Max(0f, blood[i] + flow[i]);
            return moved;
        }

        private bool In(int x, int z) => x >= 0 && z >= 0 && x < n && z < n;

        // ---------- the surface ----------
        private float Wet(int x, int z)
        {
            if (!In(x, z)) return 0f;
            var i = z * n + x;
            return Ground(i) ? blood[i] / Film : 0f;
        }

        private void Rebuild()
        {
            if (mesh == null)
            {
                mesh = new Mesh { name = "Blood" };
                mesh.MarkDynamic();
                filter = gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                var r = gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = SharedMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
            verts.Clear(); norms.Clear(); colors.Clear(); tris.Clear();
            for (var z = 0; z < n; z++)
            for (var x = 0; x < n; x++)
            {
                var i = z * n + x;
                if (!Ground(i)) continue;
                // corners: the blood at each corner is the average of the 4 cells around it
                var c00 = Corner(x, z); var c10 = Corner(x + 1, z); var c01 = Corner(x, z + 1); var c11 = Corner(x + 1, z + 1);
                if (Mathf.Max(Mathf.Max(c00, c10), Mathf.Max(c01, c11)) < 0.3f) continue;
                var start = verts.Count;
                AddCorner(x, z, i, c00);
                AddCorner(x + 1, z, i, c10);
                AddCorner(x, z + 1, i, c01);
                AddCorner(x + 1, z + 1, i, c11);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                tris.Add(start + 1); tris.Add(start + 2); tris.Add(start + 3);
            }
            mesh.Clear();
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        private float Corner(int cx, int cz) => (Wet(cx - 1, cz - 1) + Wet(cx, cz - 1) + Wet(cx - 1, cz) + Wet(cx, cz)) * 0.25f * Fade;

        // A corner of cell i: on the ground, bent to its neighbours' ground where the step is small (so the
        // blood follows slopes and the rounded edge of a step instead of floating off it), raised by the blood.
        private void AddCorner(int cx, int cz, int i, float wet)
        {
            var h = 0f; var depth = 0f; var count = 0; var nrm = Vector3.zero;
            for (var dz = -1; dz <= 0; dz++)
            for (var dx = -1; dx <= 0; dx++)
            {
                var x = cx + dx; var z = cz + dz;
                if (!In(x, z)) continue;
                var j = z * n + x;
                if (!Ground(j) || Mathf.Abs(ground[j] - ground[i]) > MaxStep) continue;
                h += ground[j]; depth += blood[j]; nrm += normal[j]; count++;
            }
            if (count == 0) { h = ground[i]; depth = blood[i]; nrm = normal[i]; count = 1; }
            h /= count; depth /= count;
            verts.Add(new Vector3(corner.x + cx * cell, h + 0.002f + Mathf.Min(depth, 0.006f), corner.z + cz * cell));
            norms.Add(nrm.sqrMagnitude > 1e-6f ? nrm.normalized : Vector3.up);
            // r: how wet (the shader's edge is at 0.5), g: depth (darker where it is deep), b: age (drying)
            colors.Add(new Color(Mathf.Min(wet, 8f) / 8f, Mathf.Clamp01(depth / (Film * 5f)), Mathf.Clamp01(age / 90f), 1f));
        }

        public static Material SharedMaterial
        {
            get
            {
                if (material != null) return material;
                var shader = Resources.Load<Shader>("BloodPool");
                material = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = "Blood (runtime)" };
                return material;
            }
        }

        private void OnDestroy()
        {
            All.Remove(this);
            if (mesh != null) Destroy(mesh);
        }
    }
}
