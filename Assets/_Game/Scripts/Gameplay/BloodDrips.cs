using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Gameplay
{
    // Falling drops of blood (presentation only, local to each peer): from a body being carried or lying in
    // its blood, and where a pool runs off an edge. Each drop falls under gravity, stretched along its fall,
    // and where it lands it becomes blood on the ground (BloodPool.Drip: added to a pool already there, or a
    // splat of its own that runs down a slope like any other blood).
    public sealed class BloodDrips : MonoBehaviour
    {
        private const int MaxDrops = 96;
        private static readonly Vector3 Gravity = new(0f, -9.81f, 0f);

        private struct Drop
        {
            public Vector3 Position, Velocity;
            public float Litres, Radius;
            public float Stays;   // seconds its splat stays (0: for good)
            public Transform Ignore;
            public float Age;
        }

        private static BloodDrips instance;
        private static Mesh dropMesh;
        private static Material dropMaterial;
        private readonly List<Drop> drops = new();
        private readonly List<Transform> shown = new();
        private static readonly RaycastHit[] Hits = new RaycastHit[128];
        private float fallBudget;

        private static BloodDrips Instance
        {
            get
            {
                if (instance == null) instance = new GameObject("BloodDrips").AddComponent<BloodDrips>();
                return instance;
            }
        }

        // A drop leaving `from` (litres: ~0.002-0.01 for a drip) with a starting velocity.
        public static void Emit(Vector3 from, Vector3 velocity, float litres, Transform ignore, float stays = 0f)
        {
            var self = Instance;
            if (self.drops.Count >= MaxDrops) return;
            self.drops.Add(new Drop
            {
                Position = from,
                Velocity = velocity,
                Litres = litres,
                Radius = Mathf.Clamp(Mathf.Pow(litres * 0.001f * 0.75f / Mathf.PI, 1f / 3f), 0.004f, 0.012f),
                Ignore = ignore,
                Stays = stays,
            });
        }

        // Blood running off an edge (BloodPool): turned into a thin stream of drops, a few per second.
        public static void Fall(Vector3 from, float litres)
        {
            var self = Instance;
            self.fallBudget += litres;
            if (self.fallBudget < 0.004f) return;
            Emit(from + Random.insideUnitSphere * 0.01f, Vector3.down * 0.2f, self.fallBudget, null);
            self.fallBudget = 0f;
        }

        public static void ClearAll()
        {
            if (instance == null) return;
            instance.drops.Clear();
        }

        private void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (var i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.Age += dt;
                var step = d.Velocity * dt + 0.5f * dt * dt * Gravity;
                d.Velocity += Gravity * dt;
                var length = step.magnitude;
                if (length > 1e-6f && Cast(d.Position, step / length, length + d.Radius, d.Ignore, out var hit))
                {
                    // landed: blood on what it hit (a wall or the side of something: it runs down to the foot)
                    var at = hit.point;
                    if (hit.normal.y < 0.5f) at = hit.point + hit.normal * 0.02f + Vector3.down * 0.01f;
                    if (hit.normal.y >= 0.5f) BloodPool.Drip(at, d.Litres, d.Ignore, d.Stays);
                    else { d.Position = at; d.Velocity = Vector3.down * 0.3f; drops[i] = d; continue; }
                    drops.RemoveAt(i);
                    continue;
                }
                d.Position += step;
                if (d.Age > 6f || d.Position.y < -200f) { drops.RemoveAt(i); continue; }
                drops[i] = d;
            }
            Show();
        }

        private static bool Cast(Vector3 from, Vector3 direction, float distance, Transform ignore, out RaycastHit best)
        {
            best = default;
            var count = Physics.RaycastNonAlloc(from, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            var found = false;
            for (var k = 0; k < count; k++)
            {
                var c = Hits[k].collider;
                if (c == null || (ignore != null && c.transform.IsChildOf(ignore)) || SkinnedHitboxes.IsPlayerBody(c)) continue;
                if (!found || Hits[k].distance < best.distance) { best = Hits[k]; found = true; }
            }
            return found;
        }

        // One small mesh object per drop in flight, stretched along its velocity.
        private void Show()
        {
            while (shown.Count < drops.Count)
            {
                var go = new GameObject("Drop");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = DropMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = DropMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                shown.Add(go.transform);
            }
            for (var i = 0; i < shown.Count; i++)
            {
                var t = shown[i];
                var active = i < drops.Count;
                if (t.gameObject.activeSelf != active) t.gameObject.SetActive(active);
                if (!active) continue;
                var d = drops[i];
                var speed = d.Velocity.magnitude;
                var along = speed > 0.01f ? d.Velocity / speed : Vector3.down;
                t.SetPositionAndRotation(d.Position, Quaternion.FromToRotation(Vector3.up, along));
                t.localScale = new Vector3(d.Radius * 2f, d.Radius * 2f * (1f + Mathf.Min(speed * 0.35f, 2.5f)), d.Radius * 2f);
            }
        }

        private static Mesh DropMesh
        {
            get
            {
                if (dropMesh != null) return dropMesh;
                var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dropMesh = temp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(temp);
                return dropMesh;
            }
        }

        private static Material DropMaterial
        {
            get
            {
                if (dropMaterial != null) return dropMaterial;
                // the pools' shader, drawn solid (a drop has no wet edge)
                dropMaterial = new Material(BloodPool.SharedMaterial) { name = "Blood drop (runtime)" };
                dropMaterial.SetFloat("_Solid", 1f);
                return dropMaterial;
            }
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
