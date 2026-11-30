using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Editor
{
    // After a build: nothing solid may stand in a doorway or right in front of it, and every doorway must be
    // walkable on the NavMesh from one side to the other (user request 2026-11-28: furniture blocking doors and
    // passages). Problems are logged as warnings in the build log; DoorwayBlockers() lists them for fixing.
    public static partial class ElecMolePrototypeSetup
    {
        private readonly struct Gate
        {
            public readonly string Name;
            public readonly Vector3 Mid, Through; // centre of the opening, walking direction through it
            public readonly float Width;
            public Gate(string name, Vector3 mid, Vector3 through, float width) { Name = name; Mid = mid; Through = through; Width = width; }
        }

        // Every opening: the doorways between cells and the doors in the drawn room plans.
        private static IEnumerable<Gate> Gates()
        {
            var seen = new HashSet<Vector3>();
            foreach (var room in Rooms)
            {
                if (room.Kind == RoomKind.Ship) continue;
                foreach (var (mid, inward) in Doorways(room))
                {
                    var key = new Vector3(Mathf.Round(mid.x), 0f, Mathf.Round(mid.z));
                    if (seen.Add(key)) yield return new Gate($"doorway {room.Kind} ({mid.x:0}, {mid.z:0})", mid, inward, DoorWidth);
                }
                if (!RoomPlans.TryGetValue(room.Kind, out var plan)) continue;
                float x0 = XCols[room.Col], z0 = ZRows[room.Row];
                foreach (var d in plan.Doors)
                {
                    var center = new Vector3(x0 + (d.X0 + d.X1 + 1) / 2f, 0f, z0 + (d.Z0 + d.Z1 + 1) / 2f);
                    // the wall the door is in runs along the door's long side; walking goes across it
                    var wallIsHorizontal = PlanSolid(plan, d.X0 - 1, d.Z0) || PlanSolid(plan, d.X1 + 1, d.Z0);
                    var through = wallIsHorizontal ? Vector3.forward : Vector3.right;
                    var width = wallIsHorizontal ? d.X1 - d.X0 + 1 : d.Z1 - d.Z0 + 1;
                    yield return new Gate($"plan door {room.Kind} ({center.x:0.#}, {center.z:0.#})", center, through, width);
                }
            }
        }

        private static IEnumerable<Vector3> PlanDoorCenters(RoomDef room)
        {
            if (!RoomPlans.TryGetValue(room.Kind, out var plan)) yield break;
            float x0 = XCols[room.Col], z0 = ZRows[room.Row];
            foreach (var d in plan.Doors) yield return new Vector3(x0 + (d.X0 + d.X1 + 1) / 2f, 0f, z0 + (d.Z0 + d.Z1 + 1) / 2f);
        }

        private static bool IsStructure(Collider c)
        {
            for (var t = c.transform; t != null; t = t.parent)
            {
                var n = t.name;
                if (n.StartsWith("Floor") || n.StartsWith("Ceiling") || n.StartsWith("Wall") || n.StartsWith("Partition") ||
                    n.StartsWith("CorridorWall") || n.StartsWith("Lintel") || n.Contains("SwingDoor") || n.Contains("ShipDoor")) return true;
            }
            return false;
        }

        private static bool IsStructureName(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                var n = t.name;
                if (n.StartsWith("Floor") || n.StartsWith("Ceiling") || n.StartsWith("Wall") || n.StartsWith("Partition") || n.StartsWith("CorridorWall") ||
                    n.StartsWith("Lintel") || n.Contains("SwingDoor") || n.Contains("ShipDoor") || n.StartsWith("Hazard") || n.StartsWith("Pipe") || n.StartsWith("Proto_Decals") || n.StartsWith("Proto_Trim") ||
                    n == "ShipImpactBreach" || n.Contains("Battery")) return true; // crash debris beside the ship door and hidden creature batteries are meant to be there
            }
            return false;
        }

        // Corridors stay clear: anything standing on a corridor's walkable strip (not on its walls).
        public static List<string> CorridorBlockers()
        {
            var problems = new List<string>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.name.StartsWith("Decal_") || IsStructureName(r.transform) || r.bounds.min.y > 2.2f || r.bounds.size.y < 0.05f) continue;
                var c = r.bounds.center;
                foreach (var room in Rooms)
                {
                    if (!IsCorridor(room.Kind) || !InCell(room, c) || !Walk.TryGetValue(room.Kind, out var mask)) continue;
                    // well inside the strip (not hugging its walls, where fire extinguishers and boxes hang)
                    var inside = true;
                    foreach (var o in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                        if (!MaskAt(room, mask, c + o * 0.9f)) inside = false;
                    if (inside) problems.Add($"corridor {room.Kind}: {PathOf(r.transform.parent != null ? r.transform.parent : r.transform)} at ({c.x:0.#}, {c.z:0.#})");
                }
            }
            return problems;
        }

        private static string PathOf(Transform t)
        {
            var s = t.name;
            for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }

        // Solid things (not walls, floors or doors) within 2 m either side of an opening, across its full width.
        public static List<string> DoorwayBlockers()
        {
            Physics.SyncTransforms();
            var problems = new List<string>();
            foreach (var g in Gates())
            {
                var rotation = Quaternion.LookRotation(g.Through);
                var half = new Vector3(g.Width / 2f, 0.8f, 2f);
                var found = new HashSet<string>();
                foreach (var c in Physics.OverlapBox(g.Mid + Vector3.up * 1f, half, rotation, ~0, QueryTriggerInteraction.Ignore))
                    if (!IsStructure(c)) found.Add(PathOf(c.transform));
                // and things without a collider that still stand in the way (cones, signs, cupboards)
                var box = new Bounds(g.Mid + Vector3.up * 1f, rotation * half * 2f);
                box.size = new Vector3(Mathf.Abs(box.size.x), Mathf.Abs(box.size.y), Mathf.Abs(box.size.z));
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (r.name.StartsWith("Decal_") || r.bounds.size.y < 0.05f || !r.bounds.Intersects(box)) continue;
                    var col = r.GetComponentInParent<Collider>();
                    if (col != null ? IsStructure(col) : IsStructureName(r.transform)) continue;
                    if (r.bounds.min.y > 2.2f) continue; // lamps and pipes overhead
                    found.Add(PathOf(r.transform.parent != null ? r.transform.parent : r.transform));
                }
                foreach (var f in found) problems.Add($"{g.Name}: {f}");
                // and the NavMesh must lead through it
                var a = g.Mid - g.Through * 2.5f;
                var b = g.Mid + g.Through * 2.5f;
                if (NavMesh.SamplePosition(a, out var ha, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(b, out var hb, 1.5f, NavMesh.AllAreas))
                {
                    var path = new NavMeshPath();
                    if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                        problems.Add($"{g.Name}: no NavMesh path through");
                }
                else problems.Add($"{g.Name}: no NavMesh on one side");
            }
            return problems;
        }

        private static void CheckDoorways()
        {
            var problems = DoorwayBlockers();
            problems.AddRange(CorridorBlockers());
            foreach (var p in problems) Debug.LogWarning("[ElecMole] Doorway blocked: " + p);
            Debug.Log($"[ElecMole] Doorway check: {problems.Count} problem(s)");
        }
    }
}
