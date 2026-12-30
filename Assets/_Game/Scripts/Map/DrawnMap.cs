using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Map
{
    // Maps drawn by hand (Docs/MAP_GENERATION.md "Drawn maps"): what the drawings of the countries (KoreaMap, JapanMap,
    // ChinaMap, UsaMap) are made of, and how one becomes a MapPlan. MapBuilder.Drawn builds it.
    // Coordinates are the drawing's own metres: x from the ship's door eastward, z with the ship's door at 10. A seed may
    // flip the drawing over (z -> 20 - z), picks one wing of each set, a set of furniture for each room, and which of the
    // side ways are open. The order in which the seed's random numbers are drawn is part of every map: keep it.
    public static partial class DrawnMap
    {
        internal const float Up = 1.8f, Down = -1.8f;
        internal const float Middle = 10f;          // z of the ship's door on the drawing
        internal const float Narrow = 1.4f;         // the doorways without a door (1.1 m stops the creatures)
        private const float Step = 0.5f;            // every wall of the drawing is on this grid

        internal static readonly string[] Bare = { };
        internal static Rect R(float x0, float x1, float z0, float z1) => Rect.MinMaxRect(x0, z0, x1, z1);

        internal sealed class Draft
        {
            public string Key;
            public MapArea Area;
            public Rect Rect;
            public float Floor, Height;
            public bool Corridor;
            public int Loot;
            public (float x, float z, float on)[] Lamps;
            public Color? Tint;
            public MapArea FloorLike, WallLike;     // the floor and the walls of another kind of room (None: its own)
            public string[] A, B, C;                // furniture (MapBuilder.Arrange); C: only some rooms have a third set
            public bool Sky;                        // open air: the night sky over the parapet (NightSky.shader)
            public Rect[] Holes = { };              // no floor there: a fall to the death
            public Rect[] Cores = { };              // solid from floor to ceiling: pillars, stubs of wall, filled-in corners
        }

        // Ways between the rooms. Wide ones take a swing door.
        internal sealed class Way
        {
            public string A, B;                     // (B "?": whichever room of the building lies on the other side there)
            public float X, Z, Width = Narrow;
            public bool Along;                      // the wall runs along Z
            public bool Open;
            public double Swing;                    // how often a door hangs in it
            public bool Double;
            public string Bolt;
        }

        // One of the ways a part of the building may be laid out. The wings of a set meet the rest in the same places.
        internal sealed class Wing
        {
            public Draft[] Rooms;
            public Way[] Ways;
            public Way Hole;                        // a wall between two rooms that can be crawled through (Breaks: or has come down)
            public bool Breaks;
            public Way Side;                        // a way that only half the seeds have
            public Way Peep;                        // a wall that may have a hole to look through
            public Climb[] Climbs = { };            // annexes: their own slopes
            public string Vault;                    // annexes: the room with one doorway that a power gate shuts
            public Draft[] Links = { };             // rooms this wing only has once an annex joins on, and their ways
            public Way[] LinkWays = { };
        }

        // A slope from its low end (X0, Z0) to its high end: the whole floor of a corridor, or (Free) a ramp standing in a room.
        internal sealed class Climb
        {
            public string Key;
            public float X0, Z0, X1, Z1, Rise;
            public bool Free;
        }

        internal sealed class Drawing
        {
            public MapCountry Country;
            public Draft[] Rooms;                   // the rooms every seed has
            public Way[] Ways;
            public Wing[] Fronts, Homes, Cellars;   // by the ship's door; behind; the deepest part
            public Climb[] Climbs;
            public Wing[][] Annexes = { };          // what stage 2, 3, ... builds on (one of each set): stage n has the first n - 1
            public (string low, string high)[] Overlooks;   // where the higher room looks into the lower one over a railing
        }

        private static Drawing[] drawings;       // (made when first asked for: the drawings use the constants above)
        private static Drawing[] Drawings => drawings ??= new[] { KoreaMap.Drawing, JapanMap.Drawing, ChinaMap.Drawing, UsaMap.Drawing };

        // The drawing of a stage, or null: that map comes from the generator.
        internal static Drawing Of(MapPlan plan)
        {
            foreach (var d in Drawings) if (d.Country == plan.Country && plan.Stage <= d.Annexes.Length + 1 && !Off.Contains(d.Country)) return d;
            return null;
        }

        // Countries whose first stage comes from the generator all the same (dev tools, checks).
        public static readonly HashSet<MapCountry> Off = new();

        private static IEnumerable<T> All<T>(params T[][] parts)
        {
            foreach (var part in parts) foreach (var one in part) yield return one;
        }

        internal static MapPlan Lay(MapPlan plan, Drawing drawing)
        {
            var random = new System.Random(MapGenerator.Hash(plan.Seed, (int)plan.Country, 301, 0));
            var flip = random.Next(2) == 1;
            plan.Drawn = true;

            float Z(float z) => MapPlan.ShipDoor.z + (flip ? Middle - z : z - Middle);
            Vector2 P(float x, float z) => new(MapPlan.ShipDoor.x + x, Z(z));

            var index = new Dictionary<string, int>();
            var front = drawing.Fronts[random.Next(drawing.Fronts.Length)];
            var home = drawing.Homes[random.Next(drawing.Homes.Length)];
            var cellar = drawing.Cellars[random.Next(drawing.Cellars.Length)];
            // (the annexes have a random of their own: the first stage of a seed stays as it was)
            var more = new System.Random(MapGenerator.Hash(plan.Seed, (int)plan.Country, 302, plan.Stage));
            var annexes = new List<Wing>();
            for (var i = 0; i < plan.Stage - 1 && i < drawing.Annexes.Length; i++) annexes.Add(drawing.Annexes[i][more.Next(drawing.Annexes[i].Length)]);
            var drafts = new List<Draft>(All(front.Rooms, drawing.Rooms, home.Rooms, cellar.Rooms));
            var ways = new List<Way>(All(front.Ways, drawing.Ways, home.Ways, cellar.Ways));
            var climbs = new List<Climb>(drawing.Climbs);
            if (annexes.Count > 0)
                foreach (var w in new[] { front, home, cellar })
                {
                    drafts.AddRange(w.Links);
                    ways.AddRange(w.LinkWays);
                }
            foreach (var w in annexes)
            {
                drafts.AddRange(w.Rooms);
                ways.AddRange(w.Ways);
                climbs.AddRange(w.Climbs);
            }
            foreach (var d in drafts)
            {
                Vector2 a = P(d.Rect.xMin, d.Rect.yMin), b = P(d.Rect.xMax, d.Rect.yMax);
                var room = new PlanRoom
                {
                    Index = plan.Rooms.Count, Key = d.Key, Area = d.Area, Corridor = d.Corridor, Entrance = d.Key == "Lobby",
                    Rect = Rect.MinMaxRect(a.x, Mathf.Min(a.y, b.y), b.x, Mathf.Max(a.y, b.y)),
                    Cells = new RectInt(0, 0, Mathf.Max(1, Mathf.RoundToInt(d.Rect.width * d.Rect.height / (MapPlan.Cell * MapPlan.Cell))), 1),
                    Floor = d.Floor, Height = d.Height, Loot = d.Loot, LampTint = d.Tint, FloorLike = d.FloorLike, WallLike = d.WallLike, Sky = d.Sky,
                };
                // (its own name on the cameras; what lies in it comes from Loot and Layout)
                room.Recipe = new RoomRecipe { Area = d.Area, NameKey = $"map.room.{drawing.Country}." + (d.Corridor ? "Hall" : d.Key), ItemsMin = d.Loot, ItemsMax = d.Loot };
                var set = random.Next(d.C != null ? 3 : 2);
                room.Layout = Turn(set == 0 ? d.A : set == 1 ? d.B : d.C, flip);
                Rect Placed(Rect r)
                {
                    Vector2 c0 = P(r.xMin, r.yMin), c1 = P(r.xMax, r.yMax);
                    return Rect.MinMaxRect(c0.x, Mathf.Min(c0.y, c1.y), c1.x, Mathf.Max(c0.y, c1.y));
                }
                foreach (var core in d.Cores) room.Cores.Add(Placed(core));
                foreach (var hole in d.Holes) room.Holes.Add(Placed(hole));
                foreach (var (x, z, on) in d.Lamps) room.Lamps.Add(new PlanLamp { At = P(x, z), On = random.NextDouble() < on });
                index[d.Key] = room.Index;
                plan.Rooms.Add(room);
            }
            PlanRoom Room(string key) => plan.Rooms[index[key]];
            string Beyond(Way w)
            {
                var side = w.Along ? new Vector2(0.1f, 0f) : new Vector2(0f, 0.1f);
                var at = new Vector2(w.X, w.Z);
                foreach (var d in drafts) if (d.Key != w.A && (d.Rect.Contains(at + side) || d.Rect.Contains(at - side))) return d.Key;
                throw new System.InvalidOperationException($"{plan.Country}: nothing beyond {w.A} at {at}");
            }
            foreach (var c in climbs)
            {
                Vector2 a = P(c.X0, c.Z0), b = P(c.X1, c.Z1);
                var r = Room(c.Key);
                var ramp = new PlanRamp { Bottom = new Vector3(a.x, r.Floor, a.y), Direction = new Vector3(b.x - a.x, 0f, b.y - a.y).normalized, Width = 2f, Length = (b - a).magnitude, Rise = c.Rise };
                if (c.Free) r.Ramps.Add(ramp);
                else r.Slope = ramp;
            }

            plan.EntranceRoom = index["Lobby"];
            plan.X0 = MapPlan.ShipDoor.x;
            float zMin = float.MaxValue, zMax = float.MinValue, xMax = float.MinValue;
            foreach (var r in plan.Rooms) (zMin, zMax, xMax) = (Mathf.Min(zMin, r.Rect.yMin), Mathf.Max(zMax, r.Rect.yMax), Mathf.Max(xMax, r.Rect.xMax));
            plan.Z0 = zMin;
            plan.Columns = Mathf.CeilToInt((xMax - plan.X0) / MapPlan.Cell - 0.01f);
            plan.Rows = Mathf.CeilToInt((zMax - zMin) / MapPlan.Cell - 0.01f);
            plan.EntranceRow = Mathf.FloorToInt((MapPlan.ShipDoor.z - zMin) / MapPlan.Cell);
            MapDamage.Wear(plan);

            // the ways through
            PlanDoor Join(string a, string b, float x, float z, bool along, float width)
            {
                var at = P(x, z);
                var door = new PlanDoor { Id = plan.Doors.Count, A = index[a], B = b == null ? -1 : index[b], AlongZ = along, Width = width, Mid = new Vector3(at.x, 0f, at.y) };
                var flat = b == null || Room(a).Slope == null ? Room(a) : Room(b);
                if (b != null && Room(b).Slope == null && Room(b).Floor > flat.Floor) flat = Room(b);   // (the head of a ramp)
                door.Mid.y = flat.FloorAt(door.Mid);
                plan.Doors.Add(door);
                Room(a).DoorIds.Add(door.Id);
                if (b != null) Room(b).DoorIds.Add(door.Id);
                return door;
            }
            Join("Lobby", null, 0f, Middle, true, MapPlan.DoorWidth);   // the ship
            foreach (var w in ways)
            {
                var door = Join(w.A, w.B == "?" ? Beyond(w) : w.B, w.X, w.Z, w.Along, w.Width);
                door.Open = w.Open;
                door.Swing = random.NextDouble() < w.Swing;
                door.Double = w.Double;
                if (w.Bolt != null) door.BoltedFrom = index[w.Bolt];
            }
            foreach (var w in annexes)
            {
                if (w.Vault == null) continue;
                var vault = Room(w.Vault);
                var gate = plan.Doors[vault.DoorIds[0]];
                gate.Powered = vault.Powered = true;
                plan.PowerDoors.Add(gate);
            }
            // the ways that are not always there: one between two of the shops, and at least one hole
            // between the back rooms (they are dead ends otherwise)
            if (random.Next(2) == 0 && front.Side is { } side) Join(side.A, side.B, side.X, side.Z, side.Along, side.Width);
            var holes = new List<(string a, string b, float x, float z, bool along, WallTile tile)>();
            var first = random.Next(2);
            foreach (var wing in new[] { home, cellar })
            {
                if (wing.Hole is not { } h) continue;
                if (random.Next(3) != 0 && home.Hole != null && cellar.Hole != null && (first == 0) != (wing == home)) continue;
                holes.Add((h.A, h.B, h.X, h.Z, h.Along, wing.Breaks && random.Next(2) == 0 ? WallTile.Breach : WallTile.Crawl));
            }
            if (random.NextDouble() < 0.6 && front.Peep is { } peep) holes.Add((peep.A, peep.B, peep.X, peep.Z, peep.Along, WallTile.Peephole));
            foreach (var h in holes) if (h.tile == WallTile.Breach) Join(h.a, h.b, h.x, h.z, h.along, MapPlan.DoorWidth).Broken = true;

            Walls(plan, drawing);
            foreach (var h in holes)
            {
                var at = P(h.x, h.z);
                foreach (var s in plan.Segments)
                {
                    var v = new Vector3(at.x, s.From.y, at.y) - s.From;
                    var t = Vector3.Dot(v, s.Along);
                    if (t <= 0f || t >= s.Length || (v - s.Along * t).sqrMagnitude > 0.01f) continue;
                    var b = new PlanBreak { Tile = h.tile, A = s.A, B = s.B, From = s.From, Along = s.Along, Length = s.Length, At = t, Sides = 3, Wear = 2, Seed = random.Next() };
                    (b.Y, b.HalfWidth, b.HalfHeight) = h.tile switch
                    {
                        WallTile.Breach => (1.25f, MapPlan.DoorWidth / 2f, 1.25f),
                        WallTile.Crawl => (0.45f, 0.56f, 0.45f),
                        _ => (0.75f, 0.35f, 0.2f),
                    };
                    plan.Breaks.Add(b);
                    break;
                }
            }
            MapGenerator.Depths(plan);
            MapGenerator.Zones(plan);
            MapDamage.Walls(plan);
            return plan;
        }

        // The furniture of a room when the drawing is flipped over: north is south, and a turn goes the other way round.
        private static string[] Turn(string[] layout, bool flip)
        {
            if (!flip) return layout;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var turned = new string[layout.Length];
            for (var i = 0; i < layout.Length; i++)
            {
                var p = layout[i].Split(' ');
                float N(int k) => float.Parse(p[k], inv);
                if (p[0][0] == '@') { p[2] = (Middle * 2f - N(2)).ToString(inv); p[3] = (180f - N(3)).ToString(inv); }
                else if (p[1] is "n" or "s") p[1] = p[1] == "n" ? "s" : "n";
                else p[2] = (Middle * 2f - N(2)).ToString(inv);
                turned[i] = string.Join(" ", p);
            }
            return turned;
        }

        // Every wall of the drawing: the lines on the grid with a different room on either side, cut into stretches
        // with one doorway at most.
        private static void Walls(MapPlan plan, Drawing drawing)
        {
            var nx = Mathf.RoundToInt(plan.Columns * MapPlan.Cell / Step);
            var nz = Mathf.RoundToInt(plan.Rows * MapPlan.Cell / Step);
            var of = new int[nx + 2, nz + 2];
            for (var x = 0; x < nx + 2; x++)
                for (var z = 0; z < nz + 2; z++)
                    of[x, z] = plan.RoomAt(new Vector3(plan.X0 + (x - 0.5f) * Step, 0f, plan.Z0 + (z - 0.5f) * Step))?.Index ?? -1;
            for (var x = 1; x <= nx; x++)                                      // (the ship's cell has its own wall at x = 0)
                for (var z = 1; z <= nz + 1;)
                {
                    int a = of[x, z % (nz + 2)], b = of[x + 1, z % (nz + 2)], z0 = z;
                    while (z <= nz + 1 && of[x, z] == a && of[x + 1, z] == b) z++;
                    if (a != b) Stretches(plan, drawing, new Vector3(plan.X0 + x * Step, 0f, plan.Z0 + (z0 - 1) * Step), Vector3.forward, (z - z0) * Step, a, b);
                }
            for (var z = 0; z <= nz; z++)
                for (var x = 1; x <= nx + 1;)
                {
                    int a = of[x, z], b = of[x, z + 1], x0 = x;
                    while (x <= nx + 1 && of[x, z] == a && of[x, z + 1] == b) x++;
                    if (a != b) Stretches(plan, drawing, new Vector3(plan.X0 + (x0 - 1) * Step, 0f, plan.Z0 + z * Step), Vector3.right, (x - x0) * Step, a, b);
                }
        }

        private static void Stretches(MapPlan plan, Drawing drawing, Vector3 from, Vector3 along, float length, int a, int b)
        {
            PlanRoom ra = a >= 0 ? plan.Rooms[a] : null, rb = b >= 0 ? plan.Rooms[b] : null;
            from.y = Mathf.Min(ra?.Floor ?? float.MaxValue, rb?.Floor ?? float.MaxValue);
            var level = ra?.Slope == null && rb?.Slope == null && (ra == null || rb == null || ra.Floor == rb.Floor);
            var gaps = new List<(float from, float to)>();
            foreach (var d in plan.Doors)
            {
                if (d.B < 0) continue;
                var v = d.Mid - from;
                v.y = 0f;
                var t = Vector3.Dot(v, along);
                if (t > 0f && t < length && (v - along * t).sqrMagnitude < 0.01f) gaps.Add((t - d.Width / 2f, t + d.Width / 2f));
            }
            gaps.Sort((p, q) => p.from.CompareTo(q.from));
            var overlook = ra != null && rb != null && System.Array.Exists(drawing.Overlooks, o => (o.low, o.high) == (ra.Key, rb.Key) || (o.low, o.high) == (rb.Key, ra.Key));
            const float longest = 5.5f;
            var cuts = new List<float> { 0f };
            for (var i = 0; i <= gaps.Count; i++)
            {
                var end = i < gaps.Count ? gaps[i].from : length;
                // (a doorway keeps a stretch of its wall on either side; a long bare wall is cut up so that more than one
                // bit of it can be battered)
                while ((i == 0 || cuts[^1] >= gaps[i - 1].to) && end - cuts[^1] > longest + 2f) cuts.Add(cuts[^1] + longest);
                if (i < gaps.Count - 1) cuts.Add((gaps[i].to + gaps[i + 1].from) / 2f);
                else if (i == gaps.Count - 1 && length - gaps[i].to > longest) cuts.Add(gaps[i].to + 2f);
            }
            cuts.Add(length);
            for (var i = 0; i + 1 < cuts.Count; i++)
                if (cuts[i + 1] - cuts[i] > 0.01f)
                    plan.Segments.Add(new PlanSegment { A = a, B = b, From = from + along * cuts[i], Along = along, Length = cuts[i + 1] - cuts[i], Level = level && !overlook, Overlook = overlook });
        }
    }
}
