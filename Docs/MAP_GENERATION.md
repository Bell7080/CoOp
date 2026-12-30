# Stage map generation

Everything outside the crashed ship is generated per stage at runtime. The ship's own cell (floor, hull,
the wall with the powered door at (-18, 0, -19), the CCTV panel, launch button, transmitter)
is the only fixed part of the scene.

## Flow (network)

1. The host's `StageMap` (scene NetworkObject `Proto_StageMap`) draws a **seed**, a **country**
   (Korea / Japan / China / USA: `CountryBag`, all four before one comes again, unless `StageMap.NextCountry` is set), a **difficulty** (the stage number; the
   table below stops at 5, `StageCurve` goes on from there) and, from stage 3 with 20 %, a **special stage**. They are NetworkVariables; `Generation` is written
   last and tells clients the rest has arrived.
2. Every peer runs `MapGenerator.Plan` (deterministic: same seed, same plan) and `MapBuilder.Build`
   (floors, walls, pits, decks, ramps, bridges, furniture, all local and static), then rebuilds the NavMesh
   on the ship map's `NavMeshSurface`. The voxels are `StageMap.BakeVoxel` (8.3 cm, half of Unity's default): with the
   default, narrow lanes between furniture were lost and some rooms could not be reached by creatures.
3. Only the host spawns the networked things from `MapBuild.Spawns`: appliances, ceiling lamps, CCTV cameras,
   swing doors, wardrobes and the creatures (with their batteries).
   Lamps and cameras carry `MapPlaced`, so each peer configures them (lamp colour, camera number, name, room
   bounds, default yaw) from its own plan.
4. The transmitter requirement (`Required`) is worked back from the map: 60 % of the watts of every appliance on it
   (`LevelDef.RequiredShare`, `StageCurve.Settle`). A map that holds too little for `MinRequired` (1500 / 2100 / 2700 /
   3200 / 3700 W, then +12 % a stage) is topped up with more appliances first. What stands behind a power gate and the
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

## Drawn maps

Stage 1 of every country is not laid out by the generator but drawn by hand (`MapPlan.Drawn`): `DrawnMap` (Scripts/Map/
DrawnMap.cs) turns the drawings in `KoreaMap`, `JapanMap`, `ChinaMap` and `UsaMap` into a plan, `MapBuilder.Drawn.cs` builds it.
Korea's stage 2 is drawn as well; the other later stages still use the grid. Adding a country to `DrawnMap.Off` brings its old maps back.

- Korea: a shopping arcade with a home above and a karaoke basement. Japan: an inn with a bath house, a garden and an arcade.
  China: a theatre court with a tea house, a home above and a workshop with a dormitory below. USA: a filling station with a
  repair hall in the middle, a motel above, a bowling alley and a shelter below.
- Each has a fixed part and three wings of three kinds each; with the mirror that is 54 skeletons. The figures below are Korea's.
- Two swing doors into the same room need more than a leaf's length between them: an open leaf shuts the other way off, and
  in a narrow corridor two of them leave no way through. Take the leaf off one of them (2026-12-29).
- The kit's patterned walls and floors repeat every 5 m along and once from floor to ceiling (`MapBuilder.Papered`), whatever
  the length of the piece.

- 18 rooms and 5 corridors on three levels: the shops on the ground, the home half a floor up, the basement half a floor
  down. Rooms are plain rectangles of any size (`PlanRoom.Rect`, `Floor`, `Slope`), not cells.
- The shops on the ground floor are one of three (`KoreaMap.Fronts`), so are the home upstairs (`KoreaMap.Homes`) and the
  basement (`KoreaMap.Cellars`). Each `Wing` has its own rooms, doorways and hole. With the mirror that is 54 skeletons.
  Every seed has `KoreaMap.Rooms`: the hall, the slopes, the back stairs and the laundry. A new front has to meet the ship's
  door (x 0, z 10), the hall's west side (x 15, z 10.2 to 12.2) and the foot of the back stairs (x 13, z 15.5).
- What else the seed changes: layout A or B of each room (A, B or C for the shop and the diner), which doorways have a
  door, one optional doorway (`Wing.Side`), the holes in the walls, loot, lamps, decor.
- `PlanRoom.Cores` are solid blocks inside a room (stub walls, pillars, filled corners): they make L-shaped and split rooms.
- Steam (`SteamVent`, on the `steam_pipe` piece): every 13 s it hisses for 1.8 s, then blows for 3.6 s, 2.4 m far, 4 HP
  per half second. Creatures cannot see through it. It runs on the host's clock, no RPC.
- Within two rooms of the ship no appliance is over 200 W (`MapBuilder.NearShipWatts`): the good loot lies deep.
- 4 or 5 wardrobes a run. In an office, a workshop or a store it is a steel locker (`SwingDoor.SteelLook`): the same prefab and
  hiding place, the look picked on every peer from the room it stands in. New looks: `CoOp/Maps/Refit wardrobe looks`.
- The basement corridor has a double door halfway, and the gallery has one to the home, so that nobody sees 18 m at once.
- Later stages add annexes (`Drawing.Annexes`, one set of wings a stage: stage n has the first n - 1): the building of stage 1
  stays, its seeds too, and each annex meets it in at least two places. A country without a drawing for a stage falls back to the
  grid. An annex has its own slopes (`Wing.Climbs`), may have a room behind a power gate (`Wing.Vault`: the only dead end) and
  holes in the floor (`Draft.Holes`: drawn, never random; furniture keeps 0.3 m off). Korea stage 2: a PC cafe with a server room
  behind the gate, a smoking room whose floor has fallen in and a room on the roof with two stairs, in two layouts (108 skeletons).
- All four countries have an annex for stage 2 (2026-12-30): Korea a PC room and a roof hut, Japan a pachinko hall and a shrine,
  China a print shop and an alley house, the USA a car wash and a house with a garage; two shapes each. Where the shape decides
  which rooms meet the old building, `Wing.Links` names them and `Way.B = "?"` stands for whichever is there (`Wing.LinkWays`).
- In a vault the drawn `spot` / `spots` are kept for the big appliance, so there is always something worth the 100 W behind the gate.
- `Draft.Sky` makes a room a rooftop: its lid and its walls over the parapet (2.2 m, 2.7 m on a side with a doorway) wear
  `NightSky.shader`, drawn by view direction. The walls behind it still stop what is thrown; no decor hangs up there.
- In a passage under 2.6 m wide nothing stands opposite a swing door: a body has to pass between it and the open leaf.
- A swing door needs an opening of exactly 2 m.
- Walls are straight stretches (`PlanSegment`) worked out from the rooms, with one doorway at most in each. Doorways
  without a door are 1.4 m wide: at 1.1 m the creatures cannot pass.
- Room layouts are lists of strings read by `MapBuilder.Arrange`: `"sofa n 12.5"` puts a piece against the north wall
  at 12.5, `"@table 4 6 90"` stands it free at x z with a yaw. A piece that does not fit is logged in
  `MapBuilder.DrawnProblems` (empty for every layout as delivered). The NavMesh climbs over low furniture and a player does
  not: after moving furniture, check that a standing player gets from every doorway of the room to every other one.
- `ElecMolePrototypeSetup.RebuildPieces("washer", ...)` rebuilds single furniture prefabs without the whole map kit.
- The back door (Laundry to WayOut) starts bolted (`SwingDoor.Bolted`, host-owned): it opens from the WayOut side only,
  and stays unbolted after that. A creature breaks the bolt.
- Anything that needs a height uses `plan.FloorAt(point)`; do not assume a floor at y 0.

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

| Level | Grid | Pits | Tall halls | Corridor gaps | Creatures (small + medium + large) | Cameras |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 6 x 4 | 0 | 0 | 0 | 1 + 0 + 0 | 6 |
| 2 | 7 x 4 | 2 | 0 | 0 | 1 + 1 + 1 | 7 |
| 3 | 8 x 5 | 3 | 1 | 1 | 2 + 1 + 1 | 8 |
| 4 | 8 x 6 | 4 | 2 | 2 | 2 + 2 + 1 | 8 |
| 5 | 10 x 6 | 5 | 2 | 3 | 2 + 3 + 1 | 8 |

Creature counts are per grade and come from `CreatureGrades.CountOf`: stage 6 has 2 + 3 + 2, stage 7 and later 2 + 4 + 2.
`FirstOf` of them are there from the start; the others come in by voltage (`MapBuild.Later`, `StageMap.Respawn`).
Which kinds they are is drawn at random for every map, different kinds before a second one of the same. At most one of
each large kind and two of each medium kind are on a map at once. The fan is a medium one and waits in disguise.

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

- `Vaults`: from level 2, 1 or 2 rooms behind a `PowerGate` (100 W opens it), with an appliance of 150 W or more inside. Never on the way
  to anything the round needs.
- One `BreakerPanel` per district, `PowerPuddle` surfaces on wet floors, one overcharged appliance per map.
- If the way on foot from a creature's start room to the ship is cut (pits), the host starts it in the farthest room that does
  lead there (`StageMap.ServerFreeStart`).

## Dressing (MapDecor)

Before the NavMesh bake every peer runs `MapDecor.Dress`: wall pieces (pictures, clocks, fuse boxes, vents, tools),
small things along the walls, pipes and ducts under the 4 m ceilings, riser pipes, rugs, and decals (leaks,
mould, footprints). None of it is a network object, and all of it except the decals is solid: each
prefab carries its own render meshes as colliders. It has its own seeded random, so the layout and the items of a seed do
not depend on it. Pieces stay off doorways, CCTV cameras, wardrobes, holes, whatever furniture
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

## Swing doors (`SwingDoor`, `SwingDoor.Bodies`)

- A tap opens a door away from you or shuts it; held, the nose drags the leaf as before. Wardrobes are the same.
- Seen from above a leaf is a line and a body a circle, so there is an exact angle where they touch. Somebody walking into a
  leaf turns it just ahead of them (at most `TurnLimit`); a leaf that swings or shuts by itself stops against whoever is there.
  The host does it for everybody (`Bodies`), and every owner for their own body on the leaf they see (`ShownAt`).
- Somebody on their way through the opening (`GoesThrough`) finds the leaf opening `LeadRoom` ahead of them, so that it
  never fills their view. Along the wall, or past an open leaf, it moves only when touched.
- Korean doors are whole models (leaves, frame, fixed panel) in the two prefabs' `SwingDoor.Looks`: home, steel, shop and work.
  `StageMap.DoorKindOf` picks one from the rooms on both sides; Japan, China and the USA have four kinds each too. Made by
  `tools/blender/korean_doors.py` (faces) and `make_doors.py` (models), put in with `CoOp/Horror/Refit door looks`
  (keeps the network ids). A leaf with its handles stays within 0.068 m of its middle: the body solver counts on it.
- A leaf that comes back to its frame stays there. Left less than `AjarBelow` open it shuts. Left open where less than
  `NarrowGap` stays past its end (a corridor) it shuts by itself after `CloserAfter`, when nobody is near.
- Walking against a leaf that is open as far as it goes slides you round its end (`FirstPersonController.SlideAlongDoor`).
