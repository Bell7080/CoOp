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
    // The table gives each one's real power draw; what it holds comes out of its size in the game, its shape and that
    // draw (AppliancePower, 2026-12-30), like the original seven. Each appliance is a network prefab built from primitives in one of a few looks, with a
    // model fitted over them (2026-12-05: every one has a model; the primitives are only the fallback). A Body has its
    // model's proportions, so the collider and the footprint fit what you see.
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
            public int Draw;                  // the real thing's power draw, in watts
            public int Watts => AppliancePower.WattsOf(AppliancePower.LitresOf(Body * AppScale(Size), Solid > 0f ? Solid : SolidShare(Look)), Draw);
            public float Solid;               // the share of its box it fills, where its look says it wrong (0: by the look)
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

        // How much of its box a thing of this shape fills, roughly: a table is mostly air under its top.
        private static float SolidShare(AppLook look) => look switch
        {
            AppLook.Lamp => 0.3f,
            AppLook.Table or AppLook.Gun => 0.5f,
            AppLook.Chair or AppLook.Pod => 0.65f,
            AppLook.Stick or AppLook.Round => 0.8f,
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

            AppDef A(string id, int draw, AppSize size, AppLook look, Vector3 body, Color color, MapArea areas, ZoneKind[] zones,
                int countries = All, float weight = 1f, int minLevel = 1, int maxPerMap = 99, string model = null, float modelYaw = 0f, float solid = 0f) => new()
            {
                Id = id, Draw = draw, Size = size, Look = look, Body = body, Color = color, Areas = areas, Zones = zones,
                Countries = countries, Weight = weight, MinLevel = minLevel, MaxPerMap = maxPerMap, Model = model, ModelYaw = modelYaw, Solid = solid,
            };
            const AppSize S = AppSize.Small, M = AppSize.Medium, L = AppSize.Large;

            return new[]
            {
                // ---- small (25): one hand, shelves / drawers / tops ----
                A("toothbrush", 2, S, AppLook.Stick, new Vector3(0.036f, 0.22f, 0.036f), white, Bath, Z(shelf, top), All, 0.8f, 1, 99, FN("toothbrush")),
                A("shaver", 8, S, AppLook.Stick, new Vector3(0.066f, 0.15f, 0.054f), black, Bath | Bed, Z(shelf, inside, top), All, 0.7f, 1, 99, AP("shaver")),
                A("hairdryer", 1500, S, AppLook.Gun, new Vector3(0.207f, 0.072f, 0.22f), pink, Bath | Bed, Z(top, inside, shelf), All, 0.6f, 1, 2, PP("hairdryer")),
                A("curlingiron", 60, S, AppLook.Bar, new Vector3(0.12f, 0.05f, 0.22f), black, Bath | Bed, Z(top, inside), K | J, 0.7f, 1, 99, FN("curlingiron")),
                A("powerbank", 20, S, AppLook.Flat, new Vector3(0.07f, 0.022f, 0.141f), grey, Liv | Bed | Off | Shop, Z(top, inside), All, 0.8f, 1, 99, FN("powerbank")),
                A("cordlessphone", 5, S, AppLook.Box, new Vector3(0.12f, 0.084f, 0.216f), cream, Liv | Off | Hall, Z(top, inside), All, 0.8f, 1, 99, AP("cordlessphone")),
                A("alarmradio", 5, S, AppLook.Screen, new Vector3(0.09f, 0.12f, 0.046f), black, Bed, Z(top), U | K, 1f, 1, 99, FN("alarmradio")),
                A("edictionary", 2, S, AppLook.Flat, new Vector3(0.16f, 0.093f, 0.137f), blue, Bed | Off, Z(inside, top), K | J, 0.8f, 1, 99, AP("edictionary")),
                A("handheldgame", 5, S, AppLook.Flat, new Vector3(0.15f, 0.029f, 0.08f), grey, Liv | Bed, Z(inside, top), J, 1f, 1, 99, AP("handheldgame")),
                A("walkman", 3, S, AppLook.Box, new Vector3(0.17f, 0.13f, 0.04f), steel, Bed, Z(inside, top, shelf), J, 1f, 1, 99, PH("portable_cassette_player")),
                A("bugzapper", 3, S, AppLook.Flat, new Vector3(0.208f, 0.029f, 0.473f), yellow, Liv | Bed | Shop, Z(top), K | C, 0.9f, 1, 99, AP("bugzapper"), solid: 0.4f),
                A("mosquitomat", 5, S, AppLook.Box, new Vector3(0.08f, 0.033f, 0.079f), green, Bed, Z(top, inside), K | J, 0.8f, 1, 99, AP("mosquitomat")),
                A("handblender", 300, S, AppLook.Stick, new Vector3(0.06f, 0.34f, 0.06f), white, Kit, Z(inside, shelf), All, 0.7f, 1, 99, FN("handblender")),
                A("coffeegrinder", 150, S, AppLook.Round, new Vector3(0.118f, 0.2f, 0.139f), black, Kit | Din, Z(top), U, 0.9f, 1, 99, PG("coffee_grinder")),
                A("eggsteamer", 350, S, AppLook.Round, new Vector3(0.18f, 0.14f, 0.182f), white, Kit, Z(shelf, top, inside), K, 0.9f, 1, 99, AP("eggsteamer")),
                // (2026-11-29: small enough to be put away in a kitchen cabinet - its compartments are 25 cm high)
                A("handmixer", 200, S, AppLook.Gun, new Vector3(0.082f, 0.135f, 0.189f), white, Kit, Z(inside, shelf, top), All, 0.9f, 1, 99, AP("handmixer")),
                A("kitchenscale", 5, S, AppLook.Flat, new Vector3(0.2f, 0.03f, 0.172f), steel, Kit, Z(inside, shelf, top), All, 0.8f, 1, 99, FN("kitchenscale")),
                A("pencilsharpener", 20, S, AppLook.Box, new Vector3(0.1f, 0.118f, 0.141f), cream, Off, Z(top), J | K, 0.9f, 1, 99, AP("pencilsharpener")),
                A("desklamp", 40, S, AppLook.Lamp, new Vector3(0.18f, 0.36f, 0.26f), green, Off | Bed, Z(top), All, 0.8f, 1, 99, PH("industrial_pipe_lamp")),
                A("solderingiron", 40, S, AppLook.Bar, new Vector3(0.114f, 0.13f, 0.14f), orange, Wor, Z(top, inside), C | K, 1f, 1, 99, PP("solderingiron")),
                A("cordlessdrill", 500, S, AppLook.Gun, new Vector3(0.198f, 0.2f, 0.056f), yellow, Uti | Wor | Sto, Z(shelf, inside, top), U, 1f, 1, 2, PG("drill")),
                A("lantern", 10, S, AppLook.Round, new Vector3(0.115f, 0.23f, 0.095f), green, Sto | Uti, Z(shelf), All, 0.8f, 1, 99, PG("lantern")),
                A("camcorder", 10, S, AppLook.Box, new Vector3(0.059f, 0.12f, 0.11f), black, Liv, Z(shelf, inside), J, 0.9f, 1, 99, PG("camcorder")),
                A("iron", 1200, S, AppLook.Box, new Vector3(0.16f, 0.12f, 0.222f), blue, Uti | Bed, Z(shelf, inside), All, 0.6f, 1, 2, FN("iron")),
                A("handwarmer", 10, S, AppLook.Flat, new Vector3(0.07f, 0.021f, 0.1f), orange, Bed | Shop, Z(inside, top), J | K, 0.8f, 1, 99, FN("handwarmer")),
                A("walkietalkie", 5, S, AppLook.Box, new Vector3(0.056f, 0.2f, 0.045f), black, Off | Sto | Wor, Z(shelf, top), All, 0.7f, 1, 99, PP("walkietalkie")),
                A("barcodescanner", 5, S, AppLook.Gun, new Vector3(0.13f, 0.14f, 0.248f), black, Shop, Z(top), All, 0.9f, 1, 99, PG("barcode")),

                // ---- medium (28 new; the original seven are in BuildItems): counters, desks, tables ----
                A("coffeemaker", 900, M, AppLook.Box, new Vector3(0.343f, 0.33f, 0.27f), black, Kit | Off | Din, Z(top), U, 1f, 1, 99, PG("espresso")),
                A("blender", 600, M, AppLook.Round, new Vector3(0.187f, 0.4f, 0.128f), white, Kit | Din, Z(top), All, 0.8f, 1, 99, PP("blender")),
                A("wafflemaker", 1000, M, AppLook.Plate, new Vector3(0.28f, 0.115f, 0.355f), steel, Kit | Din, Z(top), U, 0.9f, 1, 99, AP("wafflemaker")),
                A("hotplate", 1800, M, AppLook.Plate, new Vector3(0.243f, 0.044f, 0.36f), white, Kit | Din, Z(top), C, 1f, 1, 2, PP("hotplate")),
                A("steamer", 1000, M, AppLook.Round, new Vector3(0.34f, 0.318f, 0.319f), steel, Kit, Z(top), C, 1f, 1, 99, AP("steamer")),
                A("soymilkmaker", 800, M, AppLook.Round, new Vector3(0.16f, 0.312f, 0.225f), white, Kit, Z(top), C, 0.9f, 1, 99, AP("soymilkmaker")),
                A("hotpot", 1300, M, AppLook.Round, new Vector3(0.373f, 0.132f, 0.332f), steel, Din, Z(top), C, 1.1f, 1, 3, AP("hotpot")),
                A("grillplate", 1200, M, AppLook.Plate, new Vector3(0.444f, 0.062f, 0.343f), black, Din | Kit, Z(top), K, 1.1f, 1, 3, AP("grillplate")),
                A("takoyakimaker", 650, M, AppLook.Plate, new Vector3(0.404f, 0.09f, 0.26f), red, Kit | Shop, Z(top), J, 1f, 1, 99, AP("takoyakimaker")),
                A("thermopot", 700, M, AppLook.Round, new Vector3(0.24f, 0.28f, 0.215f), cream, Kit | Off, Z(top), J | K, 1f, 1, 99, FN("thermopot")),
                A("odenwarmer", 1000, M, AppLook.Plate, new Vector3(0.5f, 0.198f, 0.375f), steel, Shop, Z(top), J | K, 1.2f, 1, 2, AP("odenwarmer")),
                A("desktoppc", 300, M, AppLook.Tower, new Vector3(0.42f, 0.104f, 0.325f), beige, Off, Z(top), All, 1f, 1, 99, PP("desktoppc")),
                A("crtmonitor", 80, M, AppLook.Screen, new Vector3(0.4f, 0.38f, 0.4f), beige, Off, Z(top), All, 1f, 1, 99, PH("television_02")),
                A("printer", 500, M, AppLook.Box, new Vector3(0.305f, 0.32f, 0.382f), grey, Off, Z(top), All, 0.8f, 1, 99, PG("printer")),
                A("faxmachine", 50, M, AppLook.Box, new Vector3(0.325f, 0.2f, 0.295f), cream, Off, Z(top), K | J, 0.9f, 1, 99, AP("faxmachine")),
                A("vcr", 30, M, AppLook.Slots, new Vector3(0.43f, 0.099f, 0.31f), black, Liv, Z(top, shelf, inside), All, 0.9f, 1, 99, AP("vcr")),
                A("gameconsole", 20, M, AppLook.Slots, new Vector3(0.25f, 0.105f, 0.278f), grey, Liv, Z(shelf, top, inside), J, 1f, 1, 99, AP("gameconsole")),
                A("boombox", 40, M, AppLook.Screen, new Vector3(0.5f, 0.3f, 0.16f), steel, Liv | Bed | Uti, Z(top, shelf), U, 1f, 1, 99, PH("boombox")),
                A("cashregister", 50, M, AppLook.Screen, new Vector3(0.367f, 0.38f, 0.381f), cream, Shop | Din, Z(top), All, 1.2f, 1, 2, PG("cash_register")),
                A("sewingmachine", 100, M, AppLook.Box, new Vector3(0.42f, 0.341f, 0.103f), white, Bed | Wor, Z(top), C | K, 1f, 1, 99, PP("sewingmachine")),
                A("oscilloscope", 100, M, AppLook.Screen, new Vector3(0.34f, 0.195f, 0.138f), grey, Wor, Z(top, shelf), C | K, 1.1f, 1, 99, PG("oscilloscope")),
                A("humidifier", 30, M, AppLook.Round, new Vector3(0.21f, 0.3f, 0.223f), mint, Bed | Liv, Z(top, floor), K, 0.9f, 1, 99, FN("humidifier")),
                A("dehumidifier", 300, M, AppLook.Tower, new Vector3(0.36f, 0.511f, 0.26f), white, Uti | Sto, Z(floor), J, 0.9f, 1, 99, FN("dehumidifier")),
                A("airpurifier", 50, M, AppLook.Tower, new Vector3(0.34f, 0.443f, 0.215f), white, Liv | Off, Z(floor), K, 0.9f, 1, 99, FN("airpurifier")),
                A("heater", 1500, M, AppLook.Tower, new Vector3(0.28f, 0.45f, 0.149f), cream, Liv | Bed | Off, Z(floor), All, 0.7f, 1, 2, PP("heater")),
                A("vacuum", 1200, M, AppLook.Pod, new Vector3(0.5f, 0.271f, 0.253f), red, Sto | Uti | Liv, Z(floor, inside), All, 0.7f, 1, 2, PG("vacuum")),
                A("karaoke", 300, M, AppLook.Slots, new Vector3(0.43f, 0.191f, 0.36f), black, Liv, Z(top, inside), K, 1f, 1, 2, AP("karaoke")),
                A("electricmat", 200, M, AppLook.Box, new Vector3(0.449f, 0.148f, 0.342f), red, Bed, Z(inside, shelf), K, 1f, 1, 99, AP("electricmat")),

                // ---- large (20): stand on the floor like furniture ----
                // (the fridge: its doors are separate nodes, so it opens - OpenableRig)
                A("fridge2door", 300, L, AppLook.Door, new Vector3(0.72f, 1.76f, 0.705f), white, Kit, Z(floor), All, 1f, 1, 1, AP("fridge2door")),
                A("kimchifridge", 200, L, AppLook.Door, new Vector3(0.9f, 0.9f, 0.67f), beige, Kit | Uti, Z(floor), K, 1.2f, 1, 1, AP("kimchifridge") + "_open"),
                A("washer", 2000, L, AppLook.Drum, new Vector3(0.643f, 0.85f, 0.66f), white, Uti | Bath, Z(floor), All, 1f, 1, 2, PP("washer")),
                A("dryer", 3000, L, AppLook.Drum, new Vector3(0.687f, 0.85f, 0.659f), white, Uti, Z(floor), U, 1f, 2, 1, PP("dryer")),
                A("dishwasher", 1800, L, AppLook.Door, new Vector3(0.587f, 0.88f, 0.587f), steel, Kit, Z(floor), U, 1f, 1, 1, PG("dishwasher") + "_open"),
                A("ovenrange", 3000, L, AppLook.Screen, new Vector3(0.544f, 0.93f, 0.702f), white, Kit, Z(floor), U, 1f, 2, 1, PG("stove") + "_open"),
                A("deepfryer", 3000, L, AppLook.Plate, new Vector3(0.4f, 0.96f, 0.615f), steel, Din, Z(floor), U | K, 1f, 2, 1, AP("deepfryer")),
                A("bigtv", 250, L, AppLook.Screen, new Vector3(0.9f, 0.69f, 0.715f), brown, Liv, Z(floor), U, 1f, 1, 1, PH("Television_01")),
                A("standaircon", 2000, L, AppLook.Tower, new Vector3(0.4f, 1.74f, 0.341f), white, Liv | Off, Z(floor), K, 1f, 1, 1, AP("standaircon")),
                A("windowaircon", 1200, L, AppLook.Slots, new Vector3(0.608f, 0.4f, 0.574f), beige, Bed | Off, Z(floor), U | K, 1f, 1, 1, AP("windowaircon")),
                A("vendingmachine", 400, L, AppLook.Glass, new Vector3(1.0f, 1.8f, 0.74f), red, Hall | Shop, Z(floor), J | K, 1.3f, 1, 2, FN("vendingmachine")),
                A("showcasefridge", 500, L, AppLook.Glass, new Vector3(0.754f, 1.8f, 0.735f), white, Shop, Z(floor), K | J, 1.2f, 1, 2, PG("drinks_fridge") + "_open"),
                A("icecreamfreezer", 300, L, AppLook.Chest, new Vector3(1.25f, 1.255f, 0.758f), white, Shop | Sto, Z(floor), K, 1.2f, 1, 1, PG("gelato")),
                A("arcade", 200, L, AppLook.Arcade, new Vector3(0.667f, 1.7f, 0.837f), blue, Shop | Hall, Z(floor), J | K, 1.2f, 1, 2, PG("arcade")),
                A("jukebox", 300, L, AppLook.Arcade, new Vector3(0.85f, 1.4f, 0.717f), red, Din, Z(floor), U, 1.2f, 1, 1, PG("jukebox")),
                A("waterdispenser", 500, L, AppLook.Tower, new Vector3(0.421f, 1.45f, 0.371f), white, Off | Hall, Z(floor), K, 1.1f, 1, 1, PG("water_cooler")),
                A("massagechair", 150, L, AppLook.Chair, new Vector3(0.8f, 1.163f, 1.136f), brown, Liv, Z(floor), K | J, 1f, 1, 1, AP("massagechair")),
                A("mahjongtable", 300, L, AppLook.Table, new Vector3(0.95f, 0.786f, 0.95f), green, Liv, Z(floor), C, 1.2f, 1, 1, AP("mahjongtable")),
                A("kotatsu", 600, L, AppLook.Table, new Vector3(0.9f, 0.518f, 0.9f), orange, Liv, Z(floor), J, 1.2f, 1, 1, PP("kotatsu")),
                A("aircompressor", 1500, L, AppLook.Pod, new Vector3(1.1f, 0.777f, 0.389f), red, Uti | Wor, Z(floor), U, 1f, 1, 1, PG("compressor")),
            };
        }

        // ---------------- building one ----------------

        // Poly Pizza (ThirdParty/PolyPizza, CC BY 3.0 and CC0) and our own (Art/Props/Appliances, make_appliances.py)
        private static string PP(string name) => $"PolyPizza/pp_{name}/pp_{name}";
        private static string AP(string name) => $"{ShipPropDir}/Appliances/ap_{name}/ap_{name}";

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

            // a CC0 model over the box where there is one; the primitives stay as the fallback look
            if (!string.IsNullOrEmpty(d.Model))
            {
                if (Dress(t, d.Model, Vector3.zero, b, d.ModelYaw, true) != null) HideRenderers(t, parts.ToArray());
            }
            foreach (var rend in root.GetComponentsInChildren<Renderer>())
                if (d.Size == AppSize.Small) rend.shadowCastingMode = ShadowCastingMode.Off;   // tiny shadows only flicker

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, h / 2f, 0f);
            collider.size = b;
            root.transform.localScale = Vector3.one * AppScale(d.Size);
            var appliance = FinishAppliance(root, "appliance." + d.Id, d.Watts);
            if (d.Size == AppSize.Large && root.TryGetComponent<Rigidbody>(out var rb)) rb.mass = 60f;
            // a model (or primitive) with separate door / drawer nodes opens the R.E.P.O. way: the doors on a
            // "Doors" child (the root's Interactable is the Appliance), the root box cut back behind them
            if (OpenableRig.CanRig(root))
            {
                var doors = new GameObject("Doors");
                doors.transform.SetParent(root.transform, false);
                OpenableRig.Rig(root, OpenableRig.LidsOnly(root) ? "openable.lid" : d.Id.Contains("fridge") ? "openable.fridge" : "openable.door", null, doors);
            }
            return appliance.gameObject;
        }
    }
}
