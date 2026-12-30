using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CoOpHorror.Gameplay;
using CoOpHorror.Map;
using Unity.AI.Navigation;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoOpHorror.Editor
{
    // The kit the runtime stage map is built from (Docs/MAP_GENERATION.md): everything outside the crashed ship
    // is no longer baked into the scene. This file makes
    //  - the ship's own cell (floor, hull, the wall with the door) - the only fixed part of the map;
    //  - network prefabs of every appliance, the ceiling lamp, the CCTV camera, both swing doors, the walk-in
    //    wardrobe and the creatures (and their batteries), from the same builder
    //    functions the fixed map used;
    //  - furniture prefabs from CC0 models (Kenney, Quaternius, Poly Haven) with mesh colliders and their item
    //    spawn zones found by casting rays through the model: every shelf, counter top and cupboard is its own
    //    zone with its own free height (and "Inside" when a door closes it off);
    //  - the four country themes (generated PS1 textures for their floors and walls), their room recipes, the
    //    item pools and the difficulty table, saved as Assets/_Game/Map/MapLibrary.asset;
    //  - the StageMap object in the scene.
    public static partial class ElecMolePrototypeSetup
    {
        private const string KitDir = "Assets/_Game/Map";
        private const string KitNetDir = KitDir + "/Net";
        private const string KitFurnitureDir = KitDir + "/Furniture";
        private const string LibraryPath = KitDir + "/MapLibrary.asset";

        private const int K = 1 << (int)MapCountry.Korea, J = 1 << (int)MapCountry.Japan, C = 1 << (int)MapCountry.China, U = 1 << (int)MapCountry.Usa, All = K | J | C | U;

        // ---------------- the ship's cell ----------------

        private static Transform BuildShipMap()
        {
            var map = new GameObject(Prefix + "Map").transform;
            var ceilings = new GameObject(Prefix + "Ceilings").transform;
            var wallOuter = Mat("WallConcrete", new Color(0.5f, 0.5f, 0.5f), tex: Texture("Concrete"), tiling: 8f, tilingY: 1.5f);
            var ceiling = Mat("Ceiling", new Color(0.35f, 0.35f, 0.34f), tex: Texture("Concrete"), tiling: 6f);
            var ship = Rooms[0]; // (RoomKind.Ship, 0, 0): x -36..-18, z -28..-10
            var c = ship.Center;
            var size = new Vector3(XCols[1] - XCols[0], 0.5f, ZRows[1] - ZRows[0]);
            Box(map, "Floor_Ship", new Vector3(c.x, -0.25f, c.z), size, FloorMaterial(RoomKind.Ship));
            Box(ceilings, "Ceiling_Ship", new Vector3(c.x, WallHeight + 0.15f, c.z), new Vector3(size.x, 0.3f, size.z), ceiling);
            Box(map, "Wall_South", new Vector3(c.x, WallHeight / 2f, ZRows[0]), new Vector3(size.x + WallThickness, WallHeight, WallThickness), wallOuter);
            Box(map, "Wall_North", new Vector3(c.x, WallHeight / 2f, ZRows[1]), new Vector3(size.x + WallThickness, WallHeight, WallThickness), wallOuter);
            Box(map, "Wall_West", new Vector3(XCols[0], WallHeight / 2f, c.z), new Vector3(WallThickness, WallHeight, size.z + WallThickness), wallOuter);
            // the east wall with the ship's door in the middle (z -19): the generated map starts on the other side
            WallWithDoorAlongZ(map, wallOuter, XCols[1], ZRows[0], ZRows[1], true);
            PreparePropTextures();
            Furnish(map, ship);
            BuildShipBreach(map);
            return map;
        }

        // ---------------- the kit ----------------

        private static void BuildMapKit(NetworkPrefabsList prefabs, Transform map)
        {
            Directory.CreateDirectory(KitNetDir);
            Directory.CreateDirectory(KitFurnitureDir);
            AssetDatabase.Refresh();
            var library = AssetDatabase.LoadAssetAtPath<MapLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<MapLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            // networked fixtures and things to find
            library.LampPrefab = NetPrefab(prefabs, "Lamp", () => { BuildLamp(0, Vector3.zero, new Color(1f, 0.78f, 0.5f)); return Find("Lamp_00"); }, true);
            library.CctvPrefab = NetPrefab(prefabs, "Cctv", () => { BuildCctvCamera(1, Vector3.zero, 0f, 35f); return Find("Cctv_01"); }, true);
            library.SwingDoorDouble = NetPrefab(prefabs, "SwingDoorDouble", () => { BuildSwingDoor(0, new SwingDef(Vector3.zero, false, true)); return Find("SwingDoor_00"); });
            library.SwingDoorSingle = NetPrefab(prefabs, "SwingDoorSingle", () => { BuildSwingDoor(1, new SwingDef(Vector3.zero, false, false)); return Find("SwingDoor_01"); });
            // (SwingDoor.IsWardrobe goes by the name: the prefab's instances are "Wardrobe_Net(Clone)")
            library.WardrobePrefab = NetPrefab(prefabs, "Wardrobe_Net", () => { BuildWardrobe(0, Vector3.zero, 0f); return Find("Wardrobe_00"); });
            library.Items = BuildItems(prefabs);
            library.Creatures = BuildCreatureKit(prefabs, library);

            // structure materials
            library.Hazard = Mat("Hazard", Color.white, tex: Texture("Hazard"), tiling: 4f, tilingY: 0.25f);
            library.Metal = Mat("RackMetal", new Color(0.3f, 0.45f, 0.6f), tex: Texture("Metal"), tiling: 1f);
            library.Grating = Mat("MapGrating", new Color(0.42f, 0.43f, 0.4f), tex: Texture("Grating"), tiling: 4f);
            library.Rust = Mat("PipeMetal", new Color(0.4f, 0.38f, 0.32f), tex: Texture("Rust"), tiling: 1f);
            library.Railing = Mat("RackBeam", new Color(0.85f, 0.65f, 0.1f));
            library.PitWall = Mat("MapPitWall", new Color(0.16f, 0.15f, 0.14f), tex: Texture("PitWall"), tiling: 3f, tilingY: 4f);
            library.Concrete = Mat("WallConcrete", new Color(0.5f, 0.5f, 0.5f), tex: Texture("Concrete"), tiling: 8f, tilingY: 1.5f);
            library.Rubble = Mat("MapRubble", new Color(0.4f, 0.39f, 0.37f), tex: Texture("Concrete"), tiling: 2f);

            netPrefabs = prefabs;
            library.Furniture = BuildFurnitureKit();
            netPrefabs = null;
            library.Themes = AddWorldRooms(BuildThemes());
            BuildDecorKit(library);
            library.Levels = Levels();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            // the scene object
            var stage = NetRoot("StageMap", Vector3.zero, 0f).AddComponent<StageMap>();
            stage.Library = library;
            stage.Surface = map.GetComponent<NavMeshSurface>();
            var ceilings = GameObject.Find(Prefix + "Ceilings");
            stage.CeilingRoot = ceilings != null ? ceilings.transform : null;
            Debug.Log($"[ElecMole] Map kit: {library.Furniture.Length} furniture, {library.Items.Length} items, {library.Creatures.Length} creatures, {library.Themes.Length} themes");
        }

        private static GameObject Find(string name) => GameObject.Find(Prefix + name);

        // Builds a networked object with the scene builder, saves it as a registered network prefab and removes the
        // scene copy. Charge gauges and the map hook are added here (the scene pass that adds them does not see
        // prefabs).
        // Rebuild only these (prefab names); null = everything. What is not named keeps its prefab as it is.
        private static HashSet<string> onlyKit;
        private static bool Kept(string name) => onlyKit != null && !onlyKit.Contains(name);

        // A few changed models without building the whole scene again. "all furniture that uses make_furniture.py" etc. is up to
        // the caller: names are furniture ids, decor ids and "Appliance_<id>".
        public static void RebuildPieces(params string[] names)
        {
            Materials.Clear();
            PropMaterials.Clear();
            AssetDatabase.Refresh();
            PreparePropTextures();
            var library = AssetDatabase.LoadAssetAtPath<MapLibrary>(LibraryPath);
            var prefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            onlyKit = new HashSet<string>(names);
            netPrefabs = prefabs;
            try
            {
                library.Items = BuildItems(prefabs);
                library.Furniture = BuildFurnitureKit();
                BuildDecorKit(library);
            }
            finally { onlyKit = null; netPrefabs = null; }
            EditorUtility.SetDirty(library);
            EditorUtility.SetDirty(prefabs);
            AssetDatabase.SaveAssets();
        }

        private static GameObject NetPrefab(NetworkPrefabsList prefabs, string name, Func<GameObject> build, bool placed = false)
        {
            if (Kept(name) && AssetDatabase.LoadAssetAtPath<GameObject>($"{KitNetDir}/{name}.prefab") is { } kept) return kept;
            var go = build();
            if (go == null) throw new InvalidOperationException("Map kit: could not build " + name);
            go.name = name;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            AddGauge(go);
            ElecMoleHitboxes.FitPrefabRoot(go); // HIGHEST RULE (AGENTS.md): colliders cut from the model
            if (placed && go.GetComponent<MapPlaced>() == null) go.AddComponent<MapPlaced>();
            var path = $"{KitNetDir}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            var validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var no = prefab.GetComponent<NetworkObject>();
            validate?.Invoke(no, null);
            EditorUtility.SetDirty(prefab);
            if (!prefabs.Contains(prefab)) prefabs.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(prefabs);
            return prefab;
        }

        private static void AddGauge(GameObject go)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb is not IChargeGauge || mb.GetComponent<ChargeGauge>() != null) continue;
                var top = 0.4f;
                foreach (var r in mb.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y - mb.transform.position.y);
                mb.gameObject.AddComponent<ChargeGauge>().Height = Mathf.Min(top + 0.25f, 1.6f);
            }
        }

        // ---------------- items ----------------

        // How much bigger than ApplianceScale each map appliance is built (2026-11-29: the small ones read too
        // small at eye height). Kept below the size at which it would stop fitting the zones meant for it: the TV
        // and microwave only just fit their counters and tables as they are, the rice cooker a counter's depth.
        // The fan stays as it is: the fan crawler is disguised at exactly the desk fan's size.
        private static readonly Dictionary<string, float> ItemGrow = new()
        {
            ["tv"] = 1f, ["microwave"] = 1f, ["ricecooker"] = 1.1f, ["radio"] = 1.4f, ["toaster"] = 1.7f, ["kettle"] = 1.6f, ["fan"] = 1f,
        };

        private static float Grow(string id) => ItemGrow.TryGetValue(id, out var g) ? g : 1f;

        // The appliances the map hands out: THE table to add new appliance prefabs to (one row per prefab and
        // the rooms it belongs in; the same prefab may have several rows with other rooms / countries / weights).
        // Footprint and height are the real thing's size before ApplianceScale and ItemGrow; the row scales them
        // like the prefab, so the zone-fit check uses the size the player sees. How many come up per room is the
        // room recipes' ItemsMin / ItemsMax (BuildThemes) and MapBuilder.Items. App takes the real thing's power draw,
        // the model's measured size in the game and how much of that box it fills, and works out what it holds from
        // them (AppliancePower); a row's Watts are its prefab's.
        private static ItemEntry[] BuildItems(NetworkPrefabsList prefabs)
        {
            var dark = Mat("ApplianceDark", new Color(0.12f, 0.12f, 0.13f));
            var light = Mat("ApplianceLight", new Color(0.7f, 0.7f, 0.68f));
            var wood = Mat("ApplianceWood", new Color(0.42f, 0.27f, 0.15f));
            var metal = Mat("ApplianceMetal", new Color(0.6f, 0.62f, 0.66f));
            var red = Mat("ApplianceRed", new Color(0.55f, 0.12f, 0.1f));
            GameObject App(string id, string name, string key, int draw, Vector3 seen, float solid, Material body, Vector3 bc, Vector3 bs) =>
                NetPrefab(prefabs, "Appliance_" + name, () =>
                {
                    var go = BuildAppliance(name, key, AppliancePower.WattsOf(AppliancePower.LitresOf(seen, solid), draw), Vector3.zero, 0f, body, bc, bs).gameObject;
                    go.transform.localScale *= Grow(id);
                    return go;
                });
            var tv = App("tv", "TV", "appliance.tv", 120, new Vector3(0.925f, 0.825f, 0.446f), 1f, dark, new Vector3(0f, 0.3f, 0f), new Vector3(0.75f, 0.55f, 0.45f));
            var microwave = App("microwave", "Microwave", "appliance.microwave", 1000, new Vector3(0.825f, 0.496f, 0.48f), 1f, light, new Vector3(0f, 0.17f, 0f), new Vector3(0.55f, 0.34f, 0.4f));
            var radio = App("radio", "Radio", "appliance.radio", 30, new Vector3(0.773f, 0.546f, 0.299f), 1f, wood, new Vector3(0f, 0.13f, 0f), new Vector3(0.45f, 0.26f, 0.15f));
            var toaster = App("toaster", "Toaster", "appliance.toaster", 800, new Vector3(0.765f, 0.431f, 0.397f), 0.9f, metal, new Vector3(0f, 0.11f, 0f), new Vector3(0.3f, 0.22f, 0.18f));
            var kettle = App("kettle", "Kettle", "appliance.kettle", 1500, new Vector3(0.528f, 0.527f, 0.412f), 0.7f, red, new Vector3(0f, 0.14f, 0f), new Vector3(0.22f, 0.28f, 0.22f));
            var rice = App("ricecooker", "RiceCooker", "appliance.ricecooker", 650, new Vector3(0.507f, 0.452f, 0.627f), 0.8f, light, new Vector3(0f, 0.17f, 0f), new Vector3(0.38f, 0.34f, 0.38f));
            var fan = NetPrefab(prefabs, "Appliance_Fan", () => { BuildFan(Vector3.zero, 0f, DeskFanScale); return Find("Appliance_Fan"); });
            ItemEntry Item(string id, GameObject prefab, MapArea areas, Vector2 footprint, float height, float weight, int countries = All, params ZoneKind[] zones)
            {
                var scale = (id == "fan" ? DeskFanScale : ApplianceScale) * Grow(id);
                return new ItemEntry
                {
                    Id = id, Prefab = prefab, Watts = prefab.GetComponent<Appliance>().Watts, Areas = areas, Footprint = footprint * scale, Height = height * scale, Weight = weight, Countries = countries,
                    Zones = zones.Length > 0 ? zones : new[] { ZoneKind.Top, ZoneKind.Shelf },
                };
            }
            var kitchen = MapArea.Kitchen | MapArea.Dining;
            var originals = new[]
            {
                //    id            prefab     rooms                                                                                  real footprint            height  weight  countries  zones
                // the TV only stands on tops (TV cabinets, sideboards, counters), the rest on shelves too
                Item("tv",         tv,        MapArea.Living | MapArea.Bedroom | MapArea.Dining | MapArea.Shop,                         new Vector2(0.75f, 0.45f), 0.55f,  1.6f,   All, ZoneKind.Top),
                Item("microwave",  microwave, kitchen | MapArea.Office | MapArea.Shop,                                                 new Vector2(0.55f, 0.4f),  0.34f,  1f),
                Item("radio",      radio,     MapArea.Living | MapArea.Bedroom | MapArea.Office | MapArea.Workshop | MapArea.Shop | MapArea.Utility | MapArea.Storage, new Vector2(0.45f, 0.15f), 0.26f, 1.3f),
                Item("fan",        fan,       MapArea.Office | MapArea.Bedroom | MapArea.Living | MapArea.Workshop | MapArea.Shop,      new Vector2(0.5f, 0.4f),   1.05f,  1.1f,   All, ZoneKind.Top),
                Item("toaster",    toaster,   kitchen,                                                                                 new Vector2(0.3f, 0.18f),  0.22f,  1f,     K | U, ZoneKind.Top, ZoneKind.Shelf),
                Item("toaster",    toaster,   kitchen,                                                                                 new Vector2(0.3f, 0.18f),  0.22f,  0.3f,   J | C, ZoneKind.Top, ZoneKind.Shelf),
                Item("kettle",     kettle,    kitchen | MapArea.Office | MapArea.Workshop,                                             new Vector2(0.22f, 0.22f), 0.28f,  0.9f),
                Item("ricecooker", rice,      kitchen,                                                                                 new Vector2(0.38f, 0.38f), 0.34f,  1.4f,   K | J | C),
                Item("ricecooker", rice,      kitchen,                                                                                 new Vector2(0.38f, 0.38f), 0.34f,  0.3f,   U),
                // kitchen things also turn up in storerooms (piled on the shelves), rarely
                Item("microwave",  microwave, MapArea.Storage,                                                                         new Vector2(0.55f, 0.4f),  0.34f,  0.25f,  All, ZoneKind.Shelf),
                Item("tv",         tv,        MapArea.Storage,                                                                         new Vector2(0.75f, 0.45f), 0.55f,  0.25f,  All, ZoneKind.Shelf, ZoneKind.Top),
            };
            // the wider roster (ElecMoleAppliances.cs, already sized there: ItemGrow is for the originals only)
            var items = new List<ItemEntry>(originals);
            items.AddRange(ExtraApplianceItems(prefabs));
            return items.ToArray();
        }

        // ---------------- creatures ----------------

        private static CreatureEntry[] BuildCreatureKit(NetworkPrefabsList prefabs, MapLibrary library)
        {
            GameObject battery = null;
            GameObject Creature(string root, string brain, Action build)
            {
                return NetPrefab(prefabs, "Creature_" + brain, () =>
                {
                    build();
                    var go = Find(root);
                    var monster = go.GetComponent<TempMonster>();
                    // the battery and the route are made per map by the stage map; keep one battery as a prefab
                    var cell = Find(brain + "Battery");
                    if (cell != null)
                    {
                        if (battery == null)
                        {
                            cell.transform.position = Vector3.zero;
                            battery = NetPrefab(prefabs, "CreatureBattery", () => cell);
                        }
                        else Object.DestroyImmediate(cell);
                    }
                    var route = Find(brain + "Route");
                    if (route != null) Object.DestroyImmediate(route);
                    monster.Battery = null;
                    monster.Waypoints = Array.Empty<Transform>();
                    return go;
                });
            }
            var tv = Creature("Creature_TvWalker", "TvWalker", () => BuildTvWalker(Vector3.zero, new[] { Vector3.zero }));
            var spider = Creature("Creature_ClockSpider", "ClockSpider", () => BuildClockSpider(Vector3.zero, new[] { Vector3.zero }));
            var crawler = Creature("Creature_FanCrawler", "FanCrawler", () =>
            {
                var fan = BuildFanCrawler(Vector3.zero, new[] { Vector3.zero });
                DisguiseAsDeskFan(fan, 0f);
            });
            library.BatteryPrefab = battery;
            return WithNewCreatures(prefabs, new[]
            {
                new CreatureEntry { Id = "tvwalker", Prefab = tv, MinLevel = 1, Weight = 1f },
                new CreatureEntry { Id = "clockspider", Prefab = spider, MinLevel = 2, Weight = 1f },
                new CreatureEntry { Id = "fancrawler", Prefab = crawler, MinLevel = 3, Weight = 1f, Disguised = true, Areas = MapArea.Office | MapArea.Bedroom | MapArea.Living | MapArea.Workshop, Footprint = new Vector2(0.5f, 0.4f) * DeskFanScale, Height = 1.05f * DeskFanScale },
            });
        }

        // ---------------- levels ----------------

        private static LevelDef[] Levels() => new[]
        {
            // (8 m cells since 2026-11-29: more, smaller rooms over about the same or a little less floor than the
            // 12 m grids had - L1 1536 m2 was 1728, L5 3840 was 4320; tall halls are 3x3 cells)
            // 1: small, flat, bright, one TV walker
            new LevelDef { Columns = 6, Rows = 4, ExtraLoops = 2, CorridorShare = 0.2f, BigRooms = 2, PitRooms = 0, CorridorGaps = 0, Structures = 0, Creatures = 1, DisguisedCreatures = 0, Cameras = 6, LampsPerCell = 1.6f, DoorChance = 0.3f, Wardrobes = 2, RequiredShare = 0.6f, MinRequired = 1500 },
            // 2: holes in the floor of a couple of rooms
            new LevelDef { Columns = 7, Rows = 4, ExtraLoops = 3, CorridorShare = 0.22f, BigRooms = 2, PitRooms = 2, CorridorGaps = 0, Structures = 0, Creatures = 2, DisguisedCreatures = 0, Cameras = 7, LampsPerCell = 1.4f, DoorChance = 0.35f, Wardrobes = 3, RequiredShare = 0.6f, MinRequired = 2100 },
            // 3: the first tall hall (decks, stairs), a fan waiting on a desk, broken corridors
            new LevelDef { Columns = 8, Rows = 5, ExtraLoops = 3, CorridorShare = 0.22f, BigRooms = 3, PitRooms = 3, CorridorGaps = 1, Structures = 1, Creatures = 2, DisguisedCreatures = 1, Cameras = 8, LampsPerCell = 1.2f, DoorChance = 0.4f, Wardrobes = 3, RequiredShare = 0.6f, MinRequired = 2700 },
            // 4: a pit hall with bridges and an island, more holes, three walkers
            new LevelDef { Columns = 8, Rows = 6, ExtraLoops = 4, CorridorShare = 0.22f, BigRooms = 3, PitRooms = 4, CorridorGaps = 2, Structures = 2, Creatures = 3, DisguisedCreatures = 1, Cameras = 8, LampsPerCell = 1.05f, DoorChance = 0.45f, Wardrobes = 4, RequiredShare = 0.6f, MinRequired = 3200 },
            // 5: big, dark, collapsing, crowded
            new LevelDef { Columns = 10, Rows = 6, ExtraLoops = 5, CorridorShare = 0.2f, BigRooms = 4, PitRooms = 5, CorridorGaps = 3, Structures = 2, Creatures = 4, DisguisedCreatures = 2, Cameras = 8, LampsPerCell = 0.9f, DoorChance = 0.5f, Wardrobes = 4, RequiredShare = 0.6f, MinRequired = 3700 },
        };

        // ---------------- furniture ----------------

        // One part of a furniture prefab: a model, where it stands (bottom centre, prefab space, front +Z), its own
        // turn, and its size: a box to fit (non-uniform) or a height to scale to (uniform), or as modelled.
        private readonly struct Part
        {
            public readonly string Model;
            public readonly Vector3 At;
            public readonly float Yaw;
            public readonly Vector3 Box;
            public readonly float Height;
            public readonly bool Zones;
            public readonly float Scale;     // on top of the size above: small dressing props are drawn bigger
            public Part(string model, Vector3 at = default, float yaw = 0f, Vector3 box = default, float height = 0f, bool zones = true, float scale = 1f)
            { Model = model; At = at; Yaw = yaw; Box = box; Height = height; Zones = zones; Scale = scale; }
        }

        // Small things riding on a table or shelf as decoration are drawn this much bigger than real (2026-11-29:
        // at real size they vanished at first-person eye height).
        private const float PropGrow = 1.7f;

        private sealed class PieceDef
        {
            public string Id;
            public Part[] Parts;
            public FurniturePlacement Placement = FurniturePlacement.Wall;
            public MapArea Areas;
            public int Countries = All;
            public float Clear = 0.9f;
            public int Max = 2;
            public bool Zones = true;
            public MapArea ZoneAreas = MapArea.None;
            public float Weight = 1f;
        }

        // Kenney furniture faces local -Z (KF turns it round to the prefabs' +Z front); Poly Haven and Quaternius
        // face +Z (Poly Haven's glTF front).
        private const float KF = 180f;
        private static string KN(string name) => "KenneyFurniture/" + name;
        // 2026-12-29 (우성: replace every asset the review marked): the flat Kenney / Quaternius pieces modelled again, worn and
        // textured, at real sizes (tools/blender/make_furniture.py). Same ids, so rooms and layouts did not have to change.
        private static string KR(string name) => $"{ShipPropDir}/Furniture/kr_{name}/kr_{name}";
        private static string FN(string name) => $"{ShipPropDir}/Furniture/fn_{name}/fn_{name}";
        private static string QH(string name) => "QuaterniusHouse/" + name;

        private static PieceDef P(string id, MapArea areas, int countries, FurniturePlacement placement, params Part[] parts) =>
            new() { Id = id, Areas = areas, Countries = countries, Placement = placement, Parts = parts };

        private static PieceDef[] PieceDefs()
        {
            var W = FurniturePlacement.Wall;
            var Ce = FurniturePlacement.Center;
            var Co = FurniturePlacement.Corner;
            const MapArea Liv = MapArea.Living, Bed = MapArea.Bedroom, Kit = MapArea.Kitchen, Din = MapArea.Dining, Bath = MapArea.Bath,
                Off = MapArea.Office, Shop = MapArea.Shop, Sto = MapArea.Storage, Uti = MapArea.Utility, Wor = MapArea.Workshop, Hall = MapArea.Hall;
            PieceDef Max(PieceDef d, int max) { d.Max = max; return d; }
            PieceDef Clear(PieceDef d, float clear) { d.Clear = clear; return d; }
            PieceDef NoZones(PieceDef d) { d.Zones = false; return d; }
            PieceDef ZoneAreas(PieceDef d, MapArea a) { d.ZoneAreas = a; return d; }
            var list = new List<PieceDef>
            {
                // ---- every country ----
                ZoneAreas(Max(P("counter", Kit | Din | Shop, All, W, new Part(FN("counter"))), 4), Kit | Din),
                ZoneAreas(Max(P("counter_upper", Kit, All, W,
                    new Part(FN("counter_upper"))), 4), Kit | Din),
                Max(P("counter_sink", Kit, All, W, new Part(FN("counter_sink"))), 1),
                Max(P("stove", Kit, K | J | U, W, new Part(FN("stove"))), 1),
                Max(P("electric_stove", Kit, C | J, W, new Part(PH("electric_stove"))), 2),
                // (2026-11-29 scale pass: real sizes - tables 0.76 m, a fridge 1.8 m - see Logs/rooms/scale/sizes.md)
                Max(P("fridge", Kit | Shop, All, W, new Part(FN("fridge"))), 1),
                Max(P("fridge_small", Kit | Off | Bed | Shop, All, W, new Part(FN("fridge_small"))), 1),
                Max(P("table", Din | Kit | Off | Wor, All, Ce, new Part(FN("table"))), 2),
                Max(P("desk", Off | Wor | Bed, All, W,
                    new Part(FN("desk"))), 4),
                ZoneAreas(Max(P("tv_cabinet", Liv | Bed, All, W, new Part(FN("tv_cabinet"))), 1), Liv | Bed),
                Max(P("bookcase_low", Liv | Off | Bed | Shop, All, W, new Part(FN("bookcase_low"))), 2),
                Max(P("bookcase", Off | Liv | Sto | Shop, All, W, new Part(FN("bookcase"))), 2),
                Max(P("bookcase_doors", Off | Bed, All, W, new Part(FN("bookcase_doors"))), 1),
                Max(P("side_table", Liv | Bed | Off, All, W, new Part(FN("side_table"))), 2),
                NoZones(Max(P("sofa", Liv, K | J, W, new Part(FN("sofa"))), 1)),
                NoZones(Max(P("bed_single", Bed, K | U | C, W, new Part(FN("bed_single"))), 2)),
                NoZones(Max(P("bed_bunk", Bed, K | C | J, W, new Part(FN("bed_bunk"))), 2)),
                NoZones(Max(P("bed_double", Bed, U | K, W, new Part(FN("bed_double"))), 1)),
                Max(P("nightstand", Bed, All, W, new Part(FN("nightstand"))), 2),
                Max(P("drawer3", Bed | Liv, U | K, W, new Part(FN("drawer3"))), 1),
                Max(P("washer", Uti | Bath, All, W, new Part(FN("washer"))), 2),
                Max(P("washer_stack", Uti, All, W, new Part(FN("washer_stack"))), 1),
                NoZones(Max(P("toilet", Bath, All, W, new Part(FN("toilet"))), 1)),
                NoZones(Max(P("bathtub", Bath, All, W, new Part(FN("bathtub"))), 1)),
                Max(P("bath_sink", Bath | Uti, All, W, new Part(FN("bath_sink"))), 1),
                Max(P("bath_cabinet", Bath, All, W, new Part(FN("bath_cabinet"))), 1),
                Max(P("steel_shelf", Sto | Shop | Uti | Wor | Kit, All, W, new Part(PH("steel_frame_shelves_01"))), 4),
                Max(P("steel_shelf_narrow", Sto | Uti | Bath, All, W, new Part(PH("steel_frame_shelves_02"))), 3),
                Max(P("steel_shelf_wide", Sto | Shop | Uti | Wor, All, W, new Part(PH("steel_frame_shelves_03"))), 3),
                Max(P("tool_cart", Wor | Uti | Sto, All, W, new Part(PH("tool_cart"))), 2),
                Max(P("storage_cart", Wor | Sto, All, W, new Part(PH("industrial_storage_cart"))), 1),
                Max(P("tool_chest", Wor | Uti, All, W, new Part(PH("metal_tool_chest"))), 1),
                Max(P("worn_rack", Sto | Uti | Wor | Kit, C | U | K, W, new Part(PH("worn_metal_rack"))), 2),
                Max(P("filing", Off, All, W, new Part(FN("filing"))), 2),
                Max(P("painted_cabinet", Liv | Off | Kit, K | J, W, new Part(PH("painted_wooden_cabinet"))), 1),
                Max(P("crate_stack", Sto | Uti, All, Ce, new Part(FN("crate_stack"))), 3),
                NoZones(Max(P("barrel", Uti | Sto | Wor, U | C, Co, new Part(PH("Barrel_01"))), 3)),
                NoZones(Max(P("plant", Liv | Hall | Off, All, Co, new Part(FN("plant"))), 1)),
                NoZones(Max(P("trash", Kit | Off | Hall, All, Co, new Part(FN("trash"))), 1)),
                NoZones(Max(P("lamp_floor", Liv | Bed, All, Co, new Part(FN("lamp_floor"))), 1)),
                NoZones(Max(P("bench", Hall, All, W, new Part(FN("bench"))), 2)),
                NoZones(Max(P("coat_rack", Hall | Bed, All, Co, new Part(FN("coat_rack"))), 1)),
                Max(P("register_counter", Shop | Din, All, W,
                    new Part(FN("register_counter")),
                    new Part(PH("CashRegister_01"), new Vector3(-0.22f, 1.05f, -0.05f), 0f, zones: false, scale: 1.5f)), 1),

                // ---- Korea: a 90s apartment block and the office upstairs ----
                Max(P("jangnong", Bed | Liv, K, W, new Part(FN("jangnong"))), 1),
                // a burst heating pipe: only where a drawn map asks for it (SteamVent)
                P("steam_pipe", 0, K, W, new Part(FN("steam_pipe"), zones: false)),
                // Japan (2026-12-29, tools/blender/furniture_japan.py): the inn, the lane and the bath house. 0: only where the
                // drawing puts them (JapanMap)
                NoZones(P("jp_pine", 0, J, Ce, new Part(FN("jp_pine")))),
                NoZones(P("jp_bamboo", 0, J, W, new Part(FN("jp_bamboo")))),
                NoZones(P("jp_tsukubai", 0, J, W, new Part(FN("jp_tsukubai")))),
                NoZones(P("jp_hokora", 0, J, W, new Part(FN("jp_hokora")))),
                NoZones(Max(P("jp_gachapon", Shop | Hall, J, W, new Part(FN("jp_gachapon"))), 1)),
                NoZones(Max(P("jp_getabako", Hall, J, W, new Part(FN("jp_getabako"))), 1)),
                Max(P("jp_magazines", Shop, J, W, new Part(FN("jp_magazines"))), 1),
                Max(P("jp_booth", Din, J, W, new Part(FN("jp_booth"))), 2),
                Max(P("jp_bar", Din, J, W, new Part(FN("jp_bar"))), 1),
                P("jp_banquet", 0, J, Ce, new Part(FN("jp_banquet"))),
                NoZones(Max(P("jp_byobu", Liv | Bed, J, W, new Part(FN("jp_byobu"))), 1)),
                Max(P("jp_tansu", Liv | Bed, J, W, new Part(FN("jp_tansu"))), 1),
                Max(P("jp_kotatsu", Liv, J, Ce, new Part(FN("jp_kotatsu"))), 1),
                Max(P("jp_butsudan", Liv, J, W, new Part(FN("jp_butsudan"))), 1),
                Max(P("jp_futon_shelf", Bed | Sto, J, W, new Part(FN("jp_futon_shelf"))), 1),
                P("jp_basket_shelf", 0, J, W, new Part(FN("jp_basket_shelf"))),
                P("jp_ofuro", 0, J, Ce, new Part(FN("jp_ofuro"), zones: false)),
                P("jp_wash", 0, J, W, new Part(FN("jp_wash"), zones: false)),
                NoZones(P("jp_boiler", 0, J | C | U, W, new Part(FN("jp_boiler")))),
                P("jp_pachinko", 0, J, W, new Part(FN("jp_pachinko"), zones: false)),
                NoZones(P("jp_island", 0, J, Ce, new Part(FN("jp_island")))),
                P("jp_prize", 0, J, W, new Part(FN("jp_prize"))),
                NoZones(P("jp_balls", 0, J, W, new Part(FN("jp_balls")))),
                NoZones(P("jp_torii", 0, J, Ce, new Part(FN("jp_torii")))),
                NoZones(P("jp_saisen", 0, J, W, new Part(FN("jp_saisen")))),
                // China (tools/blender/furniture_china.py): the lane, the theatre, the sweatshop
                // Korea, stage 2 (tools/blender/furniture_korea.py): the PC cafe and the roof
                P("kr_pcdesk", 0, K, W, new Part(FN("kr_pcdesk"), zones: false)),
                NoZones(P("kr_watertank", 0, K, W, new Part(FN("kr_watertank")))),
                NoZones(P("kr_dryrack", 0, K, W, new Part(FN("kr_dryrack")))),
                Max(P("cn_medicine", Shop, C, W, new Part(FN("cn_medicine"))), 2),
                Max(P("cn_baxian", Din | Liv, C, Ce, new Part(FN("cn_baxian"))), 2),
                Max(P("cn_wok", Kit, C, W, new Part(FN("cn_wok"))), 1),
                Max(P("cn_steamers", Kit | Din, C, W, new Part(FN("cn_steamers"))), 1),
                Max(P("cn_mahjong", Liv, C, Ce, new Part(FN("cn_mahjong"))), 1),
                Max(P("cn_sewing", Wor, C, W, new Part(FN("cn_sewing"))), 2),
                Max(P("cn_fabric", Wor | Sto, C, W, new Part(FN("cn_fabric"))), 1),
                P("cn_bunk", 0, C, W, new Part(FN("cn_bunk"))),
                P("cn_canopy", 0, C, W, new Part(FN("cn_canopy"))),
                NoZones(P("cn_drum", 0, C, W, new Part(FN("cn_drum")))),
                Max(P("cn_trunks", Sto, C, W, new Part(FN("cn_trunks"))), 1),
                NoZones(P("cn_costumes", 0, C, W, new Part(FN("cn_costumes")))),
                Max(P("cn_mirror", Bed, C, W, new Part(FN("cn_mirror"))), 1),
                NoZones(P("cn_spears", 0, C, W, new Part(FN("cn_spears")))),
                NoZones(Max(P("cn_lantern", Hall | Din, C, W, new Part(FN("cn_lantern"))), 1)),
                Max(P("cn_shrine", Liv, C, W, new Part(FN("cn_shrine"))), 1),
                NoZones(P("cn_censer", 0, C, W, new Part(FN("cn_censer")))),
                Max(P("cn_pawn", Shop, C, W, new Part(FN("cn_pawn"))), 1),
                NoZones(Max(P("cn_bicycle", Hall, C, W, new Part(FN("cn_bicycle"))), 1)),
                NoZones(Max(P("cn_lotus", Hall, C, W, new Part(FN("cn_lotus"))), 1)),
                NoZones(Max(P("cn_briquette", Hall | Kit, C, W, new Part(FN("cn_briquette"))), 1)),
                NoZones(P("cn_seats", 0, C, Ce, new Part(FN("cn_seats")))),
                P("cn_press", 0, C, Ce, new Part(FN("cn_press"))),
                P("cn_typecase", 0, C, W, new Part(FN("cn_typecase"), zones: false)),
                P("cn_paper", 0, C, W, new Part(FN("cn_paper"))),
                P("cn_cutter", 0, C, W, new Part(FN("cn_cutter"))),
                // America (tools/blender/furniture_usa.py): the filling station, the motel, the bowling alley
                Max(P("us_booth", Din, U, W, new Part(FN("us_booth"))), 2),
                Max(P("us_counter", Din, U, W, new Part(FN("us_counter"))), 1),
                NoZones(Max(P("us_jukebox", Din | Liv, U, W, new Part(FN("us_jukebox"))), 1)),
                Max(P("us_griddle", Kit, U, W, new Part(FN("us_griddle"))), 1),
                NoZones(P("us_gaspump", 0, U, W, new Part(FN("us_gaspump")))),
                P("us_pickup", 0, U, Ce, new Part(FN("us_pickup"), zones: false)),
                Max(P("us_toolwall", Wor, U, W, new Part(FN("us_toolwall"))), 1),
                P("us_motelbed", 0, U, W, new Part(FN("us_motelbed"))),
                Max(P("us_tvdresser", Bed, U, W, new Part(FN("us_tvdresser"))), 1),
                NoZones(Max(P("us_icebox", Hall, U, W, new Part(FN("us_icebox"))), 1)),
                NoZones(P("us_lane", 0, U, Ce, new Part(FN("us_lane")))),
                Max(P("us_ballrack", Liv, U, W, new Part(FN("us_ballrack"))), 1),
                NoZones(Max(P("us_pinball", Liv, U, W, new Part(FN("us_pinball"))), 1)),
                Max(P("us_backbar", Din, U, W, new Part(FN("us_backbar"))), 1),
                Max(P("us_cans", Sto, U, W, new Part(FN("us_cans"))), 1),
                Max(P("us_radio", Off, U, W, new Part(FN("us_radio"))), 1),
                NoZones(Max(P("us_popcorn", Shop, U, W, new Part(FN("us_popcorn"))), 1)),
                NoZones(Max(P("us_claw", Shop, U, W, new Part(FN("us_claw"))), 1)),
                NoZones(P("us_brush", 0, U, W, new Part(FN("us_brush")))),
                NoZones(P("us_vacuum", 0, U, W, new Part(FN("us_vacuum")))),
                NoZones(P("us_mower", 0, U, W, new Part(FN("us_mower")))),
                NoZones(P("us_grill", 0, U, W, new Part(FN("us_grill")))),
                NoZones(P("us_crib", 0, U, W, new Part(FN("us_crib")))),
                NoZones(P("us_furnace", 0, U, Ce, new Part(FN("us_furnace")))),
                P("us_bunk", 0, U, W, new Part(FN("us_bunk"))),
                // (what used to be called jangnong: a western hutch, at home in a kitchen)
                Max(P("old_hutch", Kit | Din, K, W, new Part(PH("painted_wooden_cabinet_02"))), 1),
                Max(P("vintage_drawer", Bed | Liv, K | J, W, new Part(PH("vintage_wooden_drawer_01") + Open)), 1),
                ZoneAreas(Max(P("tv_sideboard", Liv, K | U, W, new Part(PH("modern_wooden_cabinet"))), 1), Liv),
                // a low table (0.35 m, 1.2 m long) with flat zabuton cushions round it - no pillows on the floor
                Clear(Max(P("low_table_set", Liv | Din, K | J, Ce,
                    new Part(FN("low_table")),
                    new Part("prim:zabuton", new Vector3(-0.3f, 0f, 0.75f), 4f, new Vector3(0.6f, 0.09f, 0.6f), zones: false),
                    new Part("prim:zabuton", new Vector3(0.32f, 0f, 0.76f), -3f, new Vector3(0.6f, 0.09f, 0.6f), zones: false),
                    new Part("prim:zabuton", new Vector3(0f, 0f, -0.75f), 2f, new Vector3(0.6f, 0.09f, 0.6f), zones: false)), 1), 0.4f),
                Max(P("office_desk", Off | Wor, K | C | U, W, new Part(PH("metal_office_desk"))), 4),
                Clear(Max(P("school_desk", Off, K | J, Ce,
                    new Part(PH("SchoolDesk_01")),
                    new Part(PH("SchoolChair_01"), new Vector3(0f, 0f, 0.55f), 180f, zones: false)), 6), 0.3f),

                // ---- Japan: a Showa-era house and the konbini on the corner ----
                Max(P("nightstand_wood", Bed, J | K, W, new Part(PH("painted_wooden_nightstand"))), 2),
                Max(P("wood_shelves", Liv | Kit | Bed, J | K, W, new Part(PH("painted_wooden_shelves"))), 2),
                Max(P("display_shelves", Liv | Shop, J | C, W, new Part(PH("wooden_display_shelves_01"), yaw: 90f)), 2),
                Clear(Max(P("konbini_shelf", Shop, J | U | K, Ce, new Part(FN("konbini_shelf"))), 4), 1.2f),
                // a futon laid on the tatami (the old day bed stood 1.1 m tall): mattress, quilt, pillow
                NoZones(Max(P("futon_bed", Bed, J, W,
                    new Part("prim:futon", default, 0f, new Vector3(1f, 0.12f, 2f)),
                    new Part("prim:futon_quilt", new Vector3(0f, 0.12f, 0.25f), 0f, new Vector3(1.02f, 0.06f, 1.4f)),
                    new Part("prim:pillow", new Vector3(0f, 0.12f, -0.75f), 0f, new Vector3(0.55f, 0.1f, 0.32f))), 1)),
                NoZones(Max(P("lantern", Liv | Hall, J, Co, new Part(PH("wooden_lantern_01"))), 1)),
                Max(P("bookshelf_worn", Liv | Off | Sto, J | K | U, W, new Part(PH("wooden_bookshelf_worn"))), 1),
                Clear(Max(P("cafe_table", Din, J | K | U, Ce,
                    new Part(PH("round_wooden_table_02")),
                    new Part(PH("painted_wooden_chair_01"), new Vector3(0f, 0f, 0.75f), 180f, zones: false),
                    new Part(PH("painted_wooden_chair_01"), new Vector3(0f, 0f, -0.75f), 0f, zones: false)), 3), 0.3f),

                // ---- China: a street restaurant and an electronics workshop ----
                Max(P("cn_cabinet", Liv | Din | Bed, C, W, new Part(PH("chinese_cabinet"))), 1),
                Max(P("cn_commode", Din | Liv, C, W, new Part(PH("chinese_commode") + Open)), 1),
                ZoneAreas(Max(P("cn_altar", Liv, C, W, new Part(PH("chinese_console_table"))), 1), Liv),
                Clear(Max(P("cn_tea_set", Liv | Din, C, Ce,
                    new Part(PH("chinese_tea_table")),
                    new Part(PH("chinese_stool"), new Vector3(0.75f, 0f, 0f), -90f, zones: false),
                    new Part(PH("chinese_stool"), new Vector3(-0.75f, 0f, 0f), 90f, zones: false)), 2), 0.3f),
                NoZones(Max(P("cn_armchair", Liv, C, W, new Part(PH("chinese_armchair"))), 2)),
                NoZones(Max(P("cn_sofa", Liv, C, W, new Part(PH("chinese_sofa"))), 1)),
                NoZones(Max(P("cn_screen", Liv | Bed, C, Ce, new Part(PH("chinese_screen_panels"))), 1)),
                Clear(Max(P("round_table_set", Din, C | K, Ce,
                    new Part(PH("round_wooden_table_01")),
                    new Part(PH("metal_stool_02"), new Vector3(0f, 0f, 0.82f), 0f, zones: false),
                    new Part(PH("metal_stool_02"), new Vector3(0f, 0f, -0.82f), 0f, zones: false),
                    new Part(PH("metal_stool_02"), new Vector3(0.82f, 0f, 0f), 0f, zones: false),
                    new Part(PH("metal_stool_02"), new Vector3(-0.82f, 0f, 0f), 0f, zones: false)), 4), 0.3f),

                // ---- USA: a suburban house, the diner and the garage ----
                NoZones(Max(P("armchair", Liv, U, W, new Part(PH("ArmChair_01"))), 2)),
                NoZones(Max(P("green_chair", Liv | Off, U, Co, new Part(PH("GreenChair_01"))), 1)),
                NoZones(Max(P("lounge_chair", Liv, U, Co, new Part(PH("mid_century_lounge_chair"))), 1)),
                NoZones(Max(P("us_sofa", Liv, U, W, new Part(PH("sofa_03"))), 1)),
                NoZones(Max(P("sofa_small", Liv | Off, U | J, W, new Part(PH("sofa_02"))), 1)),
                NoZones(Max(P("ottoman", Liv, U, Ce, new Part(PH("Ottoman_01"))), 1)),
                NoZones(Max(P("rocking", Liv | Bed, U, Co, new Part(PH("Rockingchair_01"))), 1)),
                Clear(Max(P("dining_set", Din | Kit, U, Ce,
                    new Part(PH("dining_table")),
                    new Part(PH("dining_chair_02"), new Vector3(-0.5f, 0f, 0.85f), 180f, zones: false),
                    new Part(PH("dining_chair_02"), new Vector3(0.5f, 0f, 0.85f), 180f, zones: false),
                    new Part(PH("dining_chair_02"), new Vector3(-0.5f, 0f, -0.85f), 0f, zones: false),
                    new Part(PH("dining_chair_02"), new Vector3(0.5f, 0f, -0.85f), 0f, zones: false)), 2), 0.3f),
                Clear(Max(P("diner_counter", Din, U, W,
                    new Part(FN("diner_counter")),
                    new Part(PH("bar_chair_round_01"), new Vector3(-0.35f, 0f, 0.75f), 0f, zones: false),
                    new Part(PH("bar_chair_round_01"), new Vector3(0.35f, 0f, 0.75f), 0f, zones: false)), 3), 1.3f),
                NoZones(Max(P("drill_press", Wor | Uti, U, W, new Part(PH("old_drill_press"))), 1)),
                Max(P("generator", Uti | Wor, U | C, Ce, new Part(PH("portable_generator"))), 1),
                NoZones(Max(P("car", Uti, U, Ce, new Part(PH("covered_car"))), 1)),
                NoZones(Max(P("shutter", Uti, U, W, new Part(PH("rollershutter_door"))), 1)),
                NoZones(Max(P("trashbag", Sto | Uti | Hall, U | K, Co, new Part(PH("trashbag"))), 2)),

                // ---- second asset pass: the newer Poly Haven models (native metres) and the unused Kenney /
                // Quaternius ones. Small props are never furniture of their own: they ride on a table or shelf as
                // decoration (zones: false), like the desk's screen. ----
                // shelves and tops that take items
                Max(P("pantry_shelf", Sto | Kit | Shop, All, W,
                    new Part(PH("Shelf_01")),
                    new Part(PH("long_life_food"), new Vector3(-0.05f, 0.66f, 0f), 0f, zones: false, scale: 1.5f),
                    new Part(PH("russian_food_cans_01"), new Vector3(0.25f, 1.22f, 0f), 0f, zones: false, scale: PropGrow)), 2),
                Clear(Max(P("coffee_cart", Shop | Din, J | U | K, W, new Part(PH("CoffeeCart_01"))), 1), 1.1f),
                Max(P("vice_bench", Wor | Uti, K | C | U, W,
                    new Part(PH("WoodenTable_03")),
                    new Part(PH("bench_vice_01"), new Vector3(0.4f, 0.83f, 0.05f), 0f, zones: false, scale: 1.5f)), 2),
                Max(P("prep_table", Kit, C | J | K, W,
                    new Part(PH("WoodenTable_03")),
                    new Part(PH("wooden_cutting_board"), new Vector3(-0.28f, 0.83f, 0.05f), 0f, zones: false, scale: 1.5f),
                    new Part(PH("pot_enamel_01"), new Vector3(0.38f, 0.83f, -0.05f), 0f, zones: false, scale: PropGrow)), 1),
                Max(P("laptop_desk", Off | Bed, K | J | U, W,
                    new Part(PH("wooden_table_02")),
                    new Part(PH("classic_laptop"), new Vector3(0.2f, 0.8f, 0f), 0f, zones: false),
                    new Part(PH("binder_notebook"), new Vector3(-0.3f, 0.8f, -0.15f), 0f, zones: false)), 2),
                Max(P("repair_bench", Wor | Off, C | K, W,
                    new Part(PH("wooden_table_02")),
                    new Part(PH("circuit_board"), new Vector3(-0.22f, 0.8f, 0f), 0f, zones: false, scale: 1.5f),
                    new Part(PH("retro_multimeter"), new Vector3(0.3f, 0.8f, -0.05f), 0f, zones: false, scale: PropGrow)), 3),
                Max(P("side_table_tall", Liv | Bed | Hall, U | J | C, Co,
                    new Part(PH("side_table_tall_01")),
                    new Part(PH("brass_vase_03"), new Vector3(0.06f, 0.76f, -0.03f), 0f, zones: false, scale: 1.8f)), 1),
                Max(P("classic_nightstand", Bed, U | K, W,
                    new Part(PH("ClassicNightstand_01")),
                    new Part(PH("alarm_clock_01"), new Vector3(0.13f, 0.7f, -0.03f), 0f, zones: false, scale: 1.8f)), 2),
                Max(P("altar_candles", Liv, C, W,
                    new Part(PH("chinese_console_table")),
                    new Part(PH("wooden_candlestick"), new Vector3(-0.7f, 0.65f, 0f), 0f, zones: false, scale: PropGrow),
                    new Part(PH("wooden_candlestick"), new Vector3(0.7f, 0.65f, 0f), 0f, zones: false, scale: PropGrow)), 1),
                Clear(Max(P("coffee_table_round", Liv, U | K, Ce, new Part(PH("coffee_table_round_01"))), 1), 0.4f),
                Clear(Max(P("jp_tea_table", Liv, J | C, Ce,
                    new Part(PH("modern_coffee_table_01"), yaw: 90f),
                    new Part(PH("tea_set_01"), new Vector3(0f, 0.39f, 0f), 0f, zones: false)), 1), 0.4f),
                Clear(Max(P("long_table", Din | Kit | Wor, J | K | C, Ce, new Part(PH("painted_wooden_table"))), 2), 0.5f),
                Max(P("work_table", Kit | Din | Off | Wor, All, W, new Part(PH("wooden_table_02"))), 2),
                Clear(Max(P("picnic_set", Din | Shop, K | C | U, Ce, new Part(PH("outdoor_table_chair_set_01"))), 3), 0.3f),
                Max(P("plastic_container", Sto | Uti | Wor, All, W, new Part(PH("plastic_container"))), 3),
                Max(P("barrel_lid", Sto | Uti | Wor, C | U | K, Co, new Part(PH("Barrel_02"))), 3),
                // clutter along the walls and in the corners
                NoZones(Max(P("crate_plastic", Sto | Shop | Kit | Uti, K | C | J, Co,
                    new Part(PH("plastic_crate_02")),
                    new Part(PH("plastic_crate_02"), new Vector3(0f, 0.25f, 0f), 15f)), 2)),
                NoZones(Max(P("cardboard_boxes", Sto | Shop | Uti | Hall, All, Co,
                    new Part(PH("cardboard_box_01")),
                    new Part(PH("cardboard_box_01"), new Vector3(0.05f, 0.34f, 0f), 80f)), 3)),
                NoZones(Max(P("tyre", Uti | Wor, U | C | K, W, new Part(PH("old_tyre"))), 2)),
                NoZones(Max(P("propane_tank", Uti | Wor | Kit, K | C | U, Co, new Part(PH("propane_tank"))), 2)),
                NoZones(Max(P("hand_truck", Sto | Shop | Uti, All, Co, new Part(PH("hand_truck"))), 1)),
                NoZones(Max(P("step_ladder", Sto | Uti | Wor, All, W, new Part(PH("wooden_ladder_02"))), 1)),
                NoZones(Max(P("plant_big", Liv | Off | Hall | Din, All, Co, new Part(PH("potted_plant_02"))), 1)),
                NoZones(Max(P("chalkboard", Din | Shop | Off, J | U | K, W, new Part(PH("standing_chalkboard_01"))), 1)),
                NoZones(Max(P("projector_screen", Off, K | C | J, W, new Part(PH("projector_screen"))), 1)),
                NoZones(Max(P("stool_wood", Kit | Din | Wor, J | C | K, Co, new Part(PH("wooden_stool_01"))), 2)),
                NoZones(Max(P("stool_folding", Kit | Din | Uti, C | K, Co, new Part(PH("folding_wooden_stool"))), 2)),
                // Kenney
                Max(P("bookcase_wide", Off | Liv | Bed, All, W, new Part(FN("bookcase_wide"))), 1),
                ZoneAreas(Max(P("tv_cabinet_doors", Liv | Bed, K | J | C, W, new Part(FN("tv_cabinet_doors"))), 1), Liv | Bed),
                Max(P("dryer", Uti | Bath, All, W, new Part(FN("dryer"))), 1),
                Max(P("desk_corner", Off, K | U | C, Co, new Part(FN("desk_corner"))), 2),
                NoZones(Max(P("chair_desk", Off, All, Co, new Part(FN("chair_desk"))), 2)),
                NoZones(Max(P("lounge_chair_kn", Liv, K | J, W, new Part(FN("lounge_chair_kn"))), 1)),
                NoZones(Max(P("sofa_corner", Liv, K | U, Co, new Part(FN("sofa_corner"))), 1)),
                Clear(Max(P("coffee_table_kn", Liv, K | J | C, Ce, new Part(FN("coffee_table_kn"))), 1), 0.4f),
                Clear(Max(P("kn_round_set", Din | Kit, J | K, Ce,
                    new Part(FN("round_table")),
                    new Part(FN("chair"), new Vector3(0f, 0f, 0.82f), 180f, zones: false),
                    new Part(FN("chair"), new Vector3(0f, 0f, -0.82f), 0f, zones: false)), 2), 0.3f),
                Clear(Max(P("cross_table", Din | Wor, U | K, Ce, new Part(FN("cross_table"))), 2), 0.4f),
                NoZones(Max(P("coat_stand", Hall | Bed | Off, All, Co, new Part(FN("coat_stand"))), 1)),
                NoZones(Max(P("lamp_square", Liv | Bed, J | C, Co, new Part(FN("lamp_square"))), 1)),
                NoZones(Max(P("shower", Bath, All, Co, new Part(FN("shower"))), 1)),
                // Quaternius (faces +Z)
                NoZones(Max(P("bed_king", Bed, U, W, new Part(FN("bed_king"))), 1)),
                Max(P("bookshelf_qh", Liv | Off | Bed, K | U | J, W, new Part(FN("bookshelf_qh"))), 1),
                Max(P("shelf_large", Sto | Shop | Off, All, W, new Part(FN("shelf_large"))), 2),
                NoZones(Max(P("couch_qh", Liv, U | K, W, new Part(FN("couch_qh"))), 1)),
                Max(P("dresser5", Bed | Liv, U | C, W, new Part(FN("dresser5"))), 1),
                Max(P("fireplace", Liv, U, W, new Part(FN("fireplace"))), 1),
                NoZones(Max(P("wheelie_bin", Uti | Sto | Hall | Kit, U | K, Co, new Part(FN("wheelie_bin"))), 1)),
                NoZones(Max(P("houseplant", Liv | Off | Bed, All, Co, new Part(FN("houseplant"))), 1)),
            };
            return list.ToArray();
        }

        private static readonly Dictionary<string, float> KnownHeights = new()
        {
            [PH("steel_frame_shelves_01")] = 2f, [PH("steel_frame_shelves_02")] = 2f, [PH("steel_frame_shelves_03")] = 2.2f,
            [PH("tool_cart")] = 0.95f, [PH("metal_tool_chest")] = 1.1f, [PH("industrial_storage_cart")] = 1f,
            [PH("drawer_cabinet")] = 1.3f, [PH("painted_wooden_cabinet")] = 1.8f, [PH("wooden_bookshelf_worn")] = 1.9f,
            [PH("worn_metal_rack")] = 1.9f, [PH("painted_wooden_cabinet_02")] = 2.1f, [PH("chinese_cabinet")] = 2.2f,
            [PH("chinese_commode")] = 1.1f, [PH("chinese_commode") + Open] = 1.1f, [PH("CashRegister_01")] = 0.35f, [PH("throw_pillows_01")] = 0.2f,
            [PH("SchoolDesk_01")] = 0.72f, [PH("SchoolChair_01")] = 0.82f,
            // scale pass 2026-11-29 (real sizes next to a 1.25 m-eye player): tables 0.76 m, a sofa 0.9 m,
            // armchairs about 1 m, a tall floor plant 1.4 m, a paper floor lantern 0.8 m
            [PH("round_wooden_table_01")] = 0.76f, [PH("dining_table")] = 0.76f, [PH("painted_wooden_table")] = 0.76f,
            [PH("sofa_03")] = 0.9f, [PH("chinese_armchair")] = 1.1f, [PH("mid_century_lounge_chair")] = 0.95f,
            [PH("potted_plant_02")] = 1.4f, [PH("wooden_lantern_01")] = 0.8f,
        };

        private static NetworkPrefabsList netPrefabs; // where openable furniture registers (set while the kit builds)

        // Pieces whose model has real door / drawer nodes (Kenney). Single-mesh models whose one node happens to
        // be called "...door..." / "Drawer_3" (the roller shutter, the "outdoor" picnic set, the Quaternius and
        // Poly Haven chests) stay static: rigged, the whole model would swing or slide. The corner desk's drawer
        // would slide 1.3 m (its L-shaped body), so it stays shut too.
        // Openable pieces whose shelves behind the doors take stored appliances ("Inside" zones).
        private static readonly HashSet<string> StorageIds = new() { "counter", "counter_upper", "counter_sink", "tv_cabinet_doors", "bath_cabinet", "bookcase_doors" };

        // Furniture that a real appliance may take the place of (MapBuilder.Swaps): never less floor than that one needs.
        private static readonly Dictionary<string, Vector2> RoomFor = new() { ["fridge"] = new(0.9f, 0.78f), ["washer"] = new(0.747f, 0.747f), ["dryer"] = new(0.747f, 0.728f) };

        private static readonly HashSet<string> OpenableIds = new()
        {
            "fridge", "fridge_small", "counter", "counter_upper", "counter_sink", "stove", "tv_cabinet_doors", "bath_cabinet",
            "side_table", "bookcase_doors", "washer", "washer_stack", "dryer", "shower",
            "nightstand", "drawer3", "dresser5", "desk", "desk_corner", "filing", "jangnong",
            // 2026-12-06 (우성: everything that looks like it opens, opens): single-mesh models cut up by
            // tools/blender/split_openables.py ("<model>_open"). Big ones hide a crouching player.
            "lockers", "switch_cabinet", "enclosure", "bin_green", "safe", "katana_chest", "cn_horse", "cn_commode",
            "vintage_drawer", "gothic_cabinet", "gothic_commode", "china_hutch", "pg_flammable", "pg_sideboard",
            "pg_storage_bench", "pg_coffin", "pg_trunk", "pg_treasure", "pg_grey_chest", "pg_phone_booth",
        };

        // What the nose prompt calls the panels (default: drawers / cupboard doors / lids, by what the model has).
        private static readonly Dictionary<string, string> OpenableKeys = new()
        {
            ["lockers"] = "openable.locker", ["switch_cabinet"] = "openable.cabinet", ["enclosure"] = "openable.cabinet",
            ["pg_flammable"] = "openable.cabinet", ["safe"] = "openable.safe", ["pg_phone_booth"] = "openable.door",
        };

        // Beds whose models sit (almost) on the floor stand on legs this tall instead, so a player can squash flat
        // and crawl under them to hide (FirstPersonController.Flat; 2026-12-06 우성).
        private static readonly Dictionary<string, float> BedLegs = new()
        {
            ["bed_gothic"] = 0.25f,    // (the others have legs of their own now, make_furniture.py)
        };

        private static void LiftOnLegs(Transform root, float lift)
        {
            var models = new List<Transform>();
            for (var i = 0; i < root.childCount; i++) models.Add(root.GetChild(i));
            foreach (var m in models) m.localPosition += Vector3.up * lift;
            var b = Bounds(root.gameObject);
            var leg = Mat("BedLeg", new Color(0.22f, 0.16f, 0.11f));
            const float t = 0.07f, inset = 0.05f;
            for (var k = 0; k < 4; k++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "Leg";
                Object.DestroyImmediate(cube.GetComponent<Collider>());
                cube.transform.SetParent(root, false);
                var x = (k & 1) == 0 ? b.min.x + inset + t / 2f : b.max.x - inset - t / 2f;
                var z = (k & 2) == 0 ? b.min.z + inset + t / 2f : b.max.z - inset - t / 2f;
                cube.transform.localPosition = new Vector3(x, (lift + 0.04f) / 2f, z);
                cube.transform.localScale = new Vector3(t, lift + 0.04f, t);
                cube.GetComponent<MeshRenderer>().sharedMaterial = leg;
            }
        }

        private const string Open = "_open";   // the split model next to the original (split_openables.py)
        private static readonly Vector3 LockerBox = new(0.62f, 1.9f, 0.86f);

        private static FurnitureEntry[] BuildFurnitureKit()
        {
            // furniture registers again below if it is openable; drop what an earlier build registered
            if (netPrefabs != null && onlyKit == null)
            {
                var stale = new List<NetworkPrefab>();
                foreach (var p in netPrefabs.PrefabList)
                    if (p?.Prefab != null && AssetDatabase.GetAssetPath(p.Prefab).StartsWith(KitFurnitureDir)) stale.Add(p);
                foreach (var p in stale) netPrefabs.Remove(p);
                EditorUtility.SetDirty(netPrefabs);
            }
            var entries = new List<FurnitureEntry>();
            var defs = new List<PieceDef>(PieceDefs());
            defs.AddRange(WorldPieceDefs());
            defs.AddRange(PatchPieceDefs());
            foreach (var def in defs)
            {
                var prefab = Kept(def.Id) ? AssetDatabase.LoadAssetAtPath<FurniturePiece>($"{KitFurnitureDir}/{def.Id}.prefab") : null;
                if (prefab == null) prefab = FurniturePrefab(def);
                if (prefab == null) continue;
                entries.Add(new FurnitureEntry { Prefab = prefab, Countries = def.Countries, MaxPerRoom = def.Max, Weight = def.Weight, Single = Array.IndexOf(SinglePieces, def.Id) >= 0 || Array.IndexOf(SinglePatchPieces, def.Id) >= 0 });
            }
            return entries.ToArray();
        }

        // "prim:<kind>" parts: a cube of part.Box (bottom centre at part.At, turned by part.Yaw) in the kind's cloth.
        private static Transform PrimPart(Transform parent, Part part)
        {
            var kind = part.Model.Substring(5);
            var holder = new GameObject("Model_" + kind).transform;
            holder.SetParent(parent, false);
            holder.localPosition = part.At;
            holder.localRotation = Quaternion.Euler(0f, part.Yaw, 0f);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.name = kind;
            cube.transform.SetParent(holder, false);
            cube.transform.localPosition = new Vector3(0f, part.Box.y / 2f, 0f);
            cube.transform.localScale = part.Box;
            cube.GetComponent<Renderer>().sharedMaterial = kind switch
            {
                "zabuton" => Mat("MapZabuton", new Color(0.2f, 0.24f, 0.42f), tex: Texture("Carpet"), tiling: 1f),
                "futon" => Mat("MapFuton", new Color(0.86f, 0.84f, 0.78f), tex: Texture("Carpet"), tiling: 1f),
                "futon_quilt" => Mat("MapFutonQuilt", new Color(0.6f, 0.22f, 0.18f), tex: Texture("Carpet"), tiling: 1f),
                "pillow" => Mat("MapPillow", new Color(0.9f, 0.9f, 0.86f)),
                _ => Mat("MapPrim_" + kind, Color.gray),
            };
            return holder;
        }

        private static FurniturePiece FurniturePrefab(PieceDef def)
        {
            var root = new GameObject(def.Id);
            try
            {
                var zoneSources = new List<Transform>();
                foreach (var part in def.Parts)
                {
                    if (part.Model.StartsWith("prim:"))
                    {
                        // a simple box made here (zabuton, futon): no CC0 model has the right shape and size
                        var prim = PrimPart(root.transform, part);
                        if (part.Zones) zoneSources.Add(prim);
                        continue;
                    }
                    var source = PropModel(part.Model);
                    if (source == null) { Debug.LogWarning($"[ElecMole] Map kit: {def.Id} misses {part.Model}"); return null; }
                    // the runtime NavMesh bake reads furniture meshes (players' builds too): they must be readable
                    if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(source)) is ModelImporter importer && !importer.isReadable)
                    {
                        importer.isReadable = true;
                        importer.SaveAndReimport();
                        source = PropModel(part.Model);
                    }
                    Vector3 box;
                    if (part.Box != default) box = part.Box;
                    else
                    {
                        var probe = (GameObject)Object.Instantiate(source);
                        var size = Bounds(probe).size;
                        Object.DestroyImmediate(probe);
                        // the yaw turns the model; fit its own (turned) box
                        if (Mathf.Abs(Mathf.Repeat(part.Yaw, 180f) - 90f) < 1f) size = new Vector3(size.z, size.y, size.x);
                        // the older Poly Haven imports in the repo are not in metres: they get their known heights
                        var height = part.Height > 0f ? part.Height : KnownHeights.TryGetValue(part.Model, out var known) ? known : size.y > 3f ? 2f : 0f;
                        var scale = height > 0f && size.y > 0.01f ? height / size.y : 1f;
                        box = size * scale;
                    }
                    box *= part.Scale;
                    // Dress fits the box in the holder's own (turned) space
                    var fit = Mathf.Abs(Mathf.Repeat(part.Yaw, 180f) - 90f) < 1f ? new Vector3(box.z, box.y, box.x) : box;
                    var at = part.At;
                    if (at.y >= OnTop)
                    {
                        at.y = 0f; // on the furniture, not on the ornament next to it
                        foreach (var under in zoneSources) at.y = Mathf.Max(at.y, Bounds(under.gameObject).max.y);
                    }
                    var holder = Dress(root.transform, part.Model, at, fit, part.Yaw, part.Box == default);
                    if (holder == null) return null;
                    if (part.Zones) zoneSources.Add(holder);
                }
                // pivot: the floor centre of the whole footprint (the map builder places pieces by it)
                var whole = Bounds(root);
                var shift = new Vector3(-whole.center.x, -whole.min.y, -whole.center.z);
                for (var i = 0; i < root.transform.childCount; i++) root.transform.GetChild(i).localPosition += shift;
                if (BedLegs.TryGetValue(def.Id, out var lift)) LiftOnLegs(root.transform, lift);
                // collision: the real shape (legs and the space under tables stay open)
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                }
                var bounds = Bounds(root);
                var piece = root.AddComponent<FurniturePiece>();
                piece.Id = def.Id;
                piece.Footprint = new Vector2(Mathf.Max(0.2f, bounds.size.x), Mathf.Max(0.2f, bounds.size.z));
                if (RoomFor.TryGetValue(def.Id, out var least)) piece.Footprint = Vector2.Max(piece.Footprint, least);
                piece.Height = bounds.size.y;
                piece.Placement = def.Placement;
                piece.Areas = def.Areas;
                piece.FrontClearance = def.Clear;
                if (def.Zones && FindZones(root.transform, zoneSources, def.ZoneAreas) == 0 && piece.Height is > 0.4f and < 1.4f && !System.Array.Exists(root.GetComponentsInChildren<Transform>(), x => x.name == "things"))   // (a laid table is full: an appliance hung in the air over the teapot)
                {
                    // nothing found by the rays (open-backed or odd meshes): at least its top takes things
                    var go = new GameObject("Zone_Top");
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(0f, piece.Height, 0f);
                    var zone = go.AddComponent<ItemSpawnZone>();
                    zone.Kind = ZoneKind.Top;
                    zone.Size = new Vector3(piece.Footprint.x * 0.85f, 1.2f, piece.Footprint.y * 0.8f);
                    zone.Areas = def.ZoneAreas;
                    zone.Capacity = Mathf.Clamp(Mathf.FloorToInt(zone.Size.x * zone.Size.z / 0.22f), 1, 3);
                }
                foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
                // models with separate door / drawer nodes (Kenney fridges, kitchen cabinets, the TV cabinet with
                // doors, the bathroom cabinet, the side table's drawers) open the R.E.P.O. way. Rigged after the
                // zones were found with the doors shut (so what is behind them is "Inside") and after the static
                // pass (the rig makes the panels dynamic). They are networked: the map spawns them on the host so
                // the door angles sync (MapBuilder: SpawnKind.Furniture).
                if (OpenableIds.Contains(def.Id) && OpenableRig.CanRig(root))
                {
                    var drawersOnly = true;
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (t != root.transform && OpenableRig.IsDoorNode(t)) drawersOnly = false;
                    var key = OpenableKeys.TryGetValue(def.Id, out var named) ? named : def.Id.Contains("fridge") ? "openable.fridge"
                        : OpenableRig.LidsOnly(root) ? "openable.lid" : drawersOnly ? "openable.drawer" : "openable.cupboard";
                    if (OpenableRig.Rig(root, key, Vector3.forward) != null) // (the kit turned the Kenney models: fronts face +Z)
                    {
                        piece.Openable = true;
                        root.AddComponent<NetworkObject>();
                        // things are stored behind the doors of cupboards only: no appliance in a fridge, a washer's
                        // drum, the oven or a drawer (a zone does not slide out with the drawer)
                        if (!StorageIds.Contains(def.Id))
                            foreach (var z in root.GetComponentsInChildren<ItemSpawnZone>(true))
                                if (z.Kind == ZoneKind.Inside) Object.DestroyImmediate(z.gameObject);
                    }
                }
                ElecMoleHitboxes.Fit(root, false); // HIGHEST RULE (AGENTS.md): its own meshes, panels included
                var path = $"{KitFurnitureDir}/{def.Id}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (piece.Openable && netPrefabs != null)
                {
                    var validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    validate?.Invoke(prefab.GetComponent<NetworkObject>(), null);
                    EditorUtility.SetDirty(prefab);
                    if (!netPrefabs.Contains(prefab)) netPrefabs.Add(new NetworkPrefab { Prefab = prefab });
                    EditorUtility.SetDirty(netPrefabs);
                }
                return prefab.GetComponent<FurniturePiece>();
            }
            finally { Object.DestroyImmediate(root); }
        }

        // Item spawn zones from the model itself: rays straight down find every surface facing up (the top,
        // each shelf, the floor of a cupboard), rays straight up the underside of whatever is above it (the
        // shelf over it), so each surface gets its own free height. The largest well-filled rectangle of each
        // surface becomes a zone. A surface you cannot see from the front (a door closes it off) is "Inside".
        private static int FindZones(Transform root, List<Transform> sources, MapArea areas)
        {
            var probes = new List<MeshCollider>();
            foreach (var src in sources)
                foreach (var mf in src.GetComponentsInChildren<MeshFilter>())
                {
                    // "things": books, goods, a laid table that belong to the model. Solid, but nothing is put on them.
                    var mc = mf.GetComponent<MeshCollider>();
                    if (mc != null && mf.name != "things") probes.Add(mc);
                }
            if (probes.Count == 0) return 0;
            Physics.SyncTransforms();
            var b = new Bounds();
            var first = true;
            foreach (var p in probes) { if (first) { b = p.bounds; first = false; } else b.Encapsulate(p.bounds); }
            const float step = 0.05f;
            var nx = Mathf.Clamp(Mathf.FloorToInt((b.size.x - 0.04f) / step), 1, 80);
            var nz = Mathf.Clamp(Mathf.FloorToInt((b.size.z - 0.04f) / step), 1, 80);
            var x0 = b.center.x - (nx - 1) * step / 2f;
            var z0 = b.center.z - (nz - 1) * step / 2f;
            // up-facing hits per column and down-facing hits (undersides) per column
            var ups = new List<float>[nx, nz];
            var downs = new List<float>[nx, nz];
            // decoration riding on the piece (a laptop, a cash register, cans): no item may stand where it is
            var props = new List<float>[nx, nz];
            bool Mine(Collider c) => c is MeshCollider m && probes.Contains(m);
            bool Prop(Collider c) => !Mine(c) && c.transform.IsChildOf(root);
            for (var i = 0; i < nx; i++)
                for (var k = 0; k < nz; k++)
                {
                    ups[i, k] = new List<float>();
                    downs[i, k] = new List<float>();
                    props[i, k] = new List<float>();
                    var top = new Vector3(x0 + i * step, b.max.y + 2f, z0 + k * step);
                    foreach (var hit in CastThrough(top, Vector3.down, b.size.y + 2.5f))
                    {
                        if (Mine(hit.collider) && hit.normal.y > 0.85f) ups[i, k].Add(hit.point.y);
                        else if (Prop(hit.collider)) props[i, k].Add(hit.point.y);
                    }
                    var bottom = new Vector3(top.x, b.min.y - 0.5f, top.z);
                    foreach (var hit in CastThrough(bottom, Vector3.up, b.size.y + 1f))
                        if (Mine(hit.collider) && hit.normal.y < -0.85f) downs[i, k].Add(hit.point.y);
                }
            // cluster the up-facing heights
            var heights = new List<float>();
            for (var i = 0; i < nx; i++) for (var k = 0; k < nz; k++) heights.AddRange(ups[i, k]);
            heights.Sort();
            var clusters = new List<float>();
            foreach (var h in heights) if (clusters.Count == 0 || h - clusters[^1] > 0.04f) clusters.Add(h);
            var made = 0;
            foreach (var h in clusters)
            {
                if (h < b.min.y + 0.07f) continue; // the floor under it
                // which columns have this surface, and how much room above it
                var mask = new bool[nx, nz];
                var free = new float[nx, nz];
                var count = 0;
                for (var i = 0; i < nx; i++)
                    for (var k = 0; k < nz; k++)
                    {
                        var on = false;
                        foreach (var u in ups[i, k]) if (Mathf.Abs(u - h) < 0.04f) { on = true; break; }
                        if (!on) continue;
                        var room = 1.2f; // open above: up to 1.2 m
                        foreach (var d in downs[i, k]) if (d > h + 0.01f) room = Mathf.Min(room, d - h - 0.02f);
                        var taken = false;
                        foreach (var q in props[i, k]) if (q > h + 0.005f && q < h + room + 0.05f) { taken = true; break; }
                        if (taken || room < 0.18f) continue;
                        mask[i, k] = true;
                        free[i, k] = room;
                        count++;
                    }
                if (count < 12) continue;
                if (!LargestRect(mask, out var ri, out var rk, out var rw, out var rd)) continue;
                var width = rw * step;
                var depth = rd * step;
                if (width < 0.25f || depth < 0.2f) continue;
                var clearance = 1.2f;
                for (var i = ri; i < ri + rw; i++) for (var k = rk; k < rk + rd; k++) clearance = Mathf.Min(clearance, free[i, k]);
                var center = new Vector3(x0 + (ri + (rw - 1) / 2f) * step, h, z0 + (rk + (rd - 1) / 2f) * step);
                // seen from the front (+Z) at a hand's height above the surface: blocked = behind a door
                var eye = center + Vector3.up * Mathf.Min(0.12f, clearance * 0.5f);
                var closed = false;
                foreach (var hit in CastThrough(new Vector3(eye.x, eye.y, b.max.z + 0.5f), Vector3.back, b.max.z + 0.5f - center.z))
                    if (Mine(hit.collider)) { closed = true; break; }
                var go = new GameObject($"Zone_{made:00}");
                go.transform.SetParent(root, false);
                go.transform.localPosition = root.InverseTransformPoint(center);
                var zone = go.AddComponent<ItemSpawnZone>();
                zone.Kind = closed ? ZoneKind.Inside : clearance >= 1.19f ? ZoneKind.Top : ZoneKind.Shelf;
                zone.Size = new Vector3(width, clearance, depth);
                zone.Areas = areas;
                zone.Capacity = Mathf.Clamp(Mathf.FloorToInt(width * depth / 0.22f), 1, 4);
                made++;
            }
            return made;
        }

        // Every surface a ray crosses, in order. (Physics.RaycastAll gives one hit per collider: a cabinet's single
        // mesh collider only ever showed its top, never the shelves and floor inside - so no "Inside" zones.)
        private static List<RaycastHit> CastThrough(Vector3 origin, Vector3 direction, float length)
        {
            var hits = new List<RaycastHit>();
            var o = origin;
            var left = length;
            for (var n = 0; n < 32 && left > 0f; n++)
            {
                if (!Physics.Raycast(o, direction, out var hit, left, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) break;
                hits.Add(hit);
                var advance = hit.distance + 0.002f;
                o += direction * advance;
                left -= advance;
            }
            return hits;
        }

        // Largest all-true rectangle in a grid (histogram method).
        private static bool LargestRect(bool[,] mask, out int x, out int z, out int w, out int d)
        {
            int nx = mask.GetLength(0), nz = mask.GetLength(1);
            var heights = new int[nx];
            x = z = w = d = 0;
            var best = 0;
            for (var k = 0; k < nz; k++)
            {
                for (var i = 0; i < nx; i++) heights[i] = mask[i, k] ? heights[i] + 1 : 0;
                for (var i = 0; i < nx; i++)
                {
                    if (heights[i] == 0) continue;
                    var h = heights[i];
                    for (var j = i; j < nx && heights[j] > 0; j++)
                    {
                        h = Mathf.Min(h, heights[j]);
                        var area = h * (j - i + 1);
                        if (area <= best) continue;
                        best = area;
                        x = i;
                        w = j - i + 1;
                        d = h;
                        z = k - h + 1;
                    }
                }
            }
            return best > 0;
        }

        // ---------------- themes ----------------

        private static Material KitMat(string name, Color color, string texture, float tiling, float tilingY = -1f) =>
            Mat("Map" + name, color, tex: Texture(texture), tiling: tiling, tilingY: tilingY);

        private static ThemeDef[] BuildThemes()
        {
            const MapArea Liv = MapArea.Living, Bed = MapArea.Bedroom, Kit = MapArea.Kitchen, Din = MapArea.Dining, Bath = MapArea.Bath,
                Off = MapArea.Office, Shop = MapArea.Shop, Sto = MapArea.Storage, Uti = MapArea.Utility, Wor = MapArea.Workshop, Hall = MapArea.Hall;
            var concrete = KitMat("FloorConcrete", new Color(0.45f, 0.45f, 0.43f), "Concrete", 9f);
            var concreteWall = Mat("WallConcrete", new Color(0.5f, 0.5f, 0.5f), tex: Texture("Concrete"), tiling: 8f, tilingY: 1.5f);
            var ceiling = Mat("Ceiling", new Color(0.35f, 0.35f, 0.34f), tex: Texture("Concrete"), tiling: 6f);
            var tileWall = KitMat("WallTile", new Color(0.78f, 0.8f, 0.78f), "SmallTile", 10f, 4f);
            var smallTile = KitMat("FloorSmallTile", new Color(0.86f, 0.82f, 0.74f), "SmallTile", 9f);
            var mass = KitMat("Mass", new Color(0.42f, 0.42f, 0.41f), "Concrete", 4f, 2f);

            // Each room type draws only from its own category list (Logs/rooms/categories.md has the table): Must is
            // the anchor set MapBuilder.Compose lays out (the kitchen run, TV + sofa + low table, the bed and its
            // nightstands, rows of desks / shelves / tables), Optional the accessories of the same room put against
            // its walls and in its corners (MapBuilder never puts an optional piece free-standing in the middle,
            // dining rooms excepted). Pieces a country lacks are skipped. optionalMax is per 12 m cell.
            // Appliances per room: itemsMin..itemsMax (1-2 in a normal room; MapBuilder.Items).
            // (8 m cells since 2026-11-29: optionalMax is per cell; a room's appliances itemsMin..itemsMax, 0-1 in
            // a small room, scaled up by cells in a big one; zones = the anchor sets of a big room's other cells)
            RoomRecipe R(MapArea area, string country, float weight, string[] must, string[] optional, int optionalMax = 3, int itemsMin = 0, int itemsMax = 1, bool big = false, int minLevel = 1, string[] zones = null) => new()
            {
                Area = area, NameKey = $"map.room.{country}.{area}", Weight = weight, Must = must, Optional = optional, OptionalMax = optionalMax,
                ItemsMin = itemsMin, ItemsMax = itemsMax, Big = big, MinLevel = minLevel, Zones = zones ?? Array.Empty<string>(),
            };
            string[] S(params string[] ids) => ids;
            var bath = new Func<string, RoomRecipe>(c => R(Bath, c, 0.6f, S("toilet", "bath_sink"), S("bathtub", "shower", "bath_cabinet", "washer", "dryer"), 2, 0, 1));
            var storage = new Func<string, RoomRecipe>(c => R(Sto, c, 0.9f, S("steel_shelf", "steel_shelf"), S("steel_shelf_narrow", "steel_shelf_wide", "shelf_large", "worn_rack", "storage_cart", "pantry_shelf", "plastic_container", "cardboard_boxes", "crate_plastic", "hand_truck", "step_ladder", "barrel_lid", "trashbag"), 3, 0, 1, true,
                zones: S("Storage:steel_shelf_wide,steel_shelf_wide", "Storage:shelf_large,worn_rack,plastic_container", "Storage:pantry_shelf,pantry_shelf,cardboard_boxes")));
            var hall = new Func<string, RoomRecipe>(c => R(Hall, c, 0f, S(), S("bench", "plant", "plant_big", "trash", "coat_stand", "lantern", "wheelie_bin"), 2, 0, 1)); // (coat_rack: the Kenney wall hook stretched to a 1.8 m block - retired)
            // desk rows, a meeting table, a filing corner
            var office = new Func<string, RoomRecipe>(c => R(Off, c, 1f, S("desk", "desk"), S("office_desk", "desk_corner", "chair_desk", "filing", "bookcase", "bookcase_doors", "bookshelf_qh", "plant", "plant_big", "trash", "projector_screen", "chalkboard", "green_chair"), 3,
                zones: S("Office:office_desk,office_desk", "Dining:long_table,projector_screen", "Dining:cross_table,chalkboard", "Storage:filing,filing,bookcase_doors")));

            var korea = new ThemeDef
            {
                Country = MapCountry.Korea,
                NameKey = "map.country.Korea",
                Wall = Mat("WallPlaster", new Color(0.62f, 0.6f, 0.55f), tex: Texture("Wallpaper"), tiling: 6f, tilingY: 1.5f),
                WallOuter = concreteWall,
                Ceiling = ceiling,
                HallFloor = Mat("FloorEpoxy", new Color(0.42f, 0.6f, 0.45f), tex: Texture("Epoxy"), tiling: 6f),
                Solid = mass,
                WarmLamp = new Color(1f, 0.78f, 0.5f),
                ColdLamp = new Color(0.86f, 0.93f, 1f),
                HarshLamp = new Color(0.78f, 1f, 0.8f),
                Looks = new[]
                {
                    new AreaLook { Areas = Liv | Bed, Floor = Mat("FloorJangpan", new Color(0.95f, 0.82f, 0.55f), tex: Texture("Jangpan"), tiling: 6f) },
                    new AreaLook { Areas = Off, Floor = Mat("FloorCarpet", new Color(0.55f, 0.57f, 0.6f), tex: Texture("Carpet"), tiling: 9f) },
                    new AreaLook { Areas = Kit | Din | Bath, Floor = smallTile, Wall = tileWall },
                    new AreaLook { Areas = Shop, Floor = KitMat("FloorLinoleum", new Color(0.82f, 0.82f, 0.78f), "Linoleum", 8f) },
                    new AreaLook { Areas = Sto | Uti | Wor, Floor = concrete, Wall = concreteWall },
                },
                Rooms = new[]
                {
                    // a 90s apartment, the pojangmacha-style eatery, the corner shop, the office upstairs
                    R(Liv, "Korea", 1.2f, S("tv_cabinet", "sofa", "low_table_set"), S("bookcase_low", "side_table", "lamp_floor", "plant", "houseplant", "wood_shelves", "vintage_drawer", "lounge_chair_kn", "bookshelf_qh", "drawer3"),
                        zones: S("Dining:kn_round_set,wood_shelves", "Living:lounge_chair_kn,bookshelf_qh,lamp_floor")),
                    R(Bed, "Korea", 1f, S("bed_single", "nightstand", "jangnong"), S("vintage_drawer", "wood_shelves", "bookcase_low", "lamp_floor", "houseplant", "laptop_desk", "drawer3", "coat_stand"), 2,
                        zones: S("Bedroom:bed_single,nightstand", "Office:laptop_desk,bookcase_low")),
                    R(Kit, "Korea", 1f, S("counter_upper", "counter_sink", "counter_upper", "stove", "fridge", "table"), S("counter", "fridge_small", "wood_shelves", "pantry_shelf", "trash", "wheelie_bin", "stool_folding"), 2,
                        zones: S("Dining:kn_round_set,fridge_small", "Kitchen:counter,counter_upper,pantry_shelf")),
                    R(Din, "Korea", 0.7f, S("round_table_set", "round_table_set"), S("round_table_set", "picnic_set", "counter", "register_counter", "fridge_small", "stool_folding", "chalkboard"), 3, 1, 2, true,
                        zones: S("Dining:round_table_set,round_table_set", "Dining:picnic_set,picnic_set,register_counter", "Dining:counter,fridge_small,chalkboard")),
                    bath("Korea"), office("Korea"),
                    R(Shop, "Korea", 0.6f, S("register_counter", "konbini_shelf", "konbini_shelf"), S("konbini_shelf", "fridge", "steel_shelf", "pantry_shelf", "shelf_large", "coffee_cart"), 3, 1, 2, true,
                        zones: S("Shop:konbini_shelf,konbini_shelf", "Shop:steel_shelf,fridge,fridge", "Shop:pantry_shelf,shelf_large,coffee_cart")),
                    storage("Korea"),
                    // boiler room / laundry
                    R(Uti, "Korea", 0.6f, S("washer"), S("washer_stack", "dryer", "steel_shelf_narrow", "bath_sink", "plastic_container", "step_ladder", "wheelie_bin", "propane_tank"), 3, 0, 1,
                        zones: S("Utility:washer_stack,dryer", "Storage:steel_shelf_narrow,plastic_container")),
                    R(Wor, "Korea", 0.6f, S("office_desk", "tool_cart"), S("repair_bench", "vice_bench", "tool_chest", "steel_shelf_wide", "storage_cart", "worn_rack", "plastic_container", "step_ladder"), 3,
                        zones: S("Workshop:repair_bench,repair_bench,tool_chest", "Storage:steel_shelf_wide,storage_cart")),
                    hall("Korea"),
                },
            };
            var japan = new ThemeDef
            {
                Country = MapCountry.Japan,
                NameKey = "map.country.Japan",
                Wall = KitMat("WallPlasterCream", new Color(0.86f, 0.82f, 0.72f), "Plaster", 6f, 1.5f),
                WallOuter = concreteWall,
                Ceiling = KitMat("CeilingWood", new Color(0.5f, 0.42f, 0.32f), "WoodFloor", 6f),
                HallFloor = KitMat("FloorWoodJp", new Color(0.62f, 0.48f, 0.32f), "WoodFloor", 8f),
                Solid = mass,
                WarmLamp = new Color(1f, 0.85f, 0.62f),
                ColdLamp = new Color(0.88f, 0.95f, 1f),
                HarshLamp = new Color(0.8f, 1f, 0.86f),
                Looks = new[]
                {
                    new AreaLook { Areas = Liv | Bed, Floor = KitMat("FloorTatami", new Color(0.78f, 0.76f, 0.5f), "Tatami", 6f), Wall = KitMat("WallShoji", new Color(0.92f, 0.9f, 0.82f), "Shoji", 6f, 1f) },
                    new AreaLook { Areas = Kit | Din | Off | Wor, Floor = KitMat("FloorWoodJp", new Color(0.62f, 0.48f, 0.32f), "WoodFloor", 8f) },
                    new AreaLook { Areas = Bath, Floor = smallTile, Wall = tileWall },
                    new AreaLook { Areas = Shop, Floor = KitMat("FloorLinoleum", new Color(0.82f, 0.82f, 0.78f), "Linoleum", 8f), Wall = KitMat("WallPlasterWhite", new Color(0.9f, 0.9f, 0.88f), "Plaster", 6f, 1.5f) },
                    new AreaLook { Areas = Sto | Uti, Floor = concrete, Wall = concreteWall },
                },
                Rooms = new[]
                {
                    // a Showa-era house, the kissaten, the konbini on the corner
                    R(Liv, "Japan", 1.2f, S("tv_cabinet", "low_table_set"), S("wood_shelves", "display_shelves", "vintage_drawer", "painted_cabinet", "bookshelf_worn", "lantern", "lamp_square", "side_table_tall", "lounge_chair_kn", "houseplant"),
                        zones: S("Living:jp_tea_table,display_shelves", "Dining:kn_round_set,wood_shelves")),
                    R(Bed, "Japan", 1f, S("futon_bed", "nightstand_wood"), S("wood_shelves", "vintage_drawer", "lamp_square", "side_table_tall", "bookshelf_qh", "laptop_desk", "coat_stand"), 2,
                        zones: S("Bedroom:futon_bed,nightstand_wood", "Office:laptop_desk,bookshelf_qh")),
                    R(Kit, "Japan", 1f, S("counter_upper", "counter_sink", "electric_stove", "fridge", "kn_round_set"), S("counter", "counter_upper", "fridge_small", "wood_shelves", "pantry_shelf", "prep_table", "stool_wood"), 2,
                        zones: S("Dining:kn_round_set,stool_wood", "Kitchen:counter,prep_table,pantry_shelf")),
                    R(Din, "Japan", 0.6f, S("cafe_table", "cafe_table", "coffee_cart"), S("cafe_table", "counter", "register_counter", "chalkboard", "stool_wood", "plant_big"), 3, 1, 2, true,
                        zones: S("Dining:cafe_table,cafe_table,cafe_table", "Dining:counter,register_counter,chalkboard", "Dining:kn_round_set,kn_round_set")),
                    bath("Japan"), office("Japan"),
                    R(Shop, "Japan", 1.1f, S("register_counter", "konbini_shelf", "konbini_shelf", "fridge"), S("konbini_shelf", "fridge", "fridge_small", "steel_shelf", "pantry_shelf", "coffee_cart", "chalkboard"), 3, 1, 2, true,
                        zones: S("Shop:konbini_shelf,konbini_shelf", "Shop:fridge,fridge,fridge_small", "Shop:pantry_shelf,steel_shelf,coffee_cart")),
                    storage("Japan"),
                    // coin laundry
                    R(Uti, "Japan", 0.6f, S("washer", "washer"), S("washer_stack", "dryer", "steel_shelf_narrow", "bath_sink", "plastic_container", "step_ladder"), 2, 0, 1,
                        zones: S("Utility:washer,washer,dryer", "Utility:washer_stack,washer_stack")),
                    R(Wor, "Japan", 0.4f, S("work_table", "tool_cart"), S("work_table", "steel_shelf_wide", "storage_cart", "tool_chest", "plastic_container", "step_ladder"), 3,
                        zones: S("Workshop:work_table,work_table,tool_chest", "Storage:steel_shelf_wide,storage_cart")),
                    hall("Japan"),
                },
            };
            var china = new ThemeDef
            {
                Country = MapCountry.China,
                NameKey = "map.country.China",
                Wall = KitMat("WallLacquer", new Color(0.9f, 0.85f, 0.78f), "LacquerWall", 6f, 1f),
                WallOuter = concreteWall,
                Ceiling = ceiling,
                HallFloor = Mat("FloorEpoxy", new Color(0.42f, 0.6f, 0.45f), tex: Texture("Epoxy"), tiling: 6f),
                Solid = mass,
                WarmLamp = new Color(1f, 0.62f, 0.42f),
                ColdLamp = new Color(0.86f, 0.94f, 1f),
                HarshLamp = new Color(0.72f, 1f, 0.76f),
                Looks = new[]
                {
                    new AreaLook { Areas = Liv | Bed, Floor = KitMat("FloorWoodDark", new Color(0.45f, 0.3f, 0.22f), "WoodFloor", 8f) },
                    new AreaLook { Areas = Din | Kit | Shop, Floor = KitMat("FloorRedTile", new Color(0.72f, 0.42f, 0.32f), "RedTile", 9f) },
                    new AreaLook { Areas = Bath, Floor = smallTile, Wall = tileWall },
                    new AreaLook { Areas = Wor | Off, Floor = KitMat("FloorTerrazzo", new Color(0.7f, 0.7f, 0.66f), "Terrazzo", 8f), Wall = KitMat("WallPlasterGreen", new Color(0.62f, 0.75f, 0.66f), "Plaster", 6f, 1.5f) },
                    new AreaLook { Areas = Sto | Uti, Floor = concrete, Wall = concreteWall },
                },
                Rooms = new[]
                {
                    // a family flat, the street restaurant and its kitchen, the electronics workshop
                    R(Liv, "China", 1f, S("cn_altar", "cn_sofa", "cn_tea_set"), S("cn_cabinet", "cn_commode", "cn_armchair", "display_shelves", "lamp_square", "side_table_tall", "plant"),
                        zones: S("Dining:round_table_set,cn_cabinet", "Living:cn_armchair,cn_armchair,altar_candles")),
                    R(Bed, "China", 0.8f, S("bed_single", "nightstand"), S("cn_cabinet", "dresser5", "side_table", "lamp_square", "side_table_tall"), 2,
                        zones: S("Bedroom:bed_single,nightstand", "Living:cn_cabinet,dresser5")),
                    R(Kit, "China", 1f, S("counter_upper", "electric_stove", "electric_stove", "counter_sink", "long_table"), S("counter", "prep_table", "fridge", "steel_shelf", "pantry_shelf", "stool_wood"), 2,
                        zones: S("Kitchen:counter,electric_stove,prep_table", "Storage:steel_shelf,pantry_shelf,fridge")),
                    R(Din, "China", 1.3f, S("round_table_set", "round_table_set", "cn_commode"), S("round_table_set", "register_counter", "cn_cabinet", "fridge_small", "stool_folding", "plant_big"), 3, 1, 2, true,
                        zones: S("Dining:round_table_set,round_table_set", "Dining:register_counter,cn_cabinet,fridge_small", "Dining:round_table_set,cn_commode")),
                    bath("China"), office("China"),
                    R(Shop, "China", 0.6f, S("register_counter", "steel_shelf_wide"), S("steel_shelf", "display_shelves", "pantry_shelf", "shelf_large", "fridge_small"), 3, 1, 2, true,
                        zones: S("Shop:steel_shelf_wide,steel_shelf_wide", "Shop:display_shelves,display_shelves,fridge_small", "Shop:steel_shelf,pantry_shelf,shelf_large")),
                    storage("China"),
                    // boiler room
                    R(Uti, "China", 0.6f, S("tool_chest"), S("barrel", "barrel_lid", "worn_rack", "steel_shelf_narrow", "propane_tank", "tyre", "plastic_container"), 3, 0, 1,
                        zones: S("Utility:worn_rack,barrel,barrel_lid", "Storage:steel_shelf_narrow,plastic_container")),
                    R(Wor, "China", 1.3f, S("repair_bench", "office_desk", "tool_cart"), S("repair_bench", "vice_bench", "office_desk", "storage_cart", "steel_shelf_wide", "tool_chest", "plastic_container", "stool_wood"), 3, 1, 2, true,
                        zones: S("Workshop:repair_bench,repair_bench,repair_bench", "Workshop:office_desk,office_desk,vice_bench", "Storage:steel_shelf_wide,storage_cart,tool_chest")),
                    hall("China"),
                },
            };
            var usa = new ThemeDef
            {
                Country = MapCountry.Usa,
                NameKey = "map.country.Usa",
                Wall = KitMat("WallStripe", new Color(0.8f, 0.75f, 0.66f), "StripeWall", 6f, 1f),
                WallOuter = concreteWall,
                Ceiling = ceiling,
                HallFloor = KitMat("FloorWoodUs", new Color(0.6f, 0.45f, 0.3f), "WoodFloor", 8f),
                Solid = mass,
                WarmLamp = new Color(1f, 0.82f, 0.58f),
                ColdLamp = new Color(0.88f, 0.94f, 1f),
                HarshLamp = new Color(0.84f, 1f, 0.8f),
                Looks = new[]
                {
                    new AreaLook { Areas = Liv | Off, Floor = KitMat("FloorBeigeCarpet", new Color(0.66f, 0.6f, 0.5f), "Carpet", 9f), Wall = KitMat("WallWoodPanel", new Color(0.55f, 0.4f, 0.28f), "WoodPanel", 6f, 1f) },
                    new AreaLook { Areas = Bed, Floor = KitMat("FloorBeigeCarpet", new Color(0.66f, 0.6f, 0.5f), "Carpet", 9f) },
                    new AreaLook { Areas = Din | Kit, Floor = KitMat("FloorChecker", Color.white, "Checker", 6f), Wall = tileWall },
                    new AreaLook { Areas = Bath, Floor = smallTile, Wall = tileWall },
                    new AreaLook { Areas = Shop, Floor = KitMat("FloorLinoleum", new Color(0.82f, 0.82f, 0.78f), "Linoleum", 8f) },
                    new AreaLook { Areas = Sto | Uti | Wor, Floor = concrete, Wall = concreteWall },
                },
                Rooms = new[]
                {
                    // a suburban house, the diner, the garage
                    R(Liv, "Usa", 1.2f, S("tv_sideboard", "us_sofa", "coffee_table_round"), S("fireplace", "armchair", "green_chair", "lounge_chair", "rocking", "bookcase_low", "lamp_floor", "side_table", "bookshelf_qh", "side_table_tall", "plant_big"),
                        zones: S("Dining:dining_set,bookcase_low", "Living:fireplace,armchair,armchair,lamp_floor")),
                    R(Bed, "Usa", 1f, S("bed_double", "classic_nightstand"), S("drawer3", "dresser5", "rocking", "lamp_floor", "laptop_desk", "bookcase_wide", "houseplant", "coat_stand"), 2,
                        zones: S("Bedroom:bed_single,nightstand", "Office:laptop_desk,bookcase_wide,rocking")),
                    R(Kit, "Usa", 1f, S("counter_upper", "counter_sink", "stove", "counter_upper", "fridge", "dining_set"), S("counter", "pantry_shelf", "fridge_small", "trash", "wheelie_bin"), 2,
                        zones: S("Dining:dining_set,pantry_shelf", "Kitchen:counter,counter_upper,counter")),
                    R(Din, "Usa", 1.2f, S("diner_counter", "diner_counter", "cafe_table"), S("cafe_table", "dining_set", "fridge", "register_counter", "coffee_cart", "chalkboard", "plant_big"), 3, 1, 2, true,
                        zones: S("Dining:cafe_table,cafe_table,cafe_table", "Dining:diner_counter,diner_counter,register_counter", "Dining:dining_set,coffee_cart")),
                    bath("Usa"), office("Usa"),
                    R(Shop, "Usa", 0.6f, S("register_counter", "konbini_shelf", "konbini_shelf"), S("konbini_shelf", "steel_shelf", "fridge", "pantry_shelf", "shelf_large", "coffee_cart"), 3, 1, 2, true,
                        zones: S("Shop:konbini_shelf,konbini_shelf", "Shop:fridge,fridge,steel_shelf", "Shop:pantry_shelf,shelf_large,coffee_cart")),
                    storage("Usa"),
                    // the garage
                    R(Uti, "Usa", 1.1f, S("shutter", "car", "tool_cart", "steel_shelf_wide"), S("drill_press", "tool_chest", "vice_bench", "worn_rack", "barrel", "barrel_lid", "tyre", "propane_tank", "wheelie_bin", "step_ladder"), 3, 1, 2, true,
                        zones: S("Utility:car,tool_chest", "Workshop:vice_bench,drill_press,worn_rack", "Storage:steel_shelf_wide,worn_rack,tyre")),
                    R(Wor, "Usa", 0.5f, S("tool_cart", "drill_press"), S("vice_bench", "office_desk", "steel_shelf_wide", "storage_cart", "tool_chest", "worn_rack", "tyre", "step_ladder"), 3,
                        zones: S("Workshop:vice_bench,vice_bench,tool_chest", "Storage:steel_shelf_wide,storage_cart")),
                    hall("Usa"),
                },
            };
            return new[] { korea, japan, china, usa };
        }

        // Extra generated textures for the country themes (32x32, point filtered like the rest).
        private static bool KitPixel(string name, int x, int y, float noise, out Color color)
        {
            var n = noise - 0.5f;
            switch (name)
            {
                case "Tatami":
                    // woven rush: fine horizontal weave, a dark cloth border every 16 px
                    var weave = (y % 2 == 0 ? 0.04f : -0.02f) + Mathf.Sin(x * 1.7f) * 0.015f;
                    var border = x % 16 < 2 ? -0.32f : 0f;
                    color = new Color(0.78f + weave + border + n * 0.05f, 0.76f + weave + border + n * 0.05f, 0.5f + weave * 0.5f + border * 0.6f + n * 0.04f);
                    return true;
                case "Shoji":
                    // paper panes in a wooden lattice, the lower quarter a solid wooden kick panel
                    var lattice = x % 8 == 0 || y % 10 == 0;
                    if (y < 8) { color = new Color(0.45f + n * 0.05f, 0.33f + n * 0.04f, 0.22f); return true; }
                    color = lattice ? new Color(0.42f + n * 0.04f, 0.3f, 0.2f) : new Color(0.93f + n * 0.04f, 0.91f + n * 0.04f, 0.84f + n * 0.03f);
                    return true;
                case "WoodFloor":
                    // planks along x, staggered joints
                    var plank = y / 4;
                    var joint = y % 4 == 0 || (x + plank * 11) % 32 == 0;
                    var tone = ((plank * 37) % 7) * 0.02f;
                    var grain = Mathf.Sin((x + plank * 5) * 0.5f) * 0.03f;
                    color = joint ? new Color(0.3f, 0.22f, 0.15f) : new Color(0.62f + tone + grain + n * 0.04f, 0.47f + tone + grain + n * 0.03f, 0.3f + tone * 0.5f + n * 0.02f);
                    return true;
                case "Linoleum":
                    var groutL = x % 16 == 0 || y % 16 == 0;
                    var scuffL = noise > 0.94f ? -0.18f : 0f;
                    color = groutL ? Gray(0.6f) : Gray(0.86f + n * 0.05f + scuffL);
                    return true;
                case "RedTile":
                    var groutR = x % 8 == 0 || y % 8 == 0;
                    var alt = ((x / 8) + (y / 8)) % 2 == 0 ? 0.05f : -0.03f;
                    color = groutR ? Gray(0.45f) : new Color(0.72f + alt + n * 0.06f, 0.38f + alt * 0.5f + n * 0.04f, 0.28f + n * 0.03f);
                    return true;
                case "Terrazzo":
                    var chip = noise > 0.82f ? (noise > 0.93f ? -0.3f : 0.15f) : 0f;
                    color = Gray(0.68f + n * 0.06f + chip);
                    return true;
                case "Plaster":
                    var stain = y < 6 ? (6 - y) * 0.03f : 0f;
                    color = Gray(0.88f + n * 0.05f - stain);
                    return true;
                case "LacquerWall":
                    // red lacquer dado (lower third) with a gold line, cream plaster above
                    if (y < 10) { color = new Color(0.55f + n * 0.06f, 0.1f + n * 0.03f, 0.08f); return true; }
                    if (y == 10) { color = new Color(0.8f, 0.62f, 0.2f); return true; }
                    color = new Color(0.9f + n * 0.04f, 0.86f + n * 0.04f, 0.76f + n * 0.03f);
                    return true;
                case "StripeWall":
                    // American wallpaper: soft vertical stripes over a wooden wainscot
                    if (y < 9) { color = new Color(0.5f + n * 0.05f, 0.36f + n * 0.04f, 0.24f); return true; }
                    var stripe = (x / 4) % 2 == 0 ? 0.05f : -0.03f;
                    color = new Color(0.82f + stripe + n * 0.04f, 0.76f + stripe + n * 0.04f, 0.62f + stripe * 0.5f + n * 0.03f);
                    return true;
                case "WoodPanel":
                    var groove = x % 6 == 0 ? -0.16f : 0f;
                    var g = Mathf.Sin(y * 0.7f + x * 0.2f) * 0.03f;
                    color = new Color(0.56f + groove + g + n * 0.04f, 0.4f + groove + g + n * 0.03f, 0.27f + groove * 0.6f + n * 0.02f);
                    return true;
                case "Checker":
                    var black = ((x / 8) + (y / 8)) % 2 == 0;
                    color = Gray((black ? 0.12f : 0.88f) + n * 0.06f - (noise > 0.95f ? 0.15f : 0f));
                    return true;
                case "Grating":
                    var bar = x % 4 == 0 || y % 4 == 0;
                    color = bar ? Gray(0.62f + n * 0.08f) : Gray(0.18f + n * 0.05f);
                    return true;
                case "PitWall":
                    var crackP = (x == (y * 2 + 5) % 32 && noise > 0.4f) ? -0.1f : 0f;
                    color = Gray(0.3f + n * 0.12f + crackP - (32 - y) * 0.004f);
                    return true;
            }
            color = default;
            return false;
        }
    }
}
