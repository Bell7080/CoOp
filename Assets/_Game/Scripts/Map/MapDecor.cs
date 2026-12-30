using System;
using System.Collections.Generic;
using CoOpHorror.Gameplay;
using Unity.AI.Navigation;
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

    // Dressing: no network object, every peer puts the same ones in the same places (seeded). As solid as it looks:
    // each prefab carries its own render meshes as colliders (ElecMoleDecorKit), stains and decals have none. The items
    // and the furniture do not know about it; creatures do (it is there before the NavMesh bake, see Obstacle).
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
    // walls, litter along them, rugs, and stains and peeling wallpaper (cracks and holes are real: BrokenWall). Runs after MapBuilder.Build and before
    // the NavMesh bake on every peer, with a random of its own, so the layout of a seed does not depend on it.
    public static class MapDecor
    {
        private const MapArea Home = MapArea.Living | MapArea.Bedroom | MapArea.Dining | MapArea.Kitchen | MapArea.Bath;
        private const MapArea Work = MapArea.Storage | MapArea.Utility | MapArea.Workshop;
        private const float Gap = 0.12f;

        private static RaycastHit[] Hits = new RaycastHit[24];
        private static Collider[] Touching = new Collider[24];

        private sealed class Context
        {
            public MapLibrary Library;
            public MapPlan Plan;
            public MapBuild Build;
            public PlanRoom Room;
            public Transform Parent, Solid;   // what creatures need not mind; what they have to walk around
            public List<Block> Blocks;        // the networked things that will stand on this map, and the solid pieces so far
            public System.Random Random;
            public readonly List<(Vector3 at, float radius)> Taken = new();
            public readonly Dictionary<string, int> Counts = new();
            public Vector3? Mess;             // where this room's litter lies: one spot, not a bit of it everywhere

            public float Base => Room.Floor;  // (0 but on a drawn map)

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
            root.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var solid = new GameObject("DecorSolid").transform;
            solid.SetParent(build.Root, false);
            var around = solid.gameObject.AddComponent<NavMeshModifier>();
            around.overrideArea = true;
            around.area = 1;                  // not walkable: nobody climbs over a carton
            var blocks = Spawned(library, build);
            Standable.Clear();
            Squeeze.Clear();
            Holes.Clear();
            Lanes.Clear();
            Stairs.Clear();
            foreach (var room in plan.Rooms)
            {
                Holes.AddRange(room.Holes);
                Stairs.AddRange(room.Ramps);
                foreach (var b in room.Bridges)
                    Lanes.Add(b.width > b.height ? new Rect(b.xMin - 0.8f, b.center.y - 0.3f, b.width + 1.6f, 0.6f) : new Rect(b.center.x - 0.3f, b.yMin - 0.8f, 0.6f, b.height + 1.6f));
            }
            foreach (var room in plan.Rooms)
            {
                var c = new Context
                {
                    Library = library, Plan = plan, Build = build, Room = room, Parent = root, Solid = solid, Blocks = blocks,
                    Random = new System.Random(MapGenerator.Hash(plan.Seed, room.Index, 77, plan.Level)),
                };
                // nothing hangs or is painted over broken wall
                foreach (var k in plan.Breaks)
                    for (var y = k.Y - k.HalfHeight; y <= k.Y + k.HalfHeight + 0.01f; y += Mathf.Max(0.2f, k.HalfHeight / 2f)) c.Taken.Add((new Vector3(k.Point.x, k.Point.y + y, k.Point.z), k.HalfWidth + 0.15f));
                if (room.Slope != null) { WallDecal(c, false); continue; }   // (nothing to trip over on the way up)
                var cells = room.IsSide ? 0.5f : Mathf.Max(1, room.CellCount);
                int Count(float perCell) => Mathf.Max(1, Mathf.RoundToInt(perCell * cells));
                // (the counts were made for 12 m and 8 m cells; at 5 m the same number is clutter. Tall halls keep theirs.)
                var tight = room.CellCount < 4;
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
                for (var i = Count(!tight ? (room.Corridor ? 2f : work ? 4f : 3f) : room.Corridor ? 1.4f : work ? 2.6f : 2f); i > 0; i--) Wall(c);
                var litter = !tight ? Count(work ? 2f : 1f) : work ? Count(1.3f) : room.CellCount > 1 ? 1 : c.Random.NextDouble() < 0.65 ? 1 : 0;
                for (; litter > 0; litter--) Floor(c);
                for (var i = Count(work || room.Corridor ? 2.2f : 1.5f); i > 0; i--) WallDecal(c, home);
                for (var i = Count(work || room.Corridor ? 2f : 1f); i > 0; i--) FlatDecal(c, home, false);
                if (c.Random.NextDouble() < 0.6) FlatDecal(c, home, true);
            }
            return root.childCount + solid.childCount;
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

        private const float Flat = 0.06f;       // lower than this one walks over it (papers, a wrench)
        private const float Way = 1.35f;        // a creature's body and what the bake loses at the edges

        // In the way of a creature: anything standing on the floor, and boxes that stick out of a wall below its head.
        private static bool Obstacle(DecorEntry e) => e.Kind switch
        {
            DecorKind.Floor => e.Size.y > Flat,
            DecorKind.Riser => true,
            DecorKind.Wall => e.Size.z > 0.15f && e.YMin - e.Size.y / 2f < 2f,
            _ => false,
        };

        private static GameObject Put(Context c, DecorEntry e, Vector3 position, Quaternion rotation)
        {
            var go = Object.Instantiate(e.Prefab, position, rotation, Obstacle(e) ? c.Solid : c.Parent);
            if (Obstacle(e))
                c.Blocks.Add(new Block
                {
                    At = position + rotation * new Vector3(0f, 0f, e.Kind == DecorKind.Floor ? 0f : e.Size.z / 2f), Rotation = rotation,
                    Half = new Vector2(e.Size.x, e.Size.z) / 2f, Low = position.y - (e.Kind == DecorKind.Wall ? e.Size.y / 2f : 0f),
                    High = e.Kind == DecorKind.Riser ? position.y + 9f : position.y + (e.Kind == DecorKind.Wall ? e.Size.y / 2f : e.Size.y), Dressing = true,
                });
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
                var y = c.Base + Mathf.Min(c.R(e.YMin, e.YMax), c.Room.Height - e.Size.y / 2f - 0.1f);
                if (c.Room.Sky && y + e.Size.y / 2f > c.Base + 2.1f) continue;   // (over the parapet there is only sky)
                if (!FindWall(c, y, out var spot)) continue;
                if (!Fits(c, spot, e.Size)) continue;
                if (Obstacle(e) && !WayPast(c, spot.Point, spot.Normal, e.Size.x / 2f, e.Size.z)) continue;
                if (Obstacle(e) && CutsOff(c, spot.Point + spot.Normal * (e.Size.z / 2f), Quaternion.LookRotation(spot.Normal), new Vector2(e.Size.x, e.Size.z) / 2f)) continue;
                if (NearLow(c, spot.Point + spot.Normal * (e.Size.z / 2f), Quaternion.LookRotation(spot.Normal), new Vector2(e.Size.x, e.Size.z) / 2f, e)) continue;
                Put(c, e, spot.Point + spot.Normal * 0.005f, Quaternion.LookRotation(spot.Normal));
                c.Taken.Add((spot.Point, Mathf.Max(e.Size.x, e.Size.y) / 2f));
                return;
            }
        }

        private static void Riser(Context c)
        {
            if (c.Room.Sky) return;                 // (nothing up there for a pipe to go to)
            var e = Draw(c, DecorKind.Riser);
            if (e == null) return;
            for (var tries = 0; tries < 14; tries++)
            {
                if (!FindWall(c, c.Base + c.Room.Height / 2f, out var spot)) continue;
                var size = new Vector3(e.Size.x, c.Room.Height - 0.1f, e.Size.z);
                if (!Fits(c, spot, size)) continue;
                var foot = new Vector3(spot.Point.x, c.Base, spot.Point.z);
                if (!OnFloor(c, foot + spot.Normal * 0.2f, 0.1f)) continue;
                if (!WayPast(c, foot, spot.Normal, e.Size.x / 2f, e.Size.z)) continue;
                if (CutsOff(c, foot + spot.Normal * (e.Size.z / 2f), Quaternion.LookRotation(spot.Normal), new Vector2(e.Size.x, e.Size.z) / 2f)) continue;
                if (NearLow(c, foot + spot.Normal * (e.Size.z / 2f), Quaternion.LookRotation(spot.Normal), new Vector2(e.Size.x, e.Size.z) / 2f, e)) continue;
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
            for (var tries = 0; tries < 30; tries++)
            {
                if (!FindWall(c, c.Base + 0.4f, out var spot)) continue;
                var p = spot.Point + spot.Normal * (radius + c.R(0.04f, 0.12f));
                p.y = c.Base;
                if (c.Mess.HasValue && tries < 24 && (p - c.Mess.Value).sqrMagnitude > 1.6f * 1.6f) continue;
                if (NearDoor(c, p, 0.8f + radius) || Crowded(c, p, radius) || !OnFloor(c, p, radius)) continue;
                if (Blocked(c, p + Vector3.up * (e.Size.y / 2f + 0.03f), new Vector3(radius, e.Size.y / 2f, radius), Quaternion.LookRotation(spot.Normal))) continue;
                if (Meets(c, new Block { At = p, Rotation = Quaternion.LookRotation(spot.Normal), Half = new Vector2(radius, radius), Low = c.Base, High = c.Base + e.Size.y }, true)) continue;
                if (Obstacle(e) && !WayPast(c, p, spot.Normal, radius, radius)) continue;
                if (Obstacle(e) && CutsOff(c, p, Quaternion.LookRotation(spot.Normal), new Vector2(radius, radius))) continue;
                if (Obstacle(e) && e.Size.y < Climbed && !OpenAround(c, p, spot.Normal, radius)) continue;
                if (NearLow(c, p, Quaternion.LookRotation(spot.Normal), new Vector2(radius, radius), e)) continue;
                Put(c, e, p + Vector3.up * 0.003f, Quaternion.LookRotation(spot.Normal) * Quaternion.Euler(0f, c.R(-12f, 12f), 0f));
                c.Taken.Add((p, radius + 0.1f));
                c.Mess ??= p;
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
            at.y = c.Base;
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
            if (c.Room.Sky) return;
            var y = c.Base + c.Room.Height - 0.06f;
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
                if (c.Room.Sky && y + size / 2f > 2.1f) continue;   // (over the parapet there is only sky)
                if (!FindWall(c, c.Base + y, out var spot) || Crowded(c, spot.Point, size * 0.35f)) continue;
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
                var p = new Vector3(c.R(r.xMin + 0.4f, r.xMax - 0.4f), ceiling ? c.Base + c.Room.Height : c.Base, c.R(r.yMin + 0.4f, r.yMax - 0.4f));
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

        // ---------------- what will stand there ----------------

        // An upright box: a networked thing the host spawns after the dressing (nobody can touch it yet, but every peer
        // knows where it goes), the room its doors need, or a solid piece already put down.
        private struct Block
        {
            public Vector3 At;              // the middle (the height is Low..High)
            public Quaternion Rotation;
            public Vector2 Half;            // to its sides, to its front
            public float Low, High;
            public bool Front;              // only the free floor in front of something: pictures over it are fine
            public bool Dressing;
        }

        private static readonly Dictionary<GameObject, Bounds> Extents = new();

        private static Bounds ExtentOf(GameObject prefab)
        {
            if (Extents.TryGetValue(prefab, out var b)) return b;
            var first = true;
            var home = prefab.transform.worldToLocalMatrix;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null || !f.TryGetComponent<Renderer>(out var r) || !r.enabled) continue;
                var m = home * f.transform.localToWorldMatrix;
                var q = f.sharedMesh.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(q.center + Vector3.Scale(q.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
            }
            return Extents[prefab] = b;
        }

        private static List<Block> Spawned(MapLibrary library, MapBuild build)
        {
            var list = new List<Block>();
            const float air = 0.04f;
            foreach (var s in build.Spawns)
            {
                if (s.Prefab == null || s.Kind is SpawnKind.Lamp or SpawnKind.Creature or SpawnKind.SwingDoor) continue;
                Vector3 at, half;
                var front = 0f;
                var item = s.Kind == SpawnKind.Item ? Array.Find(library.Items, x => x != null && x.Prefab == s.Prefab)
                    : s.Kind == SpawnKind.DisguisedCreature && s.Pose >= 0 && s.Pose < library.Items.Length ? library.Items[s.Pose] : null;
                if (item != null)
                {
                    half = new Vector3(item.Footprint.x, item.Height, item.Footprint.y) / 2f;
                    at = s.Position + Vector3.up * half.y;
                }
                else if (s.Kind == SpawnKind.PowerGate)
                {
                    half = new Vector3(0.3f, 0.5f, 0.3f);          // its terminal; doorways are kept free anyway
                    at = s.Position + s.Rotation * s.Side;
                    front = 0.9f;
                }
                else
                {
                    var b = ExtentOf(s.Prefab);
                    half = b.extents;
                    if (s.Kind == SpawnKind.Cctv) half.x = half.z = Mathf.Max(half.x, half.z);   // it turns
                    at = s.Position + s.Rotation * b.center;
                    if (s.Kind is SpawnKind.Wardrobe or SpawnKind.Supply or SpawnKind.Breaker or SpawnKind.Furniture) front = 0.9f;
                }
                list.Add(new Block { At = at, Rotation = s.Rotation, Half = new Vector2(half.x + air, half.z + air), Low = at.y - half.y - air, High = at.y + half.y + air });
                if (front <= 0f) continue;
                var turn = s.Kind == SpawnKind.PowerGate ? s.Rotation * Quaternion.Euler(0f, s.SideYaw, 0f) : s.Rotation;
                list.Add(new Block { At = at + turn * new Vector3(0f, 0f, half.z + front / 2f), Rotation = turn, Half = new Vector2(half.x, front / 2f), Low = build.Plan.FloorAt(at), High = build.Plan.FloorAt(at) + 2f, Front = true });
            }
            return list;
        }

        private static bool Meets(Context c, Block a, bool standing)
        {
            foreach (var b in c.Blocks)
            {
                if (b.Front && !standing) continue;
                if (a.Low < b.High && a.High > b.Low && Cross(a, b)) return true;
            }
            return false;
        }

        // Two turned rectangles on the floor: apart if some side of either has the other wholly beyond it.
        private static bool Cross(Block a, Block b)
        {
            var d = b.At - a.At;
            Vector3 ax = a.Rotation * Vector3.right, az = a.Rotation * Vector3.forward, bx = b.Rotation * Vector3.right, bz = b.Rotation * Vector3.forward;
            bool Apart(Vector3 n) => Mathf.Abs(d.x * n.x + d.z * n.z) >
                a.Half.x * Mathf.Abs(Vector3.Dot(ax, n)) + a.Half.y * Mathf.Abs(Vector3.Dot(az, n)) + b.Half.x * Mathf.Abs(Vector3.Dot(bx, n)) + b.Half.y * Mathf.Abs(Vector3.Dot(bz, n));
            return !(Apart(ax) || Apart(az) || Apart(bx) || Apart(bz));
        }

        // Solid pieces only go where a creature (and so a player) still gets past them: free floor in front, as wide as it is.
        private static bool WayPast(Context c, Vector3 at, Vector3 normal, float halfWidth, float depth)
        {
            var turn = Quaternion.LookRotation(normal);
            var middle = new Vector3(at.x, c.Base + 1.05f, at.z) + normal * (depth + Way / 2f);
            if (Blocked(c, middle, new Vector3(halfWidth, 0.9f, Way / 2f - 0.02f), turn)) return false;
            if (!OnFloor(c, new Vector3(at.x, c.Base, at.z) + normal * (depth + Way), 0.05f) && c.Plan.InHole(new Vector2(at.x, at.z) + new Vector2(normal.x, normal.z) * (depth + Way), 0.05f)) return false;
            var way = new Block { At = middle, Rotation = turn, Half = new Vector2(halfWidth, Way / 2f - 0.02f), Low = c.Base + 0.1f, High = c.Base + 1.95f };
            foreach (var b in c.Blocks) if (b.Dressing && way.Low < b.High && way.High > b.Low && Cross(way, b)) return false;
            return true;
        }

        // A body slides up on a low piece and down behind it, but does not always get back: into a nook between the
        // piece, a wall and a cabinet, out of which only a jump leads. So a low piece has nothing but its own wall
        // within a body's width (OpenAround), and nothing is put that close to one afterwards (NearLow).
        private static bool OpenAround(Context c, Vector3 p, Vector3 normal, float radius)
        {
            var turn = Quaternion.LookRotation(normal);
            var from = -radius;                                                  // (just off the wall behind it)
            var half = new Vector3(radius + Beside, 0.6f, (radius + Beside - from) / 2f);
            var middle = new Vector3(p.x, c.Base + 0.75f, p.z) + normal * ((radius + Beside + from) / 2f);
            if (Blocked(c, middle, half, turn)) return false;
            var room = new Block { At = middle, Rotation = turn, Half = new Vector2(half.x, half.z) };
            foreach (var b in c.Blocks) if (b.Low < c.Base + 1.35f && b.High > c.Base + 0.15f && Cross(room, b)) return false;
            return true;
        }

        private static bool NearLow(Context c, Vector3 at, Quaternion rotation, Vector2 half, DecorEntry e)
        {
            if (!Obstacle(e)) return false;
            var wide = new Block { At = at, Rotation = rotation, Half = half + new Vector2(Beside, Beside) };
            foreach (var b in c.Blocks) if (b.Dressing && b.High < c.Base + Climbed && Cross(wide, b)) return true;
            return false;
        }

        // WayPast looks straight ahead; this looks around the piece: does it part floor a creature could cross before
        // (a slanted corner across from it, a door jamb, the edge of a pit, the foot of a bridge or a stair)? A grid
        // over the floor around it, flooded without and with the piece.
        private const float Cell = 0.25f;
        private const float Body = 0.62f;       // the agent's 0.5 m and what the bake's voxels take off...
        private const float Tight = 0.5f;       // ...at worst: some gaps this narrow are ways as well
        private const int Side = 25;            // cells across: 3 m to every side of the piece's middle
        private const float Beside = 0.9f;      // the player's capsule and a little
        private const float Climbed = 0.27f;    // the round foot of that capsule slides up on pieces this low (books, a wheel rim)
        private static readonly Dictionary<Vector2Int, bool> Standable = new(), Squeeze = new();
        private static readonly bool[] Before = new bool[Side * Side], After = new bool[Side * Side];
        private static readonly int[] BeforePart = new int[Side * Side], AfterPart = new int[Side * Side];
        private static readonly Stack<int> Open = new();

        private static bool CutsOff(Context c, Vector3 at, Quaternion rotation, Vector2 half) =>
            CutsOff(c, at, rotation, half, Standable, Body, Body) || CutsOff(c, at, rotation, half, Squeeze, Tight, Body + 0.13f);

        private static bool CutsOff(Context c, Vector3 at, Quaternion rotation, Vector2 half, Dictionary<Vector2Int, bool> known, float body, float reach)
        {
            var corner = new Vector2Int(Mathf.RoundToInt(at.x / Cell) - Side / 2, Mathf.RoundToInt(at.z / Cell) - Side / 2);
            var piece = new Foot(new Block { At = at, Rotation = rotation, Half = half });
            Around.Clear();
            foreach (var b in c.Blocks)
            {
                if (!b.Dressing || b.Low >= c.Base + 2f) continue;
                var far = Side * Cell * 0.71f + body + b.Half.magnitude;
                if ((b.At.x - at.x) * (b.At.x - at.x) + (b.At.z - at.z) * (b.At.z - at.z) < far * far) Around.Add(new Foot(b));
            }
            for (var i = 0; i < Before.Length; i++)
            {
                var cell = corner + new Vector2Int(i % Side, i / Side);
                var p = new Vector3(cell.x * Cell, 0f, cell.y * Cell);
                if (c.Plan.Drawn) p.y = c.Plan.FloorAt(p);
                if (!known.TryGetValue(cell, out var free)) known[cell] = free = CanStand(c, p, body);
                for (var k = 0; free && k < Around.Count; k++) free = !Around[k].Within(p, body);
                Before[i] = free;
                After[i] = free && !piece.Within(p, reach);
            }
            Flood(Before, BeforePart, null);
            var parts = Flood(After, AfterPart, Sizes);
            // every piece of floor worth having that was one before has to be one still (a nook behind it may go)
            Kept.Clear();
            for (var i = 0; i < After.Length; i++)
            {
                if (!After[i] || Sizes[AfterPart[i]] < 8) continue;
                if (!Kept.TryGetValue(BeforePart[i], out var part)) Kept[BeforePart[i]] = AfterPart[i];
                else if (part != AfterPart[i]) return true;
            }
            return parts == 0;
        }

        private static readonly List<int> Sizes = new();
        private static readonly Dictionary<int, int> Kept = new();

        private static int Flood(bool[] free, int[] part, List<int> sizes)
        {
            Array.Fill(part, -1);
            sizes?.Clear();
            var parts = 0;
            for (var start = 0; start < free.Length; start++)
            {
                if (!free[start] || part[start] >= 0) continue;
                var size = 0;
                part[start] = parts;
                Open.Push(start);
                while (Open.Count > 0)
                {
                    var i = Open.Pop();
                    size++;
                    void Go(int j) { if (free[j] && part[j] < 0) { part[j] = parts; Open.Push(j); } }
                    if (i % Side > 0) Go(i - 1);
                    if (i % Side < Side - 1) Go(i + 1);
                    if (i >= Side) Go(i - Side);
                    if (i < Side * (Side - 1)) Go(i + Side);
                }
                sizes?.Add(size);
                parts++;
            }
            return parts;
        }

        // A block's outline on the floor.
        private readonly struct Foot
        {
            private readonly float x, z, cos, sin, halfX, halfZ;

            public Foot(Block b)
            {
                var f = b.Rotation * Vector3.forward;
                (x, z, cos, sin, halfX, halfZ) = (b.At.x, b.At.z, f.z, f.x, b.Half.x, b.Half.y);
            }

            public bool Within(Vector3 p, float reach)
            {
                float dx = p.x - x, dz = p.z - z;
                var a = Math.Max(0f, Math.Abs(dx * cos - dz * sin) - halfX);
                var b = Math.Max(0f, Math.Abs(dx * sin + dz * cos) - halfZ);
                return a * a + b * b < reach * reach;
            }
        }

        private static readonly List<Foot> Around = new();
        private static readonly List<Rect> Holes = new(), Lanes = new();
        private static readonly List<PlanRamp> Stairs = new();

        // The middle of a creature may be here, as far as the building goes (bridges and stairs: along their middle).
        private static bool CanStand(Context c, Vector3 p, float body)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var lane in Lanes) if (lane.Contains(q)) return true;
            foreach (var ramp in Stairs)
            {
                var d = Quaternion.Inverse(Quaternion.LookRotation(ramp.Direction)) * (p - ramp.Bottom);   // (the height does not matter)
                if (Mathf.Abs(d.x) < 0.3f && d.z > -0.8f && d.z < ramp.Length) return true;
            }
            foreach (var h in Holes) if (q.x > h.xMin - 0.5f && q.x < h.xMax + 0.5f && q.y > h.yMin - 0.5f && q.y < h.yMax + 0.5f) return false;
            int n;
            while ((n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.7f, p + Vector3.up * 1.35f, body, Touching, ~0, QueryTriggerInteraction.Ignore)) == Touching.Length) Touching = new Collider[n * 2];
            for (var i = 0; i < n; i++)
                if (Touching[i].name != "Floor" && Touching[i].transform.IsChildOf(c.Build.Root) && !Touching[i].transform.IsChildOf(c.Solid) && !Touching[i].transform.IsChildOf(c.Parent)) return false;
            return true;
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
            int n;
            // (someone who comes in late builds the map among its appliances, each of some 200 hulls: full means cut off)
            while ((n = Physics.RaycastNonAlloc(origin, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore)) == Hits.Length) Hits = new RaycastHit[n * 2];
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
            if (InBreach(s.Point + s.Normal * (size.z / 2f), size / 2f, Quaternion.LookRotation(s.Normal))) return false;
            if (NearDoor(c, s.Point, size.x / 2f + (size.z > 0.12f ? 0.6f : 0.3f))) return false;
            foreach (var n in c.Build.Spawns)
            {
                if (n.Kind is SpawnKind.Item or SpawnKind.Creature or SpawnKind.Furniture or SpawnKind.SwingDoor) continue;
                var d = (n.Kind == SpawnKind.PowerGate ? n.Position + n.Rotation * n.Side : n.Position) - s.Point;
                if (new Vector2(d.x, d.z).magnitude > size.x / 2f + (n.Kind == SpawnKind.Cctv ? 0.6f : 1.2f)) continue;
                if (n.Kind == SpawnKind.Cctv && Mathf.Abs(d.y) > size.y / 2f + 0.7f) continue;
                return false;
            }
            var standing = s.Point.y - size.y / 2f < c.Base + 0.3f;   // (a riser stands on the floor like a piece of litter)
            if (Meets(c, new Block { At = s.Point + s.Normal * (size.z / 2f), Rotation = Quaternion.LookRotation(s.Normal), Half = new Vector2(size.x, size.z) / 2f, Low = s.Point.y - size.y / 2f, High = s.Point.y + size.y / 2f }, standing)) return false;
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

        // The torn hull and rubble at the ship's door stand in the scene, not in the generated map.
        private static bool Breach(Transform t) => t.parent != null && t.parent.name == "ShipImpactBreach";

        private static bool InBreach(Vector3 centre, Vector3 half, Quaternion rotation)
        {
            int n;
            while ((n = Physics.OverlapBoxNonAlloc(centre, half, Touching, rotation, ~0, QueryTriggerInteraction.Ignore)) == Touching.Length) Touching = new Collider[n * 2];
            for (var i = 0; i < n; i++) if (Breach(Touching[i].transform)) return true;
            return false;
        }

        private static bool Blocked(Context c, Vector3 centre, Vector3 half, Quaternion rotation)
        {
            int n;
            while ((n = Physics.OverlapBoxNonAlloc(centre, half, Touching, rotation, ~0, QueryTriggerInteraction.Ignore)) == Touching.Length) Touching = new Collider[n * 2];
            for (var i = 0; i < n; i++) if (Touching[i].name != "Floor" && (Touching[i].transform.IsChildOf(c.Build.Root) || Breach(Touching[i].transform))) return true;
            return false;
        }

        // ---------------- lamps ----------------

        private static readonly List<LampLook> Looks = new();

        // Not drawn any more, so not solid any more either.
        private static void Gone(Renderer part)
        {
            part.enabled = false;
            foreach (var solid in part.GetComponents<Collider>()) solid.enabled = false;
        }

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
            if (shade != null && shade.TryGetComponent<Renderer>(out var tin)) Gone(tin);
            var bulb = glass.transform;
            var low = room.Height < MapBuilder.LowRoom;
            var top = low ? room.Floor + room.Height : bulb.position.y + look.BulbDrop;
            var go = Object.Instantiate(look.Prefab, fixture.transform);
            go.name = "LampLook";
            go.transform.SetPositionAndRotation(new Vector3(bulb.position.x, top, bulb.position.z), Quaternion.identity);
            if (low)
            {
                bulb.position = new Vector3(bulb.position.x, top - look.BulbDrop, bulb.position.z);
                var cord = fixture.transform.Find("Cord");
                if (cord != null && cord.TryGetComponent<Renderer>(out var line)) Gone(line);
            }
            bulb.localScale *= look.BulbScale;
            var lamp = fixture.GetComponentInParent<PowerLamp>(true);
            if (look.Glow > 0f && lamp != null) go.AddComponent<LampGlow>().Setup(lamp, look.Glow);
        }
    }
}
