using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Map
{
    // A stage with a rule of its own (v0.27): no lamps at all, thick fog, kettles everywhere, nothing but clock spiders.
    public enum SpecialStage : byte { None, NoLamps, Fog, Kettles, Spiders }

    public enum StructureKind : byte { None, Mezzanine, PitHall }

    // The layout of one stage map, worked out from (seed, country, level) by MapGenerator. Every peer builds the
    // same plan from the replicated seed, so walls, floors, holes and furniture line up without being sent;
    // only the networked things (appliances, lamps, CCTV, doors, creatures) are spawned by the host.
    // World layout: 5 m cells east of the crashed ship. Cell (0, EntranceRow) opens onto the ship's door.
    // (2026-11-29: was 12 m; rooms read as empty halls. A single cell is now a real-sized room, a merged pair a
    // 16 x 8 m shop / restaurant / office, a tall hall 3 x 3 cells = the same 24 m as before.)
    public sealed class MapPlan
    {
        // (2026-12-10, 우성: rooms, corridors and halls were uselessly wide: 8 m -> 5 m cells, 3 m -> 2 m corridors
        // and doorways. A single cell is a small real room, a merged pair 10 x 5 m, a tall hall 3 x 3 cells = 15 m.)
        public const float Cell = 5f;
        public const int StructureCells = 3;       // tall halls are StructureCells x StructureCells
        public const float StoreyHeight = 4f;      // ordinary rooms (shops, offices, restaurants, storage, garages, corridors, lobby)
        public const float HomeHeight = 3f;        // homes: living rooms, bedrooms, kitchens, dining rooms, baths (2026-11-29)
        public const float TallHeight = 8f;        // structure halls
        public const float DeckHeight = 3.6f;      // decks and catwalks in the tall halls
        public const float DoorWidth = 2f;         // doorways between rooms (swing doors fit them)
        public const float InnerDoorWidth = 1.1f;  // doorways inside a room (side rooms)
        public const float DoorHeight = 2.4f;      // every doorway (was 3.2; the 3 m homes need it, one door leaf fits all)
        public const float WallThickness = 0.4f;
        public const float CorridorWidth = 2f;     // no narrower than a doorway (the swing doors are 2 m)
        public const float PitDepth = 12f;         // visible shaft; falling past PlayerHealth.FallKillHeight kills

        // The ship's cell (static, built in the scene) and its door in the east wall.
        public static readonly Vector3 ShipDoor = new(-18f, 0f, -19f);
        public static readonly Rect ShipCell = new(-36f, -28f, 18f, 18f);

        public int Seed;
        public MapCountry Country;
        public int Level;                          // which row of the difficulty table (1..5)
        public int Stage = 1;                      // the stage number itself (no upper end): sets the required power
        public SpecialStage Special;
        public string Wanted;     // the job's appliance: at least three of them on the map (null: no such job)
        public LevelDef Def;
        public ThemeDef Theme;

        public int Columns, Rows, EntranceRow;
        public float X0, Z0;                       // south-west corner of cell (0, 0)
        public int[,] RoomOfCell;                  // cell -> index of its top-level room
        public readonly List<PlanRoom> Rooms = new();
        public readonly List<PlanDoor> Doors = new();
        public readonly List<PlanDoor> PowerDoors = new();   // doorways shut by a power gate (v0.27)
        public int Zones = 1;                      // parts of the map with a breaker panel each
        public int EntranceRoom;
        public int[,] Wear;                        // how battered each cell is, 0..3 (MapDamage)
        public readonly List<PlanBreak> Breaks = new();      // damaged wall tiles

        public Rect CellRect(int cx, int cz) => new(X0 + cx * Cell, Z0 + cz * Cell, Cell, Cell);
        public Rect Bounds => new(X0, Z0, Columns * Cell, Rows * Cell);

        // (2026-12-29) A drawn map (DrawnMap): rooms of any size on several levels instead of 5 m cells. Its walls are
        // the Segments; Columns x Rows still cover it with 5 m cells, but only for the wear. RoomOfCell is null.
        public bool Drawn;
        public readonly List<PlanSegment> Segments = new();

        // The floor under a world point (the lobby's is 0).
        public float FloorAt(Vector3 p) => RoomAt(p)?.FloorAt(p) ?? 0f;

        // The room a world point is in (side rooms first), or null outside the map.
        public PlanRoom RoomAt(Vector3 p)
        {
            if (Drawn)
            {
                foreach (var r in Rooms) if (r.Rect.Contains(new Vector2(p.x, p.z))) return r;
                return null;
            }
            foreach (var r in Rooms) if (r.Parent >= 0 && r.Rect.Contains(new Vector2(p.x, p.z))) return r;
            var cx = Mathf.FloorToInt((p.x - X0) / Cell);
            var cz = Mathf.FloorToInt((p.z - Z0) / Cell);
            if (cx < 0 || cz < 0 || cx >= Columns || cz >= Rows) return null;
            return Rooms[RoomOfCell[cx, cz]];
        }

        public bool InHole(Vector2 p, float margin = 0f)
        {
            foreach (var r in Rooms)
                foreach (var h in r.Holes)
                    if (p.x > h.xMin - margin && p.x < h.xMax + margin && p.y > h.yMin - margin && p.y < h.yMax + margin) return true;
            return false;
        }
    }

    public sealed class PlanRoom
    {
        public int Index;
        public RectInt Cells;                      // in cells (side rooms: their parent's cells)
        public Rect Rect;                          // floor area, world XZ (x = world x, y = world z)
        public MapArea Area = MapArea.Hall;
        public RoomRecipe Recipe;
        public bool Corridor;
        public StructureKind Structure;
        public float Height = MapPlan.StoreyHeight;
        public int Parent = -1;                    // side rooms: the room they open from
        public int Depth;                          // doorways from the entrance room
        public bool Entrance;
        public bool Powered;                       // behind a power gate (its side rooms too): a bonus, never needed
        public int Zone;                           // whose breaker panel lights it
        public readonly List<int> DoorIds = new();
        public readonly List<Rect> Solids = new();     // filled-in mass (around corridor strips)
        public readonly List<Rect> Holes = new();      // no floor: a fall into the dark
        public readonly List<PlanDeck> Decks = new();  // raised floors (structure halls)
        public readonly List<PlanRamp> Ramps = new();  // stairs up to the decks
        public readonly List<Rect> Bridges = new();    // narrow walkways over holes (floor level)
        public readonly List<PlanWall> Partitions = new();
        public bool IsSide => Parent >= 0;
        public Vector3 Center => new(Rect.center.x, FloorAt(new Vector3(Rect.center.x, 0f, Rect.center.y)), Rect.center.y);
        public int CellCount => Cells.width * Cells.height;

        // Drawn maps only.
        public string Key;                         // which room of the drawing it is
        public float Floor;                        // floor level (a sloping corridor: of its low end)
        public PlanRamp? Slope;                    // the floor itself climbs here (Bottom.y = Floor)
        public readonly List<Rect> Cores = new();  // solid from floor to ceiling: a pillar, a stub of wall, a filled-in corner
        public int Loot = -1;                      // appliances to put out (-1: the recipe's own number)
        public string[] Layout;                    // the furniture, by hand (MapBuilder.Drawn)
        public readonly List<PlanLamp> Lamps = new();
        public MapArea FloorLike, WallLike;        // the floor and the walls of another kind of room (None: its own)
        public bool Sky;                           // a rooftop: the night sky on its lid and over its parapet
        public Color? LampTint;                    // a light of its own, to know the place by

        public float FloorAt(Vector3 p)
        {
            if (Slope is not { } s) return Floor;
            return Floor + s.Rise * Mathf.Clamp01(Vector3.Dot(p - new Vector3(s.Bottom.x, p.y, s.Bottom.z), s.Direction) / s.Length);
        }
    }

    public sealed class PlanDoor
    {
        public int Id;
        public int A, B;                           // rooms (B = -1: the ship)
        public Vector3 Mid;                        // on the wall line, floor level
        public bool AlongZ;                        // the wall runs along Z (you walk through along X)
        public float Width = MapPlan.DoorWidth;
        public bool Inner;                         // a doorway in a partition (no swing door, no lintel change)
        public bool Swing, Double;
        public bool Broken;                        // no doorway: the wall came down here (MapDamage.Breaches)
        public bool Powered;                       // shut until a gate is fed (never a swing door as well)
        public bool Open;                          // no wall there at all: the head of a ramp
        public int BoltedFrom = -1;                // a back door: bolted on this room's side until somebody opens it from there

        // Direction into room `room` through this doorway.
        public Vector3 Into(PlanRoom room)
        {
            var axis = AlongZ ? Vector3.right : Vector3.forward;
            var c = room.Center;
            var side = AlongZ ? Mathf.Sign(c.x - Mid.x) : Mathf.Sign(c.z - Mid.z);
            return axis * (side == 0f ? 1f : side);
        }
    }

    // Drawn maps: a straight stretch of wall between rooms A and B (-1: outside) with one doorway at most.
    // Along +Z: A is west of it, B east. Along +X: A is south of it, B north.
    public sealed class PlanSegment
    {
        public int A, B;
        public Vector3 From, Along;                // From.y: the lower of the two floors
        public float Length;
        public bool Overlook;                      // the higher room looks down into the lower one over a railing
        public bool Level;                         // both floors flat and at one height
    }

    public struct PlanLamp
    {
        public Vector2 At;
        public bool On;
    }

    public struct PlanDeck
    {
        public Rect Rect;
        public float Top;
        public bool[] RailSides;                   // inner edges with a railing: 0 west, 1 east, 2 south, 3 north
        public List<Rect> Gaps;                    // missing pieces of the railing / floor along the edge
    }

    public struct PlanRamp
    {
        public Vector3 Bottom;                     // middle of the lowest edge, floor level
        public Vector3 Direction;                  // horizontal, uphill
        public float Width, Length, Rise;
    }

    public struct PlanWall
    {
        public Vector3 A, B;                       // floor-level end points of the wall's centre line
        public float DoorAt;                       // distance from A of the doorway's middle (< 0: none)
        public float DoorWidth;
    }
}
