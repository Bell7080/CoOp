using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Map
{
    // What one wall tile (a 5 m cell edge, or a face of the mass round a corridor) looks like. Real geometry, not a
    // picture on the wall: BrokenWall cuts it into the wall's own mesh.
    public enum WallTile : byte
    {
        Whole,
        Cracked,    // the plaster has split open along a line
        Chipped,    // plaster fallen off, bricks bare, a few of them gone
        Peephole,   // a few bricks gone right through: see (and reach) through, nobody fits
        Crawl,      // a hole at the floor: crouch through it. Creatures (2 m) cannot follow
        Breach,     // the wall has come down: a way through for everybody (a PlanDoor with Broken set)
    }

    // One damaged wall tile.
    public sealed class PlanBreak
    {
        public WallTile Tile;
        public int A, B = -1;                      // the rooms on its two sides (B = -1: outside, or a corridor's own mass)
        public Vector3 From, Along;                // where the tile starts (floor level) and which way it runs
        public float Length;                       // of the whole tile
        public float At, Y;                        // middle of the damage: metres from From, height
        public float HalfWidth, HalfHeight;
        public int Sides;                          // faces that show it: 1 = the side of Cross(up, Along), 2 = the other
        public int Solid = -1;                     // a face of this piece of corridor mass (MapBuilder.CorridorSolids) instead
        public bool Narrow;                        // a breach into a corridor: a strip of brickwork stays against its side walls
        public int Wear;
        public int Seed;

        public bool Through => Tile >= WallTile.Peephole;
        public Vector3 Point => From + Along * At;
        public Vector3 Normal => Vector3.Cross(Vector3.up, Along);

        // The floor on both sides that has to stay free to use it (crawl holes; breaches are doorways already).
        public Rect Approach(float depth)
        {
            var n = Normal * depth;
            var w = Along * (HalfWidth + 0.15f);
            var p = Point;
            var a = p - n - w;
            var b = p + n + w;
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }
    }

    // The composition rules of a stage map, tile-map style (Docs/MAP_GENERATION.md, "Wall tiles"):
    //  1. every cell has a wear of 0..3 that falls off by one per cell from where something hit the building (the
    //     ship's crash, and one to three other spots), so neighbours never differ by more than one;
    //  2. the holes are dealt out first, to the most battered walls where they fit; every other wall tile draws its
    //     look from the rows of `Rules` its wear allows;
    //  3. neighbours have to fit: two holes never share a corner, a hole's neighbours are never spotless, and a hole
    //     only opens where both sides are free floor;
    //  4. rooms next to each other should belong together (Fit).
    // Its randoms are its own, drawn from the seed: every peer gets the same tiles.
    public static class MapDamage
    {
        public struct Rule
        {
            public WallTile Tile;
            public int MinWear;
            public float[] Weight;                 // how readily it is drawn, for wear 0..3 (null: holes, dealt out by Cap)
            public int[] Cap;                      // holes: most on one map, level 1..5
        }

        public static readonly Rule[] Rules =
        {
            new() { Tile = WallTile.Whole,    MinWear = 0, Weight = new[] { 1f, 5f, 1.5f, 0f } },
            new() { Tile = WallTile.Cracked,  MinWear = 1, Weight = new[] { 0f, 3f, 2.5f, 1f } },
            new() { Tile = WallTile.Chipped,  MinWear = 1, Weight = new[] { 0f, 2f, 4f, 5f } },
            new() { Tile = WallTile.Peephole, MinWear = 1, Cap = new[] { 2, 2, 3, 3, 4 } },
            new() { Tile = WallTile.Crawl,    MinWear = 1, Cap = new[] { 1, 2, 2, 3, 4 } },
            new() { Tile = WallTile.Breach,   MinWear = 1, Cap = new[] { 1, 1, 2, 2, 3 } },   // placed with the doorways
        };

        public static int Cap(WallTile tile, int level)
        {
            foreach (var r in Rules) if (r.Tile == tile) return r.Cap == null ? int.MaxValue : r.Cap[Mathf.Clamp(level, 1, r.Cap.Length) - 1];
            return 0;
        }

        // How well two kinds of room go side by side (a doorway between them): the weight of a room's recipe is
        // multiplied by this for each neighbour that already has one.
        public static float Fit(MapArea a, MapArea b)
        {
            const MapArea home = MapArea.Living | MapArea.Bedroom | MapArea.Kitchen | MapArea.Dining;
            const MapArea work = MapArea.Storage | MapArea.Utility | MapArea.Workshop;
            const MapArea front = MapArea.Shop | MapArea.Office;
            bool Pair(MapArea x, MapArea y) => (a & x) != 0 && (b & y) != 0 || (a & y) != 0 && (b & x) != 0;
            if (Pair(MapArea.Kitchen, MapArea.Dining)) return 2.5f;
            if (Pair(MapArea.Living, MapArea.Bedroom | MapArea.Kitchen)) return 1.8f;
            if (Pair(home, home)) return 1.4f;
            if (Pair(work, work)) return 1.6f;
            if (Pair(front, MapArea.Storage)) return 1.6f;
            if (Pair(MapArea.Bedroom, work | front)) return 0.45f;
            if (Pair(home, work)) return 0.7f;
            return 1f;
        }

        // ---------- 1. wear ----------

        public static void Wear(MapPlan plan)
        {
            var random = new System.Random(MapGenerator.Hash(plan.Seed, plan.Level, 201, 0));
            plan.Wear = new int[plan.Columns, plan.Rows];
            void Hit(int cx, int cz, int force)
            {
                for (var x = 0; x < plan.Columns; x++)
                    for (var z = 0; z < plan.Rows; z++)
                        plan.Wear[x, z] = Mathf.Max(plan.Wear[x, z], force - Mathf.Abs(x - cx) - Mathf.Abs(z - cz));
            }
            Hit(0, plan.EntranceRow, 3);                                       // the ship
            for (var i = 1 + plan.Level / 2; i > 0; i--)
                Hit(Mathf.Min(plan.Columns - 1, 2 + random.Next(Mathf.Max(1, plan.Columns - 2))), random.Next(plan.Rows), 2 + random.Next(2));
        }

        // ---------- wall tiles ----------

        private struct Tile
        {
            public int X, Z;                       // the cell west / south of it (-1: outside)
            public bool East;                      // runs along Z, east of that cell; else along X, north of it
            public int A, B, Wear;
            public Vector3 From, Along;
        }

        // Every wall between two rooms, and the building's outer walls but the ship's side.
        private static List<Tile> Tiles(MapPlan plan, bool outer)
        {
            var list = new List<Tile>();
            void Add(int x, int z, bool east)
            {
                var ox = east ? x + 1 : x;
                var oz = east ? z : z + 1;
                bool In(int cx, int cz) => cx >= 0 && cz >= 0 && cx < plan.Columns && cz < plan.Rows;
                bool inA = In(x, z), inB = In(ox, oz);
                if (!inA && !inB || !outer && !(inA && inB)) return;
                var a = inA ? plan.RoomOfCell[x, z] : -1;
                var b = inB ? plan.RoomOfCell[ox, oz] : -1;
                if (a == b) return;
                list.Add(new Tile
                {
                    X = x, Z = z, East = east, A = a, B = b,
                    Wear = Mathf.Max(inA ? plan.Wear[x, z] : 0, inB ? plan.Wear[ox, oz] : 0),
                    From = east ? new Vector3(plan.X0 + (x + 1) * MapPlan.Cell, 0f, plan.Z0 + z * MapPlan.Cell) : new Vector3(plan.X0 + x * MapPlan.Cell, 0f, plan.Z0 + (z + 1) * MapPlan.Cell),
                    Along = east ? Vector3.forward : Vector3.right,
                });
            }
            for (var x = 0; x < plan.Columns; x++)
                for (var z = -1; z < plan.Rows; z++)
                {
                    if (z >= 0) Add(x, z, true);
                    Add(x, z, false);
                }
            return list;
        }

        private static PlanDoor DoorOf(MapPlan plan, Tile t)
        {
            var mid = t.From + t.Along * (MapPlan.Cell / 2f);
            foreach (var d in plan.Doors) if (!d.Inner && (d.Mid - mid).sqrMagnitude < 0.25f) return d;
            return null;
        }

        private static bool Touch(Vector3 from, Vector3 along, PlanBreak b)
        {
            var end = from + along * MapPlan.Cell;
            var other = b.From + b.Along * MapPlan.Cell;
            return Near(from, b.From) || Near(from, other) || Near(end, b.From) || Near(end, other);
        }

        private static bool Near(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 0.01f;

        // No two holes at one corner of the building.
        private static bool HoleBeside(MapPlan plan, Tile t)
        {
            foreach (var b in plan.Breaks) if (b.Solid < 0 && b.Through && Touch(t.From, t.Along, b)) return true;
            return false;
        }

        // ---------- 2. breaches (with the doorways: they change the ways through the map) ----------

        // Walls that came down between two rooms with no doorway between them. Dead ends stay dead ends (they are the
        // loot rooms and the vaults), so a breach is always a second way, never the only one.
        public static void Breaches(MapPlan plan)
        {
            var random = new System.Random(MapGenerator.Hash(plan.Seed, plan.Level, 203, 0));
            var tiles = Tiles(plan, false);
            MapGenerator.Shuffle(tiles, random);
            tiles.Sort((a, b) => a.Wear != b.Wear ? b.Wear.CompareTo(a.Wear) : Order(plan, a).CompareTo(Order(plan, b)));
            var left = Cap(WallTile.Breach, plan.Level);
            foreach (var t in tiles)
            {
                if (left <= 0) break;
                if (t.Wear < 1 || DoorOf(plan, t) != null || HoleBeside(plan, t)) continue;
                PlanRoom a = plan.Rooms[t.A], b = plan.Rooms[t.B];
                if (a.DoorIds.Count < 2 || b.DoorIds.Count < 2 || Linked(plan, a, t.B)) continue;
                var door = new PlanDoor { Id = plan.Doors.Count, A = t.A, B = t.B, AlongZ = t.East, Mid = t.From + t.Along * (MapPlan.Cell / 2f), Broken = true };
                plan.Doors.Add(door);
                a.DoorIds.Add(door.Id);
                b.DoorIds.Add(door.Id);
                plan.Breaks.Add(new PlanBreak
                {
                    Tile = WallTile.Breach, A = t.A, B = t.B, From = t.From, Along = t.Along, Length = MapPlan.Cell, At = MapPlan.Cell / 2f, Y = 1.25f,
                    HalfWidth = MapPlan.DoorWidth / 2f, HalfHeight = 1.25f, Sides = 3, Narrow = a.Corridor || b.Corridor, Wear = t.Wear, Seed = random.Next(),
                });
                left--;
            }
        }

        // A stable order for tiles of the same wear, different for every seed (List.Sort is not stable).
        private static int Order(MapPlan plan, Tile t) => MapGenerator.Hash(plan.Seed, t.X * 64 + t.Z, t.East ? 1 : 0, 205) * 7919 & 0xffff;

        private static bool Linked(MapPlan plan, PlanRoom a, int b)
        {
            foreach (var id in a.DoorIds) if (plan.Doors[id].A == b || plan.Doors[id].B == b) return true;
            return false;
        }

        // ---------- 3. everything else (once rooms, pits, decks and vaults are known) ----------

        public static void Walls(MapPlan plan)
        {
            var random = new System.Random(MapGenerator.Hash(plan.Seed, plan.Level, 207, 0));
            var tiles = Tiles(plan, true);
            MapGenerator.Shuffle(tiles, random);
            // the holes: they fit in few places
            var worst = new List<Tile>(tiles);
            worst.Sort((a, b) => a.Wear != b.Wear ? b.Wear.CompareTo(a.Wear) : Order(plan, a).CompareTo(Order(plan, b)));
            var taken = new HashSet<(int, int, bool)>();
            foreach (var kind in new[] { WallTile.Crawl, WallTile.Peephole })
            {
                var want = 1 + random.Next(Cap(kind, plan.Level));
                foreach (var t in worst)
                {
                    if (want <= 0 || t.Wear < 1) break;
                    if (t.A < 0 || t.B < 0 || taken.Contains((t.X, t.Z, t.East)) || DoorOf(plan, t) != null || HoleBeside(plan, t)) continue;
                    var hole = Make(plan, t, null, kind, random);
                    if (hole == null) continue;
                    plan.Breaks.Add(hole);
                    taken.Add((t.X, t.Z, t.East));
                    want--;
                }
            }
            var whole = new List<Tile>();
            foreach (var t in tiles)
            {
                if (taken.Contains((t.X, t.Z, t.East))) continue;
                var door = DoorOf(plan, t);
                if (door != null && (door.Broken || door.Powered)) continue;
                var weights = new List<float>();
                foreach (var r in Rules) weights.Add(r.Weight != null && t.Wear >= r.MinWear ? r.Weight[Mathf.Clamp(t.Wear, 0, 3)] : 0f);
                var pick = Rules[MapGenerator.Pick(weights, random)].Tile;
                var made = pick == WallTile.Whole ? null : Make(plan, t, door, pick, random);
                if (made != null) plan.Breaks.Add(made);
                else if (door == null) whole.Add(t);
            }
            // nothing spotless right beside a hole
            foreach (var t in whole)
                if (HoleBeside(plan, t) && Make(plan, t, null, WallTile.Cracked, random) is { } crack) plan.Breaks.Add(crack);
            Mass(plan, random);
        }

        private static float Range(System.Random random, float a, float b) => a + (float)random.NextDouble() * (b - a);

        private static PlanBreak Make(MapPlan plan, Tile t, PlanDoor door, WallTile tile, System.Random random)
        {
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var b = new PlanBreak { Tile = tile, A = t.A, B = t.B, From = t.From, Along = t.Along, Length = MapPlan.Cell, Wear = t.Wear, Seed = random.Next() };
                Shape(b, random);
                if (door != null)
                {
                    // the 1.5 m of wall on either side of a doorway
                    b.HalfWidth = Mathf.Min(b.HalfWidth, 0.42f);
                    b.At = random.Next(2) == 0 ? 0.75f : MapPlan.Cell - 0.75f;
                }
                else b.At = 1.25f + 0.25f * random.Next(11);
                if (b.Through) { b.Sides = 3; if (Opens(plan, b)) return b; continue; }
                for (var side = 1; side <= 2; side++) if (Shows(plan, b, side == 1 ? 1f : -1f)) b.Sides |= side;
                // one face, or (the worse the likelier) both
                if (b.Sides == 3 && random.NextDouble() > 0.15 * b.Wear) b.Sides = 1 + random.Next(2);
                if (b.Sides != 0) return b;
            }
            return null;
        }

        private static void Shape(PlanBreak b, System.Random random)
        {
            switch (b.Tile)
            {
                case WallTile.Cracked:
                    b.HalfWidth = 0.6f;
                    b.HalfHeight = Range(random, 0.7f, 1.1f);
                    b.Y = b.HalfHeight + Range(random, 0.1f, 0.3f);
                    break;
                case WallTile.Chipped:
                    b.HalfWidth = Range(random, 0.3f, 0.45f + 0.15f * b.Wear);
                    b.HalfHeight = Range(random, 0.25f, 0.4f + 0.1f * b.Wear);
                    b.Y = Range(random, 0.45f, 1.6f);
                    break;
                case WallTile.Peephole:
                    b.HalfWidth = 0.35f;
                    b.HalfHeight = 0.2f;
                    b.Y = Range(random, 0.6f, 0.9f);           // a mole's eyes, standing
                    break;
                default:
                    b.HalfWidth = Range(random, 0.5f, 0.62f);
                    b.HalfHeight = 0.45f;
                    b.Y = 0.45f;
                    break;
            }
        }

        // The wall on that side belongs to one room (no partition runs into it there) and is not behind a corridor's mass.
        private static bool Shows(MapPlan plan, PlanBreak b, float side)
        {
            PlanRoom room = null;
            for (var k = -1; k <= 1; k++)
            {
                var r = plan.RoomAt(b.Point + b.Along * (k * (b.HalfWidth + 0.45f)) + b.Normal * (side * 0.6f));
                if (r == null || r.Corridor || room != null && r != room) return false;
                room = r;
            }
            // (nor a partition right along the edge of a strip that is walled off)
            foreach (var p in plan.Rooms[room.IsSide ? room.Parent : room.Index].Partitions)
                foreach (var end in new[] { p.A, p.B })
                    if ((end - b.Point).magnitude < b.HalfWidth + 0.6f) return false;
            return true;
        }

        private static bool Opens(MapPlan plan, PlanBreak b)
        {
            if (!Shows(plan, b, 1f) || !Shows(plan, b, -1f)) return false;
            // A closet can narrow a room: the rest of that strip is walled off and has no floor. A hole there would drop
            // whoever crawls through out of the building.
            foreach (var side in new[] { 1f, -1f })
                for (var k = -1; k <= 1; k++)
                {
                    var q = b.Point + b.Along * (k * b.HalfWidth) + b.Normal * (side * 0.6f);
                    if (!plan.RoomAt(q).Rect.Contains(new Vector2(q.x, q.z))) return false;
                }
            foreach (var side in new[] { 1f, -1f })
            {
                var r = plan.RoomAt(b.Point + b.Normal * (side * 0.6f));
                if (r.Powered || r.Recipe != null && r.Area == MapArea.Bath) return false;    // a vault stays shut
            }
            if (b.Tile != WallTile.Crawl) return true;
            var free = b.Approach(1.2f);
            foreach (var room in plan.Rooms)
            {
                foreach (var h in room.Holes) if (h.Overlaps(free)) return false;
                foreach (var ramp in room.Ramps) if (MapGenerator.RampRect(ramp).Overlaps(free)) return false;
            }
            return true;
        }

        // The faces of the mass round a corridor: what one sees most of.
        private static void Mass(MapPlan plan, System.Random random)
        {
            foreach (var room in plan.Rooms)
            {
                if (!room.Corridor) continue;
                var wear = plan.Wear[room.Cells.x, room.Cells.y];
                if (wear < 1) continue;
                var solids = MapBuilder.CorridorSolids(plan, room);
                var faces = new List<PlanBreak>();
                for (var i = 0; i < solids.Count; i++)
                {
                    var s = solids[i];
                    // (Cross(up, along) is the way out of the mass)
                    void Face(Vector3 from, Vector3 along, float length)
                    {
                        var p = from + along * (length / 2f) + Vector3.Cross(Vector3.up, along) * 0.5f;
                        var q = new Vector2(p.x, p.z);
                        if (!room.Rect.Contains(q) || plan.InHole(q, 0.1f)) return;
                        foreach (var other in solids) if (other.Contains(q)) return;
                        faces.Add(new PlanBreak { A = room.Index, From = from, Along = along, Length = length, At = length / 2f, Sides = 1, Solid = i, Wear = wear });
                    }
                    Face(new Vector3(s.xMax, 0f, s.yMin), Vector3.forward, s.height);
                    Face(new Vector3(s.xMin, 0f, s.yMax), Vector3.back, s.height);
                    Face(new Vector3(s.xMin, 0f, s.yMin), Vector3.right, s.width);
                    Face(new Vector3(s.xMax, 0f, s.yMax), Vector3.left, s.width);
                }
                MapGenerator.Shuffle(faces, random);
                var used = new HashSet<int>();
                var want = Mathf.Min(wear, 1 + random.Next(wear + 1));
                foreach (var f in faces)
                {
                    if (want <= 0) break;
                    if (!used.Add(f.Solid)) continue;              // one face of a block
                    f.Tile = random.Next(3) == 0 ? WallTile.Cracked : WallTile.Chipped;
                    f.Seed = random.Next();
                    Shape(f, random);
                    f.HalfWidth = Mathf.Min(f.HalfWidth, f.Length / 2f - 0.33f);
                    plan.Breaks.Add(f);
                    want--;
                }
            }
        }
    }
}
