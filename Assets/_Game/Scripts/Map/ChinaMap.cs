using UnityEngine;
using static CoOpHorror.Map.DrawnMap;

namespace CoOpHorror.Map
{
    // China's first stage (2026-12-29, Docs/MAP_GENERATION.md "Drawn maps"): an old lane with a theatre in the middle of it. The
    // lane runs along one side of the pit and looks down into it; the stage stands at the pit's end, a storey above the seats. The
    // homes over the theatre are reached by the stairs beside the stage; a long stair goes from them all the way down to the sweatshop
    // and the gambling rooms under the houses, which can also be entered from the pit, or left (from inside only) by the laundry.
    // How the drawing is read: DrawnMap.
    internal static class ChinaMap
    {
        private static readonly Color Lantern = new(1f, 0.42f, 0.24f), Moon = new(0.55f, 0.72f, 1f), Neon = new(1f, 0.3f, 0.42f), Exit = new(0.3f, 1f, 0.55f), Ember = new(1f, 0.42f, 0.2f), Jade = new(0.5f, 1f, 0.75f);

        // The rooms every seed has.
        private static readonly Draft[] Rooms =
        {
            new()
            {
                Key = "Lane", Area = MapArea.Hall, Rect = R(15f, 18f, 2.5f, 19f), Height = 4.4f, Loot = 1, FloorLike = MapArea.Storage, Lamps = new[] { (16.6f, 5f, 0.4f), (16.6f, 9.6f, 1f), (16.6f, 16.4f, 0.6f) }, Cores = new[] { R(15f, 16.3f, 11.5f, 12f) },
                A = new[] { "cn_bicycle e 5.5", "vending e 9.7", "cn_lotus e 13.6", "cn_briquette e 14.4" },
                B = new[] { "bench e 13.9", "cn_bicycle e 6.1", "cn_lotus e 15.6", "cn_lantern w 8.75" },
            },
            new()
            {
                Key = "Pit", Area = MapArea.Hall, Rect = R(18f, 24f, 7f, 17f), Floor = Down, Height = 8.3f, Loot = 1, FloorLike = MapArea.Shop, Tint = Lantern, Lamps = new[] { (20.6f, 14.6f, 1f), (22.4f, 10.8f, 0.7f) },
                A = new[] { "supply e 12", "@cn_seats 21 10.1 180", "@cn_seats 21 12 180", "@cn_seats 21 13.9 180", "cn_censer n 19.4", "cn_lantern n 22.5" },
                B = new[] { "supply e 10.33", "@cn_seats 21 11.05 180", "@cn_seats 21 12.95 180", "cn_lotus w 12.6", "cn_drum n 22.7", "cn_lantern e 13.67" },
            },
            new()
            {
                Key = "Stage", Area = MapArea.Hall, Rect = R(18f, 23f, 4.5f, 7f), Floor = Up, Height = 4.7f, Loot = 1, FloorLike = MapArea.Living, Tint = Lantern, Lamps = new[] { (20.6f, 5.65f, 0.6f) },
                A = new[] { "cn_drum n 18.8", "cn_spears s 20.53", "cn_lantern s 19.37" },
                B = new[] { "cn_drum s 20.73", "cn_spears s 19.47", "cn_lantern w 5.75" },
            },
            new()
            {
                Key = "StairSouth", Area = MapArea.Hall, Rect = R(18f, 23f, 2.5f, 4.5f), Height = 4.6f, Corridor = true, Lamps = new[] { (20.6f, 3.4f, 0.5f) },
                A = Bare, B = Bare,
            },
            new()
            {
                Key = "StairEast", Area = MapArea.Hall, Rect = R(24f, 26f, 7f, 17f), Floor = Down, Height = 6.4f, Corridor = true, Lamps = new[] { (25f, 12f, 0.5f) },
                A = Bare, B = Bare,
            },
            new()
            {
                Key = "Laundry", Area = MapArea.Utility, Rect = R(13f, 18f, 19f, 23f), Height = 3f, Loot = 1, Lamps = new[] { (15.6f, 20.9f, 0.4f) },
                A = new[] { "steam_pipe n 15.27", "washer e 21.13", "washer e 21.97", "washer_stack n 16.33", "bath_sink w 19.5" },
                B = new[] { "steam_pipe e 21.67", "washer n 15.5", "dryer e 21.13", "washer_stack n 16.2", "steel_shelf_narrow n 16.9" },
            },
            new()
            {
                Key = "WayOut", Area = MapArea.Hall, Rect = R(13f, 15f, 23f, 31f), Floor = Down, Height = 4.5f, Corridor = true, Tint = Exit, Lamps = new[] { (14f, 28.6f, 1f) },
                A = Bare, B = Bare,
            },
        };

        private static readonly Way[] Ways =
        {
            new() { A = "Lane", B = "StairSouth", X = 18f, Z = 3.5f, Along = true, Width = 2f, Open = true },
            new() { A = "Pit", B = "Lane", X = 18f, Z = 8f, Along = true, Width = 1.8f, Open = true },
            new() { A = "Lane", B = "Laundry", X = 16.8f, Z = 19f, Width = 2f, Swing = 1, Double = true },
            new() { A = "Laundry", B = "WayOut", X = 14f, Z = 23f, Width = 2f, Swing = 1, Bolt = "WayOut" },
        };

        // By the ship: they meet the lane along x = 15.
        private static readonly Wing[] Fronts =
        {
            // one walks straight into the tea house; the apothecary on one side, its kitchen on the other
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 9.9f, 1f) },
                        A = new[] { "bench s 1.5", "plant n 2.5" },
                        B = new[] { "cn_lantern n 2.5", "trash s 2.5" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 13f, 6f, 14f), Height = 4f, Loot = 1, Lamps = new[] { (9.1f, 9.9f, 0.5f) }, Cores = new[] { R(7.4f, 7.8f, 11.8f, 12.2f), R(10.6f, 11f, 7.9f, 8.3f) },
                        A = new[] { "@cn_baxian 8.05 10 0", "@cn_baxian 9.95 10 0", "cn_steamers n 9.4", "register_counter w 11.7", "cn_lantern s 10.5" },
                        B = new[] { "@round_table_set 9.95 10 0", "@cn_baxian 8.05 10 0", "cn_steamers e 11.7", "cn_cabinet n 9.3", "plant s 10.3" },
                        C = new[] { "@cn_baxian 8.05 10 0", "@cn_baxian 9.95 10 0", "cn_horse n 10.1", "cn_steamers s 10.7", "chalkboard w 11.6" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(13f, 15f, 3f, 14f), Height = 3.4f, Corridor = true, Lamps = new[] { (14f, 5.75f, 0.8f), (14f, 11.25f, 0.8f) },
                        A = new[] { "steam_pipe w 11.6" },
                        B = new[] { "cn_briquette s 14" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 13f, 0.5f, 6f), Height = 3.6f, Loot = 1, Lamps = new[] { (9.1f, 3.15f, 0.75f) },
                        A = new[] { "@display_shelves 9 3.25 0", "cn_pawn w 2.15", "cn_medicine n 6.867", "cn_medicine e 1.8", "cash_machine e 3.25", "pantry_shelf s 9" },
                        B = new[] { "@konbini_shelf 9 3.25 0", "cn_pawn s 9", "cn_medicine w 2.15", "display_shelves e 3.25", "fridge_small n 7.567", "milk_crates n 10.43" },
                        C = new[] { "@konbini_shelf 9 3.25 90", "cn_pawn e 2.75", "cn_medicine n 6.8", "tea_baskets s 10.33", "cash_machine s 7.667", "pantry_shelf w 2.65" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(5f, 11f, 14f, 18.5f), Height = 3f, Loot = 1, WallLike = MapArea.Bath, Lamps = new[] { (8.1f, 16.15f, 0.4f) },
                        A = new[] { "cn_wok n 7", "counter_sink n 9", "cn_steamers e 14.95", "prep_table w 15.9", "trash w 16.75" },
                        B = new[] { "cn_wok n 6.1", "counter_upper n 9", "counter_sink n 7.6", "fridge s 9.3", "trash w 16.25" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(11f, 15f, 14f, 19f), Height = 3.2f, Loot = 1, Lamps = new[] { (13.1f, 16.4f, 0.3f) },
                        A = new[] { "steel_shelf_wide n 13", "tea_baskets s 12.33", "hand_truck n 11.5", "crate_plastic w 17.5", "cardboard_boxes e 15.7" },
                        B = new[] { "onggi n 13", "crate_wood w 17.8", "steel_shelf e 18.17", "steel_shelf s 11.8", "milk_crates s 12.9" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 2.5f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 4.9f, 0.5f) },
                        A = new[] { "wardrobe s 2.933", "desk w 5", "filing s 1.667", "safe n 2.5" },
                        B = new[] { "lockers s 2.5", "laptop_desk w 5", "bookcase_low e 5.3", "safe n 2.5" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Diner", X = 5f, Z = 10f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Office", B = "Lobby", X = 3.6f, Z = 7.5f },
                    new() { A = "Office", B = "Shop", X = 5f, Z = 4f, Along = true },
                    new() { A = "Diner", B = "Shop", X = 9f, Z = 6f, Width = 2f, Swing = 0.7 },
                    new() { A = "Diner", B = "Main", X = 13f, Z = 10f, Along = true, Width = 2f, Swing = 0.7, Double = true },
                    new() { A = "Shop", B = "Main", X = 13f, Z = 4.6f, Along = true },
                    new() { A = "Main", B = "Lane", X = 15f, Z = 7f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Diner", B = "Kitchen", X = 8f, Z = 14f },
                    new() { A = "Kitchen", B = "Stock", X = 11f, Z = 16.4f, Along = true },
                    new() { A = "Main", B = "Stock", X = 14f, Z = 14f },
                    new() { A = "Stock", B = "Lane", X = 15f, Z = 16.8f, Along = true },
                },
                Peep = new() { A = "Diner", B = "Kitchen", X = 6.2f, Z = 14f },
            },
            // the lane bends round a block with the apothecary in it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 9.9f, 1f) },
                        A = new[] { "bench s 1.5", "cn_lotus s 3.2" },
                        B = new[] { "cn_briquette s 2.5", "trash n 2.4" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(5f, 7.5f, 8.5f, 18f), Height = 4f, Lamps = new[] { (6.25f, 10.88f, 0.8f), (6.25f, 15.62f, 0.8f) },
                        A = new[] { "pg_leather_bench e 14.35", "spots n 5.7" },
                        B = new[] { "cn_lotus n 5.7", "spots e 14.2" },
                    },
                    new()
                    {
                        Key = "Bend", Area = MapArea.Hall, Rect = R(7.5f, 15f, 15.5f, 18f), Height = 3.2f, Corridor = true, Lamps = new[] { (11.35f, 16.65f, 0.6f) },
                        A = new[] { "cn_briquette n 11.25" },
                        B = new string[0],
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(7.5f, 15f, 9.5f, 15.5f), Height = 3.6f, Loot = 1, Lamps = new[] { (11.35f, 12.4f, 0.75f) },
                        A = new[] { "@konbini_shelf 11.25 12.5 90", "cn_pawn e 11.6", "cn_medicine n 9.45", "tea_baskets s 11.6", "cash_machine s 10", "pantry_shelf w 10.9" },
                        B = new[] { "cn_pawn n 9.45", "cn_medicine e 11.5", "cn_medicine s 11.15", "tea_baskets s 8.3", "fridge_small w 11.1" },
                        C = new[] { "@konbini_shelf 10.3 12.5 0", "@display_shelves 12.2 12.5 0", "cn_pawn n 8.7", "cn_medicine e 10.8", "safe s 11.25" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 11f, 2.5f, 8.5f), Height = 3.4f, Loot = 1, Lamps = new[] { (8.1f, 5.4f, 0.5f) },
                        A = new[] { "@cn_baxian 7.05 5.5 0", "@cn_baxian 8.75 5.5 0", "cn_horse n 8.5", "cn_steamers s 8", "chalkboard w 5.5" },
                        B = new[] { "@round_table_set 8 5.5 0", "cn_steamers w 5.5", "register_counter n 10", "cn_lantern e 4.8", "cn_cabinet s 8" },
                        C = new[] { "@cn_baxian 8 5.5 0", "cn_horse w 5.5", "cn_steamers n 8", "chalkboard s 8" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(11f, 15f, 4f, 9.5f), Height = 3f, Loot = 1, WallLike = MapArea.Bath, Lamps = new[] { (13.1f, 6.65f, 0.4f) },
                        A = new[] { "cn_wok s 12.33", "counter_sink s 13.77", "cn_steamers e 8.4", "pantry_shelf e 5.65", "trash w 7.05" },
                        B = new[] { "cn_wok w 7.75", "counter_upper e 4.8", "counter_sink e 8.4", "prep_table s 11.9", "trash s 13" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 12.5f, 17f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 14.65f, 0.5f) },
                        A = new[] { "wardrobe w 15.5", "desk n 2.5", "cn_cabinet e 13.65", "filing w 14" },
                        B = new[] { "wardrobe n 1", "laptop_desk n 2.5", "bookcase_low s 2.1", "safe w 14.75" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(7.5f, 13f, 18f, 22f), Height = 3.2f, Loot = 1, Lamps = new[] { (10.35f, 19.9f, 0.3f) },
                        A = new[] { "crate_stack s 11.45", "cn_fabric n 10.25", "tea_baskets e 19.2", "cardboard_boxes w 20" },
                        B = new[] { "steel_shelf_wide n 8.9", "onggi n 10.83", "crate_wood e 19.2", "plastic_container s 8.2" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Main", X = 5f, Z = 10.6f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Office", B = "Lobby", X = 3.4f, Z = 12.5f },
                    new() { A = "Office", B = "Main", X = 5f, Z = 15f, Along = true },
                    new() { A = "Main", B = "Diner", X = 6.4f, Z = 8.5f },
                    new() { A = "Main", B = "Bend", X = 7.5f, Z = 16.75f, Along = true, Width = 2.5f, Open = true },
                    new() { A = "Main", B = "Shop", X = 7.5f, Z = 12.6f, Along = true, Width = 2f },
                    new() { A = "Shop", B = "Lane", X = 15f, Z = 13.8f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Shop", B = "Kitchen", X = 13f, Z = 9.5f },
                    new() { A = "Diner", B = "Kitchen", X = 11f, Z = 6f, Along = true },
                    new() { A = "Kitchen", B = "Lane", X = 15f, Z = 7f, Along = true },
                    new() { A = "Bend", B = "Lane", X = 15f, Z = 16.75f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Bend", B = "Stock", X = 10f, Z = 18f },
                    new() { A = "Stock", B = "Laundry", X = 13f, Z = 20.6f, Along = true },
                },
                Peep = new() { A = "Bend", B = "Shop", X = 11.6f, Z = 15.5f },
            },
            // a small yard with a door on each of its sides
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 9.9f, 1f) },
                        A = new[] { "bench n 2.5", "cn_lantern s 2.2" },
                        B = new[] { "cn_lotus n 2.5", "plant s 2.4" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(5f, 9f, 7.5f, 12.5f), Height = 4.4f, FloorLike = MapArea.Storage, Lamps = new[] { (7.1f, 9.9f, 0.8f) },
                        A = new string[0],
                        B = new[] { "cn_lantern e 8.1", "cn_briquette e 11.7" },
                    },
                    new()
                    {
                        Key = "Bend", Area = MapArea.Hall, Rect = R(9f, 15f, 9f, 11.5f), Height = 3.2f, Corridor = true, Lamps = new[] { (12.1f, 10.15f, 0.6f) },
                        A = new[] { "cn_briquette n 12" },
                        B = new string[0],
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 11.5f, 12.5f, 18.5f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.35f, 15.4f, 0.75f) },
                        A = new[] { "@konbini_shelf 7.3 15.5 0", "@display_shelves 9.2 15.5 0", "cn_pawn w 15.5", "cn_medicine n 8.25", "safe s 8.45" },
                        B = new[] { "cn_pawn w 15.5", "cn_medicine n 8.25", "tea_baskets s 8.667", "cash_machine s 9.633", "display_shelves e 13.6" },
                        C = new[] { "@display_shelves 8.25 15.5 0", "cn_pawn w 15.5", "cn_medicine n 7.167", "cn_medicine n 9.233", "cash_machine e 13.8", "pantry_shelf s 8.65" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 12f, 1.5f, 7.5f), Height = 3.4f, Loot = 1, Lamps = new[] { (8.6f, 4.4f, 0.5f) },
                        A = new[] { "@cn_baxian 8.5 4.5 0", "cn_horse n 9.4", "cn_steamers n 11.2", "chalkboard s 8.5" },
                        B = new[] { "@cn_baxian 7.55 4.5 0", "@cn_baxian 9.45 4.5 0", "register_counter s 8.5", "cn_lantern n 8.5", "cn_cabinet e 4.3" },
                        C = new[] { "@cn_baxian 7.55 4.5 0", "@cn_baxian 9.45 4.5 0", "cn_steamers n 8.7", "register_counter w 3.2", "cn_lantern s 8.5" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(12f, 15f, 1.5f, 7.5f), Height = 3f, Loot = 1, WallLike = MapArea.Bath, Lamps = new[] { (13.6f, 4.4f, 0.4f) },
                        A = new[] { "cn_wok n 13.1", "counter_sink e 2.3", "cn_steamers e 3.8", "prep_table s 13.2", "trash w 4.5" },
                        B = new[] { "cn_wok e 3.5", "counter_upper n 14", "counter_sink n 12.9", "fridge s 13.5", "trash w 4.5" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(11.5f, 15f, 11.5f, 18.5f), Height = 3.2f, Loot = 1, Lamps = new[] { (13.35f, 14.9f, 0.3f) },
                        A = new[] { "steel_shelf_wide e 13.9", "tea_baskets n 13.3", "hand_truck s 12.23", "crate_plastic w 13.9", "cardboard_boxes e 15.4" },
                        B = new[] { "onggi e 13.5", "crate_wood w 13.6", "steel_shelf e 14.83", "steel_shelf n 13.3", "milk_crates s 12.25" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 2.5f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 4.9f, 0.5f) },
                        A = new[] { "wardrobe s 2.933", "desk w 5", "filing s 1.667", "safe n 2.3" },
                        B = new[] { "lockers s 2.5", "laptop_desk w 5", "bookcase_low e 5.9", "safe n 2.3" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Main", X = 5f, Z = 10f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Office", B = "Lobby", X = 3.4f, Z = 7.5f },
                    new() { A = "Office", B = "Diner", X = 5f, Z = 4.6f, Along = true },
                    new() { A = "Main", B = "Shop", X = 7f, Z = 12.5f, Width = 2f, Swing = 0.7, Double = true },
                    new() { A = "Main", B = "Diner", X = 7f, Z = 7.5f, Width = 2f, Swing = 0.7 },
                    new() { A = "Main", B = "Bend", X = 9f, Z = 10.25f, Along = true, Width = 2f, Swing = 0.7 },
                    new() { A = "Bend", B = "Lane", X = 15f, Z = 10.25f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Bend", B = "Stock", X = 13.4f, Z = 11.5f },
                    new() { A = "Shop", B = "Stock", X = 11.5f, Z = 15f, Along = true },
                    new() { A = "Stock", B = "Lane", X = 15f, Z = 16.6f, Along = true },
                    new() { A = "Diner", B = "Kitchen", X = 12f, Z = 5.6f, Along = true },
                    new() { A = "Kitchen", B = "Lane", X = 15f, Z = 5.2f, Along = true },
                },
                Peep = new() { A = "Shop", B = "Stock", X = 11.5f, Z = 17.4f, Along = true },
            },
        };

        // Over the theatre: they meet the two stairs and the stage, (23, 3.5), (23, 5.75) and (25, 7).
        private static readonly Wing[] Homes =
        {
            // the rooms lie round the living room
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(23f, 27f, 2.5f, 7f), Floor = Up, Height = 3f, Tint = Lantern, Lamps = new[] { (25.1f, 4.65f, 0.5f) },
                        A = new[] { "cn_lantern e 3.1" },
                        B = new[] { "cn_lantern s 26.2", "plant e 6.15" },
                    },
                    new()
                    {
                        Key = "Living", Area = MapArea.Living, Rect = R(27f, 33f, 2f, 8f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (30.1f, 4.9f, 0.5f) },
                        A = new[] { "wardrobe e 5.2", "@cn_tea_set 29.9 4.9 0", "cn_sofa s 28.4", "tv_cabinet n 30.1", "cn_cabinet s 31.8" },
                        B = new[] { "wardrobe s 28.9", "@cn_baxian 30 5 0", "tv_cabinet e 5.95", "spots n 29.7", "cn_screen w 3", "cn_cabinet s 31.8" },
                    },
                    new()
                    {
                        Key = "Master", Area = MapArea.Bedroom, Rect = R(23f, 27f, -3.5f, 2.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (25.1f, -0.6f, 0.3f) },
                        A = new[] { "cn_canopy e -2.4", "wardrobe w -1.4", "spots n 26.3", "nightstand_wood s 23.5" },
                        B = new[] { "cn_canopy e -2.4", "wardrobe w -1.4", "spots n 26.3", "cn_mirror s 23.9" },
                    },
                    new()
                    {
                        Key = "Kids", Area = MapArea.Bedroom, Rect = R(27f, 33f, -3f, 2f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (30.1f, -0.6f, 0.3f) },
                        A = new[] { "wardrobe s 30", "bed_single w 0.9", "spots e 0.3333", "school_desk n 31.6", "bookshelf_qh e -1.333" },
                        B = new[] { "cn_bunk n 29", "laptop_desk e -0.5", "spots w -1.8", "cn_cabinet s 30" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(33f, 36f, 2f, 5f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (34.6f, 3.4f, 0.4f) },
                        A = new[] { "bathtub e 3.1", "toilet e 4.2", "bath_sink n 34.5" },
                        B = new[] { "shower e 3.5", "toilet n 34.5", "bath_sink s 34.5", "bath_cabinet n 35" },
                    },
                    new()
                    {
                        Key = "Shrine", Area = MapArea.Living, Rect = R(26f, 30f, 8f, 13f), Floor = Up, Height = 3f, Loot = 2, Tint = Lantern, Lamps = new[] { (28.1f, 10.4f, 0.4f) },
                        A = new[] { "cn_shrine n 28", "spots s 27.1", "cn_censer e 12.3", "cn_armchair w 9.667", "cn_armchair w 11.33" },
                        B = new[] { "cn_shrine n 27.2", "spots n 28.67", "cn_censer s 27.1", "cn_altar w 9.1", "carved_chest w 10.5" },
                    },
                    new()
                    {
                        Key = "Attic", Area = MapArea.Storage, Rect = R(30f, 35f, 8f, 13f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (32.6f, 10.4f, 0.3f) },
                        A = new[] { "cn_trunks n 32.5", "cn_fabric s 33.5", "spots w 12.27", "steel_shelf e 10.5", "cardboard_boxes n 33.5" },
                        B = new[] { "cn_costumes s 33.6", "cn_trunks n 31", "spots e 11.33", "crate_wood n 32.5", "wood_shelves e 9.667" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairSouth", B = "Upper", X = 23f, Z = 3.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Stage", B = "Upper", X = 23f, Z = 5.75f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Upper", X = 25f, Z = 7f, Width = 2f },
                    new() { A = "Upper", B = "Living", X = 27f, Z = 4.8f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Upper", B = "Master", X = 25f, Z = 2.5f },
                    new() { A = "Living", B = "Kids", X = 30.5f, Z = 2f },
                    new() { A = "Master", B = "Kids", X = 27f, Z = -0.5f, Along = true },
                    new() { A = "Living", B = "Bath", X = 33f, Z = 3.6f, Along = true },
                    new() { A = "Living", B = "Shrine", X = 28.4f, Z = 8f },
                    new() { A = "Living", B = "Attic", X = 31.8f, Z = 8f },
                    new() { A = "Shrine", B = "Attic", X = 30f, Z = 11f, Along = true },
                },
                Hole = new() { A = "Shrine", B = "Attic", X = 30f, Z = 9.2f, Along = true }, Breaks = false,
            },
            // a corridor with rooms on both sides
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(23f, 27f, 2.5f, 7f), Floor = Up, Height = 3f, Tint = Lantern, Lamps = new[] { (25.1f, 4.65f, 0.5f) },
                        A = new[] { "cn_cabinet e 3.2", "plant e 4.15" },
                        B = new[] { "cn_lantern e 3.95", "cn_cabinet s 26.3" },
                    },
                    new()
                    {
                        Key = "Upper2", Area = MapArea.Hall, Rect = R(27f, 35f, 4.5f, 6.5f), Floor = Up, Height = 3f, Corridor = true, Lamps = new[] { (31.1f, 5.4f, 0.4f) },
                        A = Bare, B = Bare,
                    },
                    new()
                    {
                        Key = "Living", Area = MapArea.Living, Rect = R(27f, 33f, -1.5f, 4.5f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (30.1f, 1.4f, 0.5f) },
                        A = new[] { "wardrobe w 2.2", "@cn_tea_set 30 1.5 90", "cn_sofa n 31", "tv_cabinet s 31", "cn_shrine e -0.3", "spots s 29" },
                        B = new[] { "wardrobe n 31", "@cn_mahjong 30 1.5 0", "spots w 1.9", "cn_cabinet n 27.7" },
                    },
                    new()
                    {
                        Key = "Master", Area = MapArea.Bedroom, Rect = R(33f, 38f, -0.5f, 4.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (35.6f, 1.9f, 0.3f) },
                        A = new[] { "cn_canopy s 35.5", "wardrobe n 35.7", "spots e 2.833", "cn_mirror e 1.167", "nightstand_wood w 2.8" },
                        B = new[] { "cn_canopy n 35.77", "wardrobe e 1.9", "cn_commode s 35.5", "spots w 2.8", "nightstand_wood n 36.93" },
                    },
                    new()
                    {
                        Key = "Kids", Area = MapArea.Bedroom, Rect = R(27f, 31.5f, 6.5f, 11.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (29.35f, 8.9f, 0.3f) },
                        A = new[] { "bed_iron n 27.7", "cn_bicycle n 29.1", "spots w 8.2", "school_desk e 10.9" },
                        B = new[] { "cn_bunk w 9", "vintage_drawer n 29.25", "school_desk e 10.9" },
                    },
                    new()
                    {
                        Key = "Shrine", Area = MapArea.Living, Rect = R(31.5f, 35f, 6.5f, 12f), Floor = Up, Height = 3f, Loot = 2, Tint = Lantern, Lamps = new[] { (33.35f, 9.15f, 0.4f) },
                        A = new[] { "cn_shrine n 32.7", "spots e 10.17", "cn_censer n 34.1", "cn_screen e 7.4", "cn_armchair e 8.433" },
                        B = new[] { "cn_shrine n 33.25", "spots e 8.2", "cn_censer e 9.25", "cn_armchair w 10.93", "cn_armchair n 32" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(35f, 38f, 4.5f, 7.5f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (36.6f, 5.9f, 0.4f) },
                        A = new[] { "bathtub n 36.1", "toilet e 6", "bath_sink n 37.3" },
                        B = new[] { "shower e 6", "toilet n 36", "bath_sink s 36.5", "bath_cabinet n 37" },
                    },
                    new()
                    {
                        Key = "Attic", Area = MapArea.Storage, Rect = R(23f, 27f, -2.5f, 2.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (25.1f, -0.1f, 0.3f) },
                        A = new[] { "steel_shelf_wide s 25", "cn_trunks e -1", "spots w -0.6" },
                        B = new[] { "cn_trunks e -1.5", "cn_fabric s 25", "spots w -0.8333", "cardboard_boxes w -1.567" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairSouth", B = "Upper", X = 23f, Z = 3.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Stage", B = "Upper", X = 23f, Z = 5.75f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Upper", X = 25f, Z = 7f, Width = 2f },
                    new() { A = "Upper", B = "Upper2", X = 27f, Z = 5.5f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Upper2", B = "Living", X = 29f, Z = 4.5f },
                    new() { A = "Upper2", B = "Master", X = 34.1f, Z = 4.5f },
                    new() { A = "Living", B = "Master", X = 33f, Z = 1.5f, Along = true },
                    new() { A = "Upper2", B = "Kids", X = 28.8f, Z = 6.5f },
                    new() { A = "Upper2", B = "Shrine", X = 33.2f, Z = 6.5f },
                    new() { A = "Kids", B = "Shrine", X = 31.5f, Z = 9.8f, Along = true },
                    new() { A = "Upper2", B = "Bath", X = 35f, Z = 5.5f, Along = true },
                    new() { A = "Upper", B = "Attic", X = 25f, Z = 2.5f },
                    new() { A = "Attic", B = "Living", X = 27f, Z = 0.6f, Along = true },
                },
                Hole = new() { A = "Kids", B = "Shrine", X = 31.5f, Z = 8f, Along = true }, Breaks = false,
            },
            // one room leads into the next, all the way round
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(23f, 27f, 2.5f, 7f), Floor = Up, Height = 3f, Tint = Lantern, Lamps = new[] { (25.1f, 4.65f, 0.5f) },
                        A = new[] { "cn_lantern e 3.1" },
                        B = new[] { "cn_lantern e 3.1", "plant e 3.75" },
                    },
                    new()
                    {
                        Key = "Living", Area = MapArea.Living, Rect = R(23f, 30f, -4f, 2.5f), Floor = Up, Height = 3f, Loot = 3, Lamps = new[] { (26.6f, -0.85f, 0.5f) },
                        A = new[] { "wardrobe e -1.833", "@cn_tea_set 26.5 -0.75 0", "cn_sofa s 24.4", "tv_cabinet s 26.5", "spots e -0.2667", "cn_cabinet w -0.75" },
                        B = new[] { "wardrobe s 26.5", "@cn_baxian 26.5 -0.75 0", "tv_cabinet e -0.6667", "spots e -1.933", "cn_screen w -0.75", "cn_cabinet n 26.6" },
                    },
                    new()
                    {
                        Key = "Master", Area = MapArea.Bedroom, Rect = R(27f, 32f, 2.5f, 8f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (29.6f, 5.15f, 0.3f) },
                        A = new[] { "cn_canopy n 30.17", "spots e 5.15", "cn_mirror e 6.3", "nightstand_wood n 31.33" },
                        B = new[] { "bed_double n 30.2", "cn_commode e 5.9", "spots s 29.9", "cn_screen w 6.3" },
                        C = new[] { "cn_canopy n 30.2", "spots w 6.05", "cn_mirror e 5.9" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(30f, 33f, -0.5f, 2.5f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (31.6f, 0.9f, 0.4f) },
                        A = new[] { "bathtub e 0.6", "toilet e 1.7", "bath_sink n 31.5" },
                        B = new[] { "shower e 1", "toilet n 31.5", "bath_sink s 31.5", "bath_cabinet n 32" },
                    },
                    new()
                    {
                        Key = "Shrine", Area = MapArea.Living, Rect = R(26f, 31f, 8f, 13f), Floor = Up, Height = 3f, Loot = 2, Tint = Lantern, Lamps = new[] { (28.6f, 10.4f, 0.4f) },
                        A = new[] { "cn_shrine n 27.2", "spots n 29.33", "cn_censer s 27.2", "cn_altar w 9.1", "carved_chest w 10.5" },
                        B = new[] { "cn_shrine n 27.2", "spots e 12.13", "cn_censer w 10.5", "cn_screen n 28.8", "cn_armchair s 26.5" },
                    },
                    new()
                    {
                        Key = "Kids", Area = MapArea.Bedroom, Rect = R(32f, 37f, 2.5f, 8f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (34.6f, 5.15f, 0.3f) },
                        A = new[] { "wardrobe s 34.5", "bed_single w 5.55", "spots e 6.167", "school_desk n 35.6", "bookshelf_qh e 4.333" },
                        B = new[] { "cn_bunk n 35.5", "laptop_desk e 5.15", "spots w 5.25", "cn_cabinet s 34.5" },
                    },
                    new()
                    {
                        Key = "Attic", Area = MapArea.Storage, Rect = R(31f, 36f, 8f, 12.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (33.6f, 10.15f, 0.3f) },
                        A = new[] { "cn_costumes n 32.2", "cn_trunks n 33.9", "spots e 11", "crate_wood n 35.2", "wood_shelves e 9.5" },
                        B = new[] { "steel_shelf_wide n 33.4", "onggi e 9", "cn_trunks e 10.45", "spots s 32.7" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairSouth", B = "Upper", X = 23f, Z = 3.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Stage", B = "Upper", X = 23f, Z = 5.75f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Upper", X = 25f, Z = 7f, Width = 2f },
                    new() { A = "Upper", B = "Living", X = 25f, Z = 2.5f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Upper", B = "Master", X = 27f, Z = 4.8f, Along = true },
                    new() { A = "Living", B = "Bath", X = 30f, Z = 1f, Along = true },
                    new() { A = "Living", B = "Master", X = 28.6f, Z = 2.5f },
                    new() { A = "Master", B = "Shrine", X = 28.5f, Z = 8f },
                    new() { A = "Master", B = "Kids", X = 32f, Z = 3.8f, Along = true },
                    new() { A = "Shrine", B = "Attic", X = 31f, Z = 10.9f, Along = true },
                    new() { A = "Kids", B = "Attic", X = 34f, Z = 8f },
                },
                Hole = new() { A = "Shrine", B = "Attic", X = 31f, Z = 8.95f, Along = true }, Breaks = false,
            },
        };

        // Below: they meet the pit (21, 17), the long stair (25, 17) and the way out (14, 31).
        private static readonly Wing[] Cellars =
        {
            // the players' dressing room behind the pit, the sweatshop and the store beyond it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(24f, 26f, 17f, 23f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (25.1f, 19.9f, 0.4f) },
                        A = new[] { "steam_pipe w 19" },
                        B = new[] { "steam_pipe e 19.4" },
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(15f, 26f, 23f, 25f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (17.75f, 24f, 0.4f), (23.25f, 24f, 0.4f) },
                        A = new[] { "steam_pipe n 20.5" },
                        B = new[] { "steam_pipe s 21" },
                    },
                    new()
                    {
                        Key = "Dressing", Area = MapArea.Living, Rect = R(18f, 24f, 17f, 23f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (21.1f, 19.9f, 0.5f) },
                        A = new[] { "wardrobe s 22.9", "cn_costumes e 21.8", "cn_trunks s 19.1", "spots w 21", "cn_mirror n 21.6", "cn_mirror w 19" },
                        B = new[] { "wardrobe n 21.6", "@cn_costumes 21 20 0", "cn_trunks w 20", "spots e 21.3", "cn_spears e 18.4", "cn_mirror s 19.1" },
                    },
                    new()
                    {
                        Key = "Sewing", Area = MapArea.Workshop, Rect = R(15f, 22f, 25f, 31f), Floor = Down, Height = 3.4f, Loot = 3, Lamps = new[] { (18.6f, 27.9f, 0.4f) },
                        A = new[] { "@cn_sewing 17.55 28 0", "@cn_sewing 19.45 28 0", "cn_sewing s 16.73", "cn_sewing s 20.27", "tool_cart w 28", "cn_fabric n 19", "spots e 29.3" },
                        B = new[] { "wardrobe s 20.4", "@long_table 18.5 28 0", "cn_sewing n 18.75", "cn_sewing s 15.8", "cn_sewing w 26.7", "cn_fabric e 26.3", "spots w 28" },
                    },
                    new()
                    {
                        Key = "Dorm", Area = MapArea.Bedroom, Rect = R(22f, 28f, 25f, 30f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (25.1f, 27.4f, 0.3f) },
                        A = new[] { "cn_bunk n 24", "cn_bunk n 26", "cn_bunk e 25.9", "spots n 22.7" },
                        B = new[] { "wardrobe s 25.6", "cn_bunk e 29.07", "cn_bunk n 24", "spots n 25.1", "cn_briquette w 26.4" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(13f, 20f, 31f, 36.5f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (16.6f, 33.65f, 0.5f) },
                        A = new[] { "wardrobe w 33.75", "@steel_shelf_wide 16.5 33.85 90", "steel_shelf_wide n 16.5", "spot s 18.83", "cn_trunks e 34.93", "crate_military n 13.9", "cardboard_boxes e 35.97" },
                        B = new[] { "wardrobe e 35.05", "@crate_stack 16.5 33.75 0", "steel_shelf_wide n 14.4", "spot n 16.23", "onggi n 17.67", "cn_fabric w 33.75" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(20f, 25f, 31f, 35.5f), Floor = Down, Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (22.6f, 33.15f, 0.6f) },
                        A = new[] { "jp_boiler n 22.5", "steam_pipe w 32.45", "switch_cabinet s 22.57", "drum_red e 33.25", "enclosure s 23.63" },
                        B = new[] { "jp_boiler e 33.25", "steam_pipe n 21.67", "steel_shelf w 34.75", "drum_blue s 22.5", "enclosure n 23.33" },
                    },
                    new()
                    {
                        Key = "Mahjong", Area = MapArea.Living, Rect = R(26f, 32f, 19f, 25f), Floor = Down, Height = 3f, Loot = 4, FloorLike = MapArea.Shop, Tint = Jade, Lamps = new[] { (29.1f, 21.9f, 1f) },
                        A = new[] { "@cn_mahjong 28.6 22 0", "@cn_mahjong 30.4 22 0", "spot e 20.4", "spots n 27.7", "cn_lantern n 28.8", "cash_machine s 29" },
                        B = new[] { "@cn_mahjong 28.6 22 0", "@cn_mahjong 30.4 22 0", "sofa_small e 20.2", "spot s 29", "spots e 23.4", "fridge_small n 31.2" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(28f, 33f, 25f, 30f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (30.6f, 27.4f, 0.4f) },
                        A = new[] { "wardrobe e 27.5", "desk n 29.67", "spots s 31.3", "bookcase_doors n 31.33", "filing w 26.47", "safe w 28.73" },
                        B = new[] { "wardrobe s 31.6", "@cn_tea_set 30.5 27.5 0", "cn_sofa n 29.4", "bookcase_wide n 31.6", "spots e 28.33", "safe e 26.67" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Pit", B = "Dressing", X = 21f, Z = 17f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Under", X = 25f, Z = 17f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Dressing", B = "Under", X = 24f, Z = 20f, Along = true },
                    new() { A = "Dressing", B = "Under2", X = 20f, Z = 23f },
                    new() { A = "Under", B = "Under2", X = 25f, Z = 23f, Width = 2f, Open = true },
                    new() { A = "Under2", B = "Sewing", X = 18.5f, Z = 25f, Width = 2f, Swing = 0.6 },
                    new() { A = "Under2", B = "Dorm", X = 24f, Z = 25f },
                    new() { A = "Under", B = "Mahjong", X = 26f, Z = 21f, Along = true, Width = 2f, Swing = 0.7, Double = true },
                    new() { A = "Mahjong", B = "Lounge", X = 30f, Z = 25f },
                    new() { A = "Dorm", B = "Lounge", X = 28f, Z = 27.6f, Along = true },
                    new() { A = "Sewing", B = "Dorm", X = 22f, Z = 28f, Along = true },
                    new() { A = "Sewing", B = "Warehouse", X = 17f, Z = 31f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Sewing", B = "Boiler", X = 21f, Z = 31f },
                    new() { A = "Boiler", B = "Warehouse", X = 20f, Z = 33.4f, Along = true },
                    new() { A = "WayOut", B = "Warehouse", X = 14f, Z = 31f, Width = 2f, Open = true },
                },
                Hole = new() { A = "Under2", B = "Mahjong", X = 26f, Z = 24f, Along = true }, Breaks = true,
            },
            // the store lies under the lane, the works along a corridor
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(18f, 24f, 17f, 25f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (21.1f, 20.9f, 0.5f) },
                        A = new[] { "wardrobe s 22.9", "@steel_shelf_wide 21 21 0", "spot n 20", "crate_stack w 21", "cn_fabric e 19.57", "tea_baskets e 23.73" },
                        B = new[] { "wardrobe w 21", "@steel_shelf_wide 21 21 90", "steel_shelf_wide n 19.6", "spot s 19.1", "cn_trunks e 19.67", "crate_military s 22.8", "cardboard_boxes e 23.43" },
                    },
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(24f, 26f, 17f, 31f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (25f, 20.5f, 0.4f), (25f, 27.5f, 0.4f) },
                        A = new[] { "steam_pipe w 24" },
                        B = new[] { "steam_pipe e 24" },
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(13f, 26f, 31f, 33f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (16.25f, 32f, 0.4f), (22.75f, 32f, 0.4f) },
                        A = new[] { "steam_pipe n 19.5" },
                        B = new[] { "steam_pipe s 19.5" },
                    },
                    new()
                    {
                        Key = "Sewing", Area = MapArea.Workshop, Rect = R(26f, 33f, 17f, 23f), Floor = Down, Height = 3.4f, Loot = 3, Lamps = new[] { (29.6f, 19.9f, 0.4f) },
                        A = new[] { "@cn_sewing 28.55 20 90", "@cn_sewing 30.45 20 90", "long_table s 29.5", "cn_fabric n 27.1", "cn_fabric n 31.2", "spots e 20" },
                        B = new[] { "@long_table 29.5 20 90", "cn_sewing e 19", "cn_sewing e 21", "cn_sewing s 29.5", "cn_fabric n 31.2", "spots w 21.6" },
                    },
                    new()
                    {
                        Key = "Mahjong", Area = MapArea.Living, Rect = R(26f, 32f, 23f, 28.5f), Floor = Down, Height = 3f, Loot = 4, FloorLike = MapArea.Shop, Tint = Jade, Lamps = new[] { (29.1f, 25.65f, 1f) },
                        A = new[] { "@cn_mahjong 29 25.75 0", "cn_sofa n 30.5", "spot e 25.75", "spots s 30.8" },
                        B = new[] { "@cn_mahjong 28.25 25.75 0", "@cn_mahjong 30.05 25.75 0", "spot n 30.1", "vending s 31", "spots w 24.55", "cn_lantern e 25.75" },
                    },
                    new()
                    {
                        Key = "Dressing", Area = MapArea.Living, Rect = R(26f, 31f, 28.5f, 33.5f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (28.6f, 30.9f, 0.5f) },
                        A = new[] { "wardrobe w 30.33", "cn_costumes n 28.17", "spots n 29.53", "cn_spears e 29.5", "cn_mirror e 31", "cn_mirror s 26.9" },
                        B = new[] { "cn_costumes w 30.2", "cn_costumes n 28.2", "cn_trunks e 31", "spots n 29.53", "cn_mirror e 29.4" },
                    },
                    new()
                    {
                        Key = "Dorm", Area = MapArea.Bedroom, Rect = R(19.5f, 24f, 25f, 31f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (21.85f, 27.9f, 0.3f) },
                        A = new[] { "cn_bunk e 26.9", "spots s 20.35", "stool_wood e 29.5" },
                        B = new[] { "cn_bunk s 23.1", "lockers w 26.2", "spots w 29.3", "cn_briquette e 29.6" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(15f, 19.5f, 25f, 31f), Floor = Down, Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (17.35f, 27.9f, 0.6f) },
                        A = new[] { "jp_boiler s 17.25", "steam_pipe e 29", "switch_cabinet n 18.55", "drum_red w 27", "enclosure w 29" },
                        B = new[] { "jp_boiler n 18.55", "steam_pipe w 28", "switch_cabinet s 16.5", "drum_red e 29.2", "enclosure s 18" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(15f, 21f, 33f, 38f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (18.1f, 35.4f, 0.4f) },
                        A = new[] { "wardrobe w 35.5", "sofa_small s 16.2", "desk e 35.5", "spots s 19.3", "cn_cabinet n 17", "filing n 19" },
                        B = new[] { "wardrobe e 35.5", "desk n 17", "spots s 19.3", "bookcase_doors n 19", "filing w 34.67", "safe w 36.33" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Pit", B = "Warehouse", X = 21f, Z = 17f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Under", X = 25f, Z = 17f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Warehouse", B = "Under", X = 24f, Z = 22f, Along = true, Width = 2f },
                    new() { A = "Under", B = "Sewing", X = 26f, Z = 20f, Along = true, Width = 2f, Swing = 0.6, Double = true },
                    new() { A = "Sewing", B = "Mahjong", X = 29.5f, Z = 23f },
                    new() { A = "Under", B = "Mahjong", X = 26f, Z = 25.8f, Along = true },
                    new() { A = "Mahjong", B = "Dressing", X = 28.5f, Z = 28.5f },
                    new() { A = "Under", B = "Dorm", X = 24f, Z = 28.4f, Along = true },
                    new() { A = "Warehouse", B = "Dorm", X = 21.6f, Z = 25f },
                    new() { A = "Dorm", B = "Boiler", X = 19.5f, Z = 28f, Along = true },
                    new() { A = "Under", B = "Under2", X = 25f, Z = 31f, Width = 2f, Swing = 1 },
                    new() { A = "Under2", B = "Boiler", X = 17f, Z = 31f },
                    new() { A = "Under2", B = "Dressing", X = 26f, Z = 32f, Along = true, Width = 1.4f },
                    new() { A = "Under2", B = "Lounge", X = 18f, Z = 33f },
                    new() { A = "WayOut", B = "Under2", X = 14f, Z = 31f, Width = 2f, Open = true },
                },
                Hole = new() { A = "Dorm", B = "Under2", X = 22f, Z = 31f }, Breaks = false,
            },
            // a passage joins the pit and the long stair, everything else is behind it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(18f, 26f, 17f, 19f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (22.1f, 17.9f, 0.4f) },
                        A = new[] { "steam_pipe w 18" },
                        B = new[] { "steam_pipe n 18.4" },
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(24f, 26f, 19f, 31f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (25f, 22f, 0.4f), (25f, 28f, 0.4f) },
                        A = new[] { "steam_pipe e 20.4" },
                        B = new[] { "steam_pipe e 20.4" },
                    },
                    new()
                    {
                        Key = "Mahjong", Area = MapArea.Living, Rect = R(18f, 24f, 19f, 24f), Floor = Down, Height = 3f, Loot = 4, FloorLike = MapArea.Shop, Tint = Jade, Lamps = new[] { (21.1f, 21.4f, 1f) },
                        A = new[] { "@cn_mahjong 20.05 21.5 0", "spot n 18.9", "spots w 20.4", "cn_lantern s 18.6", "cash_machine w 21.2" },
                        B = new[] { "@cn_mahjong 20.05 21.5 0", "sofa_small n 19.2", "spot s 22.8", "spots n 22.8", "fridge_small w 19.6" },
                    },
                    new()
                    {
                        Key = "Sewing", Area = MapArea.Workshop, Rect = R(15f, 24f, 24f, 31f), Floor = Down, Height = 3.4f, Loot = 3, Lamps = new[] { (17.25f, 27.5f, 0.4f), (21.75f, 27.5f, 0.4f) },
                        A = new[] { "@cn_sewing 18.55 27.5 0", "@cn_sewing 20.45 27.5 0", "cn_sewing s 18", "cn_sewing s 22.4", "tool_cart w 27.5", "cn_fabric n 19.5", "spots e 26" },
                        B = new[] { "wardrobe s 19.4", "@long_table 19.5 27.5 0", "cn_sewing n 18.75", "cn_sewing n 20", "cn_sewing n 21.75", "cn_fabric e 25.6", "spots w 27.5" },
                    },
                    new()
                    {
                        Key = "Dressing", Area = MapArea.Living, Rect = R(26f, 31f, 17f, 22f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (28.6f, 19.4f, 0.5f) },
                        A = new[] { "wardrobe s 29.33", "cn_costumes e 19.5", "cn_trunks n 27", "spots w 20.33" },
                        B = new[] { "wardrobe n 27", "@cn_costumes 28.5 19.5 0", "cn_trunks w 19.6", "spots e 20.33", "cn_spears s 28", "cn_mirror s 29.5" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(26f, 31.5f, 22f, 27f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (28.85f, 24.4f, 0.4f) },
                        A = new[] { "wardrobe s 30.25", "@cn_tea_set 28.75 24.5 0", "bookcase_wide e 24.4", "spots e 25.83", "safe n 26.5" },
                        B = new[] { "wardrobe w 23", "sofa_small s 30.33", "desk e 24.5", "spots n 26.7", "cn_cabinet n 27.63", "filing n 30.07" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(26f, 31f, 27f, 31.5f), Floor = Down, Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (28.6f, 29.15f, 0.6f) },
                        A = new[] { "jp_boiler e 29.25", "steam_pipe n 27.67", "steel_shelf w 28.05", "drum_blue s 27.8", "enclosure n 29.33" },
                        B = new[] { "jp_boiler s 27.4", "steam_pipe e 29.25", "switch_cabinet n 28.5", "drum_red w 30.6", "enclosure w 28.2" },
                    },
                    new()
                    {
                        Key = "Dorm", Area = MapArea.Bedroom, Rect = R(20f, 26f, 31f, 36f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (23.1f, 33.4f, 0.3f) },
                        A = new[] { "cn_bunk n 22", "cn_bunk n 24", "lockers e 33.3", "spots n 20.7" },
                        B = new[] { "wardrobe s 23", "cn_bunk e 34.17", "cn_bunk n 21.9", "spots n 23", "cn_briquette w 32.3" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(13f, 20f, 31f, 37f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (16.6f, 33.9f, 0.5f) },
                        A = new[] { "wardrobe e 35.2", "@crate_stack 16.5 34 0", "steel_shelf_wide n 14.4", "spot n 16.23", "onggi n 17.67", "cn_fabric w 34" },
                        B = new[] { "wardrobe s 18.9", "@steel_shelf_wide 16.5 34 0", "spot n 16.5", "crate_stack w 34", "cn_fabric e 35.3", "tea_baskets n 13.8" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Pit", B = "Under", X = 21f, Z = 17f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Under", X = 25f, Z = 17f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Under", B = "Mahjong", X = 20.4f, Z = 19f, Width = 2f },
                    new() { A = "Under", B = "Under2", X = 25f, Z = 19f, Width = 2f },
                    new() { A = "Under", B = "Dressing", X = 26f, Z = 18f, Along = true },
                    new() { A = "Dressing", B = "Lounge", X = 28.6f, Z = 22f },
                    new() { A = "Under2", B = "Lounge", X = 26f, Z = 24.6f, Along = true },
                    new() { A = "Under2", B = "Boiler", X = 26f, Z = 29.4f, Along = true },
                    new() { A = "Lounge", B = "Boiler", X = 29f, Z = 27f },
                    new() { A = "Under2", B = "Sewing", X = 24f, Z = 27.6f, Along = true, Width = 2f, Swing = 0.6, Double = true },
                    new() { A = "Mahjong", B = "Sewing", X = 21f, Z = 24f },
                    new() { A = "Sewing", B = "Warehouse", X = 17f, Z = 31f, Width = 2f, Swing = 0.8, Double = true },
                    new() { A = "Under2", B = "Dorm", X = 25f, Z = 31f },
                    new() { A = "Dorm", B = "Warehouse", X = 20f, Z = 33.6f, Along = true },
                    new() { A = "WayOut", B = "Warehouse", X = 14f, Z = 31f, Width = 2f, Open = true },
                },
                Hole = new() { A = "Mahjong", B = "Under2", X = 24f, Z = 21.4f, Along = true }, Breaks = true,
            },
        };

        // Stage 2 (2026-12-30): the printing works at the south end of the lane and the house round its yard. The plate store is
        // behind a power gate, the paper store has lost its floor, and a slope leads up into the flats.
        private static readonly Wing[] AnnexA =
        {
            // the press room beyond the alley, the yard to the west with the family's two rooms on it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Alley", Area = MapArea.Hall, Rect = R(15.5f, 17.5f, -4f, 2.5f), Height = 4f, Corridor = true, Lamps = new[] { (16.5f, -1.6f, 0.6f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "BackStep", Area = MapArea.Hall, Rect = R(17.5f, 23f, 0f, 2f), Height = 4.6f, Corridor = true, Lamps = new[] { (20.4f, 1f, 0.4f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Paper", Area = MapArea.Storage, Rect = R(17.5f, 23f, -4f, 0f), Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (19.4f, -2.8f, 1f) }, Holes = new[] { R(20.8f, 23f, -2.2f, 0f) },
                        A = new[] { "cn_paper n 19", "spots e -3.3" },
                        B = new[] { "cn_paper n 18.4", "spots n 19.6" },
                    },
                    new()
                    {
                        Key = "Press", Area = MapArea.Workshop, Rect = R(15.5f, 25f, -13f, -4f), Height = 3.8f, Loot = 4, Tint = Jade, Lamps = new[] { (18.2f, -7f, 1f), (22.4f, -10.4f, 0.5f) }, Cores = new[] { R(20f, 20.5f, -8.8f, -8.3f) },
                        A = new[] { "supply s 21.6", "@cn_press 18.2 -9.4 90", "@cn_press 22.4 -7.4 0", "cn_paper e -11.6", "cn_typecase s 17.5", "cn_typecase s 19.2", "spots n 23.8" },
                        B = new[] { "@cn_press 21.8 -9.8 0", "@cn_press 18.4 -7.8 0", "cn_paper s 20", "cn_typecase e -11.4", "cn_typecase s 22.6", "work_table s 17.4", "spots n 18.1" },
                    },
                    new()
                    {
                        Key = "Plate", Area = MapArea.Storage, Rect = R(25f, 29.5f, -11f, -6.5f), Height = 3f, Loot = 2, Tint = Exit, Lamps = new[] { (27.4f, -8.6f, 1f) },
                        A = new[] { "spot e -9", "cn_typecase n 27.4", "spots e -10.3", "safe s 27.6" },
                        B = new[] { "spot n 27", "cn_typecase s 27.2", "spots e -10.1", "safe e -7.6" },
                    },
                    new()
                    {
                        Key = "Yard", Area = MapArea.Storage, Rect = R(7.5f, 15.5f, -10.5f, -4f), Height = 7f, Loot = 2, Tint = Moon, Sky = true, Lamps = new[] { (11.6f, -7.2f, 0.8f) },
                        A = new[] { "@cn_censer 11.4 -7.4 0", "cn_bicycle s 9.6", "cn_lotus n 14.4", "spots n 9.2", "cn_briquette w -7.2", "work_table s 14" },
                        B = new[] { "@well_bucket 11.6 -7.2 0", "cn_bicycle n 14", "cn_lotus n 9.2", "spots w -7.2", "cn_lantern s 9.1", "work_table s 14" },
                    },
                    new()
                    {
                        Key = "Home", Area = MapArea.Living, Rect = R(7.5f, 15.5f, -4f, 0f), Height = 3f, Loot = 2, Tint = Lantern, Lamps = new[] { (11.4f, -2f, 0.6f) },
                        A = new[] { "cn_shrine n 11.4", "cn_sofa n 9", "tv_cabinet n 13.8", "spots w -2.8" },
                        B = new[] { "cn_baxian n 9.4", "cn_cabinet n 11.6", "fridge n 13.4", "spots n 14.4" },
                    },
                    new()
                    {
                        Key = "Loft", Area = MapArea.Bedroom, Rect = R(2.5f, 7.5f, -10.5f, -4.5f), Height = 3f, Loot = 3, Lamps = new[] { (5f, -7.4f, 0.4f) },
                        A = new[] { "cn_canopy s 4.4", "wardrobe w -6.6", "cn_commode n 5", "spots e -8" },
                        B = new[] { "wardrobe s 4", "cn_bunk w -7", "cn_trunks s 5.5", "cn_mirror n 5.2" },
                    },
                    new()
                    {
                        Key = "Bindery", Area = MapArea.Workshop, Rect = R(9.5f, 15.5f, -16f, -10.5f), Height = 3f, Loot = 2, Lamps = new[] { (12.4f, -13.4f, 0.5f) },
                        A = new[] { "cn_cutter s 11.4", "desk w -14", "cn_paper s 13.6", "spots e -14.6", "stool_wood n 10.3" },
                        B = new[] { "cn_cutter w -13.6", "cn_paper s 11", "work_table s 13", "spots e -15", "coat_stand n 13.9" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lane", B = "Alley", X = 16.5f, Z = 2.5f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Alley", B = "BackStep", X = 17.5f, Z = 1f, Along = true, Width = 2f, Open = true },
                    new() { A = "BackStep", B = "?", X = 23f, Z = 1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Alley", B = "Paper", X = 17.5f, Z = -2.8f, Along = true },
                    new() { A = "Alley", B = "Press", X = 16.6f, Z = -4f, Width = 1.4f },
                    new() { A = "Paper", B = "Press", X = 19.4f, Z = -4f },
                    new() { A = "Press", B = "Plate", X = 25f, Z = -8.8f, Along = true, Width = 2f },
                    new() { A = "Press", B = "Yard", X = 15.5f, Z = -6.4f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Alley", B = "Home", X = 15.5f, Z = -2.4f, Along = true },
                    new() { A = "Home", B = "Yard", X = 11.4f, Z = -4f },
                    new() { A = "Yard", B = "Loft", X = 7.5f, Z = -5.6f, Along = true },
                    new() { A = "Yard", B = "Loft", X = 7.5f, Z = -9.3f, Along = true },
                    new() { A = "Yard", B = "Bindery", X = 11.4f, Z = -10.5f },
                    new() { A = "Bindery", B = "Press", X = 15.5f, Z = -11.8f, Along = true },
                },
                Climbs = new Climb[]
                {
                    new() { Key = "BackStep", X0 = 17.5f, Z0 = 1f, X1 = 23f, Z1 = 1f, Rise = Up },
                },
                Vault = "Plate",
            },
            // the yard comes first, the press room to the west of it with its paper store and the bindery behind
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Alley", Area = MapArea.Hall, Rect = R(16f, 18f, -4.5f, 2.5f), Height = 4f, Corridor = true, Lamps = new[] { (17f, -1.6f, 0.6f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "BackStep", Area = MapArea.Hall, Rect = R(18f, 23f, 0f, 2f), Height = 4.6f, Corridor = true, Lamps = new[] { (20.6f, 1f, 0.4f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Home", Area = MapArea.Living, Rect = R(18f, 23f, -4.5f, 0f), Height = 3f, Loot = 2, Tint = Lantern, Lamps = new[] { (20.4f, -2.2f, 0.6f) },
                        A = new[] { "cn_shrine n 20.6", "cn_armchair e -1.4", "spots e -3.4" },
                        B = new[] { "cn_sofa n 20.6", "tv_cabinet e -2.4", "spots e -3.8" },
                    },
                    new()
                    {
                        Key = "Yard", Area = MapArea.Storage, Rect = R(16f, 25f, -11.5f, -4.5f), Height = 7f, Loot = 2, Tint = Moon, Sky = true, Lamps = new[] { (20.6f, -8f, 0.8f) },
                        A = new[] { "@cn_censer 20.6 -8 0", "cn_bicycle s 20.4", "cn_lotus n 23.3", "spots s 23.3", "cn_briquette n 22.4", "work_table n 21" },
                        B = new[] { "@well_bucket 20.8 -8 0", "cn_bicycle n 22.6", "cn_lotus s 23.2", "spots s 20", "cn_lantern s 21.6", "work_table n 21" },
                    },
                    new()
                    {
                        Key = "Loft", Area = MapArea.Bedroom, Rect = R(25f, 30f, -11.5f, -5f), Height = 3f, Loot = 3, Lamps = new[] { (27.6f, -8.2f, 0.4f) },
                        A = new[] { "cn_canopy s 28.2", "wardrobe e -7", "cn_commode n 27.5", "spots e -8.7" },
                        B = new[] { "wardrobe s 28.4", "cn_bunk e -8.3", "cn_trunks n 27", "cn_mirror n 28.4" },
                    },
                    new()
                    {
                        Key = "Press", Area = MapArea.Workshop, Rect = R(6.5f, 16f, -9f, -0.5f), Height = 3.8f, Loot = 4, Tint = Jade, Lamps = new[] { (13.2f, -3.4f, 1f), (9f, -6.4f, 0.5f) }, Cores = new[] { R(11f, 11.5f, -5f, -4.5f) },
                        A = new[] { "supply s 13.4", "@cn_press 13.4 -5.2 90", "@cn_press 9.2 -3.4 0", "cn_paper s 11.4", "cn_typecase n 12", "cn_typecase n 10.4", "spots n 7.4" },
                        B = new[] { "@cn_press 9.4 -5.6 0", "@cn_press 13.2 -4 0", "cn_paper n 11", "cn_typecase w -7.6", "cn_typecase n 9", "work_table s 12.4", "spots s 14.3" },
                    },
                    new()
                    {
                        Key = "Plate", Area = MapArea.Storage, Rect = R(2f, 6.5f, -7f, -2.5f), Height = 3f, Loot = 2, Tint = Exit, Lamps = new[] { (4.2f, -4.8f, 1f) },
                        A = new[] { "spot w -5", "cn_typecase n 4.2", "spots n 2.7", "safe s 3.2" },
                        B = new[] { "spot n 4.4", "cn_typecase s 4.4", "spots n 2.7", "safe w -4.4" },
                    },
                    new()
                    {
                        Key = "Paper", Area = MapArea.Storage, Rect = R(6.5f, 12f, -14.5f, -9f), Height = 3f, Loot = 1, Tint = Ember, Lamps = new[] { (9.6f, -10.6f, 1f) }, Holes = new[] { R(6.5f, 8.6f, -14.5f, -12.2f) },
                        A = new[] { "cn_paper w -10.4", "spots s 10.3" },
                        B = new[] { "cn_paper n 11.1", "spots w -10.4" },
                    },
                    new()
                    {
                        Key = "Bindery", Area = MapArea.Workshop, Rect = R(12f, 19f, -16.5f, -11.5f), Height = 3f, Loot = 2, Lamps = new[] { (15.4f, -14f, 0.5f) },
                        A = new[] { "cn_cutter s 14.4", "desk e -14.4", "cn_paper s 16.6", "spots n 13.7", "stool_wood n 15.4" },
                        B = new[] { "cn_cutter e -14", "work_table s 16", "cn_paper s 13.8", "spots n 14.4", "coat_stand s 18.4" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lane", B = "Alley", X = 17f, Z = 2.5f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Alley", B = "BackStep", X = 18f, Z = 1f, Along = true, Width = 2f, Open = true },
                    new() { A = "BackStep", B = "?", X = 23f, Z = 1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Alley", B = "Home", X = 18f, Z = -1.4f, Along = true },
                    new() { A = "Home", B = "Yard", X = 19.6f, Z = -4.5f },
                    new() { A = "Alley", B = "Yard", X = 17f, Z = -4.5f, Width = 2f, Open = true },
                    new() { A = "Alley", B = "Press", X = 16f, Z = -2.2f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Press", B = "Yard", X = 16f, Z = -7.4f, Along = true },
                    new() { A = "Press", B = "Plate", X = 6.5f, Z = -4.8f, Along = true, Width = 2f },
                    new() { A = "Yard", B = "Loft", X = 25f, Z = -6.2f, Along = true },
                    new() { A = "Yard", B = "Loft", X = 25f, Z = -10.3f, Along = true },
                    new() { A = "Press", B = "Paper", X = 9.6f, Z = -9f },
                    new() { A = "Paper", B = "Bindery", X = 12f, Z = -13f, Along = true },
                    new() { A = "Yard", B = "Bindery", X = 17.6f, Z = -11.5f },
                },
                Climbs = new Climb[]
                {
                    new() { Key = "BackStep", X0 = 18f, Z0 = 1f, X1 = 23f, Z1 = 1f, Rise = Up },
                },
                Vault = "Plate",
            },
        };

        internal static readonly Drawing Drawing = new()
        {
            Country = MapCountry.China, Rooms = Rooms, Ways = Ways, Fronts = Fronts, Homes = Homes, Cellars = Cellars, Annexes = new[] { AnnexA },
            Climbs = new Climb[]
            {
                new() { Key = "StairSouth", X0 = 18f, Z0 = 3.5f, X1 = 23f, Z1 = 3.5f, Rise = Up },
                new() { Key = "StairEast", X0 = 25f, Z0 = 17f, X1 = 25f, Z1 = 7f, Rise = Up - Down },
                new() { Key = "WayOut", X0 = 14f, Z0 = 31f, X1 = 14f, Z1 = 23f, Rise = -Down },
                new() { Key = "Pit", X0 = 22.6f, Z0 = 8f, X1 = 18f, Z1 = 8f, Rise = -Down, Free = true },
            },
            Overlooks = new[] { ("Pit", "Lane"), ("Pit", "Stage") },
        };
    }
}
