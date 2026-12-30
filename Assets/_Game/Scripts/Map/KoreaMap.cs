using UnityEngine;
using static CoOpHorror.Map.DrawnMap;

namespace CoOpHorror.Map
{
    // The first map drawn by hand (2026-12-29, Docs/MAP_GENERATION.md "Drawn maps"): a Korean block with shops on the
    // ground floor, a flat half a storey up behind them and a basement half a storey down. One main way (lobby,
    // corridor, hall) with the rooms as branches off it, doorways that do not line up, and a back door out of the
    // basement that only opens from inside.
    // How the drawing is read: DrawnMap.
    internal static class KoreaMap
    {
        private static readonly Color Amber = new(1f, 0.62f, 0.28f), Neon = new(1f, 0.25f, 0.75f), Exit = new(0.3f, 1f, 0.55f), Ember = new(1f, 0.42f, 0.2f), Screen = new(0.42f, 0.6f, 1f), Moon = new(0.55f, 0.72f, 1f);

        // The rooms every seed has: the hall and what climbs or drops out of it, and the laundry with the way out of the basement.
        private static readonly Draft[] Rooms =
        {
            new()
            {
                Key = "Laundry", Area = MapArea.Utility, Rect = R(15f, 20f, 2.5f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (17.5f, 5.2f, 0.4f) },
                A = new[] { "washer s 15.7", "washer s 16.5", "dryer s 17.3", "washer_stack n 18.5", "bath_sink n 16.6", "steel_shelf_narrow n 17.5", "steam_pipe e 6.4", "@table 17.3 5.2 0" },
                B = new[] { "washer_stack n 16.9", "washer n 17.7", "washer n 18.5", "dryer n 19.3", "steam_pipe e 6", "bath_sink s 17.2", "pg_clothes_rack s 15.9", "@table 17.6 4.9 0" },
            },
            new()
            {
                Key = "Hall", Area = MapArea.Hall, Rect = R(15f, 23f, 9.5f, 18f), Height = 6.5f, Loot = 1, Tint = Amber, Lamps = new[] { (17.8f, 15f, 1f), (21.9f, 12.4f, 1f) }, Cores = new[] { R(19.3f, 20.7f, 12.5f, 13.9f) },
                A = new[] { "@vending 20 12.1 180", "@payphone_stand 20 14.2 0", "supply e 16.6", "street_bench e 11.7", "bench n 20.4", "plant_big s 22.1" },
                B = new[] { "@vending 20 12.1 180", "@cash_machine 20 14.21 0", "supply e 16.6", "pg_leather_bench e 11.2", "pg_sideboard n 20.4", "spots s 21.4", "coat_stand s 22.4" },
            },
            new()
            {
                Key = "BackStairs", Area = MapArea.Hall, Rect = R(12f, 14f, 15.5f, 20.5f), Height = 4.6f, Corridor = true, Lamps = new[] { (13f, 18f, 0.5f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "Down", Area = MapArea.Hall, Rect = R(23f, 28f, 13f, 15f), Floor = Down, Height = 4.5f, Corridor = true, Tint = Ember, Lamps = new[] { (25.5f, 14f, 1f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "WayOut", Area = MapArea.Hall, Rect = R(20f, 28f, 3f, 5f), Floor = Down, Height = 4.5f, Corridor = true, Tint = Exit, Lamps = new[] { (22f, 4f, 1f) }, A = Bare, B = Bare,
            },
        };

        private static readonly Way[] Ways =
        {
            new() { A = "Hall", B = "Gallery", X = 16.1f, Z = 18f, Width = 1.8f, Open = true },
            new() { A = "Hall", B = "Down", X = 23f, Z = 14f, Along = true, Width = 2f },
            new() { A = "Laundry", B = "WayOut", X = 20f, Z = 4f, Along = true, Width = 2f, Swing = 1, Bolt = "WayOut" },
        };

        // The shops on the ground floor, the home upstairs and the basement: three of each, and a seed takes one (2026-12-29, 우성: the
        // same bones every run). They meet in the same places: the ship's door, the west side of the hall and the foot of the back
        // stairs for the shops, the back stairs and the gallery for the home, the two slopes for the basement.
        private static readonly Wing[] Fronts =
        {
            // the corridor runs along the middle: shop to the north, diner to the south
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 10f, 1f) },
                        A = new[] { "pg_leather_bench n 2.6", "plant s 2.2" },
                        B = new[] { "street_bench n 2.7", "trash s 2.2" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(5f, 18.5f, 7.5f, 9.5f), Height = 3.2f, Corridor = true, Lamps = new[] { (8.3f, 8.5f, 1f), (14f, 8.5f, 0.4f) },
                        A = new[] { "payphone_stand e 7.98" }, B = new[] { "payphone_stand e 7.98" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 3f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 5f, 0.5f) },
                        A = new[] { "office_desk w 4.9", "@pg_mesh_chair 1.6 4.9 270", "pg_file_cabinet s 1.6", "wardrobe s 3.1", "safe w 6.9" },
                        B = new[] { "desk w 4.9", "@chair_desk 1.45 4.9 270", "lockers s 2.2", "wardrobe s 4", "bookcase_low e 5" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 12f, 9.5f, 15.5f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.3f, 12.05f, 0.75f) },
                        A = new[] { "@konbini_shelf 8.2 12.95 0", "@konbini_shelf 8.2 11.2 180", "register_counter w 13.4", "pantry_shelf n 7.5", "fridge n 9.6", "milk_crates n 10.5", "cash_machine e 11.8" },
                        B = new[] { "@konbini_shelf 7.6 12.95 270", "@konbini_shelf 9.6 12.95 90", "register_counter w 13.4", "shelf_large n 8.6", "pantry_shelf n 6.4", "fridge e 12.3", "wet_floor n 10.6" },
                        C = new[] { "@konbini_shelf 8.2 12.5 90", "@konbini_shelf 10 12.8 90", "register_counter n 6.2", "fridge n 8", "pantry_shelf w 13.4", "cash_machine e 11.8", "milk_crates n 9" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(12f, 15f, 9.5f, 15.5f), Height = 3.2f, Loot = 1, Lamps = new[] { (13.5f, 12.4f, 0.3f) },
                        A = new[] { "steel_shelf w 11", "steel_shelf w 12.05", "cardboard_boxes s 13.2", "pg_steel_shelf e 13.1", "hand_truck e 14.2" },
                        B = new[] { "pg_blue_rack w 11.7", "pg_pallet_boxes e 13.2", "milk_crates s 12.6", "pg_totes_blue s 13.25" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 11f, 2f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (8f, 4.7f, 0.5f) },
                        A = new[] { "@round_table_set 6.5 3.5 0", "@round_table_set 9.6 5.85 0", "register_counter s 9.1", "fridge_small s 8.1", "trash e 4.4" },
                        B = new[] { "@pg_snack_table 6.3 3.5 0", "@pg_snack_table 8.3 3.5 0", "@pg_snack_table 9.9 5.9 0", "chalkboard n 9" },
                        C = new[] { "diner_counter e 5.6", "@pg_snack_table 6.2 3.6 0", "@round_table_set 8.4 4.3 0", "fridge_small s 9.2", "trash w 2.6" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(11f, 15f, 2f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (13f, 4.6f, 0.4f) },
                        A = new[] { "counter_sink s 12.95", "counter_upper s 14.06", "stove e 4.4", "fridge w 5", "counter_upper w 6.1", "trash e 3.4" },
                        B = new[] { "stove s 12.95", "counter_sink s 14.06", "fridge e 4.4", "counter_upper w 5.1", "counter_upper w 6.22", "pg_bin_full e 3.4" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Main", X = 5f, Z = 8.5f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Lobby", B = "Shop", X = 5f, Z = 11.5f, Along = true },
                    new() { A = "Office", B = "Lobby", X = 3.6f, Z = 7.5f },
                    new() { A = "Main", B = "Shop", X = 10f, Z = 9.5f, Width = 2f, Swing = 0.5 },
                    new() { A = "Diner", B = "Main", X = 7f, Z = 7.5f, Width = 2f },
                    new() { A = "Diner", B = "Kitchen", X = 11f, Z = 3.3f, Along = true },
                    new() { A = "Kitchen", B = "Main", X = 13.5f, Z = 7.5f },
                    new() { A = "Kitchen", B = "Laundry", X = 15f, Z = 6f, Along = true },
                    new() { A = "Main", B = "Hall", X = 17.3f, Z = 9.5f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Shop", B = "Stock", X = 12f, Z = 14.5f, Along = true },
                    new() { A = "Stock", B = "Hall", X = 15f, Z = 11.2f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Stock", B = "BackStairs", X = 13f, Z = 15.5f },
                },
                Side = new() { A = "Office", B = "Diner", X = 5f, Z = 6.3f, Along = true },
                Peep = new() { A = "Diner", B = "Main", X = 9.5f, Z = 7.5f },
            },
            // the shop is at the back behind the corridor, which turns a corner round a stub of wall before the hall
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 10f, 1f) },
                        A = new[] { "pg_leather_bench s 2.6", "plant n 1.5" },
                        B = new[] { "street_bench s 2.7", "trash n 1.5" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(5f, 11f, 10.5f, 12.5f), Height = 3.2f, Lamps = new[] { (8f, 11.5f, 1f) }, Corridor = true,
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Bend", Area = MapArea.Hall, Rect = R(11f, 15f, 8.5f, 12.5f), Height = 3.2f, Lamps = new[] { (13.6f, 10f, 0.5f) }, Corridor = true, Cores = new[] { R(12.6f, 13.1f, 11.2f, 12.5f) },
                        A = new[] { "plant s 14.4" },
                        B = new[] { "trash s 14.4" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 12.5f, 16.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 14.6f, 0.5f) },
                        A = new[] { "office_desk w 14.9", "@pg_mesh_chair 1.6 14.9 270", "pg_file_cabinet n 1.4", "wardrobe n 3", "safe w 13.1" },
                        B = new[] { "desk w 14.9", "@chair_desk 1.45 14.9 270", "lockers s 1.35", "wardrobe n 3", "bookcase_low n 1.4" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 12f, 12.5f, 18f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.3f, 15.3f, 0.75f) },
                        A = new[] { "@konbini_shelf 8.8 16.2 0", "@konbini_shelf 8.8 14.45 180", "register_counter s 10.2", "pantry_shelf n 6.4", "fridge n 8.5", "milk_crates n 10", "cash_machine e 16.6" },
                        B = new[] { "@konbini_shelf 8.3 15.6 270", "@konbini_shelf 10.3 15.6 90", "register_counter s 10.2", "pantry_shelf n 6.4", "fridge e 17", "wet_floor n 9" },
                        C = new[] { "@konbini_shelf 8.6 15.4 0", "register_counter w 17", "fridge n 9.6", "pantry_shelf n 7.8", "cash_machine e 16.4", "milk_crates s 10.6" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(12f, 15f, 12.5f, 15.5f), Height = 3.2f, Loot = 1, Lamps = new[] { (13.5f, 14f, 0.3f) },
                        A = new[] { "steel_shelf e 14.35" },
                        B = new[] { "pg_steel_shelf e 14.55" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 11f, 4.5f, 10.5f), Height = 3f, Loot = 1, Lamps = new[] { (8f, 7.2f, 0.5f) },
                        A = new[] { "@round_table_set 6.5 6 0", "@round_table_set 9.6 8.2 0", "register_counter s 9.1", "fridge_small s 8.1", "trash e 6.92" },
                        B = new[] { "@pg_snack_table 6.3 6 0", "@pg_snack_table 8.3 6 0", "@pg_snack_table 9.8 8.3 0", "chalkboard n 10.2" },
                        C = new[] { "diner_counter e 8.1", "@pg_snack_table 6.3 5.9 0", "@round_table_set 8.4 8.1 0", "fridge_small s 9.2" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(11f, 15f, 2.5f, 8.5f), Height = 3f, Loot = 1, Lamps = new[] { (13f, 5.4f, 0.4f) },
                        A = new[] { "counter_sink s 12.95", "counter_upper s 14.06", "stove e 4.4", "fridge w 4.2", "counter_upper w 7.2", "trash w 3.1" },
                        B = new[] { "stove s 12.95", "counter_sink s 14.06", "fridge e 4.4", "counter_upper w 3.9", "counter_upper w 7.2", "pg_bin_full w 3" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Office", X = 3.4f, Z = 12.5f },
                    new() { A = "Lobby", B = "Main", X = 5f, Z = 11.5f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Lobby", B = "Diner", X = 5f, Z = 8.7f, Along = true },
                    new() { A = "Main", B = "Bend", X = 11f, Z = 11.3f, Along = true },
                    new() { A = "Main", B = "Shop", X = 7.5f, Z = 12.5f, Width = 2f },
                    new() { A = "Diner", B = "Main", X = 8f, Z = 10.5f, Width = 2f, Swing = 0.5, Double = true },
                    new() { A = "Diner", B = "Kitchen", X = 11f, Z = 5.8f, Along = true },
                    new() { A = "Kitchen", B = "Bend", X = 12.9f, Z = 8.5f },
                    new() { A = "Kitchen", B = "Laundry", X = 15f, Z = 6f, Along = true },
                    new() { A = "Office", B = "Shop", X = 5f, Z = 15f, Along = true },
                    new() { A = "Shop", B = "Stock", X = 12f, Z = 14f, Along = true },
                    new() { A = "Bend", B = "Stock", X = 13.9f, Z = 12.5f },
                    new() { A = "Stock", B = "BackStairs", X = 13f, Z = 15.5f },
                    new() { A = "Bend", B = "Hall", X = 15f, Z = 11.2f, Along = true, Width = 2f, Swing = 1, Double = true },
                },
                Peep = new() { A = "Diner", B = "Main", X = 10.4f, Z = 10.5f },
            },
            // the diner takes the front and its kitchen the back; the shop is south of the corridor, next to the laundry
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 10f, 1f) },
                        A = new[] { "pg_leather_bench n 2.6", "plant s 2.2" },
                        B = new[] { "street_bench n 2.7", "trash s 2.2" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(5f, 12f, 7.5f, 9.5f), Height = 3.2f, Lamps = new[] { (8.3f, 8.5f, 1f) }, Corridor = true,
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Bend", Area = MapArea.Hall, Rect = R(12f, 15f, 7.5f, 15.5f), Height = 3.2f, Lamps = new[] { (13.5f, 9.5f, 0.4f), (13.5f, 13.4f, 0.8f) }, Corridor = true,
                        A = new[] { "payphone_stand e 14" },
                        B = new[] { "street_bench e 13.9" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 3f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 5f, 0.5f) },
                        A = new[] { "office_desk w 4.9", "@pg_mesh_chair 1.6 4.9 270", "pg_file_cabinet s 1.6", "wardrobe s 3.1", "safe w 6.9" },
                        B = new[] { "desk w 4.9", "@chair_desk 1.45 4.9 270", "lockers s 2.2", "wardrobe s 4" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 12f, 1.5f, 7.5f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.3f, 4.6f, 0.75f) },
                        A = new[] { "@konbini_shelf 8.4 4.9 0", "@konbini_shelf 8.4 3.15 180", "register_counter e 5.9", "pantry_shelf s 6.6", "fridge s 8.7", "milk_crates s 10", "cash_machine w 2.6" },
                        B = new[] { "@konbini_shelf 7.4 4.2 270", "@konbini_shelf 9.4 4.2 90", "register_counter e 5.9", "pantry_shelf w 2.9", "shelf_large s 8.4", "fridge s 10.9" },
                        C = new[] { "@konbini_shelf 8.4 4.4 0", "register_counter s 6.4", "fridge s 8.4", "pantry_shelf e 5.9", "cash_machine n 11", "milk_crates s 10.2" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(12f, 15f, 2.5f, 7.5f), Height = 3.2f, Loot = 1, Lamps = new[] { (13.5f, 4.8f, 0.3f) },
                        A = new[] { "steel_shelf w 5.1", "pg_steel_shelf e 4.2", "pg_baggage_cart s 14" },
                        B = new[] { "pg_steel_shelf w 5.3", "pg_pallet_boxes e 3.9", "milk_crates s 13.5" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 12f, 9.5f, 15.5f), Height = 3.2f, Loot = 1, Lamps = new[] { (8.3f, 12.4f, 0.5f) },
                        A = new[] { "@round_table_set 7.4 12.6 0", "@round_table_set 9.6 12.4 0", "register_counter s 7.4", "fridge_small n 8.9", "trash n 5.5" },
                        B = new[] { "@pg_snack_table 7.2 13.2 0", "@pg_snack_table 9.4 13.2 0", "@pg_snack_table 7.6 11 0", "chalkboard n 9" },
                        C = new[] { "diner_counter s 7.2", "@pg_snack_table 7.3 13 0", "@round_table_set 9.5 12.6 0", "fridge_small n 8.9", "trash n 5.5" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(6f, 12f, 15.5f, 19.5f), Height = 3f, Loot = 1, Lamps = new[] { (9f, 17.4f, 0.4f) },
                        A = new[] { "stove n 7.4", "counter_sink n 8.5", "counter_upper n 9.61", "counter_upper n 10.72", "fridge w 18", "trash e 17.2" },
                        B = new[] { "stove n 8.5", "counter_sink n 9.61", "counter_upper n 7.39", "fridge e 18.4", "counter_upper w 17.6", "pg_bin_full n 10.6" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Office", B = "Lobby", X = 3.6f, Z = 7.5f },
                    new() { A = "Lobby", B = "Main", X = 5f, Z = 8.5f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Lobby", B = "Diner", X = 5f, Z = 11.5f, Along = true },
                    new() { A = "Office", B = "Shop", X = 5f, Z = 5.4f, Along = true },
                    new() { A = "Main", B = "Shop", X = 8.5f, Z = 7.5f, Width = 2f, Swing = 1 },
                    new() { A = "Main", B = "Diner", X = 10f, Z = 9.5f, Width = 2f },
                    new() { A = "Main", B = "Bend", X = 12f, Z = 8.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Shop", B = "Stock", X = 12f, Z = 3.5f, Along = true },
                    new() { A = "Stock", B = "Bend", X = 13.5f, Z = 7.5f, Width = 2f, Swing = 1 },
                    new() { A = "Stock", B = "Laundry", X = 15f, Z = 6f, Along = true },
                    new() { A = "Diner", B = "Bend", X = 12f, Z = 13.5f, Along = true },
                    new() { A = "Diner", B = "Kitchen", X = 7f, Z = 15.5f },
                    new() { A = "Diner", B = "Kitchen", X = 10.8f, Z = 15.5f },
                    new() { A = "Bend", B = "BackStairs", X = 13f, Z = 15.5f },
                    new() { A = "Bend", B = "Hall", X = 15f, Z = 11.2f, Along = true, Width = 2f, Swing = 1, Double = true },
                },
                Peep = new() { A = "Main", B = "Shop", X = 6.6f, Z = 7.5f },
            },
        };

        private static readonly Wing[] Homes =
        {
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Gallery", Area = MapArea.Hall, Rect = R(15f, 23f, 18f, 20.5f), Floor = Up, Height = 4.7f, Lamps = new[] { (20f, 19.25f, 0.35f) },
                        A = new[] { "pg_storage_bench n 20.2", "pg_planter n 16.4", "suitcase e 18.7" },
                        B = new[] { "pg_shoe_cabinet n 20.2", "coat_rack n 16.4", "bin_green e 18.7" },
                    },
                    new()
                    {
                        Key = "Living", Area = MapArea.Living, Rect = R(14f, 20f, 20.5f, 26f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (17f, 23.2f, 0.5f) },
                        A = new[] { "tv_sideboard n 17", "@sofa 17 22.5 0", "@low_table_set 17 24.2 90", "wardrobe w 21.6", "bookshelf_qh e 21.4", "spots e 25.2", "side_table n 18.6" },
                        B = new[] { "tv_cabinet e 23.7", "@pg_leather_sofa 16.2 23.7 90", "@low_table_set 17.75 23.7 0", "wardrobe w 21.6", "bookcase_wide n 17.8", "spots n 16.2", "lamp_floor e 21.6" },
                    },
                    new()
                    {
                        Key = "Master", Area = MapArea.Bedroom, Rect = R(8.5f, 14f, 20.5f, 25f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (11.8f, 22.6f, 0.3f) },
                        A = new[] { "bed_double w 22.8", "nightstand w 21.35", "nightstand w 24.3", "jangnong n 11.9", "laptop_desk s 11.4", "pg_walnut_bookcase e 22.6" },
                        B = new[] { "bed_single w 21.6", "bed_single w 23.9", "nightstand_wood w 22.75", "pg_curtain_hanger n 11.9", "laptop_desk s 11.6", "pg_pipe_shelf e 22.6" },
                    },
                    new()
                    {
                        Key = "Kids", Area = MapArea.Bedroom, Rect = R(20f, 24f, 20.5f, 25f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (22f, 22.8f, 0.3f) },
                        A = new[] { "bed_single n 20.85", "nightstand_wood n 21.75", "desk n 22.95", "jangnong w 21.6", "bookcase_low e 23.2" },
                        B = new[] { "pg_folding_cot n 20.75", "side_table n 21.55", "laptop_desk n 22.6", "dresser5 w 21.65", "bookcase_low e 23.2" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(24f, 26.5f, 20.5f, 23f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (25.3f, 21.75f, 0.4f) },
                        A = new[] { "toilet e 22.4", "bath_sink e 21.7", "bath_cabinet s 25.5" },
                        B = new[] { "toilet e 21.1", "pg_wall_basin e 21.9", "bath_cabinet n 25.5" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "BackStairs", B = "Master", X = 13f, Z = 20.5f },
                    new() { A = "Gallery", B = "Living", X = 18f, Z = 20.5f, Width = 2f, Swing = 1 },
                    new() { A = "Gallery", B = "Kids", X = 21.9f, Z = 20.5f },
                    new() { A = "Master", B = "Living", X = 14f, Z = 24f, Along = true },
                    new() { A = "Kids", B = "Bath", X = 24f, Z = 21.75f, Along = true },
                },
                Hole = new() { A = "Living", B = "Kids", X = 20f, Z = 21.8f, Along = true }, Breaks = false,
            },
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Gallery", Area = MapArea.Hall, Rect = R(15f, 23f, 18f, 20.5f), Floor = Up, Height = 4.7f, Lamps = new[] { (20f, 19.25f, 0.35f) },
                        A = new[] { "pg_storage_bench n 18.3", "plant n 21.8", "suitcase e 18.7" },
                        B = new[] { "pg_shoe_cabinet n 18.3", "coat_rack n 22", "pg_wheelie_bin e 18.7" },
                    },
                    new()
                    {
                        Key = "Kids", Area = MapArea.Bedroom, Rect = R(14f, 18f, 20.5f, 24.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (16f, 22.6f, 0.3f) },
                        A = new[] { "bed_single n 16.06", "nightstand n 15.23", "laptop_desk w 23.6", "bookcase_low s 14.7", "pg_plant_ivy s 17.4" },
                        B = new[] { "bed_bunk n 15.8", "bookshelf_qh w 23.6", "trash s 17.4" },
                    },
                    new()
                    {
                        Key = "Living", Area = MapArea.Living, Rect = R(18f, 24f, 20.5f, 26f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (21f, 23.2f, 0.5f) }, Cores = new[] { R(22.9f, 24f, 24.9f, 26f) },
                        A = new[] { "tv_sideboard n 20.75", "@sofa 20.75 22.9 0", "@low_table_set 20.75 24.3 90", "wardrobe w 24.93", "bookshelf_qh e 24", "spots s 21.95", "lamp_floor s 23.5", "side_table s 18.7" },
                        B = new[] { "jangnong n 21", "wardrobe w 24.93", "@low_table_set 21.2 23.4 90", "tv_cabinet s 22.4", "spots n 22.35", "bookcase_low e 24", "side_table s 18.7" },
                    },
                    new()
                    {
                        Key = "Master", Area = MapArea.Bedroom, Rect = R(8.5f, 14f, 20.5f, 25.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (11.6f, 22.6f, 0.3f) },
                        A = new[] { "bed_double w 23", "nightstand w 21.8", "nightstand w 24.2", "wardrobe n 12.9", "jangnong n 11.1", "drawer3 s 10.5", "spots e 23.6" },
                        B = new[] { "bed_king n 10.3", "side_table n 9.1", "side_table n 11.5", "wardrobe n 12.9", "laptop_desk w 21.9", "pg_pipe_shelf e 23.6", "dresser5 s 10.6" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(24f, 26.5f, 21f, 23.5f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (25.3f, 22.2f, 0.4f) },
                        A = new[] { "toilet e 21.7", "bath_sink e 22.5", "bath_cabinet e 23.05" },
                        B = new[] { "bath_sink e 21.5", "toilet e 22.3", "bath_cabinet e 23" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "BackStairs", B = "Master", X = 13f, Z = 20.5f },
                    new() { A = "Gallery", B = "Kids", X = 16.2f, Z = 20.5f },
                    new() { A = "Gallery", B = "Living", X = 20.4f, Z = 20.5f, Width = 2f, Swing = 1 },
                    new() { A = "Master", B = "Kids", X = 14f, Z = 22f, Along = true },
                    new() { A = "Kids", B = "Living", X = 18f, Z = 23.3f, Along = true },
                    new() { A = "Living", B = "Bath", X = 24f, Z = 22.2f, Along = true },
                },
            },
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Gallery", Area = MapArea.Hall, Rect = R(15f, 23f, 18f, 20.5f), Floor = Up, Height = 4.7f, Lamps = new[] { (20f, 19.25f, 0.35f) },
                        A = new[] { "coat_rack n 17.5", "pg_planter n 20.4", "suitcase e 18.7" },
                        B = new[] { "pg_shoe_cabinet n 20.5", "floor_vase n 17.5", "bin_green e 18.7" },
                    },
                    new()
                    {
                        Key = "Living", Area = MapArea.Living, Rect = R(10f, 17f, 20.5f, 26f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (13f, 22.9f, 0.5f) }, Cores = new[] { R(14.3f, 14.5f, 20.5f, 22.9f) },
                        A = new[] { "tv_sideboard w 23", "@sofa 12.65 23.3 270", "@low_table_set 11.42 23 0", "wardrobe n 14.7", "jangnong n 12.5", "spots n 10.7", "bookcase_low s 11.2" },
                        B = new[] { "jangnong w 22.6", "@sofa 12.1 22.9 0", "@low_table_set 12.25 24.3 90", "tv_cabinet n 12.9", "wardrobe n 14.7", "spots s 11.2", "bookshelf_qh n 10.8" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(17f, 21f, 20.5f, 23f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (19f, 21.8f, 0.4f) },
                        A = new[] { "bathtub n 18.2", "bath_sink n 19.5", "toilet e 22.4", "bath_cabinet s 20.4" },
                        B = new[] { "shower e 22.2", "toilet n 18.9", "bath_sink n 17.9", "bath_cabinet s 17.6" },
                    },
                    new()
                    {
                        Key = "Kids", Area = MapArea.Bedroom, Rect = R(17f, 21f, 23f, 27f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (19f, 25f, 0.3f) },
                        A = new[] { "@bed_single 18.3 26.2 90", "laptop_desk s 18.9", "bookcase_low n 20.2" },
                        B = new[] { "@bed_iron 18.25 26.25 90", "laptop_desk s 18.9", "bookcase_low n 20.2" },
                    },
                    new()
                    {
                        Key = "Master", Area = MapArea.Bedroom, Rect = R(21f, 26f, 20.5f, 27f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (23.2f, 23.4f, 0.3f) },
                        A = new[] { "bed_double e 23.5", "nightstand e 22.3", "nightstand e 24.7", "wardrobe n 23.4", "bookcase_low n 24.9", "pg_pipe_shelf w 23.2", "laptop_desk s 24.3" },
                        B = new[] { "bed_king n 24.4", "side_table n 23.1", "wardrobe e 22.4", "pg_pipe_shelf w 23.2", "laptop_desk s 23.9" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "BackStairs", B = "Living", X = 13f, Z = 20.5f },
                    new() { A = "Gallery", B = "Living", X = 16.1f, Z = 20.5f },
                    new() { A = "Gallery", B = "Bath", X = 19f, Z = 20.5f },
                    new() { A = "Gallery", B = "Master", X = 22f, Z = 20.5f, Width = 2f, Swing = 1 },
                    new() { A = "Living", B = "Kids", X = 17f, Z = 24.3f, Along = true },
                    new() { A = "Kids", B = "Master", X = 21f, Z = 24.6f, Along = true },
                },
            },
        };

        private static readonly Wing[] Cellars =
        {
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(28f, 30f, 3f, 9f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (29f, 6f, 0.4f) }, A = new[] { "steam_pipe e 5.8" }, B = new[] { "steam_pipe e 6.9" },
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(28f, 30f, 9f, 15f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (29f, 12f, 0.5f) }, A = Bare, B = Bare,
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(23f, 28f, 10f, 13f), Floor = Down, Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (25.6f, 11.5f, 0.6f) },
                        A = new[] { "spot w 11.5", "switch_cabinet n 25.2", "drum_red n 26.4", "steel_shelf s 24.5", "lpg s 26.1" },
                        B = new[] { "spot w 11.5", "compressor n 25.4", "jerrycans n 26.7", "steel_shelf s 24.5", "barrel_stove s 26" },
                    },
                    new()
                    {
                        Key = "Repair", Area = MapArea.Workshop, Rect = R(23f, 28f, 5f, 10f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (25.6f, 7.4f, 0.4f) },
                        A = new[] { "repair_bench w 6.1", "repair_bench w 7.3", "vice_bench w 8.65", "@cross_table 25.7 7.4 90", "pg_red_cabinet s 25.3", "steel_shelf e 5.75", "pg_tool_cabinet n 25.4" },
                        B = new[] { "office_desk n 24.25", "repair_bench n 26.1", "pg_steel_shelf w 6.5", "@cross_table 25.7 7.2 0", "vice_bench s 25.3", "tool_chest s 26.9" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(30f, 36f, 9f, 15f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (31.2f, 13.9f, 0.5f) },
                        A = new[] { "@pg_blue_rack 32.9 11.7 180", "@pg_blue_rack 32.9 12.35 0", "pg_pallet_boxes e 12", "onggi n 34.6", "spot s 31.92", "wardrobe w 12.9" },
                        B = new[] { "@forklift 32.3 12 0", "pg_steel_shelf e 11.2", "cable_drum e 13.8", "spot s 31.92", "wardrobe w 12.9", "pg_tilt_truck n 33.8" },
                    },
                    new()
                    {
                        Key = "Karaoke", Area = MapArea.Living, Rect = R(30f, 35f, 3.5f, 9f), Floor = Down, Height = 3f, Loot = 5, Tint = Neon, Lamps = new[] { (32.6f, 6.2f, 1f) },
                        A = new[] { "tv_sideboard w 6.1", "couch_qh s 32.5", "pg_leather_sofa e 5.2", "@coffee_table_round 32.7 6 0", "spot n 31.3", "spots e 7", "side_table s 31", "side_table s 34" },
                        B = new[] { "tv_sideboard w 6.1", "sofa s 32.4", "couch_qh e 5.3", "@coffee_table_round 32.6 5.9 0", "spot n 31.3", "spots e 7.2", "side_table s 31" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(27f, 33f, 15f, 20.5f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (30f, 17.6f, 0.4f) },
                        A = new[] { "office_desk n 28.6", "office_desk n 30.8", "@chair_desk 28.6 19 0", "@chair_desk 30.8 19 0", "wardrobe w 17.4", "bookcase_doors e 18.2", "pg_file_cabinet e 17", "spots e 19.7" },
                        B = new[] { "@long_table 30 18.2 0", "wardrobe n 28.6", "bookcase_wide n 30.6", "spots n 32.3", "filing w 17", "pg_folding_chairs w 18", "desk e 18" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Under", B = "Under2", X = 29f, Z = 9f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Down", B = "Under2", X = 28f, Z = 14f, Along = true, Width = 2f, Open = true },
                    new() { A = "WayOut", B = "Under", X = 28f, Z = 4f, Along = true, Width = 2f, Open = true },
                    new() { A = "Boiler", B = "Under2", X = 28f, Z = 11.5f, Along = true },
                    new() { A = "Repair", B = "Under", X = 28f, Z = 7.2f, Along = true },
                    new() { A = "Under2", B = "Warehouse", X = 30f, Z = 10.6f, Along = true, Width = 2f },
                    new() { A = "Under2", B = "Lounge", X = 29f, Z = 15f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Karaoke", B = "Warehouse", X = 33.75f, Z = 9f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Warehouse", B = "Lounge", X = 31.8f, Z = 15f },
                },
                Hole = new() { A = "Repair", B = "Boiler", X = 26.4f, Z = 10f }, Breaks = true,
            },
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(28f, 30f, 3f, 12f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (29f, 8.6f, 0.4f) },
                        A = new[] { "steam_pipe w 8.8" },
                        B = new[] { "steam_pipe e 7.4" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(28f, 34f, 12f, 17f), Floor = Down, Height = 3.6f, Loot = 1, Tint = Ember, Lamps = new[] { (29.2f, 16f, 0.6f), (33f, 14.4f, 0.4f) }, Cores = new[] { R(30.4f, 31.8f, 13.7f, 15.3f) },
                        A = new[] { "steam_pipe n 29", "switch_cabinet n 33", "drum_red e 13.7", "pg_drums_blue e 14.6" },
                        B = new[] { "steam_pipe n 29", "enclosure e 14.5", "drum_blue e 13.7", "lpg n 33" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(28f, 34f, 17f, 21.5f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (31f, 19.2f, 0.4f) },
                        A = new[] { "office_desk n 29.6", "@chair_desk 29.6 20 0", "wardrobe e 20", "filing e 18.6", "bookcase_doors n 31.6", "couch_qh w 19", "spots s 33" },
                        B = new[] { "@long_table 31 19.5 0", "wardrobe e 20", "bookcase_wide n 31", "spots n 28.7", "pg_file_cabinet w 19", "bookcase_low e 18.1" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(23f, 28f, 5f, 13f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (26.6f, 8.9f, 0.5f) },
                        A = new[] { "@steel_shelf_wide 24.36 7.7 0", "@pg_blue_rack 24.36 10.2 0", "crate_military s 24.4", "spot n 23.9", "wardrobe n 25.7", "milk_crates e 8.9" },
                        B = new[] { "@forklift 25 8.6 0", "steel_shelf_wide n 24.6", "wardrobe s 24.2", "shelf_large w 10.9", "milk_crates e 8.9", "spots s 25.8" },
                    },
                    new()
                    {
                        Key = "Repair", Area = MapArea.Workshop, Rect = R(30f, 36f, 8f, 12f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (32.9f, 9.9f, 0.4f) },
                        A = new[] { "repair_bench s 32", "vice_bench e 10", "steel_shelf n 34.6", "repair_bench n 30.9", "filing s 30.6", "@cross_table 33.4 9.95 0" },
                        B = new[] { "office_desk e 10.25", "tool_chest n 30.9", "repair_bench s 32", "steel_shelf n 34.6", "pg_tool_cabinet s 30.7" },
                    },
                    new()
                    {
                        Key = "Karaoke", Area = MapArea.Living, Rect = R(30f, 36f, 3f, 8f), Floor = Down, Height = 3f, Loot = 5, Tint = Neon, Lamps = new[] { (32.6f, 5.6f, 1f) }, Cores = new[] { R(33.1f, 33.3f, 3f, 5.2f) },
                        A = new[] { "couch_qh s 31.8", "@coffee_table_round 32.1 5 0", "tv_sideboard n 32", "sofa e 4.5", "spot s 34.1", "spots e 6.3", "pg_bar_stool n 30.5" },
                        B = new[] { "sofa_corner s 31.9", "couch_qh e 4.6", "tv_sideboard n 32", "spot s 34.1", "spots e 6.3", "@coffee_table_round 32.2 5.7 0" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Down", B = "Boiler", X = 28f, Z = 14f, Along = true, Width = 2f, Open = true },
                    new() { A = "WayOut", B = "Under", X = 28f, Z = 4f, Along = true, Width = 2f, Open = true },
                    new() { A = "Under", B = "Boiler", X = 29f, Z = 12f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Warehouse", B = "Under", X = 28f, Z = 6.4f, Along = true },
                    new() { A = "Warehouse", B = "Under", X = 28f, Z = 10.2f, Along = true },
                    new() { A = "Under", B = "Repair", X = 30f, Z = 10f, Along = true },
                    new() { A = "Under", B = "Karaoke", X = 30f, Z = 5.65f, Along = true },
                    new() { A = "Karaoke", B = "Repair", X = 34.6f, Z = 8f },
                    new() { A = "Repair", B = "Boiler", X = 32.6f, Z = 12f },
                    new() { A = "Boiler", B = "Lounge", X = 30.6f, Z = 17f },
                },
            },
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(28f, 30f, 3f, 9f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (29f, 6f, 0.4f) }, A = Bare, B = Bare,
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(28f, 30f, 9f, 15f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (29f, 12f, 0.5f) }, A = new[] { "steam_pipe e 10.7" }, B = new[] { "steam_pipe e 13.6" },
                    },
                    new()
                    {
                        Key = "Karaoke", Area = MapArea.Living, Rect = R(23f, 28f, 8.5f, 13f), Floor = Down, Height = 3f, Loot = 5, Tint = Neon, Lamps = new[] { (25.4f, 10.8f, 1f) },
                        A = new[] { "tv_sideboard w 10.8", "couch_qh n 25.3", "sofa s 25.4", "@coffee_table_round 25.4 10.7 0", "spot n 27.1", "spots s 27.3", "pg_bar_stool n 23.6" },
                        B = new[] { "tv_sideboard s 25.2", "couch_qh n 25.4", "@coffee_table_round 25.4 10.7 0", "spot w 12.1", "spots s 27.3", "side_table n 27" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(23f, 28f, 5f, 8.5f), Floor = Down, Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (25.6f, 6.7f, 0.6f) },
                        A = new[] { "spot w 6.7", "switch_cabinet n 24.4", "drum_red n 27.3", "steel_shelf s 24.5", "lpg s 25.8" },
                        B = new[] { "spot w 6.7", "compressor n 24.4", "jerrycans n 27.2", "steel_shelf s 24.5", "barrel_stove s 25.8" },
                    },
                    new()
                    {
                        Key = "Repair", Area = MapArea.Workshop, Rect = R(30f, 35f, 9f, 15f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (32.6f, 12.4f, 0.4f) },
                        A = new[] { "repair_bench w 10.1", "vice_bench w 13.9", "repair_bench s 31.8", "steel_shelf e 11.6", "steel_shelf e 12.7", "@cross_table 32.5 12.1 90", "filing n 33.6" },
                        B = new[] { "office_desk e 12.2", "@chair_desk 33.5 12.2 90", "tool_chest w 14", "repair_bench s 31.6", "steel_shelf w 10", "pg_red_cabinet n 33.75" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(30f, 36f, 3f, 9f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (32f, 6.8f, 0.4f) }, Cores = new[] { R(32.9f, 33.1f, 3f, 5.4f) },
                        A = new[] { "office_desk s 31.6", "@pg_mesh_chair 31.6 4.6 180", "wardrobe e 4.4", "bookcase_doors n 31.4", "filing n 30.6", "spots s 34", "leather_chair e 6.6" },
                        B = new[] { "@long_table 32.5 7 0", "wardrobe e 4.4", "bookcase_wide n 31.5", "spots s 34", "filing s 30.7", "desk e 7" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(28f, 37f, 15f, 21f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (30f, 17.4f, 0.5f), (35.4f, 18.2f, 0.3f) },
                        A = new[] { "@steel_shelf_wide 31.2 18.2 90", "@pg_blue_rack 34.2 18.2 90", "pg_steel_shelf n 29.6", "wardrobe e 19.4", "spot e 16.6", "onggi n 32.6", "spot n 34.6", "pg_step_ladder n 35.7" },
                        B = new[] { "@forklift 31 18.6 0", "pg_blue_rack e 17", "wardrobe e 19.4", "@steel_shelf_wide 34.2 18.4 90", "pallet_cement n 29.2", "spot n 33", "pg_pallet_jack s 34.6" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Under", B = "Under2", X = 29f, Z = 9f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Down", B = "Under2", X = 28f, Z = 14f, Along = true, Width = 2f, Open = true },
                    new() { A = "WayOut", B = "Under", X = 28f, Z = 4f, Along = true, Width = 2f, Open = true },
                    new() { A = "Karaoke", B = "Under2", X = 28f, Z = 10.85f, Along = true },
                    new() { A = "Boiler", B = "Under", X = 28f, Z = 6.7f, Along = true },
                    new() { A = "Under2", B = "Repair", X = 30f, Z = 12f, Along = true },
                    new() { A = "Under", B = "Lounge", X = 30f, Z = 6f, Along = true, Width = 2f, Swing = 0.5 },
                    new() { A = "Lounge", B = "Repair", X = 33.8f, Z = 9f },
                    new() { A = "Under2", B = "Warehouse", X = 29f, Z = 15f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Repair", B = "Warehouse", X = 32.05f, Z = 15f, Width = 2f, Swing = 1 },
                },
                Hole = new() { A = "Karaoke", B = "Boiler", X = 25.8f, Z = 8.5f }, Breaks = true,
            },
        };

        // Stage 2 (2026-12-29): the building next door, out through the laundry: a PC cafe with a locked server room, a smoking room
        // whose floor has fallen in, and the room on the roof. It comes back into the basement by a second slope, and the roof has
        // two stairs, so only the server room is a dead end.
        private static readonly Wing[] AnnexA =
        {
            // the cafe lies along the alley, the smoking room with the fallen floor behind it, and the roof is reached from both ends
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Alley", Area = MapArea.Hall, Rect = R(17.5f, 19.5f, -6f, 2.5f), Height = 3.2f, Corridor = true, Lamps = new[] { (18.5f, -0.4f, 0.6f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "PcRoom", Area = MapArea.Shop, Rect = R(19.5f, 28f, -6.5f, 0.5f), Height = 3.2f, Loot = 4, Tint = Screen, Lamps = new[] { (22f, -2.6f, 1f), (25.8f, -3.6f, 0.4f) }, Cores = new[] { R(23.5f, 24.1f, -3.4f, -2.8f) },
                        A = new[] { "@kr_pcdesk 25.9 -2.6 0", "kr_pcdesk n 21.5", "kr_pcdesk n 25.6", "kr_pcdesk e -.8", "spots n 23.4", "fridge s 20.3", "register_counter w -4.6", "pantry_shelf s 23.8", "@kr_pcdesk 21.1 -4.3 90" },
                        B = new[] { "kr_pcdesk n 24", "kr_pcdesk n 26", "@kr_pcdesk 21.9 -1.6 90", "@kr_pcdesk 25.9 -4 180", "register_counter w -5", "fridge n 20.4", "spot e -2.4", "@kr_pcdesk 22.3 -4.3 0" },
                    },
                    new()
                    {
                        Key = "Smoke", Area = MapArea.Utility, Rect = R(28f, 33.5f, -8f, -3f), Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (30.6f, -5.6f, 1f) }, Holes = new[] { R(31.4f, 33.5f, -7.2f, -4.8f) },
                        A = new[] { "street_bench s 29.4", "vending w -6.4", "spots n 30.9", "trash w -7.3" },
                        B = new[] { "ash_can s 30.2", "vending n 32", "spots w -7", "pg_leather_bench n 29.9" },
                    },
                    new()
                    {
                        Key = "Drop", Area = MapArea.Hall, Rect = R(28f, 30f, -3f, 3f), Floor = Down, Height = 4.5f, Corridor = true, Lamps = new[] { (29f, -1f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Server", Area = MapArea.Office, Rect = R(23.5f, 27.5f, -10.5f, -6.5f), Height = 3f, Loot = 2, Tint = Exit, Lamps = new[] { (25.5f, -8.6f, 1f) },
                        A = new[] { "spot s 25.5", "switch_cabinet e -9", "pg_steel_shelf w -9" },
                        B = new[] { "spot s 25.4", "switch_cabinet w -9", "pg_steel_shelf e -9" },
                    },
                    new()
                    {
                        Key = "RoofStair", Area = MapArea.Hall, Rect = R(17.5f, 19.5f, -12f, -6f), Height = 4.6f, Corridor = true, Lamps = new[] { (18.5f, -9f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Yard", Area = MapArea.Storage, Rect = R(14f, 23.5f, -17f, -12f), Floor = Up, Height = 7f, Loot = 2, Tint = Moon, Sky = true, Lamps = new[] { (18.8f, -14.6f, 0.6f) },
                        A = new[] { "@kr_dryrack 17.6 -14.8 0", "kr_watertank s 21.8", "onggi s 16.1", "spots e -13", "plastic_container s 18.6" },
                        B = new[] { "@kr_dryrack 19.8 -15 90", "kr_watertank s 16", "onggi e -16", "spots s 21.6", "drum_water s 18.2" },
                    },
                    new()
                    {
                        Key = "RoofRoom", Area = MapArea.Bedroom, Rect = R(8.5f, 14f, -17.5f, -11.5f), Floor = Up, Height = 2.7f, Loot = 3, Lamps = new[] { (11.3f, -14.4f, 0.4f) },
                        A = new[] { "futon_bed s 10.2", "wardrobe w -13", "low_table_set n 11.3", "tv_cabinet s 11.6", "fridge_small s 9.3" },
                        B = new[] { "wardrobe s 12", "bed_single w -15.6", "drawer3 w -12.8", "laptop_desk n 11", "fridge_small s 9.4" },
                    },
                    new()
                    {
                        Key = "BackStep", Area = MapArea.Hall, Rect = R(21f, 23f, -12f, -6.5f), Height = 4.6f, Corridor = true, Lamps = new[] { (22f, -9.2f, 0.3f) },
                        A = Bare,
                        B = Bare,
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Laundry", B = "Alley", X = 18.6f, Z = 2.5f },
                    new() { A = "Alley", B = "PcRoom", X = 19.5f, Z = -2f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "PcRoom", B = "Smoke", X = 28f, Z = -4.6f, Along = true },
                    new() { A = "Smoke", B = "Drop", X = 29f, Z = -3f, Width = 2f, Open = true },
                    new() { A = "Drop", B = "Under", X = 29f, Z = 3f, Width = 2f, Open = true },
                    new() { A = "PcRoom", B = "Server", X = 25.5f, Z = -6.5f, Width = 2f },
                    new() { A = "Alley", B = "RoofStair", X = 18.5f, Z = -6f, Width = 2f, Open = true },
                    new() { A = "RoofStair", B = "Yard", X = 18.5f, Z = -12f, Width = 2f, Open = true },
                    new() { A = "PcRoom", B = "BackStep", X = 22f, Z = -6.5f },
                    new() { A = "BackStep", B = "Yard", X = 22f, Z = -12f, Width = 2f, Open = true },
                    new() { A = "Yard", B = "RoofRoom", X = 14f, Z = -16f, Along = true },
                    new() { A = "Yard", B = "RoofRoom", X = 14f, Z = -13f, Along = true },
                },
                Climbs = new Climb[]
                {
                    new() { Key = "Drop", X0 = 29f, Z0 = 3f, X1 = 29f, Z1 = -3f, Rise = -Down },
                    new() { Key = "RoofStair", X0 = 18.5f, Z0 = -6f, X1 = 18.5f, Z1 = -12f, Rise = Up },
                    new() { Key = "BackStep", X0 = 22f, Z0 = -6.5f, X1 = 22f, Z1 = -12f, Rise = Up },
                },
                Vault = "Server",
            },
            // the smoking room comes first: round its hole to the cafe at the back, whose store has the other stair to the roof
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Alley", Area = MapArea.Hall, Rect = R(17.5f, 19.5f, -4f, 2.5f), Height = 3.2f, Corridor = true, Lamps = new[] { (18.5f, -0.4f, 0.6f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Smoke", Area = MapArea.Utility, Rect = R(19.5f, 24.5f, -6f, 0f), Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (21.6f, -3.4f, 1f) }, Holes = new[] { R(21.6f, 23.8f, -2.2f, 0f) },
                        A = new[] { "street_bench s 22.4", "ash_can s 20.6", "vending n 20.4" },
                        B = new[] { "vending s 22.6", "pg_leather_bench s 21.3", "trash s 20.2" },
                    },
                    new()
                    {
                        Key = "PcRoom", Area = MapArea.Shop, Rect = R(24.5f, 32f, -10.5f, -3f), Height = 3.2f, Loot = 4, Tint = Screen, Lamps = new[] { (27.4f, -5.6f, 1f), (30.4f, -8.6f, 0.4f) }, Cores = new[] { R(28.4f, 29f, -7.2f, -6.6f) },
                        A = new[] { "@kr_pcdesk 26.9 -6.6 90", "kr_pcdesk s 26.4", "kr_pcdesk w -8.2", "kr_pcdesk e -4.2", "spots e -9.6", "fridge s 28.2", "register_counter n 26.4", "kr_pcdesk n 27.8" },
                        B = new[] { "@kr_pcdesk 26.6 -6.4 0", "kr_pcdesk s 25.8", "kr_pcdesk s 27.6", "spot e -9.6", "fridge w -7", "register_counter n 26.3", "pantry_shelf e -4.2", "kr_pcdesk n 27.8" },
                    },
                    new()
                    {
                        Key = "Drop", Area = MapArea.Hall, Rect = R(28f, 30f, -3f, 3f), Floor = Down, Height = 4.5f, Corridor = true, Lamps = new[] { (29f, -1f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Server", Area = MapArea.Office, Rect = R(32f, 36f, -9.5f, -5f), Height = 3f, Loot = 2, Tint = Exit, Lamps = new[] { (34f, -7.2f, 1f) },
                        A = new[] { "spot e -7.2", "switch_cabinet s 34", "pg_steel_shelf n 34", "spots e -8.4" },
                        B = new[] { "spot e -7.2", "switch_cabinet n 34", "pg_steel_shelf s 34", "spots e -8.6" },
                    },
                    new()
                    {
                        Key = "Snack", Area = MapArea.Storage, Rect = R(27f, 32f, -14.5f, -10.5f), Height = 3f, Loot = 1, Lamps = new[] { (29.4f, -12.6f, 0.4f) },
                        A = new[] { "steel_shelf s 28.6", "cardboard_boxes s 30", "spots e -13.4", "milk_crates e -12" },
                        B = new[] { "pg_blue_rack e -13", "cardboard_boxes s 28", "spots s 29.6", "milk_crates n 31.4" },
                    },
                    new()
                    {
                        Key = "RoofStair", Area = MapArea.Hall, Rect = R(17.5f, 19.5f, -10f, -4f), Height = 4.6f, Corridor = true, Lamps = new[] { (18.5f, -7f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Yard", Area = MapArea.Storage, Rect = R(14f, 21.5f, -15f, -10f), Floor = Up, Height = 7f, Loot = 2, Tint = Moon, Sky = true, Lamps = new[] { (17.4f, -12.6f, 0.6f) },
                        A = new[] { "@kr_dryrack 17 -13 90", "kr_watertank s 19.8", "onggi s 18.2", "spots n 20.6" },
                        B = new[] { "@kr_dryrack 18.6 -12.9 0", "kr_watertank s 16", "onggi n 20.5", "spots s 20.6", "drum_water s 18.4" },
                    },
                    new()
                    {
                        Key = "BackStep", Area = MapArea.Hall, Rect = R(21.5f, 27f, -13.5f, -11.5f), Height = 4.6f, Corridor = true, Lamps = new[] { (24.2f, -12.5f, 0.3f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "RoofRoom", Area = MapArea.Bedroom, Rect = R(8.5f, 14f, -15.5f, -10f), Floor = Up, Height = 2.7f, Loot = 3, Lamps = new[] { (11.3f, -12.7f, 0.4f) },
                        A = new[] { "futon_bed s 10.2", "wardrobe w -11.4", "tv_cabinet n 11.4", "spots w -13.1", "fridge_small s 12.4" },
                        B = new[] { "wardrobe s 12", "bed_single w -13.6", "drawer3 w -11.2", "laptop_desk n 11", "fridge_small s 10.8" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Laundry", B = "Alley", X = 18.6f, Z = 2.5f },
                    new() { A = "Alley", B = "Smoke", X = 19.5f, Z = -2.4f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Smoke", B = "PcRoom", X = 24.5f, Z = -4.5f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "PcRoom", B = "Drop", X = 29f, Z = -3f, Width = 2f, Open = true },
                    new() { A = "Drop", B = "Under", X = 29f, Z = 3f, Width = 2f, Open = true },
                    new() { A = "PcRoom", B = "Server", X = 32f, Z = -7.2f, Along = true, Width = 2f },
                    new() { A = "PcRoom", B = "Snack", X = 29.5f, Z = -10.5f },
                    new() { A = "Alley", B = "RoofStair", X = 18.5f, Z = -4f, Width = 2f, Open = true },
                    new() { A = "RoofStair", B = "Yard", X = 18.5f, Z = -10f, Width = 2f, Open = true },
                    new() { A = "Yard", B = "BackStep", X = 21.5f, Z = -12.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "BackStep", B = "Snack", X = 27f, Z = -12.5f, Along = true },
                    new() { A = "Yard", B = "RoofRoom", X = 14f, Z = -14f, Along = true },
                    new() { A = "Yard", B = "RoofRoom", X = 14f, Z = -11.4f, Along = true },
                },
                Climbs = new Climb[]
                {
                    new() { Key = "Drop", X0 = 29f, Z0 = 3f, X1 = 29f, Z1 = -3f, Rise = -Down },
                    new() { Key = "RoofStair", X0 = 18.5f, Z0 = -4f, X1 = 18.5f, Z1 = -10f, Rise = Up },
                    new() { Key = "BackStep", X0 = 27f, Z0 = -12.5f, X1 = 21.5f, Z1 = -12.5f, Rise = Up },
                },
                Vault = "Server",
            },
        };

        // (after everything it is made of: static fields are set in the order they are written)
        internal static readonly Drawing Drawing = new()
        {
            Country = MapCountry.Korea, Rooms = Rooms, Ways = Ways, Fronts = Fronts, Homes = Homes, Cellars = Cellars, Annexes = new[] { AnnexA },
            Climbs = new Climb[]
            {
                new() { Key = "BackStairs", X0 = 13f, Z0 = 15.5f, X1 = 13f, Z1 = 20.5f, Rise = Up },
                new() { Key = "Down", X0 = 28f, Z0 = 14f, X1 = 23f, Z1 = 14f, Rise = -Down },
                new() { Key = "WayOut", X0 = 28f, Z0 = 4f, X1 = 20f, Z1 = 4f, Rise = -Down },
                new() { Key = "Hall", X0 = 16f, Z0 = 12.6f, X1 = 16f, Z1 = 18f, Rise = Up, Free = true },
            },
            Overlooks = new[] { ("Hall", "Gallery") },
        };
    }
}
