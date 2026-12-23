using System.Collections.Generic;
using CoOpHorror.Map;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Mains leads. Every big appliance (TempMonster.BigWatts and up) that stands by a wall has one running to a socket on
    // it. The creature that poses as one has a lead too, but it just lies there with the plug out. Built on every peer
    // from the map it already has; static and exactly as solid as it looks.
    public static class WallCord
    {
        public const float Reach = 2.2f, Thick = 0.011f;
        private static Material rubber, plate;

        public static bool Plugged(Transform appliance)
        {
            var t = appliance.Find("Cord");
            return t != null;
        }

        // A real appliance: from its back to the nearest wall. False: no wall within reach (no lead shows, then).
        public static bool Plug(Transform appliance)
        {
            if (appliance.Find("Cord") != null) return true;
            if (!Box(appliance, out var box)) return false;
            var back = appliance.rotation * Vector3.back;
            foreach (var way in new[] { back, appliance.rotation * Vector3.right, appliance.rotation * Vector3.left })
            {
                var inside = box.center;
                inside.y = box.min.y + Mathf.Min(0.07f, box.size.y * 0.25f);
                if (!SkinnedHitboxes.Cast(inside, way, Reach + box.extents.magnitude, appliance, null, out var hit)) continue;
                if (Mathf.Abs(hit.normal.y) > 0.2f || hit.collider.GetComponentInParent<FurniturePiece>() != null
                    || hit.collider.GetComponentInParent<Interactable>() != null || hit.collider.GetComponentInParent<Rigidbody>() != null) continue;
                var start = Edge(box, inside, way);
                var length = Vector3.Distance(start, hit.point);
                if (length > Reach || length < 0.05f) continue;
                // the socket a hand above the lead's own height, or as low as a socket sits
                var socket = hit.point + Vector3.up * 0.16f;
                var root = Root(appliance, "Cord");
                var points = new List<Vector3>();
                for (var i = 0; i <= 10; i++)
                {
                    var t = i / 10f;
                    var sag = Mathf.Min(inside.y - box.min.y - Thick * 1.2f, 0.05f) * Mathf.Sin(Mathf.Min(1f, t * 1.4f) * Mathf.PI);
                    points.Add(Vector3.Lerp(start, socket + hit.normal * 0.05f, t) - Vector3.up * (sag + 0.16f * t * (1f - t)));
                }
                points.Add(socket + hit.normal * 0.045f);
                Tube(root, points);
                Block(root, "Socket", socket + hit.normal * 0.006f, Quaternion.LookRotation(hit.normal), new Vector3(0.085f, 0.12f, 0.012f), true);
                Block(root, "Plug", socket + hit.normal * 0.03f, Quaternion.LookRotation(hit.normal), new Vector3(0.036f, 0.045f, 0.036f), false);
                return true;
            }
            return false;
        }

        // The impostor: out of its back, round its side, and the plug on the table (or the floor) for all to see.
        public static void LayLoose(Transform visual, Transform owner)
        {
            if (!Box(visual, out var box)) return;
            var right = owner.rotation * Vector3.right;
            var front = owner.rotation * Vector3.forward;
            var ground = box.min.y + Thick;
            Vector3 best = default;
            var bestSide = 0f;
            var bestScore = -1f;
            foreach (var side in new[] { 1f, -1f })
                foreach (var along in new[] { 0.7f, 0.2f, -0.4f })
                {
                    var half = Along(box, right);
                    var p = box.center + right * (side * (half + 0.12f)) + front * (along * Along(box, front));
                    p.y = ground;
                    // something to lie on right there, and nothing in the way
                    var lies = Physics.Raycast(p + Vector3.up * 0.1f, Vector3.down, out var under, 0.16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !under.collider.transform.IsChildOf(owner);
                    var score = (lies ? 2f : 0f) + along * 0.5f;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = p;
                    bestSide = side;
                }
            var root = Root(visual, "LooseCord");
            var start = Edge(box, new Vector3(box.center.x, ground, box.center.z), -front);
            var corner = box.center - front * (Along(box, front) + 0.06f) + right * (bestSide * (Along(box, right) + 0.05f));
            corner.y = ground;
            var points = new List<Vector3>();
            var plug = best;
            var tail = plug - front * 0.05f;
            if (bestScore < 1.5f)
            {
                // no room beside it: it hangs over the edge
                points.Add(start); points.Add(corner);
                points.Add(plug + Vector3.up * 0.005f);
                points.Add(plug + right * (bestSide * 0.05f) - Vector3.up * 0.1f);
                points.Add(plug + right * (bestSide * 0.05f) - Vector3.up * 0.24f);
                Tube(root, Smooth(points));
                LoosePlug(root, plug + right * (bestSide * 0.05f) - Vector3.up * 0.265f, Quaternion.LookRotation(Vector3.down, front));
                return;
            }
            points.Add(start); points.Add(corner);
            points.Add(Vector3.Lerp(corner, tail, 0.5f) + right * (bestSide * 0.05f));
            points.Add(tail);
            Tube(root, Smooth(points));
            LoosePlug(root, plug - front * 0.02f + Vector3.up * 0.008f, Quaternion.LookRotation(front + right * (bestSide * 0.4f)));
        }

        private static void LoosePlug(Transform root, Vector3 at, Quaternion facing)
        {
            Block(root, "Plug", at, facing, new Vector3(0.036f, 0.032f, 0.045f), false);
            foreach (var side in new[] { -1f, 1f })
                Block(root, "Pin", at + facing * new Vector3(side * 0.009f, 0f, 0.032f), facing, new Vector3(0.005f, 0.005f, 0.02f), true);
        }

        // ---------- pieces ----------

        private static Transform Root(Transform parent, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, true);
            root.SetPositionAndRotation(parent.position, parent.rotation);
            Undo(root);
            return root;
        }

        // World size whatever the parent's scale.
        private static void Undo(Transform t)
        {
            var s = t.parent.lossyScale;
            t.localScale = new Vector3(1f / Mathf.Max(s.x, 0.001f), 1f / Mathf.Max(s.y, 0.001f), 1f / Mathf.Max(s.z, 0.001f));
        }

        private static bool Box(Transform t, out Bounds box)
        {
            box = default;
            var first = true;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled) continue;
                var mesh = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (mesh == null) continue;
                // (from the mesh: a renderer on something switched off has no bounds yet)
                for (var i = 0; i < 8; i++)
                {
                    var corner = r.transform.TransformPoint(mesh.bounds.center + Vector3.Scale(mesh.bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (first) { box = new Bounds(corner, Vector3.zero); first = false; } else box.Encapsulate(corner);
                }
            }
            return !first;
        }

        private static float Along(Bounds b, Vector3 d) => Mathf.Abs(d.x) * b.extents.x + Mathf.Abs(d.z) * b.extents.z;

        private static Vector3 Edge(Bounds box, Vector3 inside, Vector3 way)
        {
            var ray = new Ray(inside + way * (box.size.magnitude + 1f), -way);
            return box.IntersectRay(ray, out var d) ? ray.GetPoint(d) - way * 0.02f : inside;
        }

        private static List<Vector3> Smooth(List<Vector3> p)
        {
            var smooth = new List<Vector3>();
            for (var i = 0; i < p.Count - 1; i++)
            {
                Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Mathf.Min(i + 2, p.Count - 1)];
                for (var k = 0; k < 5; k++)
                {
                    var t = k / 5f;
                    smooth.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)));
                }
            }
            smooth.Add(p[^1]);
            return smooth;
        }

        private static void Tube(Transform root, List<Vector3> points)
        {
            const int sides = 5;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (var i = 0; i < points.Count; i++)
            {
                var d = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
                if (d.sqrMagnitude < 0.5f) d = Vector3.forward;
                var side = Vector3.Cross(Mathf.Abs(d.y) > 0.95f ? Vector3.forward : Vector3.up, d).normalized;
                var up = Vector3.Cross(d, side);
                for (var k = 0; k < sides; k++)
                {
                    var a = 2f * Mathf.PI * k / sides;
                    verts.Add(root.InverseTransformPoint(points[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * Thick));
                    if (i == points.Count - 1) continue;
                    int p = i * sides + k, q = i * sides + (k + 1) % sides;
                    tris.AddRange(new[] { p, q, q + sides, p, q + sides, p + sides });
                }
            }
            var mesh = new Mesh { name = "Cord" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Lead");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Rubber;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;   // (it never moves: the exact, concave mesh)
        }

        private static void Block(Transform root, string name, Vector3 at, Quaternion facing, Vector3 size, bool light)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);  // (a box's own collider is the box)
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at, facing);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = light ? Plate : Rubber;
        }

        private static Material Rubber => rubber != null ? rubber : rubber = Make("CordRubber", new Color(0.055f, 0.053f, 0.05f), 0.25f);
        private static Material Plate => plate != null ? plate : plate = Make("CordPlate", new Color(0.62f, 0.6f, 0.55f), 0.2f);

        private static Material Make(string name, Color color, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name + " (runtime)" };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }
    }
}
