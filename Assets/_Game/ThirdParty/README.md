# Third-party assets

All packs here are CC0 1.0 (public domain), except most of `PatchGG` (CC BY 4.0) and `PolyPizza` (CC BY 3.0): free for commercial
use, but their credits must ship with the game (`Assets/StreamingAssets/ThirdPartyCredits.txt`). Each folder keeps the pack's original `License.txt`.
Only the models the level builder uses are copied in; the full packs are not part of the repository.

| Folder | Source | Used for |
| --- | --- | --- |
| `KenneyFurniture` | Kenney, Furniture Kit (kenney.nl) | desks, monitors, chairs, tables, bench, kitchen counter, fridge, boxes, bookcase, small props |
| `KenneyFactory` | Kenney, Factory Kit | boiler hoppers, crates, traffic post |
| `KenneySpaceStation` | Kenney, Space Station Kit | ship consoles, crates |
| `KenneyCityIndustrial` | Kenney, City Kit (Industrial) | not placed yet (tanks, container) |
| `QuaterniusZombie` | Quaternius, Zombie Apocalypse Kit | barrels, pallet, trash bags, cones, pipes, blood decals |
| `QuaterniusHouse` | Quaternius, Ultimate House Interior Pack | night stands, plants, bins |
| `QuaterniusSciFi` | Quaternius, Modular Sci-Fi MegaKit (Standard) | server racks, crates, barrels, floor cables |
| `PolyHaven` | Poly Haven (polyhaven.com), converted by `tools/blender/polyhaven_to_prop.py` | pictures, wall clock, fire extinguishers, power/utility boxes, wall lamps, dead fluorescent fittings, filing cabinets, steel shelving, tool cart, desk paperwork |
| `ItchCC0` | itch.io CC0 packs by 3dmodelscc0, animimostudios and Luana Coppio (magicalgothgirrl); pack links per model in its `License.txt`; converted by `tools/blender/cc0_to_prop.py` | warehouse and machine-room furniture (lockers, drums, pallets, forklift, mixer), vending machine, ATM, safe, fuse boxes |
| `PatchGG` | patch.gg free asset library (NVIDIA SimReady, Polyfork, Amazon Berkeley Objects, Scenario, Poly Haven); source, licence and credit per model in its `License.txt`; converted by `tools/blender/cc0_to_prop.py` | clinic, tyre workshop, USA smoking and games rooms, Japanese sake casks, lanterns and masks, Chinese lions, wall pieces and litter, appliances |
| `PolyPizza` | poly.pizza (Poly by Google and others); licence and credit per model in its `License.txt`; converted by `tools/blender/cc0_to_prop.py` and `grime_bake.py` | household appliances |

The builder (`Assets/_Game/Editor/ElecMoleProps.cs`) keeps the primitive blockout's colliders, fits a model into the
same box, re-tints its materials into `Materials/Prototype/Props/` and imports textures point-filtered at 64-128 px.
