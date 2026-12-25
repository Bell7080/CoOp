# Stage map generation

Everything outside the crashed ship is generated per stage at runtime. The ship's own cell (floor, hull,
the wall with the powered door at (-18, 0, -19), the CCTV panel, launch button, transmitter, supply kiosk)
is the only fixed part of the scene.

## Flow (network)

1. The host's `StageMap` (scene NetworkObject `Proto_StageMap`) draws a **seed**, a **country**
   (Korea / Japan / China / USA, random unless `StageMap.NextCountry` is set), a **difficulty** (the stage number; the
   table below stops at 5, `StageCurve` goes on from there) and, from stage 3 with 20 %, a **special stage**. They are NetworkVariables; `Generation` is written
   last and tells clients the rest has arrived.
2. Every peer runs `MapGenerator.Plan` (deterministic: same seed, same plan) and `MapBuilder.Build`
   (floors, walls, pits, decks, ramps, bridges, furniture, all local and static), then rebuilds the NavMesh
   on the ship map's `NavMeshSurface`. The voxels are `StageMap.BakeVoxel` (8.3 cm, half of Unity's default): with the
   default, narrow lanes between furniture were lost and some rooms could not be reached by creatures.
3. Only the host spawns the networked things from `MapBuild.Spawns`: appliances, ceiling lamps, CCTV cameras,
   swing doors, wardrobes, the supply station and the creatures (with their batteries).
   Lamps and cameras carry `MapPlaced`, so each peer configures them (lamp colour, camera number, name, room
   bounds, default yaw) from its own plan.
4. The transmitter requirement (`Required`) is worked back from the map: 60 % of the watts of every appliance on it
   (`LevelDef.RequiredShare`, `StageCurve.Settle`). A map that holds too little for `MinRequired` (1500 / 1800 / 2100 /
   2500 / 2900 W, then +15 % a stage) is topped up with more appliances first. What stands behind a power gate and the
   extra of the overcharged appliance are not counted.

Dev tools: restart = same level, new map; "next level" = level + 1; "other country" / "reroll" redraw.

## Layout

- 5 m cells east of the ship (2026-12-10; were 8 m, before that 12 m), `Columns x Rows` from the level
  table. Corridors and doorways are 2 m wide. The lobby cell sits in front of the ship door. The ship itself
  is unchanged.
- Tall 3x3 halls, 15 m (`Structures`): `Mezzanine` (3 m decks 3.6 m up along two walls, a 30° ramp along the
  wall, its foot moved 2.4 m in when a doorway approach blocks it) or, from level 4, `PitHall` (a pit ring
  around a 2.4 x 2.4 island, one full bridge and one half bridge).
- Merged 2x1 rooms (`BigRooms`), corridors (`CorridorShare`), a randomized spanning tree of doorways plus
  `ExtraLoops`; `DoorChance` of the doorways get swing doors.
- Pits (`PitRooms`): holes 12 m deep (falling below -20 kills), L-shaped from level 3. The walkway round one is
  1.7 m wide along walls with a doorway (and along one wall between two opposite doorways), 1.2 m elsewhere;
  nothing stands on it and guard rails sit right at the edge, so a creature (1 m wide) gets past. `CorridorGaps`
  break a corridor arm and leave a 1.4 m bridge.
- Guard rails (`MapBuilder.Rail`) are solid exactly as drawn: posts, a mid bar at 0.55 m, a top bar at 1 m, nothing
  between. Standing and crouched players are stopped, a player lying flat gets under the mid bar (and hangs on the edge
  of a pit), and so do things on the floor. Creatures stay out because the bars leave the bake no headroom.
- Decks are reached over a sloped grating gangway (`MapBuilder.Ramp`), solid as drawn. `MapGenerator.RampFoot` keeps
  the floor at its low end free, and the side beams start 1.2 m up so that one can step on from the side.
- Side rooms: some single rooms are split by a partition with an inner doorway. Every bath is one: a
  2.4 x 1.3 m room at one end of the strip behind a bedroom, office, restaurant or shop (never a whole cell),
  its doorway near one end so the toilet and basin stand together; the rest of the strip is a closet with its
  own doorway or walled off.
- Ceiling lamps: corridors and the lobby hang a caged fluorescent fitting, a bare bulb or an enamel factory
  shade in every country (one of them per map); rooms keep their country's shades.

## Wall tiles (MapDamage, BrokenWall)

The map is composed like a tile map: rooms fill the 5 m cells, and every wall between two cells (and every face of the
mass round a corridor) is a tile with a look of its own. Broken walls are real geometry, never a decal.

1. **Wear.** Every cell has a wear of 0..3. The ship's crash hits the lobby with 3, and `1 + level / 2` other spots get hit
   with 2 or 3. Wear falls off by 1 per cell, so neighbours never differ by more than 1.
2. **Tiles** (`MapDamage.Rules`; caps for levels 1 to 5):

| Tile | What it is | Weight at wear 0 / 1 / 2 / 3 | Most on one map |
| --- | --- | --- | --- |
| Whole | flat wall | 1 / 5 / 1.5 / 0 | |
| Cracked | the plaster split open along a line | 0 / 3 / 2.5 / 1 | |
| Chipped | plaster gone, masonry bare, some bricks missing | 0 / 2 / 4 / 5 | |
| Peephole | two or three single bricks gone right through, 12.5 cm slots: look and reach through, not even a flat mole fits | dealt out first | 2 2 3 3 4 |
| Crawl | a hole at the floor, 0.75 to 0.88 m high: crouch through; creatures (2 m) cannot | dealt out first | 1 2 2 3 4 |
| Breach | the wall has come down, 1.5 m x 2.25 m at least: a way for everybody | with the doorways | 1 1 2 2 3 |

3. **What fits where.**
   - Two holes never share a corner of the building, and a hole's neighbours are never `Whole`.
   - A breach only joins rooms that have two ways in already and none between them. Dead ends stay dead ends, so vaults and
     loot rooms keep their one doorway. A breach is a `PlanDoor` with `Broken` set: furniture, patrols, corridors and the Tab
     map treat it like any doorway.
   - Crawl holes and peepholes need a room on both sides (no corridor mass, bath, vault, partition; crawl holes also no pit
     or ramp). `RoomSurface` keeps the floor in front of them free on both sides.
   - A hole only opens where the room really has a floor on both sides (`MapDamage.Opens` checks `room.Rect`): a side closet
     narrows its room, and the walled-off strip beside it has no floor.
   - Next to a doorway only the 1.5 m beside it is damaged. The walls of a power gate stay whole.
   - Breaker panels and wall dressing keep off broken tiles.
4. **Rooms that belong together.** `MapDamage.Fit` multiplies a recipe's weight for every neighbour through a doorway: kitchen
   and dining room, living room and bedroom, storeroom and workshop go together; a bedroom seldom opens onto a workshop.

`BrokenWallShape` works out the geometry (plain lists, no Unity objects): a 3 cm plaster skin on a 12.5 cm grid with
uneven edges, and behind it the masonry, brick by brick (25 x 12.5 cm bricks between rooms, 50 x 25 cm blocks in the mass
round corridors). Both faces of a wall ask `Open(row, col)` with the same seed, so a hole lines up. `BrokenWall` turns it into
two meshes, each with a MeshCollider of the same mesh. `Rubble` lies along the foot of the wall, solid, out of the NavMesh
bake and beside the way through.

## Difficulty table (MapLibrary.Levels)

| Level | Grid | Pits | Tall halls | Corridor gaps | Creatures (disguised) | Cameras |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 6 x 4 | 0 | 0 | 0 | 1 (0) | 6 |
| 2 | 7 x 4 | 2 | 0 | 0 | 2 (0) | 7 |
| 3 | 8 x 5 | 3 | 1 | 1 | 2 (1) | 8 |
| 4 | 8 x 6 | 4 | 2 | 2 | 3 (1) | 8 |
| 5 | 10 x 6 | 5 | 2 | 3 | 4 (2) | 8 |

At most one TV walker and two power strips are on a map at once (`CreatureGrades`).

Lamps get sparser with the level (1.6 → 0.9 per cell).

## Themes

Each country has its own wall/floor/ceiling materials (generated 32 px PS1 textures: tatami, shoji, red
tile, terrazzo, lacquer dado, striped wallpaper, wood panel, checker...), lamp colours and room recipes with
local room names (`map.room.<Country>.<Area>` in GameText):

- Korea: 90s apartment (jangpan floors, jangnong wardrobes), office, restaurant, supermarket.
- Japan: Showa house (tatami, futon, low table), konbini, small cafe.
- China: street restaurant (round tables), altar living room, electronics workshop.
- USA: suburban house, diner (bar counter, checker floor), garage (covered car, drill press).

A recipe lists `Must` furniture (always placed) and `Optional` furniture (up to `OptionalMax` per cell),
and how many items the room gets.

## Furniture and item spawn zones

Furniture prefabs (`Assets/_Game/Map/Furniture`) are made by `ElecMoleMapKit` from CC0 models (Kenney,
Quaternius, Poly Haven). Each has a `FurniturePiece` (footprint, height, placement Wall/Center/Corner,
areas, front clearance) and `ItemSpawnZone` children found by casting rays through the model:

- rays down find every upward surface (top, each shelf, a cupboard floor), rays up the underside above it,
  so each zone has its own free height;
- the largest rectangle of each surface becomes a zone (kind `Top` if open above, `Shelf` otherwise);
- a surface hidden from the front is `Inside` (only used once the furniture has openable doors).

Items (`MapLibrary.Items`) say which areas they belong in (kitchen things in kitchens and dining rooms,
the TV on tops only, ...), which zone kinds they use, their size, weight per country and level. A zone takes
an item only if it fits (footprint and height) and the zone's areas (or its room's) match.

More furniture and the second versions of rooms (USA mansion, warehouse, abandoned ward) are in
`ElecMoleWorldProps.cs`: `WorldPieceDefs` is the table, `AddWorldRooms` adds the pieces to each country's recipes.
A `Version` splits its room kind's weight, so how often a kind of room comes up does not change. Several recipes may
share one `Area`.

`ElecMolePatchProps.cs` is the same for the patch.gg models: the clinic and the tyre workshop everywhere, the smoking room
and the games room in the USA. `SinglePieces` / `SinglePatchPieces` list what a room never has two of.

### Order and tidiness (v0.27.0)

- `MapBuilder.Furnish` first gives every room its set pieces and `Must` furniture, then puts the wardrobes the level asks
  for against a free wall (`ClosetRank`: bedrooms and living rooms, then offices, dining rooms and halls, then storage,
  shops and utility rooms), then the optional furniture.
- Pieces go next to a neighbour or into a corner when there is room (`snug`), so the middle of a 5 m room stays free.
- In rooms of fewer than 4 cells only 55 % of the accessories that hold nothing and open nothing are placed, and never the
  same one twice. Furniture with item zones, doors or drawers and lure furniture is never thinned out.

### What else is placed

- `Vaults`: from level 2, 1 or 2 rooms behind a `PowerGate` (100 W opens it), with a big appliance inside. Never on the way
  to anything the round needs.
- One `BreakerPanel` per district, `PowerPuddle` surfaces on wet floors, one overcharged appliance per map.
- If the way on foot from a creature's start room to the ship is cut (pits), the host starts it in the farthest room that does
  lead there (`StageMap.ServerFreeStart`).

## Dressing (MapDecor)

Before the NavMesh bake every peer runs `MapDecor.Dress`: wall pieces (pictures, clocks, fuse boxes, vents, tools),
small things along the walls, pipes and ducts under the 4 m ceilings, riser pipes, rugs, and decals (leaks,
mould, footprints). None of it is a network object, and all of it except the decals is solid: each
prefab carries its own render meshes as colliders. It has its own seeded random, so the layout and the items of a seed do
not depend on it. Pieces stay off doorways, CCTV cameras, the supply station, wardrobes, holes, whatever furniture
stands there and the places of the things the host spawns later (`Spawned`), with 0.9 m free in front of what opens.

- Creatures walk around the dressing. Pieces taller than 6 cm on the floor, risers, and boxes that stick out of a wall by
  more than 15 cm below 2 m go under `DecorSolid` (not walkable in the bake), the rest under `Decor` (not in the bake).
- A solid piece needs 1.35 m of free floor in front (`WayPast`) and must not part floor that was one before (`CutsOff`: a
  25 cm grid over 3 m around it, flooded with and without the piece). If a piece blocks something, move or drop the
  placement, never the collider.
- Pieces lower than 27 cm (`Climbed`) can be walked over. They have nothing but their own wall within 0.9 m
  (`OpenAround`, `NearLow`), so there is no nook behind them that only a jump leads out of.
- The torn hull and rubble at the ship's door (`ShipImpactBreach`, in the scene) are solid. Furniture and dressing keep
  off them, and they end before the first side doorways, 1.5 m from the hull.

- `ElecMoleDecorKit.cs` makes `MapLibrary.Decor` (one row per piece: rooms, countries, weight, height on the wall),
  `Decals` (textures in `Art/Decals`, shader `CoOp/MapDecal`, which multiplies the surface under it) and `LampLooks`.
- How much goes into each kind of room is at the top of `MapDecor.Dress`. In rooms of fewer than 4 cells (v0.27.0) that is
  less: about 2 wall pieces per cell and at most one small thing on the floor, all of it within 1.6 m of one spot per
  room (`Ctx.Mess`), close to the wall and turned by no more than 12 degrees. Tall halls keep what they had.
- `LampLooks` only changes the shade of the networked ceiling lamps per country and room (`StageMap.Configure`); the
  lamp, its light and its power work as before.

## Rebuilding the kit

`CoOp/Setup/Build ElecMole prototype scene` rebuilds the ship, all network prefabs
(`Assets/_Game/Map/Net`, registered in `DefaultNetworkPrefabs`), furniture prefabs and
`Assets/_Game/Map/MapLibrary.asset`. Tune recipes, items and levels in `ElecMoleMapKit.cs`, not in the asset
(the next build overwrites it).
