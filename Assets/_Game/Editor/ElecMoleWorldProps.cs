using System;
using System.Collections.Generic;
using CoOpHorror.Map;

namespace CoOpHorror.Editor
{
    // The third asset pass: CC0 packs from itch.io (ThirdParty/ItchCC0) and more of Poly Haven, picked for the worn,
    // dark look of Lethal Company and R.E.P.O. and shared out by country:
    //   Korea - an old flat and its boiler room (onggi jars, LPG bottles, a payphone), Japan - a Showa house (swords,
    //   wooden tubs, vending machines), China - lacquer and porcelain, USA - an old mansion (Gothic furniture,
    //   grandfather clock, marble bust), and for everybody a warehouse full of drums, pallets and steel lockers.
    // Furniture goes through the same table as the rest of the kit (PieceDef). What is only there to be looked at
    // is in ElecMoleDecorKit.cs.
    public static partial class ElecMolePrototypeSetup
    {
        private static string IT(string name) => $"ItchCC0/{name}/{name}";

        // A part at this height stands on top of the parts before it, whatever height they come out at.
        private const float OnTop = 10f;

        // One to a room, however big the room is.
        private static readonly string[] SinglePieces =
        {
            "cash_machine", "payphone_stand", "vending", "forklift", "grandfather_clock", "barber_chair", "safe", "gnome",
            "bust_console", "bull_console", "cn_horse", "cn_lion", "katana_chest", "cat_table", "china_hutch", "wheelchair", "spinning_wheel",
            "cement_mixer", "compressor", "drill_bench",
        };

        private static PieceDef[] WorldPieceDefs()
        {
            var W = FurniturePlacement.Wall;
            var Ce = FurniturePlacement.Center;
            var Co = FurniturePlacement.Corner;
            const MapArea Liv = MapArea.Living, Bed = MapArea.Bedroom, Kit = MapArea.Kitchen, Din = MapArea.Dining, Bath = MapArea.Bath,
                Off = MapArea.Office, Shop = MapArea.Shop, Sto = MapArea.Storage, Uti = MapArea.Utility, Wor = MapArea.Workshop, Hall = MapArea.Hall;
            PieceDef Max(PieceDef d, int max) { d.Max = max; return d; }
            PieceDef Clear(PieceDef d, float clear) { d.Clear = clear; return d; }
            PieceDef Solid(PieceDef d) { d.Zones = false; d.Max = 1; return d; } // nothing is found on it
            UnityEngine.Vector3 At(float x, float y, float z) => new(x, y, z);
            return new[]
            {
                // ---- every country: the warehouse and the machine rooms ----
                // (2026-12-06: they open and a player hides inside, so each is a bit wider and deeper than the model: 0.62 x 0.86 m (the door sits deep in its frame))
                Solid(P("lockers", Sto | Wor | Off | Hall | Uti, All, W, new Part(IT("cc_locker") + Open, At(-0.63f, 0f, 0f), box: LockerBox), new Part(IT("cc_locker") + Open, box: LockerBox), new Part(IT("cc_locker") + Open, At(0.63f, 0f, 0f), box: LockerBox))),
                Solid(P("drum_blue", Sto | Uti | Wor, All, Co, new Part(PH("barrel_03")))),
                Solid(P("drum_red", Sto | Uti | Wor, All, Co, new Part(IT("cc_barrel_red")))),
                Solid(P("drum_water", Sto | Uti | Wor | Kit, K | C | U, Co, new Part(IT("cc_waterbarrel")))),
                Solid(P("barrel_stove", Wor | Uti | Sto, K | C | U, Co, new Part(PH("barrel_stove")))),
                Solid(P("compressor", Wor | Uti, All, W, new Part(PH("old_military_compressor"), yaw: 90f))),
                Solid(P("welding_cart", Wor | Uti, All, W, new Part(PH("portable_welding_cart")))),
                Solid(P("cement_mixer", Sto | Uti | Wor, K | C | U, W, new Part(IT("cc_mixer")))),
                Solid(P("pallet_truck", Sto | Shop | Wor, All, W, new Part(IT("cc_pallettruck")))),
                Solid(P("platform_trolley", Sto | Shop | Uti | Wor, All, W, new Part(IT("cc_trolley")))),
                Solid(P("forklift", Sto | Wor, All, Ce, new Part(IT("psx_forklift")))),
                Solid(P("cable_drum", Sto | Uti | Wor, All, W, new Part(IT("cc_cabledrum")))),
                Max(P("pallet_cement", Sto | Uti | Wor, All, Ce,
                    new Part(IT("cc_pallet")),
                    new Part(PH("cement_bag"), At(-0.36f, 0.15f, 0.33f), 90f, zones: false), new Part(PH("cement_bag"), At(0.36f, 0.15f, 0.33f), 90f, zones: false),
                    new Part(PH("cement_bag"), At(-0.36f, 0.15f, -0.25f), 90f, zones: false), new Part(PH("cement_bag"), At(0.36f, 0.15f, -0.25f), 270f, zones: false),
                    new Part(PH("cement_bag"), At(-0.3f, 0.33f, 0.3f), 94f, zones: false), new Part(PH("cement_bag"), At(0.05f, 0.33f, -0.24f), 268f, zones: false)), 2),
                Solid(P("compost_bags", Sto | Uti, K | U | C, Co, new Part(PH("compost_bag_02")))),
                Max(P("case_black", Sto | Wor, All, W, new Part(IT("cc_scificontainer"))), 2),
                Max(P("crate_military", Sto | Wor | Uti, All, W, new Part(PH("wooden_military_crate"))), 2),
                Max(P("crate_wood", Sto | Shop | Uti, All, W, new Part(PH("wooden_crate_02")), new Part(PH("wooden_crate_01"), At(0.06f, OnTop, 0f), 4f)), 2),
                Solid(P("road_barrier", Uti | Hall | Sto, K | U | C, W, new Part(PH("concrete_road_barrier")))),
                Solid(P("cones", Uti | Hall | Sto | Wor, All, Co, new Part(IT("cc_cone")), new Part(IT("cc_cone"), At(0.5f, 0f, 0.12f), 40f))),
                Solid(P("work_light", Sto | Uti | Wor, All, Co, new Part(IT("cc_worklight_tall")))),
                Solid(P("switch_cabinet", Uti | Hall | Sto | Wor, All, W, new Part(IT("cc_elecbox2") + Open))),
                Solid(P("enclosure", Uti | Wor | Hall | Off, All, W, new Part(IT("cc_enclosure") + Open))),
                Solid(P("ladder_alu", Sto | Uti | Wor, All, W, new Part(PH("ladder_sectioned_01")))),
                Max(P("drill_bench", Wor | Uti, K | J | C, W, new Part(PH("WoodenTable_03")), new Part(PH("drill_press_01"), At(0.35f, OnTop, -0.02f), zones: false)), 1),
                Solid(P("jerrycans", Uti | Wor | Sto, All, Co, new Part(PH("metal_jerrycan_green")), new Part(PH("metal_jerrycan_green"), At(0.05f, 0f, 0.24f), 12f))),
                Solid(P("outdoor_unit", Uti | Wor | Sto | Hall, K | J | C, W, new Part(PH("exterior_aircon_unit")))),
                Solid(P("ash_can", Kit | Uti | Hall | Sto, U | C | K, Co, new Part(PH("metal_trash_can"), height: 0.9f))),
                Solid(P("bin_green", Uti | Hall | Shop | Sto, All, Co, new Part(IT("cc_wheeliebin") + Open))),
                Solid(P("safe", Off | Shop | Bed, All, Co, new Part(IT("psx_safe") + Open))),
                Solid(P("wheelchair", Hall | Bed | Sto | Off, All, Co, new Part(PH("wheelchair_01")))),
                Solid(P("suitcase", Bed | Hall | Sto | Liv, All, W, new Part(PH("vintage_suitcase")))),
                Solid(P("bed_iron", Bed, All, W, new Part(PH("old_bed_frame")))),
                Solid(P("wet_floor", Hall | Bath | Shop | Kit, All, Co, new Part(PH("WetFloorSign_01"), height: 0.65f))),
                Solid(P("street_bench", Hall | Shop, U | K | J, W, new Part(IT("cc_bench")))),
                Solid(P("cash_machine", Shop | Hall | Off, K | J | U, W, new Part(IT("cc_atm")))),

                // ---- Korea ----
                Solid(P("onggi", Kit | Sto | Uti, K, Co, new Part(PH("ceramic_pot"), scale: 1.7f), new Part(PH("ceramic_pot"), At(0.95f, 0f, 0.05f), 60f, scale: 1.25f), new Part(PH("ceramic_pot"), At(0.45f, 0f, 0.62f), 130f))),
                Solid(P("lpg", Kit | Uti | Din, K | C | J, Co, new Part(PH("small_lpg_tank")), new Part(PH("small_lpg_tank"), At(0.46f, 0f, 0f), 70f))),
                Max(P("payphone_stand", Hall | Shop | Din, K, W, new Part(PH("painted_wooden_nightstand")), new Part(PH("korean_public_payphone_01"), At(0f, OnTop, -0.02f), height: 0.74f, zones: false)), 1),
                Solid(P("milk_crates", Shop | Din | Sto | Kit, K | J | U, Co, new Part(PH("plastic_crate_03")), new Part(PH("plastic_crate_03"), At(0f, 0.27f, 0f), 4f), new Part(PH("plastic_crate_03"), At(0.02f, 0.54f, 0.01f), -6f))),

                // ---- Japan ----
                Solid(P("vending", Hall | Shop | Din, J | K, W, new Part(IT("vend_jp")))),
                Max(P("katana_chest", Liv | Bed, J, W, new Part(PH("vintage_wooden_drawer_01") + Open), new Part(PH("katana_display"), At(0f, OnTop, 0f), zones: false)), 1),
                Solid(P("settle", Hall | Liv | Din, J | K | U, W, new Part(PH("painted_wooden_bench")))),
                Solid(P("leather_chair", Liv | Off, J | K | U, W, new Part(PH("modern_arm_chair_01")))),
                Solid(P("bath_tubs", Bath, J, Co, new Part(PH("wooden_bucket_02")), new Part(PH("wooden_bucket_01"), At(0.5f, 0f, 0.1f), 20f, scale: 0.7f))),
                Solid(P("well_bucket", Kit | Sto | Uti, J | C | U, Co, new Part(PH("wooden_bucket_01")))),
                Max(P("cat_table", Liv | Shop | Hall, J | C, Co, new Part(PH("side_table_tall_01")), new Part(PH("concrete_cat_statue"), At(0f, OnTop, 0f), zones: false, scale: 1.3f)), 1),
                Solid(P("tea_baskets", Kit | Liv | Sto | Shop, J | C, Co, new Part(PH("wicker_basket_02"), scale: 1.7f), new Part(PH("wicker_basket_02"), At(0.55f, 0f, 0.1f), 160f, scale: 1.3f))),

                // ---- China ----
                Solid(P("floor_vase", Liv | Din | Hall | Shop, C, Co, new Part(PH("antique_ceramic_vase_01"), scale: 2.3f))),
                Max(P("cn_horse", Liv | Din | Off, C, W, new Part(PH("chinese_commode") + Open), new Part(PH("horse_statue_01"), At(-0.3f, OnTop, 0f), 20f, zones: false, scale: 2f), new Part(PH("antique_ceramic_vase_01"), At(0.35f, OnTop, 0f), zones: false)), 1),
                Max(P("cn_lion", Liv | Hall | Shop | Din, C, W, new Part(PH("chinese_console_table")), new Part(PH("lion_head"), At(0f, OnTop, 0f), zones: false, scale: 1.25f)), 1),
                Solid(P("carved_chair", Liv | Hall | Bed, C | U, W, new Part(PH("gallinera_chair")))),
                Max(P("carved_chest", Liv | Bed | Hall, C | U, W, new Part(PH("gallinera_table"))), 1),
                Solid(P("spinning_wheel", Sto | Liv | Bed, C | U | J, Co, new Part(PH("spinning_wheel_01")))),

                // ---- USA: the old mansion ----
                Solid(P("bed_gothic", Bed, U, W, new Part(PH("GothicBed_01")))),
                Max(P("gothic_cabinet", Bed | Liv | Hall, U, W, new Part(PH("GothicCabinet_01") + Open)), 1),
                Max(P("gothic_commode", Bed | Liv, U, W, new Part(PH("GothicCommode_01") + Open)), 1),
                Clear(Max(P("gothic_table", Liv, U, Ce, new Part(PH("gothic_coffee_table"), scale: 0.85f)), 1), 0.4f),
                Solid(P("antique_sofa", Liv, U, W, new Part(PH("Sofa_01"), scale: 1.15f))),
                Solid(P("painted_sofa", Liv | Hall, U, W, new Part(PH("painted_wooden_sofa"), scale: 0.8f))),
                Max(P("china_hutch", Liv | Din | Kit, U, W, new Part(PH("vintage_cabinet_01") + Open, height: 2.2f)), 1),
                Solid(P("grandfather_clock", Liv | Hall | Bed | Din, U, W, new Part(PH("vintage_grandfather_clock_01")))),
                Max(P("bust_console", Liv | Hall | Off, U, W, new Part(PH("ClassicConsole_01")), new Part(PH("marble_bust_01"), At(0f, OnTop, 0f), zones: false, scale: 1.2f)), 1),
                Max(P("bull_console", Liv | Off | Hall, U, W, new Part(PH("ClassicConsole_01")), new Part(PH("bull_head"), At(0.35f, OnTop, 0f), -15f, zones: false, scale: 1.3f)), 1),
                Solid(P("barber_chair", Shop | Hall, U, Co, new Part(PH("BarberShopChair_01")))),
                Solid(P("gnome", Hall | Liv | Uti | Shop, U, Co, new Part(PH("garden_gnome")))),
                Solid(P("wine_barrels", Sto | Din | Uti, U, W, new Part(PH("wine_barrel_01"), At(-0.4f, 0f, 0f)), new Part(PH("wine_barrel_01"), At(0.4f, 0f, 0.03f), 50f))),
            };
        }

        // New pieces join the rooms they belong in, and some kinds of room get a second version: a mansion next to
        // the suburban house, a stripped ward next to the bedroom, a warehouse next to the storeroom. The share of
        // each kind of room on a map stays what it was (the versions split its weight).
        private static ThemeDef[] AddWorldRooms(ThemeDef[] themes)
        {
            string[] S(params string[] ids) => ids;
            foreach (var theme in themes)
            {
                var rooms = new List<RoomRecipe>(theme.Rooms);
                void More(MapArea a, params string[] ids)
                {
                    var r = rooms.Find(x => x.Area == a);
                    if (r == null) return;
                    var list = new List<string>(r.Optional);
                    list.AddRange(ids);
                    r.Optional = list.ToArray();
                }
                // share: how much of this kind of room's weight the new version takes
                void Version(MapArea a, float share, string[] must, string[] optional, int optionalMax, string[] zones)
                {
                    var r = rooms.Find(x => x.Area == a);
                    if (r == null) return;
                    rooms.Add(new RoomRecipe
                    {
                        Area = a, NameKey = r.NameKey, Weight = r.Weight * share, Must = must, Optional = optional, OptionalMax = optionalMax,
                        ItemsMin = r.ItemsMin, ItemsMax = r.ItemsMax, Big = r.Big, MinLevel = r.MinLevel, Zones = zones,
                    });
                    r.Weight *= 1f - share;
                }

                More(MapArea.Storage, "lockers", "crate_military", "crate_wood", "case_black", "pallet_truck", "platform_trolley", "cable_drum", "suitcase", "wheelchair", "ladder_alu");
                More(MapArea.Workshop, "compressor", "welding_cart", "drill_bench", "lockers", "jerrycans", "barrel_stove", "work_light", "enclosure", "outdoor_unit");
                More(MapArea.Utility, "switch_cabinet", "enclosure", "drum_red", "drum_blue", "jerrycans", "outdoor_unit", "ash_can", "cones", "welding_cart", "compressor");
                More(MapArea.Hall, "lockers", "switch_cabinet", "bin_green", "wet_floor", "cones", "wheelchair", "suitcase", "street_bench", "cash_machine");
                More(MapArea.Office, "lockers", "safe", "enclosure");
                More(MapArea.Shop, "safe", "bin_green", "platform_trolley", "wet_floor", "milk_crates", "cash_machine");
                More(MapArea.Bath, "wet_floor");
                // the warehouse
                Version(MapArea.Storage, 0.5f, S("pallet_cement", "steel_shelf_wide"),
                    S("drum_blue", "drum_red", "drum_water", "cement_mixer", "pallet_truck", "platform_trolley", "cable_drum", "crate_military", "case_black", "lockers", "ladder_alu", "compost_bags", "work_light", "cones", "road_barrier", "switch_cabinet", "barrel_stove"), 4,
                    S("Storage:pallet_cement,pallet_cement", "Utility:forklift,drum_red", "Storage:steel_shelf_wide,crate_wood,cable_drum", "Workshop:drum_blue,drum_water,crate_military"));
                // a ward nobody came back to
                Version(MapArea.Bedroom, 0.22f, S("bed_iron", "nightstand"), S("wheelchair", "suitcase", "lockers", "safe", "bookcase_low", "side_table", "coat_stand"), 3,
                    S("Bedroom:bed_iron,nightstand", "Storage:lockers,wheelchair,suitcase"));

                switch (theme.Country)
                {
                    case MapCountry.Korea:
                        More(MapArea.Kitchen, "onggi", "lpg", "milk_crates", "drum_water");
                        More(MapArea.Dining, "lpg", "payphone_stand", "milk_crates", "vending");
                        More(MapArea.Shop, "payphone_stand", "vending");
                        More(MapArea.Utility, "onggi", "lpg", "drum_water");
                        More(MapArea.Hall, "payphone_stand", "vending", "settle", "outdoor_unit");
                        More(MapArea.Living, "leather_chair", "suitcase", "settle");
                        More(MapArea.Storage, "onggi");
                        break;
                    case MapCountry.Japan:
                        More(MapArea.Living, "katana_chest", "cat_table", "leather_chair", "tea_baskets", "settle", "spinning_wheel");
                        More(MapArea.Bedroom, "katana_chest", "suitcase");
                        More(MapArea.Kitchen, "tea_baskets", "well_bucket", "milk_crates", "lpg");
                        More(MapArea.Dining, "vending", "settle", "lpg");
                        More(MapArea.Shop, "vending", "cat_table", "tea_baskets");
                        More(MapArea.Bath, "bath_tubs");
                        More(MapArea.Hall, "vending", "settle", "cat_table");
                        break;
                    case MapCountry.China:
                        More(MapArea.Living, "floor_vase", "cn_horse", "cn_lion", "carved_chair", "carved_chest", "cat_table", "tea_baskets");
                        More(MapArea.Bedroom, "carved_chest", "carved_chair", "spinning_wheel", "suitcase");
                        More(MapArea.Kitchen, "lpg", "tea_baskets", "well_bucket", "ash_can", "drum_water");
                        More(MapArea.Dining, "floor_vase", "cn_horse", "cn_lion", "lpg");
                        More(MapArea.Shop, "floor_vase", "cn_lion", "cat_table", "tea_baskets");
                        More(MapArea.Hall, "floor_vase", "cn_lion", "carved_chair", "ash_can");
                        More(MapArea.Office, "cn_horse");
                        break;
                    case MapCountry.Usa:
                        // the mansion (after R.E.P.O.'s): dark carved wood, a bust on the console, a clock that stopped
                        Version(MapArea.Living, 0.5f, S("fireplace", "antique_sofa", "gothic_table"),
                            S("grandfather_clock", "gothic_cabinet", "gothic_commode", "bust_console", "bull_console", "carved_chair", "carved_chest", "china_hutch", "painted_sofa", "rocking", "spinning_wheel", "side_table_tall"), 4,
                            S("Dining:dining_set,china_hutch", "Living:painted_sofa,bust_console,grandfather_clock"));
                        Version(MapArea.Bedroom, 0.45f, S("bed_gothic", "classic_nightstand"),
                            S("gothic_cabinet", "gothic_commode", "grandfather_clock", "carved_chest", "carved_chair", "rocking", "suitcase", "spinning_wheel"), 3,
                            S("Bedroom:bed_gothic,classic_nightstand", "Living:gothic_cabinet,carved_chair"));
                        More(MapArea.Living, "leather_chair", "gnome", "grandfather_clock", "china_hutch");
                        More(MapArea.Kitchen, "china_hutch", "ash_can", "well_bucket", "milk_crates");
                        More(MapArea.Dining, "china_hutch", "grandfather_clock", "wine_barrels", "settle");
                        More(MapArea.Shop, "barber_chair", "gnome");
                        More(MapArea.Storage, "wine_barrels", "spinning_wheel");
                        More(MapArea.Utility, "wine_barrels", "gnome", "cement_mixer", "barrel_stove", "road_barrier");
                        More(MapArea.Hall, "bust_console", "bull_console", "grandfather_clock", "barber_chair", "gnome", "carved_chair", "ash_can");
                        More(MapArea.Office, "bust_console", "bull_console", "leather_chair");
                        break;
                }
                AddPatchRooms(theme, rooms, More, Version);
                theme.Rooms = rooms.ToArray();
            }
            return themes;
        }
    }
}
