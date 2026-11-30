# Surfaces

Wall, floor and ceiling textures from Poly Haven (https://polyhaven.com, CC0 1.0). Each folder holds a 512 px
albedo and an OpenGL normal map, downscaled from the 1k originals (kept outside the repo in
`C:\Users\user\GameAssets\CC0\polyhaven\textures`).

Used through `Assets/_Game/Editor/ElecMoleSurfaces.cs`: `GetMaterial(SurfaceKind)`, `ApplyTo(root)` (swaps the old
blockout materials and gives each box UVs in metres) and `Box(...)`. Any level builder can call these.

| Folder | Surface |
| --- | --- |
| `plastered_wall_03` | WallPlaster: inner walls |
| `decrepit_wallpaper` | WallWallpaper: partitions inside the homes |
| `concrete_wall_004` | WallConcrete: outer walls, corridors |
| `old_linoleum_flooring_01` | FloorLinoleum: Korean jangpan in dorm and office |
| `wood_floor_worn` | FloorWood (not placed yet) |
| `dirty_carpet` | FloorCarpet |
| `floor_tiles_06` | FloorTile: break room |
| `painted_concrete` | FloorPainted: north corridor |
| `concrete_floor_worn_001` | FloorConcrete |
| `metal_plate_02` | FloorMetal: ship, server, transmitter |
| `ceiling_interior` | Ceiling |
