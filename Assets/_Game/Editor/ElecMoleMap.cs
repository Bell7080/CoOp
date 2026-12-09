using System.Collections.Generic;
using System.IO;
using CoOpHorror.Gameplay;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // ElecMole prototype level: a 72 x 56 m ruined building of twelve 18 m rooms (crashed ship, warehouse,
    // storage, boiler room, dorm, offices, break room, server room, transmitter room...) in a dark low-poly
    // PS1 style. Tiny generated textures with point filtering, hiding furniture (desks, beds, tables with
    // room underneath to crawl in), racks, crates, pipes and hazard stripes. Ceilings stay out of the NavMesh.
    public static partial class ElecMolePrototypeSetup
    {
        private const float WallHeight = 4f;
        private const float WallThickness = 0.4f;
        private const float DoorWidth = 3f;
        private const string TextureDir = MaterialDir + "/Textures";

        private static readonly float[] XCols = { -36f, -18f, 0f, 18f, 36f };
        private static readonly float[] ZRows = { -28f, -10f, 10f, 28f };

        private enum RoomKind { Ship, HallS, Storage, Lair, Dorm, OfficeA, Breakroom, WarehouseE, OfficeB, CorridorN, Server, TransmitterRoom }

        private readonly struct RoomDef
        {
            public readonly RoomKind Kind;
            public readonly int Col, Row;
            public readonly Vector2 LampOffset;
            public RoomDef(RoomKind kind, int col, int row, Vector2 lampOffset = default) { Kind = kind; Col = col; Row = row; LampOffset = lampOffset; }
            public Vector3 Center => new((XCols[Col] + XCols[Col + 1]) / 2f, 0f, (ZRows[Row] + ZRows[Row + 1]) / 2f);
        }

        private static readonly RoomDef[] Rooms =
        {
            new(RoomKind.Ship, 0, 0), new(RoomKind.HallS, 1, 0), new(RoomKind.Storage, 2, 0), new(RoomKind.Lair, 3, 0),
            new(RoomKind.Dorm, 0, 1), new(RoomKind.OfficeA, 1, 1), new(RoomKind.Breakroom, 2, 1), new(RoomKind.WarehouseE, 3, 1),
            new(RoomKind.OfficeB, 0, 2), new(RoomKind.CorridorN, 1, 2), new(RoomKind.Server, 2, 2), new(RoomKind.TransmitterRoom, 3, 2, new Vector2(-5f, -5f)),
        };

        // The dorm sofa, facing the TV cabinet (DormTvStand) from the north.
        private static Vector3 DormSofa => new(-25.5f, 0f, -6.4f);

        // The crashed ship (south-west room).
        private static class Ship
        {
            // A small box of a cabin (8 x 8 m, like REPO's truck / Lethal Company's ship) against the east wall
            // of its cell (the door stays in that wall); the rest of the cell behind the hull is sealed off.
            public static readonly Vector3 Min = new(-26f, 0f, -23f);
            public static readonly Vector3 Max = new(-18f, 0f, -15f);
            public static readonly Vector3 Door = new(-18f, 0f, -19f);
            public static readonly Vector3 Panel = new(-21.2f, 0f, -22.35f);
            public static readonly Vector3 Launch = new(-25.2f, 0f, -15.8f);
            public static readonly Vector3 Spawn = new(-21.5f, 1.05f, -18.4f);
            // the main energy tank against the rear (west) hull, its axis 1 m off the wall (faces the door)
            public static readonly Vector3 Transmitter = new(-25f, 0f, -19f);
            public const float TransmitterYaw = 90f;
        }


        private readonly struct CameraDef
        {
            public readonly int Number;
            public readonly Vector3 Position;
            public readonly float Yaw, DefaultYaw;
            public CameraDef(int number, Vector3 position, float yaw, float defaultYaw) { Number = number; Position = position; Yaw = yaw; DefaultYaw = defaultYaw; }
        }

        private static readonly CameraDef[] Cameras =
        {
            new(1, new Vector3(-7.15f, 0f, -13.5f), -90f, 35f),  // south hall corridor, north arm
            new(2, new Vector3(-35.8f, 0f, 7.5f), 90f, 30f),     // dorm
            new(3, new Vector3(-7.15f, 0f, 6f), -90f, -35f),     // cross corridor (old office A), north arm
            new(4, new Vector3(17.8f, 0f, -7f), -90f, -35f),     // break room
            new(5, new Vector3(28.85f, 0f, -6f), -90f, 35f),     // corner corridor (old east warehouse)
            new(6, new Vector3(1f, 0f, 27.8f), 180f, -30f),      // server room
            new(7, new Vector3(18.2f, 0f, 13f), 90f, 40f),       // transmitter room
            new(8, new Vector3(35.8f, 0f, -26f), -90f, -35f),    // boiler room
        };

        // ---------------- map ----------------

        private static Transform BuildMap(out Light[] emergencyLights)
        {
            PlanLayout();
            var map = new GameObject(Prefix + "Map").transform;
            var ceilings = new GameObject(Prefix + "Ceilings").transform;
            var emergency = new List<Light>();

            var wallInner = Mat("WallPlaster", new Color(0.62f, 0.6f, 0.55f), tex: Texture("Wallpaper"), tiling: 6f, tilingY: 1.5f);
            var wallOuter = Mat("WallConcrete", new Color(0.5f, 0.5f, 0.5f), tex: Texture("Concrete"), tiling: 8f, tilingY: 1.5f);
            var ceiling = Mat("Ceiling", new Color(0.35f, 0.35f, 0.34f), tex: Texture("Concrete"), tiling: 6f);

            foreach (var room in Rooms)
            {
                var c = room.Center;
                var size = new Vector3(XCols[room.Col + 1] - XCols[room.Col], 0.5f, ZRows[room.Row + 1] - ZRows[room.Row]);
                Box(map, "Floor_" + room.Kind, new Vector3(c.x, -0.25f, c.z), size, FloorMaterial(room.Kind));
                // solid (collider kept): nothing - players, monsters, lifted appliances - goes out through the roof.
                // Ceilings are not under the map root, so they stay out of the NavMesh bake.
                Box(ceilings, "Ceiling_" + room.Kind, new Vector3(c.x, WallHeight + 0.15f, c.z), new Vector3(size.x, 0.3f, size.z), ceiling);
                if (room.Kind != RoomKind.Ship)
                {
                    var red = PointLight(map, "Emergency_" + room.Kind, c + new Vector3(4f, 3.5f, 4f), new Color(1f, 0.1f, 0.06f), 0.6f, 12f);
                    red.enabled = false;
                    emergency.Add(red);
                }
            }

            // Outer walls.
            var width = XCols[4] - XCols[0];
            var depth = ZRows[3] - ZRows[0];
            Box(map, "Wall_South", new Vector3(0f, WallHeight / 2f, ZRows[0]), new Vector3(width + WallThickness, WallHeight, WallThickness), wallOuter);
            Box(map, "Wall_North", new Vector3(0f, WallHeight / 2f, ZRows[3]), new Vector3(width + WallThickness, WallHeight, WallThickness), wallOuter);
            Box(map, "Wall_West", new Vector3(XCols[0], WallHeight / 2f, 0f), new Vector3(WallThickness, WallHeight, depth + WallThickness), wallOuter);
            Box(map, "Wall_East", new Vector3(XCols[4], WallHeight / 2f, 0f), new Vector3(WallThickness, WallHeight, depth + WallThickness), wallOuter);

            // Inner walls: a doorway in the middle of every wall except between the ship and the dorm.
            for (var i = 1; i <= 3; i++)
                for (var r = 0; r < 3; r++) WallWithDoorAlongZ(map, wallInner, XCols[i], ZRows[r], ZRows[r + 1], true);
            for (var j = 1; j <= 2; j++)
                for (var c = 0; c < 4; c++)
                    WallWithDoorAlongX(map, wallInner, ZRows[j], XCols[c], XCols[c + 1],
                        !(j == 1 && c == 0) && !DoorwayClosed(new Vector3((XCols[c] + XCols[c + 1]) / 2f, 0f, ZRows[j])));

            PreparePropTextures();
            foreach (var room in Rooms)
            {
                if (IsCorridor(room.Kind)) { DressCorridor(map, room); continue; }
                Furnish(map, room);
                var roomRoot = map.Find("Room_" + room.Kind);
                if (roomRoot == null || room.Kind == RoomKind.Ship) continue;
                ChooseRoomPattern(room, roomRoot);
                BuildBlockers(roomRoot, room);
            }
            BuildShipBreach(map);
            Scatter(map);
            CullBlocked(map.Find("Clutter"));
            emergencyLights = emergency.ToArray();
            return map;
        }

        private static Material FloorMaterial(RoomKind kind)
        {
            switch (kind)
            {
                case RoomKind.Ship:
                case RoomKind.Server:
                case RoomKind.TransmitterRoom:
                    return Mat("FloorMetal", new Color(0.5f, 0.52f, 0.55f), tex: Texture("Metal"), tiling: 9f);
                // Korean interiors: yellow vinyl floor (jangpan) at home, grey carpet tiles in the office,
                // small beige tiles in the pantry and the green epoxy of an old public building's corridor.
                case RoomKind.Breakroom:
                    return Mat("FloorTile", new Color(0.86f, 0.82f, 0.74f), tex: Texture("SmallTile"), tiling: 9f);
                case RoomKind.CorridorN:
                    return Mat("FloorEpoxy", new Color(0.42f, 0.6f, 0.45f), tex: Texture("Epoxy"), tiling: 6f);
                case RoomKind.Dorm:
                case RoomKind.OfficeB:
                    return Mat("FloorJangpan", new Color(0.95f, 0.82f, 0.55f), tex: Texture("Jangpan"), tiling: 6f);
                case RoomKind.OfficeA:
                    return Mat("FloorCarpet", new Color(0.55f, 0.57f, 0.6f), tex: Texture("Carpet"), tiling: 9f);
                default:
                    return Mat("FloorConcrete", new Color(0.45f, 0.45f, 0.43f), tex: Texture("Concrete"), tiling: 9f);
            }
        }

        private static void WallWithDoorAlongZ(Transform parent, Material material, float x, float z0, float z1, bool door)
        {
            var mid = (z0 + z1) / 2f;
            if (!door) { WallSegment(parent, material, new Vector3(x, 0f, z0), new Vector3(x, 0f, z1)); return; }
            WallSegment(parent, material, new Vector3(x, 0f, z0), new Vector3(x, 0f, mid - DoorWidth / 2f));
            WallSegment(parent, material, new Vector3(x, 0f, mid + DoorWidth / 2f), new Vector3(x, 0f, z1));
            Shape(parent, $"Lintel_{x:0}_{mid:0}", PrimitiveType.Cube, new Vector3(x, 3.6f, mid), Vector3.zero, new Vector3(WallThickness + 0.05f, 0.8f, DoorWidth), material);
        }

        private static void WallWithDoorAlongX(Transform parent, Material material, float z, float x0, float x1, bool door)
        {
            var mid = (x0 + x1) / 2f;
            if (!door) { WallSegment(parent, material, new Vector3(x0, 0f, z), new Vector3(x1, 0f, z)); return; }
            WallSegment(parent, material, new Vector3(x0, 0f, z), new Vector3(mid - DoorWidth / 2f, 0f, z));
            WallSegment(parent, material, new Vector3(mid + DoorWidth / 2f, 0f, z), new Vector3(x1, 0f, z));
            Shape(parent, $"Lintel_{mid:0}_{z:0}", PrimitiveType.Cube, new Vector3(mid, 3.6f, z), Vector3.zero, new Vector3(DoorWidth, 0.8f, WallThickness + 0.05f), material);
        }

        private static void WallSegment(Transform parent, Material material, Vector3 a, Vector3 b)
        {
            var center = (a + b) / 2f + Vector3.up * (WallHeight / 2f);
            var alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
            var length = alongX ? Mathf.Abs(b.x - a.x) : Mathf.Abs(b.z - a.z);
            var size = alongX ? new Vector3(length, WallHeight, WallThickness) : new Vector3(WallThickness, WallHeight, length);
            Box(parent, $"Wall_{center.x:0.#}_{center.z:0.#}", center, size, material);
        }

        // ---------------- room contents ----------------

        private static void Furnish(Transform map, RoomDef room)
        {
            var root = new GameObject("Room_" + room.Kind).transform;
            root.SetParent(map, false);
            var c = room.Center;
            switch (room.Kind)
            {
                case RoomKind.Ship: FurnishShip(root); break;
                case RoomKind.HallS:
                    Rack(root, new Vector3(c.x - 5f, 0f, -25.6f), 7f);
                    Rack(root, new Vector3(c.x + 5.5f, 0f, -25.6f), 6f);
                    Rack(root, new Vector3(c.x - 5f, 0f, -12.6f), 7f);
                    Rack(root, new Vector3(c.x + 5.5f, 0f, -12.6f), 6f);
                    Railing(root, new Vector3(c.x, 0f, -22.5f), 6f);
                    Barrels(root, new Vector3(-2f, 0f, -15f), 3);
                    Pallet(root, new Vector3(-14f, 0f, -16f));
                    Stripe(root, new Vector3(c.x, 0.01f, -19f), new Vector3(16f, 0.02f, 0.25f));
                    break;
                case RoomKind.Storage:
                    for (var i = 0; i < 6; i++) Crate(root, new Vector3(2.5f + i * 2.4f, 0f, -26.5f), 1.1f + (i % 3) * 0.3f);
                    for (var i = 0; i < 4; i++) Crate(root, new Vector3(16.3f, 0f, -24f + i * 2.6f), 1.2f);
                    Crate(root, new Vector3(3f, 0f, -12.5f), 1.4f);
                    Crate(root, new Vector3(3f, 1.4f, -12.5f), 0.9f);
                    Pallet(root, new Vector3(6f, 0f, -13f));
                    Table(root, new Vector3(13f, 0f, -14f), 0f, 2.2f, 1f);
                    break;
                case RoomKind.Lair:
                    Boiler(root, new Vector3(31.5f, 0f, -24f));
                    Boiler(root, new Vector3(31.5f, 0f, -14.5f));
                    Pipe(root, new Vector3(20f, 3.4f, -27f), new Vector3(35f, 3.4f, -27f), 0.25f);
                    Pipe(root, new Vector3(29f, 3.6f, -27f), new Vector3(29f, 3.6f, -11f), 0.18f);
                    Barrels(root, new Vector3(21f, 0f, -26f), 4);
                    PointLight(root, "LairGlow", new Vector3(31f, 2.5f, -19f), new Color(1f, 0.3f, 0.15f), 0.5f, 9f);
                    break;
                case RoomKind.Dorm:
                    foreach (var z in new[] { -7.5f, -3.5f, 3.5f, 7.5f }) Bed(root, new Vector3(-34.2f, 0f, z), 90f);
                    for (var i = 0; i < 4; i++) Locker(root, new Vector3(-34.8f + i * 0.7f, 0f, 9.45f), 180f);
                    Table(root, new Vector3(-27f, 0f, 5.5f), 0f, 1.6f, 0.9f); // in the back room
                    // the TV corner: the TV cabinet against the south wall (BuildGameplay), a rug, and the sofa
                    // facing the screen from 3 m, like a living room rather than a TV left in the middle of the floor
                    var rug = Group(root, "Rug", new Vector3(DormTvStand.x, 0.005f, DormTvStand.z + 2f), 0f);
                    Dress(rug, "KenneyFurniture/rugRectangle", Vector3.zero, new Vector3(2.6f, 0.02f, 2.2f));
                    Clutter(root, "KenneyFurniture/loungeSofa", DormSofa, 0f, 0.85f); // Kenney fronts face -Z: towards the TV
                    break;
                case RoomKind.OfficeA:
                    foreach (var x in new[] { -14f, -4f })
                        foreach (var z in new[] { -5f, 1.5f })
                        {
                            Desk(root, new Vector3(x, 0f, z), 0f);
                            Chair(root, new Vector3(x, 0f, z - 0.9f), 0f);
                        }
                    for (var i = 0; i < 3; i++) Locker(root, new Vector3(-17.4f, 0f, 7f - i * 0.7f), 90f);
                    break;
                case RoomKind.Breakroom:
                    Table(root, new Vector3(5f, 0f, -4f), 0f, 1.8f, 0.9f);
                    Table(root, new Vector3(12.5f, 0f, -4f), 0f, 1.8f, 0.9f);
                    foreach (var x in new[] { 4.3f, 5.7f, 11.8f, 13.2f })
                    {
                        Chair(root, new Vector3(x, 0f, -5.1f), 0f);
                        Chair(root, new Vector3(x, 0f, -2.9f), 180f);
                    }
                    var counter = Group(root, "Counter", new Vector3(14.3f, 0f, 9.2f), 0f);
                    Box(counter, "Body", new Vector3(0f, 0.475f, 0f), new Vector3(6.6f, 0.95f, 0.8f), Mat("Counter", new Color(0.55f, 0.55f, 0.52f), tex: Texture("Tile"), tiling: 2f));
                    if (PropModel("KenneyFurniture/kitchenCabinet") != null)
                    {
                        Unrender(counter);
                        for (var i = 0; i < 6; i++)
                            Dress(counter, i == 2 ? "KenneyFurniture/kitchenSink" : "KenneyFurniture/kitchenCabinet", new Vector3(-2.75f + i * 1.1f, 0f, 0f), new Vector3(1.1f, 0.95f, 0.8f), FrontYaw);
                    }
                    var fridge = Group(root, "Fridge", new Vector3(1.4f, 0f, 8.9f), 0f);
                    Box(fridge, "Body", new Vector3(0f, 1f, 0f), new Vector3(1f, 2f, 0.8f), Mat("ApplianceLight", new Color(0.7f, 0.7f, 0.68f)));
                    Dressed(fridge, "KenneyFurniture/kitchenFridgeLarge", Vector3.zero, new Vector3(1f, 2f, 0.8f), FrontYaw);
                    Box(root, "Vending", new Vector3(1.2f, 1.1f, -8.5f), new Vector3(1.2f, 2.2f, 0.9f), Mat("Vending", new Color(0.55f, 0.12f, 0.1f), tex: Texture("Metal"), tiling: 1f));
                    break;
                case RoomKind.WarehouseE:
                    Rack(root, new Vector3(22.8f, 0f, -6f), 5f);
                    Rack(root, new Vector3(31.5f, 0f, -6f), 5f);
                    Rack(root, new Vector3(22.8f, 0f, 6f), 5f);
                    Rack(root, new Vector3(31.5f, 0f, 6f), 5f);
                    Pallet(root, new Vector3(33f, 0f, 0f));
                    Barrels(root, new Vector3(20f, 0f, 8.5f), 2);
                    Stripe(root, new Vector3(27f, 0.01f, 0f), new Vector3(0.25f, 0.02f, 18f));
                    break;
                case RoomKind.OfficeB:
                    Desk(root, new Vector3(-32f, 0f, 15f), 0f);
                    // two rows of desks in the open-plan part (the back rooms start at z 22)
                    Desk(root, new Vector3(-32f, 0f, 18.6f), 0f);
                    Desk(root, new Vector3(-24f, 0f, 15f), 0f);
                    Desk(root, new Vector3(-24f, 0f, 18.6f), 0f);
                    Chair(root, new Vector3(-32f, 0f, 14.1f), 0f);
                    Chair(root, new Vector3(-24f, 0f, 14.1f), 0f);
                    Chair(root, new Vector3(-32f, 0f, 17.7f), 0f);
                    Chair(root, new Vector3(-24f, 0f, 17.7f), 0f);
                    for (var i = 0; i < 4; i++) Locker(root, new Vector3(-35.4f, 0f, 18f + i * 0.7f), 90f);
                    break;
                case RoomKind.CorridorN:
                    for (var i = 0; i < 8; i++) Locker(root, new Vector3(-16f + i * 0.7f, 0f, 27.45f), 180f);
                    Table(root, new Vector3(-4f, 0f, 24f), 0f, 2f, 1f);
                    Bench(root, new Vector3(-12f, 0f, 12f));
                    break;
                case RoomKind.Server:
                    foreach (var z in new[] { 14f, 24f })
                    {
                        for (var i = 0; i < 4; i++) ServerRack(root, new Vector3(2.5f + i * 1.1f, 0f, z));
                        for (var i = 0; i < 4; i++) ServerRack(root, new Vector3(11.8f + i * 1.1f, 0f, z));
                    }
                    // a third row through the middle, with a gap in the centre: the racks make a small maze like
                    // the server rooms of both games (clear of the west and east doorways at z 19)
                    for (var i = 0; i < 3; i++) ServerRack(root, new Vector3(4.4f + i * 1.1f, 0f, 19f));
                    for (var i = 0; i < 3; i++) ServerRack(root, new Vector3(11.4f + i * 1.1f, 0f, 19f));
                    break;
                case RoomKind.TransmitterRoom:
                    Stripe(root, new Vector3(32f, 0.01f, 20.8f), new Vector3(7f, 0.02f, 0.3f));   // hazard edge around the lift shaft
                    Stripe(root, new Vector3(28.8f, 0.01f, 24f), new Vector3(0.3f, 0.02f, 6.4f));
                    Crate(root, new Vector3(20f, 0f, 26.5f), 1.2f);
                    Crate(root, new Vector3(34.5f, 0f, 12f), 1.2f);
                    Pipe(root, new Vector3(19f, 3.5f, 27f), new Vector3(35f, 3.5f, 27f), 0.2f);
                    break;
            }
        }

        private static void FurnishShip(Transform root)
        {
            var hull = ShipHullMat();
            var dark = Mat("GeneratorDark", new Color(0.1f, 0.1f, 0.1f));
            float w = Ship.Min.x, e = Ship.Max.x, so = Ship.Min.z, n = Ship.Max.z;
            float cx = (w + e) / 2f, cz = (so + n) / 2f, depth = n - so, width = e - w;
            // Solid hull walls close the cabin in (west, south, north); the east side is the cell wall with the door.
            Box(root, "HullWest", new Vector3(w - 0.15f, 2f, cz), new Vector3(0.3f, 4f, depth + 0.6f), hull);
            Box(root, "HullSouth", new Vector3(cx, 2f, so - 0.15f), new Vector3(width + 0.3f, 4f, 0.3f), hull);
            Box(root, "HullNorth", new Vector3(cx, 2f, n + 0.15f), new Vector3(width + 0.3f, 4f, 0.3f), hull);
            Shape(root, "HullRoof", PrimitiveType.Cube, new Vector3(cx, 3.95f, cz), Vector3.zero, new Vector3(width + 0.3f, 0.1f, depth + 0.6f), hull);
            for (var x = w + 1.5f; x <= e - 1f; x += 3f)
            {
                if (Mathf.Abs(x - Ship.Panel.x) > 1.2f) // keep the CCTV monitor clear
                    Shape(root, "RibS", PrimitiveType.Cube, new Vector3(x, 2f, so + 0.1f), Vector3.zero, new Vector3(0.3f, 4f, 0.2f), dark);
                Shape(root, "RibN", PrimitiveType.Cube, new Vector3(x, 2f, n - 0.1f), Vector3.zero, new Vector3(0.3f, 4f, 0.2f), dark);
                Shape(root, "RibTop", PrimitiveType.Cube, new Vector3(x, 3.75f, cz), Vector3.zero, new Vector3(0.3f, 0.25f, depth), dark);
            }
            // (the rear wall holds the main energy tank, built with the gameplay objects)
            Pipe(root, new Vector3(w + 0.5f, 3.55f, so + 0.35f), new Vector3(e - 1f, 3.55f, so + 0.35f), 0.13f);
            Crate(root, new Vector3(e - 0.8f, 0f, n - 0.8f), 0.8f); // one crate in the corner by the door
            Stripe(root, new Vector3(e - 0.9f, 0.01f, Ship.Door.z), new Vector3(0.35f, 0.02f, DoorWidth));
            // Ship lights run on the shared grid: dark at first (only the generator's little lamp), then brighter
            // in steps at 30 / 50 / 70 / 100 % charge (ShipLighting). Intensities here are the full-power values.
            var shipLights = new[]
            {
                PointLight(root, "ShipLight", new Vector3(cx, 3.4f, so + 3f), new Color(0.75f, 0.88f, 1f), 13f, 12f),
                PointLight(root, "ShipLight2", new Vector3(cx, 3.4f, n - 3f), new Color(0.75f, 0.88f, 1f), 13f, 12f),
                PointLight(root, "ShipLight3", new Vector3(w + 2.5f, 3.4f, cz), new Color(0.75f, 0.88f, 1f), 9f, 10f),
                PointLight(root, "ShipAlarm", new Vector3(e - 1.5f, 3.5f, n - 1f), new Color(1f, 0.15f, 0.1f), 2f, 6f),
            };
            root.gameObject.AddComponent<ShipLighting>().Lights = shipLights;
            ShipDetail(root);
        }

        // (2026-12-09 응태) The cabin read as a plain box. Ship-like dressing that keeps every gameplay spot
        // clear: chamfered hull corners along the ceiling, corner pillars with risers beside them, a dark
        // skirting and a cornice band, and sealed portholes (blast shutters bolted over them).
        private static void ShipDetail(Transform room)
        {
            var old = room.Find("ShipDetail");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = Group(room, "ShipDetail", room.InverseTransformPoint(Vector3.zero), 0f);
            var hull = ShipHullMat();
            var dark = Mat("GeneratorDark", new Color(0.1f, 0.1f, 0.1f));
            var glass = Mat("PortholeGlass", new Color(0.04f, 0.06f, 0.08f));
            float w = Ship.Min.x, e = Ship.Max.x, so = Ship.Min.z, n = Ship.Max.z;
            float cx = (w + e) / 2f, cz = (so + n) / 2f, depth = n - so, width = e - w;
            const float top = 3.9f;

            // chamfered corners where the walls meet the roof: the cabin's cross-section stops being square
            Shape(root, "ChamferN", PrimitiveType.Cube, new Vector3(cx, top, n), new Vector3(45f, 0f, 0f), new Vector3(width, 0.5f, 0.5f), hull);
            Shape(root, "ChamferS", PrimitiveType.Cube, new Vector3(cx, top, so), new Vector3(45f, 0f, 0f), new Vector3(width, 0.5f, 0.5f), hull);
            Shape(root, "ChamferW", PrimitiveType.Cube, new Vector3(w, top, cz), new Vector3(0f, 0f, 45f), new Vector3(0.5f, 0.5f, depth), hull);

            // skirting and a cornice band around the three hull walls
            Shape(root, "SkirtN", PrimitiveType.Cube, new Vector3(cx, 0.12f, n - 0.04f), Vector3.zero, new Vector3(width, 0.24f, 0.08f), dark);
            Shape(root, "SkirtS", PrimitiveType.Cube, new Vector3(cx, 0.12f, so + 0.04f), Vector3.zero, new Vector3(width, 0.24f, 0.08f), dark);
            Shape(root, "SkirtW", PrimitiveType.Cube, new Vector3(w + 0.04f, 0.12f, cz), Vector3.zero, new Vector3(0.08f, 0.24f, depth), dark);
            Shape(root, "BandN", PrimitiveType.Cube, new Vector3(cx, 3.25f, n - 0.03f), Vector3.zero, new Vector3(width, 0.1f, 0.06f), dark);
            Shape(root, "BandS", PrimitiveType.Cube, new Vector3(cx, 3.25f, so + 0.03f), Vector3.zero, new Vector3(width, 0.1f, 0.06f), dark);
            Shape(root, "BandW", PrimitiveType.Cube, new Vector3(w + 0.03f, 3.25f, cz), Vector3.zero, new Vector3(0.06f, 0.1f, depth), dark);

            // the east side is the building's concrete cell wall: line it with hull plates around the door,
            // a narrow frame on each jamb (clear of the inside button) and the same chamfer and bands
            var face = e - WallThickness / 2f;
            float doorS = Ship.Door.z - DoorWidth / 2f, doorN = Ship.Door.z + DoorWidth / 2f;
            Shape(root, "ChamferE", PrimitiveType.Cube, new Vector3(face, top, cz), new Vector3(0f, 0f, 45f), new Vector3(0.5f, 0.5f, depth), hull);
            foreach (var (z0, z1) in new[] { (so, doorS), (doorN, n) })
            {
                var mid = (z0 + z1) / 2f;
                Shape(root, "LiningE", PrimitiveType.Cube, new Vector3(face - 0.02f, top / 2f, mid), Vector3.zero, new Vector3(0.04f, top, z1 - z0), hull);
                Shape(root, "SkirtE", PrimitiveType.Cube, new Vector3(face - 0.06f, 0.12f, mid), Vector3.zero, new Vector3(0.08f, 0.24f, z1 - z0), dark);
                Shape(root, "BandE", PrimitiveType.Cube, new Vector3(face - 0.05f, 3.25f, mid), Vector3.zero, new Vector3(0.06f, 0.1f, z1 - z0), dark);
            }
            var lintelBottom = 3.2f;
            Shape(root, "LintelE", PrimitiveType.Cube, new Vector3(face - 0.02f, (lintelBottom + top) / 2f, Ship.Door.z), Vector3.zero, new Vector3(0.04f, top - lintelBottom, DoorWidth), hull);
            foreach (var z in new[] { doorS - 0.07f, doorN + 0.07f })
                Shape(root, "DoorJamb", PrimitiveType.Cube, new Vector3(face - 0.08f, top / 2f, z), Vector3.zero, new Vector3(0.16f, top, 0.14f), dark);

            // corner pillars, a riser pipe with flanges next to each
            foreach (var (px, pz, sx, sz) in new[] { (w, so, 1f, 1f), (w, n, 1f, -1f), (e, so, -1f, 1f), (e, n, -1f, -1f) })
            {
                var yaw = sz > 0f ? 0f : 180f; // faces into the cabin, back against the north / south hull
                var pillar = DressingModel(root, "ShipPillar", new Vector3(px + sx * 0.2f, 0f, pz), yaw, hull, dark, glass);
                if (pillar != null)
                {
                    var solid = pillar.AddComponent<BoxCollider>();
                    solid.center = new Vector3(0f, top / 2f, 0.2f);
                    solid.size = new Vector3(0.4f, top, 0.4f);
                }
                else Box(root, "CornerPillar", new Vector3(px + sx * 0.2f, top / 2f, pz + sz * 0.2f), new Vector3(0.4f, top, 0.4f), hull);
                var riser = new Vector3(px + sx * 0.55f, 0f, pz);
                if (DressingModel(root, "ShipRiser", riser, yaw, hull, dark, glass) != null) continue;
                riser.z += sz * 0.14f;
                Pipe(root, riser, riser + Vector3.up * top, 0.07f);
                foreach (var y in new[] { 0.35f, 1.9f, 3.45f })
                    Shape(root, "Flange", PrimitiveType.Cylinder, riser + Vector3.up * y, Vector3.zero, new Vector3(0.22f, 0.03f, 0.22f), dark);
            }

            // sealed portholes: (centre, facing into the cabin)
            var portholes = new (Vector3 at, Vector3 inward)[]
            {
                (new Vector3(w, 2.05f, -21.2f), Vector3.right),
                (new Vector3(w, 2.05f, -16.6f), Vector3.right),
                (new Vector3(-23.3f, 2.05f, n), Vector3.back),
                (new Vector3(-19.6f, 2.05f, n), Vector3.back),
                (new Vector3(-18.9f, 2.05f, so), Vector3.forward),
            };
            foreach (var (at, inward) in portholes) Porthole(root, at, inward, hull, dark, glass);
        }

        // A Blender-made dressing model (tools/blender/make_ship_dressing.py) placed with its front (+Z) facing
        // `yaw`; its Hull / Dark / Glass / Pipe slots take the cabin's own materials. Null when it is missing.
        private static GameObject DressingModel(Transform parent, string name, Vector3 worldPosition, float yaw, Material hull, Material dark, Material glass)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/Props/{name}/{name}.fbx");
            if (model == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.rotation; // keep the importer's axis fix
            var pipe = Mat("PipeMetal", new Color(0.4f, 0.38f, 0.32f), tex: Texture("Rust"), tiling: 1f);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (var i = 0; i < mats.Length; i++)
                    mats[i] = mats[i] == null ? dark : mats[i].name switch
                    {
                        "Hull" => hull, "Glass" => glass, "Pipe" => pipe,
                        "Red" => Mat("SocketRed", new Color(0.75f, 0.08f, 0.06f)),
                        "Cable" => Mat("TankCable", new Color(0.05f, 0.05f, 0.05f)),
                        _ => dark,
                    };
                r.sharedMaterials = mats;
            }
            return go;
        }

        private static void Porthole(Transform parent, Vector3 wallPoint, Vector3 inward, Material hull, Material dark, Material glass)
        {
            if (DressingModel(parent, "ShipPorthole", wallPoint, Quaternion.LookRotation(inward).eulerAngles.y, hull, dark, glass) != null) return;
            var group = Group(parent, "SealedPorthole", parent.InverseTransformPoint(wallPoint), Quaternion.LookRotation(inward).eulerAngles.y);
            // local +z points into the cabin
            Shape(group, "Recess", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.01f), new Vector3(90f, 0f, 0f), new Vector3(0.62f, 0.01f, 0.62f), glass);
            Shape(group, "Rim", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.05f), new Vector3(90f, 0f, 0f), new Vector3(0.78f, 0.04f, 0.78f), dark);
            Shape(group, "Glass", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.07f), new Vector3(90f, 0f, 0f), new Vector3(0.58f, 0.04f, 0.58f), glass);
            // two blast plates bolted across it, the lower one slightly skewed
            Shape(group, "ShutterTop", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.12f), Vector3.zero, new Vector3(0.86f, 0.2f, 0.04f), hull);
            Shape(group, "ShutterLow", PrimitiveType.Cube, new Vector3(0f, -0.13f, 0.12f), new Vector3(0f, 0f, -4f), new Vector3(0.86f, 0.18f, 0.04f), hull);
            foreach (var x in new[] { -0.37f, 0.37f })
            foreach (var y in new[] { 0.12f, -0.13f })
                Shape(group, "Bolt", PrimitiveType.Cylinder, new Vector3(x, y, 0.15f), new Vector3(90f, 0f, 0f), new Vector3(0.05f, 0.015f, 0.05f), dark);
        }

        // Rebuilds only the cabin dressing in the open prototype scene (edit mode).
        public static void RefreshShipDetail()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play Mode first.");
            var room = GameObject.Find("Room_Ship");
            if (room == null) throw new System.InvalidOperationException("Room_Ship not found");
            ShipDetail(room.transform);
            SkinShip(room.transform, GameObject.Find(Prefix + "Map")?.transform);
            ElecMoleHitboxes.FitShip();
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(room.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(room.scene);
        }

        // ---------------- furniture (hiding places have ~0.9 m of room underneath) ----------------

        private static void Desk(Transform parent, Vector3 position, float yaw)
        {
            // Big enough to crawl under (1 m clear, 1.25 m deep), like the rest of the furniture.
            var root = Group(parent, "Desk", position, yaw);
            var wood = Mat("Wood", new Color(0.5f, 0.36f, 0.22f), tex: Texture("Wood"), tiling: 1f);
            Box(root, "Top", new Vector3(0f, 1.02f, 0f), new Vector3(2f, 0.06f, 1.25f), wood);
            foreach (var x in new[] { -0.95f, 0.95f })
                foreach (var z in new[] { -0.58f, 0.58f }) Box(root, "Leg", new Vector3(x, 0.5f, z), new Vector3(0.06f, 1f, 0.06f), wood);
            Shape(root, "Monitor", PrimitiveType.Cube, new Vector3(0.2f, 1.2f, 0.2f), Vector3.zero, new Vector3(0.45f, 0.35f, 0.08f), Mat("GeneratorDark", new Color(0.1f, 0.1f, 0.1f)));
            Dressed(root, "KenneyFurniture/table", Vector3.zero, new Vector3(2f, 1.05f, 1.25f), FrontYaw); // open underneath
            Dress(root, "KenneyFurniture/computerScreen", new Vector3(0.3f, 1.05f, 0.35f), new Vector3(0.6f, 0.45f, 0.16f), FrontYaw);
        }

        private static void Table(Transform parent, Vector3 position, float yaw, float length, float width)
        {
            var root = Group(parent, "Table", position, yaw);
            var top = Mat("TableTop", new Color(0.62f, 0.6f, 0.55f), tex: Texture("Wood"), tiling: 1f);
            width = Mathf.Max(width, 1.25f); // wide enough to hide under
            Box(root, "Top", new Vector3(0f, 1.02f, 0f), new Vector3(length, 0.06f, width), top);
            foreach (var x in new[] { -length / 2f + 0.06f, length / 2f - 0.06f })
                foreach (var z in new[] { -width / 2f + 0.06f, width / 2f - 0.06f }) Box(root, "Leg", new Vector3(x, 0.5f, z), new Vector3(0.06f, 1f, 0.06f), top);
            Dressed(root, "KenneyFurniture/table", Vector3.zero, new Vector3(length, 1.05f, width));
        }

        private static void Bed(Transform parent, Vector3 position, float yaw)
        {
            var root = Group(parent, "Bed", position, yaw);
            var frame = Mat("BedFrame", new Color(0.35f, 0.36f, 0.38f), tex: Texture("Metal"), tiling: 1f);
            var sheet = Mat("Mattress", new Color(0.55f, 0.55f, 0.5f), tex: Texture("Concrete"), tiling: 1f);
            Box(root, "Frame", new Vector3(0f, 1f, 0f), new Vector3(1.35f, 0.08f, 2.1f), frame);
            Box(root, "Mattress", new Vector3(0f, 1.12f, 0f), new Vector3(1.27f, 0.16f, 2f), sheet);
            Shape(root, "Pillow", PrimitiveType.Cube, new Vector3(0f, 1.25f, 0.78f), Vector3.zero, new Vector3(0.75f, 0.1f, 0.3f), sheet);
            foreach (var x in new[] { -0.63f, 0.63f })
                foreach (var z in new[] { -1.01f, 1.01f }) Box(root, "Leg", new Vector3(x, 0.48f, z), new Vector3(0.06f, 0.96f, 0.06f), frame);
        }

        private static void Chair(Transform parent, Vector3 position, float yaw)
        {
            var root = Group(parent, "Chair", position, yaw);
            var mat = Mat("ChairMat", new Color(0.25f, 0.25f, 0.27f));
            Shape(root, "Seat", PrimitiveType.Cube, new Vector3(0f, 0.48f, 0f), Vector3.zero, new Vector3(0.45f, 0.06f, 0.45f), mat); // no collider
            Shape(root, "Back", PrimitiveType.Cube, new Vector3(0f, 0.75f, -0.2f), Vector3.zero, new Vector3(0.45f, 0.5f, 0.05f), mat);
            foreach (var x in new[] { -0.2f, 0.2f })
                foreach (var z in new[] { -0.2f, 0.2f }) Shape(root, "Leg", PrimitiveType.Cube, new Vector3(x, 0.23f, z), Vector3.zero, new Vector3(0.04f, 0.46f, 0.04f), mat);
            Dressed(root, "KenneyFurniture/chairDesk", Vector3.zero, new Vector3(0.55f, 1.05f, 0.55f), FrontYaw + 180f);
        }

        private static void Bench(Transform parent, Vector3 position)
        {
            var root = Group(parent, "Bench", position, 0f);
            Box(root, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(2.5f, 0.08f, 0.45f), Mat("Wood", new Color(0.5f, 0.36f, 0.22f), tex: Texture("Wood"), tiling: 1f));
            Dressed(root, "KenneyFurniture/bench", Vector3.zero, new Vector3(2.5f, 0.55f, 0.5f));
        }

        private static void Locker(Transform parent, Vector3 position, float yaw)
        {
            var root = Group(parent, "Locker", position, yaw);
            Box(root, "Body", new Vector3(0f, 1f, 0f), new Vector3(0.62f, 2f, 0.5f), Mat("Locker", new Color(0.35f, 0.42f, 0.4f), tex: Texture("Metal"), tiling: 1f));
            Shape(root, "Vents", PrimitiveType.Cube, new Vector3(0f, 1.7f, 0.255f), Vector3.zero, new Vector3(0.4f, 0.12f, 0.01f), Mat("GeneratorDark", new Color(0.1f, 0.1f, 0.1f)));
        }

        // Metal shelving along X with stuff on it. The bottom shelf is too low to crawl under.
        private static void Rack(Transform parent, Vector3 position, float length)
        {
            var root = Group(parent, "Rack", position, 0f);
            var metal = Mat("RackMetal", new Color(0.3f, 0.45f, 0.6f), tex: Texture("Metal"), tiling: 1f);
            var yellow = Mat("RackBeam", new Color(0.85f, 0.65f, 0.1f));
            for (var x = -length / 2f; x <= length / 2f + 0.01f; x += length / 2f)
                foreach (var z in new[] { -0.45f, 0.45f }) Box(root, "Post", new Vector3(x, 1.5f, z), new Vector3(0.08f, 3f, 0.08f), metal);
            foreach (var y in new[] { 0.15f, 1.1f, 2.05f, 2.95f })
                Box(root, "Shelf", new Vector3(0f, y, 0f), new Vector3(length, 0.05f, 0.95f), yellow);
            Box(root, "KickPlate", new Vector3(0f, 0.08f, 0f), new Vector3(length, 0.16f, 0.95f), yellow);
            for (var bx = -length / 2f + 0.35f; bx < length / 2f - 0.2f; bx += 0.62f) // bottom shelf full of boxes
                Dress(root, "KenneyFurniture/cardboardBoxClosed", new Vector3(bx, 0.18f, 0f), new Vector3(0.58f, 0.7f, 0.8f), (bx * 37f) % 12f, true);
            var seed = Mathf.Abs(position.GetHashCode());
            for (var i = 0; i < (int)length; i++)
            {
                var level = (seed + i) % 3;
                var size = 0.4f + ((seed >> i) & 3) * 0.12f;
                var boxBottom = new Vector3(-length / 2f + 0.5f + i, 0.15f + level * 0.95f + 0.03f, 0f);
                if (Dress(root, i % 3 == 1 ? "KenneyFurniture/cardboardBoxOpen" : "KenneyFurniture/cardboardBoxClosed", boxBottom, Vector3.one * size, (seed + i * 37) % 30, true) == null)
                    Shape(root, "Box", PrimitiveType.Cube, boxBottom + Vector3.up * size / 2f, new Vector3(0f, (seed + i * 37) % 30, 0f), Vector3.one * size, Mat("Cardboard", new Color(0.55f, 0.42f, 0.25f), tex: Texture("Wood"), tiling: 1f));
            }
        }

        private static void ServerRack(Transform parent, Vector3 position)
        {
            var root = Group(parent, "ServerRack", position, 0f);
            Box(root, "Body", new Vector3(0f, 1.1f, 0f), new Vector3(0.9f, 2.2f, 1.1f), Mat("ServerBody", new Color(0.12f, 0.13f, 0.15f), tex: Texture("Metal"), tiling: 1f));
            Dressed(root, "QuaterniusSciFi/Prop_Computer", Vector3.zero, new Vector3(0.9f, 2.2f, 1.1f));
            var led = Mat("LedGreen", new Color(0.2f, 1f, 0.35f), unlit: true);
            for (var i = 0; i < 6; i++)
                Shape(root, "Led", PrimitiveType.Cube, new Vector3(-0.3f + (i % 3) * 0.12f, 0.6f + i * 0.25f, 0.56f), Vector3.zero, new Vector3(0.04f, 0.04f, 0.01f), led);
        }

        private static void Crate(Transform parent, Vector3 position, float size)
        {
            var root = Group(parent, "Crate", position, 0f);
            Box(root, "Body", Vector3.up * size / 2f, Vector3.one * size, Mat("Crate", new Color(0.5f, 0.38f, 0.22f), tex: Texture("Wood"), tiling: 1f));
            var pick = Mathf.Abs(Mathf.RoundToInt(position.x * 7f + position.z * 3f)) % 3;
            Dressed(root, pick == 0 ? "QuaterniusSciFi/Prop_Crate4" : pick == 1 ? "KenneySpaceStation/container" : "KenneyFactory/box-wide", Vector3.zero, Vector3.one * size, pick * 90f);
        }

        private static void Pallet(Transform parent, Vector3 position)
        {
            var root = Group(parent, "Pallet", position, 0f);
            Box(root, "Base", Vector3.up * 0.07f, new Vector3(1.2f, 0.14f, 1f), Mat("Wood", new Color(0.5f, 0.36f, 0.22f), tex: Texture("Wood"), tiling: 1f));
            Shape(root, "PalletLoad", PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(1f, 0.8f, 0.85f), Mat("Wrap", new Color(0.6f, 0.62f, 0.62f), tex: Texture("Concrete"), tiling: 1f));
            Dressed(root, "QuaterniusZombie/Pallet", Vector3.zero, new Vector3(1f, 0.14f, 1.2f), 90f);
            Dress(root, "KenneyFurniture/cardboardBoxClosed", new Vector3(-0.25f, 0.14f, -0.2f), new Vector3(0.5f, 0.5f, 0.5f), 10f, true);
            Dress(root, "KenneyFurniture/cardboardBoxClosed", new Vector3(0.25f, 0.14f, 0.1f), new Vector3(0.55f, 0.55f, 0.55f), -15f, true);
            Dress(root, "KenneyFurniture/cardboardBoxOpen", new Vector3(-0.15f, 0.64f, 0f), new Vector3(0.45f, 0.4f, 0.45f), 30f, true);
        }

        private static void Barrels(Transform parent, Vector3 position, int count)
        {
            var mat = Mat("Barrel", new Color(0.35f, 0.4f, 0.3f), tex: Texture("Rust"), tiling: 1f);
            for (var i = 0; i < count; i++)
            {
                var root = Group(parent, "Barrel", position + new Vector3((i % 2) * 0.75f, 0f, (i / 2) * 0.75f), i * 47f);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Body";
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                go.transform.localScale = new Vector3(0.62f, 0.45f, 0.62f);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                Dressed(root, i % 3 == 2 ? "QuaterniusSciFi/Prop_Barrel_Large" : "QuaterniusZombie/Barrel", Vector3.zero, new Vector3(0.62f, 0.95f, 0.62f));
            }
        }

        private static void Boiler(Transform parent, Vector3 position)
        {
            var root = Group(parent, "Boiler", position, 0f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Body";
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.up * 1.6f;
            go.transform.localScale = new Vector3(2.2f, 1.6f, 2.2f);
            go.GetComponent<Renderer>().sharedMaterial = Mat("Boiler", new Color(0.45f, 0.3f, 0.2f), tex: Texture("Rust"), tiling: 2f);
            Shape(root, "BoilerBand", PrimitiveType.Cylinder, Vector3.up * 2.4f, Vector3.zero, new Vector3(2.3f, 0.08f, 2.3f), Mat("Hazard", Color.white, tex: Texture("Hazard"), tiling: 4f, tilingY: 0.25f));
            Dressed(root, "KenneyFactory/hopper-high-round", Vector3.zero, new Vector3(2.3f, 3.3f, 2.3f));
        }

        private static void Pipe(Transform parent, Vector3 a, Vector3 b, float radius)
        {
            var mid = (a + b) / 2f;
            var length = Vector3.Distance(a, b);
            var go = Shape(parent, "Pipe", PrimitiveType.Cylinder, mid, Vector3.zero, new Vector3(radius * 2f, length / 2f, radius * 2f), Mat("PipeMetal", new Color(0.4f, 0.38f, 0.32f), tex: Texture("Rust"), tiling: 1f));
            go.transform.up = (b - a).normalized;
        }

        private static void Railing(Transform parent, Vector3 position, float length)
        {
            var yellow = Mat("RackBeam", new Color(0.85f, 0.65f, 0.1f));
            Box(parent, "Rail", position + new Vector3(0f, 1f, 0f), new Vector3(length, 0.06f, 0.06f), yellow);
            Shape(parent, "RailMid", PrimitiveType.Cube, position + new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(length, 0.05f, 0.05f), yellow);
            for (var x = -length / 2f; x <= length / 2f + 0.01f; x += 1.5f)
                Box(parent, "RailPost", position + new Vector3(x, 0.5f, 0f), new Vector3(0.06f, 1f, 0.06f), yellow);
        }

        // Floor stripes: the top face spans the whole box, so the bands repeat along its long side, one
        // square tile per stripe width (2026-12-09 응태: they were squashed into thin noise lines).
        private static void Stripe(Transform parent, Vector3 position, Vector3 size)
        {
            Shape(parent, "Hazard", PrimitiveType.Cube, position, Vector3.zero, size, StripeMat(size));
        }

        internal static Material StripeMat(Vector3 size)
        {
            var along = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(size.x, size.z) / Mathf.Max(0.05f, Mathf.Min(size.x, size.z))));
            return size.z >= size.x
                ? Mat("HazardFloorZ" + along, Color.white, tex: Texture("Hazard"), tiling: 1f, tilingY: along)
                : Mat("HazardFloorX" + along, Color.white, tex: Texture("Hazard"), tiling: along, tilingY: 1f);
        }

        private static Transform Group(Transform parent, string name, Vector3 position, float yaw)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            go.localPosition = position;
            go.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }


        // ---------------- ship surfaces (2026-12-09 응태) ----------------
        // The cabin used the flat procedural plate grid; the maps outside use 1024 px photo surfaces with
        // normal and AO maps (Materials/Surfaces). The ship now does too: blue painted hull plates on walls,
        // roof and trims, a treadplate floor and a painted shutter on the door. Big boxes get their own copy
        // with the tiling of their real size so the plates keep a constant scale in metres.
        private const string ShipSurfaceDir = MaterialDir + "/ShipSurfaces";

        private static Material ShipHullMat() => ShipSurface("Surface_MetalDark", 1f, 1f, "ShipHull");

        private static Material ShipSurface(string surface, float u, float v, string name = null)
        {
            name ??= $"{surface.Replace("Surface_", "Ship")}_{u:0.#}x{v:0.#}";
            if (Materials.TryGetValue(name, out var cached) && cached != null) return cached;
            var source = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Materials/Surfaces/{surface}.mat");
            Directory.CreateDirectory(ShipSurfaceDir);
            var path = name == "ShipHull" ? $"{MaterialDir}/ShipHull.mat" : $"{ShipSurfaceDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }
            var perMetre = source.GetTextureScale("_BaseMap");
            material.SetTextureScale("_BaseMap", new Vector2(perMetre.x * u, perMetre.y * v));
            // the hull plates read too dark under the cabin lamps: lift the tint so seams and scratches show
            if (surface == "Surface_MetalDark") material.SetColor("_BaseColor", new Color(0.62f, 0.65f, 0.7f));
            EditorUtility.SetDirty(material);
            Materials[name] = material;
            return material;
        }

        // Gives every big plain box of the cabin (walls, roof, floor, linings, the door leaf) a surface sized to it.
        private static void SkinShip(Transform room, Transform map)
        {
            var targets = new List<Renderer>(room.GetComponentsInChildren<Renderer>(true));
            var floor = map != null ? map.Find("Floor_Ship") : null;
            if (floor != null) targets.Add(floor.GetComponent<Renderer>());
            var door = Object.FindFirstObjectByType<PoweredDoor>();
            if (door != null)
                foreach (var r in door.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Panel") targets.Add(r);
            foreach (var r in targets)
            {
                if (r == null || !r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || mf.sharedMesh.name != "Cube") continue;
                var s = r.transform.lossyScale;
                string surface;
                if (r.name == "Panel") surface = "Surface_MetalShutter";
                else if (r.name == "Floor_Ship") surface = "Surface_FloorMetal";
                else if (r.sharedMaterial != null && r.sharedMaterial.name == "ShipHull" && Mathf.Max(s.x, Mathf.Max(s.y, s.z)) >= 1.5f) surface = "Surface_MetalDark";
                else continue;
                // the big face spans the two larger sides (cube UVs: x-faces run z by y, z-faces x by y, y-faces x by z)
                var (u, v) = s.x <= s.y && s.x <= s.z ? (s.z, s.y) : s.z <= s.x && s.z <= s.y ? (s.x, s.y) : (s.x, s.z);
                r.sharedMaterial = ShipSurface(surface, Mathf.Max(0.5f, Mathf.Round(u * 2f) / 2f), Mathf.Max(0.5f, Mathf.Round(v * 2f) / 2f));
            }
        }
        // ---------------- generated low-res textures ----------------

        private static readonly Dictionary<string, Texture2D> Textures = new();

        // 32x32, point filtered: grime, tiles, plates, grain. Generated once and saved as assets.
        private static Texture2D Texture(string name)
        {
            if (Textures.TryGetValue(name, out var cached) && cached != null) return cached;
            Directory.CreateDirectory(TextureDir);
            var path = $"{TextureDir}/{name}.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var created = texture == null;
            var size = SoftPainted.Contains(name) ? SoftSize : 32;
            var mips = size != 32; // mipmaps keep the finer patterns from shimmering at a distance
            if (created) texture = new Texture2D(size, size, TextureFormat.RGBA32, mips) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            else if (texture.width != size || texture.mipmapCount > 1 != mips) texture.Reinitialize(size, size, TextureFormat.RGBA32, mips);
            // Always repaint (patterns change between versions).
            var random = new System.Random(name.GetHashCode());
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                pixels[y * size + x] = size == 32 ? Pixel(name, x, y, (float)random.NextDouble()) : SoftPixel(name, x, y);
            texture.SetPixels(pixels);
            texture.Apply();
            if (created) AssetDatabase.CreateAsset(texture, path);
            else EditorUtility.SetDirty(texture);
            Textures[name] = texture;
            return texture;
        }

        private static Color Pixel(string name, int x, int y, float noise)
        {
            if (KitPixel(name, x, y, noise, out var kit)) return kit;
            if (RugPixel(name, x, y, noise, out var rug)) return rug;
            var n = noise - 0.5f;
            switch (name)
            {
                case "Tile":
                    var white = ((x / 8) + (y / 8)) % 2 == 0;
                    var grout = x % 8 == 0 || y % 8 == 0;
                    var t = grout ? 0.35f : white ? 0.9f : 0.1f;
                    return Gray(t + n * 0.12f - (noise > 0.93f ? 0.25f : 0f));
                case "Metal":
                    var seam = x % 16 == 0 || y % 16 == 0;
                    var rivet = (x % 16 == 2 || x % 16 == 13) && (y % 16 == 2 || y % 16 == 13);
                    return Gray((seam ? 0.35f : rivet ? 0.85f : 0.6f) + n * 0.1f);
                case "Wood":
                    var grain = Mathf.Sin((y + Mathf.Sin(x * 0.4f) * 2f) * 0.9f) * 0.08f;
                    return new Color(0.62f + grain + n * 0.06f, 0.45f + grain + n * 0.05f, 0.28f + grain * 0.5f);
                case "Wallpaper":
                    // Korean apartment wallpaper: cream with a faint woven texture and tiny scattered flowers,
                    // stained near the floor.
                    var weave = ((x + y) % 4 == 0 ? -0.025f : 0f) + ((x - y) % 6 == 0 ? 0.015f : 0f);
                    var flower = ((x % 16 == 4 && y % 16 == 4) || (x % 16 == 12 && y % 16 == 12)) ? -0.09f : 0f;
                    var stain = y < 8 ? (8 - y) * 0.025f : 0f;
                    return new Color(0.88f + weave + flower * 0.6f - stain + n * 0.04f, 0.84f + weave + flower - stain + n * 0.04f, 0.74f + weave + flower * 0.4f - stain + n * 0.03f);
                case "Jangpan":
                    // oiled-paper vinyl floor: warm ochre, a woven grain and the seam between sheets
                    var grainJ = Mathf.Sin((x * 0.9f + Mathf.Sin(y * 0.5f) * 1.5f)) * 0.035f;
                    var sheetSeam = y % 16 == 0 ? -0.12f : 0f;
                    return new Color(0.82f + grainJ + sheetSeam + n * 0.05f, 0.64f + grainJ + sheetSeam + n * 0.04f, 0.36f + grainJ * 0.5f + sheetSeam + n * 0.03f);
                case "SmallTile":
                    var groutS = x % 4 == 0 || y % 4 == 0;
                    return groutS ? Gray(0.55f + n * 0.05f) : new Color(0.9f + n * 0.06f, 0.86f + n * 0.06f, 0.76f + n * 0.05f);
                case "Epoxy":
                    var scuff = noise > 0.9f ? -0.15f : 0f;
                    var line = y == 1 ? 0.25f : 0f; // a painted walking line
                    return new Color(0.4f + n * 0.05f + scuff + line, 0.62f + n * 0.05f + scuff + line * 0.7f, 0.45f + n * 0.04f + scuff);
                case "Rust":
                    return new Color(0.55f + n * 0.25f, 0.32f + n * 0.15f, 0.18f + n * 0.08f);
                case "Carpet":
                    // office carpet tiles, alternating pile direction
                    var tileC = ((x / 16) + (y / 16)) % 2 == 0 ? 0.04f : -0.04f;
                    return Gray(0.55f + tileC + n * 0.22f);
                case "Hazard":
                    var band = ((x + y) / 6) % 2 == 0;
                    return band ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.08f, 0.08f, 0.08f);
                default: // Concrete
                    var crack = (x == (y * 3 / 5 + 7) % 32 && noise > 0.3f) ? 0.2f : 0f;
                    return Gray(0.62f + n * 0.16f - crack);
            }
        }

        private static Color Gray(float v) => new(v, v, v, 1f);

        // ---------------- softer, hand-painted-looking surfaces ----------------
        // (2026-12-09 응태) The 32px per-pixel noise read as a harsh mosaic next to the painted furniture.
        // Walls, ceilings, door/console metal and hazard stripes get 128px smooth value noise instead:
        // soft grime and gradients, thin seams, worn stripe edges. Still point filtered, so the PS1 look stays.
        private const int SoftSize = 128;
        private static readonly HashSet<string> SoftPainted = new() { "Concrete", "Metal", "Hazard" };

        private static float Lattice(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        // Tileable value noise with `cells` lattice cells across the texture.
        private static float ValueNoise(float x, float y, int cells, int seed)
        {
            var fx = x / SoftSize * cells;
            var fy = y / SoftSize * cells;
            int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            var a = Mathf.Lerp(Lattice(ix, iy, cells, seed), Lattice(ix + 1, iy, cells, seed), tx);
            var b = Mathf.Lerp(Lattice(ix, iy + 1, cells, seed), Lattice(ix + 1, iy + 1, cells, seed), tx);
            return Mathf.Lerp(a, b, ty);
        }

        private static float Fbm(float x, float y, int seed)
            => ValueNoise(x, y, 4, seed) * 0.5f + ValueNoise(x, y, 8, seed + 1) * 0.3f + ValueNoise(x, y, 16, seed + 2) * 0.2f;

        private static Color SoftPixel(string name, int x, int y)
        {
            var grime = Fbm(x, y, 11) - 0.5f;   // broad soft patches
            var fine = ValueNoise(x, y, 32, 7) - 0.5f; // gentle surface tooth
            switch (name)
            {
                case "Metal":
                {
                    // two by two plates per tile: a thin dark seam with a light lip, four soft rivets, faint brushing
                    const int plate = SoftSize / 2;
                    int px = x % plate, py = y % plate;
                    var edge = Mathf.Min(Mathf.Min(px, plate - 1 - px), Mathf.Min(py, plate - 1 - py));
                    var v = 0.6f + grime * 0.14f + fine * 0.03f + Mathf.Sin(y * 0.9f + ValueNoise(x, y, 8, 3) * 6f) * 0.008f;
                    if (edge <= 1) v = 0.36f;
                    else if (edge == 2) v += 0.07f;
                    foreach (var c in new[] { 7, plate - 8 })
                    foreach (var r in new[] { 7, plate - 8 })
                    {
                        var dist = Mathf.Sqrt((px - c) * (px - c) + (py - r) * (py - r));
                        if (dist < 2.5f) v = 0.74f - dist * 0.05f + (py - r) * 0.03f;
                        else if (dist < 3.5f) v -= 0.08f;
                    }
                    return Gray(v);
                }
                case "Hazard":
                {
                    // diagonal yellow/black bands, slightly worn: soft edges and grime scuffing the yellow
                    var phase = ((x + y) % 64 + 64) % 64 / 64f;
                    var stripe = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.08f, phase)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.54f, phase)));
                    var wear = Mathf.Clamp01((Fbm(x, y, 23) - 0.62f) * 4f);
                    var yellow = new Color(0.9f, 0.7f, 0.12f) * (1f + grime * 0.25f);
                    var black = new Color(0.1f, 0.1f, 0.09f) * (1f + grime * 0.4f);
                    var c = Color.Lerp(black, yellow, stripe * (1f - wear * 0.7f));
                    c.a = 1f;
                    return c;
                }
                default: // Concrete: soft blotches and faint vertical streaks
                {
                    var v = 0.6f + grime * 0.18f + fine * 0.04f;
                    v -= Mathf.Clamp01(ValueNoise(x * 4f, y * 0.25f, 16, 5) - 0.7f) * 0.25f;
                    return Gray(v);
                }
            }
        }
    }
}
