using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Map
{
    // Lays out a stage map (Docs/MAP_GENERATION.md) from a seed, the country and the difficulty level:
    //  1. a grid of 5 m cells east of the ship (bigger on higher levels), the ship's door opening onto cell
    //     (0, EntranceRow);
    //  2. tall 2x2 structure halls (mezzanine decks with stairs, a pit with bridges and an island) and merged
    //     double rooms, the rest single cells;
    //  3. corridors: a random walk from the entrance plus scattered cells, drawn as 2 m strips to their doorways;
    //  4. doorways: a random spanning tree from the entrance, plus extra loops;
    //  5. what every room is (the country's room recipes; leaves get bedrooms, baths and storerooms);
    //  6. side rooms split off some rooms behind a partition with its own doorway;
    //  7. holes in the floor (pit rooms) and broken corridors with a narrow bridge;
    //  8. wall tiles: how battered each part of the building is and which walls are cracked, chipped or broken
    //     through (MapDamage; the breaches one walks through come with the doorways of step 4).
    // Deterministic: the same inputs give the same plan on every peer.
    public static class MapGenerator
    {
        public static MapPlan Plan(MapLibrary library, int seed, MapCountry country, int level, SpecialStage special = SpecialStage.None, string wanted = null)
        {
            var plan = new MapPlan
            {
                Seed = seed,
                Country = country,
                Level = Mathf.Clamp(level, 1, 5),
                Stage = Mathf.Max(1, level),
                Special = special,
                Wanted = wanted,
                Def = library.Level(level),
                Theme = library.Theme(country),
            };
            if (DrawnMap.Of(plan) is { } drawing) return DrawnMap.Lay(plan, drawing);
            var random = new System.Random(Hash(seed, (int)country, level, 1));
            plan.Columns = Mathf.Max(2, plan.Def.Columns);
            plan.Rows = Mathf.Max(1, plan.Def.Rows);
            plan.EntranceRow = random.Next(plan.Rows);
            plan.X0 = MapPlan.ShipDoor.x;
            plan.Z0 = MapPlan.ShipDoor.z - MapPlan.Cell / 2f - plan.EntranceRow * MapPlan.Cell;
            plan.RoomOfCell = new int[plan.Columns, plan.Rows];
            for (var x = 0; x < plan.Columns; x++) for (var z = 0; z < plan.Rows; z++) plan.RoomOfCell[x, z] = -1;

            Blocks(plan, random);
            MapDamage.Wear(plan);
            Corridors(plan, random);
            Connect(plan, random);
            AssignAreas(plan, random);
            HomeCeilings(plan);
            SideRooms(plan, random); // (a side room shares its parent's ceiling)
            Structures(plan, random);
            Pits(plan, random);
            CorridorGaps(plan, random);
            PowerRooms(plan);
            Zones(plan);
            MapDamage.Walls(plan);
            return plan;
        }

        // ---------- power gates (v0.27) ----------

        // From stage 2 on, one or two dead-end rooms are shut behind a power gate. Only a room with a single doorway
        // counts, so nothing else on the map is ever cut off by one; what lies inside is a bonus on top of what the
        // stage needs (MapBuilder.Items). Its own random: the rest of a seed's map stays as it was.
        public const int PowerFromStage = 2;
        private static void PowerRooms(MapPlan plan)
        {
            if (plan.Stage < PowerFromStage) return;
            var random = new System.Random(Hash(plan.Seed, plan.Stage, 101, 0));
            var want = 1 + random.Next(2);
            for (var least = 2; least >= 1 && plan.PowerDoors.Count == 0; least--)
            {
                var options = new List<PlanRoom>();
                foreach (var r in plan.Rooms)
                    if (r.Depth >= least && r.Depth != int.MaxValue && LoneDoor(plan, r) != null) options.Add(r);
                Shuffle(options, random);
                foreach (var r in options)
                {
                    if (plan.PowerDoors.Count >= want) break;
                    var d = LoneDoor(plan, r);
                    d.Powered = true;
                    d.Swing = false;
                    plan.PowerDoors.Add(d);
                    r.Powered = true;
                    foreach (var side in plan.Rooms) if (side.Parent == r.Index) side.Powered = true;
                }
            }
        }

        // The one doorway of a room that could be shut without cutting anything off, or null.
        private static PlanDoor LoneDoor(MapPlan plan, PlanRoom r)
        {
            if (r.IsSide || r.Entrance || r.Corridor || r.Structure != StructureKind.None || r.Holes.Count > 0) return null;
            PlanDoor only = null;
            foreach (var id in r.DoorIds)
            {
                var d = plan.Doors[id];
                if (d.Inner) continue;
                if (only != null || d.B < 0 || d.Broken) return null;
                only = d;
            }
            return only;
        }

        // The map in two or three parts of about as many rooms, west to east.
        internal static void Zones(MapPlan plan)
        {
            var rooms = new List<PlanRoom>();
            foreach (var r in plan.Rooms) if (!r.IsSide) rooms.Add(r);
            rooms.Sort((a, b) => a.Rect.center.x != b.Rect.center.x ? a.Rect.center.x.CompareTo(b.Rect.center.x) : a.Index.CompareTo(b.Index));
            plan.Zones = plan.Level >= 3 ? 3 : 2;
            for (var i = 0; i < rooms.Count; i++) rooms[i].Zone = i * plan.Zones / rooms.Count;
            foreach (var r in plan.Rooms) if (r.IsSide) r.Zone = plan.Rooms[r.Parent].Zone;
        }

        // Homes have 3 m ceilings (the 4 m ones made the furniture look small next to a 1.25 m eye); shops,
        // offices, restaurants, storage, garages, corridors, the lobby and the tall halls keep theirs.
        // (Off only for before / after comparisons.)
        public static bool LowHomeCeilings = true;

        private static void HomeCeilings(MapPlan plan)
        {
            if (!LowHomeCeilings) return;
            const MapArea home = MapArea.Living | MapArea.Bedroom | MapArea.Kitchen | MapArea.Dining | MapArea.Bath;
            foreach (var room in plan.Rooms)
                if (!room.Corridor && !room.Entrance && room.Structure == StructureKind.None && (room.Area & home) != 0)
                    room.Height = MapPlan.HomeHeight;
        }

        public static int Hash(int a, int b, int c, int d)
        {
            unchecked
            {
                var h = 17;
                h = h * 31 + a;
                h = h * 31 + b;
                h = h * 31 + c;
                h = h * 31 + d;
                return h & 0x7fffffff;
            }
        }

        // ---------- 2. blocks ----------

        private static PlanRoom AddRoom(MapPlan plan, RectInt cells)
        {
            var room = new PlanRoom { Index = plan.Rooms.Count, Cells = cells };
            room.Rect = new Rect(plan.X0 + cells.x * MapPlan.Cell, plan.Z0 + cells.y * MapPlan.Cell, cells.width * MapPlan.Cell, cells.height * MapPlan.Cell);
            plan.Rooms.Add(room);
            for (var x = cells.xMin; x < cells.xMax; x++)
                for (var z = cells.yMin; z < cells.yMax; z++) plan.RoomOfCell[x, z] = room.Index;
            return room;
        }

        private static bool Free(MapPlan plan, RectInt cells)
        {
            if (cells.xMin < 0 || cells.yMin < 0 || cells.xMax > plan.Columns || cells.yMax > plan.Rows) return false;
            for (var x = cells.xMin; x < cells.xMax; x++)
                for (var z = cells.yMin; z < cells.yMax; z++)
                    if (plan.RoomOfCell[x, z] >= 0) return false;
            return true;
        }

        private static void Blocks(MapPlan plan, System.Random random)
        {
            // the entrance cell is a lobby of its own
            var lobby = AddRoom(plan, new RectInt(0, plan.EntranceRow, 1, 1));
            lobby.Entrance = true;
            plan.EntranceRoom = lobby.Index;

            // tall halls (3x3 cells = 15 m), never touching the lobby's column
            const int n = MapPlan.StructureCells;
            for (var s = 0; s < plan.Def.Structures; s++)
            {
                for (var attempt = 0; attempt < 30; attempt++)
                {
                    var cells = new RectInt(1 + random.Next(Mathf.Max(1, plan.Columns - n)), random.Next(Mathf.Max(1, plan.Rows - n + 1)), n, n);
                    if (!Free(plan, cells)) continue;
                    var hall = AddRoom(plan, cells);
                    hall.Structure = s % 2 == 0 && plan.Level >= 4 ? StructureKind.PitHall : StructureKind.Mezzanine;
                    if (plan.Level >= 5 && s > 0) hall.Structure = StructureKind.PitHall;
                    hall.Height = MapPlan.TallHeight;
                    break;
                }
            }

            // merged double rooms
            for (var b = 0; b < plan.Def.BigRooms; b++)
            {
                for (var attempt = 0; attempt < 30; attempt++)
                {
                    var wide = random.Next(2) == 0;
                    var cells = new RectInt(random.Next(plan.Columns), random.Next(plan.Rows), wide ? 2 : 1, wide ? 1 : 2);
                    if (!Free(plan, cells)) continue;
                    AddRoom(plan, cells);
                    break;
                }
            }

            for (var x = 0; x < plan.Columns; x++)
                for (var z = 0; z < plan.Rows; z++)
                    if (plan.RoomOfCell[x, z] < 0) AddRoom(plan, new RectInt(x, z, 1, 1));
        }

        // ---------- 3. corridors ----------

        private static void Corridors(MapPlan plan, System.Random random)
        {
            var target = Mathf.RoundToInt(plan.Columns * plan.Rows * plan.Def.CorridorShare);
            var count = 0;
            // a winding spine from the lobby towards the far side
            var x = 1;
            var z = plan.EntranceRow;
            for (var step = 0; step < plan.Columns * 2 && count < target; step++)
            {
                if (x >= plan.Columns) break;
                var room = plan.Rooms[plan.RoomOfCell[x, z]];
                if (room.CellCount == 1 && !room.Entrance && !room.Corridor) { room.Corridor = true; count++; }
                var r = random.Next(4);
                if (r == 0 && z > 0) z--;
                else if (r == 1 && z < plan.Rows - 1) z++;
                else x++;
            }
            // and a few loose ones
            for (var attempt = 0; attempt < 40 && count < target; attempt++)
            {
                var room = plan.Rooms[random.Next(plan.Rooms.Count)];
                if (room.CellCount != 1 || room.Entrance || room.Corridor) continue;
                room.Corridor = true;
                count++;
            }
            foreach (var room in plan.Rooms) if (room.Corridor) room.Area = MapArea.Hall;
        }

        // ---------- 4. doorways ----------

        private struct Edge
        {
            public int A, B;
            public int CellX, CellZ;   // the cell on A's side
            public bool East;          // edge to the east (true) or north (false) of that cell
        }

        private static List<Edge> AllEdges(MapPlan plan)
        {
            var edges = new List<Edge>();
            for (var x = 0; x < plan.Columns; x++)
                for (var z = 0; z < plan.Rows; z++)
                {
                    var a = plan.RoomOfCell[x, z];
                    if (x + 1 < plan.Columns && plan.RoomOfCell[x + 1, z] != a) edges.Add(new Edge { A = a, B = plan.RoomOfCell[x + 1, z], CellX = x, CellZ = z, East = true });
                    if (z + 1 < plan.Rows && plan.RoomOfCell[x, z + 1] != a) edges.Add(new Edge { A = a, B = plan.RoomOfCell[x, z + 1], CellX = x, CellZ = z, East = false });
                }
            return edges;
        }

        private static void AddDoor(MapPlan plan, Edge e)
        {
            var cell = plan.CellRect(e.CellX, e.CellZ);
            var door = new PlanDoor
            {
                Id = plan.Doors.Count,
                A = e.A,
                B = e.B,
                AlongZ = e.East,
                Mid = e.East ? new Vector3(cell.xMax, 0f, cell.center.y) : new Vector3(cell.center.x, 0f, cell.yMax),
            };
            plan.Doors.Add(door);
            plan.Rooms[e.A].DoorIds.Add(door.Id);
            plan.Rooms[e.B].DoorIds.Add(door.Id);
        }

        private static bool Connected(MapPlan plan, int a, int b)
        {
            foreach (var id in plan.Rooms[a].DoorIds)
            {
                var d = plan.Doors[id];
                if ((d.A == a && d.B == b) || (d.A == b && d.B == a)) return true;
            }
            return false;
        }

        private static void Connect(MapPlan plan, System.Random random)
        {
            // the ship's door into the lobby
            var shipDoor = new PlanDoor { Id = 0, A = plan.EntranceRoom, B = -1, AlongZ = true, Mid = MapPlan.ShipDoor };
            plan.Doors.Add(shipDoor);
            plan.Rooms[plan.EntranceRoom].DoorIds.Add(0);

            var edges = AllEdges(plan);
            // randomised Prim from the lobby; corridors like to link up (so the spine reads as a hallway)
            var inTree = new HashSet<int> { plan.EntranceRoom };
            var used = new HashSet<int>();
            while (inTree.Count < plan.Rooms.Count)
            {
                var options = new List<int>();
                var weights = new List<float>();
                for (var i = 0; i < edges.Count; i++)
                {
                    var e = edges[i];
                    if (inTree.Contains(e.A) == inTree.Contains(e.B)) continue;
                    var newRoom = plan.Rooms[inTree.Contains(e.A) ? e.B : e.A];
                    var oldRoom = plan.Rooms[inTree.Contains(e.A) ? e.A : e.B];
                    var w = 1f;
                    if (oldRoom.Corridor || oldRoom.Entrance) w += 2f;
                    if (newRoom.Corridor) w += 1.5f;
                    options.Add(i);
                    weights.Add(w);
                }
                if (options.Count == 0) break; // (cannot happen on a full grid)
                var pick = options[Pick(weights, random)];
                used.Add(pick);
                AddDoor(plan, edges[pick]);
                inTree.Add(edges[pick].A);
                inTree.Add(edges[pick].B);
            }
            // loops: extra doorways between rooms not linked yet
            var extra = plan.Def.ExtraLoops;
            for (var attempt = 0; attempt < 60 && extra > 0; attempt++)
            {
                var i = random.Next(edges.Count);
                if (used.Contains(i)) continue;
                var e = edges[i];
                if (Connected(plan, e.A, e.B)) continue;
                used.Add(i);
                AddDoor(plan, e);
                extra--;
            }
            MapDamage.Breaches(plan);
            Depths(plan);
            // swing doors in some doorways (never the ship's)
            foreach (var d in plan.Doors)
            {
                if (d.B < 0) continue;
                d.Swing = random.NextDouble() < plan.Def.DoorChance && !d.Broken;
                d.Double = random.Next(2) == 0;
            }
        }

        // Depth from the lobby (breadth first).
        internal static void Depths(MapPlan plan)
        {
            foreach (var r in plan.Rooms) r.Depth = int.MaxValue;
            var queue = new Queue<int>();
            plan.Rooms[plan.EntranceRoom].Depth = 0;
            queue.Enqueue(plan.EntranceRoom);
            while (queue.Count > 0)
            {
                var r = plan.Rooms[queue.Dequeue()];
                foreach (var id in r.DoorIds)
                {
                    var d = plan.Doors[id];
                    var other = d.A == r.Index ? d.B : d.A;
                    if (other < 0 || plan.Rooms[other].Depth != int.MaxValue) continue;
                    plan.Rooms[other].Depth = r.Depth + 1;
                    queue.Enqueue(other);
                }
            }
        }

        public static int Pick(List<float> weights, System.Random random)
        {
            var total = 0f;
            foreach (var w in weights) total += Mathf.Max(0f, w);
            if (total <= 0f) return random.Next(weights.Count);
            var roll = (float)random.NextDouble() * total;
            for (var i = 0; i < weights.Count; i++)
            {
                roll -= Mathf.Max(0f, weights[i]);
                if (roll <= 0f) return i;
            }
            return weights.Count - 1;
        }

        // ---------- 5. room kinds ----------

        private static void AssignAreas(MapPlan plan, System.Random random)
        {
            var recipes = new List<RoomRecipe>();
            if (plan.Theme != null)
                foreach (var r in plan.Theme.Rooms)
                    if (r != null && r.MinLevel <= plan.Level) recipes.Add(r);
            var counts = new Dictionary<MapArea, int>();
            // every map has at least one kitchen and one living room if the country has them; the rest by weight
            var order = new List<PlanRoom>();
            foreach (var r in plan.Rooms) if (!r.Corridor && !r.Entrance) order.Add(r);
            Shuffle(order, random);
            // big and tall rooms first: they pick the "Big" recipes
            order.Sort((a, b) => b.CellCount.CompareTo(a.CellCount));
            var mustAreas = new List<MapArea> { MapArea.Kitchen, MapArea.Living };
            foreach (var room in order)
            {
                RoomRecipe pick = null;
                foreach (var must in mustAreas)
                {
                    if (counts.ContainsKey(must) || room.CellCount > 1) continue;
                    // (a country may have several kinds of living room: a house, a mansion)
                    var kinds = recipes.FindAll(r => r.Area == must);
                    if (kinds.Count > 0) pick = kinds[kinds.Count > 1 ? random.Next(kinds.Count) : 0];
                    if (pick != null) break;
                }
                if (pick == null && recipes.Count > 0)
                {
                    var weights = new List<float>();
                    foreach (var r in recipes)
                    {
                        var w = r.Weight;
                        if (room.CellCount > 1) w *= r.Big ? 4f : 0.3f;
                        else if (r.Big) w *= 0.4f;
                        // dead ends (one doorway) are bedrooms, baths and storerooms - the "loot rooms"
                        if (room.DoorIds.Count == 1 && (r.Area & (MapArea.Bedroom | MapArea.Bath | MapArea.Storage)) != 0) w *= 2f;
                        if (counts.TryGetValue(r.Area, out var n)) w /= 1f + n * 1.5f; // variety
                        if (room.Structure != StructureKind.None && (r.Area & (MapArea.Storage | MapArea.Workshop | MapArea.Shop | MapArea.Utility)) == 0) w *= 0.15f;
                        // a whole cell is too big for a toilet: baths only come as small rooms off another
                        // room (SideRooms), with their fittings close together (2026-12-06)
                        if (r.Area == MapArea.Bath) w = 0f;
                        // rooms that belong together lie side by side
                        foreach (var id in room.DoorIds)
                        {
                            var d = plan.Doors[id];
                            var other = d.A == room.Index ? d.B : d.A;
                            if (other >= 0 && plan.Rooms[other].Recipe != null) w *= MapDamage.Fit(r.Area, plan.Rooms[other].Area);
                        }
                        weights.Add(w);
                    }
                    pick = recipes[Pick(weights, random)];
                }
                if (pick == null) { room.Area = MapArea.Storage; continue; }
                room.Recipe = pick;
                room.Area = pick.Area;
                counts[pick.Area] = counts.TryGetValue(pick.Area, out var c) ? c + 1 : 1;
            }
            var lobbyRecipe = plan.Theme?.Recipe(MapArea.Hall);
            foreach (var room in plan.Rooms)
                if (room.Corridor || room.Entrance) { room.Area = MapArea.Hall; room.Recipe = lobbyRecipe; }
        }

        public static void Shuffle<T>(IList<T> list, System.Random random)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // ---------- 6. side rooms ----------

        // Some single-cell rooms get a small room split off along a wall that has no doorway, behind a partition
        // with a 2 m doorway: a pantry behind the kitchen, a filing room behind the office, and every bath: a
        // toilet off a bedroom, an office, a restaurant or a shop. Small rooms with one way in are where things
        // pile up. A bath takes only one end of the strip (BathLength), so its fittings stand close together;
        // the rest of the strip is a closet with its own doorway, or walled off (2026-12-06).
        public const float SideDepth = 1.3f;   // < (Cell - DoorWidth) / 2: the partition meets solid wall
        public const float BathLength = 2.4f;

        private static void SideRooms(MapPlan plan, System.Random random)
        {
            var hasBath = plan.Theme?.Recipe(MapArea.Bath) != null;
            var baths = 0;
            var count = plan.Rooms.Count;
            for (var i = 0; i < count; i++)
            {
                var room = plan.Rooms[i];
                if (room.Corridor || room.Entrance || room.Structure != StructureKind.None || room.CellCount != 1) continue;
                // (a kitchen run or a TV + sofa set does not fit what is left of a 5 m cell, so not off those)
                const MapArea hosts = MapArea.Bedroom | MapArea.Office | MapArea.Workshop | MapArea.Dining | MapArea.Shop;
                if ((room.Area & hosts) == 0) continue;
                var bathHost = hasBath && (room.Area & (MapArea.Bedroom | MapArea.Office | MapArea.Dining | MapArea.Shop)) != 0;
                // the first bath of a map comes more readily (a map without a single toilet would be odd)
                if (random.NextDouble() > (bathHost && baths == 0 ? 0.65 : 0.3)) continue;
                var area = room.Area switch
                {
                    MapArea.Bedroom => random.Next(5) < 3 ? MapArea.Bath : MapArea.Storage,
                    MapArea.Office => random.Next(2) == 0 ? MapArea.Bath : MapArea.Storage,
                    MapArea.Dining or MapArea.Shop => MapArea.Bath,
                    _ => MapArea.Storage,
                };
                if (area == MapArea.Bath && !hasBath) area = MapArea.Storage;
                var bathAtStart = random.Next(2) == 0;
                var closet = random.Next(2) == 0;
                var doorRoll = (float)random.NextDouble();
                var sides = new List<int> { 0, 1, 2, 3 }; // west, east, south, north
                Shuffle(sides, random);
                foreach (var side in sides)
                {
                    if (HasDoorOnSide(plan, room, side)) continue;
                    // SideDepth: the partition must meet solid wall. A doorway in the walls it runs into sits at the
                    // cell's middle (1.5 m from the corner on a 5 m cell); a deeper partition split that doorway and
                    // left a 35 cm see-through slit between the jamb and the partition.
                    const float depth = SideDepth;
                    var r = room.Rect;
                    Rect sideRect;
                    PlanWall wall;
                    switch (side)
                    {
                        case 0: sideRect = new Rect(r.xMin, r.yMin, depth, r.height); wall = new PlanWall { A = new Vector3(r.xMin + depth, 0f, r.yMin), B = new Vector3(r.xMin + depth, 0f, r.yMax) }; break;
                        case 1: sideRect = new Rect(r.xMax - depth, r.yMin, depth, r.height); wall = new PlanWall { A = new Vector3(r.xMax - depth, 0f, r.yMin), B = new Vector3(r.xMax - depth, 0f, r.yMax) }; break;
                        case 2: sideRect = new Rect(r.xMin, r.yMin, r.width, depth); wall = new PlanWall { A = new Vector3(r.xMin, 0f, r.yMin + depth), B = new Vector3(r.xMax, 0f, r.yMin + depth) }; break;
                        default: sideRect = new Rect(r.xMin, r.yMax - depth, r.width, depth); wall = new PlanWall { A = new Vector3(r.xMin, 0f, r.yMax - depth), B = new Vector3(r.xMax, 0f, r.yMax - depth) }; break;
                    }
                    // and never across any doorway of the room's other walls (the strip plus the partition's width)
                    var strip = new Rect(sideRect.xMin - 0.3f, sideRect.yMin - 0.3f, sideRect.width + 0.6f, sideRect.height + 0.6f);
                    var crosses = false;
                    foreach (var id in room.DoorIds)
                    {
                        var d = plan.Doors[id];
                        var half = d.Width / 2f;
                        var opening = d.AlongZ ? new Rect(d.Mid.x - 0.3f, d.Mid.z - half, 0.6f, d.Width) : new Rect(d.Mid.x - half, d.Mid.z - 0.3f, d.Width, 0.6f);
                        if (opening.Overlaps(strip)) { crosses = true; break; }
                    }
                    if (crosses) continue;
                    var length = Vector3.Distance(wall.A, wall.B);
                    var dir = (wall.B - wall.A).normalized;
                    var alongZ = Mathf.Abs(dir.z) > 0.5f;
                    // a piece of the strip from `from` to `to` metres along the partition
                    Rect Piece(float from, float to) => side < 2
                        ? new Rect(sideRect.xMin, sideRect.yMin + from, sideRect.width, to - from)
                        : new Rect(sideRect.xMin + from, sideRect.yMin, to - from, sideRect.height);
                    PlanRoom Split(Rect rect, MapArea kind)
                    {
                        var sideRoom = new PlanRoom
                        {
                            Index = plan.Rooms.Count,
                            Cells = room.Cells,
                            Rect = rect,
                            Parent = room.Index,
                            Depth = room.Depth + 1,
                            Height = room.Height,
                            Area = kind,
                            Recipe = plan.Theme?.Recipe(kind),
                        };
                        if (sideRoom.Recipe == null) sideRoom.Area = MapArea.Storage;
                        sideRoom.Recipe ??= plan.Theme?.Recipe(MapArea.Storage);
                        plan.Rooms.Add(sideRoom);
                        return sideRoom;
                    }
                    // a stretch of the partition from `from` to `to`, its doorway (if any) into `into` at `doorAt`
                    void Stretch(float from, float to, PlanRoom into, float doorAt)
                    {
                        var piece = new PlanWall { A = wall.A + dir * from, B = wall.A + dir * to };
                        if (into == null) { piece.DoorAt = -1f; room.Partitions.Add(piece); return; }
                        piece.DoorWidth = MapPlan.InnerDoorWidth;
                        piece.DoorAt = doorAt - from;
                        room.Partitions.Add(piece);
                        var door = new PlanDoor
                        {
                            Id = plan.Doors.Count,
                            A = room.Index,
                            B = into.Index,
                            AlongZ = alongZ,
                            Mid = wall.A + dir * doorAt,
                            Width = MapPlan.InnerDoorWidth,
                            Inner = true,
                        };
                        plan.Doors.Add(door);
                        room.DoorIds.Add(door.Id);
                        into.DoorIds.Add(door.Id);
                    }
                    var doorHalf = MapPlan.InnerDoorWidth / 2f;
                    if (area == MapArea.Bath)
                    {
                        // the bath at one end of the strip; a wall across the strip closes it off from the rest
                        var b0 = bathAtStart ? 0f : length - BathLength;
                        var b1 = b0 + BathLength;
                        var bath = Split(Piece(b0, b1), MapArea.Bath);
                        // the doorway near one end, so the toilet and the basin have the other end to themselves
                        var bathDoor = doorRoll < 0.5f ? b0 + doorHalf + 0.25f : b1 - doorHalf - 0.25f;
                        var o0 = bathAtStart ? b1 : 0f;
                        var o1 = bathAtStart ? length : b0;
                        var rest = closet ? Split(Piece(o0, o1), MapArea.Storage) : null;
                        var restDoor = (o0 + o1) / 2f;
                        if (bathAtStart) { Stretch(b0, b1, bath, bathDoor); Stretch(o0, o1, rest, restDoor); }
                        else { Stretch(o0, o1, rest, restDoor); Stretch(b0, b1, bath, bathDoor); }
                        var cut = wall.A + dir * (bathAtStart ? b1 : b0);
                        var across = side switch { 0 => Vector3.left, 1 => Vector3.right, 2 => Vector3.back, _ => Vector3.forward };
                        bath.Partitions.Add(new PlanWall { A = cut, B = cut + across * depth, DoorAt = -1f });
                        baths++;
                    }
                    else Stretch(0f, length, Split(sideRect, area), length * (0.3f + 0.4f * doorRoll));
                    // the main room shrinks to what is left
                    room.Rect = side switch
                    {
                        0 => new Rect(r.xMin + depth, r.yMin, r.width - depth, r.height),
                        1 => new Rect(r.xMin, r.yMin, r.width - depth, r.height),
                        2 => new Rect(r.xMin, r.yMin + depth, r.width, r.height - depth),
                        _ => new Rect(r.xMin, r.yMin, r.width, r.height - depth),
                    };
                    break;
                }
            }
        }

        private static bool HasDoorOnSide(MapPlan plan, PlanRoom room, int side)
        {
            var r = room.Rect;
            foreach (var id in room.DoorIds)
            {
                var m = plan.Doors[id].Mid;
                switch (side)
                {
                    case 0: if (Mathf.Abs(m.x - r.xMin) < 0.5f) return true; break;
                    case 1: if (Mathf.Abs(m.x - r.xMax) < 0.5f) return true; break;
                    case 2: if (Mathf.Abs(m.z - r.yMin) < 0.5f) return true; break;
                    default: if (Mathf.Abs(m.z - r.yMax) < 0.5f) return true; break;
                }
            }
            return false;
        }

        // Rectangles kept clear in front of a room's doorways (1.6 m deep, the doorway plus 0.6 m each side).
        public static List<Rect> DoorApproaches(MapPlan plan, PlanRoom room, float depth = 1.6f)
        {
            var list = new List<Rect>();
            foreach (var id in room.DoorIds)
            {
                var d = plan.Doors[id];
                var into = d.Into(room);
                var half = d.Width / 2f + 0.6f;
                var reach = depth;
                // inside a small side room (a bath, a closet) only a step in from its doorway is kept clear: the
                // full depth would leave nowhere for its fittings
                if (d.Inner && room.IsSide) { half = d.Width / 2f + 0.15f; reach = Mathf.Min(depth, 1.1f); }
                var a = d.Mid;
                var b = d.Mid + into * reach;
                var min = Vector3.Min(a, b);
                var max = Vector3.Max(a, b);
                if (d.AlongZ) list.Add(Rect.MinMaxRect(min.x, d.Mid.z - half, max.x, d.Mid.z + half));
                else list.Add(Rect.MinMaxRect(d.Mid.x - half, min.z, d.Mid.x + half, max.z));
            }
            return list;
        }

        private static bool Overlaps(Rect r, List<Rect> rects)
        {
            foreach (var o in rects) if (r.Overlaps(o)) return true;
            return false;
        }

        // ---------- structures ----------

        private static void Structures(MapPlan plan, System.Random random)
        {
            foreach (var room in plan.Rooms)
            {
                if (room.Structure == StructureKind.None) continue;
                var r = room.Rect;
                var approaches = DoorApproaches(plan, room, 2f);
                if (room.Structure == StructureKind.PitHall)
                {
                    // a pit through the middle, a walkway around it, an island with a bridge or two, and a
                    // bridge straight across
                    const float ring = 4.6f; // wide enough for a deck (3 m) and a walkway beside it
                    var pit = Rect.MinMaxRect(r.xMin + ring, r.yMin + ring, r.xMax - ring, r.yMax - ring);
                    var island = new Rect(pit.center.x - 1.2f, pit.center.y - 1.2f, 2.4f, 2.4f);
                    var bridgeAlongX = random.Next(2) == 0;
                    var bridges = new List<Rect>();
                    if (bridgeAlongX) bridges.Add(new Rect(pit.xMin - 0.2f, island.center.y - 0.8f, pit.width + 0.4f, 1.6f));
                    else bridges.Add(new Rect(island.center.x - 0.8f, pit.yMin - 0.2f, 1.6f, pit.height + 0.4f));
                    // a second bridge from one side only (a dead end to the island from the other way)
                    if (bridgeAlongX) bridges.Add(new Rect(island.center.x - 0.8f, pit.yMin - 0.2f, 1.6f, island.yMin - pit.yMin + 0.4f));
                    else bridges.Add(new Rect(pit.xMin - 0.2f, island.center.y - 0.8f, island.xMin - pit.xMin + 0.4f, 1.6f));
                    room.Holes.AddRange(Subtract(pit, island));
                    room.Bridges.AddRange(bridges);
                }
                // decks along two walls; the first stops short of one end, where a straight ramp of stairs runs
                // up along the wall onto it (the first layout that keeps every doorway approach clear)
                const float deckDepth = 3f;
                var rampLength = MapPlan.DeckHeight / Mathf.Tan(30f * Mathf.Deg2Rad); // ~6.2 m at 30 degrees
                var sides = new List<int> { 0, 1, 2, 3 };
                Shuffle(sides, random);
                // 5 m cells put a doorway in the middle of every cell edge, so a ramp starting right at the far
                // wall usually lands in a doorway's approach: if no side works, the ramp's foot moves 2.4 m in
                var tries = new List<(int first, float foot)>();
                foreach (var s in sides) tries.Add((s, 0.4f));
                foreach (var s in sides) tries.Add((s, 2.4f));
                foreach (var (first, foot) in tries)
                {
                    var second = first < 2 ? 2 + random.Next(2) : random.Next(2);
                    // the first deck runs along its wall from the second deck's end and stops rampLength + 0.4 m
                    // short of the far wall; the ramp fills that end, climbing towards the deck
                    var full = DeckRect(r, first, deckDepth);
                    Rect deckA;
                    PlanRamp ramp;
                    const float width = 1.8f;
                    var cut = rampLength + foot;
                    if (first < 2)
                    {
                        var x = full.center.x;
                        var openNorth = second == 2; // the second deck is at the south end, the ramp at the north
                        deckA = openNorth ? Rect.MinMaxRect(full.xMin, full.yMin, full.xMax, full.yMax - cut) : Rect.MinMaxRect(full.xMin, full.yMin + cut, full.xMax, full.yMax);
                        var bottom = new Vector3(x, 0f, openNorth ? r.yMax - foot : r.yMin + foot);
                        var dir = openNorth ? Vector3.back : Vector3.forward;
                        ramp = new PlanRamp { Bottom = bottom, Direction = dir, Width = width, Length = rampLength, Rise = MapPlan.DeckHeight };
                    }
                    else
                    {
                        var z = full.center.y;
                        var openEast = second == 0;
                        deckA = openEast ? Rect.MinMaxRect(full.xMin, full.yMin, full.xMax - cut, full.yMax) : Rect.MinMaxRect(full.xMin + cut, full.yMin, full.xMax, full.yMax);
                        var bottom = new Vector3(openEast ? r.xMax - foot : r.xMin + foot, 0f, z);
                        var dir = openEast ? Vector3.left : Vector3.right;
                        ramp = new PlanRamp { Bottom = bottom, Direction = dir, Width = width, Length = rampLength, Rise = MapPlan.DeckHeight };
                    }
                    // the second deck, minus the corner the first one already covers
                    var deckB = DeckRect(r, second, deckDepth);
                    var parts = Subtract(deckB, full);
                    if (parts.Count == 0) continue;
                    deckB = parts[0];
                    var rampRect = RampRect(ramp);
                    if (Overlaps(rampRect, approaches)) continue;
                    var blocked = false;
                    foreach (var hole in room.Holes) if (hole.Overlaps(rampRect)) blocked = true;
                    if (blocked) continue;
                    var sidesA = InnerSides(r, deckA);
                    // no railing where the ramp arrives (the deck's cut end)
                    if (first < 2) sidesA[second == 2 ? 3 : 2] = false;
                    else sidesA[second == 0 ? 1 : 0] = false;
                    var sidesB = InnerSides(r, deckB);
                    // the two decks meet: no railing on that join
                    sidesB[first] = false;
                    room.Decks.Add(new PlanDeck { Rect = deckA, Top = MapPlan.DeckHeight, RailSides = sidesA, Gaps = RailGaps(deckA, sidesA, random, plan.Level) });
                    room.Decks.Add(new PlanDeck { Rect = deckB, Top = MapPlan.DeckHeight, RailSides = sidesB, Gaps = RailGaps(deckB, sidesB, random, plan.Level) });
                    // room to walk on at the foot when it starts right at a wall: a little steeper (33 degrees), same top
                    if (foot < 1f) { ramp.Bottom += ramp.Direction * 0.8f; ramp.Length -= 0.8f; }
                    room.Ramps.Add(ramp);
                    break;
                }
            }
        }

        private static Rect DeckRect(Rect r, int side, float depth) => side switch
        {
            0 => new Rect(r.xMin, r.yMin, depth, r.height),
            1 => new Rect(r.xMax - depth, r.yMin, depth, r.height),
            2 => new Rect(r.xMin, r.yMin, r.width, depth),
            _ => new Rect(r.xMin, r.yMax - depth, r.width, depth),
        };

        // The floor in front of a gangway and beside its low end, where everybody steps on: no furniture there.
        public static Rect RampFoot(PlanRamp ramp)
        {
            var side = Vector3.Cross(Vector3.up, ramp.Direction) * (ramp.Width / 2f + 1.3f);
            var a = ramp.Bottom - ramp.Direction * 1.2f;
            var b = ramp.Bottom + ramp.Direction * 0.6f;
            var min = Vector3.Min(Vector3.Min(a + side, a - side), Vector3.Min(b + side, b - side));
            var max = Vector3.Max(Vector3.Max(a + side, a - side), Vector3.Max(b + side, b - side));
            return Rect.MinMaxRect(min.x, min.z, max.x, max.z);
        }

        public static Rect RampRect(PlanRamp ramp)
        {
            var a = ramp.Bottom;
            var b = ramp.Bottom + ramp.Direction * ramp.Length;
            var side = Vector3.Cross(Vector3.up, ramp.Direction) * (ramp.Width / 2f + 0.3f);
            var min = Vector3.Min(Vector3.Min(a + side, a - side), Vector3.Min(b + side, b - side));
            var max = Vector3.Max(Vector3.Max(a + side, a - side), Vector3.Max(b + side, b - side));
            return Rect.MinMaxRect(min.x, min.z, max.x, max.z);
        }

        private static bool[] InnerSides(Rect room, Rect deck)
        {
            return new[]
            {
                deck.xMin > room.xMin + 0.1f,
                deck.xMax < room.xMax - 0.1f,
                deck.yMin > room.yMin + 0.1f,
                deck.yMax < room.yMax - 0.1f,
            };
        }

        // Missing railing: a few metres along the inner edges (more on higher levels).
        private static List<Rect> RailGaps(Rect deck, bool[] sides, System.Random random, int level)
        {
            var gaps = new List<Rect>();
            var count = 1 + level / 2;
            for (var i = 0; i < count; i++)
            {
                var side = random.Next(4);
                if (!sides[side]) continue;
                var len = 1.5f + (float)random.NextDouble() * 2f;
                if (side < 2)
                {
                    var x = side == 0 ? deck.xMin : deck.xMax;
                    var z = Mathf.Lerp(deck.yMin + 1f, deck.yMax - 1f - len, (float)random.NextDouble());
                    gaps.Add(new Rect(x - 0.3f, z, 0.6f, len));
                }
                else
                {
                    var z = side == 2 ? deck.yMin : deck.yMax;
                    var x = Mathf.Lerp(deck.xMin + 1f, deck.xMax - 1f - len, (float)random.NextDouble());
                    gaps.Add(new Rect(x, z - 0.3f, len, 0.6f));
                }
            }
            return gaps;
        }

        // `outer` minus `inner` as up to four rectangles.
        public static List<Rect> Subtract(Rect outer, Rect inner)
        {
            var list = new List<Rect>();
            if (!outer.Overlaps(inner)) { list.Add(outer); return list; }
            var i = Rect.MinMaxRect(Mathf.Max(outer.xMin, inner.xMin), Mathf.Max(outer.yMin, inner.yMin), Mathf.Min(outer.xMax, inner.xMax), Mathf.Min(outer.yMax, inner.yMax));
            if (i.yMin > outer.yMin) list.Add(Rect.MinMaxRect(outer.xMin, outer.yMin, outer.xMax, i.yMin));
            if (i.yMax < outer.yMax) list.Add(Rect.MinMaxRect(outer.xMin, i.yMax, outer.xMax, outer.yMax));
            if (i.xMin > outer.xMin) list.Add(Rect.MinMaxRect(outer.xMin, i.yMin, i.xMin, i.yMax));
            if (i.xMax < outer.xMax) list.Add(Rect.MinMaxRect(i.xMax, i.yMin, outer.xMax, i.yMax));
            return list;
        }

        // ---------- 7. pits ----------

        // Holes in the floor of ordinary rooms: one or two rectangles kept away from the walls, so a walkway goes round
        // them and every doorway approach stays whole. Along a wall with a doorway the walkway is wide enough for a
        // creature (1 m wide) and not only for a mole: a narrow one all round cut the map in two for them. Falling in
        // is death.
        private const float LedgeAtDoors = 1.7f, LedgeElsewhere = 1.2f;
        private static void Pits(MapPlan plan, System.Random random)
        {
            var candidates = new List<PlanRoom>();
            foreach (var r in plan.Rooms)
                if (!r.Entrance && !r.Corridor && !r.IsSide && r.Structure == StructureKind.None && r.Depth >= 1) candidates.Add(r);
            Shuffle(candidates, random);
            // storerooms, workshops and utility rooms go first: a collapsed floor reads best there
            candidates.Sort((a, b) => Rank(b).CompareTo(Rank(a)));
            var placed = 0;
            foreach (var room in candidates)
            {
                if (placed >= plan.Def.PitRooms) break;
                var r = room.Rect;
                float left = LedgeElsewhere, right = LedgeElsewhere, near = LedgeElsewhere, far = LedgeElsewhere;
                foreach (var id in room.DoorIds)
                {
                    var m = plan.Doors[id].Mid;
                    if (plan.Doors[id].AlongZ) { if (m.x < r.center.x) left = LedgeAtDoors; else right = LedgeAtDoors; }
                    else if (m.z < r.center.y) near = LedgeAtDoors; else far = LedgeAtDoors;
                }
                // doorways in two opposite walls only: one of the other two walls joins them
                bool wideX = left == LedgeAtDoors && right == LedgeAtDoors, wideZ = near == LedgeAtDoors && far == LedgeAtDoors;
                if (wideX && near < LedgeAtDoors && far < LedgeAtDoors) near = LedgeAtDoors;
                if (wideZ && left < LedgeAtDoors && right < LedgeAtDoors) left = LedgeAtDoors;
                var inner = Rect.MinMaxRect(r.xMin + left, r.yMin + near, r.xMax - right, r.yMax - far);
                if (inner.width < 1.5f || inner.height < 1.5f) continue;
                var w = Mathf.Lerp(1.4f, inner.width, 0.35f + 0.5f * (float)random.NextDouble());
                var d = Mathf.Lerp(1.4f, inner.height, 0.35f + 0.5f * (float)random.NextDouble());
                var x = Mathf.Lerp(inner.xMin, inner.xMax - w, (float)random.NextDouble());
                var z = Mathf.Lerp(inner.yMin, inner.yMax - d, (float)random.NextDouble());
                room.Holes.Add(new Rect(x, z, w, d));
                if (plan.Level >= 3 && random.Next(2) == 0)
                {
                    // a second, overlapping piece makes an L-shaped collapse
                    var w2 = Mathf.Min(inner.width, w * 0.6f);
                    var d2 = Mathf.Min(inner.height, d * 1.4f);
                    var x2 = Mathf.Clamp(x + w * 0.5f, inner.xMin, inner.xMax - w2);
                    var z2 = Mathf.Clamp(z - d * 0.3f, inner.yMin, inner.yMax - d2);
                    foreach (var piece in Subtract(new Rect(x2, z2, w2, d2), room.Holes[0])) room.Holes.Add(piece);
                }
                placed++;
            }
        }

        private static int Rank(PlanRoom r) => (r.Area & (MapArea.Storage | MapArea.Workshop | MapArea.Utility)) != 0 ? 2 : (r.Area & (MapArea.Living | MapArea.Dining | MapArea.Shop)) != 0 ? 1 : 0;

        // Broken corridors: a gap across one arm of a corridor with a 1.4 m bridge over it.
        private static void CorridorGaps(MapPlan plan, System.Random random)
        {
            var corridors = new List<PlanRoom>();
            foreach (var r in plan.Rooms) if (r.Corridor) corridors.Add(r);
            Shuffle(corridors, random);
            var placed = 0;
            foreach (var room in corridors)
            {
                if (placed >= plan.Def.CorridorGaps) break;
                // pick one of its doorways and cut the arm leading to it
                if (room.DoorIds.Count == 0) continue;
                var door = plan.Doors[room.DoorIds[random.Next(room.DoorIds.Count)]];
                if (door.B < 0) continue;
                var into = door.Into(room);
                var c = room.Center;
                var half = MapPlan.CorridorWidth / 2f;
                // gap 0.9 m long, starting 0.3 m in from the doorway (within the 1.5 m arm: 5 m cell, 2 m middle)
                var a = door.Mid + into * 0.3f;
                var b = door.Mid + into * 1.2f;
                Rect across;
                if (door.AlongZ) across = Rect.MinMaxRect(Mathf.Min(a.x, b.x), c.z - half, Mathf.Max(a.x, b.x), c.z + half);
                else across = Rect.MinMaxRect(c.x - half, Mathf.Min(a.z, b.z), c.x + half, Mathf.Max(a.z, b.z));
                Rect bridge;
                if (door.AlongZ) bridge = new Rect(across.xMin - 0.2f, c.z - 0.7f, across.width + 0.4f, 1.4f);
                else bridge = new Rect(c.x - 0.7f, across.yMin - 0.2f, 1.4f, across.height + 0.4f);
                room.Holes.AddRange(Subtract(across, bridge));
                room.Bridges.Add(bridge);
                placed++;
            }
        }
    }
}
