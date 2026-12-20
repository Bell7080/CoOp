using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Map
{
    public enum SpawnKind : byte { Item, Lamp, Cctv, SwingDoor, Wardrobe, Supply, Crank, Creature, DisguisedCreature, Furniture }

    // One networked thing the host spawns into the built map. Clients build the same list (it costs nothing) so
    // they can configure what arrives (lamp colours, CCTV rooms and names) by where it is.
    public sealed class NetSpawn
    {
        public SpawnKind Kind;
        public GameObject Prefab;
        public Vector3 Position;
        public Quaternion Rotation = Quaternion.identity;
        public int Room = -1;
        public int Watts;
        public string Id;
        public List<int> Route;       // creatures: rooms they patrol through
        public int Order;             // cameras: 1..n
        public float DefaultYaw;      // cameras: resting angle (local, left/right of straight out of the wall)
        public bool StartsOff;        // lamps: out at the start, a player has to give it power
    }

    public sealed class MapBuild
    {
        public MapPlan Plan;
        public Transform Root;         // floors, walls, furniture, structures (NavMesh is built from these)
        public Transform Ceilings;     // kept out of the NavMesh
        public readonly List<Light> Emergency = new();
        public readonly List<NetSpawn> Spawns = new();
        public int TotalWatts;
        public int RequiredWatts;
        // each room's floor and wall faces sit under a root of its own ("Room_<index>_<Area>", under Root)
        public readonly Dictionary<int, Transform> RoomRoots = new();
        // the room roots that are homes (living rooms, bedrooms, kitchens, dining rooms, baths): their plaster
        // walls get wallpaper (SurfaceLibrary)
        public readonly List<string> HomeRoomNames = new();
        // openable furniture (doors / drawers, DragOpenable): every peer places a local copy so zones, swaps,
        // cameras and the NavMesh bake see it like any piece; right after the bake StageMap removes these and
        // the host spawns the networked one (SpawnKind.Furniture) on the same spot, so the door angles sync
        public readonly List<GameObject> LocalOpenables = new();
    }

    // Builds the geometry of a MapPlan on every peer (floors with their holes, walls and doorways, ceilings,
    // corridor mass, pit shafts, decks, ramps, bridges, railings), furnishes every room from its country recipe
    // and works out where every networked thing goes: appliances on the item spawn zones of the furniture (only
    // things that belong to that room), lamps, CCTV, swing doors, wardrobes, the supply station, the crank and
    // the creatures. Same plan, same result everywhere: every random draw comes from the plan's seed.
    public static class MapBuilder
    {
        private const float Grid = 0.25f;     // furniture occupancy grid
        private const float LampDrop = 1.75f; // lamp root below the ceiling (its cord reaches up to it)
        public const float LowRoom = 3.5f;    // rooms lower than this are the 3 m homes
        private const float LampDropLow = 0.2f;   // 3 m homes: the shade (0.14 m above the root) just under the ceiling
        private const float CctvDropLow = 0.7f;   // 3 m homes: cameras mounted 0.7 m lower (head at about 2.6 m)

        public static MapBuild Build(MapLibrary library, MapPlan plan, Transform parent, Transform ceilingParent)
        {
            var build = new MapBuild { Plan = plan };
            build.Root = new GameObject("GeneratedMap").transform;
            build.Root.SetParent(parent, false);
            build.Ceilings = new GameObject("GeneratedCeilings").transform;
            build.Ceilings.SetParent(ceilingParent, false);
            var theme = plan.Theme;

            Floors(library, plan, build);
            Walls(library, plan, build);
            Corridors(plan, build);
            Pits(library, plan, build);
            Structures(library, plan, build);

            var placed = new Dictionary<int, List<FurniturePiece>>();
            var tall = new List<Rect>(); // footprints of tall furniture (no lamp right above)
            var counts = new Dictionary<SpawnKind, int>();
            Furnish(library, plan, build, placed, tall);
            Fixtures(library, plan, build, tall, placed);
            Items(library, plan, build, placed);
            Creatures(library, plan, build, placed);
            foreach (var pair in placed)
                foreach (var piece in pair.Value)
                {
                    if (piece == null || !piece.Openable) continue;
                    var entry = library.FindFurniture(piece.Id);
                    if (entry?.Prefab == null) continue;
                    var t = piece.transform;
                    // (spawned first: whatever is stored inside arrives into a cabinet that is already there)
                    build.Spawns.Insert(0, new NetSpawn { Kind = SpawnKind.Furniture, Prefab = entry.Prefab.gameObject, Position = t.position, Rotation = t.rotation, Room = pair.Key, Id = piece.Id });
                    build.LocalOpenables.Add(piece.gameObject);
                }
            foreach (var s in build.Spawns)
                counts[s.Kind] = counts.TryGetValue(s.Kind, out var n) ? n + 1 : 1;
            var share = plan.Def.RequiredShare;
            var required = Mathf.RoundToInt(build.TotalWatts * share / 50f) * 50;
            build.RequiredWatts = Mathf.Clamp(Mathf.Max(required, plan.Def.MinRequired), 300, Mathf.Max(300, build.TotalWatts));
            return build;
        }

        // ---------------- primitives ----------------

        private static Mesh cube;

        // A cube (renderer, and a box collider only when asked: visual pieces never get one, so the NavMesh
        // built right after never sees them).
        private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collider = true, Quaternion? rotation = null)
        {
            if (cube == null) cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = size;
            go.isStatic = true;
            go.GetComponent<MeshFilter>().sharedMesh = cube;
            var r = go.GetComponent<MeshRenderer>();
            if (material != null) r.sharedMaterial = material;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        private static Light Point(Transform parent, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject("Emergency");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        private static Material FloorOf(MapPlan plan, PlanRoom room)
        {
            var theme = plan.Theme;
            if (room.Corridor || room.Entrance) return theme.HallFloor;
            var look = theme.Look(room.Area);
            return look != null && look.Floor != null ? look.Floor : theme.HallFloor;
        }

        private static Material WallOf(MapPlan plan, PlanRoom room)
        {
            var theme = plan.Theme;
            if (room == null) return theme.WallOuter;
            if (room.Corridor) return theme.WallOuter;
            var look = theme.Look(room.Area);
            return look != null && look.Wall != null ? look.Wall : theme.Wall;
        }

        // Splits `area` minus `holes` into rectangles (grid of all edges, merged along x).
        public static List<Rect> Cut(Rect area, List<Rect> holes)
        {
            var xs = new List<float> { area.xMin, area.xMax };
            var zs = new List<float> { area.yMin, area.yMax };
            foreach (var h in holes)
            {
                if (!h.Overlaps(area)) continue;
                xs.Add(Mathf.Clamp(h.xMin, area.xMin, area.xMax));
                xs.Add(Mathf.Clamp(h.xMax, area.xMin, area.xMax));
                zs.Add(Mathf.Clamp(h.yMin, area.yMin, area.yMax));
                zs.Add(Mathf.Clamp(h.yMax, area.yMin, area.yMax));
            }
            xs.Sort();
            zs.Sort();
            Dedupe(xs);
            Dedupe(zs);
            var result = new List<Rect>();
            for (var j = 0; j < zs.Count - 1; j++)
            {
                var run = -1;
                for (var i = 0; i < xs.Count; i++)
                {
                    var solid = false;
                    if (i < xs.Count - 1)
                    {
                        var c = new Vector2((xs[i] + xs[i + 1]) / 2f, (zs[j] + zs[j + 1]) / 2f);
                        solid = true;
                        foreach (var h in holes) if (h.Contains(c)) { solid = false; break; }
                    }
                    if (solid && run < 0) run = i;
                    if (!solid && run >= 0)
                    {
                        result.Add(Rect.MinMaxRect(xs[run], zs[j], xs[i], zs[j + 1]));
                        run = -1;
                    }
                }
            }
            return result;
        }

        private static void Dedupe(List<float> v)
        {
            for (var i = v.Count - 1; i > 0; i--) if (v[i] - v[i - 1] < 0.01f) v.RemoveAt(i);
        }

        // ---------------- floors and ceilings ----------------

        private const MapArea HomeAreas = MapArea.Living | MapArea.Bedroom | MapArea.Kitchen | MapArea.Dining | MapArea.Bath;

        // The room's own root under the map root (made on first use, at the map root's origin).
        private static Transform RoomRoot(MapBuild build, PlanRoom room)
        {
            if (room == null) return build.Root;
            if (build.RoomRoots.TryGetValue(room.Index, out var t)) return t;
            var name = $"Room_{room.Index}_{(room.Corridor ? "Corridor" : room.Area.ToString())}";
            t = new GameObject(name).transform;
            t.SetParent(build.Root, false);
            build.RoomRoots[room.Index] = t;
            if (!room.Corridor && (room.Area & HomeAreas) != 0) build.HomeRoomNames.Add(name);
            return t;
        }

        private static void Floors(MapLibrary library, MapPlan plan, MapBuild build)
        {
            foreach (var room in plan.Rooms)
            {
                var floor = FloorOf(plan, room);
                foreach (var r in Cut(room.Rect, room.Holes))
                    Box(RoomRoot(build, room), "Floor", new Vector3(r.center.x, -0.25f, r.center.y), new Vector3(r.width, 0.5f, r.height), floor);
                var c = Box(build.Ceilings, "Ceiling", new Vector3(room.Rect.center.x, room.Height + 0.15f, room.Rect.center.y), new Vector3(room.Rect.width, 0.3f, room.Rect.height), plan.Theme.Ceiling);
                c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (room.IsSide) continue;
                var red = Point(build.Root, new Vector3(room.Rect.center.x + 2f, room.Height - 0.5f, room.Rect.center.y + 2f), new Color(1f, 0.1f, 0.06f), 0.6f, 12f + room.CellCount * 2f);
                red.enabled = false;
                build.Emergency.Add(red);
            }
        }

        // ---------------- walls ----------------

        private static void Walls(MapLibrary library, MapPlan plan, MapBuild build)
        {
            var cell = MapPlan.Cell;
            for (var x = 0; x <= plan.Columns; x++)
                for (var z = 0; z < plan.Rows; z++)
                {
                    // the edge along Z at the west side of cell (x, z)
                    var a = x > 0 ? plan.RoomOfCell[x - 1, z] : -1;
                    var b = x < plan.Columns ? plan.RoomOfCell[x, z] : -1;
                    if (a == b) continue;
                    var lineX = plan.X0 + x * cell;
                    var z0 = plan.Z0 + z * cell;
                    var z1 = z0 + cell;
                    if (x == 0)
                    {
                        // the ship's cell has its own east wall (with the ship door); build only what sticks out of it
                        var s0 = MapPlan.ShipCell.yMin;
                        var s1 = MapPlan.ShipCell.yMax;
                        if (z0 < s0) WallLine(plan, build, new Vector3(lineX, 0f, z0), new Vector3(lineX, 0f, Mathf.Min(z1, s0)), a, b);
                        if (z1 > s1) WallLine(plan, build, new Vector3(lineX, 0f, Mathf.Max(z0, s1)), new Vector3(lineX, 0f, z1), a, b);
                        continue;
                    }
                    WallLine(plan, build, new Vector3(lineX, 0f, z0), new Vector3(lineX, 0f, z1), a, b);
                }
            for (var z = 0; z <= plan.Rows; z++)
                for (var x = 0; x < plan.Columns; x++)
                {
                    var a = z > 0 ? plan.RoomOfCell[x, z - 1] : -1;
                    var b = z < plan.Rows ? plan.RoomOfCell[x, z] : -1;
                    if (a == b) continue;
                    var lineZ = plan.Z0 + z * cell;
                    var x0 = plan.X0 + x * cell;
                    WallLine(plan, build, new Vector3(x0, 0f, lineZ), new Vector3(x0 + cell, 0f, lineZ), a, b);
                }
            foreach (var room in plan.Rooms)
                foreach (var p in room.Partitions) Partition(plan, build, room, p);
        }

        // A wall between rooms a and b (-1 = outside) along one cell edge, with the doorway on it if there is one.
        // Two halves, each in the material of the room it faces.
        private static void WallLine(MapPlan plan, MapBuild build, Vector3 from, Vector3 to, int a, int b)
        {
            var dir = (to - from).normalized;
            var length = Vector3.Distance(from, to);
            var normal = Vector3.Cross(Vector3.up, dir); // points to one side
            var mid = (from + to) / 2f;
            var roomA = a >= 0 ? plan.Rooms[a] : null;
            var roomB = b >= 0 ? plan.Rooms[b] : null;
            var height = Mathf.Max(roomA?.Height ?? 0f, roomB?.Height ?? 0f);
            PlanDoor door = null;
            foreach (var d in plan.Doors)
            {
                if (d.Inner || d.B < 0) continue;
                var along = Vector3.Dot(d.Mid - from, dir);
                var off = Vector3.Cross(dir, d.Mid - from).y;
                if (Mathf.Abs(off) < 0.3f && along > 0.5f && along < length - 0.5f) { door = d; break; }
            }
            for (var side = -1; side <= 1; side += 2)
            {
                var probe = mid + normal * side * 1f;
                var room = plan.RoomAt(probe);
                if (room != null && (room.Index != a && room.Index != b) && room.Parent != a && room.Parent != b) room = null;
                var material = room != null ? WallOf(plan, room) : plan.Theme.WallOuter;
                var offset = normal * side * (MapPlan.WallThickness / 4f);
                var half = MapPlan.WallThickness / 2f;
                // the corner caps (0.19 m past each end, so they stop just inside the 0.4 m wall they run into
                // instead of flush with its far face) are a hair thinner, so where they run into a neighbouring
                // wall's face they sit behind it instead of fighting it (two wallpapers flickering in one room)
                var capOffset = normal * side * (MapPlan.WallThickness / 4f - 0.004f);
                var parent = RoomRoot(build, room); // this half faces that room
                WallPiece(parent, from + capOffset - dir * 0.19f, from + capOffset, 0f, height, half - 0.008f, material);
                WallPiece(parent, to + capOffset, to + capOffset + dir * 0.19f, 0f, height, half - 0.008f, material);
                if (door == null)
                {
                    WallPiece(parent, from + offset, to + offset, 0f, height, half, material);
                    continue;
                }
                var at = Vector3.Dot(door.Mid - from, dir);
                var w = door.Width / 2f;
                WallPiece(parent, from + offset, from + offset + dir * (at - w), 0f, height, half, material);
                WallPiece(parent, from + offset + dir * (at + w), to + offset, 0f, height, half, material);
                WallPiece(parent, from + offset + dir * (at - w), from + offset + dir * (at + w), MapPlan.DoorHeight, height, half, material);
            }
        }

        private static void WallPiece(Transform parent, Vector3 a, Vector3 b, float y0, float y1, float thickness, Material material)
        {
            var length = Vector3.Distance(a, b);
            if (length < 0.02f || y1 - y0 < 0.02f) return;
            var mid = (a + b) / 2f;
            var rot = Quaternion.LookRotation((b - a).normalized, Vector3.up);
            Box(parent, "Wall", new Vector3(mid.x, (y0 + y1) / 2f, mid.z), new Vector3(thickness, y1 - y0, length), material, true, rot);
        }

        private static void Partition(MapPlan plan, MapBuild build, PlanRoom room, PlanWall p)
        {
            var dir = (p.B - p.A).normalized;
            var length = Vector3.Distance(p.A, p.B);
            var material = WallOf(plan, room);
            const float t = 0.3f;
            const float lintel = MapPlan.DoorHeight;
            var parent = RoomRoot(build, room);
            if (p.DoorAt < 0f) { WallPiece(parent, p.A, p.B, 0f, room.Height, t, material); return; }
            var w = p.DoorWidth / 2f;
            WallPiece(parent, p.A, p.A + dir * (p.DoorAt - w), 0f, room.Height, t, material);
            WallPiece(parent, p.A + dir * (p.DoorAt + w), p.B, 0f, room.Height, t, material);
            WallPiece(parent, p.A + dir * (p.DoorAt - w), p.A + dir * (p.DoorAt + w), lintel, room.Height, t, material);
            _ = length;
        }

        // ---------------- corridors ----------------

        // A corridor cell is a cross (CorridorWidth wide): the middle square, an arm to every doorway, the rest filled in.
        public static List<Rect> CorridorSolids(MapPlan plan, PlanRoom room)
        {
            var list = new List<Rect>();
            var r = room.Rect;
            var c = room.Rect.center;
            var h = MapPlan.CorridorWidth / 2f;
            var xs = new[] { r.xMin, c.x - h, c.x + h, r.xMax };
            var zs = new[] { r.yMin, c.y - h, c.y + h, r.yMax };
            bool west = false, east = false, south = false, north = false;
            foreach (var id in room.DoorIds)
            {
                var m = plan.Doors[id].Mid;
                if (Mathf.Abs(m.x - r.xMin) < 0.5f) west = true;
                else if (Mathf.Abs(m.x - r.xMax) < 0.5f) east = true;
                else if (Mathf.Abs(m.z - r.yMin) < 0.5f) south = true;
                else if (Mathf.Abs(m.z - r.yMax) < 0.5f) north = true;
            }
            for (var i = 0; i < 3; i++)
                for (var j = 0; j < 3; j++)
                {
                    var open = (i == 1 && j == 1) || (i == 0 && j == 1 && west) || (i == 2 && j == 1 && east) || (i == 1 && j == 0 && south) || (i == 1 && j == 2 && north);
                    if (!open) list.Add(Rect.MinMaxRect(xs[i], zs[j], xs[i + 1], zs[j + 1]));
                }
            return list;
        }

        private static void Corridors(MapPlan plan, MapBuild build)
        {
            foreach (var room in plan.Rooms)
            {
                if (!room.Corridor) continue;
                room.Solids.Clear();
                room.Solids.AddRange(CorridorSolids(plan, room));
                foreach (var s in room.Solids)
                    Box(build.Root, "CorridorMass", new Vector3(s.center.x, room.Height / 2f, s.center.y), new Vector3(s.width, room.Height, s.height), plan.Theme.Solid != null ? plan.Theme.Solid : plan.Theme.WallOuter);
            }
        }

        // ---------------- pits ----------------

        // Trims a shaft run against earlier runs on the same line (parallel, under 5 cm apart): false when
        // nothing worth building (under 0.1 m) is left.
        private static bool ClipShaftRun(List<(Vector3 a, Vector3 b)> built, ref Vector3 pa, ref Vector3 pb)
        {
            foreach (var (ra, rb) in built)
            {
                var length = Vector3.Distance(pa, pb);
                if (length < 0.1f) return false;
                var dir = (pb - pa) / length;
                var otherLength = Vector3.Distance(ra, rb);
                if (otherLength < 0.001f) continue;
                var otherDir = (rb - ra) / otherLength;
                if (Mathf.Abs(Vector3.Dot(dir, otherDir)) < 0.99f) continue;
                var gap = ra - pa;
                gap.y = 0f;
                var perpendicular = gap - dir * Vector3.Dot(gap, dir);
                if (perpendicular.magnitude >= 0.05f) continue;
                // the other run as an interval along this one
                var t0 = Vector3.Dot(ra - pa, dir);
                var t1 = Vector3.Dot(rb - pa, dir);
                if (t0 > t1) (t0, t1) = (t1, t0);
                const float eps = 0.02f;                            // shared endpoints land a hair apart
                if (t1 <= eps || t0 >= length - eps) continue;     // no overlap
                if (t0 <= eps && t1 >= length - eps) return false; // fully covered
                if (t0 <= eps) pa += dir * t1;                     // start end covered
                else if (t1 >= length - eps) pb = pa + dir * t0;   // far end covered
                // covered in the middle only: keep it whole (runs on one edge never nest like that)
            }
            return Vector3.Distance(pa, pb) >= 0.1f;
        }

        private static void Pits(MapLibrary library, MapPlan plan, MapBuild build)
        {
            // shaft runs already built: L-shaped pits are several holes sharing edges, and two runs on one
            // line would stack 0.2 m walls inside each other
            var shaftRuns = new List<(Vector3 a, Vector3 b)>();
            foreach (var room in plan.Rooms)
            {
                var random = new System.Random(MapGenerator.Hash(plan.Seed, room.Index, 11, 3));
                foreach (var hole in room.Holes)
                {
                    // shaft walls under every stretch of edge that borders floor, and a hazard rim along it
                    foreach (var (a, b, outward) in Edges(hole))
                    {
                        var length = Vector3.Distance(a, b);
                        var dir = (b - a).normalized;
                        var steps = Mathf.Max(1, Mathf.RoundToInt(length / 0.5f));
                        var step = length / steps;
                        var runStart = -1;
                        for (var i = 0; i <= steps; i++)
                        {
                            var floor = false;
                            if (i < steps)
                            {
                                var p = a + dir * (step * (i + 0.5f)) + outward * 0.05f;
                                var q = new Vector2(p.x, p.z);
                                floor = room.Rect.Contains(q) && !InAnyHole(room, q);
                            }
                            if (floor && runStart < 0) runStart = i;
                            if (floor || runStart < 0) continue;
                            var pa = a + dir * (step * runStart) + outward * 0.1f;
                            var pb = a + dir * (step * i) + outward * 0.1f;
                            runStart = -1;
                            if (ClipShaftRun(shaftRuns, ref pa, ref pb))
                            {
                                shaftRuns.Add((pa, pb));
                                WallPiece(build.Root, pa, pb, -MapPlan.PitDepth, -0.5f, 0.2f, library.PitWall);
                            }
                            var len = Vector3.Distance(pa, pb);
                            if (library.Hazard != null && random.NextDouble() < 0.75)
                            {
                                var mid = (pa + pb) / 2f + outward * 0.05f;
                                var rim = Box(build.Root, "PitRim", new Vector3(mid.x, 0.006f, mid.z), new Vector3(0.18f, 0.012f, len), library.Hazard, false, Quaternion.LookRotation(dir));
                                // stripes repeat along the rim at their own width, not squashed to the box
                                var block = new MaterialPropertyBlock();
                                block.SetVector("_BaseMap_ST", new Vector4(1f, Mathf.Max(1f, Mathf.Round(len / 0.18f)), 0f, 0f));
                                rim.GetComponent<Renderer>().SetPropertyBlock(block);
                            }
                            // a broken guard rail along some edges (it stops short: the rest is open)
                            if (library.Railing != null && random.NextDouble() < 0.35 && len > 1.5f)
                            {
                                var railLength = len * (0.3f + 0.4f * (float)random.NextDouble());
                                Rail(build.Root, pa + outward * 0.25f, pa + outward * 0.25f + dir * railLength, 0f, library.Railing);
                            }
                        }
                    }
                }
                foreach (var b in room.Bridges)
                {
                    Box(build.Root, "Bridge", new Vector3(b.center.x, -0.13f, b.center.y), new Vector3(b.width, 0.3f, b.height), library.Grating != null ? library.Grating : library.Metal);
                }
            }
        }

        private static bool InAnyHole(PlanRoom room, Vector2 p)
        {
            foreach (var h in room.Holes) if (h.Contains(p)) return true;
            foreach (var b in room.Bridges) if (b.Contains(p)) return true;
            return false;
        }

        // The four edges of a rectangle with the direction pointing out of it.
        private static IEnumerable<(Vector3 a, Vector3 b, Vector3 outward)> Edges(Rect r)
        {
            yield return (new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMin), Vector3.back);
            yield return (new Vector3(r.xMin, 0f, r.yMax), new Vector3(r.xMax, 0f, r.yMax), Vector3.forward);
            yield return (new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMin, 0f, r.yMax), Vector3.left);
            yield return (new Vector3(r.xMax, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMax), Vector3.right);
        }

        // A guard rail: posts every 1.5 m, a solid top rail at 1 m (players do not fall through it), a mid rail.
        private static void Rail(Transform parent, Vector3 a, Vector3 b, float y, Material material)
        {
            var length = Vector3.Distance(a, b);
            if (length < 0.3f) return;
            var dir = (b - a).normalized;
            var rot = Quaternion.LookRotation(dir);
            var mid = (a + b) / 2f;
            Box(parent, "RailTop", new Vector3(mid.x, y + 1f, mid.z), new Vector3(0.06f, 0.06f, length), material, true, rot);
            Box(parent, "RailMid", new Vector3(mid.x, y + 0.55f, mid.z), new Vector3(0.05f, 0.05f, length), material, false, rot);
            // a thin invisible-free blocker under the top rail so nothing walks through between the rails
            var block = Box(parent, "RailBlock", new Vector3(mid.x, y + 0.5f, mid.z), new Vector3(0.05f, 1f, length), material, true, rot);
            block.GetComponent<Renderer>().enabled = false;
            for (var t = 0f; t <= length + 0.01f; t += 1.5f)
            {
                var p = a + dir * Mathf.Min(t, length);
                Box(parent, "RailPost", new Vector3(p.x, y + 0.5f, p.z), new Vector3(0.06f, 1f, 0.06f), material, false);
            }
        }

        // ---------------- structures ----------------

        private static void Structures(MapLibrary library, MapPlan plan, MapBuild build)
        {
            foreach (var room in plan.Rooms)
            {
                // no post in front of a doorway (8 m cells put doorways right at a deck's inner edge)
                var doorways = room.Decks.Count > 0 ? MapGenerator.DoorApproaches(plan, room, 3f) : null;
                foreach (var deck in room.Decks)
                {
                    var r = deck.Rect;
                    Box(build.Root, "Deck", new Vector3(r.center.x, deck.Top - 0.15f, r.center.y), new Vector3(r.width, 0.3f, r.height), library.Grating != null ? library.Grating : library.Metal);
                    // posts along the inner edges, down to the floor (not into a pit)
                    var sides = deck.RailSides;
                    void Posts(Vector3 a, Vector3 b)
                    {
                        var len = Vector3.Distance(a, b);
                        var dir = (b - a).normalized;
                        for (var t = 0.3f; t <= len - 0.29f; t += 4f)
                        {
                            var p = a + dir * t;
                            if (plan.InHole(new Vector2(p.x, p.z), 0.2f)) continue;
                            var inDoorway = false;
                            foreach (var d in doorways) if (new Rect(d.xMin - 0.3f, d.yMin - 0.3f, d.width + 0.6f, d.height + 0.6f).Contains(new Vector2(p.x, p.z))) { inDoorway = true; break; }
                            if (inDoorway) continue;
                            Box(build.Root, "DeckPost", new Vector3(p.x, (deck.Top - 0.3f) / 2f, p.z), new Vector3(0.25f, deck.Top - 0.3f, 0.25f), library.Metal);
                        }
                    }
                    void Railing(int side, Vector3 a, Vector3 b, Vector3 inward)
                    {
                        Posts(a + inward * 0.2f, b + inward * 0.2f);
                        if (!sides[side]) return;
                        // split the rail around its gaps
                        var dir = (b - a).normalized;
                        var len = Vector3.Distance(a, b);
                        var cuts = new List<(float, float)>();
                        if (deck.Gaps != null)
                            foreach (var g in deck.Gaps)
                            {
                                var ga = Vector3.Dot(new Vector3(g.xMin, 0f, g.yMin) - a, dir);
                                var gb = Vector3.Dot(new Vector3(g.xMax, 0f, g.yMax) - a, dir);
                                var off = Mathf.Abs(Vector3.Cross(dir, new Vector3(g.center.x, 0f, g.center.y) - a).y);
                                if (off > 0.5f) continue;
                                cuts.Add((Mathf.Min(ga, gb), Mathf.Max(ga, gb)));
                            }
                        cuts.Sort((x, y) => x.Item1.CompareTo(y.Item1));
                        var at = 0f;
                        foreach (var (c0, c1) in cuts)
                        {
                            if (c0 > at) Rail(build.Root, a + inward * 0.1f + dir * at, a + inward * 0.1f + dir * c0, deck.Top, library.Railing);
                            at = Mathf.Max(at, c1);
                        }
                        if (at < len) Rail(build.Root, a + inward * 0.1f + dir * at, b + inward * 0.1f, deck.Top, library.Railing);
                    }
                    Railing(0, new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMin, 0f, r.yMax), Vector3.right);
                    Railing(1, new Vector3(r.xMax, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMax), Vector3.left);
                    Railing(2, new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMin), Vector3.forward);
                    Railing(3, new Vector3(r.xMin, 0f, r.yMax), new Vector3(r.xMax, 0f, r.yMax), Vector3.back);
                }
                foreach (var ramp in room.Ramps) Ramp(library, build, ramp);
            }
        }

        // A straight stair: one sloped collider (smooth to walk and for the NavMesh) under visible steps.
        private static void Ramp(MapLibrary library, MapBuild build, PlanRamp ramp)
        {
            var slope = Mathf.Atan2(ramp.Rise, ramp.Length) * Mathf.Rad2Deg;
            var hyp = Mathf.Sqrt(ramp.Length * ramp.Length + ramp.Rise * ramp.Rise);
            var rot = Quaternion.LookRotation(ramp.Direction) * Quaternion.Euler(-slope, 0f, 0f);
            var center = ramp.Bottom + ramp.Direction * (ramp.Length / 2f) + Vector3.up * (ramp.Rise / 2f) - (rot * Vector3.up) * 0.15f;
            var body = Box(build.Root, "Stairs", center, new Vector3(ramp.Width, 0.3f, hyp), library.Metal, true, rot);
            body.GetComponent<Renderer>().enabled = false;
            var steps = Mathf.CeilToInt(ramp.Rise / 0.3f);
            var run = ramp.Length / steps;
            var rise = ramp.Rise / steps;
            var look = Quaternion.LookRotation(ramp.Direction);
            for (var i = 0; i < steps; i++)
            {
                var p = ramp.Bottom + ramp.Direction * (run * (i + 0.5f)) + Vector3.up * (rise * (i + 0.5f) - 0.02f);
                Box(build.Root, "Step", p, new Vector3(ramp.Width, rise, run), library.Grating != null ? library.Grating : library.Metal, false, look);
            }
            // stringers along both sides
            var side = Vector3.Cross(Vector3.up, ramp.Direction) * (ramp.Width / 2f + 0.05f);
            foreach (var s in new[] { side, -side })
                Box(build.Root, "Stringer", center + s + (rot * Vector3.up) * 0.1f, new Vector3(0.08f, 0.35f, hyp), library.Metal, false, rot);
        }

        // ---------------- furniture ----------------

        // Free floor of one surface (a room, or a deck) on a 25 cm grid: 0 free, 1 kept clear in front of
        // something, 2 taken / wall / hole, 3 doorway approach (no furniture, but fine to stand in).
        private sealed class Surface
        {
            public Rect Area;                 // the whole floor (the occupancy grid covers it)
            public Rect Zone;                 // where pieces go now: the whole floor, or one zone of a big room
            public float Y;
            public bool[] WallSides = { true, true, true, true }; // west, east, south, north of Zone can take furniture
            public byte[,] Cells;
            public int W, H;

            public Surface(Rect area, float y)
            {
                Area = area;
                Zone = area;
                Y = y;
                W = Mathf.Max(1, Mathf.FloorToInt(area.width / Grid));
                H = Mathf.Max(1, Mathf.FloorToInt(area.height / Grid));
                Cells = new byte[W, H];
            }

            private Surface() { }

            // The same floor (shared occupancy) placing into one zone of it; only the zone's sides that are real
            // walls take wall pieces (an open side is the middle of the room).
            public Surface View(Rect zone)
            {
                var z = Rect.MinMaxRect(Mathf.Max(zone.xMin, Area.xMin), Mathf.Max(zone.yMin, Area.yMin), Mathf.Min(zone.xMax, Area.xMax), Mathf.Min(zone.yMax, Area.yMax));
                return new Surface
                {
                    Area = Area, Zone = z, Y = Y, Cells = Cells, W = W, H = H,
                    WallSides = new[]
                    {
                        WallSides[0] && z.xMin <= Area.xMin + 0.05f, WallSides[1] && z.xMax >= Area.xMax - 0.05f,
                        WallSides[2] && z.yMin <= Area.yMin + 0.05f, WallSides[3] && z.yMax >= Area.yMax - 0.05f,
                    },
                };
            }

            // 2 always wins; 3 (doorway approach) only over free or kept-clear cells; 1 only over free cells.
            public void Mark(Rect r, byte value)
            {
                Range(r, out var x0, out var x1, out var z0, out var z1);
                for (var x = x0; x <= x1; x++)
                    for (var z = z0; z <= z1; z++)
                    {
                        var c = Cells[x, z];
                        if (value == 2) Cells[x, z] = 2;
                        else if (value == 3) { if (c == 0 || c == 1) Cells[x, z] = 3; }
                        else if (value == 1) { if (c == 0) Cells[x, z] = 1; }
                    }
            }

            private void Range(Rect r, out int x0, out int x1, out int z0, out int z1)
            {
                x0 = Mathf.Clamp(Mathf.FloorToInt((r.xMin - Area.xMin) / Grid), 0, W - 1);
                x1 = Mathf.Clamp(Mathf.CeilToInt((r.xMax - Area.xMin) / Grid) - 1, 0, W - 1);
                z0 = Mathf.Clamp(Mathf.FloorToInt((r.yMin - Area.yMin) / Grid), 0, H - 1);
                z1 = Mathf.Clamp(Mathf.CeilToInt((r.yMax - Area.yMin) / Grid) - 1, 0, H - 1);
            }

            public bool Inside(Rect r) => r.xMin >= Area.xMin - 0.01f && r.xMax <= Area.xMax + 0.01f && r.yMin >= Area.yMin - 0.01f && r.yMax <= Area.yMax + 0.01f;
            private bool InZone(Rect r) => r.xMin >= Zone.xMin - 0.01f && r.xMax <= Zone.xMax + 0.01f && r.yMin >= Zone.yMin - 0.01f && r.yMax <= Zone.yMax + 0.01f;

            // footprint: every cell free (inside the zone); clearance: nothing solid (anywhere on the floor)
            public bool Free(Rect footprint, Rect clearance)
            {
                if (!InZone(footprint)) return false;
                Range(footprint, out var x0, out var x1, out var z0, out var z1);
                for (var x = x0; x <= x1; x++) for (var z = z0; z <= z1; z++) if (Cells[x, z] != 0) return false;
                if (clearance.width > 0f && clearance.height > 0f)
                {
                    if (!Inside(clearance)) return false;
                    Range(clearance, out x0, out x1, out z0, out z1);
                    for (var x = x0; x <= x1; x++) for (var z = z0; z <= z1; z++) if (Cells[x, z] == 2) return false;
                }
                return true;
            }
        }

        private static Rect Footprint(Vector3 center, Quaternion rotation, Vector2 size)
        {
            var yaw = Mathf.Repeat(rotation.eulerAngles.y, 180f);
            var sideways = yaw > 45f && yaw < 135f;
            var w = sideways ? size.y : size.x;
            var d = sideways ? size.x : size.y;
            return new Rect(center.x - w / 2f, center.z - d / 2f, w, d);
        }

        private static Rect Clearance(Vector3 center, Quaternion rotation, Vector2 size, float clear)
        {
            if (clear <= 0f) return new Rect(0f, 0f, 0f, 0f);
            var front = rotation * Vector3.forward;
            var c = center + front * (size.y / 2f + clear / 2f);
            return Footprint(c, rotation, new Vector2(size.x * 0.8f, clear));
        }

        // Tries to put a piece on the surface. Wall pieces back onto one of its walls, corner pieces into a corner,
        // centre pieces somewhere in the open with a random quarter turn.
        private static bool TryPlace(Surface s, FurniturePiece piece, System.Random random, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            var size = piece.Footprint + new Vector2(0.05f, 0.05f);
            var r = s.Zone;
            if (piece.Placement == FurniturePlacement.Center)
            {
                for (var attempt = 0; attempt < 40; attempt++)
                {
                    var yaw = random.Next(4) * 90f;
                    var rot = Quaternion.Euler(0f, yaw, 0f);
                    var margin = 1f + Mathf.Max(size.x, size.y) / 2f;
                    if (r.width < margin * 2f || r.height < margin * 2f) return false;
                    var p = new Vector3(Mathf.Lerp(r.xMin + margin, r.xMax - margin, (float)random.NextDouble()), s.Y, Mathf.Lerp(r.yMin + margin, r.yMax - margin, (float)random.NextDouble()));
                    var fp = Footprint(p, rot, size);
                    var all = new Rect(fp.xMin - 0.7f, fp.yMin - 0.7f, fp.width + 1.4f, fp.height + 1.4f); // walk round it
                    if (!s.Free(fp, all)) continue;
                    s.Mark(fp, 2);
                    s.Mark(all, 1);
                    position = p;
                    rotation = rot;
                    return true;
                }
                return false;
            }
            var sides = new List<int> { 0, 1, 2, 3 };
            MapGenerator.Shuffle(sides, random);
            foreach (var side in sides)
            {
                if (!s.WallSides[side]) continue;
                Vector3 inward, a, b;
                switch (side)
                {
                    case 0: inward = Vector3.right; a = new Vector3(r.xMin, s.Y, r.yMin); b = new Vector3(r.xMin, s.Y, r.yMax); break;
                    case 1: inward = Vector3.left; a = new Vector3(r.xMax, s.Y, r.yMin); b = new Vector3(r.xMax, s.Y, r.yMax); break;
                    case 2: inward = Vector3.forward; a = new Vector3(r.xMin, s.Y, r.yMin); b = new Vector3(r.xMax, s.Y, r.yMin); break;
                    default: inward = Vector3.back; a = new Vector3(r.xMin, s.Y, r.yMax); b = new Vector3(r.xMax, s.Y, r.yMax); break;
                }
                var rot = Quaternion.LookRotation(inward);
                var dir = (b - a).normalized;
                var length = Vector3.Distance(a, b);
                var half = size.x / 2f + 0.25f;
                if (length < half * 2f) continue;
                var candidates = new List<float>();
                if (piece.Placement == FurniturePlacement.Corner) { candidates.Add(half); candidates.Add(length - half); }
                else for (var t = half; t <= length - half; t += 0.5f) candidates.Add(t);
                MapGenerator.Shuffle(candidates, random);
                foreach (var t in candidates)
                {
                    var p = a + dir * t + inward * (size.y / 2f + 0.03f); // (the surface is already inset from the wall)
                    var fp = Footprint(p, rot, size);
                    var clear = Clearance(p, rot, size, piece.FrontClearance);
                    if (!s.Free(fp, clear)) continue;
                    s.Mark(fp, 2);
                    s.Mark(clear, 1);
                    position = p;
                    rotation = rot;
                    return true;
                }
            }
            return false;
        }

        // ---------------- room set pieces ----------------

        private static readonly HashSet<string> KitchenRun = new() { "fridge", "counter_upper", "counter", "counter_sink", "stove", "electric_stove", "prep_table" };
        private static readonly HashSet<string> TvPieces = new() { "tv_cabinet", "tv_sideboard", "tv_cabinet_doors", "cn_altar", "altar_candles", "fireplace" };
        private static readonly HashSet<string> Seats = new() { "sofa", "us_sofa", "cn_sofa", "sofa_small", "couch_qh", "sofa_corner", "antique_sofa", "painted_sofa", "pg_chesterfield" };
        private static readonly HashSet<string> LowTables = new() { "low_table_set", "jp_tea_table", "coffee_table_round", "cn_tea_set", "cross_table", "gothic_table", "pg_ottoman" };
        private static readonly HashSet<string> Beds = new() { "bed_single", "bed_double", "bed_bunk", "futon_bed", "bed_king", "bed_gothic", "bed_iron", "pg_hospital_bed", "pg_metal_bed" };
        private static readonly HashSet<string> Nightstands = new() { "nightstand", "nightstand_wood", "classic_nightstand", "side_table" };
        private static readonly HashSet<string> Desks = new() { "desk", "office_desk", "school_desk", "laptop_desk", "repair_bench", "vice_bench", "work_table", "desk_corner" };
        private static readonly HashSet<string> Shelves = new() { "konbini_shelf", "steel_shelf", "steel_shelf_wide", "pantry_shelf", "shelf_large", "worn_rack", "pallet_cement" };
        private static readonly HashSet<string> TableSets = new() { "round_table_set", "cafe_table", "dining_set", "kn_round_set", "picnic_set", "long_table", "table" };

        private delegate bool PlaceAt(FurnitureEntry entry, Surface s, Vector3 p, Quaternion rot);

        // A wall of the surface: its start, direction along it, the way into the room, its length.
        private static void WallFrame(Surface s, int side, out Vector3 a, out Vector3 dir, out Vector3 inward, out float length)
        {
            var r = s.Zone;
            switch (side)
            {
                case 0: a = new Vector3(r.xMin, s.Y, r.yMin); dir = Vector3.forward; inward = Vector3.right; length = r.height; break;
                case 1: a = new Vector3(r.xMax, s.Y, r.yMin); dir = Vector3.forward; inward = Vector3.left; length = r.height; break;
                case 2: a = new Vector3(r.xMin, s.Y, r.yMin); dir = Vector3.right; inward = Vector3.forward; length = r.width; break;
                default: a = new Vector3(r.xMin, s.Y, r.yMax); dir = Vector3.right; inward = Vector3.back; length = r.width; break;
            }
        }

        private static string Take(List<string> must, HashSet<string> set)
        {
            for (var i = 0; i < must.Count; i++)
                if (set.Contains(must[i])) { var id = must[i]; must.RemoveAt(i); return id; }
            return null;
        }

        // Lays out the anchor set of a room (or of one zone of a big room, laid out as `area`).
        private static void Compose(MapLibrary library, PlanRoom room, MapArea area, Surface s, System.Random random, List<string> must, PlaceAt put)
        {
            var sides = new List<int> { 0, 1, 2, 3 };
            MapGenerator.Shuffle(sides, random);
            sides.RemoveAll(i => !s.WallSides[i]); // a zone's open side is the middle of the room
            switch (area)
            {
                case MapArea.Kitchen:
                {
                    // fridge, then the counters, sink and stove shoulder to shoulder along one wall
                    var run = new List<string>();
                    string id;
                    while ((id = Take(must, KitchenRun)) != null) run.Add(id);
                    run.Sort((x, y) => (x == "fridge" ? 0 : 1).CompareTo(y == "fridge" ? 0 : 1));
                    foreach (var side in sides)
                    {
                        WallFrame(s, side, out var a, out var dir, out var inward, out var length);
                        var t = 0.15f;
                        var left = new List<string>();
                        foreach (var pid in run)
                        {
                            var e = library.FindFurniture(pid);
                            if (e?.Prefab == null) continue;
                            var size = e.Prefab.Footprint + new Vector2(0.05f, 0.05f);
                            var placed = false;
                            for (var shift = 0; shift < 12 && !placed; shift++)
                            {
                                var at = t + size.x / 2f + shift * 0.5f;
                                if (at + size.x / 2f > length) break;
                                if (put(e, s, a + dir * at + inward * (size.y / 2f + 0.03f), Quaternion.LookRotation(inward))) { placed = true; t = at + size.x / 2f; }
                            }
                            if (!placed) left.Add(pid);
                        }
                        run = left;
                        if (run.Count == 0) break;
                    }
                    must.AddRange(run);
                    // a table in the middle of the floor
                    var tableId = Take(must, TableSets);
                    var tableFromList = tableId != null;
                    tableId ??= "table";
                    var tableEntry = library.FindFurniture(tableId);
                    var tablePlaced = false;
                    if (tableEntry?.Prefab != null && !room.IsSide)
                    {
                        var centre = new Vector3(s.Zone.center.x, s.Y, s.Zone.center.y);
                        var turn = Quaternion.Euler(0f, random.Next(2) * 90f, 0f);
                        for (var gx = 0; gx < 3 && !tablePlaced; gx++)
                            for (var gz = 0; gz < 3 && !tablePlaced; gz++)
                            {
                                // the centre first, then the eight points 1.2 m around it
                                var ox = gx == 0 ? 0 : gx == 1 ? -1 : 1;
                                var oz = gz == 0 ? 0 : gz == 1 ? -1 : 1;
                                tablePlaced = put(tableEntry, s, centre + new Vector3(ox * 1.2f, 0f, oz * 1.2f), turn);
                            }
                    }
                    if (!tablePlaced && tableFromList) must.Add(tableId);
                    break;
                }
                case MapArea.Living:
                {
                    // the TV (or altar, fireplace) on a wall, the sofa facing it, a low table between them
                    var tv = Take(must, TvPieces);
                    var seat = Take(must, Seats);
                    var table = Take(must, LowTables);
                    var done = tv == null;
                    foreach (var side in sides)
                    {
                        if (done) break;
                        WallFrame(s, side, out var a, out var dir, out var inward, out var length);
                        var te = library.FindFurniture(tv);
                        if (te?.Prefab == null) break;
                        var size = te.Prefab.Footprint + new Vector2(0.05f, 0.05f);
                        for (var attempt = 0; attempt < 6 && !done; attempt++)
                        {
                            var at = length / 2f + (attempt - 2.5f) * 1f;
                            var p = a + dir * at + inward * (size.y / 2f + 0.03f);
                            if (!put(te, s, p, Quaternion.LookRotation(inward))) continue;
                            done = true;
                            var se = seat != null ? library.FindFurniture(seat) : null;
                            if (se?.Prefab != null && put(se, s, p + inward * (size.y / 2f + 3.1f + se.Prefab.Footprint.y / 2f), Quaternion.LookRotation(-inward))) seat = null;
                            var le = table != null ? library.FindFurniture(table) : null;
                            if (le?.Prefab != null && put(le, s, p + inward * (size.y / 2f + 1.55f), Quaternion.LookRotation(inward))) table = null;
                        }
                    }
                    if (!done && tv != null) must.Add(tv);
                    if (seat != null) must.Add(seat);
                    if (table != null) must.Add(table);
                    break;
                }
                case MapArea.Bedroom:
                {
                    // the bed's head against a wall, a nightstand on each side
                    var bed = Take(must, Beds);
                    if (bed == null) break;
                    var be = library.FindFurniture(bed);
                    var stand = Take(must, Nightstands) ?? "nightstand";
                    var ne = library.FindFurniture(stand);
                    var done = false;
                    foreach (var side in sides)
                    {
                        if (done || be?.Prefab == null) break;
                        WallFrame(s, side, out var a, out var dir, out var inward, out var length);
                        var size = be.Prefab.Footprint + new Vector2(0.05f, 0.05f);
                        for (var attempt = 0; attempt < 8 && !done; attempt++)
                        {
                            var at = Mathf.Lerp(size.x / 2f + 0.8f, length - size.x / 2f - 0.8f, (float)random.NextDouble());
                            var p = a + dir * at + inward * (size.y / 2f + 0.03f);
                            if (!put(be, s, p, Quaternion.LookRotation(inward))) continue;
                            done = true;
                            if (ne?.Prefab == null) break;
                            var ns = ne.Prefab.Footprint + new Vector2(0.05f, 0.05f);
                            // a grid cell (25 cm) apart, else the bed's own footprint cells refuse it
                            foreach (var k in new[] { -1f, 1f })
                                put(ne, s, a + dir * (at + k * (size.x / 2f + ns.x / 2f + Grid + 0.02f)) + inward * (ns.y / 2f + 0.03f), Quaternion.LookRotation(inward));
                        }
                    }
                    if (!done) must.Add(bed);
                    break;
                }
                case MapArea.Office:
                case MapArea.Workshop:
                    Rows(library, room, s, random, must, Desks, 1.3f, 0.9f, put);
                    break;
                case MapArea.Shop:
                case MapArea.Storage:
                    Rows(library, room, s, random, must, Shelves, 1.6f, 0.05f, put);
                    break;
                case MapArea.Dining:
                    Rows(library, room, s, random, must, TableSets, 1.2f, 1.2f, put);
                    break;
            }
        }

        // Rows of one piece (the first of the set the recipe lists), all facing the same way, in the open middle
        // of the room: desks in an office, shelf aisles in a shop, tables in a restaurant.
        private static void Rows(MapLibrary library, PlanRoom room, Surface s, System.Random random, List<string> must, HashSet<string> set, float aisle, float gap, PlaceAt put)
        {
            var id = Take(must, set);
            if (id == null) return;
            var others = new List<string>();
            while (Take(must, set) is { } more) if (more != id) others.Add(more);
            must.AddRange(others); // the other kinds still go in, placed as usual
            var e = library.FindFurniture(id);
            if (e?.Prefab == null) { must.Add(id); return; }
            var size = e.Prefab.Footprint + new Vector2(0.05f, 0.05f);
            var r = s.Zone;
            var inner = Rect.MinMaxRect(r.xMin + 1.4f, r.yMin + 1.4f, r.xMax - 1.4f, r.yMax - 1.4f);
            if (inner.width < size.x || inner.height < size.y) { must.Add(id); return; }
            var alongX = inner.width >= inner.height;
            var rot = Quaternion.Euler(0f, alongX ? (random.Next(2) == 0 ? 0f : 180f) : (random.Next(2) == 0 ? 90f : 270f), 0f);
            var w = alongX ? size.x : size.y;   // along a row
            var d = alongX ? size.y : size.x;   // across rows
            var stepAlong = w + gap;
            var stepAcross = d + aisle;
            var spanAlong = alongX ? inner.width : inner.height;
            var spanAcross = alongX ? inner.height : inner.width;
            var nAlong = Mathf.Max(1, Mathf.FloorToInt((spanAlong + gap) / stepAlong));
            var nAcross = Mathf.Max(1, Mathf.FloorToInt((spanAcross + aisle) / stepAcross));
            // whole rows only, within what the room may hold of it
            var cap = e.Cap(room.CellCount);
            nAlong = Mathf.Min(nAlong, cap);
            nAcross = Mathf.Clamp(cap / nAlong, 1, nAcross);
            var placed = 0;
            for (var j = 0; j < nAcross; j++)
                for (var i = 0; i < nAlong; i++)
                {
                    var u = (i - (nAlong - 1) / 2f) * stepAlong;
                    var v = (j - (nAcross - 1) / 2f) * stepAcross;
                    var p = new Vector3(inner.center.x + (alongX ? u : v), s.Y, inner.center.y + (alongX ? v : u));
                    if (put(e, s, p, rot)) placed++;
                }
            if (placed == 0) must.Add(id);
        }

        private static Surface RoomSurface(MapPlan plan, PlanRoom room)
        {
            var inset = MapPlan.WallThickness / 2f;
            var area = Rect.MinMaxRect(room.Rect.xMin + inset, room.Rect.yMin + inset, room.Rect.xMax - inset, room.Rect.yMax - inset);
            var s = new Surface(area, 0f);
            foreach (var h in room.Holes) s.Mark(new Rect(h.xMin - 0.5f, h.yMin - 0.5f, h.width + 1f, h.height + 1f), 2);
            foreach (var b in room.Bridges) s.Mark(new Rect(b.xMin - 0.5f, b.yMin - 0.5f, b.width + 1f, b.height + 1f), 2);
            foreach (var so in room.Solids) s.Mark(so, 2);
            foreach (var ramp in room.Ramps) s.Mark(MapGenerator.RampRect(ramp), 2);
            foreach (var deck in room.Decks)
            {
                // under a deck is fine, but not its posts along the inner edge
                var d = deck.Rect;
                if (deck.RailSides[0]) s.Mark(new Rect(d.xMin - 0.3f, d.yMin, 0.6f, d.height), 2);
                if (deck.RailSides[1]) s.Mark(new Rect(d.xMax - 0.3f, d.yMin, 0.6f, d.height), 2);
                if (deck.RailSides[2]) s.Mark(new Rect(d.xMin, d.yMin - 0.3f, d.width, 0.6f), 2);
                if (deck.RailSides[3]) s.Mark(new Rect(d.xMin, d.yMax - 0.3f, d.width, 0.6f), 2);
            }
            foreach (var a in MapGenerator.DoorApproaches(plan, room)) s.Mark(a, 3);
            return s;
        }

        private static void Furnish(MapLibrary library, MapPlan plan, MapBuild build, Dictionary<int, List<FurniturePiece>> placed, List<Rect> tall)
        {
            var wardrobes = plan.Def.Wardrobes;
            var supplyPlaced = false;
            // the supply station: a room around the middle of the map (by doorways from the ship)
            var maxDepth = 0;
            foreach (var r in plan.Rooms) if (r.Depth != int.MaxValue) maxDepth = Mathf.Max(maxDepth, r.Depth);
            var supplyOrder = new List<PlanRoom>(plan.Rooms);
            supplyOrder.Sort((a, b) =>
            {
                var c = Mathf.Abs(a.Depth - maxDepth / 2).CompareTo(Mathf.Abs(b.Depth - maxDepth / 2));
                return c != 0 ? c : a.Index.CompareTo(b.Index);
            });

            var surfaces = new Dictionary<int, Surface>();
            foreach (var room in plan.Rooms)
            {
                var list = new List<FurniturePiece>();
                placed[room.Index] = list;
                var random = new System.Random(MapGenerator.Hash(plan.Seed, room.Index, 21, plan.Level));
                var surface = RoomSurface(plan, room);
                surfaces[room.Index] = surface;
                if (room.Corridor) continue;
                var recipe = room.Recipe;
                if (recipe == null) continue;
                var counts = new Dictionary<string, int>();
                bool Put(FurnitureEntry entry, Surface s)
                {
                    if (entry == null || entry.Prefab == null || !entry.In(plan.Country)) return false;
                    counts.TryGetValue(entry.Prefab.Id, out var n);
                    if (n >= entry.Cap(room.CellCount)) return false;
                    if (!TryPlace(s, entry.Prefab, random, out var p, out var rot)) return false;
                    var go = Object.Instantiate(entry.Prefab.gameObject, p, rot, build.Root);
                    go.name = entry.Prefab.Id;
                    list.Add(go.GetComponent<FurniturePiece>());
                    counts[entry.Prefab.Id] = n + 1;
                    if (entry.Prefab.Height > 1.9f) tall.Add(Footprint(p, rot, entry.Prefab.Footprint));
                    return true;
                }
                bool PutAt(FurnitureEntry entry, Surface s, Vector3 p, Quaternion rot)
                {
                    if (entry == null || entry.Prefab == null || !entry.In(plan.Country)) return false;
                    counts.TryGetValue(entry.Prefab.Id, out var n);
                    if (n >= entry.Cap(room.CellCount)) return false;
                    var size = entry.Prefab.Footprint + new Vector2(0.05f, 0.05f);
                    var fp = Footprint(p, rot, size);
                    var clear = Clearance(p, rot, size, entry.Prefab.FrontClearance);
                    if (!s.Free(fp, clear)) return false;
                    s.Mark(fp, 2);
                    s.Mark(clear, 1);
                    var go = Object.Instantiate(entry.Prefab.gameObject, p, rot, build.Root);
                    go.name = entry.Prefab.Id;
                    list.Add(go.GetComponent<FurniturePiece>());
                    counts[entry.Prefab.Id] = n + 1;
                    if (entry.Prefab.Height > 1.9f) tall.Add(Footprint(p, rot, entry.Prefab.Footprint));
                    return true;
                }
                // the room's set piece first (a kitchen counter run, the TV corner, a bed with its nightstands,
                // rows of desks, shelf aisles, a grid of tables), then whatever else the recipe lists
                var optional = new List<string>(recipe.Optional);
                MapGenerator.Shuffle(optional, random);
                // accessories go against the walls and into the corners; only a dining room puts more tables out
                // in the open (the middle belongs to the anchor sets). Every piece once before any comes twice.
                void Accessorize(Surface zs, int max)
                {
                    var added = 0;
                    for (var pass = 0; pass < 3 && added < max; pass++)
                        foreach (var id in optional)
                        {
                            if (added >= max) break;
                            var entry = library.FindFurniture(id);
                            if (entry?.Prefab == null) continue;
                            if (entry.Prefab.Placement == FurniturePlacement.Center && room.Area != MapArea.Dining) continue;
                            if (counts.TryGetValue(entry.Prefab.Id, out var used) && used > pass) continue;
                            if (Put(entry, zs)) added++;
                        }
                }
                var zoneRects = new List<Rect>();
                if (room.CellCount > 1 && !room.IsSide && recipe.Zones != null && recipe.Zones.Length > 0)
                    for (var cx = room.Cells.xMin; cx < room.Cells.xMax; cx++)
                        for (var cz = room.Cells.yMin; cz < room.Cells.yMax; cz++)
                            zoneRects.Add(plan.CellRect(cx, cz));
                if (zoneRects.Count == 0)
                {
                    // the room's set piece first (a kitchen counter run, the TV corner, a bed with its nightstands,
                    // rows of desks, shelf aisles, a grid of tables), then whatever else the recipe lists
                    var must = new List<string>(recipe.Must);
                    Compose(library, room, room.Area, surface, random, must, PutAt);
                    foreach (var id in must) Put(library.FindFurniture(id), surface);
                    Accessorize(surface, recipe.OptionalMax * Mathf.Max(1, room.CellCount) / (room.IsSide ? 2 : 1));
                }
                else
                {
                    // a big room is several zones, one per 8 m cell: the first gets the room's own anchor set, the
                    // others the recipe's zone sets in turn (a dining corner by the living room, more aisles and the
                    // counter in a shop, desk rows + a meeting table + storage in an office), each with its own
                    // accessories along the walls it touches
                    MapGenerator.Shuffle(zoneRects, random);
                    var next = random.Next(recipe.Zones.Length);
                    for (var zi = 0; zi < zoneRects.Count; zi++)
                    {
                        var zs = surface.View(zoneRects[zi]);
                        var area = room.Area;
                        List<string> set;
                        if (zi == 0) set = new List<string>(recipe.Must);
                        else
                        {
                            var spec = recipe.Zones[next++ % recipe.Zones.Length];
                            var colon = spec.IndexOf(':');
                            if (colon > 0 && System.Enum.TryParse(spec.Substring(0, colon), out MapArea parsed)) area = parsed;
                            set = new List<string>(spec.Substring(colon + 1).Split(','));
                        }
                        Compose(library, room, area, zs, random, set, PutAt);
                        foreach (var id in set) Put(library.FindFurniture(id.Trim()), zs);
                        Accessorize(zs, recipe.OptionalMax);
                    }
                }
                // decks get shelves and work benches of their own
                foreach (var deck in room.Decks)
                {
                    var ds = new Surface(Rect.MinMaxRect(deck.Rect.xMin + 0.2f, deck.Rect.yMin + 0.2f, deck.Rect.xMax - 0.2f, deck.Rect.yMax - 0.2f), deck.Top);
                    ds.WallSides = new[] { !deck.RailSides[0], !deck.RailSides[1], !deck.RailSides[2], !deck.RailSides[3] };
                    // keep the top of the stairs clear
                    foreach (var ramp in room.Ramps)
                    {
                        var top = ramp.Bottom + ramp.Direction * ramp.Length;
                        ds.Mark(new Rect(top.x - 1.6f, top.z - 1.6f, 3.2f, 3.2f), 3);
                    }
                    var deckPieces = 0;
                    foreach (var id in optional)
                    {
                        if (deckPieces >= 3) break;
                        var entry = library.FindFurniture(id);
                        if (entry?.Prefab == null || entry.Prefab.Placement != FurniturePlacement.Wall || entry.Prefab.Height > 3f) continue;
                        if (Put(entry, ds)) deckPieces++;
                    }
                }
                // walk-in wardrobes (hiding places) in bedrooms and living rooms
                if (wardrobes > 0 && library.WardrobePrefab != null && (room.Area & (MapArea.Bedroom | MapArea.Living)) != 0)
                {
                    var wardrobe = WardrobePiece;
                    if (TryPlace(surface, wardrobe, random, out var p, out var rot))
                    {
                        build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Wardrobe, Prefab = library.WardrobePrefab, Position = p, Rotation = rot, Room = room.Index, Id = "wardrobe" });
                        tall.Add(Footprint(p, rot, wardrobe.Footprint));
                        wardrobes--;
                    }
                }
            }
            // the supply station
            foreach (var room in supplyOrder)
            {
                if (supplyPlaced || library.SupplyStationPrefab == null) break;
                if (room.Corridor || room.IsSide || room.Structure != StructureKind.None) continue;
                var random = new System.Random(MapGenerator.Hash(plan.Seed, room.Index, 23, 0));
                if (!TryPlace(surfaces[room.Index], SupplyPiece, random, out var p, out var rot)) continue;
                build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Supply, Prefab = library.SupplyStationPrefab, Position = p, Rotation = rot, Room = room.Index, Id = "supply" });
                supplyPlaced = true;
            }
            lastSurfaces = surfaces;
        }

        private static Dictionary<int, Surface> lastSurfaces;

        private static FurniturePiece wardrobePiece, supplyPiece;

        // Stand-ins with the wardrobe's / supply station's footprints (they are networked, so not furniture).
        private static FurniturePiece WardrobePiece => wardrobePiece != null ? wardrobePiece : wardrobePiece = Stand("Wardrobe", new Vector2(1.55f, 1.12f), 2.15f, 1.2f);
        private static FurniturePiece SupplyPiece => supplyPiece != null ? supplyPiece : supplyPiece = Stand("Supply", new Vector2(1.3f, 0.8f), 1.9f, 1.5f);

        private static FurniturePiece Stand(string id, Vector2 footprint, float height, float clear)
        {
            var go = new GameObject("MapStandIn_" + id) { hideFlags = HideFlags.HideAndDontSave };
            var p = go.AddComponent<FurniturePiece>();
            p.Id = id;
            p.Footprint = footprint;
            p.Height = height;
            p.FrontClearance = clear;
            p.Placement = FurniturePlacement.Wall;
            return p;
        }

        // ---------------- fixtures: lamps, CCTV, swing doors ----------------

        private static void Fixtures(MapLibrary library, MapPlan plan, MapBuild build, List<Rect> tall, Dictionary<int, List<FurniturePiece>> placed)
        {
            var theme = plan.Theme;
            // lamps: few and far between (one per 12 m cell, centred), so the map stays dark. Darker levels leave
            // some of them dead instead of moving the rest about. A spot over a hole or under tall furniture slides
            // towards the room's centre, else hangs a few metres to the side (beside the pit); corridors get one
            // over the crossing.
            // (2026-11-29: the map is darker - the player has a flashlight. The lobby is always lit; a small room
            // gets a lamp one time in three (two in three next to the lobby, so the way back to the ship and
            // the transmitter is never all dark); a merged room 1-2, a tall hall 2-3; corridor lamps at least
            // 9 m apart since the 5 m cells, so most corridor cells have none.)
            var corridorLamps = new List<Vector2>();
            var lampOrder = new List<PlanRoom>(plan.Rooms);
            lampOrder.Sort((a, b) => a.Depth.CompareTo(b.Depth) != 0 ? a.Depth.CompareTo(b.Depth) : a.Index.CompareTo(b.Index));
            if (library.LampPrefab != null)
                foreach (var room in lampOrder)
                {
                    var random = new System.Random(MapGenerator.Hash(plan.Seed, room.Index, 31, 0));
                    var r = room.Rect;
                    var spots = new List<Vector3>();
                    bool Free(Vector2 p)
                    {
                        if (!r.Contains(p) || plan.InHole(p, 0.4f)) return false;
                        if (room.Corridor && !OnStrip(room, p)) return false;
                        foreach (var t in tall) if (t.Contains(p)) return false;
                        return true;
                    }
                    void Add(Vector2 p)
                    {
                        var c = r.center;
                        for (var step = 0; step <= 8; step++)
                        {
                            var q = Vector2.MoveTowards(p, c, step * 0.25f);
                            if (Free(q)) { spots.Add(new Vector3(q.x, 0f, q.y)); return; }
                        }
                        for (var radius = 2; radius <= 5; radius++)
                            for (var a = 0; a < 8; a++)
                            {
                                var q = p + (Vector2)(Quaternion.Euler(0f, 0f, a * 45f) * Vector2.right) * radius;
                                if (Free(q)) { spots.Add(new Vector3(q.x, 0f, q.y)); return; }
                            }
                    }
                    if (room.Corridor)
                    {
                        var c = r.center;
                        var near = false;
                        foreach (var q in corridorLamps) if ((q - c).sqrMagnitude < 9f * 9f) { near = true; break; }
                        if (!near) { Add(c); if (spots.Count > 0) corridorLamps.Add(new Vector2(spots[0].x, spots[0].z)); }
                    }
                    else if (room.Entrance) Add(r.center);
                    else if (room.Structure != StructureKind.None)
                    {
                        // 2 or 3 down the hall's diagonal
                        var n = 2 + random.Next(2);
                        for (var i = 0; i < n; i++) Add(Vector2.Lerp(r.min, r.max, (i + 0.5f) / n));
                    }
                    else if (room.CellCount > 1)
                    {
                        var n = 1 + random.Next(2);
                        var alongX = r.width >= r.height;
                        for (var i = 0; i < n; i++)
                            Add(alongX ? new Vector2(r.xMin + (i + 0.5f) * r.width / n, r.center.y) : new Vector2(r.center.x, r.yMin + (i + 0.5f) * r.height / n));
                    }
                    else if (random.NextDouble() < (room.Depth <= 1 ? 0.67 : 0.33)) Add(r.center);
                    if (spots.Count == 0) continue;
                    // dead lamps on darker levels (LampsPerCell 1.6 = all lit, 0.9 = about a third out), never all
                    // and never more than half a room's spots (a big hall with 4 keeps at least 2 lit)
                    var dead = Mathf.Clamp01((1.6f - plan.Def.LampsPerCell) / 1.6f * 0.75f);
                    var maxDead = spots.Count / 2;
                    var lit = 0;
                    var deadCount = 0;
                    var hung = new List<NetSpawn>();
                    for (var i = 0; i < spots.Count; i++)
                    {
                        var last = i == spots.Count - 1 && lit == 0;
                        if (!last && !room.Entrance && deadCount < maxDead && random.NextDouble() < dead) { deadCount++; continue; }
                        lit++;
                        // under a 3 m home ceiling the lamp hangs flush (its shade just under the ceiling, the cord
                        // up into it), not on the long 4 m-room cord that would put it at eye height
                        var drop = room.Height < LowRoom ? LampDropLow : LampDrop;
                        var lamp = new NetSpawn { Kind = SpawnKind.Lamp, Prefab = library.LampPrefab, Position = spots[i] + Vector3.up * (room.Height - drop), Room = room.Index, Id = "lamp" };
                        build.Spawns.Add(lamp);
                        hung.Add(lamp);
                    }
                    // Of the lamps hung, some are out at the start (2026-11-30): a player pumps power into one with
                    // the nose (right button) to light it. A quarter on level 1 up to almost half on level 5; never
                    // in the entrance room, and a room with several lamps keeps at least one on. Its own random, so
                    // the placement above stays exactly as it was.
                    if (!room.Entrance)
                    {
                        var outRandom = new System.Random(MapGenerator.Hash(plan.Seed, room.Index, 33, plan.Level));
                        var outChance = 0.25f + 0.05f * (Mathf.Clamp(plan.Level, 1, 5) - 1);
                        var outCount = 0;
                        foreach (var lamp in hung)
                            if ((hung.Count == 1 || outCount < hung.Count - 1) && outRandom.NextDouble() < outChance) { lamp.StartsOff = true; outCount++; }
                    }
                }

            // CCTV: one camera each in a random set of rooms (never side rooms), on a wall away from the doorways
            if (library.CctvPrefab != null)
            {
                var random = new System.Random(MapGenerator.Hash(plan.Seed, 0, 41, plan.Level));
                var rooms = new List<PlanRoom>();
                foreach (var r in plan.Rooms) if (!r.IsSide) rooms.Add(r);
                MapGenerator.Shuffle(rooms, random);
                // rooms come before corridors; the lobby always gets one (the first view out of the ship)
                rooms.Sort((a, b) => (a.Entrance ? 0 : a.Corridor ? 2 : 1).CompareTo(b.Entrance ? 0 : b.Corridor ? 2 : 1));
                // everything standing on the floor: a camera must not hang behind it (players walk up to the
                // wall under a camera to charge it)
                var blockers = new List<Rect>(tall);
                foreach (var list in placed.Values)
                    foreach (var piece in list)
                        if (piece != null) blockers.Add(Footprint(piece.transform.position, piece.transform.rotation, piece.Footprint));
                foreach (var s in build.Spawns)
                    if (s.Kind is SpawnKind.Supply or SpawnKind.Wardrobe)
                        blockers.Add(Footprint(s.Position, s.Rotation, new Vector2(1.6f, 1.4f)));
                // chairs and legs reach past the footprints
                for (var bi = 0; bi < blockers.Count; bi++)
                {
                    var br = blockers[bi];
                    blockers[bi] = new Rect(br.xMin - 0.25f, br.yMin - 0.25f, br.width + 0.5f, br.height + 0.5f);
                }
                // stairs and raised decks: a camera above them is out of reach (or in someone's face)
                foreach (var blockRoom in plan.Rooms)
                {
                    foreach (var blockRamp in blockRoom.Ramps) blockers.Add(MapGenerator.RampRect(blockRamp));
                    foreach (var blockDeck in blockRoom.Decks) blockers.Add(blockDeck.Rect);
                }
                var order = 0;
                foreach (var room in rooms)
                {
                    if (order >= plan.Def.Cameras) break;
                    if (!CameraSpot(plan, room, random, blockers, out var p, out var rot, out var defaultYaw)) continue;
                    order++;
                    if (room.Height < LowRoom) p.y -= CctvDropLow;
                    build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Cctv, Prefab = library.CctvPrefab, Position = p, Rotation = rot, Room = room.Index, Order = order, DefaultYaw = defaultYaw, Id = "cctv" });
                }
            }

            // swing doors
            foreach (var d in plan.Doors)
            {
                if (!d.Swing || d.Inner || d.B < 0) continue;
                var prefab = d.Double ? library.SwingDoorDouble : library.SwingDoorSingle;
                if (prefab == null) continue;
                build.Spawns.Add(new NetSpawn { Kind = SpawnKind.SwingDoor, Prefab = prefab, Position = d.Mid, Rotation = Quaternion.Euler(0f, d.AlongZ ? 90f : 0f, 0f), Room = d.A, Id = d.Double ? "door2" : "door1" });
            }
            _ = theme;
        }

        private static bool OnStrip(PlanRoom room, Vector2 p)
        {
            foreach (var s in room.Solids) if (s.Contains(p)) return false;
            return true;
        }

        // A wall spot for a camera: on the wall face, looking into the room, at least 2.5 m from any doorway.
        private static bool CameraSpot(MapPlan plan, PlanRoom room, System.Random random, List<Rect> blockers, out Vector3 position, out Quaternion rotation, out float defaultYaw)
        {
            position = default;
            rotation = Quaternion.identity;
            defaultYaw = 35f;
            var r = room.Rect;
            var sides = new List<int> { 0, 1, 2, 3 };
            MapGenerator.Shuffle(sides, random);
            foreach (var side in sides)
            {
                Vector3 a, b, inward;
                switch (side)
                {
                    case 0: a = new Vector3(r.xMin, 0f, r.yMin); b = new Vector3(r.xMin, 0f, r.yMax); inward = Vector3.right; break;
                    case 1: a = new Vector3(r.xMax, 0f, r.yMin); b = new Vector3(r.xMax, 0f, r.yMax); inward = Vector3.left; break;
                    case 2: a = new Vector3(r.xMin, 0f, r.yMin); b = new Vector3(r.xMax, 0f, r.yMin); inward = Vector3.forward; break;
                    default: a = new Vector3(r.xMin, 0f, r.yMax); b = new Vector3(r.xMax, 0f, r.yMax); inward = Vector3.back; break;
                }
                var length = Vector3.Distance(a, b);
                var dir = (b - a).normalized;
                for (var attempt = 0; attempt < 12; attempt++)
                {
                    var t = Mathf.Lerp(1.5f, length - 1.5f, (float)random.NextDouble());
                    var p = a + dir * t;
                    var ok = true;
                    foreach (var id in room.DoorIds) if ((plan.Doors[id].Mid - p).sqrMagnitude < 2.5f * 2.5f) { ok = false; break; }
                    // corridors: only on the faces of the strip (not inside the filled mass)
                    if (room.Corridor)
                    {
                        var probe = p + inward * 1f;
                        if (!OnStrip(room, new Vector2(probe.x, probe.z))) ok = false;
                    }
                    // a clear 1.8 m stretch of wall, 1.5 m deep in front of it
                    var front = p + inward * 0.85f;
                    var across = new Vector3(Mathf.Abs(dir.x), 0f, Mathf.Abs(dir.z)) * 1.8f + new Vector3(Mathf.Abs(inward.x), 0f, Mathf.Abs(inward.z)) * 1.5f;
                    var clear = new Rect(front.x - across.x / 2f, front.z - across.z / 2f, across.x, across.z);
                    foreach (var blocker in blockers) if (blocker.Overlaps(clear)) { ok = false; break; }
                    if (ok && plan.InHole(new Vector2(front.x, front.z), 0.5f)) ok = false;
                    if (!ok) continue;
                    position = p + inward * (MapPlan.WallThickness / 2f);
                    rotation = Quaternion.LookRotation(inward);
                    var to = room.Center - position;
                    var baseYaw = rotation.eulerAngles.y; // local copy: out params can't be captured
                    float Score(float d) => Vector3.Dot(Quaternion.Euler(0f, baseYaw + d, 0f) * Vector3.forward, to.normalized);
                    defaultYaw = Score(35f) >= Score(-35f) ? 35f : -35f;
                    return true;
                }
            }
            return false;
        }

        // ---------------- items ----------------

        private static void Items(MapLibrary library, MapPlan plan, MapBuild build, Dictionary<int, List<FurniturePiece>> placed)
        {
            var perMap = new Dictionary<string, int>();
            var leftovers = new List<(PlanRoom room, ItemSpawnZone zone)>();
            var crankDone = library.CrankPrefab == null;
            // the crank first: on a shelf in the deepest storeroom / workshop / utility room
            if (!crankDone)
            {
                var rooms = new List<PlanRoom>(plan.Rooms);
                rooms.Sort((a, b) => (b.Depth == int.MaxValue ? -1 : b.Depth).CompareTo(a.Depth == int.MaxValue ? -1 : a.Depth));
                var random = new System.Random(MapGenerator.Hash(plan.Seed, 0, 51, 0));
                for (var pass = 0; pass < 2 && !crankDone; pass++)
                    foreach (var room in rooms)
                    {
                        if (crankDone) break;
                        if (pass == 0 && (room.Area & (MapArea.Storage | MapArea.Utility | MapArea.Workshop)) == 0) continue;
                        foreach (var piece in placed[room.Index])
                        {
                            if (StandsFor.ContainsKey(piece.Id)) continue; // may be swapped for an appliance below
                            foreach (var zone in piece.Zones)
                            {
                                if (zone.Kind == ZoneKind.Inside && !piece.Openable) continue;
                                if (!zone.TryPlace(new Vector2(0.45f, 0.3f), 0.15f, random, out var p, out var rot)) continue;
                                build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Crank, Prefab = library.CrankPrefab, Position = p, Rotation = rot, Room = room.Index, Id = "crank" });
                                crankDone = true;
                                break;
                            }
                            if (crankDone) break;
                        }
                    }
            }

            // the wall under each camera stays clear (players walk up to it to charge the camera)
            var surfaces = lastSurfaces ?? new Dictionary<int, Surface>();
            foreach (var s in build.Spawns)
            {
                if (s.Kind != SpawnKind.Cctv || !surfaces.TryGetValue(s.Room, out var cs)) continue;
                var c = s.Position + s.Rotation * Vector3.forward * 1f;
                cs.Mark(Footprint(c, s.Rotation, new Vector2(2.2f, 2f)), 2);
            }

            // How many appliances a room gets (2026-11-29: half of what it was): the recipe's ItemsMin..ItemsMax
            // (1-2 in a normal room), half again in a merged double room, at most one in a side room, now and then
            // one more on the hardest levels. Corridors get none (nothing stands in them).
            var cap = new Dictionary<int, int>();
            var count = new Dictionary<int, int>();
            var exceptions = new Dictionary<int, List<string>>();
            foreach (var room in plan.Rooms)
            {
                var random = new System.Random(MapGenerator.Hash(plan.Seed, room.Index, 61, plan.Level));
                count[room.Index] = 0;
                var recipe = room.Recipe;
                if (room.Corridor || recipe == null) { cap[room.Index] = 0; continue; }
                // big appliances in place of the furniture they stand for (a real fridge in the kitchen run)
                var swaps = Swaps(library, plan, build, room, placed[room.Index], random, perMap);
                // a room that kept its fridge (washer, stove) gets no second one standing on the floor
                var except = new List<string>();
                foreach (var piece in placed[room.Index])
                    if (piece != null && StandsFor.TryGetValue(piece.Id, out var twins)) except.AddRange(twins);
                var zones = new List<ItemSpawnZone>();
                foreach (var piece in placed[room.Index])
                    foreach (var zone in piece.Zones)
                        if (zone.Kind != ZoneKind.Inside || piece.Openable) zones.Add(zone);
                surfaces.TryGetValue(room.Index, out var surface);
                zones.AddRange(FloorZones(build, room, surface, random));
                MapGenerator.Shuffle(zones, random);
                // (8 m cells: 0-1 in a small room; a big room by the square root of its cells, 2-3 in a merged
                // pair, 3-6 in a 3x3 hall, so the map total stays about what it was with fewer, bigger rooms)
                var budget = random.Next(recipe.ItemsMin, recipe.ItemsMax + 1);
                var scale = Mathf.Sqrt(Mathf.Max(1, room.CellCount));
                if (room.CellCount > 1 && !room.IsSide) budget = Mathf.RoundToInt(Mathf.Max(1, budget) * scale * 0.8f);
                else if (budget > 0 && random.NextDouble() < 0.45) budget = 0; // twice the rooms of the 12 m grid
                if (room.IsSide) budget = Mathf.Min(budget, 1);
                cap[room.Index] = Mathf.Max(budget, room.IsSide ? 1 : Mathf.CeilToInt(2f * scale));
                budget -= swaps;
                count[room.Index] = swaps;
                // stored things: a cupboard now and then has an appliance behind its doors (a kettle in the
                // kitchen cabinet, a shaver in the bathroom cabinet, a phone or a console behind bookcase doors),
                // taken from the room's own budget first; a room with none left still gets one now and then
                // (small rooms put fewer things out in the open to make up for it)
                foreach (var piece in placed[room.Index])
                {
                    if (piece == null || !piece.Openable || random.NextDouble() >= 0.7) continue;
                    ItemSpawnZone inside = null;
                    var seen = 0;
                    foreach (var z in piece.Zones)
                        if (z.Kind == ZoneKind.Inside && random.Next(++seen) == 0) inside = z;
                    if (inside == null || (budget <= 0 && random.NextDouble() >= 0.25)) continue;
                    if (!PutItem(library, plan, build, room, inside, random, perMap, null, false, except)) continue;
                    budget--;
                    count[room.Index]++;
                    zones.Remove(inside);
                }
                foreach (var zone in zones)
                {
                    if (budget <= 0) { leftovers.Add((room, zone)); continue; }
                    if (PutItem(library, plan, build, room, zone, random, perMap, null, false, except)) { budget--; count[room.Index]++; }
                    else leftovers.Add((room, zone));
                }
                exceptions[room.Index] = except;
            }
            // a map that came out poor gets topped up until the transmitter can be filled with some slack, never
            // past a room's cap (one over it only when the map is still short after a first pass)
            var floor = Mathf.CeilToInt(plan.Def.MinRequired / Mathf.Max(0.3f, plan.Def.RequiredShare));
            var top = new System.Random(MapGenerator.Hash(plan.Seed, 0, 71, 0));
            MapGenerator.Shuffle(leftovers, top);
            for (var pass = 0; pass < 2 && build.TotalWatts < floor; pass++)
                foreach (var (room, zone) in leftovers)
                {
                    if (build.TotalWatts >= floor) break;
                    if (cap[room.Index] == 0 || count[room.Index] >= cap[room.Index] + pass) continue;
                    exceptions.TryGetValue(room.Index, out var except);
                    if (PutItem(library, plan, build, room, zone, top, perMap, null, true, except)) count[room.Index]++;
                }
        }

        // Free floor spots along a room's walls where a floor-standing appliance (a heater, a vending machine)
        // may stand: room for the biggest of them, its front kept clear like furniture, never in a doorway
        // approach, over a hole, on a ramp or under a camera (all marked on the room's surface).
        private static readonly Vector2 FloorSpotSize = new(1.4f, 1f);
        private static FurniturePiece floorSpotPiece;
        private static FurniturePiece FloorSpotPiece => floorSpotPiece != null ? floorSpotPiece : floorSpotPiece = Stand("FloorSpot", FloorSpotSize, 2.2f, 0.9f);

        private static List<ItemSpawnZone> FloorZones(MapBuild build, PlanRoom room, Surface s, System.Random random)
        {
            var zones = new List<ItemSpawnZone>();
            if (s == null) return zones;
            var want = room.IsSide ? 1 : Mathf.Max(1, room.CellCount) * 2;
            for (var i = 0; i < want; i++)
            {
                if (!TryPlace(s, FloorSpotPiece, random, out var p, out var rot)) break;
                zones.Add(MakeZone(build, "FloorSpot", p, rot, new Vector3(FloorSpotSize.x, 2.2f, FloorSpotSize.y)));
            }
            return zones;
        }

        private static ItemSpawnZone MakeZone(MapBuild build, string name, Vector3 position, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(build.Root, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var zone = go.AddComponent<ItemSpawnZone>();
            zone.Kind = ZoneKind.Floor;
            zone.Size = size;
            zone.Capacity = 1;
            zone.AgainstWall = true;
            return zone;
        }

        // Furniture a big appliance can stand in for: half the time (when one fits the room, country and level)
        // the piece goes and the appliance takes its spot, facing the same way.
        private static readonly Dictionary<string, string[]> StandsFor = new()
        {
            ["fridge"] = new[] { "fridge2door" },
            ["washer"] = new[] { "washer" },
            ["dryer"] = new[] { "dryer" },
            ["stove"] = new[] { "ovenrange" },
            ["electric_stove"] = new[] { "ovenrange" },
        };

        private static int Swaps(MapLibrary library, MapPlan plan, MapBuild build, PlanRoom room, List<FurniturePiece> pieces, System.Random random, Dictionary<string, int> perMap)
        {
            var swaps = 0;
            for (var i = pieces.Count - 1; i >= 0; i--)
            {
                var piece = pieces[i];
                if (piece == null || !StandsFor.TryGetValue(piece.Id, out var ids) || random.NextDouble() < 0.5) continue;
                var t = piece.transform;
                var zone = MakeZone(build, "Swap_" + piece.Id, t.position, t.rotation, new Vector3(piece.Footprint.x, 2.2f, piece.Footprint.y));
                if (!PutItem(library, plan, build, room, zone, random, perMap, ids))
                {
                    Object.DestroyImmediate(zone.gameObject);
                    continue;
                }
                pieces.RemoveAt(i);
                Object.DestroyImmediate(piece.gameObject); // now: the NavMesh is baked right after the build
                swaps++;
            }
            return swaps;
        }

        private static bool PutItem(MapLibrary library, MapPlan plan, MapBuild build, PlanRoom room, ItemSpawnZone zone, System.Random random, Dictionary<string, int> perMap, string[] only = null, bool hungry = false, List<string> except = null)
        {
            var allowed = zone.AllowedIn(room.Area);
            var options = new List<ItemEntry>();
            var weights = new List<float>();
            foreach (var item in library.Items)
            {
                if (item?.Prefab == null || !item.In(plan.Country) || item.MinLevel > plan.Level) continue;
                if (only != null && System.Array.IndexOf(only, item.Id) < 0) continue;
                if (except != null && except.Contains(item.Id)) continue;
                if ((item.Areas & allowed) == 0) continue;
                if (!item.UsesZone(zone.Kind) || !zone.Fits(item.Footprint, item.Height)) continue;
                perMap.TryGetValue(item.Id, out var n);
                if (n >= item.MaxPerMap) continue;
                options.Add(item);
                // the same thing over and over gets rarer; a top-up (hungry) goes for the power-hungry ones
                weights.Add(item.Weight / (1f + n * 0.35f) * (hungry ? item.Watts + 50f : 1f));
            }
            if (options.Count == 0) return false;
            var pick = options[MapGenerator.Pick(weights, random)];
            if (!zone.TryPlace(pick.Footprint, pick.Height, random, out var p, out var rot)) return false;
            build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Item, Prefab = pick.Prefab, Position = p, Rotation = rot, Room = room.Index, Watts = pick.Watts, Id = pick.Id });
            build.TotalWatts += pick.Watts;
            perMap[pick.Id] = perMap.TryGetValue(pick.Id, out var c) ? c + 1 : 1;
            return true;
        }

        // ---------------- creatures ----------------

        private static void Creatures(MapLibrary library, MapPlan plan, MapBuild build, Dictionary<int, List<FurniturePiece>> placed)
        {
            var random = new System.Random(MapGenerator.Hash(plan.Seed, 0, 81, plan.Level));
            var walkers = new List<CreatureEntry>();
            var disguised = new List<CreatureEntry>();
            foreach (var c in library.Creatures)
            {
                if (c?.Prefab == null || c.MinLevel > plan.Level) continue;
                (c.Disguised ? disguised : walkers).Add(c);
            }
            // walkers start in the rooms farthest from the ship and patrol a random walk through the doorways
            var starts = new List<PlanRoom>();
            foreach (var r in plan.Rooms) if (!r.IsSide && r.Depth >= 2 && r.Depth != int.MaxValue) starts.Add(r);
            if (starts.Count == 0) foreach (var r in plan.Rooms) if (!r.Entrance && !r.IsSide) starts.Add(r);
            MapGenerator.Shuffle(starts, random);
            starts.Sort((a, b) => b.Depth.CompareTo(a.Depth));
            for (var i = 0; i < plan.Def.Creatures && walkers.Count > 0 && starts.Count > 0; i++)
            {
                var weights = new List<float>();
                foreach (var w in walkers) weights.Add(w.Weight);
                var entry = walkers[MapGenerator.Pick(weights, random)];
                var start = starts[i % starts.Count];
                var route = new List<int> { start.Index };
                var at = start;
                for (var step = 0; step < 6; step++)
                {
                    var next = new List<int>();
                    foreach (var id in at.DoorIds)
                    {
                        var d = plan.Doors[id];
                        var other = d.A == at.Index ? d.B : d.A;
                        if (other < 0 || plan.Rooms[other].Entrance) continue;
                        next.Add(other);
                    }
                    if (next.Count == 0) break;
                    at = plan.Rooms[next[random.Next(next.Count)]];
                    route.Add(at.Index);
                }
                build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Creature, Prefab = entry.Prefab, Position = Anchor(plan, start), Room = start.Index, Route = route, Id = entry.Id });
            }
            // disguised ones wait on furniture like one more appliance
            for (var i = 0; i < plan.Def.DisguisedCreatures && disguised.Count > 0; i++)
            {
                var entry = disguised[random.Next(disguised.Count)];
                var done = false;
                foreach (var room in starts)
                {
                    if (done) break;
                    if ((room.Area & entry.Areas) == 0) continue;
                    foreach (var piece in placed[room.Index])
                    {
                        foreach (var zone in piece.Zones)
                        {
                            if (zone.Kind != ZoneKind.Top) continue;
                            if (!zone.TryPlace(entry.Footprint, entry.Height, random, out var p, out var rot)) continue;
                            build.Spawns.Add(new NetSpawn { Kind = SpawnKind.DisguisedCreature, Prefab = entry.Prefab, Position = p, Rotation = rot, Room = room.Index, Id = entry.Id, Route = new List<int> { room.Index } });
                            done = true;
                            break;
                        }
                        if (done) break;
                    }
                }
            }
        }

        // A walkable point in a room: its centre, or just inside its first doorway when the centre is a hole.
        public static Vector3 Anchor(MapPlan plan, PlanRoom room)
        {
            var c = room.Center;
            var p = new Vector2(c.x, c.z);
            var blocked = plan.InHole(p, 0.8f);
            foreach (var s in room.Solids) if (s.Contains(p)) blocked = true;
            if (!blocked) return c;
            foreach (var id in room.DoorIds)
            {
                var d = plan.Doors[id];
                return d.Mid + d.Into(room) * 2f;
            }
            return c;
        }
    }
}
