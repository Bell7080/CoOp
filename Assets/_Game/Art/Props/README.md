# Ship props

Made with the Tripo API (paid credits, commercial use allowed under Tripo's terms section 5.2.2; keep Tripo's
embedded AI-generation markers) from text prompts, H3.1 smart low-poly, and converted with
`tools/blender/glb_to_prop.py` (front to +Z, sitting on the floor). Textures are 256 px.

| Model | Used for |
| --- | --- |
| `ShipGenerator` | hand-crank generator body (the primitive rotor/colliders stay underneath) |
| `ShipCctvDesk` | CCTV desk; the live feed quad is placed on its CRT by `FitCctvDesk` |
| `ShipLaunchConsole` | launch button pedestal; the state lamp sits on its mushroom button |
| `ShipMic` | broadcast microphone on the desk |
| `ShipConsole` | the three wall consoles |
| `ShipCoreEngine` | the generator: core engine body (reactor window to the cabin) |
| `ShipCrank` | the generator's hand crank (made in Blender by `tools/blender/make_crank.py`, not Tripo) |
| `KrTV`, `KrMicrowave`, `KrRadio`, `KrFan`, `KrToaster`, `KrKettle`, `KrRiceCooker` | 1990s Korean home appliances over the collectable appliances (charge LED kept on the front) |
| `KrKimchiFridge` | kimchi refrigerator in the break room (decoration) |
| `CctvCam` | wall-mounted CCTV camera on its bracket (static mount; also the ripped-off salvage) |
| `SettleLift` | the old outdoor settlement lift (not used since the 2026-11-26 nose/energy-tank redesign; kept for later) |
| `Door_KR`, `Door_JP`, `Door_CN`, `Door_US` | per-country door leaves fitted over swing doors and wardrobes (Tripo API, H3.1 smart low-poly, 2026-11-29) |
| `Appliances/ap_*` | 30 collectable appliances no free library had, made in Blender by `tools/blender/make_appliances.py` (shapes) and `grime_bake.py` (texture), not Tripo |
| `ShipPorthole`, `ShipPillar`, `ShipRiser` | ship cabin dressing: sealed portholes, corner pillars, riser pipes (Blender, `tools/blender/make_ship_dressing.py`, not Tripo) |
| `ShipEnergyTank` | the main energy tank on the rear hull: caged core, red nose socket, transformer units, ceiling cables (Blender, `tools/blender/make_energy_tank.py`) |

`glb_to_prop.py` also strips stray floating pieces that Tripo sometimes leaves around a model.
