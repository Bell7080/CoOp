# Stage map generation

Everything outside the crashed ship is generated per stage at runtime. The ship's own cell (floor, hull,
the wall with the powered door at (-18, 0, -19), the CCTV panel, launch button, transmitter, supply kiosk)
is the only fixed part of the scene.

## Flow (network)

1. The host's `StageMap` (scene NetworkObject `Proto_StageMap`) draws a **seed**, a **country**
   (Korea / Japan / China / USA, random unless `StageMap.NextCountry` is set) and a **difficulty**
   (`clamp(StageMap.NextLevel, 1, 5)`, the stage number). They are NetworkVariables; `Generation` is written
   last and tells clients the rest has arrived.
2. Every peer runs `MapGenerator.Plan` (deterministic: same seed, same plan) and `MapBuilder.Build`
   (floors, walls, pits, decks, ramps, bridges, furniture, all local and static), then rebuilds the NavMesh
   on the ship map's `NavMeshSurface`.
3. Only the host spawns the networked things from `MapBuild.Spawns`: appliances, ceiling lamps, CCTV cameras,
   swing doors, wardrobes, the supply station, the crank and the creatures (with their batteries).
   Lamps and cameras carry `MapPlaced`, so each peer configures them (lamp colour, camera number, name, room
   bounds, default yaw) from its own plan.
4. The transmitter requirement (`Required`) is a share of the watts on the map (`LevelDef.RequiredShare`,
   at least `MinRequired`).

Dev tools: restart = same level, new map; "next level" = level + 1; "other country" / "reroll" redraw.

## Layout

- 12 m cells east of the ship, `Columns x Rows` from the level table. The lobby cell sits in front of the
  ship door.
- Tall 2x2 halls (`Structures`): `Mezzanine` (decks 3.6 m up along two walls, a 30° ramp along the wall) or,
  from level 4, `PitHall` (a pit ring around a 4 x 4 island, one full bridge and one half bridge).
- Merged 2x1 rooms (`BigRooms`), corridors (`CorridorShare`), a randomized spanning tree of doorways plus
  `ExtraLoops`; `DoorChance` of the doorways get swing doors.
- Pits (`PitRooms`): holes 12 m deep (falling below -20 kills), L-shaped from level 3. `CorridorGaps`
  break a corridor arm and leave a 1.6 m bridge.
- Side rooms: some single rooms are split by a partition with an inner doorway.

## Difficulty table (MapLibrary.Levels)

| Level | Grid | Pits | Tall halls | Corridor gaps | Creatures (disguised) | Cameras |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 4 x 3 | 0 | 0 | 0 | 1 (0) | 6 |
| 2 | 5 x 3 | 2 | 0 | 0 | 2 (0) | 7 |
| 3 | 5 x 4 | 3 | 1 | 1 | 2 (1) | 8 |
| 4 | 6 x 4 | 4 | 2 | 2 | 3 (1) | 8 |
| 5 | 6 x 5 | 5 | 3 | 3 | 4 (2) | 8 |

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

## Rebuilding the kit

`CoOp/Setup/Build ElecMole prototype scene` rebuilds the ship, all network prefabs
(`Assets/_Game/Map/Net`, registered in `DefaultNetworkPrefabs`), furniture prefabs and
`Assets/_Game/Map/MapLibrary.asset`. Tune recipes, items and levels in `ElecMoleMapKit.cs`, not in the asset
(the next build overwrites it).
