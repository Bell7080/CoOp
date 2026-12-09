using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The clock spider's webs (every peer draws them; the host also keeps where they are).
    //
    // The host decides where a web goes (TempMonster.Webs) and tells every peer once; each peer draws it as a
    // quad with the procedural SpiderWeb shader, spun out from the hub over half a second. Webs on the floor are
    // sticky: walking through one slows a player and tears it, and its spider feels the tug. Old webs go when a
    // spider has spun too many. Presentation only on clients: nothing here is gameplay state there.
    public static class SpiderWebs
    {
        public const int MaxPerSpider = 18;
        public const float GrowSeconds = 0.6f;
        public const float TearSeconds = 1.2f;

        private sealed class Web
        {
            public int Id;
            public ulong Owner;
            public GameObject Go;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
            public float Born, TornAt = -1f;
            public Vector3 Position, Normal;
            public float Size;
        }

        private static readonly List<Web> Webs = new();
        private static Mesh quad;
        private static Material material;
        private static Transform root;
        private static readonly int GrowId = Shader.PropertyToID("_Grow");
        private static readonly int TearId = Shader.PropertyToID("_Tear");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int WidthId = Shader.PropertyToID("_Width");

        public static int Count => Webs.Count;

        // Every peer: draw a new web. normal: out of the surface; along: which way its quad's up points.
        public static void Spawn(int id, ulong owner, Vector3 position, Vector3 normal, Vector3 along, float size, float seed)
        {
            Remove(id);
            EnsureShared();
            if (material == null) return;
            normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            along = Vector3.ProjectOnPlane(along, normal);
            if (along.sqrMagnitude < 0.0001f) along = Vector3.ProjectOnPlane(Vector3.forward, normal);
            if (along.sqrMagnitude < 0.0001f) along = Vector3.ProjectOnPlane(Vector3.right, normal);
            var go = new GameObject("SpiderWeb");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(position + normal * 0.012f, Quaternion.LookRotation(normal, along.normalized));
            go.transform.localScale = new Vector3(size, size, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var web = new Web
            {
                Id = id, Owner = owner, Go = go, Renderer = r, Block = new MaterialPropertyBlock(),
                Born = Time.time, Position = position, Normal = normal, Size = size,
            };
            web.Block.SetFloat(SeedId, seed);
            web.Block.SetFloat(WidthId, Mathf.Clamp(0.0075f / Mathf.Max(0.5f, size), 0.0035f, 0.009f));
            web.Block.SetFloat(GrowId, 0.05f);
            web.Block.SetFloat(TearId, 0f);
            r.SetPropertyBlock(web.Block);
            Webs.Add(web);
            // a spider that has spun too many: its oldest web goes
            var mine = 0;
            for (var i = Webs.Count - 1; i >= 0; i--)
                if (Webs[i].Owner == owner && Webs[i].TornAt < 0f && ++mine > MaxPerSpider) Tear(Webs[i].Id);
        }

        // Every peer: a player walked through it (or it is the oldest): it breaks up and fades.
        public static void Tear(int id)
        {
            foreach (var w in Webs)
                if (w.Id == id && w.TornAt < 0f) w.TornAt = Time.time;
        }

        public static void Remove(int id)
        {
            for (var i = Webs.Count - 1; i >= 0; i--)
            {
                if (Webs[i].Id != id) continue;
                if (Webs[i].Go != null) Object.Destroy(Webs[i].Go);
                Webs.RemoveAt(i);
            }
        }

        // Every peer: a spider's webs all go (a new stage, the spider gone).
        public static void Clear(ulong owner)
        {
            for (var i = Webs.Count - 1; i >= 0; i--)
            {
                if (Webs[i].Owner != owner) continue;
                if (Webs[i].Go != null) Object.Destroy(Webs[i].Go);
                Webs.RemoveAt(i);
            }
        }

        // Host: the first whole floor web of this spider under a player standing at "feet" (null: none).
        public static bool FindFloorWeb(ulong owner, Vector3 feet, out int id, out Vector3 at)
        {
            id = -1;
            at = default;
            foreach (var w in Webs)
            {
                if (w.Owner != owner || w.TornAt >= 0f || w.Normal.y < 0.7f || Time.time - w.Born < GrowSeconds) continue;
                var flat = new Vector2(feet.x - w.Position.x, feet.z - w.Position.z);
                if (flat.magnitude > w.Size * 0.42f || Mathf.Abs(feet.y - w.Position.y) > 0.5f) continue;
                id = w.Id;
                at = w.Position;
                return true;
            }
            return false;
        }

        // Every peer, once a frame (TempMonster.Update calls it through the first spider): grow and fade.
        public static void Tick()
        {
            for (var i = Webs.Count - 1; i >= 0; i--)
            {
                var w = Webs[i];
                if (w.Go == null) { Webs.RemoveAt(i); continue; }
                var grow = Mathf.Clamp01((Time.time - w.Born) / GrowSeconds);
                var tear = w.TornAt < 0f ? 0f : Mathf.Clamp01((Time.time - w.TornAt) / TearSeconds);
                if (tear >= 1f) { Object.Destroy(w.Go); Webs.RemoveAt(i); continue; }
                if (grow >= 1f && tear <= 0f && w.Block.GetFloat(GrowId) >= 1f) continue;
                w.Block.SetFloat(GrowId, Mathf.Max(0.05f, 1f - (1f - grow) * (1f - grow)));
                w.Block.SetFloat(TearId, tear);
                w.Renderer.SetPropertyBlock(w.Block);
            }
        }

        private static void EnsureShared()
        {
            if (root == null) root = new GameObject("SpiderWebs").transform;
            if (material == null)
            {
                var shader = Resources.Load<Shader>("SpiderWeb");
                if (shader != null) material = new Material(shader) { name = "SpiderWeb (runtime)" };
            }
            if (quad != null) return;
            quad = new Mesh { name = "WebQuad" };
            quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            quad.SetNormals(new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward }); // (+z: out of the surface)
            quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            quad.RecalculateBounds();
        }
    }
}
