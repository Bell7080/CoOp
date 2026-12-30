using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Map
{
    // The parts of MapBuilder that only drawn maps use (MapPlan.Drawn, DrawnMap): floors on several levels, walls of any
    // length, and furniture put where the drawing says.
    public static partial class MapBuilder
    {
        private const float Slab = 0.5f;                       // how thick a floor is
        private const float PaperSpan = 5f;                    // how far a wall or floor pattern of the kit runs before it repeats

        private static readonly Dictionary<int, List<ItemSpawnZone>> drawnSpots = new();
        public static List<string> DrawnProblems;              // checks: set a list, and whatever did not fit is written down

        // ---------------- floors, walls, ceilings ----------------

        private static void Shell(MapLibrary library, MapPlan plan, MapBuild build)
        {
            drawnSpots.Clear();
            var concrete = plan.Theme.Look(MapArea.Storage)?.Floor;   // the slopes, so that one sees where the floor climbs
            foreach (var room in plan.Rooms)
            {
                var floor = FloorOf(plan, room);
                if (concrete == null) concrete = floor;
                var parent = RoomRoot(build, room);
                var r = room.Rect;
                if (room.Slope is { } slope) Sloped(parent, "Floor", slope, concrete);
                else foreach (var f in Cut(r, room.Holes))
                    Box(parent, "Floor", new Vector3(f.center.x, room.Floor - Slab / 2f, f.center.y), new Vector3(f.width, Slab, f.height), floor);
                var top = room.Floor + room.Height;
                var c = Box(build.Ceilings, "Ceiling", new Vector3(r.center.x, top + 0.15f, r.center.y), new Vector3(r.width, 0.3f, r.height), plan.Theme.Ceiling);
                c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (room.Sky && NightSky != null) c.GetComponent<Renderer>().sharedMaterial = NightSky;
                var red = Point(build.Root, new Vector3(r.center.x, top - 0.5f, r.center.y), new Color(1f, 0.1f, 0.06f), 0.6f, 12f + room.CellCount * 2f);
                red.enabled = false;
                build.Emergency.Add(red);
                foreach (var ramp in room.Ramps)
                {
                    Wedge(parent, ramp, concrete);
                    Handrail(parent, room, ramp, library.Railing);
                }
                foreach (var core in room.Cores)
                    Box(parent, "Wall", new Vector3(core.center.x, room.Floor + room.Height / 2f, core.center.y), new Vector3(core.width, room.Height, core.height), Mathf.Min(core.width, core.height) < 0.5f ? WallOf(plan, room) : plan.Theme.WallOuter);
            }
            foreach (var s in plan.Segments) WallOf(library, plan, build, s);
            foreach (var room in plan.Rooms) if (room.Sky) OpenAir(room, RoomRoot(build, room));
            foreach (var room in plan.Rooms) Papered(room, RoomRoot(build, room));
        }

        // A rooftop (2026-12-30): over a parapet the room's own walls wear the sky, a skin 5 mm off the wall. The wall behind
        // it stays what stops you; the skin itself has no collider.
        private const float Parapet = 2.7f, OpenParapet = 2.2f;
        private static Material nightSky;
        private static Material NightSky
        {
            get
            {
                if (nightSky != null) return nightSky;
                var shader = Resources.Load<Shader>("NightSky");
                return shader == null ? null : nightSky = new Material(shader) { name = "NightSky", hideFlags = HideFlags.DontSave };
            }
        }

        private static void OpenAir(PlanRoom room, Transform root)
        {
            if (NightSky == null) return;
            var walls = new List<Bounds>();
            foreach (Transform t in root)
            {
                if (t.name != "Wall" || !t.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                var mesh = filter.sharedMesh.bounds;                    // (a broken wall is a mesh of its own, maybe turned about)
                var b = new Bounds(t.localPosition + t.localRotation * Vector3.Scale(mesh.center, t.localScale), Vector3.zero);
                for (var i = 0; i < 8; i++)
                {
                    var corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    b.Encapsulate(t.localPosition + t.localRotation * Vector3.Scale(corner, t.localScale));
                }
                walls.Add(b);
            }
            bool SameSide(Bounds a, Bounds b) => a.size.x > a.size.z ? b.size.x > b.size.z && Mathf.Abs(a.center.z - b.center.z) < 0.2f : b.size.z >= b.size.x && Mathf.Abs(a.center.x - b.center.x) < 0.2f;
            foreach (var wall in walls)
            {
                // a side with a way out needs its lintel; the open sides are lower
                var door = walls.Exists(o => o.min.y > room.Floor + 1f && SameSide(wall, o));
                float top = wall.max.y, foot = Mathf.Max(wall.min.y, room.Floor + (door ? Parapet : OpenParapet));
                if (top - foot < 0.05f) continue;
                var skin = Box(root, "Sky", new Vector3(wall.center.x, (foot + top) / 2f, wall.center.z), new Vector3(wall.size.x + 0.01f, top - foot, wall.size.z + 0.01f), NightSky, false);
                skin.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // The kit's patterned looks (shoji, striped paper, lacquer, panels, tatami, tiles) are drawn to be laid once over a cell of
        // the old maps. Here walls and floors have any length, and on a short piece beside a doorway the whole pattern was squeezed
        // into half a metre and shimmered (2026-12-29). So: one pattern every 5 m along, and on a wall once from floor to ceiling.
        // (What MapSurfaces covers with a surface in metres gets its own UVs after this.)
        private static readonly Dictionary<(Vector3Int, Vector2Int), Mesh> papered = new();

        private static void Papered(PlanRoom room, Transform root)
        {
            foreach (Transform t in root)
            {
                if (t.name is not ("Wall" or "Floor") || !t.TryGetComponent<MeshFilter>(out var filter)) continue;
                var wall = t.name == "Wall";
                var foot = t.position.y;
                if (filter.sharedMesh == cube)
                {
                    var size = t.localScale;
                    foot -= size.y / 2f;
                    var bottom = (foot - room.Floor) / room.Height;
                    var key = (Vector3Int.RoundToInt(size * 100f), wall ? new Vector2Int(Mathf.RoundToInt(bottom * 1000f), Mathf.RoundToInt(room.Height * 100f)) : Vector2Int.zero);
                    if (!papered.TryGetValue(key, out var mesh) || mesh == null)
                    {
                        mesh = Object.Instantiate(cube);
                        mesh.name = "SurfaceBox_Paper";
                        Vector3[] vertices = mesh.vertices, normals = mesh.normals;
                        var uv = new Vector2[vertices.Length];
                        for (var i = 0; i < uv.Length; i++)
                        {
                            Vector3 v = Vector3.Scale(vertices[i] + Vector3.one * 0.5f, size), n = normals[i];
                            if (Mathf.Abs(n.y) > 0.5f) uv[i] = new Vector2(v.x, v.z) / PaperSpan;
                            else uv[i] = new Vector2((Mathf.Abs(n.x) > 0.5f ? v.z * -Mathf.Sign(n.x) : v.x * -Mathf.Sign(n.z)) / PaperSpan, wall ? bottom + v.y / room.Height : v.y / PaperSpan);
                        }
                        mesh.uv = uv;
                        mesh.RecalculateTangents();
                        papered[key] = mesh;
                    }
                    filter.sharedMesh = mesh;
                }
                else if (wall && filter.sharedMesh != null && filter.sharedMesh.name.StartsWith(BrokenWall.MeshPrefix, System.StringComparison.Ordinal))
                {
                    var mesh = filter.sharedMesh;   // (its own mesh, freed with it)
                    var metres = new List<Vector2>();
                    mesh.GetUVs(1, metres);
                    var vertices = mesh.vertices;
                    for (var i = 0; i < metres.Count; i++) metres[i] = new Vector2(metres[i].x / PaperSpan, (t.TransformPoint(vertices[i]).y - room.Floor) / room.Height);
                    mesh.SetUVs(0, metres);
                }
            }
        }

        // A stretch of wall: two halves, each in the material of the room it faces, from the lower floor to the higher ceiling.
        private static void WallOf(MapLibrary library, MapPlan plan, MapBuild build, PlanSegment s)
        {
            PlanRoom a = s.A >= 0 ? plan.Rooms[s.A] : null, b = s.B >= 0 ? plan.Rooms[s.B] : null;
            var foot = s.From.y;
            var top = Mathf.Max(a != null ? a.Floor + a.Height : float.MinValue, b != null ? b.Floor + b.Height : float.MinValue);
            var dir = s.Along;
            var normal = Vector3.Cross(Vector3.up, dir);
            PlanDoor door = null;
            foreach (var d in plan.Doors)
            {
                if (d.B < 0) continue;
                var v = d.Mid - s.From;
                v.y = 0f;
                var t = Vector3.Dot(v, dir);
                if (t > 0f && t < s.Length && (v - dir * t).sqrMagnitude < 0.01f) { door = d; break; }
            }
            var at = door != null ? Vector3.Dot(door.Mid - s.From, dir) : 0f;
            var w = door != null ? door.Width / 2f : 0f;
            var sill = door?.Mid.y ?? foot;                    // the floor in the doorway
            var lintel = sill + MapPlan.DoorHeight;
            if (door != null && door.Open) lintel = Mathf.Min(a.Floor + a.Height, b.Floor + b.Height);
            if (door != null && door.Broken) door = null;      // no frame: the wall itself is broken open there
            var upper = s.Overlook ? Mathf.Max(a.Floor, b.Floor) : 0f;
            var hurt = plan.Breaks.Find(k => (k.From - s.From).sqrMagnitude < 0.0001f && Vector3.Dot(k.Along, dir) > 0.99f);
            const float half = MapPlan.WallThickness / 2f;
            for (var side = -1; side <= 1; side += 2)
            {
                // (along +Z the side of Cross(up, along) is east, along +X it is south)
                var east = Mathf.Abs(dir.z) > 0.5f;
                var room = (side > 0) == east ? b : a;
                var material = WallOf(plan, room);
                var parent = RoomRoot(build, room);
                var offset = normal * side * (MapPlan.WallThickness / 4f);
                var cap = normal * side * (MapPlan.WallThickness / 4f - 0.004f);
                var crest = top;
                if (s.Overlook) crest = room.Floor >= upper - 0.01f ? upper - Slab : upper;   // under the railing: only up to the floor above
                Vector3 At(float t, Vector3 off) => s.From + off + dir * t;
                WallPiece(parent, At(-0.19f, cap), At(0f, cap), foot, crest, half - 0.008f, material);
                WallPiece(parent, At(s.Length, cap), At(s.Length + 0.19f, cap), foot, crest, half - 0.008f, material);
                // (a low ceiling beside a high one: the eaves over the railing)
                if (s.Overlook && a != null && b != null && Mathf.Abs(a.Floor + a.Height - b.Floor - b.Height) > 0.05f)
                    WallPiece(parent, At(-0.19f, offset), At(s.Length + 0.19f, offset), Mathf.Min(a.Floor + a.Height, b.Floor + b.Height), top, half, material);
                void Stretch(float t0, float t1)
                {
                    if (t1 - t0 < 0.02f) return;
                    if (hurt == null || (hurt.Sides & (side > 0 ? 1 : 2)) == 0 || hurt.At < t0 || hurt.At > t1) { WallPiece(parent, At(t0, offset), At(t1, offset), foot, crest, half, material); return; }
                    Masonry(plan, hurt, out var rough, out var tone);
                    BrokenWall.Build(library, parent, "Wall", At(t0, offset), At(t1, offset), crest - foot, half, side, material, hurt, hurt.At - t0, rough, tone);
                }
                if (door == null) { Stretch(0f, s.Length); continue; }
                Stretch(0f, at - w);
                Stretch(at + w, s.Length);
                WallPiece(parent, At(at - w, offset), At(at + w, offset), lintel, crest, half, material);
                // (a doorway above the lower floor: what holds it up)
                if (sill - foot > 0.02f && !door.Open) WallPiece(parent, At(at - w, offset), At(at + w, offset), foot, sill - Slab, half, material);
            }
            if (!s.Overlook) return;
            void Guard(float t0, float t1) => Rail(build.Root, s.From + dir * t0, s.From + dir * t1, upper, library.Railing);
            if (door == null) Guard(0f, s.Length);
            else
            {
                Guard(0.2f, at - w);
                Guard(at + w, s.Length);
            }
        }

        private static Quaternion Uphill(PlanRamp r, out float along)
        {
            along = Mathf.Sqrt(r.Length * r.Length + r.Rise * r.Rise);
            return Quaternion.LookRotation(new Vector3(r.Direction.x * r.Length, r.Rise, r.Direction.z * r.Length).normalized, Vector3.up);
        }

        // A corridor that climbs: its floor is one sloping slab whose top runs from one floor to the other.
        private static void Sloped(Transform parent, string name, PlanRamp ramp, Material material)
        {
            var rot = Uphill(ramp, out var along);
            var middle = ramp.Bottom + ramp.Direction * (ramp.Length / 2f) + Vector3.up * (ramp.Rise / 2f);
            Box(parent, name, middle - rot * Vector3.up * (Slab / 2f), new Vector3(ramp.Width, Slab, along), material, true, rot);
        }

        // A ramp out in the open: solid down to the floor. Its own mesh, and the collider is that mesh.
        private static void Wedge(Transform parent, PlanRamp ramp, Material material)
        {
            var rot = Uphill(ramp, out var along);
            var side = Vector3.Cross(Vector3.up, ramp.Direction) * (ramp.Width / 2f);
            Vector3 a = ramp.Bottom - side, b = ramp.Bottom + side;
            Vector3 far = ramp.Direction * ramp.Length, up = Vector3.up * ramp.Rise;
            var mesh = new MeshLists();
            void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 normal, float width, float height)
            {
                Vector2 u0 = Vector2.zero, u1 = new(width, 0f), u2 = new(width, height), u3 = new(0f, height);
                mesh.Triangle(p, q, r, normal, u0, u1, u2, u0, u1, u2);
                mesh.Triangle(p, r, s, normal, u0, u2, u3, u0, u2, u3);
            }
            Quad(a, b, b + far + up, a + far + up, rot * Vector3.up, ramp.Width, along);
            Quad(a + far, b + far, b + far + up, a + far + up, ramp.Direction, ramp.Width, ramp.Rise);
            Quad(a, b, b + far, a + far, Vector3.down, ramp.Width, ramp.Length);
            Vector2 m0 = Vector2.zero, m1 = new(ramp.Length, 0f), m2 = new(ramp.Length, ramp.Rise);
            mesh.Triangle(a, a + far, a + far + up, -side, m0, m1, m2, m0, m1, m2);
            mesh.Triangle(b, b + far, b + far + up, side, m0, m1, m2, m0, m1, m2);
            BrokenWall.Piece(parent, "Floor", BrokenWall.MeshPrefix + "Ramp", mesh, material);
        }

        // The railing along the open side of a ramp, from its foot up (nobody steps onto it from the side): same bars as Rail, on the slope.
        private static void Handrail(Transform parent, PlanRoom room, PlanRamp ramp, Material material)
        {
            const float first = 0.35f;
            var side = Vector3.Cross(Vector3.up, ramp.Direction);
            var middle = ramp.Bottom + ramp.Direction * (ramp.Length / 2f);
            if (Vector3.Dot(room.Center - middle, side) < 0f) side = -side;
            var rot = Uphill(ramp, out var along);
            var share = (ramp.Length - first) / ramp.Length;
            Vector3 On(float t) => ramp.Bottom + side * (ramp.Width / 2f - 0.05f) + ramp.Direction * t + Vector3.up * (ramp.Rise * t / ramp.Length);
            var half = On((first + ramp.Length) / 2f);
            Box(parent, "RailTop", half + Vector3.up, new Vector3(0.06f, 0.06f, along * share), material, true, rot);
            Box(parent, "RailMid", half + Vector3.up * 0.55f, new Vector3(0.05f, 0.05f, along * share), material, true, rot);
            for (var t = first; t < ramp.Length - 0.2f; t += 1.3f)
                Box(parent, "RailPost", On(t) + Vector3.up * 0.5f, new Vector3(0.06f, 1f, 0.06f), material);
        }

        // Is that side of the room (0 west, 1 east, 2 south, 3 north) a railing over a lower room?
        private static bool Overlooks(MapPlan plan, PlanRoom room, int side)
        {
            foreach (var s in plan.Segments)
            {
                if (!s.Overlook || (s.A != room.Index && s.B != room.Index)) continue;
                var line = Mathf.Abs(s.Along.z) > 0.5f ? s.From.x : s.From.z;
                var edge = side switch { 0 => room.Rect.xMin, 1 => room.Rect.xMax, 2 => room.Rect.yMin, _ => room.Rect.yMax };
                if ((Mathf.Abs(s.Along.z) > 0.5f) == side < 2 && Mathf.Abs(line - edge) < 0.05f) return true;
            }
            return false;
        }

        // ---------------- lamps ----------------

        private static void DrawnLamps(MapLibrary library, MapPlan plan, MapBuild build)
        {
            if (library.LampPrefab == null || plan.Special == SpecialStage.NoLamps) return;
            foreach (var room in plan.Rooms)
                foreach (var lamp in room.Lamps)
                {
                    var drop = room.Height < LowRoom || room.Slope != null ? LampDropLow : LampDrop;
                    build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Lamp, Prefab = library.LampPrefab, Position = new Vector3(lamp.At.x, room.Floor + room.Height - drop, lamp.At.y), Room = room.Index, Id = "lamp", StartsOff = !lamp.On });
                }
        }

        // ---------------- furniture ----------------

        // The furniture of a drawn room, one line for each piece:
        //   "fridge n 9.6"               against the north (s, e, w) wall, its middle at 9.6 along it, facing the room
        //   "@sofa 17 22.8 0"            out in the room at (x, z), turned (degrees; 0 = its front to the north)
        //   "wardrobe ..", "supply .."   the hiding place and the supply station
        //   "spot ..", "spots .."        a place on the floor for a big (small) appliance
        // Places are on the drawing (DrawnMap). What stands in one of the ways that a seed may open is left out.
        private static void Arrange(MapLibrary library, MapPlan plan, MapBuild build, PlanRoom room, Surface surface, System.Random random, List<FurniturePiece> list, List<Rect> tall, ref int wardrobes, ref bool supplyPlaced)
        {
            const float gap = 0.03f;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var ways = new List<Rect>();
            var holes = new List<Rect>();
            foreach (var id in room.DoorIds)
            {
                var d = plan.Doors[id];
                if (d.Open) continue;
                var across = d.AlongZ ? Vector3.forward : Vector3.right;
                Vector3 p = d.Mid - across * (d.Width / 2f + 0.1f), q = d.Mid + across * (d.Width / 2f + 0.1f) + d.Into(room) * 1.2f;
                (d.Broken ? holes : ways).Add(Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.z, q.z), Mathf.Max(p.x, q.x), Mathf.Max(p.z, q.z)));
            }
            foreach (var k in plan.Breaks) if (k.Tile == WallTile.Crawl && (k.A == room.Index || k.B == room.Index)) holes.Add(k.Approach(1.2f));
            var stood = new List<Rect>();
            foreach (var core in room.Cores) { stood.Add(core); tall.Add(core); }
            foreach (var h in room.Holes) stood.Add(new Rect(h.xMin - 0.3f, h.yMin - 0.3f, h.width + 0.6f, h.height + 0.6f));
            foreach (var ramp in room.Ramps) stood.Add(MapGenerator.RampRect(ramp));
            foreach (var line in room.Layout)
            {
                var w = line.Split(' ');
                var free = w[0][0] == '@';
                var id = free ? w[0].Substring(1) : w[0];
                FurnitureEntry entry = null;
                Vector2 size;
                switch (id)
                {
                    case "wardrobe": size = WardrobePiece.Footprint; break;
                    case "supply": size = SupplyPiece.Footprint; break;
                    case "spot": size = FloorSpotSize; break;
                    case "spots": size = SmallSpotSize; break;
                    default:
                        entry = library.FindFurniture(id);
                        if (entry?.Prefab == null) { DrawnProblems?.Add($"{room.Key}: no {id}"); continue; }
                        size = entry.Prefab.Footprint;
                        break;
                }
                Vector3 at;
                Quaternion turn;
                if (free)
                {
                    at = new Vector3(MapPlan.ShipDoor.x + float.Parse(w[1], inv), room.Floor, MapPlan.ShipDoor.z - 10f + float.Parse(w[2], inv));
                    turn = Quaternion.Euler(0f, float.Parse(w[3], inv), 0f);
                }
                else
                {
                    var t = float.Parse(w[2], inv);
                    float x = MapPlan.ShipDoor.x + t, z = MapPlan.ShipDoor.z - 10f + t;
                    var r = surface.Area;
                    Vector3 inward;
                    (at, inward) = w[1] switch
                    {
                        "w" => (new Vector3(r.xMin, room.Floor, z), Vector3.right),
                        "e" => (new Vector3(r.xMax, room.Floor, z), Vector3.left),
                        "s" => (new Vector3(x, room.Floor, r.yMin), Vector3.forward),
                        _ => (new Vector3(x, room.Floor, r.yMax), Vector3.back),
                    };
                    at += inward * (size.y / 2f + gap);
                    turn = Quaternion.LookRotation(inward);
                }
                var foot = Footprint(at, turn, size);
                string why = null;
                if (!surface.Inside(foot)) why = "sticks out of the room";
                foreach (var o in stood) if (o.Overlaps(new Rect(foot.xMin + 0.01f, foot.yMin + 0.01f, foot.width - 0.02f, foot.height - 0.02f))) why = $"runs into {o}";
                foreach (var o in ways) if (o.Overlaps(foot)) why = $"stands in the way {o}";
                if (why == null && holes.Exists(o => o.Overlaps(foot))) continue;
                if (why != null) { DrawnProblems?.Add($"{room.Key}: {line} {why} (foot {foot})"); continue; }
                stood.Add(foot);
                surface.Mark(foot, 2);
                switch (id)
                {
                    case "wardrobe":
                        if (library.WardrobePrefab == null) break;
                        build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Wardrobe, Prefab = library.WardrobePrefab, Position = at, Rotation = turn, Room = room.Index, Id = "wardrobe" });
                        tall.Add(foot);
                        wardrobes--;
                        break;
                    case "supply":
                        if (library.SupplyStationPrefab == null) break;
                        build.Spawns.Add(new NetSpawn { Kind = SpawnKind.Supply, Prefab = library.SupplyStationPrefab, Position = at, Rotation = turn, Room = room.Index, Id = "supply" });
                        supplyPlaced = true;
                        break;
                    case "spot":
                    case "spots":
                        // (behind a power gate the drawn spots are the vault's: something big stands on one, see Vaults)
                        var kept = room.Powered ? vaultSpots : drawnSpots;
                        if (!kept.TryGetValue(room.Index, out var zones)) kept[room.Index] = zones = new List<ItemSpawnZone>();
                        zones.Add(MakeZone(build, "FloorSpot", at, turn, new Vector3(size.x, 2.2f, size.y)));
                        break;
                    default:
                        var go = Object.Instantiate(entry.Prefab.gameObject, at, turn, build.Root);
                        go.name = entry.Prefab.Id;
                        list.Add(go.GetComponent<FurniturePiece>());
                        if (entry.Prefab.Height > 1.9f) tall.Add(foot);
                        if (id == "steam_pipe") build.Vents.Add(SteamVent.Fit(go, plan.Seed + build.Vents.Count * 7 + room.Index));
                        break;
                }
            }
            _ = random;
        }

        // Places left over, the deepest rooms' first (their order within a room stays as it is).
        private static void Deepest(List<(PlanRoom room, ItemSpawnZone zone)> places)
        {
            var sorted = new List<(PlanRoom room, ItemSpawnZone zone)>(places.Count);
            var deepest = 0;
            foreach (var p in places) if (p.room.Depth != int.MaxValue) deepest = Mathf.Max(deepest, p.room.Depth);
            for (var depth = deepest; depth >= 0; depth--)
                foreach (var p in places) if (p.room.Depth == depth) sorted.Add(p);
            places.Clear();
            places.AddRange(sorted);
        }
    }
}
