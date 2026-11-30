using System;
using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Map;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Editor
{
    // The wider appliance roster (design doc "빨 수 있는 가전 80종 설계안"): 73 more things the nose can drain,
    // on top of the original seven in BuildItems. Small ones (one hand) sit on shelves, in drawers and on tops;
    // medium ones on counters, desks and tables (a few on the floor); large ones stand on the floor like
    // furniture (ZoneKind.Floor: they only show up where the map offers floor spots).
    //
    // Watts are the real power draw, like the original seven: a hair dryer is a small jackpot, a fridge a big
    // box with little in it. Each appliance is a network prefab built from primitives in one of a few looks,
    // with a CC0 model fitted over the box where the project has one.
    public static partial class ElecMolePrototypeSetup
    {
        private enum AppSize { Small, Medium, Large }

        private enum AppLook
        {
            Box,      // plain box, dark panel on the front
            Screen,   // box with a glass screen / window on the front
            Round,    // standing cylinder with a dark lid
            Stick,    // thin standing cylinder (toothbrush, shaver, hand blender)
            Bar,      // thin cylinder lying along x (curling iron, soldering iron)
            Gun,      // barrel on a handle (hair dryer, drill, barcode scanner)
            Flat,     // thin slab with a dark face on top (power bank, e-dictionary)
            Plate,    // base with a dark cooking plate on top (hot plate, grill, waffle maker)
            Slots,    // box with dark slots on top
            Tower,    // tall box, grille low on the front, vent on top (heater, PC, air purifier)
            Door,     // tall box, door split and handle (fridge, dishwasher)
            Glass,    // tall box, glass upper front, dark slot low (vending machine, showcase)
            Drum,     // box with a round window (washer, dryer)
            Chest,    // low wide box with a glass lid (ice cream freezer)
            Arcade,   // tall cabinet with a tilted screen
            Table,    // table top on legs, optional skirt (mahjong table, kotatsu)
            Chair,    // seat, back and armrests (massage chair)
            Pod,      // lying capsule on wheels (vacuum, compressor)
            Lamp,     // round base, stem, head
        }

        private sealed class AppDef
        {
            public string Id;
            public int Watts;
            public AppSize Size;
            public AppLook Look;
            public Vector3 Body;              // metres before the size scale, W x H x D, front +Z
            public Color Color;
            public MapArea Areas;
            public ZoneKind[] Zones;
            public int Countries;
            public float Weight = 1f;
            public int MinLevel = 1;
            public int MaxPerMap = 99;
            public string Model;              // optional CC0 model fitted over the box
            public float ModelYaw;
        }

        // Small things are scaled up more than the rest so they still read at a glance in the dark.
        private static float AppScale(AppSize size) => size switch
        {
            AppSize.Small => 1.8f,
            AppSize.Medium => ApplianceScale,
            _ => 1f,
        };

        private static ItemEntry[] ExtraApplianceItems(NetworkPrefabsList prefabs)
        {
            var items = new List<ItemEntry>();
            foreach (var d in ApplianceDefs())
            {
                var def = d;
                var prefab = NetPrefab(prefabs, "Appliance_" + def.Id, () => BuildExtraAppliance(def));
                var s = AppScale(def.Size);
                items.Add(new ItemEntry
                {
                    Id = def.Id,
                    Prefab = prefab,
                    Watts = def.Watts,
                    Areas = def.Areas,
                    Zones = def.Zones,
                    Footprint = new Vector2(def.Body.x, def.Body.z) * s,
                    Height = def.Body.y * s,
                    Weight = def.Weight,
                    MinLevel = def.MinLevel,
                    Countries = def.Countries,
                    MaxPerMap = def.MaxPerMap,
                });
            }
            return items.ToArray();
        }

        // ---------------- the roster ----------------

        private static AppDef[] ApplianceDefs()
        {
            const MapArea Liv = MapArea.Living, Bed = MapArea.Bedroom, Kit = MapArea.Kitchen, Din = MapArea.Dining, Bath = MapArea.Bath,
                Off = MapArea.Office, Shop = MapArea.Shop, Sto = MapArea.Storage, Uti = MapArea.Utility, Wor = MapArea.Workshop, Hall = MapArea.Hall;
            var top = ZoneKind.Top;
            var shelf = ZoneKind.Shelf;
            var inside = ZoneKind.Inside;
            var floor = ZoneKind.Floor;
            ZoneKind[] Z(params ZoneKind[] z) => z;

            var white = new Color(0.82f, 0.81f, 0.77f);
            var cream = new Color(0.78f, 0.74f, 0.62f);
            var grey = new Color(0.55f, 0.56f, 0.57f);
            var beige = new Color(0.72f, 0.66f, 0.54f);
            var black = new Color(0.12f, 0.12f, 0.13f);
            var steel = new Color(0.62f, 0.64f, 0.66f);
            var red = new Color(0.6f, 0.14f, 0.11f);
            var pink = new Color(0.78f, 0.5f, 0.55f);
            var blue = new Color(0.22f, 0.36f, 0.58f);
            var green = new Color(0.3f, 0.48f, 0.32f);
            var yellow = new Color(0.8f, 0.66f, 0.2f);
            var brown = new Color(0.42f, 0.27f, 0.15f);
            var mint = new Color(0.55f, 0.75f, 0.68f);
            var orange = new Color(0.82f, 0.45f, 0.16f);

            AppDef A(string id, int watts, AppSize size, AppLook look, Vector3 body, Color color, MapArea areas, ZoneKind[] zones,
                int countries = All, float weight = 1f, int minLevel = 1, int maxPerMap = 99, string model = null, float modelYaw = 0f) => new()
            {
                Id = id, Watts = watts, Size = size, Look = look, Body = body, Color = color, Areas = areas, Zones = zones,
                Countries = countries, Weight = weight, MinLevel = minLevel, MaxPerMap = maxPerMap, Model = model, ModelYaw = modelYaw,
            };
            const AppSize S = AppSize.Small, M = AppSize.Medium, L = AppSize.Large;

            return new[]
            {
                // ---- small (25): one hand, shelves / drawers / tops ----
                A("toothbrush", 2, S, AppLook.Stick, new Vector3(0.04f, 0.22f, 0.04f), white, Bath, Z(shelf, top), All, 0.8f),
                A("shaver", 8, S, AppLook.Stick, new Vector3(0.06f, 0.15f, 0.045f), black, Bath | Bed, Z(shelf, inside, top), All, 0.7f),
                A("hairdryer", 1500, S, AppLook.Gun, new Vector3(0.09f, 0.24f, 0.22f), pink, Bath | Bed, Z(top, inside, shelf), All, 0.6f, 1, 2),
                A("curlingiron", 60, S, AppLook.Bar, new Vector3(0.32f, 0.04f, 0.04f), black, Bath | Bed, Z(top, inside), K | J, 0.7f),
                A("powerbank", 20, S, AppLook.Flat, new Vector3(0.07f, 0.022f, 0.14f), grey, Liv | Bed | Off | Shop, Z(top, inside), All, 0.8f),
                A("cordlessphone", 5, S, AppLook.Box, new Vector3(0.12f, 0.09f, 0.18f), cream, Liv | Off | Hall, Z(top, inside), All, 0.8f),
                A("alarmradio", 5, S, AppLook.Screen, new Vector3(0.2f, 0.09f, 0.1f), black, Bed, Z(top), U, 1f, 1, 99, PH("alarm_clock_01")),
                A("edictionary", 2, S, AppLook.Flat, new Vector3(0.16f, 0.025f, 0.1f), blue, Bed | Off, Z(inside, top), K | J, 0.8f),
                A("handheldgame", 5, S, AppLook.Flat, new Vector3(0.15f, 0.03f, 0.08f), grey, Liv | Bed, Z(inside, top), J, 1f),
                A("walkman", 3, S, AppLook.Box, new Vector3(0.17f, 0.13f, 0.04f), steel, Bed, Z(inside, top, shelf), J, 1f, 1, 99, PH("portable_cassette_player")),
                A("bugzapper", 3, S, AppLook.Flat, new Vector3(0.2f, 0.025f, 0.48f), yellow, Liv | Bed | Shop, Z(top), K | C, 0.9f),
                A("mosquitomat", 5, S, AppLook.Box, new Vector3(0.08f, 0.035f, 0.06f), green, Bed, Z(top, inside), K | J, 0.8f),
                A("handblender", 300, S, AppLook.Stick, new Vector3(0.06f, 0.38f, 0.06f), white, Kit, Z(inside, shelf), All, 0.7f),
                A("coffeegrinder", 150, S, AppLook.Round, new Vector3(0.1f, 0.18f, 0.1f), black, Kit | Din, Z(top), U, 0.9f),
                A("eggsteamer", 350, S, AppLook.Round, new Vector3(0.18f, 0.14f, 0.18f), white, Kit, Z(shelf, top, inside), K, 0.9f),
                // (2026-11-29: small enough to be put away in a kitchen cabinet - its compartments are 25 cm high)
                A("handmixer", 200, S, AppLook.Gun, new Vector3(0.08f, 0.13f, 0.18f), white, Kit, Z(inside, shelf, top), All, 0.9f),
                A("kitchenscale", 5, S, AppLook.Flat, new Vector3(0.2f, 0.03f, 0.2f), steel, Kit, Z(inside, shelf, top), All, 0.8f),
                A("pencilsharpener", 20, S, AppLook.Box, new Vector3(0.1f, 0.12f, 0.13f), cream, Off, Z(top), J, 0.9f),
                A("desklamp", 40, S, AppLook.Lamp, new Vector3(0.18f, 0.36f, 0.26f), green, Off | Bed, Z(top), All, 0.8f, 1, 99, PH("industrial_pipe_lamp")),
                A("solderingiron", 40, S, AppLook.Bar, new Vector3(0.25f, 0.03f, 0.03f), orange, Wor, Z(top, inside), C, 1f),
                A("cordlessdrill", 500, S, AppLook.Gun, new Vector3(0.06f, 0.24f, 0.2f), yellow, Uti | Wor | Sto, Z(shelf, inside, top), U, 1f, 1, 2),
                A("lantern", 10, S, AppLook.Round, new Vector3(0.12f, 0.22f, 0.12f), green, Sto | Uti, Z(shelf), All, 0.8f),
                A("camcorder", 10, S, AppLook.Box, new Vector3(0.08f, 0.1f, 0.2f), black, Liv, Z(shelf, inside), J, 0.9f),
                A("iron", 1200, S, AppLook.Box, new Vector3(0.12f, 0.13f, 0.26f), blue, Uti | Bed, Z(shelf, inside), All, 0.6f, 1, 2),
                A("handwarmer", 10, S, AppLook.Flat, new Vector3(0.07f, 0.02f, 0.1f), orange, Bed | Shop, Z(inside, top), J, 0.8f),
                A("walkietalkie", 5, S, AppLook.Box, new Vector3(0.06f, 0.18f, 0.04f), black, Off | Sto | Wor, Z(shelf, top), All, 0.7f),
                A("barcodescanner", 5, S, AppLook.Gun, new Vector3(0.07f, 0.16f, 0.16f), black, Shop, Z(top), All, 0.9f),

                // ---- medium (28 new; the original seven are in BuildItems): counters, desks, tables ----
                A("coffeemaker", 900, M, AppLook.Box, new Vector3(0.22f, 0.34f, 0.26f), black, Kit | Off | Din, Z(top), U, 1f),
                A("blender", 600, M, AppLook.Round, new Vector3(0.18f, 0.4f, 0.18f), white, Kit | Din, Z(top), All, 0.8f),
                A("wafflemaker", 1000, M, AppLook.Plate, new Vector3(0.28f, 0.12f, 0.32f), steel, Kit | Din, Z(top), U, 0.9f),
                A("hotplate", 1800, M, AppLook.Plate, new Vector3(0.3f, 0.08f, 0.34f), white, Kit | Din, Z(top), C, 1f, 1, 2),
                A("steamer", 1000, M, AppLook.Round, new Vector3(0.3f, 0.32f, 0.3f), steel, Kit, Z(top), C, 1f),
                A("soymilkmaker", 800, M, AppLook.Round, new Vector3(0.16f, 0.32f, 0.2f), white, Kit, Z(top), C, 0.9f),
                A("hotpot", 1300, M, AppLook.Round, new Vector3(0.32f, 0.16f, 0.32f), steel, Din, Z(top), C, 1.1f, 1, 3),
                A("grillplate", 1200, M, AppLook.Plate, new Vector3(0.4f, 0.07f, 0.3f), black, Din | Kit, Z(top), K, 1.1f, 1, 3),
                A("takoyakimaker", 650, M, AppLook.Plate, new Vector3(0.36f, 0.08f, 0.24f), red, Kit | Shop, Z(top), J, 1f),
                A("thermopot", 700, M, AppLook.Round, new Vector3(0.22f, 0.32f, 0.26f), cream, Kit | Off, Z(top), J, 1f, 1, 99, PH("vintage_electric_kettle")),
                A("odenwarmer", 1000, M, AppLook.Plate, new Vector3(0.5f, 0.18f, 0.35f), steel, Shop, Z(top), J, 1.2f, 1, 2),
                A("desktoppc", 300, M, AppLook.Tower, new Vector3(0.18f, 0.42f, 0.42f), beige, Off, Z(top), All, 1f),
                A("crtmonitor", 80, M, AppLook.Screen, new Vector3(0.4f, 0.38f, 0.4f), beige, Off, Z(top), All, 1f, 1, 99, PH("television_02")),
                A("printer", 500, M, AppLook.Box, new Vector3(0.4f, 0.25f, 0.38f), grey, Off, Z(top), All, 0.8f),
                A("faxmachine", 50, M, AppLook.Box, new Vector3(0.32f, 0.12f, 0.26f), cream, Off, Z(top), K | J, 0.9f),
                A("vcr", 30, M, AppLook.Slots, new Vector3(0.43f, 0.1f, 0.3f), black, Liv, Z(top, shelf, inside), All, 0.9f),
                A("gameconsole", 20, M, AppLook.Slots, new Vector3(0.25f, 0.07f, 0.2f), grey, Liv, Z(shelf, top, inside), J, 1f),
                A("boombox", 40, M, AppLook.Screen, new Vector3(0.5f, 0.3f, 0.16f), steel, Liv | Bed | Uti, Z(top, shelf), U, 1f, 1, 99, PH("boombox")),
                A("cashregister", 50, M, AppLook.Screen, new Vector3(0.38f, 0.25f, 0.38f), cream, Shop | Din, Z(top), All, 1.2f, 1, 2),
                A("sewingmachine", 100, M, AppLook.Box, new Vector3(0.4f, 0.3f, 0.18f), white, Bed | Wor, Z(top), C, 1f),
                A("oscilloscope", 100, M, AppLook.Screen, new Vector3(0.32f, 0.2f, 0.36f), grey, Wor, Z(top, shelf), C, 1.1f),
                A("humidifier", 30, M, AppLook.Round, new Vector3(0.2f, 0.3f, 0.2f), mint, Bed | Liv, Z(top, floor), K, 0.9f),
                A("dehumidifier", 300, M, AppLook.Tower, new Vector3(0.34f, 0.55f, 0.24f), white, Uti | Sto, Z(floor), J, 0.9f),
                A("airpurifier", 50, M, AppLook.Tower, new Vector3(0.3f, 0.6f, 0.22f), white, Liv | Off, Z(floor), K, 0.9f),
                A("heater", 1500, M, AppLook.Tower, new Vector3(0.4f, 0.45f, 0.2f), cream, Liv | Bed | Off, Z(floor), All, 0.7f, 1, 2),
                A("vacuum", 1200, M, AppLook.Pod, new Vector3(0.28f, 0.25f, 0.4f), red, Sto | Uti | Liv, Z(floor, inside), All, 0.7f, 1, 2),
                A("karaoke", 300, M, AppLook.Slots, new Vector3(0.43f, 0.15f, 0.35f), black, Liv, Z(top, inside), K, 1f, 1, 2),
                A("electricmat", 200, M, AppLook.Box, new Vector3(0.45f, 0.15f, 0.35f), red, Bed, Z(inside, shelf), K, 1f),

                // ---- large (20): stand on the floor like furniture ----
                // (the Kenney fridge: its doors are separate nodes, so it opens - OpenableRig)
                A("fridge2door", 300, L, AppLook.Door, new Vector3(0.8f, 1.8f, 0.7f), white, Kit, Z(floor), All, 1f, 1, 1, KN("kitchenFridgeLarge"), KF),
                A("kimchifridge", 200, L, AppLook.Door, new Vector3(0.9f, 0.9f, 0.65f), beige, Kit | Uti, Z(floor), K, 1.2f, 1, 1),
                A("washer", 2000, L, AppLook.Drum, new Vector3(0.6f, 0.85f, 0.6f), white, Uti | Bath, Z(floor), All, 1f, 1, 2, QH("Bathroom_WashingMachine")),
                A("dryer", 3000, L, AppLook.Drum, new Vector3(0.6f, 0.85f, 0.6f), white, Uti, Z(floor), U, 1f, 2, 1, KN("dryer"), KF),
                A("dishwasher", 1800, L, AppLook.Door, new Vector3(0.6f, 0.85f, 0.6f), steel, Kit, Z(floor), U, 1f, 1, 1),
                A("ovenrange", 3000, L, AppLook.Screen, new Vector3(0.76f, 0.92f, 0.65f), white, Kit, Z(floor), U, 1f, 2, 1, QH("Kitchen_Oven")),
                A("deepfryer", 3000, L, AppLook.Plate, new Vector3(0.4f, 0.9f, 0.6f), steel, Din, Z(floor), U, 1f, 2, 1),
                A("bigtv", 250, L, AppLook.Screen, new Vector3(0.9f, 1f, 0.6f), brown, Liv, Z(floor), U, 1f, 1, 1, PH("Television_01")),
                A("standaircon", 2000, L, AppLook.Tower, new Vector3(0.4f, 1.75f, 0.3f), white, Liv | Off, Z(floor), K, 1f, 1, 1),
                A("windowaircon", 1200, L, AppLook.Slots, new Vector3(0.6f, 0.4f, 0.55f), beige, Bed | Off, Z(floor), U, 1f, 1, 1),
                A("vendingmachine", 400, L, AppLook.Glass, new Vector3(0.9f, 1.8f, 0.75f), red, Hall | Shop, Z(floor), J, 1.3f, 1, 2),
                A("showcasefridge", 500, L, AppLook.Glass, new Vector3(0.65f, 1.9f, 0.6f), white, Shop, Z(floor), K | J, 1.2f, 1, 2),
                A("icecreamfreezer", 300, L, AppLook.Chest, new Vector3(1.2f, 0.85f, 0.65f), white, Shop | Sto, Z(floor), K, 1.2f, 1, 1),
                A("arcade", 200, L, AppLook.Arcade, new Vector3(0.65f, 1.7f, 0.8f), blue, Shop | Hall, Z(floor), J, 1.2f, 1, 2),
                A("jukebox", 300, L, AppLook.Arcade, new Vector3(0.8f, 1.5f, 0.6f), red, Din, Z(floor), U, 1.2f, 1, 1),
                A("waterdispenser", 500, L, AppLook.Tower, new Vector3(0.32f, 1.2f, 0.35f), white, Off | Hall, Z(floor), K, 1.1f, 1, 1),
                A("massagechair", 150, L, AppLook.Chair, new Vector3(0.8f, 1.15f, 1.3f), brown, Liv, Z(floor), K | J, 1f, 1, 1),
                A("mahjongtable", 300, L, AppLook.Table, new Vector3(0.95f, 0.78f, 0.95f), green, Liv, Z(floor), C, 1.2f, 1, 1),
                A("kotatsu", 600, L, AppLook.Table, new Vector3(0.8f, 0.4f, 0.8f), orange, Liv, Z(floor), J, 1.2f, 1, 1),
                A("aircompressor", 1500, L, AppLook.Pod, new Vector3(0.7f, 0.6f, 0.35f), red, Uti | Wor, Z(floor), U, 1f, 1, 1),
            };
        }

        // ---------------- building one ----------------

        private static Material AppTint(Color c) => Mat("AppTint_" + ColorUtility.ToHtmlStringRGB(c), c);

        private static GameObject BuildExtraAppliance(AppDef d)
        {
            var root = NetRoot("Appliance_" + d.Id, Vector3.zero, 0f);
            var t = root.transform;
            var b = d.Body;
            var w = b.x;
            var h = b.y;
            var z = b.z;
            var fz = z / 2f;   // front face
            var body = AppTint(d.Color);
            var dark = Mat("ApplianceDark", new Color(0.12f, 0.12f, 0.13f));
            var glass = Mat("ScreenGlass", new Color(0.03f, 0.04f, 0.045f));
            var metal = Mat("ApplianceMetal", new Color(0.6f, 0.62f, 0.66f));
            var parts = new List<string>();
            void Add(string n, PrimitiveType type, Vector3 c, Vector3 s, Material m, Vector3 euler = default)
            {
                Shape(t, n, type, c, euler, s, m);
                parts.Add(n);
            }
            var cube = PrimitiveType.Cube;
            var cyl = PrimitiveType.Cylinder;
            // a Unity cylinder is 2 units tall at scale 1: height h -> scale.y = h / 2
            switch (d.Look)
            {
                case AppLook.Box:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Panel", cube, new Vector3(-w * 0.1f, h * 0.55f, fz + 0.002f), new Vector3(w * 0.6f, h * 0.45f, 0.006f), dark);
                    break;
                case AppLook.Screen:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Screen", cube, new Vector3(-w * 0.08f, h * 0.55f, fz + 0.002f), new Vector3(w * 0.68f, h * 0.62f, 0.006f), glass);
                    Add("Knobs", cube, new Vector3(w * 0.38f, h * 0.55f, fz + 0.004f), new Vector3(w * 0.1f, h * 0.5f, 0.01f), dark);
                    break;
                case AppLook.Round:
                    Add("Body", cyl, new Vector3(0f, h * 0.45f, 0f), new Vector3(w, h * 0.45f, z), body);
                    Add("Lid", cyl, new Vector3(0f, h * 0.95f, 0f), new Vector3(w * 0.9f, h * 0.05f, z * 0.9f), dark);
                    break;
                case AppLook.Stick:
                    Add("Body", cyl, new Vector3(0f, h * 0.4f, 0f), new Vector3(w, h * 0.4f, z), body);
                    Add("Head", cyl, new Vector3(0f, h * 0.9f, 0f), new Vector3(w * 0.8f, h * 0.1f, z * 0.8f), dark);
                    break;
                case AppLook.Bar:
                    Add("Body", cyl, new Vector3(w * 0.15f, h / 2f, 0f), new Vector3(h, w * 0.35f, z), body, new Vector3(0f, 0f, 90f));
                    Add("Grip", cyl, new Vector3(-w * 0.35f, h / 2f, 0f), new Vector3(h * 1.1f, w * 0.15f, z * 1.1f), dark, new Vector3(0f, 0f, 90f));
                    break;
                case AppLook.Gun:
                {
                    var barrel = Mathf.Min(w, h * 0.4f);
                    Add("Barrel", cyl, new Vector3(0f, h - barrel / 2f, 0f), new Vector3(barrel, z / 2f, barrel), body, new Vector3(90f, 0f, 0f));
                    Add("Handle", cube, new Vector3(0f, (h - barrel) / 2f, -z * 0.15f), new Vector3(w * 0.7f, h - barrel, barrel * 0.8f), dark);
                    break;
                }
                case AppLook.Flat:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Face", cube, new Vector3(0f, h + 0.002f, z * 0.05f), new Vector3(w * 0.8f, 0.004f, z * 0.6f), glass);
                    break;
                case AppLook.Plate:
                    Add("Body", cube, new Vector3(0f, (h - 0.02f) / 2f, 0f), new Vector3(w, h - 0.02f, z), body);
                    Add("Plate", cube, new Vector3(0f, h - 0.01f, 0f), new Vector3(w * 0.86f, 0.02f, z * 0.8f), dark);
                    Add("Knob", cyl, new Vector3(w * 0.35f, h * 0.45f, fz + 0.01f), new Vector3(0.03f, 0.01f, 0.03f), dark, new Vector3(90f, 0f, 0f));
                    break;
                case AppLook.Slots:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Slot", cube, new Vector3(-w * 0.15f, h * 0.55f, fz + 0.002f), new Vector3(w * 0.5f, h * 0.18f, 0.006f), dark);
                    Add("Buttons", cube, new Vector3(w * 0.32f, h * 0.4f, fz + 0.002f), new Vector3(w * 0.2f, h * 0.12f, 0.006f), metal);
                    break;
                case AppLook.Tower:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Grille", cube, new Vector3(0f, h * 0.3f, fz + 0.002f), new Vector3(w * 0.75f, h * 0.35f, 0.006f), dark);
                    Add("Vent", cube, new Vector3(0f, h + 0.002f, 0f), new Vector3(w * 0.7f, 0.004f, z * 0.6f), dark);
                    Add("Display", cube, new Vector3(0f, h * 0.78f, fz + 0.002f), new Vector3(w * 0.4f, h * 0.08f, 0.006f), glass);
                    break;
                case AppLook.Door:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Split", cube, new Vector3(0f, h * 0.62f, fz + 0.002f), new Vector3(w * 0.98f, 0.012f, 0.006f), dark);
                    Add("Handle", cube, new Vector3(w * 0.38f, h * 0.45f, fz + 0.02f), new Vector3(0.025f, h * 0.25f, 0.03f), metal);
                    Add("Handle2", cube, new Vector3(w * 0.38f, h * 0.8f, fz + 0.02f), new Vector3(0.025f, h * 0.12f, 0.03f), metal);
                    break;
                case AppLook.Glass:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Window", cube, new Vector3(-w * 0.08f, h * 0.6f, fz + 0.002f), new Vector3(w * 0.7f, h * 0.6f, 0.006f), glass);
                    Add("Slot", cube, new Vector3(0f, h * 0.12f, fz + 0.002f), new Vector3(w * 0.6f, h * 0.08f, 0.006f), dark);
                    Add("Buttons", cube, new Vector3(w * 0.38f, h * 0.6f, fz + 0.002f), new Vector3(w * 0.1f, h * 0.3f, 0.006f), metal);
                    break;
                case AppLook.Drum:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Window", cyl, new Vector3(0f, h * 0.45f, fz + 0.005f), new Vector3(w * 0.6f, 0.005f, w * 0.6f), glass, new Vector3(90f, 0f, 0f));
                    Add("Controls", cube, new Vector3(0f, h * 0.9f, fz + 0.002f), new Vector3(w * 0.9f, h * 0.1f, 0.006f), dark);
                    break;
                case AppLook.Chest:
                    Add("Body", cube, new Vector3(0f, h / 2f, 0f), b, body);
                    Add("Lid", cube, new Vector3(0f, h + 0.002f, 0f), new Vector3(w * 0.9f, 0.004f, z * 0.85f), glass);
                    break;
                case AppLook.Arcade:
                    Add("Body", cube, new Vector3(0f, h / 2f, -z * 0.1f), new Vector3(w, h, z * 0.8f), body);
                    Add("Desk", cube, new Vector3(0f, h * 0.55f, z * 0.3f), new Vector3(w, 0.06f, z * 0.4f), dark);
                    Add("Screen", cube, new Vector3(0f, h * 0.75f, z * 0.3f + 0.01f), new Vector3(w * 0.75f, h * 0.25f, 0.01f), glass, new Vector3(-20f, 0f, 0f));
                    break;
                case AppLook.Table:
                    Add("Top", cube, new Vector3(0f, h - 0.03f, 0f), new Vector3(w, 0.06f, z), body);
                    Add("Skirt", cube, new Vector3(0f, (h - 0.06f) / 2f, 0f), new Vector3(w * 0.92f, h - 0.06f, z * 0.92f), dark);
                    break;
                case AppLook.Chair:
                    Add("Seat", cube, new Vector3(0f, h * 0.22f, z * 0.1f), new Vector3(w, h * 0.44f, z * 0.55f), body);
                    Add("Back", cube, new Vector3(0f, h * 0.6f, -z * 0.32f), new Vector3(w * 0.8f, h * 0.8f, z * 0.2f), body, new Vector3(-12f, 0f, 0f));
                    Add("ArmL", cube, new Vector3(-w * 0.45f, h * 0.5f, z * 0.05f), new Vector3(w * 0.1f, h * 0.2f, z * 0.6f), dark);
                    Add("ArmR", cube, new Vector3(w * 0.45f, h * 0.5f, z * 0.05f), new Vector3(w * 0.1f, h * 0.2f, z * 0.6f), dark);
                    Add("Footrest", cube, new Vector3(0f, h * 0.12f, z * 0.42f), new Vector3(w * 0.5f, h * 0.24f, z * 0.16f), dark, new Vector3(20f, 0f, 0f));
                    break;
                case AppLook.Pod:
                {
                    var r = Mathf.Min(h, z) * 0.85f;
                    Add("Body", PrimitiveType.Capsule, new Vector3(0f, h * 0.55f, 0f), new Vector3(r, w / 2f, r), body, new Vector3(0f, 0f, 90f));
                    Add("WheelL", cyl, new Vector3(-w * 0.3f, 0.05f, 0f), new Vector3(0.1f, 0.02f, 0.1f), dark, new Vector3(0f, 0f, 90f));
                    Add("WheelR", cyl, new Vector3(w * 0.3f, 0.05f, 0f), new Vector3(0.1f, 0.02f, 0.1f), dark, new Vector3(0f, 0f, 90f));
                    break;
                }
                case AppLook.Lamp:
                    Add("Base", cyl, new Vector3(0f, 0.01f, 0f), new Vector3(w, 0.01f, w), dark);
                    Add("Stem", cyl, new Vector3(0f, h * 0.45f, 0f), new Vector3(0.02f, h * 0.45f, 0.02f), metal);
                    Add("Head", cyl, new Vector3(0f, h * 0.9f, z * 0.25f), new Vector3(w * 0.7f, h * 0.08f, w * 0.7f), body, new Vector3(30f, 0f, 0f));
                    break;
            }

            var indicator = Shape(t, "Indicator", PrimitiveType.Cube, new Vector3(w * 0.3f, Mathf.Max(0.015f, h * 0.15f), fz + 0.006f), Vector3.zero,
                new Vector3(0.018f, 0.013f, 0.006f), Mat("Indicator", Color.white, unlit: true));

            // a CC0 model over the box where there is one; the primitives stay as the fallback look
            if (!string.IsNullOrEmpty(d.Model))
            {
                var model = Dress(t, d.Model, Vector3.zero, b, d.ModelYaw, true);
                if (model != null)
                {
                    HideRenderers(t, parts.ToArray());
                    var mb = Bounds(model.gameObject);
                    var min = t.InverseTransformPoint(mb.min);
                    var max = t.InverseTransformPoint(mb.max);
                    var lo = Vector3.Min(min, max);
                    var hi = Vector3.Max(min, max);
                    indicator.transform.localPosition = SurfacePoint(t, model, new Vector2(Mathf.Lerp(lo.x, hi.x, 0.75f), Mathf.Lerp(lo.y, hi.y, 0.25f)), hi.z)
                        ?? new Vector3((lo.x + hi.x) / 2f, (lo.y + hi.y) / 2f, hi.z);
                }
            }
            foreach (var rend in root.GetComponentsInChildren<Renderer>())
                if (d.Size == AppSize.Small) rend.shadowCastingMode = ShadowCastingMode.Off;   // tiny shadows only flicker

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, h / 2f, 0f);
            collider.size = b;
            root.transform.localScale = Vector3.one * AppScale(d.Size);
            var appliance = FinishAppliance(root, "appliance." + d.Id, d.Watts, indicator.GetComponent<Renderer>(), h);
            if (d.Size == AppSize.Large && root.TryGetComponent<Rigidbody>(out var rb)) rb.mass = 60f;
            // a model (or primitive) with separate door / drawer nodes opens the R.E.P.O. way: the doors on a
            // "Doors" child (the root's Interactable is the Appliance), the root box cut back behind them
            if (OpenableRig.CanRig(root))
            {
                var doors = new GameObject("Doors");
                doors.transform.SetParent(root.transform, false);
                OpenableRig.Rig(root, d.Id.Contains("fridge") ? "openable.fridge" : "openable.cupboard", null, doors);
            }
            return appliance.gameObject;
        }
    }
}
