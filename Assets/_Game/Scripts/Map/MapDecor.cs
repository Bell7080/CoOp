using System;
using System.Collections.Generic;
using CoOpHorror.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CoOpHorror.Map
{
    public enum DecorKind : byte
    {
        Wall,    // on a wall; pivot: the middle of its back, front +Z
        Floor,   // small things lying along the walls; pivot: the middle of its underside
        Run,     // pipes and ducts under the ceiling, repeated along a whole wall; pivot: the middle of its top back edge, length along X
        Riser,   // a pipe from the floor to the ceiling, stretched to the room's height; pivot: the bottom of its back
        Rug,     // in the middle of a room; pivot: the middle of its underside
    }

    // Something only there to be looked at. It has no collider and no network object: every peer puts the same
    // ones in the same places (seeded), and neither the NavMesh, the items nor the furniture know about them.
    [Serializable]
    public sealed class DecorEntry
    {
        public string Id;
        public GameObject Prefab;
        public DecorKind Kind;
        public MapArea Areas = MapArea.Any;
        public int Countries = 0b1111;
        public Vector3 Size;               // width, height, depth (out of the wall)
        public float YMin = 1.5f, YMax = 1.8f;   // wall pieces: height of the middle
        public float Weight = 1f;
        public int MaxPerRoom = 1;

        public bool In(MapCountry country, MapArea area) => (Countries & (1 << (int)country)) != 0 && (Areas & area) != 0;
    }

    public enum DecalPlace : byte { Wall, WallTop, WallFoot, Papered, Floor, FloorWork, Ceiling }

    [Serializable]
    public sealed class DecalEntry
    {
        public Material Material;
        public DecalPlace Place;
        public float SizeMin = 0.8f, SizeMax = 1.6f;
        public float Spin = 180f;          // degrees either way
        public float Weight = 1f;
    }

    // What the ceiling lamps of a kind of room look like in a country (the lamp itself stays the same networked one).
    [Serializable]
    public sealed class LampLook
    {
        public GameObject Prefab;          // pivot: the top (where it hangs from)
        public MapArea Areas;
        public int Countries = 0b1111;
        public float BulbDrop = 0.6f;      // the glowing bulb is this far below the pivot
        public float BulbScale = 1f;
        public float Glow;                 // how bright the shade itself shines when the lamp is full (0: metal)
    }

    // Dresses a built map (Docs/MAP_GENERATION.md): pictures, clocks, fuse boxes, vents, tools and pipes on the
    // walls, litter along them, rugs, and stains, cracks and peeling wallpaper. Runs after MapBuilder.Build on
    // every peer, with a random of its own, so the layout of a seed does not depend on it.
    public static class MapDecor
    {
        private const MapArea Home = MapArea.Living | MapArea.Bedroom | MapArea.Dining | MapArea.Kitchen | MapArea.Bath;
        private const MapArea Work = MapArea.Storage | MapArea.Utility | MapArea.Workshop;
        private const float Gap = 0.12f;

        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private static readonly Collider[] Touching = new Collider[24];

        private sealed class Context
        {
            public MapLibrary Library;
            public MapPlan Plan;
            public MapBuild Build;
            public PlanRoom Room;
            public Transform Parent;
            public System.Random Random;
            public readonly List<(Vector3 at, float radius)> Taken = new();
            public readonly Dictionary<string, int> Counts = new();

            public float R(float a, float b) => a + (float)Random.NextDouble() * (b - a);
        }

        // A spot on a wall: the point, the way out of the wall and the way along it.
        private struct WallSpot
        {
            public Vector3 Point, Normal, Along;
        }

        // Needs the map's colliders in place (Physics.SyncTransforms). Returns how many pieces were put up.
        public static int Dress(MapLibrary library, MapPlan plan, MapBuild build)
        {
            if (library == null || plan == null || build == null || build.Root == null) return 0;
            if (library.Decor.Length == 0 && library.Decals.Length == 0) return 0;
            var root = new GameObject("Decor").transform;
            root.SetParent(build.Root, false);
            foreach (var room in plan.Rooms)
            {
                var c = new Context
                {
                    Library = library, Plan = plan, Build = build, Room = room, Parent = root,
                    Random = new System.Random(MapGenerator.Hash(plan.Seed, room.Index, 77, plan.Level)),
                };
                var cells = room.IsSide ? 0.5f : Mathf.Max(1, room.CellCount);
                int Count(float perCell) => Mathf.Max(1, Mathf.RoundToInt(perCell * cells));
                var work = (room.Area & Work) != 0;
                var home = (room.Area & Home) != 0;
                if (room.Height >= MapBuilder.LowRoom && !room.IsSide)
                {
                    var chance = work || room.Corridor ? 0.95 : room.Area == MapArea.Hall ? 0.8 : 0.55;
                    if (c.Random.NextDouble() < chance) Run(c);
                    if ((work || room.Corridor) && c.Random.NextDouble() < 0.5) Run(c);
                }
                if (!home && c.Random.NextDouble() < (work ? 0.8 : 0.4)) Riser(c);
                if ((room.Area & (MapArea.Living | MapArea.Bedroom)) != 0 && !room.IsSide) Rug(c);
                for (var i = Count(room.Corridor ? 2f : work ? 4f : 3f); i > 0; i--) Wall(c);
                for (var i = Count(work ? 2f : 1f); i > 0; i--) Floor(c);
                for (var i = Count(work || room.Corridor ? 3f : 2f); i > 0; i--) WallDecal(c, home);
                for (var i = Count(work || room.Corridor ? 2f : 1f); i > 0; i--) FlatDecal(c, home, false);
                if (c.Random.NextDouble() < 0.6) FlatDecal(c, home, true);
            }
            return root.childCount;
        }

        // ---------------- pieces ----------------

        private static DecorEntry Draw(Context c, DecorKind kind)
        {
            var total = 0f;
            foreach (var e in c.Library.Decor) total += WeightOf(c, e, kind);
            if (total <= 0f) return null;
            var roll = (float)c.Random.NextDouble() * total;
            foreach (var e in c.Library.Decor)
            {
                var w = WeightOf(c, e, kind);
                if (w <= 0f) continue;
                roll -= w;
                if (roll <= 0f) return e;
            }
            return null;
        }

        private static float WeightOf(Context c, DecorEntry e, DecorKind kind)
        {
            if (e == null || e.Prefab == null || e.Kind != kind || !e.In(c.Plan.Country, c.Room.Area)) return 0f;
            return c.Counts.TryGetValue(e.Id, out var n) && n >= e.MaxPerRoom ? 0f : e.Weight;
        }

        private static GameObject Put(Context c, DecorEntry e, Vector3 position, Quaternion rotation)
        {
            var go = Object.Instantiate(e.Prefab, position, rotation, c.Parent);
            go.name = "Decor_" + e.Id;
            c.Counts[e.Id] = c.Counts.TryGetValue(e.Id, out var n) ? n + 1 : 1;
            return go;
        }

        private static void Wall(Context c)
        {
            var e = Draw(c, DecorKind.Wall);
            if (e == null) return;
            for (var tries = 0; tries < 14; tries++)
            {
                var y = Mathf.Min(c.R(e.YMin, e.YMax), c.Room.Height - e.Size.y / 2f - 0.1f);
                if (!FindWall(c, y, out var spot)) continue;
                if (!Fits(c, spot, e.Size)) continue;
                Put(c, e, spot.Point + spot.Normal * 0.005f, Quaternion.LookRotation(spot.Normal));
                c.Taken.Add((spot.Point, Mathf.Max(e.Size.x, e.Size.y) / 2f));
                return;
            }
        }

        private static void Riser(Context c)
        {
            var e = Draw(c, DecorKind.Riser);
            if (e == null) return;
            for (var tries = 0; tries < 14; tries++)
            {
                if (!FindWall(c, c.Room.Height / 2f, out var spot)) continue;
                var size = new Vector3(e.Size.x, c.Room.Height - 0.1f, e.Size.z);
                if (!Fits(c, spot, size)) continue;
                var foot = new Vector3(spot.Point.x, 0f, spot.Point.z);
                if (!OnFloor(c, foot + spot.Normal * 0.2f, 0.1f)) continue;
                var go = Put(c, e, foot, Quaternion.LookRotation(spot.Normal));
                go.transform.localScale = new Vector3(1f, c.Room.Height / Mathf.Max(0.1f, e.Size.y), 1f);
                for (var y = 0.5f; y < c.Room.Height; y += 1f) c.Taken.Add((foot + Vector3.up * y, 0.5f));
                return;
            }
        }

        // Litter and small things along the foot of a wall, out of the way.
        private static void Floor(Context c)
        {
            var e = Draw(c, DecorKind.Floor);
            if (e == null) return;
            var radius = Mathf.Max(e.Size.x, e.Size.z) / 2f;
            for (var tries = 0; tries < 14; tries++)
            {
                if (!FindWall(c, 0.4f, out var spot)) continue;
                var p = spot.Point + spot.Normal * (radius + c.R(0.04f, 0.3f));
                p.y = 0f;
                if (NearDoor(c, p, 0.8f + radius) || Crowded(c, p, radius) || !OnFloor(c, p, radius)) continue;
                if (Blocked(c, p + Vector3.up * (e.Size.y / 2f + 0.03f), new Vector3(radius, e.Size.y / 2f, radius), Quaternion.LookRotation(spot.Normal))) continue;
                Put(c, e, p + Vector3.up * 0.003f, Quaternion.LookRotation(spot.Normal) * Quaternion.Euler(0f, c.R(-35f, 35f), 0f));
                c.Taken.Add((p, radius + 0.1f));
                return;
            }
        }

        // Under the table in the middle of the room, or in the middle itself.
        private static void Rug(Context c)
        {
            var e = Draw(c, DecorKind.Rug);
            if (e == null) return;
            var at = c.Room.Center;
            var rotation = Quaternion.Euler(0f, c.Random.Next(2) * 90f, 0f);
            var best = 9f;
            foreach (var piece in c.Build.Root.GetComponentsInChildren<FurniturePiece>())
            {
                if (piece.Placement != FurniturePlacement.Center) continue;
                var d = piece.transform.position - c.Room.Center;
                if (Mathf.Abs(d.y) > 0.2f || d.magnitude >= best || c.Plan.RoomAt(piece.transform.position) != c.Room) continue;
                best = d.magnitude;
                at = piece.transform.position;
                rotation = piece.transform.rotation;
            }
            at.y = 0f;
            foreach (var k in new[] { Vector2.zero, new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                var p = at + rotation * new Vector3(k.x * e.Size.x / 2f, 0f, k.y * e.Size.z / 2f);
                if (c.Plan.InHole(new Vector2(p.x, p.z), 0.1f) || c.Plan.RoomAt(p) != c.Room) return;
            }
            Put(c, e, at + Vector3.up * 0.004f, rotation);
        }

        // One kind of pipe or duct along the whole of a wall, just under the ceiling.
        private static void Run(Context c)
        {
            var e = Draw(c, DecorKind.Run);
            if (e == null || e.Size.x < 0.2f) return;
            var y = c.Room.Height - 0.06f;
            var mid = y - e.Size.y / 2f;
            for (var tries = 0; tries < 10; tries++)
            {
                if (!FindWall(c, mid, out var spot)) continue;
                // how far the wall goes on either way
                float Reach(float sign)
                {
                    var t = 0f;
                    while (t < 26f)
                    {
                        var o = spot.Point + spot.Along * (sign * (t + 0.25f)) + spot.Normal * (e.Size.z + 0.08f);
                        if (!RayToWall(c, o, -spot.Normal, e.Size.z + 0.2f, out var hit) || Mathf.Abs(Vector3.Dot(hit.point - spot.Point, spot.Normal)) > 0.02f) break;
                        if (Blocked(c, o - spot.Normal * (e.Size.z / 2f + 0.03f), new Vector3(0.1f, e.Size.y / 2f, e.Size.z / 2f), Quaternion.LookRotation(spot.Normal))) break;
                        t += 0.25f;
                    }
                    return t;
                }
                var left = Reach(-1f);
                var right = Reach(1f);
                var length = left + right;
                if (length < 2.4f) continue;
                var start = spot.Point - spot.Along * left;
                start.y = y;
                var blocked = false;
                foreach (var s in c.Build.Spawns)
                {
                    if (s.Kind != SpawnKind.Cctv) continue;
                    var d = s.Position - start;
                    var along = Vector3.Dot(d, spot.Along);
                    if (along > -0.5f && along < length + 0.5f && Mathf.Abs(Vector3.Dot(d, spot.Normal)) < 1.2f) { blocked = true; break; }
                }
                foreach (var t in c.Taken)
                {
                    var d = t.at - start;
                    var along = Vector3.Dot(d, spot.Along);
                    if (along > -t.radius && along < length + t.radius && Mathf.Abs(Vector3.Dot(d, spot.Normal)) < 0.5f && t.at.y + t.radius > mid - e.Size.y / 2f) { blocked = true; break; }
                }
                if (blocked) continue;
                var n = Mathf.Max(1, Mathf.RoundToInt(length / e.Size.x));
                var step = length / n;
                var rotation = Quaternion.LookRotation(spot.Normal);
                for (var i = 0; i < n; i++)
                {
                    var go = Put(c, e, start + spot.Along * ((i + 0.5f) * step) + spot.Normal * 0.01f, rotation);
                    go.transform.localScale = new Vector3(step / e.Size.x, 1f, 1f);
                }
                for (var t = 0f; t <= length; t += 0.5f) c.Taken.Add((start + spot.Along * t + Vector3.down * (e.Size.y / 2f), e.Size.y / 2f + 0.15f));
                return;
            }
        }

        // ---------------- stains ----------------

        private static Mesh quad;

        private static DecalEntry DrawDecal(Context c, Func<DecalPlace, bool> fits)
        {
            var total = 0f;
            foreach (var d in c.Library.Decals) if (d != null && d.Material != null && fits(d.Place)) total += d.Weight;
            if (total <= 0f) return null;
            var roll = (float)c.Random.NextDouble() * total;
            foreach (var d in c.Library.Decals)
            {
                if (d == null || d.Material == null || !fits(d.Place)) continue;
                roll -= d.Weight;
                if (roll <= 0f) return d;
            }
            return null;
        }

        private static void PutDecal(Context c, DecalEntry d, Vector3 point, Vector3 normal, Vector3 up, float size)
        {
            if (quad == null) quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var go = new GameObject("Decal", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(c.Parent, false);
            go.transform.SetPositionAndRotation(point + normal * 0.006f, Quaternion.AngleAxis(c.R(-d.Spin, d.Spin), normal) * Quaternion.LookRotation(-normal, up));
            go.transform.localScale = new Vector3(size, size, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = quad;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = d.Material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
        }

        private static void WallDecal(Context c, bool home)
        {
            // (Japan's walls are plaster and paper screens, not wallpaper)
            var papered = home && c.Plan.Country != MapCountry.Japan && (c.Room.Area & (MapArea.Bath | MapArea.Kitchen)) == 0;
            var d = DrawDecal(c, p => p == DecalPlace.Wall || p == DecalPlace.WallTop || p == DecalPlace.WallFoot || (papered && p == DecalPlace.Papered));
            if (d == null) return;
            for (var tries = 0; tries < 12; tries++)
            {
                var size = c.R(d.SizeMin, d.SizeMax);
                var y = d.Place == DecalPlace.WallTop ? c.Room.Height - size / 2f - 0.01f : d.Place == DecalPlace.WallFoot ? size / 2f + 0.01f : c.R(size / 2f + 0.15f, Mathf.Min(2.6f, c.Room.Height - size / 2f - 0.1f));
                if (!FindWall(c, y, out var spot) || Crowded(c, spot.Point, size * 0.35f)) continue;
                if (!Covered(c, spot, size * 0.46f, size * 0.46f)) continue;
                PutDecal(c, d, spot.Point, spot.Normal, Vector3.up, size);
                c.Taken.Add((spot.Point, size * 0.35f));
                return;
            }
        }

        private static void FlatDecal(Context c, bool home, bool ceiling)
        {
            var d = DrawDecal(c, p => ceiling ? p == DecalPlace.Ceiling : p == DecalPlace.Floor || (!home && p == DecalPlace.FloorWork));
            if (d == null) return;
            var r = c.Room.Rect;
            for (var tries = 0; tries < 12; tries++)
            {
                var size = c.R(d.SizeMin, d.SizeMax);
                var p = new Vector3(c.R(r.xMin + 0.4f, r.xMax - 0.4f), ceiling ? c.Room.Height : 0f, c.R(r.yMin + 0.4f, r.yMax - 0.4f));
                if (c.Plan.RoomAt(p) != c.Room || Crowded(c, p, size * 0.4f)) continue;
                var normal = ceiling ? Vector3.down : Vector3.up;
                var ok = true;
                foreach (var k in Corners)
                {
                    var q = p + new Vector3(k.x, 0f, k.y) * (size * 0.46f);
                    // (the ceilings hang outside build.Root; inside the room's rect they are always there)
                    if (ceiling ? !r.Contains(new Vector2(q.x, q.z)) || InSolid(c, q) : !OnFloor(c, q, 0.05f)) { ok = false; break; }
                }
                if (!ok) continue;
                PutDecal(c, d, p, normal, Vector3.forward, size);
                c.Taken.Add((p, size * 0.4f));
                return;
            }
        }

        // ---------------- finding room ----------------

        private static readonly Vector2[] Corners = { Vector2.zero, new(1, 1), new(1, -1), new(-1, 1), new(-1, -1) };

        private static bool InSolid(Context c, Vector3 p)
        {
            foreach (var s in c.Room.Solids) if (s.Contains(new Vector2(p.x, p.z))) return true;
            return false;
        }

        // The nearest thing of the map a ray meets (players, creatures and networked things are not the map).
        private static bool Ray(Context c, Vector3 origin, Vector3 direction, float distance, out RaycastHit best)
        {
            best = default;
            var n = Physics.RaycastNonAlloc(origin, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            var found = false;
            for (var i = 0; i < n; i++)
            {
                if (!Hits[i].collider.transform.IsChildOf(c.Build.Root)) continue;
                if (found && Hits[i].distance >= best.distance) continue;
                best = Hits[i];
                found = true;
            }
            return found;
        }

        private static bool RayToWall(Context c, Vector3 origin, Vector3 direction, float distance, out RaycastHit hit) =>
            Ray(c, origin, direction, distance, out hit) && hit.collider.name is "Wall" or "CorridorMass";

        private static bool FindWall(Context c, float y, out WallSpot spot)
        {
            spot = default;
            var r = c.Room.Rect;
            var o = new Vector3(c.R(r.xMin + 0.5f, r.xMax - 0.5f), y, c.R(r.yMin + 0.5f, r.yMax - 0.5f));
            if (InSolid(c, o) || c.Plan.RoomAt(o) != c.Room) return false;
            var direction = Quaternion.Euler(0f, c.Random.Next(4) * 90f, 0f) * Vector3.forward;
            if (!RayToWall(c, o, direction, 30f, out var hit) || Vector3.Dot(hit.normal, direction) > -0.99f) return false;
            if (c.Plan.RoomAt(hit.point + hit.normal * 0.15f) != c.Room) return false;
            spot.Point = hit.point;
            spot.Normal = hit.normal;
            spot.Along = Vector3.Cross(Vector3.up, hit.normal);
            return true;
        }

        // The wall is flat behind the whole piece.
        private static bool Covered(Context c, WallSpot s, float halfWidth, float halfHeight)
        {
            foreach (var k in Corners)
            {
                var p = s.Point + s.Along * (k.x * halfWidth) + Vector3.up * (k.y * halfHeight);
                if (!RayToWall(c, p + s.Normal * 0.12f, -s.Normal, 0.16f, out var hit)) return false;
                if (Mathf.Abs(Vector3.Dot(hit.point - s.Point, s.Normal)) > 0.01f) return false;
            }
            return true;
        }

        private static bool Fits(Context c, WallSpot s, Vector3 size)
        {
            if (!Covered(c, s, size.x / 2f, size.y / 2f)) return false;
            if (Crowded(c, s.Point, size.x / 2f, size.y / 2f)) return false;
            if (NearDoor(c, s.Point, size.x / 2f + (size.z > 0.12f ? 0.6f : 0.3f))) return false;
            foreach (var n in c.Build.Spawns)
            {
                if (n.Kind is SpawnKind.Item or SpawnKind.Creature or SpawnKind.Furniture or SpawnKind.SwingDoor) continue;
                var d = n.Position - s.Point;
                if (new Vector2(d.x, d.z).magnitude > size.x / 2f + (n.Kind == SpawnKind.Cctv ? 0.6f : 1.2f)) continue;
                if (n.Kind == SpawnKind.Cctv && Mathf.Abs(d.y) > size.y / 2f + 0.7f) continue;
                return false;
            }
            var depth = size.z + 0.05f;
            return !Blocked(c, s.Point + s.Normal * (depth / 2f + 0.02f), new Vector3(size.x / 2f + Gap / 2f, size.y / 2f + Gap / 2f, depth / 2f), Quaternion.LookRotation(s.Normal));
        }

        private static bool Crowded(Context c, Vector3 p, float halfWidth, float halfHeight = -1f)
        {
            if (halfHeight < 0f) halfHeight = halfWidth;
            foreach (var t in c.Taken)
            {
                var d = t.at - p;
                if (Mathf.Abs(d.y) < t.radius + halfHeight + Gap && new Vector2(d.x, d.z).magnitude < t.radius + halfWidth + Gap) return true;
            }
            return false;
        }

        private static bool NearDoor(Context c, Vector3 p, float margin)
        {
            foreach (var d in c.Plan.Doors)
            {
                var v = d.Mid - p;
                if (new Vector2(v.x, v.z).magnitude < d.Width / 2f + margin) return true;
            }
            return false;
        }

        private static bool OnFloor(Context c, Vector3 p, float margin) =>
            !c.Plan.InHole(new Vector2(p.x, p.z), margin) && Ray(c, p + Vector3.up * 0.3f, Vector3.down, 0.5f, out var hit) && hit.collider.name == "Floor";

        private static bool Blocked(Context c, Vector3 centre, Vector3 half, Quaternion rotation)
        {
            var n = Physics.OverlapBoxNonAlloc(centre, half, Touching, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++) if (Touching[i].transform.IsChildOf(c.Build.Root) && Touching[i].name != "Floor") return true;
            return false;
        }

        // ---------------- lamps ----------------

        private static readonly List<LampLook> Looks = new();

        // Hangs the country's lampshade on a networked ceiling lamp in place of its plain tin one.
        public static void DressLamp(MapLibrary library, MapPlan plan, PlanRoom room, GameObject fixture, Renderer glass)
        {
            if (library == null || room == null || fixture == null || glass == null || fixture.transform.Find("LampLook") != null) return;
            // where several looks fit (the corridors' caged tube, bare bulb, factory shade), one of them for every
            // room of that kind on the map: a building hangs the same fitting all down its corridors
            Looks.Clear();
            foreach (var l in library.LampLooks)
                if (l != null && l.Prefab != null && (l.Areas & room.Area) != 0 && (l.Countries & (1 << (int)plan.Country)) != 0) Looks.Add(l);
            if (Looks.Count == 0) return;
            var look = Looks[MapGenerator.Hash(plan.Seed, (int)room.Area, 71, plan.Level) % Looks.Count];
            var shade = fixture.transform.Find("Shade");
            if (shade != null && shade.TryGetComponent<Renderer>(out var tin)) tin.enabled = false;
            var bulb = glass.transform;
            var low = room.Height < MapBuilder.LowRoom;
            var top = low ? room.Height : bulb.position.y + look.BulbDrop;
            var go = Object.Instantiate(look.Prefab, fixture.transform);
            go.name = "LampLook";
            go.transform.SetPositionAndRotation(new Vector3(bulb.position.x, top, bulb.position.z), Quaternion.identity);
            if (low)
            {
                bulb.position = new Vector3(bulb.position.x, top - look.BulbDrop, bulb.position.z);
                var cord = fixture.transform.Find("Cord");
                if (cord != null && cord.TryGetComponent<Renderer>(out var line)) line.enabled = false;
            }
            bulb.localScale *= look.BulbScale;
            var lamp = fixture.GetComponentInParent<PowerLamp>(true);
            if (look.Glow > 0f && lamp != null) go.AddComponent<LampGlow>().Setup(lamp, look.Glow);
        }
    }
}
