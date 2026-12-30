using System.Collections.Generic;
using CoOpHorror.Map;

namespace CoOpHorror.Editor
{
    // The fourth asset pass: models from patch.gg's free library (ThirdParty/PatchGG). Some are CC0, most are CC BY
    // 4.0: their credit lines are in StreamingAssets/ThirdPartyCredits.txt, which ships with every build. Keep it so.
    //   every country - a clinic nobody came back to and a tyre workshop, Japan - sake casks, a war drum, stone
    //   lanterns, China - guardian lions, Korea - a water pump and a market scale, USA - leather sofas, a piano, a pool
    //   table, suits of armour and a coffin.
    public static partial class ElecMolePrototypeSetup
    {
        private static string PG(string name) => $"PatchGG/pg_{name}/pg_{name}";

        // One to a room, like SinglePieces (ElecMoleWorldProps.cs).
        private static readonly string[] SinglePatchPieces =
        {
            "pg_engine_stand", "pg_tire_changer", "pg_tool_chest", "pg_xray", "pg_surgical_lamp", "pg_clinic_sink", "pg_operating_table",
            "pg_platform_scale", "pg_hand_cart", "pg_war_drum", "pg_hand_pump", "pg_coffin", "pg_piano", "pg_pool_table", "pg_phone_booth",
            "pg_luggage_cart", "pg_gargoyle", "pg_desk_typewriter", "pg_desk_globe", "pg_diver", "pg_birdcage", "pg_mop", "pg_treasure", "pg_grey_chest",
            "pg_mine_cart", "pg_flammable", "pg_lab_table", "pg_ottoman",
        };

        private static PieceDef[] PatchPieceDefs()
        {
            var W = FurniturePlacement.Wall;
            var Ce = FurniturePlacement.Center;
            var Co = FurniturePlacement.Corner;
            const MapArea Liv = MapArea.Living, Bed = MapArea.Bedroom, Kit = MapArea.Kitchen, Din = MapArea.Dining, Bath = MapArea.Bath,
                Off = MapArea.Office, Shop = MapArea.Shop, Sto = MapArea.Storage, Uti = MapArea.Utility, Wor = MapArea.Workshop, Hall = MapArea.Hall;
            PieceDef Max(PieceDef d, int max) { d.Max = max; return d; }
            PieceDef Solid(PieceDef d, int max = 1) { d.Zones = false; d.Max = max; return d; } // nothing is found on it
            UnityEngine.Vector3 At(float x, float y, float z) => new(x, y, z);
            return new[]
            {
                // ---- every country: the clinic ----
                Solid(P("pg_hospital_bed", Bed | Off, All, W, new Part(PG("hospital_bed")))),
                Solid(P("pg_exam_couch", Off | Bed, All, W, new Part(PG("exam_couch")))),
                Solid(P("pg_operating_table", Off | Wor, All, Ce, new Part(PG("operating_table")))),
                Max(P("pg_trolley", Off | Bed | Bath, All, W, new Part(PG("instrument_trolley"))), 1),
                Max(P("pg_medical_cart", Off | Bed | Hall, All, W, new Part(PG("medical_cart"))), 1),
                Solid(P("pg_stretcher", Hall | Off | Bed, All, W, new Part(PG("stretcher_cart")))),
                Solid(P("pg_curtain", Bed | Off | Bath, All, W, new Part(PG("privacy_curtain"), scale: 0.85f))),
                Solid(P("pg_surgical_lamp", Off | Bed, All, Co, new Part(PG("surgical_lamp")))),
                Solid(P("pg_clinic_sink", Off | Bath, All, W, new Part(PG("clinic_sink"), yaw: 90f))),
                Solid(P("pg_xray", Off, All, W, new Part(PG("xray_stand")))),
                Max(P("pg_steel_table", Off | Kit | Wor | Sto, All, W, new Part(PG("steel_table"))), 1),
                Max(P("pg_lab_table", Off, All, W, new Part(PG("steel_table")), new Part(PG("chemistry_set"), At(-0.25f, OnTop, -0.1f), zones: false), new Part(PG("microscope_old"), At(0.6f, OnTop, 0f), 20f, zones: false)), 1),
                // ---- every country: the tyre workshop and the stores ----
                Solid(P("pg_tire_changer", Wor, All, W, new Part(PG("tire_changer"), scale: 0.85f))),
                Solid(P("pg_engine_stand", Wor | Uti, All, W, new Part(PG("engine_stand")))),
                Solid(P("pg_tool_chest", Wor | Uti, All, W, new Part(PG("tool_chest")))),
                Max(P("pg_tool_cart", Wor | Uti | Sto, All, W, new Part(PG("tool_cart"), yaw: 90f)), 1),
                Max(P("pg_tool_cart_red", Wor | Uti | Sto, All, W, new Part(PG("tool_cart_red"))), 1),
                Solid(P("pg_tire_rack", Wor | Sto, All, W, new Part(PG("tire_rack")),
                    new Part(PG("car_tire"), At(-0.4f, 0.22f, 0f), 90f, zones: false), new Part(PG("car_tire"), At(-0.1f, 0.22f, 0f), 90f, zones: false), new Part(PG("car_tire"), At(0.25f, 0.22f, 0f), 90f, zones: false))),
                Solid(P("pg_flammable", Wor | Uti | Sto, All, Co, new Part(PG("flammable_cabinet") + Open))),
                Solid(P("pg_locker_bench", Wor | Hall | Uti | Sto, All, W, new Part(PG("locker_bench")))),
                Solid(P("pg_gas_canisters", Wor | Uti | Sto, All, Co, new Part(PG("gas_canister")), new Part(PG("gas_canister"), At(0.46f, 0f, 0.06f), 140f, scale: 0.9f))),
                Solid(P("pg_pallet_crate", Sto | Shop, All, W, new Part(PG("pallet_crate"), yaw: 90f)), 2),
                Solid(P("pg_pallet_boxes", Sto | Shop, All, W, new Part(PG("pallet_boxes"), scale: 1.2f)), 2),
                Solid(P("pg_totes", Sto | Wor | Shop, All, Co, new Part(PG("tote_box")), new Part(PG("tote_box"), At(0.02f, OnTop, 0.02f), 5f))),
                Solid(P("pg_mop", Hall | Uti | Bath | Kit | Shop, All, Co, new Part(PG("mop_bucket")))),
                Solid(P("pg_trash", Kit | Hall | Uti | Wor | Shop, All, Co, new Part(PG("trash_can_lid")))),
                Solid(P("pg_mine_cart", Sto | Uti, K | C | U, W, new Part(PG("mine_cart"), yaw: 90f))),
                Solid(P("pg_stepladder", Sto | Uti | Wor, All, Co, new Part(PG("wooden_ladder"), scale: 1.2f))),
                Max(P("pg_work_table", Wor | Off | Din, All, W, new Part(PG("industrial_table"))), 1),
                Max(P("pg_stools", Wor | Din | Shop, All, Co, new Part(PG("wood_stool")), new Part(PG("wood_stool"), At(0.6f, 0f, 0.05f), 30f)), 1),

                // ---- Korea ----
                Solid(P("pg_hand_pump", Uti | Kit, K | C, Co, new Part(PG("hand_pump")))),
                Solid(P("pg_platform_scale", Shop | Sto, K | C | J, Co, new Part(PG("platform_scale"), scale: 0.9f))),

                // ---- Korea, 2026-12-29 (우성: find more free models): only the drawn Korean map asks for these by name ----
                Max(P("pg_curtain_hanger", Bed, K, W, new Part(PG("curtain_hanger"))), 1),
                Max(P("pg_clothes_rack", Bed | Uti, K, W, new Part(PG("clothes_rack"))), 1),
                Max(P("pg_shoe_cabinet", Hall | Liv, K, W, new Part(PG("shoe_cabinet_tall"))), 1),
                Max(P("pg_folding_chairs", Off | Liv, K, W, new Part(PG("folding_chair"), At(-0.28f, 0f, 0f)), new Part(PG("folding_chair"), At(0.28f, 0f, 0.03f), 8f)), 1),
                Solid(P("pg_mesh_chair", Off, K, Co, new Part(PG("mesh_chair")))),
                Solid(P("pg_bar_stool", Liv | Din, K, Co, new Part(PG("stool_green")))),
                Solid(P("pg_leather_bench", Hall | Shop, K, W, new Part(PG("leather_bench")))),
                Solid(P("pg_folding_cot", Bed, K, W, new Part(PG("folding_cot")))),
                Max(P("pg_leather_sofa", Liv, K, W, new Part(PG("leather_sofa"), scale: 0.85f)), 1),
                Max(P("pg_walnut_bookcase", Bed | Liv | Off, K, W, new Part(PG("walnut_bookcase"))), 1),
                Max(P("pg_pipe_shelf", Bed | Liv | Off, K, W, new Part(PG("pipe_shelf"))), 1),
                Max(P("pg_steel_shelf", Sto | Uti | Wor, K, W, new Part(PG("steel_shelf_b"))), 3),
                Max(P("pg_blue_rack", Sto | Wor, K, W, new Part(PG("blue_rack"))), 3),
                Solid(P("pg_file_cabinet", Off, K, W, new Part(PG("file_cabinet")))),
                Solid(P("pg_red_cabinet", Wor | Sto, K, W, new Part(PG("red_cabinet")))),
                Solid(P("pg_wheelie_bin", Hall | Sto, K, Co, new Part(PG("wheelie_bin")))),
                Solid(P("pg_tilt_truck", Sto, K, W, new Part(PG("tilt_truck")))),
                Solid(P("pg_wall_basin", Bath | Uti, K, W, new Part(PG("wall_basin"), At(0f, 0.42f, 0f)))),
                Solid(P("pg_pallet_jack", Sto, K, W, new Part(PG("pallet_jack")))),
                Solid(P("pg_baggage_cart", Sto | Hall, K, W, new Part(PG("baggage_cart")))),
                Max(P("pg_tool_cabinet", Wor, K, W, new Part(PG("tool_cabinet"))), 1),
                Solid(P("pg_step_ladder", Sto | Uti, K, Co, new Part(PG("step_ladder")))),
                Solid(P("pg_planter", Hall | Liv, K, W, new Part(PG("planter_box")), new Part(PG("plant_aloe"), At(-0.25f, OnTop, 0f), zones: false, scale: 1.3f), new Part(PG("clay_pot"), At(0.22f, OnTop, 0f), zones: false))),
                Solid(P("pg_plant_ivy", Hall | Liv | Bed, K, Co, new Part(PG("plant_ivy")))),
                Solid(P("pg_drums_blue", Uti | Sto, K, Co, new Part(PG("drum_blue")))),
                Solid(P("pg_totes_blue", Sto | Shop, K, Co, new Part(PG("tote_blue")))),
                Solid(P("pg_bin_full", Kit | Off | Hall, K, Co, new Part(PG("trash_a")))),
                Max(P("pg_snack_table", Din, K, Ce, new Part(PH("round_wooden_table_02")), new Part(PG("kettle_cream"), At(0.12f, OnTop, 0.05f), 30f, zones: false, scale: 1.2f),
                    new Part(PG("metal_stool"), At(0f, 0f, 0.7f), zones: false), new Part(PG("metal_stool"), At(0f, 0f, -0.7f), zones: false)), 3),

                // ---- Japan ----
                Solid(P("pg_sake", Shop | Din | Sto | Kit, J, W,
                    new Part(PG("sake_barrel"), At(-0.54f, 0f, 0f), scale: 1.05f), new Part(PG("sake_barrel"), scale: 1.05f), new Part(PG("sake_barrel"), At(0.54f, 0f, 0f), scale: 1.05f),
                    new Part(PG("sake_barrel"), At(-0.27f, OnTop, 0f), scale: 1.05f), new Part(PG("sake_barrel"), At(0.27f, 0.494f, 0f), scale: 1.05f))),
                Solid(P("pg_war_drum", Hall | Liv | Shop, J | C, W, new Part(PG("war_drum")))),
                Solid(P("pg_stone_lantern", Hall | Uti, J, Co, new Part(PG("stone_lantern")))),
                Solid(P("pg_andon", Liv | Bed | Hall, J, Co, new Part(PG("andon"), scale: 0.85f))),
                Solid(P("pg_hand_cart", Sto | Shop | Uti, J | C | K, W, new Part(PG("hand_cart_jp"), yaw: 90f, scale: 0.75f))),
                Solid(P("pg_teoke", Bath | Kit, J, Co, new Part(PG("teoke")), new Part(PG("teoke"), At(0.45f, 0f, 0.08f), 50f))),

                // ---- China ----
                Solid(P("pg_guardian_lion", Hall | Shop | Liv, C, W, new Part(PG("guardian_lion"), At(-0.75f, 0f, 0f)), new Part(PG("guardian_lion"), At(0.75f, 0f, 0f)))),
                Solid(P("pg_foo_dog", Liv | Hall | Din | Shop, C, Co, new Part(PG("foo_dog")))),

                // ---- USA ----
                Solid(P("pg_chesterfield", Liv | Off, U, W, new Part(PG("chesterfield")))),
                Solid(P("pg_recliner", Liv | Bed | Off, U | K, Co, new Part(PG("leather_recliner")))),
                Solid(P("pg_sling", Off | Liv | Hall, U | K | J, W, new Part(PG("leather_sling")))),
                Solid(P("pg_ottoman", Liv, U, Ce, new Part(PG("tufted_ottoman")))),
                Solid(P("pg_metal_bed", Bed, U | K, W, new Part(PG("metal_bed"), scale: 0.95f))),
                Max(P("pg_sideboard", Liv | Din | Hall, U | J | K, W, new Part(PG("rattan_sideboard") + Open)), 1),
                Max(P("pg_storage_bench", Hall | Bed, U | K, W, new Part(PG("storage_bench") + Open)), 1),
                Max(P("pg_ladder_shelf", Liv | Off | Bed, U | K | J, W, new Part(PG("ladder_shelf"))), 1),
                Max(P("pg_desk_typewriter", Off | Liv | Bed, U, W, new Part(PG("trestle_desk")), new Part(PG("typewriter"), At(-0.2f, OnTop, 0f), zones: false), new Part(PG("oil_lamp_old"), At(0.5f, OnTop, -0.08f), zones: false, scale: 0.7f)), 1),
                Max(P("pg_desk_globe", Off | Liv, U | C, W, new Part(PG("trestle_desk")), new Part(PG("globe"), At(0.42f, OnTop, 0f), zones: false), new Part(PG("horse_head"), At(-0.48f, OnTop, -0.02f), 20f, zones: false)), 1),
                Max(P("pg_diver", Off | Liv | Hall, U, W, new Part(PG("storage_bench")), new Part(PG("diving_helmet"), At(-0.25f, OnTop, 0f), 10f, zones: false), new Part(PG("wood_owl"), At(0.35f, OnTop, 0f), -15f, zones: false)), 1),
                Max(P("pg_birdcage", Liv | Hall | Bed, U | C, Co, new Part(PH("side_table_tall_01")), new Part(PG("birdcage"), At(0f, OnTop, 0f), zones: false)), 1),
                Solid(P("pg_piano", Liv | Din | Hall, U, W, new Part(PG("saloon_piano")))),
                Solid(P("pg_pool_table", Liv | Din, U, Ce, new Part(PG("pool_table")))),
                Solid(P("pg_knight", Hall | Liv, U, Co, new Part(PG("knight"), scale: 0.9f)), 2),
                Solid(P("pg_gargoyle", Hall | Liv | Uti, U, Co, new Part(PG("gargoyle")))),
                Solid(P("pg_coffin", Sto | Hall | Uti, U, W, new Part(PG("coffin") + Open))),
                // (drawn bigger than the model, 1.35x: a crouching player fits inside under the lid)
                Solid(P("pg_trunk", Bed | Sto | Hall, U | C | K, W, new Part(PG("travel_trunk") + Open, scale: 1.35f))),
                Solid(P("pg_treasure", Sto | Bed | Liv, U | C, W, new Part(PG("treasure_chest") + Open))),
                Solid(P("pg_grey_chest", Sto | Bed, U | J, W, new Part(PG("grey_chest") + Open))),
                Solid(P("pg_phone_booth", Hall | Shop, U, Co, new Part(PG("phone_booth") + Open))),
                Solid(P("pg_luggage_cart", Hall, U, W, new Part(PG("luggage_cart")))),
            };
        }

        // Same rules as AddWorldRooms: versions split the weight of the room they are a version of.
        private static void AddPatchRooms(ThemeDef theme, List<RoomRecipe> rooms, System.Action<MapArea, string[]> more, System.Action<MapArea, float, string[], string[], int, string[]> version)
        {
            string[] S(params string[] ids) => ids;
            void More(MapArea a, params string[] ids) => more(a, ids);

            More(MapArea.Storage, "pg_pallet_crate", "pg_pallet_boxes", "pg_totes", "pg_mine_cart", "pg_flammable", "pg_gas_canisters", "pg_tool_cart_red", "pg_stepladder", "pg_hand_cart", "pg_trunk");
            More(MapArea.Utility, "pg_gas_canisters", "pg_flammable", "pg_mop", "pg_trash", "pg_tool_cart", "pg_hand_pump", "pg_locker_bench");
            More(MapArea.Hall, "pg_stretcher", "pg_mop", "pg_locker_bench", "pg_trash", "pg_medical_cart");
            More(MapArea.Shop, "pg_pallet_boxes", "pg_totes", "pg_platform_scale", "pg_stools", "pg_trash");
            More(MapArea.Workshop, "pg_tool_chest", "pg_tool_cart", "pg_tool_cart_red", "pg_engine_stand", "pg_tire_rack", "pg_gas_canisters", "pg_work_table", "pg_stools");
            More(MapArea.Kitchen, "pg_trash", "pg_steel_table", "pg_mop");
            More(MapArea.Bath, "pg_mop");
            // the tyre workshop
            version(MapArea.Workshop, 0.45f, S("pg_tire_changer", "pg_tool_chest"),
                S("pg_tire_rack", "pg_engine_stand", "pg_tool_cart", "pg_tool_cart_red", "pg_flammable", "pg_locker_bench", "pg_work_table", "compressor", "welding_cart", "jerrycans", "pg_gas_canisters", "work_light"), 5,
                S("Workshop:pg_tool_cart,pg_engine_stand", "Storage:pg_tire_rack,pg_flammable"));
            // the clinic: a treatment room and a ward
            version(MapArea.Office, 0.4f, S("pg_operating_table", "pg_surgical_lamp"),
                S("pg_lab_table", "pg_clinic_sink", "pg_trolley", "pg_medical_cart", "pg_stretcher", "pg_xray", "pg_exam_couch", "pg_curtain", "wheelchair", "pg_steel_table", "lockers"), 5,
                S("Office:pg_lab_table,pg_trolley", "Bedroom:pg_exam_couch,pg_curtain"));
            version(MapArea.Bedroom, 0.2f, S("pg_hospital_bed", "pg_trolley"),
                S("pg_curtain", "pg_medical_cart", "pg_stretcher", "wheelchair", "pg_exam_couch", "pg_locker_bench", "bed_iron"), 3,
                S("Bedroom:pg_hospital_bed,pg_curtain", "Office:pg_medical_cart,wheelchair"));

            switch (theme.Country)
            {
                case MapCountry.Korea:
                    More(MapArea.Living, "pg_recliner", "pg_sideboard", "pg_ladder_shelf");
                    More(MapArea.Bedroom, "pg_metal_bed", "pg_trunk", "pg_ladder_shelf");
                    More(MapArea.Dining, "pg_stools", "pg_sideboard");
                    break;
                case MapCountry.Japan:
                    More(MapArea.Living, "pg_andon", "pg_war_drum", "pg_sideboard");
                    More(MapArea.Bedroom, "pg_andon", "pg_grey_chest");
                    More(MapArea.Kitchen, "pg_sake", "pg_teoke");
                    More(MapArea.Dining, "pg_sake", "pg_stools");
                    More(MapArea.Shop, "pg_sake", "pg_war_drum");
                    More(MapArea.Storage, "pg_sake");
                    More(MapArea.Bath, "pg_teoke");
                    More(MapArea.Hall, "pg_stone_lantern", "pg_andon", "pg_war_drum");
                    break;
                case MapCountry.China:
                    More(MapArea.Living, "pg_foo_dog", "pg_guardian_lion", "pg_birdcage", "pg_desk_globe");
                    More(MapArea.Dining, "pg_foo_dog");
                    More(MapArea.Hall, "pg_guardian_lion", "pg_foo_dog", "pg_war_drum", "pg_birdcage");
                    More(MapArea.Shop, "pg_guardian_lion", "pg_foo_dog");
                    More(MapArea.Bedroom, "pg_trunk", "pg_birdcage");
                    break;
                case MapCountry.Usa:
                    // the smoking room and the games room
                    version(MapArea.Living, 0.4f, S("pg_chesterfield", "pg_ottoman"),
                        S("pg_recliner", "pg_piano", "pg_knight", "pg_birdcage", "pg_desk_globe", "pg_diver", "grandfather_clock", "pg_sideboard", "bull_console", "pg_gargoyle", "pg_ladder_shelf"), 6,
                        S("Living:pg_recliner,pg_desk_globe", "Dining:pg_pool_table,pg_piano"));
                    version(MapArea.Dining, 0.35f, S("pg_pool_table"), S("pg_piano", "pg_stools", "pg_sideboard", "wine_barrels", "pg_recliner", "grandfather_clock"), 4,
                        S("Dining:pg_piano,pg_stools", "Living:pg_chesterfield,pg_sideboard"));
                    More(MapArea.Living, "pg_piano", "pg_recliner", "pg_sideboard", "pg_birdcage");
                    More(MapArea.Bedroom, "pg_metal_bed", "pg_trunk", "pg_storage_bench", "pg_desk_typewriter", "pg_treasure");
                    More(MapArea.Office, "pg_desk_typewriter", "pg_desk_globe", "pg_sling", "pg_diver", "pg_ladder_shelf");
                    More(MapArea.Storage, "pg_coffin", "pg_treasure", "pg_grey_chest");
                    More(MapArea.Utility, "pg_coffin", "pg_gargoyle");
                    More(MapArea.Hall, "pg_knight", "pg_gargoyle", "pg_luggage_cart", "pg_phone_booth", "pg_coffin", "pg_piano", "pg_storage_bench", "pg_diver");
                    break;
            }
        }
    }
}
