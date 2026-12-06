using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Turns a furniture or appliance model whose doors and drawers are separate nodes (Kenney: "door",
    // "doorLeft", "doorRight", "doorFridge", "drawerLeft", "drawerRight") into a DragOpenable: each door gets a
    // pivot on its outer vertical edge that swings towards the front, each drawer a pivot that slides out of
    // the front. Panels get their own box colliders and stop being static; a root BoxCollider that covered the
    // whole model is cut back to the body behind the doors, so the look ray reaches the doors.
    // Call it at edit time on the prefab root (or on a child "Doors" host when the root already carries
    // another Interactable, e.g. an Appliance); the object still needs a NetworkObject and a network spawn.
    // Single-mesh models (most Quaternius / Poly Haven cabinets) have no door nodes: Rig returns null, unless
    // tools/blender/split_openables.py cut them up first ("<model>_open.fbx"). That tool also names two more
    // kinds: "lid..." (hinged along its back edge, lifts up and falls shut: chests, bins, chest freezers) and
    // "flap..." (hinged along its bottom edge, drops forward: oven and dishwasher doors).
    public static class OpenableRig
    {
        public const float DoorMax = 110f;
        public const float DrawerOut = 0.7f;   // share of the drawer's depth it slides out
        public const float CabinetLatch = 15f; // degrees: a cabinet door let go closer than this to shut snaps shut

        // (a node holding door / drawer nodes of its own is the body, whatever it is called: Kenney's
        // "bookcaseClosedDoors" and "cabinetTelevisionDoors" carcasses carry doorLeft / doorRight)
        public static bool IsDoorNode(Transform t) => t.name.ToLowerInvariant().Contains("door") && t.GetComponent<MeshFilter>() != null && !HoldsPanels(t);
        public static bool IsDrawerNode(Transform t) => t.name.ToLowerInvariant().Contains("drawer") && t.GetComponent<MeshFilter>() != null && !HoldsPanels(t);
        // (lower case, as split_openables.py writes them: the appliance builder's hidden "Lid" stand-in primitives are not panels)
        public static bool IsLidNode(Transform t) => t.name.StartsWith("lid", System.StringComparison.Ordinal) && t.GetComponent<MeshFilter>() != null;
        public static bool IsFlapNode(Transform t) => t.name.StartsWith("flap", System.StringComparison.Ordinal) && t.GetComponent<MeshFilter>() != null;
        private static bool IsPanel(Transform t) => IsDoorNode(t) || IsDrawerNode(t) || IsLidNode(t) || IsFlapNode(t);

        public const float LidMax = 105f;
        public const float LidFall = -260f;   // degrees/s² pulling a let-go lid shut (it clacks down on whoever hides)
        public const float FlapMax = 88f;

        private static bool HoldsPanels(Transform t)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true))
            {
                if (c == t || c.GetComponent<MeshFilter>() == null) continue;
                var n = c.name.ToLowerInvariant();
                if (n.Contains("door") || n.Contains("drawer")) return true;
            }
            return false;
        }

        // Only lids (a chest, a bin): the prompt says "lid".
        public static bool LidsOnly(GameObject root)
        {
            var any = false;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root.transform || !IsPanel(t)) continue;
                if (!IsLidNode(t)) return false;
                any = true;
            }
            return any;
        }

        public static bool CanRig(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root.transform && IsPanel(t)) return true;
            return false;
        }

        // front: the model's front in root space (+Z or -Z; Kenney models face -Z). Returns null when the model
        // has no separate door or drawer nodes.
        public static DragOpenable Rig(GameObject root, string nameKey, Vector3? front = null, GameObject host = null)
        {
            var space = root.transform;
            var panels = new List<Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != space && IsPanel(t)) panels.Add(t);
            if (panels.Count == 0) return null;
#if UNITY_EDITOR
            // panels inside a nested model prefab cannot be re-parented: unpack those model instances first
            foreach (var p in panels)
            {
                var outer = UnityEditor.PrefabUtility.GetOutermostPrefabInstanceRoot(p.gameObject);
                if (outer != null && outer != root && UnityEditor.PrefabUtility.IsPartOfPrefabInstance(outer))
                    UnityEditor.PrefabUtility.UnpackPrefabInstance(outer, UnityEditor.PrefabUnpackMode.Completely, UnityEditor.InteractionMode.AutomatedAction);
            }
#endif
            var pivotParent = host != null ? host.transform : space; // a host must sit at the root's origin, unrotated

            // the body: every renderer that is not (part of) a panel
            var body = new Bounds();
            var hasBody = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (InPanel(r.transform, panels)) continue;
                var b = LocalBounds(space, r);
                if (!hasBody) { body = b; hasBody = true; } else body.Encapsulate(b);
            }
            var panelBounds = new List<Bounds>();
            foreach (var p in panels) panelBounds.Add(LocalBounds(space, p.GetComponent<Renderer>()));
            if (!hasBody) { body = panelBounds[0]; foreach (var b in panelBounds) body.Encapsulate(b); }

            // front: where the panels sit relative to the body's centre
            var f = front.HasValue ? Mathf.Sign(front.Value.z) : 0f;
            if (f == 0f)
            {
                var z = 0f;
                for (var i = 0; i < panels.Count; i++) if (!IsLidNode(panels[i])) z += panelBounds[i].center.z - body.center.z;
                f = z >= 0f ? 1f : -1f;
            }

            var parts = new List<DragPart>();
            for (var i = 0; i < panels.Count; i++)
            {
                var panel = panels[i];
                var b = panelBounds[i];
                var pivot = new GameObject((IsDrawerNode(panel) ? "DrawerPivot_" : "HingePivot_") + panel.name).transform;
                pivot.SetParent(pivotParent, false);
                if (IsLidNode(panel) || IsFlapNode(panel))
                {
                    // a hinge whose axis (the pivot's up) runs along X: the back top edge of a lid, the front
                    // bottom edge of a flap
                    var lid = IsLidNode(panel);
                    var backZ = f > 0f ? b.min.z : b.max.z;
                    var frontZ = f > 0f ? b.max.z : b.min.z;
                    pivot.localPosition = lid ? new Vector3(b.center.x, b.min.y, backZ) : new Vector3(b.center.x, b.min.y, frontZ);
                    pivot.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    // which way round opens it: a lid's middle goes up, a flap's middle goes out to the front
                    var axis = pivot.localRotation * Vector3.up;
                    var offset = b.center - pivot.localPosition;
                    var moved = Quaternion.AngleAxis(30f, axis) * offset - offset;
                    var open = (lid ? moved.y : moved.z * f) > 0f ? 1f : -1f;
                    var max = lid ? LidMax : FlapMax;
                    parts.Add(new DragPart
                    {
                        Pivot = pivot, Kind = DragPartKind.Hinge,
                        Min = open > 0f ? 0f : -max, Max = open > 0f ? max : 0f,
                        Mass = lid ? 0.7f : 0.5f, Friction = lid ? 2.5f : 6f, Gravity = lid ? LidFall : 0f,
                        LatchBelow = lid ? 6f : CabinetLatch,
                    });
                }
                else if (IsDrawerNode(panel))
                {
                    pivot.localPosition = new Vector3(b.center.x, b.min.y, b.center.z);
                    pivot.localRotation = f > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f); // forward = out
                    parts.Add(new DragPart { Pivot = pivot, Kind = DragPartKind.Slide, Min = 0f, Max = Mathf.Max(0.15f, body.size.z * DrawerOut), Mass = 0.8f, Friction = 6f, LatchBelow = 0.02f });
                }
                else
                {
                    // hinge where split_openables.py says ("..._hingeL" / "..._hingeR": the side seen from the
                    // front, opposite the handle; facing a +Z front the viewer's right is -X), else on the edge
                    // farther from the body's centre line (a pair of doors; a lone centred door: +X)
                    var lower = panel.name.ToLowerInvariant();
                    var hintRight = lower.EndsWith("_hinger");
                    var hintLeft = lower.EndsWith("_hingel");
                    var outerRight = hintRight || hintLeft ? hintRight == f < 0f : b.center.x - body.center.x >= -0.01f;
                    var hingeX = outerRight ? b.max.x : b.min.x;
                    var frontZ = f > 0f ? b.max.z : b.min.z;
                    pivot.localPosition = new Vector3(hingeX, b.min.y, frontZ);
                    pivot.localRotation = Quaternion.identity;
                    // +angle about up moves a point at +X from the hinge towards -Z: open towards the front
                    var rx = b.center.x - hingeX;
                    var open = -rx * f > 0f ? 1f : -1f;
                    var tall = b.size.y > 1.2f;
                    // cabinet doors (short) stay where they are let go - no pull further open - and snap shut when
                    // let go within CabinetLatch of closed; tall doors (fridges) keep their own feel
                    parts.Add(new DragPart
                    {
                        Pivot = pivot, Kind = DragPartKind.Hinge,
                        Min = open > 0f ? 0f : -DoorMax, Max = open > 0f ? DoorMax : 0f,
                        Mass = tall ? 0.9f : 0.45f, Friction = tall ? 1.8f : 6f, Gravity = 0f,
                        LatchBelow = tall ? 3f : CabinetLatch,
                    });
                }
                panel.SetParent(pivot, true);
                SetDynamic(pivot.gameObject);
                foreach (var mc in panel.GetComponentsInChildren<MeshCollider>(true)) Object.DestroyImmediate(mc);
                panel.gameObject.AddComponent<BoxCollider>(); // sized to the panel's mesh: a solid panel the look ray can hit
            }

            // a whole-model root box would swallow the look ray: cut it back to the body behind the doors
            if (root.TryGetComponent<BoxCollider>(out var rootBox) && rootBox.transform == space)
            {
                var fronts = new List<Bounds>();
                var lidBottom = float.MaxValue;
                for (var i = 0; i < panels.Count; i++)
                    if (IsLidNode(panels[i])) lidBottom = Mathf.Min(lidBottom, panelBounds[i].min.y); else fronts.Add(panelBounds[i]);
                var min = rootBox.center - rootBox.size / 2f;
                var max = rootBox.center + rootBox.size / 2f;
                if (fronts.Count > 0)
                {
                    var back = f > 0f ? Mathf.Min(body.max.z, MinFront(fronts, true)) : Mathf.Max(body.min.z, MinFront(fronts, false));
                    if (f > 0f) max.z = Mathf.Min(max.z, back - 0.01f); else min.z = Mathf.Max(min.z, back + 0.01f);
                }
                if (lidBottom < float.MaxValue) max.y = Mathf.Min(max.y, lidBottom - 0.01f);
                rootBox.center = (min + max) / 2f;
                rootBox.size = max - min;
            }

            var target = host != null ? host : root;
            var openable = target.GetComponent<DragOpenable>();
            if (openable == null) openable = target.AddComponent<DragOpenable>();
            openable.NameKey = nameKey;
            openable.Parts = parts.ToArray();
            return openable;
        }

        // The panels' back faces (towards the body): the body box must stop there.
        private static float MinFront(List<Bounds> panels, bool frontPositive)
        {
            var v = frontPositive ? float.MaxValue : float.MinValue;
            foreach (var b in panels) v = frontPositive ? Mathf.Min(v, b.min.z) : Mathf.Max(v, b.max.z);
            return v;
        }

        private static bool InPanel(Transform t, List<Transform> panels)
        {
            foreach (var p in panels) if (t == p || t.IsChildOf(p)) return true;
            return false;
        }

        private static void SetDynamic(GameObject go)
        {
#if UNITY_EDITOR
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            for (var p = go.transform.parent; p != null; p = p.parent) p.gameObject.isStatic = false;
#endif
        }

        // A renderer's bounds in `space`'s local coordinates (from its mesh corners, so rotation is exact).
        private static Bounds LocalBounds(Transform space, Renderer r)
        {
            Bounds mesh;
            if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) mesh = mf.sharedMesh.bounds;
            else
            {
                var w = r.bounds;
                var result = new Bounds(space.InverseTransformPoint(w.center), Vector3.zero);
                result.Encapsulate(space.InverseTransformPoint(w.min));
                result.Encapsulate(space.InverseTransformPoint(w.max));
                return result;
            }
            var first = true;
            var local = new Bounds();
            for (var k = 0; k < 8; k++)
            {
                var c = mesh.center + Vector3.Scale(mesh.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                var p = space.InverseTransformPoint(r.transform.TransformPoint(c));
                if (first) { local = new Bounds(p, Vector3.zero); first = false; } else local.Encapsulate(p);
            }
            return local;
        }
    }
}
