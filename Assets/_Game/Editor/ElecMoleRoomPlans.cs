using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // Hand-drawn floor plans for the lived-in rooms, from the Lethal Company / R.E.P.O. study
    // (Docs/MapReference/README.md): instead of one 18 m hall with a random block in it, a cell is split into
    // rooms you can read at a glance - a bunk room and a living room with the TV, an open-plan office with a
    // filing room and the manager's office behind it, a kitchen and a dining area. Small side rooms with one
    // door are where things pile up (both games' "loot rooms"). Walls are 1 m thick like the other partitions,
    // doorways are 2 m wide with a lintel at 2.6 m.
    // Coordinates are 1 m cells local to the room's cell: ix from its west edge, iz from its south edge
    // (row 1 is 20 m deep, so iz runs to 19 there). Rectangles are inclusive.
    public static partial class ElecMolePrototypeSetup
    {
        private readonly struct CellRect
        {
            public readonly int X0, Z0, X1, Z1;
            public CellRect(int x0, int z0, int x1, int z1) { X0 = x0; Z0 = z0; X1 = x1; Z1 = z1; }
            public bool Contains(int ix, int iz) => ix >= X0 && ix <= X1 && iz >= Z0 && iz <= Z1;
        }

        private sealed class RoomPlan
        {
            public CellRect[] Walls;
            public CellRect[] Doors;   // cut out of the walls, lintel above
            public Vector2[] Lamps;    // local metres from the cell's south-west corner
        }

        private static readonly Dictionary<RoomKind, RoomPlan> RoomPlans = new()
        {
            // Dorm (x -36..-18, z -10..10): a long bunk room along the west wall (the beds, lockers, night stands)
            // behind a wall with two doors; the rest is a TV lounge (south) and a back room with the wardrobes and
            // the table (north), joined by an open passage along the east side from the dorm's two doors.
            [RoomKind.Dorm] = new RoomPlan
            {
                Walls = new[] { new CellRect(5, 0, 5, 19), new CellRect(6, 11, 13, 11) },
                Doors = new[] { new CellRect(5, 4, 5, 5), new CellRect(5, 14, 5, 15) },
                Lamps = new[] { new Vector2(2.6f, 10f), new Vector2(12f, 5f), new Vector2(10f, 16f) },
            },
            // Office B (x -36..-18, z 10..28): open-plan desks in front; behind a wall, a filing room (west) and
            // the manager's office with the radio and a wardrobe (east), each with its own door.
            [RoomKind.OfficeB] = new RoomPlan
            {
                Walls = new[] { new CellRect(0, 12, 17, 12), new CellRect(9, 13, 9, 17) },
                Doors = new[] { new CellRect(3, 12, 4, 12), new CellRect(12, 12, 13, 12) },
                Lamps = new[] { new Vector2(9f, 6f), new Vector2(4.5f, 15.5f), new Vector2(13.5f, 15.5f) },
            },
            // Break room (x 0..18, z -10..10): the kitchen along the north wall (counter, fridges) and the dining
            // area in front, split by a wall with a wide opening facing the server room door.
            [RoomKind.Breakroom] = new RoomPlan
            {
                Walls = new[] { new CellRect(0, 14, 6, 14), new CellRect(12, 14, 17, 14) },
                Doors = new CellRect[0],
                Lamps = new[] { new Vector2(9f, 17.5f), new Vector2(9f, 7f) },
            },
        };

        private static int CellDepth(RoomDef room) => Mathf.RoundToInt(ZRows[room.Row + 1] - ZRows[room.Row]);
        private static int CellWidth(RoomDef room) => Mathf.RoundToInt(XCols[room.Col + 1] - XCols[room.Col]);

        private static bool PlanSolid(RoomPlan plan, int ix, int iz)
        {
            var wall = false;
            foreach (var w in plan.Walls) if (w.Contains(ix, iz)) { wall = true; break; }
            if (!wall) return false;
            foreach (var d in plan.Doors) if (d.Contains(ix, iz)) return false;
            return true;
        }

        private static bool[,] PlanMask(RoomDef room, RoomPlan plan)
        {
            var mask = new bool[CellSize, CellSize];
            for (var ix = 0; ix < CellSize; ix++)
            for (var iz = 0; iz < CellSize; iz++) mask[ix, iz] = !PlanSolid(plan, ix, iz);
            return mask;
        }

        // Thickness of the planned walls. The plan reserves a 1 m strip (the walk mask), the wall itself is a
        // normal 0.3 m interior wall in the middle of it, so doorways have proper reveals instead of 1 m tunnels.
        private const float PlanWallThickness = 0.3f;

        // The planned walls, one box per run between doors, and a lintel over every doorway.
        private static void BuildPlanWalls(Transform parent, RoomDef room, RoomPlan plan, Material material)
        {
            float x0 = XCols[room.Col], z0 = ZRows[room.Row];
            foreach (var w in plan.Walls)
            {
                var horizontal = w.X1 - w.X0 >= w.Z1 - w.Z0; // runs along X
                var from = horizontal ? w.X0 : w.Z0;
                var to = horizontal ? w.X1 : w.Z1;
                var start = -1;
                for (var i = from; i <= to + 1; i++)
                {
                    var solid = i <= to && (horizontal ? PlanSolid(plan, i, w.Z0) : PlanSolid(plan, w.X0, i));
                    if (solid && start < 0) start = i;
                    if (!solid && start >= 0)
                    {
                        var length = i - start;
                        var center = horizontal
                            ? new Vector3(x0 + (start + i) / 2f, WallHeight / 2f, z0 + w.Z0 + 0.5f)
                            : new Vector3(x0 + w.X0 + 0.5f, WallHeight / 2f, z0 + (start + i) / 2f);
                        var size = horizontal ? new Vector3(length, WallHeight, PlanWallThickness) : new Vector3(PlanWallThickness, WallHeight, length);
                        Box(parent, "Partition", center, size, material);
                        start = -1;
                    }
                }
            }
            const float lintelBottom = 2.6f;
            foreach (var d in plan.Doors)
            {
                var horizontal = PlanSolid(plan, d.X0 - 1, d.Z0) || PlanSolid(plan, d.X1 + 1, d.Z0);
                var size = horizontal
                    ? new Vector3(d.X1 - d.X0 + 1, WallHeight - lintelBottom, PlanWallThickness)
                    : new Vector3(PlanWallThickness, WallHeight - lintelBottom, d.Z1 - d.Z0 + 1);
                var center = new Vector3(x0 + (d.X0 + d.X1 + 1) / 2f, lintelBottom + size.y / 2f, z0 + (d.Z0 + d.Z1 + 1) / 2f);
                Shape(parent, "Lintel", PrimitiveType.Cube, center, Vector3.zero, size, material);
            }
        }

        // Is this local cell of a planned room one of its (thin) walls? Things placed against it move up to the wall.
        private static bool IsPlanWallCell(RoomDef room, int ix, int iz) =>
            RoomPlans.TryGetValue(room.Kind, out var plan) && PlanSolid(plan, ix, iz);

        // Trim style of the room a point is in (ElecMoleTrim): wainscot and dark wood in the dorm, painted trim in
        // offices, the break room and the office-like corridors, nothing extra in plant rooms and bare corridors.
        private static ElecMoleTrim.Style TrimStyleAt(Vector3 p)
        {
            foreach (var room in Rooms)
            {
                if (!InCell(room, p)) continue;
                if (!Walkable(p)) return ElecMoleTrim.Style.None; // inside a wall, a block or a corridor's dead space
                switch (room.Kind)
                {
                    case RoomKind.Ship: return ElecMoleTrim.Style.None;
                    case RoomKind.Dorm: return ElecMoleTrim.Style.Home;
                    case RoomKind.OfficeB: case RoomKind.Breakroom: case RoomKind.OfficeA: case RoomKind.CorridorN: return ElecMoleTrim.Style.Office;
                    default: return ElecMoleTrim.Style.Industrial;
                }
            }
            return ElecMoleTrim.Style.None;
        }

        // Suspended tile ceilings where there would be one (offices, the pantry, office corridors, the server room).
        private static void ApplyCeilingStyles()
        {
            var ceilings = GameObject.Find(Prefix + "Ceilings");
            if (ceilings == null) return;
            var tiled = new[] { RoomKind.OfficeA, RoomKind.OfficeB, RoomKind.Breakroom, RoomKind.CorridorN, RoomKind.Server };
            foreach (var kind in tiled)
            {
                var c = ceilings.transform.Find("Ceiling_" + kind);
                if (c != null) c.GetComponent<MeshRenderer>().sharedMaterial = ElecMoleSurfaces.GetMaterial(ElecMoleSurfaces.SurfaceKind.CeilingTiles);
            }
        }

        // Plans are fixed, so a gameplay spot or a piece of furniture inside a planned wall is a mistake in the
        // plan: say so in the build log instead of quietly picking something else.
        private static void CheckPlan(RoomDef room, bool[,] mask, Transform furniture)
        {
            if (CoversReserved(room, mask)) Debug.LogWarning($"[ElecMole] Room plan {room.Kind} covers a gameplay spot or doorway approach");
            if (furniture == null) return;
            foreach (Transform child in furniture)
                if (InCell(room, child.position) && !MaskAt(room, mask, child.position))
                    Debug.LogWarning($"[ElecMole] Room plan {room.Kind}: {child.name} at {child.position} is inside a wall");
        }
    }
}
