using UnityEngine;
using static CoOpHorror.Map.DrawnMap;

namespace CoOpHorror.Map
{
    // America's first stage (2026-12-29, Docs/MAP_GENERATION.md "Drawn maps"): a filling station with a motel over it and a bowling
    // alley under it. Everything meets in the repair hall: the diner and the shop open into it from the ship's side, one stair climbs
    // through it to a catwalk, another leaves by its back wall, and a wide ramp drops to the bowling alley. A fire stair at the far
    // end joins the motel to the cellars, so nobody has to come back through the hall; the laundry has a way out (from inside only).
    // How the drawing is read: DrawnMap.
    internal static class UsaMap
    {
        private static readonly Color Neon = new(1f, 0.32f, 0.5f), Aqua = new(0.4f, 0.9f, 1f), Exit = new(0.3f, 1f, 0.55f), Ember = new(1f, 0.42f, 0.2f), Moon = new(0.55f, 0.72f, 1f);

        // The rooms every seed has.
        private static readonly Draft[] Rooms =
        {
            new()
            {
                Key = "Garage", Area = MapArea.Workshop, Rect = R(15f, 24f, 4f, 13f), Height = 6.5f, Loot = 1, FloorLike = MapArea.Storage, WallLike = MapArea.Storage, Lamps = new[] { (17.6f, 6.4f, 1f), (21.4f, 9.4f, 1f) }, Cores = new[] { R(15f, 15.6f, 11f, 11.6f) },
                A = new[] { "@us_pickup 20.7 6.8 0", "supply e 8.5", "us_toolwall e 5.2", "pg_tool_chest s 16.7", "tyre s 22" },
                B = new[] { "@us_pickup 20.7 6.8 180", "supply e 8.5", "pg_tire_changer s 22.4", "us_toolwall e 6.6", "drum_red s 23.4" },
            },
            new()
            {
                Key = "Catwalk", Area = MapArea.Hall, Rect = R(24f, 26f, 4f, 13f), Floor = Up, Height = 4.7f, Corridor = true, Tint = Moon, Lamps = new[] { (25f, 6.25f, 0.7f), (25f, 10.75f, 0.7f) },
                A = new[] { "cardboard_boxes e 6.6" },
                B = new[] { "pg_folding_chairs e 6.4" },
            },
            new()
            {
                Key = "Ramp", Area = MapArea.Hall, Rect = R(17f, 20f, -4f, 4f), Floor = Down, Height = 4.8f, Corridor = true, Tint = Neon, Lamps = new[] { (18.6f, -2.4f, 1f) },
                A = Bare, B = Bare,
            },
            new()
            {
                Key = "StairNorth", Area = MapArea.Hall, Rect = R(15f, 17f, 13f, 18f), Height = 4.6f, Corridor = true, Lamps = new[] { (16.1f, 15.4f, 0.5f) },
                A = Bare, B = Bare,
            },
            new()
            {
                Key = "FireStair", Area = MapArea.Hall, Rect = R(36f, 38f, 3f, 13f), Floor = Down, Height = 6.4f, Corridor = true, Tint = Exit, Lamps = new[] { (37f, 8f, 0.7f) },
                A = Bare, B = Bare,
            },
            new()
            {
                Key = "Laundry", Area = MapArea.Utility, Rect = R(11f, 15f, 1f, 6f), Height = 3f, Loot = 1, Lamps = new[] { (13.1f, 3.4f, 0.4f) },
                A = new[] { "steam_pipe w 2.7", "washer e 3.1", "washer e 3.87" },
                B = new[] { "steam_pipe n 11.4", "washer e 3.1", "dryer e 3.88" },
            },
            new()
            {
                Key = "WayOut", Area = MapArea.Hall, Rect = R(13f, 15f, -7f, 1f), Floor = Down, Height = 4.5f, Corridor = true, Tint = Exit, Lamps = new[] { (14f, -4.6f, 1f) },
                A = Bare, B = Bare,
            },
        };

        private static readonly Way[] Ways =
        {
            new() { A = "Garage", B = "Ramp", X = 18.1f, Z = 4f, Width = 1.8f, Open = true },
            new() { A = "Garage", B = "StairNorth", X = 16f, Z = 13f, Width = 2f, Open = true },
            new() { A = "Garage", B = "Catwalk", X = 24f, Z = 12f, Along = true, Width = 1.8f, Open = true },
            new() { A = "Laundry", B = "Garage", X = 15f, Z = 5.1f, Along = true },
            new() { A = "Laundry", B = "WayOut", X = 14f, Z = 1f, Width = 2f, Swing = 1, Bolt = "WayOut" },
        };

        // By the ship: they meet the repair hall along x = 15, and the laundry.
        private static readonly Wing[] Fronts =
        {
            // the shop on one side, the diner on the other, a passage between them
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 9.9f, 1f) },
                        A = new[] { "bench n 1.5", "us_gaspump n 3.2" },
                        B = new[] { "bench n 2.5", "us_gaspump s 2.1" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(5f, 15f, 7f, 9.5f), Height = 3.4f, Corridor = true, Lamps = new[] { (7.5f, 8.25f, 0.7f), (12.5f, 8.25f, 0.7f) },
                        A = new[] { "vending n 11.5", "payphone_stand n 7.6" },
                        B = new[] { "us_icebox s 12.4" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 12f, 9.5f, 16f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.6f, 12.65f, 0.75f) },
                        A = new[] { "@konbini_shelf 8.6 12.75 0", "fridge n 7.333", "fridge n 9.667", "register_counter w 12.75", "us_popcorn s 7.8", "cash_machine e 11.05" },
                        B = new[] { "@konbini_shelf 7.55 12.75 90", "@konbini_shelf 9.45 12.75 90", "us_claw e 12.75", "fridge n 8.5", "register_counter s 7.7", "pantry_shelf w 12.75" },
                        C = new[] { "@konbini_shelf 8.5 12.75 0", "pg_blue_rack s 7.233", "fridge w 12.75", "us_icebox s 10.97", "register_counter e 12.55", "us_popcorn n 8.5" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(12f, 15f, 9.5f, 16f), Height = 3.2f, Loot = 1, Lamps = new[] { (13.6f, 12.65f, 0.3f) },
                        A = new[] { "steel_shelf_wide n 13.5", "hand_truck s 14.5", "crate_plastic w 12.75", "cardboard_boxes e 12.75", "tyre e 10.8" },
                        B = new[] { "crate_wood w 12.55", "steel_shelf e 11.67", "steel_shelf e 13.83", "jerrycans s 14.5", "milk_crates n 13.5" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 11f, 1f, 7f), Height = 3.4f, Loot = 1, Tint = Aqua, Lamps = new[] { (8.1f, 3.9f, 0.6f) },
                        A = new[] { "@cafe_table 8 4 0", "us_counter w 2.4", "us_booth n 9.7", "us_jukebox n 5.7", "trash w 5.4" },
                        B = new[] { "@cafe_table 8 4 0", "us_counter w 2.4", "us_booth n 9.7", "us_jukebox n 5.7" },
                        C = new[] { "us_counter w 2.4", "us_booth n 9.7", "chalkboard w 5.7" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(5f, 13f, -2.5f, 1f), Height = 3f, Loot = 1, Lamps = new[] { (9.1f, -0.85f, 0.4f) },
                        A = new[] { "us_griddle e -1.3", "counter_sink n 6.03", "prep_table s 9", "fridge s 5.7", "trash w -0.75" },
                        B = new[] { "us_griddle s 7.667", "counter_upper n 6", "counter_sink s 10.33", "pantry_shelf e -0.75", "trash w -0.75" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 2.5f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 4.9f, 0.5f) },
                        A = new[] { "wardrobe s 2.933", "desk w 5", "filing s 1.667", "safe n 2.3" },
                        B = new[] { "lockers s 2.5", "laptop_desk w 5", "bookcase_low e 5.7", "safe n 2.3" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Main", X = 5f, Z = 8.5f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Lobby", B = "Shop", X = 5f, Z = 11.2f, Along = true },
                    new() { A = "Office", B = "Lobby", X = 3.4f, Z = 7.5f },
                    new() { A = "Office", B = "Diner", X = 5f, Z = 4.4f, Along = true },
                    new() { A = "Main", B = "Shop", X = 9.4f, Z = 9.5f, Width = 2f, Swing = 0.7, Double = true },
                    new() { A = "Main", B = "Diner", X = 7.6f, Z = 7f, Width = 2f },
                    new() { A = "Diner", B = "Laundry", X = 11f, Z = 4f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Diner", B = "Kitchen", X = 7.4f, Z = 1f },
                    new() { A = "Kitchen", B = "Laundry", X = 12f, Z = 1f },
                    new() { A = "Shop", B = "Stock", X = 12f, Z = 14f, Along = true },
                    new() { A = "Main", B = "Stock", X = 13.4f, Z = 9.5f },
                    new() { A = "Main", B = "Garage", X = 15f, Z = 8.2f, Along = true, Width = 2f, Swing = 1, Double = true },
                },
                Peep = new() { A = "Diner", B = "Kitchen", X = 9.6f, Z = 1f },
            },
            // in through the shop, a passage across behind it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 9.9f, 1f) },
                        A = new[] { "us_icebox s 2.5", "trash n 2.4" },
                        B = new[] { "bench s 2.5", "us_icebox n 2.1" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 11.5f, 7.5f, 14f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.35f, 10.65f, 0.75f) },
                        A = new[] { "@konbini_shelf 8.25 10.75 0", "pg_blue_rack s 9.867", "fridge w 11.65", "us_icebox s 6.733", "register_counter e 8.85", "us_popcorn n 6.05" },
                        B = new[] { "@konbini_shelf 7.7 10.75 0", "@konbini_shelf 9.2 10.05 0", "fridge e 12.25", "register_counter s 9.45", "cash_machine w 12.25", "pantry_shelf n 6.05" },
                        C = new[] { "@konbini_shelf 8.25 10.75 90", "pg_blue_rack s 9.9", "us_claw s 6.75", "fridge w 11.65", "register_counter n 5.95" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(11.5f, 15f, 6f, 16f), Height = 3.4f, Corridor = true, Lamps = new[] { (13.25f, 8.5f, 0.7f), (13.25f, 13.5f, 0.7f) },
                        A = new[] { "vending e 11", "payphone_stand w 12" },
                        B = new[] { "us_claw w 12.2" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 11.5f, 14f, 19.5f), Height = 3.4f, Loot = 1, Tint = Aqua, Lamps = new[] { (8.35f, 16.65f, 0.6f) },
                        A = new[] { "us_counter n 6.4", "us_booth n 8.5", "chalkboard w 16.95", "us_jukebox e 16.3" },
                        B = new[] { "us_counter w 17.65", "us_booth n 7.3", "us_booth n 9.2", "us_jukebox e 16.3" },
                        C = new[] { "@cafe_table 8.25 16.75 0", "us_counter n 8.25", "us_booth w 17.4", "us_jukebox w 18.85", "pg_bin_full e 16.75" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(11.5f, 15f, 16f, 20.5f), Height = 3f, Loot = 1, Lamps = new[] { (13.35f, 18.15f, 0.4f) },
                        A = new[] { "us_griddle e 18.25", "counter_upper n 12.67", "counter_sink n 13.83", "trash s 12.35" },
                        B = new[] { "us_griddle n 12.67", "counter_sink n 14.23", "prep_table e 17.9", "fridge w 16.7", "trash w 19.05" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(5f, 11f, 2f, 7.5f), Height = 3.2f, Loot = 1, Lamps = new[] { (8.1f, 4.65f, 0.3f) },
                        A = new[] { "crate_stack s 8", "pg_tire_rack n 9.5", "cardboard_boxes w 4.75", "propane_tank e 5.65" },
                        B = new[] { "steel_shelf_wide s 8", "pg_pallet_boxes n 9.4", "step_ladder w 4.75", "milk_crates e 5.75" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 12.5f, 17f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 14.65f, 0.5f) },
                        A = new[] { "wardrobe w 15.5", "pg_leather_sofa n 2.4", "desk s 1", "filing w 14" },
                        B = new[] { "wardrobe n 1", "laptop_desk n 2.5", "bookcase_low s 2.1", "safe w 14.75" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Shop", X = 5f, Z = 10f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Office", B = "Lobby", X = 3.4f, Z = 12.5f },
                    new() { A = "Office", B = "Diner", X = 5f, Z = 15.6f, Along = true },
                    new() { A = "Shop", B = "Main", X = 11.5f, Z = 10.6f, Along = true, Width = 2f, Swing = 0.7 },
                    new() { A = "Shop", B = "Stock", X = 8f, Z = 7.5f },
                    new() { A = "Shop", B = "Diner", X = 7.4f, Z = 14f },
                    new() { A = "Stock", B = "Laundry", X = 11f, Z = 4.6f, Along = true },
                    new() { A = "Main", B = "Laundry", X = 13f, Z = 6f },
                    new() { A = "Diner", B = "Main", X = 11.5f, Z = 15f, Along = true, Width = 1.4f },
                    new() { A = "Diner", B = "Kitchen", X = 11.5f, Z = 18f, Along = true },
                    new() { A = "Main", B = "Kitchen", X = 13.4f, Z = 16f },
                    new() { A = "Main", B = "Garage", X = 15f, Z = 7.6f, Along = true, Width = 2f, Swing = 1, Double = true },
                },
                Peep = new() { A = "Shop", B = "Diner", X = 9.8f, Z = 14f },
            },
            // the diner comes first, the shop is down the side
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 9.9f, 1f) },
                        A = new[] { "us_gaspump s 2.1", "plant n 2.5" },
                        B = new[] { "bench n 1.5", "us_icebox n 3.2" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 13f, 8f, 14f), Height = 3.4f, Loot = 1, Tint = Aqua, Lamps = new[] { (9.1f, 10.9f, 0.6f) },
                        A = new[] { "@cafe_table 9 11 0", "us_counter n 9.6", "us_booth s 11.4", "us_jukebox w 11.8", "pg_bin_full e 10.3" },
                        B = new[] { "@cafe_table 9 11 0", "us_counter s 11.3", "us_jukebox e 10", "trash w 11.5" },
                        C = new[] { "@cafe_table 9 11 0", "us_counter n 9.6", "us_booth e 9.2", "us_jukebox s 10.6" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(13f, 15f, 6f, 16f), Height = 3.4f, Corridor = true, Lamps = new[] { (14f, 8.5f, 0.7f), (14f, 13.5f, 0.7f) },
                        A = new string[0],
                        B = new string[0],
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(5f, 10f, 14f, 18.5f), Height = 3f, Loot = 1, Lamps = new[] { (7.6f, 16.15f, 0.4f) },
                        A = new[] { "us_griddle n 6.2", "counter_upper n 7.7", "counter_sink s 9.033", "pantry_shelf e 15.85", "trash w 16.25" },
                        B = new[] { "us_griddle e 15.45", "counter_upper n 6.667", "counter_sink n 7.933", "prep_table w 16.25", "trash s 8.6" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(10f, 15f, 16f, 20f), Height = 3.2f, Loot = 1, Lamps = new[] { (12.6f, 17.9f, 0.3f) },
                        A = new[] { "steel_shelf_wide n 12.5", "hand_truck s 11.67", "crate_plastic w 18.3", "cardboard_boxes e 18", "tyre s 12.83" },
                        B = new[] { "crate_wood w 18.6", "steel_shelf e 17.73", "steel_shelf e 18.77", "jerrycans s 12.5", "milk_crates n 12.5" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 11f, 1.5f, 8f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.1f, 4.65f, 0.75f) },
                        A = new[] { "@konbini_shelf 8 4.75 90", "pg_blue_rack e 6.35", "us_claw s 8", "fridge w 5.75", "register_counter n 7.3" },
                        B = new[] { "@konbini_shelf 8 3.8 0", "@konbini_shelf 8 5.7 0", "fridge n 7", "fridge n 6.1", "register_counter w 5.85", "us_popcorn s 8", "cash_machine e 5.75" },
                        C = new[] { "@konbini_shelf 8 5.2 90", "us_claw e 5.75", "fridge n 7.4", "register_counter s 9.9", "pantry_shelf w 5.75" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 2.5f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 4.9f, 0.5f) },
                        A = new[] { "wardrobe s 2.933", "desk w 5", "filing s 1.667", "safe n 2.3" },
                        B = new[] { "lockers s 2.5", "laptop_desk w 5", "bookcase_low e 5.7", "safe n 2.3" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Diner", X = 5f, Z = 10.2f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Office", B = "Lobby", X = 3.4f, Z = 7.5f },
                    new() { A = "Office", B = "Shop", X = 5f, Z = 4.4f, Along = true },
                    new() { A = "Diner", B = "Shop", X = 9f, Z = 8f, Width = 2f, Swing = 0.7 },
                    new() { A = "Diner", B = "Main", X = 13f, Z = 11.6f, Along = true, Width = 2f, Swing = 0.7, Double = true },
                    new() { A = "Diner", B = "Kitchen", X = 7.6f, Z = 14f },
                    new() { A = "Kitchen", B = "Stock", X = 10f, Z = 17.2f, Along = true },
                    new() { A = "Main", B = "Stock", X = 14f, Z = 16f },
                    new() { A = "Shop", B = "Laundry", X = 11f, Z = 4.2f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Main", B = "Laundry", X = 14f, Z = 6f },
                    new() { A = "Main", B = "Garage", X = 15f, Z = 8f, Along = true, Width = 2f, Swing = 1, Double = true },
                },
                Peep = new() { A = "Diner", B = "Kitchen", X = 5.9f, Z = 14f },
            },
        };

        // The motel: it meets the back stair (16, 18), the catwalk (25, 13) and the fire stair (37, 13).
        private static readonly Wing[] Homes =
        {
            // a corridor along the back, rooms on both sides
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(15f, 26f, 18f, 20f), Floor = Up, Height = 3f, Corridor = true, Lamps = new[] { (17.75f, 19f, 0.5f), (23.25f, 19f, 0.5f) },
                        A = new string[0],
                        B = new string[0],
                    },
                    new()
                    {
                        Key = "Upper2", Area = MapArea.Hall, Rect = R(24f, 26f, 13f, 18f), Floor = Up, Height = 3f, Corridor = true, Lamps = new[] { (25.1f, 15.4f, 0.4f) },
                        A = new string[0],
                        B = new string[0],
                    },
                    new()
                    {
                        Key = "Room1", Area = MapArea.Bedroom, Rect = R(17f, 24f, 13f, 18f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (20.6f, 15.4f, 0.3f) },
                        A = new[] { "us_motelbed n 21.13", "wardrobe n 22.8", "us_tvdresser s 20.5", "spots w 15.5", "nightstand_wood n 18.27" },
                        B = new[] { "us_motelbed s 20.5", "wardrobe w 15.5", "laptop_desk e 16.47", "us_tvdresser n 21", "spots e 13.73" },
                    },
                    new()
                    {
                        Key = "Suite", Area = MapArea.Living, Rect = R(26f, 33f, 13f, 20f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (29.6f, 16.4f, 0.5f) },
                        A = new[] { "us_motelbed n 29.5", "wardrobe e 16.63", "@coffee_table_kn 29.5 16.5 0", "us_sofa s 29.5", "tv_cabinet w 18", "spots e 13.77" },
                        B = new[] { "wardrobe w 17.9", "@pg_pool_table 29.5 16.5 0", "us_sofa n 29.5", "us_tvdresser s 28.33", "spots s 30.67", "armchair e 16.5" },
                    },
                    new()
                    {
                        Key = "Room2", Area = MapArea.Bedroom, Rect = R(15f, 21f, 20f, 25f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (18.1f, 22.4f, 0.3f) },
                        A = new[] { "us_motelbed s 16.9", "wardrobe w 23.1", "laptop_desk n 15.8", "us_tvdresser n 18", "spots n 19.2" },
                        B = new[] { "wardrobe n 16", "bed_single n 17.4", "bed_single n 19", "us_tvdresser s 17", "spots w 22.5" },
                    },
                    new()
                    {
                        Key = "Room3", Area = MapArea.Bedroom, Rect = R(21f, 27f, 20f, 25f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (24.1f, 22.4f, 0.3f) },
                        A = new[] { "wardrobe e 22.5", "bed_single n 23", "bed_single n 25", "us_tvdresser s 25", "spots n 24" },
                        B = new[] { "us_motelbed n 24", "wardrobe e 21.67", "vintage_drawer n 25.8", "spots n 22.7", "armchair e 22.9" },
                    },
                    new()
                    {
                        Key = "Linen", Area = MapArea.Storage, Rect = R(33f, 38f, 13f, 17.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (35.6f, 15.15f, 0.3f) },
                        A = new[] { "spots s 35.4", "pg_mop w 16.25", "steel_shelf e 15.7", "steel_shelf n 33.8", "cardboard_boxes n 35.5" },
                        B = new[] { "steel_shelf_wide n 35.5", "pg_luggage_cart s 34.9", "spots e 15.55", "step_ladder w 16.35" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(33f, 36.5f, 17.5f, 20.5f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (34.85f, 18.9f, 0.4f) },
                        A = new[] { "bathtub s 35.15", "toilet e 19", "bath_sink n 34.75" },
                        B = new[] { "shower e 19", "toilet n 34.47", "bath_sink s 34.75", "bath_cabinet n 35.33" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairNorth", B = "Upper", X = 16f, Z = 18f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Catwalk", B = "Upper2", X = 25f, Z = 13f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Upper2", B = "Upper", X = 25f, Z = 18f, Width = 2f, Open = true },
                    new() { A = "Upper", B = "Room1", X = 19.4f, Z = 18f },
                    new() { A = "Room1", B = "Upper2", X = 24f, Z = 15f, Along = true },
                    new() { A = "Upper2", B = "Suite", X = 26f, Z = 16f, Along = true, Width = 2f, Swing = 0.8 },
                    new() { A = "Upper", B = "Room2", X = 18.6f, Z = 20f },
                    new() { A = "Upper", B = "Room3", X = 23.4f, Z = 20f },
                    new() { A = "Room2", B = "Room3", X = 21f, Z = 23.6f, Along = true },
                    new() { A = "Suite", B = "Linen", X = 33f, Z = 15f, Along = true },
                    new() { A = "Suite", B = "Bath", X = 33f, Z = 18.9f, Along = true },
                    new() { A = "FireStair", B = "Linen", X = 37f, Z = 13f, Width = 2f, Swing = 1 },
                },
                Links = new Draft[]
                {
                    new()
                    {
                        Key = "Porch", Area = MapArea.Hall, Rect = R(38f, 40f, 13f, 15f), Floor = Up, Height = 3f, Corridor = true, Lamps = new[] { (39f, 14f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                },
                LinkWays = new Way[]
                {
                    new() { A = "Linen", B = "Porch", X = 38f, Z = 14f, Along = true, Width = 2f, Open = true },
                },
                Hole = new() { A = "Room2", B = "Room3", X = 21f, Z = 21.4f, Along = true }, Breaks = false,
            },
            // one room after the other, down the length of the house
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(15f, 17f, 18f, 23f), Floor = Up, Height = 3f, Corridor = true, Lamps = new[] { (16.1f, 20.4f, 0.5f) },
                        A = new string[0],
                        B = new string[0],
                    },
                    new()
                    {
                        Key = "Upper2", Area = MapArea.Hall, Rect = R(24f, 26f, 13f, 24f), Floor = Up, Height = 3f, Corridor = true, Lamps = new[] { (25f, 15.75f, 0.4f), (25f, 21.25f, 0.4f) },
                        A = new[] { "bench e 22.3" },
                        B = new[] { "vending n 24.9" },
                    },
                    new()
                    {
                        Key = "Suite", Area = MapArea.Living, Rect = R(17f, 24f, 13f, 19f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (20.6f, 15.9f, 0.5f) },
                        A = new[] { "us_motelbed n 18.1", "wardrobe n 22.23", "pg_piano s 21.67", "us_tvdresser w 15.9", "spots e 14.3", "armchair s 19.33" },
                        B = new[] { "us_motelbed n 18.9", "wardrobe s 20.5", "@coffee_table_round 20.5 16 0", "us_sofa w 16", "us_tvdresser e 14.1", "spots e 17.6" },
                    },
                    new()
                    {
                        Key = "Room1", Area = MapArea.Bedroom, Rect = R(17f, 24f, 19f, 24f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (20.6f, 21.4f, 0.3f) },
                        A = new[] { "wardrobe e 22.6", "bed_single n 19.33", "bed_single n 21.27", "us_tvdresser s 19", "spots w 22.6" },
                        B = new[] { "us_motelbed n 20.5", "wardrobe e 22.67", "vintage_drawer n 18.1", "spots e 19.73", "armchair n 21.8" },
                    },
                    new()
                    {
                        Key = "Room2", Area = MapArea.Bedroom, Rect = R(26f, 31f, 13f, 18f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (28.6f, 15.4f, 0.3f) },
                        A = new[] { "us_motelbed n 28.5", "wardrobe s 27", "vintage_drawer s 28.7", "spots n 26.7", "armchair e 13.7" },
                        B = new[] { "us_motelbed n 28.07", "wardrobe s 27", "us_tvdresser s 28.5", "spots n 26.7", "nightstand_wood n 29.33" },
                    },
                    new()
                    {
                        Key = "Room3", Area = MapArea.Bedroom, Rect = R(31f, 36f, 13f, 18f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (33.6f, 15.4f, 0.3f) },
                        A = new[] { "us_motelbed n 33.07", "wardrobe n 34.8", "us_tvdresser s 33.5", "spots w 13.7", "nightstand_wood e 13.5" },
                        B = new[] { "us_motelbed s 33.5", "wardrobe n 33", "laptop_desk e 13.97", "us_tvdresser n 34.5", "spots e 16.63" },
                    },
                    new()
                    {
                        Key = "Linen", Area = MapArea.Storage, Rect = R(36f, 40f, 13f, 18f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (38.1f, 15.4f, 0.3f) },
                        A = new[] { "pg_luggage_cart n 38", "spots e 15.6", "steel_shelf w 16.8", "pg_totes n 36.6" },
                        B = new[] { "spots n 36.7", "pg_mop n 37.6", "steel_shelf e 15.67", "steel_shelf e 16.73", "cardboard_boxes n 38.4" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(26f, 29f, 18f, 21f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (27.6f, 19.4f, 0.4f) },
                        A = new[] { "bathtub e 19.1", "toilet e 20.2", "bath_sink n 27.5" },
                        B = new[] { "shower e 19.5", "toilet n 27.5", "bath_sink s 27.5", "bath_cabinet n 28" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairNorth", B = "Upper", X = 16f, Z = 18f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Catwalk", B = "Upper2", X = 25f, Z = 13f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Upper", B = "Room1", X = 17f, Z = 21f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Suite", B = "Room1", X = 20.6f, Z = 19f },
                    new() { A = "Suite", B = "Upper2", X = 24f, Z = 16f, Along = true, Width = 2f, Swing = 0.8 },
                    new() { A = "Room1", B = "Upper2", X = 24f, Z = 21f, Along = true },
                    new() { A = "Upper2", B = "Room2", X = 26f, Z = 15.4f, Along = true },
                    new() { A = "Upper2", B = "Bath", X = 26f, Z = 19.6f, Along = true },
                    new() { A = "Room2", B = "Room3", X = 31f, Z = 15f, Along = true },
                    new() { A = "Room3", B = "Linen", X = 36f, Z = 15.4f, Along = true },
                    new() { A = "FireStair", B = "Linen", X = 37f, Z = 13f, Width = 2f, Swing = 1 },
                },
                Hole = new() { A = "Room2", B = "Room3", X = 31f, Z = 16.9f, Along = true }, Breaks = false,
            },
            // the suite beside the catwalk, a long corridor behind the rooms
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(15f, 20f, 18f, 22.5f), Floor = Up, Height = 3f, Lamps = new[] { (17.6f, 20.15f, 0.5f) },
                        A = new[] { "bench w 20.95", "plant n 17.5" },
                        B = new[] { "us_icebox w 20.25" },
                    },
                    new()
                    {
                        Key = "Upper2", Area = MapArea.Hall, Rect = R(24f, 38f, 13f, 15f), Floor = Up, Height = 3f, Corridor = true, Lamps = new[] { (27.5f, 14f, 0.4f), (34.5f, 14f, 0.4f) },
                        A = new string[0],
                        B = new string[0],
                    },
                    new()
                    {
                        Key = "Suite", Area = MapArea.Living, Rect = R(26f, 33f, 6.5f, 13f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (29.6f, 9.65f, 0.5f) },
                        A = new[] { "us_motelbed n 28", "wardrobe e 8.667", "@coffee_table_kn 29.5 9.75 0", "us_sofa s 29.5", "tv_cabinet w 10.35", "spots e 10.83" },
                        B = new[] { "wardrobe w 10.35", "@pg_pool_table 29.5 9.75 0", "us_sofa n 27.8", "us_tvdresser s 28.33", "spots s 30.67", "armchair e 9.75" },
                    },
                    new()
                    {
                        Key = "Room1", Area = MapArea.Bedroom, Rect = R(17f, 24f, 13f, 18f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (20.6f, 15.4f, 0.3f) },
                        A = new[] { "us_motelbed n 20.33", "wardrobe e 15.6", "us_tvdresser s 20.5", "spots w 15.5", "nightstand_wood n 21.67" },
                        B = new[] { "us_motelbed s 20.5", "wardrobe w 15.5", "laptop_desk e 15.47", "us_tvdresser n 20.5", "spots e 16.53" },
                    },
                    new()
                    {
                        Key = "Room2", Area = MapArea.Bedroom, Rect = R(24f, 30f, 15f, 20f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (27.1f, 17.4f, 0.3f) },
                        A = new[] { "us_motelbed s 25.3", "wardrobe n 26.2", "laptop_desk n 27.6", "us_tvdresser n 28.9", "spots s 28.3" },
                        B = new[] { "wardrobe n 26.2", "bed_single n 27.6", "bed_single s 24.8", "us_tvdresser n 28.9", "spots s 28.3" },
                    },
                    new()
                    {
                        Key = "Room3", Area = MapArea.Bedroom, Rect = R(30f, 36f, 15f, 20f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (33.1f, 17.4f, 0.3f) },
                        A = new[] { "wardrobe e 17.5", "bed_single n 32", "bed_single n 34", "us_tvdresser s 34.6", "spots n 33" },
                        B = new[] { "us_motelbed n 33", "wardrobe e 16.67", "vintage_drawer n 34.8", "spots e 18.33", "armchair n 31.7" },
                    },
                    new()
                    {
                        Key = "Linen", Area = MapArea.Storage, Rect = R(20f, 24f, 18f, 23f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (22.1f, 20.4f, 0.3f) },
                        A = new[] { "steel_shelf_wide n 22", "pg_luggage_cart s 21.8", "spots e 20.5", "step_ladder w 21.7" },
                        B = new[] { "pg_luggage_cart n 22", "spots e 20.5", "steel_shelf w 21.8", "pg_totes s 22" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(36f, 39f, 15f, 18f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (37.6f, 16.4f, 0.4f) },
                        A = new[] { "bathtub n 37.1", "toilet e 16.5", "bath_sink n 38.3" },
                        B = new[] { "shower e 16.7", "toilet n 37", "bath_sink s 38.2", "bath_cabinet n 38" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairNorth", B = "Upper", X = 16f, Z = 18f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Catwalk", B = "Upper2", X = 25f, Z = 13f, Width = 2f, Open = true },
                    new() { A = "Catwalk", B = "Suite", X = 26f, Z = 8.4f, Along = true, Width = 2f, Swing = 0.8 },
                    new() { A = "Suite", B = "Upper2", X = 30f, Z = 13f, Width = 2f, Swing = 0.8, Double = true },
                    new() { A = "Upper", B = "Room1", X = 18.6f, Z = 18f },
                    new() { A = "Room1", B = "Upper2", X = 24f, Z = 14f, Along = true, Width = 1.4f },
                    new() { A = "Upper", B = "Linen", X = 20f, Z = 20.4f, Along = true },
                    new() { A = "Linen", B = "Room2", X = 24f, Z = 19f, Along = true },
                    new() { A = "Upper2", B = "Room2", X = 27f, Z = 15f },
                    new() { A = "Upper2", B = "Room3", X = 33f, Z = 15f },
                    new() { A = "Room2", B = "Room3", X = 30f, Z = 18.4f, Along = true },
                    new() { A = "Upper2", B = "Bath", X = 37.1f, Z = 15f },
                    new() { A = "FireStair", B = "Upper2", X = 37f, Z = 13f, Width = 2f, Swing = 1 },
                },
                Links = new Draft[]
                {
                    new()
                    {
                        Key = "Porch", Area = MapArea.Hall, Rect = R(38f, 40f, 13f, 15f), Floor = Up, Height = 3f, Corridor = true, Lamps = new[] { (39f, 14f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                },
                LinkWays = new Way[]
                {
                    new() { A = "Upper2", B = "Porch", X = 38f, Z = 14f, Along = true, Width = 2f, Open = true },
                },
                Hole = new() { A = "Room2", B = "Room3", X = 30f, Z = 16.5f, Along = true }, Breaks = false,
            },
        };

        // Below: they meet the ramp (18.5, -4), the fire stair (37, 3) and the way out (14, -7).
        private static readonly Wing[] Cellars =
        {
            // the bowling alley at the foot of the ramp
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Bowling", Area = MapArea.Living, Rect = R(20f, 33f, -3f, 3f), Floor = Down, Height = 3.8f, Loot = 2, FloorLike = MapArea.Office, Tint = Aqua, Lamps = new[] { (23.25f, 0f, 0.8f), (29.75f, 0f, 0.8f) },
                        A = new[] { "@us_lane 29.36 0.1 270", "@us_lane 29.36 1.85 270", "sofa_small w 0.4", "us_ballrack n 25.1" },
                        B = new[] { "@us_lane 29.36 0.1 270", "@us_lane 29.36 1.85 270", "vending n 25.3", "us_ballrack w 0.3" },
                    },
                    new()
                    {
                        Key = "Bar", Area = MapArea.Dining, Rect = R(15f, 22f, -10f, -4f), Floor = Down, Height = 3f, Loot = 3, Tint = Neon, Lamps = new[] { (18.6f, -7.1f, 0.8f) },
                        A = new[] { "@pg_pool_table 18.5 -7 0", "us_counter s 18.5", "us_backbar n 20.7", "spots w -7.3", "us_jukebox e -6.3", "pg_bar_stool w -6" },
                        B = new[] { "@pg_pool_table 18.5 -7 90", "us_booth s 18.5", "pg_snack_table n 15.6", "us_backbar e -5.7", "spots n 16.5", "us_jukebox n 20.4" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(9f, 15f, -13f, -7f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (12.1f, -10.1f, 0.5f) },
                        A = new[] { "wardrobe w -10", "@steel_shelf_wide 12 -10 90", "steel_shelf_wide n 11.7", "spot s 11", "pg_pallet_crate e -11", "us_ballrack s 12.6", "crate_military s 14.1" },
                        B = new[] { "wardrobe e -10.2", "@crate_stack 12 -10 0", "steel_shelf_wide s 12", "spot n 11", "pg_pallet_boxes w -10", "tyre n 12.5" },
                    },
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(22f, 38f, -5f, -3f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (26f, -4f, 0.4f), (34f, -4f, 0.4f) },
                        A = new[] { "steam_pipe n 30" },
                        B = new[] { "steam_pipe s 29.4" },
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(36f, 38f, -3f, 3f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (37.1f, -0.1f, 0.4f) },
                        A = new[] { "steam_pipe w -1.6" },
                        B = new[] { "steam_pipe w 0" },
                    },
                    new()
                    {
                        Key = "Shelter", Area = MapArea.Bedroom, Rect = R(22f, 28f, -10f, -5f), Floor = Down, Height = 3f, Loot = 3, FloorLike = MapArea.Storage, WallLike = MapArea.Storage, Lamps = new[] { (25.1f, -7.6f, 0.3f) },
                        A = new[] { "us_bunk n 23.7", "wardrobe s 24", "us_radio s 25.5", "spots s 26.6" },
                        B = new[] { "us_bunk n 23.7", "us_bunk e -9.3", "us_radio s 23.9", "spots s 25", "us_cans w -6" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(28f, 33f, -10f, -5f), Floor = Down, Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (30.6f, -7.6f, 0.6f) },
                        A = new[] { "@us_furnace 30.5 -7.5 0", "steam_pipe w -8.7", "switch_cabinet s 29.67", "drum_red e -5.9", "enclosure s 31.33" },
                        B = new[] { "@us_furnace 30.5 -7.5 0", "steam_pipe n 29.47", "steel_shelf w -9.1", "drum_blue s 30.5", "enclosure n 31.63" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(33f, 38f, -10f, -5f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (35.6f, -7.6f, 0.4f) },
                        A = new[] { "wardrobe e -7.5", "desk n 36.97", "spots s 35.5", "bookcase_doors n 34.13", "filing w -9.133", "safe w -6.667" },
                        B = new[] { "wardrobe s 35.5", "@coffee_table_kn 35.5 -7.5 0", "pg_leather_sofa e -8.7", "bookcase_wide e -6.6", "spots n 33.7", "safe n 36.5" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Ramp", B = "Bar", X = 18.5f, Z = -4f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Ramp", B = "Bowling", X = 20f, Z = -1.7f, Along = true, Width = 2f, Swing = 0.8, Double = true },
                    new() { A = "WayOut", B = "Warehouse", X = 14f, Z = -7f, Width = 2f, Open = true },
                    new() { A = "Bar", B = "Warehouse", X = 15f, Z = -8.6f, Along = true },
                    new() { A = "Bar", B = "Shelter", X = 22f, Z = -7.6f, Along = true },
                    new() { A = "Bowling", B = "Under", X = 24.4f, Z = -3f, Width = 2f, Swing = 1 },
                    new() { A = "Under", B = "Shelter", X = 25f, Z = -5f },
                    new() { A = "Under", B = "Boiler", X = 30.4f, Z = -5f },
                    new() { A = "Shelter", B = "Boiler", X = 28f, Z = -7.4f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Boiler", B = "Lounge", X = 33f, Z = -8f, Along = true },
                    new() { A = "Under", B = "Lounge", X = 35.4f, Z = -5f },
                    new() { A = "Under", B = "Under2", X = 37f, Z = -3f, Width = 2f, Swing = 1 },
                    new() { A = "FireStair", B = "Under2", X = 37f, Z = 3f, Width = 2f, Open = true },
                },
                Hole = new() { A = "Bar", B = "Shelter", X = 22f, Z = -9.1f, Along = true }, Breaks = false,
            },
            // a broad passage under the ramp, the bar and the games on one side of it, the lanes on the other
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(15f, 29f, -7f, -4f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (18.5f, -5.5f, 0.4f), (25.5f, -5.5f, 0.4f) },
                        A = new[] { "steam_pipe n 22" },
                        B = new[] { "steam_pipe s 21.1" },
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(36f, 38f, -7f, 3f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (37f, -4.5f, 0.4f), (37f, 0.5f, 0.4f) },
                        A = new[] { "steam_pipe e -2.3" },
                        B = new[] { "steam_pipe w -2" },
                    },
                    new()
                    {
                        Key = "Bar", Area = MapArea.Dining, Rect = R(20f, 27f, -4f, 3f), Floor = Down, Height = 3f, Loot = 3, Tint = Neon, Lamps = new[] { (23.6f, -0.6f, 0.8f) },
                        A = new[] { "us_booth n 22.33", "us_booth n 24.67", "us_backbar e -1.8", "spots w -0.5", "us_jukebox s 21.93", "pg_bar_stool s 21.27" },
                        B = new[] { "@pg_pool_table 23.5 -0.5 0", "us_counter n 21.4", "us_backbar n 23.6", "spots w -1.667", "us_jukebox e -1.2", "pg_bar_stool w 0.6667" },
                    },
                    new()
                    {
                        Key = "Bowling", Area = MapArea.Living, Rect = R(19f, 32f, -12.5f, -7f), Floor = Down, Height = 3.8f, Loot = 2, FloorLike = MapArea.Office, Tint = Aqua, Lamps = new[] { (22.25f, -9.75f, 0.8f), (28.75f, -9.75f, 0.8f) },
                        A = new[] { "@us_lane 28.36 -11.4 270", "@us_lane 27.36 -9.55 270", "sofa_small w -10.55", "us_ballrack s 24.1" },
                        B = new[] { "@us_lane 28.36 -11.4 270", "@us_lane 27.36 -9.55 270", "vending n 20.6", "us_ballrack w -10.45" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(13f, 19f, -13f, -7f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (16.1f, -10.1f, 0.5f) },
                        A = new[] { "wardrobe s 16", "@steel_shelf_wide 16 -10 0", "spot e -12.1", "crate_stack w -10", "us_ballrack e -10.5", "drum_blue e -7.6" },
                        B = new[] { "wardrobe w -10", "@steel_shelf_wide 16 -10 90", "steel_shelf_wide e -11.6", "spot s 15", "pg_pallet_crate s 16.3", "us_ballrack w -11.9" },
                    },
                    new()
                    {
                        Key = "Rec", Area = MapArea.Living, Rect = R(27f, 33f, -4f, 2f), Floor = Down, Height = 3f, Loot = 4, FloorLike = MapArea.Shop, Tint = Neon, Lamps = new[] { (30.1f, -1.1f, 0.9f) },
                        A = new[] { "spot w -1.5", "us_pinball n 29", "us_pinball n 31", "us_claw e 0.3", "spots s 31", "us_popcorn s 29" },
                        B = new[] { "spot s 30", "us_pinball w -2", "us_pinball w -1.1", "vending e 0.5", "us_claw n 29", "spots n 31" },
                    },
                    new()
                    {
                        Key = "Shelter", Area = MapArea.Bedroom, Rect = R(33f, 36f, -4f, 2f), Floor = Down, Height = 3f, Loot = 3, FloorLike = MapArea.Storage, WallLike = MapArea.Storage, Lamps = new[] { (34.6f, -1.1f, 0.3f) },
                        A = new[] { "us_bunk e -2.3", "us_radio n 34.1", "spots w 0.3", "us_cans s 34", "us_cans e -1.1" },
                        B = new[] { "us_bunk e -3.3", "wardrobe w 0.6", "us_radio e -2.2", "spots e -1.1", "us_cans w -3" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(29f, 36f, -7f, -4f), Floor = Down, Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (32.6f, -5.6f, 0.6f) },
                        A = new[] { "@us_furnace 32.5 -6 0", "steam_pipe e -6.4", "switch_cabinet s 31", "drum_red s 33.5", "enclosure n 29.6" },
                        B = new[] { "@us_furnace 32.5 -6 0", "steam_pipe w -4.5", "switch_cabinet s 31.13", "drum_red s 33.5", "enclosure s 34.17" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(32f, 38f, -12f, -7f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (35.1f, -9.6f, 0.4f) },
                        A = new[] { "wardrobe w -10.3", "sofa_small s 34.3", "desk e -9.5", "spots s 36", "pg_red_cabinet n 34", "filing n 35.9" },
                        B = new[] { "wardrobe e -9.5", "desk n 34.4", "spots s 35", "bookcase_doors n 35.65", "filing w -10.33", "safe w -10.87" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Ramp", B = "Under", X = 18.5f, Z = -4f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "WayOut", B = "Warehouse", X = 14f, Z = -7f, Width = 2f, Open = true },
                    new() { A = "Under", B = "Warehouse", X = 17f, Z = -7f },
                    new() { A = "Under", B = "Bar", X = 23.5f, Z = -4f, Width = 2f, Swing = 0.8 },
                    new() { A = "Under", B = "Bowling", X = 22.4f, Z = -7f, Width = 2f, Swing = 0.8, Double = true },
                    new() { A = "Warehouse", B = "Bowling", X = 19f, Z = -8.8f, Along = true },
                    new() { A = "Bar", B = "Rec", X = 27f, Z = 0.4f, Along = true, Width = 2f, Swing = 0.7 },
                    new() { A = "Under", B = "Boiler", X = 29f, Z = -5.5f, Along = true },
                    new() { A = "Rec", B = "Shelter", X = 33f, Z = -1f, Along = true },
                    new() { A = "Shelter", B = "Under2", X = 36f, Z = 0.6f, Along = true },
                    new() { A = "Boiler", B = "Under2", X = 36f, Z = -5.4f, Along = true },
                    new() { A = "Bowling", B = "Lounge", X = 32f, Z = -8.4f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Lounge", B = "Under2", X = 37f, Z = -7f },
                    new() { A = "FireStair", B = "Under2", X = 37f, Z = 3f, Width = 2f, Swing = 1 },
                },
                Hole = new() { A = "Bar", B = "Under", X = 26f, Z = -4f }, Breaks = true,
            },
            // the bar in the middle, the lanes behind it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(17f, 20f, -12f, -4f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (18.6f, -8.1f, 0.4f) },
                        A = new[] { "steam_pipe e -9.8" },
                        B = new[] { "steam_pipe s 18.5" },
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(36f, 38f, -9f, 3f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (37f, -6f, 0.4f), (37f, 0f, 0.4f) },
                        A = new[] { "steam_pipe e -3" },
                        B = new[] { "steam_pipe w -3" },
                    },
                    new()
                    {
                        Key = "Bar", Area = MapArea.Dining, Rect = R(20f, 28f, -4f, 3f), Floor = Down, Height = 3f, Loot = 3, Tint = Neon, Lamps = new[] { (24.1f, -0.6f, 0.8f) },
                        A = new[] { "@pg_pool_table 24 -0.5 90", "us_booth n 21.2", "pg_snack_table e 0.9667", "us_backbar w -0.2", "spots e -2.167", "us_jukebox n 24" },
                        B = new[] { "us_booth n 22.67", "us_booth n 25.33", "us_backbar e 1.6", "spots w -0.5", "us_jukebox n 20.7", "pg_bar_stool s 24.63" },
                    },
                    new()
                    {
                        Key = "Bowling", Area = MapArea.Living, Rect = R(20f, 33f, -9.5f, -4f), Floor = Down, Height = 3.8f, Loot = 2, FloorLike = MapArea.Office, Tint = Aqua, Lamps = new[] { (23.25f, -6.75f, 0.8f), (29.75f, -6.75f, 0.8f) },
                        A = new[] { "@us_lane 29.36 -8.4 270", "@us_lane 29.36 -6.55 270", "sofa_small n 28.1", "us_ballrack s 25.1" },
                        B = new[] { "@us_lane 29.36 -8.4 270", "@us_lane 29.36 -6.55 270", "vending s 25.3", "us_ballrack n 28" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(13f, 17f, -12f, -7f), Floor = Down, Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (15.1f, -9.6f, 0.6f) },
                        A = new[] { "@us_furnace 15 -9.5 0", "steam_pipe n 15.23", "steel_shelf w -9.5", "drum_blue s 15", "enclosure n 15.67" },
                        B = new[] { "@us_furnace 15 -9.5 0", "steam_pipe e -8.6", "switch_cabinet n 15.9", "enclosure e -11.4" },
                    },
                    new()
                    {
                        Key = "Rec", Area = MapArea.Living, Rect = R(28f, 36f, -4f, 2f), Floor = Down, Height = 3f, Loot = 4, FloorLike = MapArea.Shop, Tint = Neon, Lamps = new[] { (32.1f, -1.1f, 0.9f) },
                        A = new[] { "spot n 33.33", "us_pinball e -1.8", "us_pinball n 30.67", "us_claw s 32", "us_jukebox w -2.2" },
                        B = new[] { "spot w -2.5", "us_pinball n 30.67", "us_pinball n 33.33", "us_claw e -1.9", "spots s 33.23", "us_popcorn s 30.67" },
                    },
                    new()
                    {
                        Key = "Shelter", Area = MapArea.Bedroom, Rect = R(33f, 36f, -9.5f, -4f), Floor = Down, Height = 3f, Loot = 3, FloorLike = MapArea.Storage, WallLike = MapArea.Storage, Lamps = new[] { (34.6f, -6.85f, 0.3f) },
                        A = new[] { "us_bunk s 33.65", "us_radio w -6.6", "us_cans e -8.2" },
                        B = new[] { "us_bunk s 33.65", "us_radio w -6.6", "spots s 34.8", "us_cans e -8.2", "us_cans w -5.2" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(20f, 28f, -15f, -9.5f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (24.1f, -12.35f, 0.5f) },
                        A = new[] { "wardrobe e -10.75", "@crate_stack 24 -12.25 0", "steel_shelf_wide s 24", "spot n 23.17", "pg_pallet_boxes w -12.25", "tyre n 25.33" },
                        B = new[] { "wardrobe s 24", "@steel_shelf_wide 24 -12.25 0", "spot n 24", "crate_stack w -12.25", "us_ballrack e -10.77", "drum_blue e -13.53" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(28f, 34f, -14.5f, -9.5f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (31.1f, -12.1f, 0.4f) },
                        A = new[] { "wardrobe s 31", "@coffee_table_kn 31 -12 0", "pg_leather_sofa n 29.3", "bookcase_wide n 31.4", "spots e -11.17", "safe e -12.83" },
                        B = new[] { "wardrobe w -10.8", "sofa_small s 30", "desk e -12", "spots s 32", "pg_red_cabinet n 30", "filing n 32" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Ramp", B = "Under", X = 18.5f, Z = -4f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Ramp", B = "Bar", X = 20f, Z = -2.4f, Along = true, Width = 2f },
                    new() { A = "WayOut", B = "Boiler", X = 14f, Z = -7f, Width = 2f, Open = true },
                    new() { A = "Boiler", B = "Under", X = 17f, Z = -9.6f, Along = true },
                    new() { A = "Under", B = "Bowling", X = 20f, Z = -5.2f, Along = true },
                    new() { A = "Under", B = "Warehouse", X = 20f, Z = -10.8f, Along = true },
                    new() { A = "Bar", B = "Bowling", X = 23f, Z = -4f, Width = 2f, Swing = 0.8 },
                    new() { A = "Bar", B = "Rec", X = 28f, Z = -0.6f, Along = true, Width = 2f, Swing = 0.7, Double = true },
                    new() { A = "Rec", B = "Under2", X = 36f, Z = -0.6f, Along = true },
                    new() { A = "Rec", B = "Shelter", X = 34.5f, Z = -4f },
                    new() { A = "Shelter", B = "Under2", X = 36f, Z = -6.6f, Along = true },
                    new() { A = "Warehouse", B = "Lounge", X = 28f, Z = -12.4f, Along = true },
                    new() { A = "Bowling", B = "Warehouse", X = 21.6f, Z = -9.5f },
                    new() { A = "FireStair", B = "Under2", X = 37f, Z = 3f, Width = 2f, Open = true },
                },
                Hole = new() { A = "Bar", B = "Bowling", X = 26f, Z = -4f }, Breaks = true,
            },
        };

        // Stage 2 (2026-12-30): the car wash across the road and the house beside it, between the cellar corridor and the motel's
        // gallery. The pump room of the wash is behind a power gate and its drain has caved in.
        private static readonly Wing[] AnnexA =
        {
            // the forecourt first, the wash along its far side, the house to the north
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Drive", Area = MapArea.Hall, Rect = R(38f, 44f, 0f, 2f), Floor = Down, Height = 4.6f, Corridor = true, Lamps = new[] { (41f, 1f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Forecourt", Area = MapArea.Storage, Rect = R(44f, 52f, -3f, 5f), Height = 7f, Loot = 2, Tint = Moon, Sky = true, Lamps = new[] { (48f, 1f, 0.8f) },
                        A = new[] { "@car 48.4 2.2 90", "spots n 50.3", "us_vacuum s 46", "us_vacuum s 48", "wheelie_bin s 50.5" },
                        B = new[] { "@us_pickup 48.6 1.6 0", "spots s 47", "us_icebox s 45.4", "us_grill n 50.3", "us_vacuum s 50" },
                    },
                    new()
                    {
                        Key = "Wash", Area = MapArea.Utility, Rect = R(52f, 57f, -5f, 7f), Height = 3.8f, Loot = 2, Tint = Aqua, Lamps = new[] { (54.4f, -3f, 1f), (54.4f, 4.6f, 0.5f) }, Holes = new[] { R(54.8f, 57f, 1.4f, 3.8f) },
                        A = new[] { "us_brush w 1.2", "us_brush e -3.6", "steam_pipe e 5.6", "barrel s 53", "spots w -3.6" },
                        B = new[] { "steam_pipe e 5.4", "us_brush w .8", "us_brush s 53.4", "spots w -3.4", "drum_blue s 55.6" },
                    },
                    new()
                    {
                        Key = "Machine", Area = MapArea.Utility, Rect = R(57f, 61.5f, -4f, 0.5f), Height = 3f, Loot = 2, Tint = Exit, Lamps = new[] { (59.4f, -1.6f, 1f) },
                        A = new[] { "spot s 59", "compressor e -2.9", "switch_cabinet n 59.4", "spots e -1.6" },
                        B = new[] { "spot e -1.6", "compressor n 60.4", "switch_cabinet s 59.4", "spots e -2.9" },
                    },
                    new()
                    {
                        Key = "CarPort", Area = MapArea.Workshop, Rect = R(44f, 51f, 5f, 11.5f), Height = 3.2f, Loot = 2, Lamps = new[] { (47.4f, 8.2f, 0.6f) },
                        A = new[] { "us_toolwall w 8.4", "bench s 49.5", "us_mower n 46", "spots n 50", "tyre s 47.9" },
                        B = new[] { "us_toolwall n 45.8", "us_mower w 7.1", "spots s 49.6", "step_ladder w 8.6", "cardboard_boxes n 50" },
                    },
                    new()
                    {
                        Key = "Nook", Area = MapArea.Kitchen, Rect = R(51f, 57f, 7f, 11.5f), Height = 3f, Loot = 2, Lamps = new[] { (54.4f, 9.2f, 0.5f) },
                        A = new[] { "counter_sink s 56.2", "stove e 9.4", "spots n 52", "fridge s 55.2" },
                        B = new[] { "counter_sink e 9.4", "stove e 8.3", "spots n 52.2", "fridge s 52.3" },
                    },
                    new()
                    {
                        Key = "Family", Area = MapArea.Living, Rect = R(46f, 53f, 11.5f, 17.5f), Height = 3f, Loot = 2, Lamps = new[] { (49.4f, 14.4f, 0.5f) },
                        A = new[] { "us_sofa n 49.6", "us_radio n 51.6", "fireplace s 50.4", "spots n 47.2", "@coffee_table_round 49.6 14.6 0" },
                        B = new[] { "fireplace n 49.4", "@us_sofa 49.4 14.4 0", "us_tvdresser n 51.8", "spots n 47", "bookcase s 51" },
                    },
                    new()
                    {
                        Key = "Nursery", Area = MapArea.Bedroom, Rect = R(53f, 58f, 11.5f, 17f), Height = 3f, Loot = 3, Tint = Neon, Lamps = new[] { (55.6f, 14.2f, 0.4f) },
                        A = new[] { "wardrobe n 55.4", "us_crib e 14.6", "drawer3 e 12.8", "spots s 56.8", "rocking n 57.2" },
                        B = new[] { "wardrobe e 13.4", "us_crib n 56.4", "spots e 15.5", "rocking n 54.4" },
                    },
                    new()
                    {
                        Key = "Walk", Area = MapArea.Hall, Rect = R(40f, 46f, 13f, 15f), Height = 4.6f, Corridor = true, Lamps = new[] { (43f, 14f, 0.4f) },
                        A = Bare,
                        B = Bare,
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Drive", B = "?", X = 38f, Z = 1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Drive", B = "Forecourt", X = 44f, Z = 1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Forecourt", B = "Wash", X = 52f, Z = -1.6f, Along = true, Width = 2f, Open = true },
                    new() { A = "Forecourt", B = "Wash", X = 52f, Z = 4f, Along = true },
                    new() { A = "Wash", B = "Machine", X = 57f, Z = -1.8f, Along = true, Width = 2f },
                    new() { A = "Forecourt", B = "CarPort", X = 46.4f, Z = 5f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "CarPort", B = "Family", X = 48f, Z = 11.5f, Width = 1.4f },
                    new() { A = "CarPort", B = "Nook", X = 51f, Z = 9f, Along = true },
                    new() { A = "Wash", B = "Nook", X = 53.6f, Z = 7f },
                    new() { A = "Nook", B = "Nursery", X = 54.6f, Z = 11.5f },
                    new() { A = "Family", B = "Nursery", X = 53f, Z = 14.6f, Along = true },
                    new() { A = "Family", B = "Walk", X = 46f, Z = 14f, Along = true, Width = 2f, Open = true },
                    new() { A = "Walk", B = "?", X = 40f, Z = 14f, Along = true, Width = 2f, Open = true },
                },
                Climbs = new Climb[]
                {
                    new() { Key = "Drive", X0 = 38f, Z0 = 1f, X1 = 44f, Z1 = 1f, Rise = -Down },
                    new() { Key = "Walk", X0 = 46f, Z0 = 14f, X1 = 40f, Z1 = 14f, Rise = Up },
                },
                Vault = "Machine",
            },
            // the house first, the forecourt behind it, the wash along the east with its office by the slope up
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Drive", Area = MapArea.Hall, Rect = R(38f, 44f, -2f, 0f), Floor = Down, Height = 4.6f, Corridor = true, Lamps = new[] { (41f, -1f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "CarPort", Area = MapArea.Workshop, Rect = R(44f, 50f, -5f, 1f), Height = 3.2f, Loot = 2, Lamps = new[] { (47f, -2f, 0.6f) },
                        A = new[] { "us_toolwall s 48.5", "us_mower n 48.8", "spots e -3.5", "barrel n 44.8", "tyre w -3.4" },
                        B = new[] { "us_toolwall n 48.8", "us_mower s 45.4", "spots e -4", "step_ladder w -3.6", "cardboard_boxes n 45" },
                    },
                    new()
                    {
                        Key = "Nook", Area = MapArea.Kitchen, Rect = R(44f, 49.5f, -9.5f, -5f), Height = 3f, Loot = 2, Lamps = new[] { (46.6f, -7.4f, 0.5f) },
                        A = new[] { "counter_sink s 46.2", "stove s 47.3", "spots w -6.4", "fridge s 45" },
                        B = new[] { "counter_sink w -7.4", "stove w -6.3", "spots s 47", "fridge s 45" },
                    },
                    new()
                    {
                        Key = "Family", Area = MapArea.Living, Rect = R(50f, 57f, -5f, 1f), Height = 3f, Loot = 2, Lamps = new[] { (53.4f, -2f, 0.5f) },
                        A = new[] { "us_sofa e -2.4", "us_radio s 56", "fireplace s 54.2", "spots e .2", "@coffee_table_round 53.6 -1.8 0" },
                        B = new[] { "@us_sofa 53.2 -2 90", "fireplace e -2", "us_tvdresser s 55", "spots s 56.3", "bookcase n 51.8" },
                    },
                    new()
                    {
                        Key = "Nursery", Area = MapArea.Bedroom, Rect = R(49.5f, 55f, -10.5f, -5f), Height = 3f, Loot = 3, Tint = Neon, Lamps = new[] { (52.4f, -7.8f, 0.4f) },
                        A = new[] { "wardrobe s 52.4", "drawer3 e -9.3", "us_crib e -7.6", "spots s 50.4", "rocking s 51.2" },
                        B = new[] { "us_crib s 53.4", "wardrobe e -8", "rocking e -6", "spots s 50.4" },
                    },
                    new()
                    {
                        Key = "Forecourt", Area = MapArea.Storage, Rect = R(44f, 52f, 1f, 9f), Height = 7f, Loot = 2, Tint = Moon, Sky = true, Lamps = new[] { (48f, 5f, 0.8f) },
                        A = new[] { "us_vacuum w 4", "us_vacuum w 6", "@car 48.4 5.2 0", "wheelie_bin w 2", "spots e 4.4" },
                        B = new[] { "@us_pickup 48 5 90", "spots e 3.9", "us_icebox w 3", "us_grill n 45", "us_vacuum w 7.5" },
                    },
                    new()
                    {
                        Key = "Wash", Area = MapArea.Utility, Rect = R(52f, 57f, 1f, 13f), Height = 3.8f, Loot = 2, Tint = Aqua, Lamps = new[] { (54.4f, 3.4f, 1f), (54.4f, 10.4f, 0.5f) }, Holes = new[] { R(54.8f, 57f, 7.8f, 10.2f) },
                        A = new[] { "us_brush w 5", "us_brush e 2.6", "steam_pipe e 12", "barrel n 56", "spots n 53" },
                        B = new[] { "steam_pipe e 4.1", "us_brush w 5.4", "us_brush n 55.6", "spots n 53", "drum_blue e 2" },
                    },
                    new()
                    {
                        Key = "Machine", Area = MapArea.Utility, Rect = R(57f, 61.5f, 3f, 7.5f), Height = 3f, Loot = 2, Tint = Exit, Lamps = new[] { (59.4f, 5.4f, 1f) },
                        A = new[] { "spot s 59", "compressor e 4.1", "switch_cabinet n 59.4", "spots e 5.4" },
                        B = new[] { "spot e 5.4", "compressor n 60.4", "switch_cabinet s 59.4", "spots e 4.1" },
                    },
                    new()
                    {
                        Key = "Till", Area = MapArea.Office, Rect = R(46f, 52f, 9f, 15f), Height = 3f, Loot = 2, Lamps = new[] { (49.2f, 12f, 0.5f) },
                        A = new[] { "register_counter n 48", "filing n 50.6", "desk n 49.6", "spots s 51", "us_icebox s 47" },
                        B = new[] { "desk_corner n 50.6", "spots s 51.2", "us_popcorn n 48.6", "bookcase_low s 47", "filing n 47.5" },
                    },
                    new()
                    {
                        Key = "Walk", Area = MapArea.Hall, Rect = R(40f, 46f, 13f, 15f), Height = 4.6f, Corridor = true, Lamps = new[] { (43f, 14f, 0.4f) },
                        A = Bare,
                        B = Bare,
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Drive", B = "?", X = 38f, Z = -1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Drive", B = "CarPort", X = 44f, Z = -1f, Along = true, Width = 2f, Open = true },
                    new() { A = "CarPort", B = "Nook", X = 46.6f, Z = -5f },
                    new() { A = "CarPort", B = "Family", X = 50f, Z = -1.4f, Along = true },
                    new() { A = "Nook", B = "Nursery", X = 49.5f, Z = -7.6f, Along = true },
                    new() { A = "Family", B = "Nursery", X = 52.4f, Z = -5f },
                    new() { A = "CarPort", B = "Forecourt", X = 46.6f, Z = 1f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Family", B = "Wash", X = 54.4f, Z = 1f },
                    new() { A = "Forecourt", B = "Wash", X = 52f, Z = 7.4f, Along = true, Width = 2f, Open = true },
                    new() { A = "Forecourt", B = "Wash", X = 52f, Z = 2.6f, Along = true },
                    new() { A = "Wash", B = "Machine", X = 57f, Z = 5.4f, Along = true, Width = 2f },
                    new() { A = "Forecourt", B = "Till", X = 49f, Z = 9f },
                    new() { A = "Till", B = "Wash", X = 52f, Z = 11f, Along = true },
                    new() { A = "Till", B = "Walk", X = 46f, Z = 14f, Along = true, Width = 2f, Open = true },
                    new() { A = "Walk", B = "?", X = 40f, Z = 14f, Along = true, Width = 2f, Open = true },
                },
                Climbs = new Climb[]
                {
                    new() { Key = "Drive", X0 = 38f, Z0 = -1f, X1 = 44f, Z1 = -1f, Rise = -Down },
                    new() { Key = "Walk", X0 = 46f, Z0 = 14f, X1 = 40f, Z1 = 14f, Rise = Up },
                },
                Vault = "Machine",
            },
        };

        internal static readonly Drawing Drawing = new()
        {
            Country = MapCountry.Usa, Rooms = Rooms, Ways = Ways, Fronts = Fronts, Homes = Homes, Cellars = Cellars, Annexes = new[] { AnnexA },
            Climbs = new Climb[]
            {
                new() { Key = "Garage", X0 = 19.2f, Z0 = 12f, X1 = 24f, Z1 = 12f, Rise = Up, Free = true },
                new() { Key = "StairNorth", X0 = 16f, Z0 = 13f, X1 = 16f, Z1 = 18f, Rise = Up },
                new() { Key = "Ramp", X0 = 18.1f, Z0 = -1.4f, X1 = 18.1f, Z1 = 4f, Rise = -Down, Free = true },
                new() { Key = "FireStair", X0 = 37f, Z0 = 3f, X1 = 37f, Z1 = 13f, Rise = Up - Down },
                new() { Key = "WayOut", X0 = 14f, Z0 = -7f, X1 = 14f, Z1 = 1f, Rise = -Down },
            },
            Overlooks = new[] { ("Garage", "Catwalk") },
        };
    }
}
