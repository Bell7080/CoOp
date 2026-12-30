using UnityEngine;
using static CoOpHorror.Map.DrawnMap;

namespace CoOpHorror.Map
{
    // Japan's first stage (2026-12-29, Docs/MAP_GENERATION.md "Drawn maps"): a shopping lane with an old inn behind it. Where
    // Korea has a hall, the inn has a sunken garden with a veranda round two of its sides, so one sees the others across it
    // and there is always a way round. The guest rooms are half a storey up behind it, reached by two stairs; the bath house
    // is half a storey down, reached through the garden, down the south corridor, or (from inside only) out by the laundry.
    // How the drawing is read: DrawnMap.
    internal static class JapanMap
    {
        private static readonly Color Paper = new(1f, 0.74f, 0.42f), Moon = new(0.55f, 0.72f, 1f), Neon = new(0.35f, 0.75f, 1f), Exit = new(0.3f, 1f, 0.55f), Ember = new(1f, 0.42f, 0.2f), Steam = new(0.75f, 0.95f, 0.95f);

        // The rooms every seed has: the garden, the corridors round it, the stairs and slopes, and the laundry with the way out.
        private static readonly Draft[] Rooms =
        {
            new()
            {
                Key = "West", Area = MapArea.Hall, Rect = R(15f, 17f, 4f, 16f), Height = 3f, Corridor = true, WallLike = MapArea.Living, Tint = Paper, Lamps = new[] { (16f, 5.5f, 0.4f), (16f, 12.6f, 1f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "North", Area = MapArea.Hall, Rect = R(17f, 27f, 14f, 16f), Height = 3f, Corridor = true, WallLike = MapArea.Living, Tint = Paper, Lamps = new[] { (22f, 15f, 0.5f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "South", Area = MapArea.Hall, Rect = R(17f, 22f, 4f, 6f), Height = 3f, Corridor = true, WallLike = MapArea.Living, Lamps = new[] { (20f, 5f, 0.4f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "Garden", Area = MapArea.Hall, Rect = R(17f, 25f, 6f, 14f), Floor = Down, Height = 8.3f, Loot = 1, FloorLike = MapArea.Storage, Tint = Moon, Lamps = new[] { (19.2f, 12.6f, 1f), (23.6f, 7.8f, 1f), (23.4f, 12.8f, 0.7f) },
                A = new[] { "@jp_pine 20.9 10.9 0", "supply e 12.7", "pg_stone_lantern n 18.2", "jp_bamboo n 22.9", "@jp_tsukubai 24 7.2 270" },
                B = new[] { "@jp_pine 20.7 10.7 90", "supply e 12.7", "jp_hokora n 18.4", "jp_bamboo n 22.9", "pg_stone_lantern e 7" },
            },
            new()
            {
                Key = "StairWest", Area = MapArea.Hall, Rect = R(15f, 17f, 16f, 21f), Height = 4.6f, Corridor = true, WallLike = MapArea.Living, Lamps = new[] { (16f, 18.5f, 0.5f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "StairEast", Area = MapArea.Hall, Rect = R(25f, 27f, 16f, 21f), Height = 4.6f, Corridor = true, WallLike = MapArea.Living, Lamps = new[] { (26f, 18.5f, 0.3f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "Down", Area = MapArea.Hall, Rect = R(22f, 27f, 4f, 6f), Floor = Down, Height = 4.5f, Corridor = true, Tint = Ember, Lamps = new[] { (24.5f, 5f, 1f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "WayOut", Area = MapArea.Hall, Rect = R(17f, 25f, 1f, 3f), Floor = Down, Height = 4.5f, Corridor = true, Tint = Exit, Lamps = new[] { (19f, 2f, 1f) }, A = Bare, B = Bare,
            },
            new()
            {
                Key = "Laundry", Area = MapArea.Utility, Rect = R(12f, 17f, 0f, 4f), Height = 3f, Loot = 1, Lamps = new[] { (14.5f, 2f, 0.4f) },
                A = new[] { "steam_pipe w 1.2", "washer s 14.6", "washer_stack s 15.4", "bath_sink n 14.5" },
                B = new[] { "steam_pipe w 1.2", "dryer s 14.6", "washer_stack s 15.4" },
            },
        };

        private static readonly Way[] Ways =
        {
            new() { A = "West", B = "North", X = 17f, Z = 15f, Along = true, Width = 2f, Open = true },
            new() { A = "West", B = "South", X = 17f, Z = 5f, Along = true, Width = 2f, Swing = 1, Double = true },
            new() { A = "West", B = "StairWest", X = 16f, Z = 16f, Width = 2f, Open = true },
            new() { A = "North", B = "StairEast", X = 26f, Z = 16f, Width = 2f, Open = true },
            new() { A = "South", B = "Down", X = 22f, Z = 5f, Along = true, Width = 2f, Open = true },
            new() { A = "Garden", B = "West", X = 17f, Z = 7f, Along = true, Width = 1.8f, Open = true },
            new() { A = "Laundry", B = "West", X = 16f, Z = 4f, Width = 2f },
            new() { A = "Laundry", B = "WayOut", X = 17f, Z = 2f, Along = true, Width = 2f, Swing = 1, Bolt = "WayOut" },
        };

        private static readonly Wing[] Fronts =
        {
            // the lane runs straight to the inn: the konbini on one side, the tea room on the other
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 10f, 1f) },
                        A = new[] { "bench n 3", "plant s 1.9" },
                        B = new[] { "jp_gachapon n 3.2", "trash s 1.9" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(5f, 15f, 8.5f, 12f), Height = 4.4f, Loot = 1, FloorLike = MapArea.Storage, Lamps = new[] { (7.6f, 10.2f, 1f), (12.6f, 10.2f, 0.5f) }, Cores = new[] { R(10.6f, 11.1f, 11.3f, 12f) },
                        A = new[] { "street_bench n 12.9", "vending n 9.9", "spots s 13.3", "jp_gachapon s 10.6", "pg_plant_ivy s 11.4" },
                        B = new[] { "bench s 12.8", "vending n 9.6", "spots s 10.6", "jp_getabako n 13", "payphone_stand s 11.3" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 12f, 12f, 18f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.4f, 15f, 0.75f) },
                        A = new[] { "@konbini_shelf 9.3 15.9 0", "@konbini_shelf 9.3 14.1 180", "fridge n 6.2", "fridge n 7.2", "register_counter w 14.4", "jp_magazines s 9.8", "cash_machine n 10.4", "pantry_shelf n 9.4" },
                        B = new[] { "@konbini_shelf 8 15.6 270", "@konbini_shelf 10 15.6 90", "register_counter w 14.4", "fridge n 8.6", "fridge n 9.6", "jp_magazines s 9.8", "milk_crates n 11.3", "wet_floor w 16.6" },
                        C = new[] { "@konbini_shelf 8.6 15.2 0", "fridge n 7.4", "register_counter s 10", "jp_magazines w 14.6", "cash_machine n 10.4", "pantry_shelf n 9", "milk_crates w 17" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(12f, 15f, 12f, 18f), Height = 3.2f, Loot = 1, Lamps = new[] { (13.5f, 15.5f, 0.3f) },
                        A = new[] { "steel_shelf e 15.6", "steel_shelf e 16.7", "hand_truck s 12.7", "crate_plastic n 13.6", "cardboard_boxes n 14.2" },
                        B = new[] { "steel_shelf_wide e 16.4", "pg_sake w 13", "cardboard_boxes s 13.1", "milk_crates w 15.5" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 11f, 2.5f, 8.5f), Height = 3f, Loot = 1, Lamps = new[] { (8f, 5.6f, 0.5f) },
                        A = new[] { "@cafe_table 9.2 6 0", "jp_bar s 8.6", "jp_booth w 3.8", "coffee_cart e 4.5" },
                        B = new[] { "@cafe_table 7.4 6.2 0", "jp_bar e 4.3", "jp_booth s 6.4", "jp_booth s 8.6", "chalkboard w 6.8" },
                        C = new[] { "@cafe_table 6.8 6.2 0", "@cafe_table 9.2 6.2 0", "jp_booth s 6.3", "jp_booth s 8.2", "sofa_small e 3.7" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(11f, 15f, 4f, 8.5f), Height = 3f, Loot = 1, Lamps = new[] { (13f, 6.2f, 0.4f) },
                        A = new[] { "counter_upper n 13.1", "counter_sink n 12", "stove n 14.2", "prep_table s 11.9", "trash w 5.3" },
                        B = new[] { "counter_upper n 13.1", "stove n 12", "counter_sink n 14.2", "fridge s 11.8", "pantry_shelf e 4.8", "trash w 5.3" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 3f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 5f, 0.5f) },
                        A = new[] { "desk w 4.9", "@chair_desk 1.45 4.9 270", "filing s 1.2", "wardrobe s 3", "safe w 6.9" },
                        B = new[] { "laptop_desk w 4.9", "@school_desk 3 4.8 0", "lockers s 1.5", "bookcase_low s 3.6", "safe w 6.9" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Main", X = 5f, Z = 9.7f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Office", B = "Lobby", X = 3.6f, Z = 7.5f },
                    new() { A = "Main", B = "Shop", X = 7f, Z = 12f, Width = 2f, Swing = 0.7 },
                    new() { A = "Shop", B = "Stock", X = 12f, Z = 16.6f, Along = true },
                    new() { A = "Stock", B = "West", X = 15f, Z = 13f, Along = true },
                    new() { A = "Diner", B = "Main", X = 9f, Z = 8.5f, Width = 2f, Swing = 0.7, Double = true },
                    new() { A = "Diner", B = "Kitchen", X = 11f, Z = 6.3f, Along = true },
                    new() { A = "Kitchen", B = "West", X = 15f, Z = 6.6f, Along = true },
                    new() { A = "Kitchen", B = "Laundry", X = 13.4f, Z = 4f },
                    new() { A = "Main", B = "West", X = 15f, Z = 10.4f, Along = true, Width = 2f, Swing = 1, Double = true },
                },
                Side = new() { A = "Office", B = "Diner", X = 5f, Z = 5.5f, Along = true },
                Peep = new() { A = "Diner", B = "Main", X = 6.4f, Z = 8.5f },
            },
            // no lane: one goes through the konbini or round through the ticket office and the tea room
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 10f, 1f) },
                        A = new[] { "jp_gachapon s 3", "plant s 1.9" },
                        B = new[] { "bench s 2.5", "trash n 1.9" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 12.5f, 17f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 14.8f, 0.5f) },
                        A = new[] { "desk w 15", "@chair_desk 1.45 15 270", "filing n 1.2", "wardrobe n 3", "safe w 13.2" },
                        B = new[] { "laptop_desk w 14.9", "lockers n 1.5", "bookcase_low n 3.5", "@school_desk 2.9 14.9 0", "safe w 13.2" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(5f, 12f, 6f, 12.5f), Height = 3.6f, Loot = 1, Lamps = new[] { (8.4f, 9f, 0.75f) },
                        A = new[] { "@konbini_shelf 8.6 10.4 0", "@konbini_shelf 8.6 8.5 180", "fridge n 6.6", "fridge n 7.6", "register_counter w 7.4", "jp_magazines e 7", "cash_machine e 10.9", "pantry_shelf s 7.2" },
                        B = new[] { "@konbini_shelf 8 9.4 270", "@konbini_shelf 10 9.4 90", "fridge n 8.4", "fridge n 7.5", "register_counter w 7.4", "jp_magazines s 7", "cash_machine e 7", "milk_crates n 6.7" },
                        C = new[] { "@konbini_shelf 8.8 9.4 0", "fridge n 8.4", "fridge n 7.5", "register_counter n 6.5", "jp_magazines w 7", "pantry_shelf s 7.2", "wet_floor e 7" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(7f, 12f, 1f, 6f), Height = 3.2f, Loot = 1, Lamps = new[] { (9.6f, 3.4f, 0.3f) },
                        A = new[] { "pg_sake s 9.4", "steel_shelf w 2.4", "steel_shelf w 3.5", "hand_truck e 4.6", "crate_plastic s 10.5", "cardboard_boxes n 7.6" },
                        B = new[] { "steel_shelf_wide s 9", "pg_sake w 3.4", "crate_wood e 4.6", "cardboard_boxes s 10.5" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(12f, 15f, 5f, 13f), Height = 3.4f, Corridor = true, Lamps = new[] { (13.5f, 7f, 0.4f), (13.5f, 11.4f, 1f) },
                        A = new[] { "vending e 7", "jp_getabako w 11.6" },
                        B = new[] { "vending w 7.4", "jp_gachapon e 8.4" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(5f, 11f, 12.5f, 18f), Height = 3f, Loot = 1, Lamps = new[] { (8f, 15.2f, 0.5f) },
                        A = new[] { "@cafe_table 6.7 14.2 0", "jp_bar n 6.3", "jp_booth n 8.3", "jp_booth e 14.6" },
                        B = new[] { "@cafe_table 9.4 14.8 0", "jp_bar s 7.4", "jp_booth n 7", "chalkboard w 15.4" },
                        C = new[] { "@cafe_table 8.4 16.25 0", "jp_booth s 8", "jp_booth w 16.4" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(11f, 15f, 13f, 18f), Height = 3f, Loot = 1, Lamps = new[] { (13f, 15.6f, 0.4f) },
                        A = new[] { "counter_upper n 13.1", "counter_sink n 14.2", "stove e 15.8", "prep_table s 11.95", "fridge w 14.3", "trash w 15.8" },
                        B = new[] { "counter_upper n 14.2", "stove n 12.8", "counter_sink e 15.8", "fridge s 11.7", "pantry_shelf w 14.6", "trash w 15.8" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Shop", X = 5f, Z = 9.2f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Lobby", B = "Office", X = 3.4f, Z = 12.5f },
                    new() { A = "Office", B = "Diner", X = 5f, Z = 13.6f, Along = true },
                    new() { A = "Shop", B = "Main", X = 12f, Z = 9.4f, Along = true, Width = 2f, Swing = 0.7 },
                    new() { A = "Stock", B = "Shop", X = 10f, Z = 6f },
                    new() { A = "Stock", B = "Laundry", X = 12f, Z = 2.2f, Along = true },
                    new() { A = "Diner", B = "Kitchen", X = 11f, Z = 16.8f, Along = true },
                    new() { A = "Main", B = "Kitchen", X = 13.7f, Z = 13f },
                    new() { A = "Kitchen", B = "West", X = 15f, Z = 14.4f, Along = true },
                    new() { A = "Main", B = "West", X = 15f, Z = 10.6f, Along = true, Width = 2f, Swing = 1, Double = true },
                },
                Peep = new() { A = "Shop", B = "Diner", X = 10f, Z = 12.5f },
            },
            // the lane runs across, the konbini fills the block between it and the inn
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Lobby", Area = MapArea.Hall, Rect = R(0f, 5f, 7.5f, 12.5f), Height = 4f, Lamps = new[] { (2.6f, 10f, 1f) },
                        A = new[] { "bench s 1.5", "plant n 1.8" },
                        B = new[] { "jp_gachapon n 3", "trash n 1.8" },
                    },
                    new()
                    {
                        Key = "Main", Area = MapArea.Hall, Rect = R(5f, 8f, 4f, 16f), Height = 4.4f, Loot = 1, FloorLike = MapArea.Storage, Lamps = new[] { (6.5f, 7f, 0.5f), (6.5f, 12.6f, 1f) },
                        A = new[] { "street_bench e 6.3", "vending e 13.4", "spots s 5.7", "jp_gachapon w 8.2" },
                        B = new[] { "vending w 7.9", "jp_getabako e 13.4", "payphone_stand s 5.6", "spots s 7.2" },
                    },
                    new()
                    {
                        Key = "Bend", Area = MapArea.Hall, Rect = R(8f, 15f, 4f, 6.5f), Height = 3.2f, Corridor = true, Lamps = new[] { (11.6f, 5.2f, 0.6f) },
                        A = new[] { "jp_getabako n 11.2" }, B = new[] { "bench n 11" },
                    },
                    new()
                    {
                        Key = "Shop", Area = MapArea.Shop, Rect = R(8f, 15f, 6.5f, 13f), Height = 3.6f, Loot = 1, Lamps = new[] { (11.4f, 9.6f, 0.75f) },
                        A = new[] { "@konbini_shelf 11.6 10.4 0", "@konbini_shelf 11.6 8.6 180", "fridge n 13.3", "fridge n 10.3", "register_counter w 11.2", "jp_magazines s 9.4", "cash_machine e 8.1", "pantry_shelf s 11.9" },
                        B = new[] { "@konbini_shelf 11 9.6 270", "@konbini_shelf 13 9.6 90", "fridge s 10.4", "fridge s 11.4", "register_counter w 11.2", "jp_magazines n 13.6", "cash_machine e 8.1", "milk_crates n 9.4" },
                        C = new[] { "@konbini_shelf 12 9.6 0", "fridge s 12", "fridge s 11.1", "register_counter s 10", "jp_magazines w 11.4", "pantry_shelf n 14", "wet_floor n 9.6" },
                    },
                    new()
                    {
                        Key = "Stock", Area = MapArea.Storage, Rect = R(9f, 15f, 13f, 17.5f), Height = 3.2f, Loot = 1, Lamps = new[] { (12f, 15.4f, 0.3f) },
                        A = new[] { "steel_shelf n 10", "steel_shelf n 11.1", "pg_sake n 12.8", "cardboard_boxes w 14", "crate_plastic n 14.3", "hand_truck s 13.8" },
                        B = new[] { "steel_shelf_wide n 11", "crate_wood n 13.2", "cardboard_boxes w 14.2", "milk_crates s 13.8" },
                    },
                    new()
                    {
                        Key = "Diner", Area = MapArea.Dining, Rect = R(0f, 5f, 12.5f, 18.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 15.4f, 0.5f) },
                        A = new[] { "jp_bar n 2.6", "jp_booth w 14", "jp_booth w 16.1", "coffee_cart s 2.8" },
                        B = new[] { "jp_bar w 14.6", "jp_booth n 1.3", "jp_booth s 2.3", "chalkboard s 4" },
                        C = new[] { "jp_booth w 13.9", "@cafe_table 1.6 16.6 0", "@cafe_table 3.2 16.8 0", "register_counter s 3.6" },
                    },
                    new()
                    {
                        Key = "Kitchen", Area = MapArea.Kitchen, Rect = R(5f, 9f, 16f, 20.5f), Height = 3f, Loot = 1, Lamps = new[] { (7f, 18.2f, 0.4f) },
                        A = new[] { "counter_sink n 6", "counter_upper n 7.1", "stove n 8.2", "fridge e 18.2", "prep_table e 17", "trash w 19.2" },
                        B = new[] { "stove n 6", "counter_upper n 7.1", "counter_sink n 8.2", "fridge e 17", "pantry_shelf e 18.4", "trash w 19.2" },
                    },
                    new()
                    {
                        Key = "Office", Area = MapArea.Office, Rect = R(0f, 5f, 3f, 7.5f), Height = 3f, Loot = 1, Lamps = new[] { (2.6f, 5f, 0.5f) },
                        A = new[] { "desk w 4.9", "@chair_desk 1.45 4.9 270", "filing s 1.2", "wardrobe s 3", "safe w 6.9" },
                        B = new[] { "@school_desk 2.7 4.6 0", "lockers s 1.4", "laptop_desk w 4.9", "bookcase_low s 3.6", "safe w 6.9" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Lobby", B = "Main", X = 5f, Z = 10.4f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Office", B = "Lobby", X = 3.6f, Z = 7.5f },
                    new() { A = "Office", B = "Main", X = 5f, Z = 6.2f, Along = true },
                    new() { A = "Diner", B = "Main", X = 5f, Z = 14.6f, Along = true, Width = 2f, Swing = 0.7 },
                    new() { A = "Main", B = "Kitchen", X = 7f, Z = 16f },
                    new() { A = "Diner", B = "Kitchen", X = 5f, Z = 17.4f, Along = true },
                    new() { A = "Main", B = "Shop", X = 8f, Z = 9f, Along = true, Width = 2f, Swing = 0.7, Double = true },
                    new() { A = "Main", B = "Bend", X = 8f, Z = 5.25f, Along = true, Width = 2.5f, Open = true },
                    new() { A = "Shop", B = "Stock", X = 11.6f, Z = 13f },
                    new() { A = "Shop", B = "West", X = 15f, Z = 11f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Stock", B = "West", X = 15f, Z = 14.8f, Along = true },
                    new() { A = "Bend", B = "Laundry", X = 13f, Z = 4f },
                    new() { A = "Bend", B = "West", X = 15f, Z = 5.25f, Along = true, Width = 2f },
                },
                Peep = new() { A = "Bend", B = "Shop", X = 13.6f, Z = 6.5f },
            },
        };

        // The guest rooms: they meet the two stairs, (16, 21) and (26, 21).
        private static readonly Wing[] Homes =
        {
            // a corridor from one stair to the other, the banquet room behind it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(15f, 21f, 21f, 23f), Floor = Up, Height = 3f, Corridor = true, WallLike = MapArea.Living, Tint = Paper, Lamps = new[] { (18.6f, 22f, 0.5f) }, A = Bare, B = Bare,
                    },
                    new()
                    {
                        Key = "Upper2", Area = MapArea.Hall, Rect = R(21f, 27f, 21f, 23f), Floor = Up, Height = 3f, Corridor = true, WallLike = MapArea.Living, Tint = Paper, Lamps = new[] { (23.6f, 22f, 0.4f) }, A = Bare, B = Bare,
                    },
                    new()
                    {
                        Key = "Banquet", Area = MapArea.Living, Rect = R(15f, 22f, 23f, 29f), Floor = Up, Height = 3.4f, Loot = 4, Lamps = new[] { (18.4f, 25.8f, 0.6f) }, Cores = new[] { R(18.3f, 18.7f, 28.1f, 29f) },
                        A = new[] { "wardrobe w 27.6", "@jp_banquet 17.2 25.9 90", "@jp_banquet 19.9 25.9 90", "tv_cabinet n 20.4", "spots e 24.5", "jp_byobu n 16.9", "jp_tansu e 28" },
                        B = new[] { "wardrobe w 27.4", "@jp_banquet 18.5 25.5 0", "katana_chest s 20.6", "pg_war_drum n 16.9", "tv_cabinet n 19.5", "spots e 28.2" },
                    },
                    new()
                    {
                        Key = "Guest1", Area = MapArea.Bedroom, Rect = R(9f, 15f, 21f, 26f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (12f, 23.4f, 0.3f) },
                        A = new[] { "futon_bed w 22.6", "futon_bed w 24", "tv_cabinet_doors n 12", "jp_tansu s 11.4", "nightstand_wood w 25.2", "lamp_square n 13.6" },
                        B = new[] { "futon_bed n 10.2", "futon_bed n 11.6", "vintage_drawer s 12.9", "spots w 21.8", "jp_byobu s 11", "jp_butsudan w 23", "nightstand_wood n 12.6" },
                    },
                    new()
                    {
                        Key = "Guest2", Area = MapArea.Bedroom, Rect = R(22f, 28f, 23f, 28f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (25f, 25.4f, 0.3f) },
                        A = new[] { "wardrobe n 27", "@jp_kotatsu 24.6 25.2 0", "futon_bed e 24.4", "tv_cabinet n 24.6", "spots w 24.9", "jp_tansu e 25.5", "lamp_square e 26.2" },
                        B = new[] { "wardrobe n 26.4", "futon_bed e 24.2", "futon_bed e 25.3", "jp_tansu n 24.4", "display_shelves s 26.9", "nightstand_wood e 26.5" },
                    },
                    new()
                    {
                        Key = "Guest3", Area = MapArea.Living, Rect = R(17f, 21.5f, 16f, 21f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (19.2f, 18.4f, 0.3f) },
                        A = new[] { "@jp_kotatsu 19 18.2 0", "tv_cabinet s 19.8", "spots e 17.2", "jp_butsudan s 18", "wood_shelves w 19.4" },
                        B = new[] { "@jp_tea_table 19.1 18.4 0", "spots e 16.9", "lounge_chair_kn s 19.3", "jp_tansu s 18.2", "jp_byobu w 18.2", "display_shelves e 18.2" },
                    },
                    new()
                    {
                        Key = "Linen", Area = MapArea.Storage, Rect = R(21.5f, 25f, 16f, 21f), Floor = Up, Height = 3f, Loot = 2, WallLike = MapArea.Kitchen, Lamps = new[] { (23.2f, 18.4f, 0.3f) },
                        A = new[] { "jp_futon_shelf e 18", "jp_futon_shelf s 22.8", "step_ladder e 19.7", "steel_shelf w 18.2", "cardboard_boxes w 17.4" },
                        B = new[] { "jp_futon_shelf w 17.6", "steel_shelf e 17.4", "steel_shelf e 18.5", "pg_teoke s 23.2", "plastic_container e 19.8" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(27f, 30f, 20.5f, 23f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (28.6f, 21.7f, 0.4f) },
                        A = new[] { "toilet e 22.3", "bath_sink e 21.4", "bath_cabinet n 28.6" },
                        B = new[] { "bathtub e 21.6", "toilet n 28.5", "bath_sink s 27.5" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairWest", B = "Upper", X = 16f, Z = 21f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Upper2", X = 26f, Z = 21f, Width = 2f, Open = true },
                    new() { A = "Upper", B = "Upper2", X = 21f, Z = 22f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Upper", B = "Banquet", X = 17f, Z = 23f, Width = 2f },
                    new() { A = "Guest1", B = "Upper", X = 15f, Z = 22f, Along = true },
                    new() { A = "Guest1", B = "Banquet", X = 15f, Z = 25f, Along = true },
                    new() { A = "Upper", B = "Guest3", X = 19.4f, Z = 21f },
                    new() { A = "Upper2", B = "Linen", X = 23.2f, Z = 21f },
                    new() { A = "Upper2", B = "Guest2", X = 24.6f, Z = 23f },
                    new() { A = "Banquet", B = "Guest2", X = 22f, Z = 26.6f, Along = true },
                    new() { A = "Upper2", B = "Bath", X = 27f, Z = 22f, Along = true },
                },
                Hole = new() { A = "Guest3", B = "Linen", X = 21.5f, Z = 19.9f, Along = true }, Breaks = false,
            },
            // the west stair ends in a square landing, the east one in a guest room
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(14f, 19f, 21f, 24.5f), Floor = Up, Height = 3f, WallLike = MapArea.Living, Tint = Paper, Lamps = new[] { (17f, 22.8f, 0.5f) },
                        A = new[] { "jp_getabako n 15.4", "pg_andon w 23.1" },
                        B = new[] { "katana_chest n 15.5", "lantern n 14.4" },
                    },
                    new()
                    {
                        Key = "Guest1", Area = MapArea.Bedroom, Rect = R(8f, 14f, 21f, 26f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (11f, 23.4f, 0.3f) },
                        A = new[] { "@jp_kotatsu 11.6 23.4 0", "futon_bed w 22.6", "futon_bed w 23.9", "tv_cabinet n 12", "spots n 10.3", "jp_tansu n 9.3", "nightstand_wood w 24.9" },
                        B = new[] { "wardrobe s 12", "@jp_tea_table 11.2 22.9 0", "futon_bed n 9.2", "futon_bed n 10.5", "spots n 11.5", "jp_tansu s 8.8", "jp_byobu s 10.2" },
                    },
                    new()
                    {
                        Key = "Guest3", Area = MapArea.Living, Rect = R(14f, 19f, 24.5f, 28.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (16f, 26.4f, 0.3f) },
                        A = new[] { "wardrobe n 17", "@jp_kotatsu 15.4 27.2 0", "spots n 18.2", "jp_butsudan s 15.7", "wood_shelves w 26.7" },
                        B = new[] { "wardrobe n 17", "@jp_tea_table 16 26.4 0", "spots n 14.7", "lounge_chair_kn n 15.6", "jp_tansu s 15.8" },
                    },
                    new()
                    {
                        Key = "Banquet", Area = MapArea.Living, Rect = R(19f, 24f, 21f, 28.5f), Floor = Up, Height = 3.4f, Loot = 4, Lamps = new[] { (21.5f, 25f, 0.6f) },
                        A = new[] { "@jp_banquet 21.6 25.6 90", "jp_byobu n 20.4", "tv_cabinet n 22.6", "jp_tansu s 20.4", "wardrobe e 22.1", "spots s 22" },
                        B = new[] { "@jp_banquet 21.6 26 0", "pg_war_drum s 20.7", "tv_cabinet n 22.4", "spots e 22.4", "jp_byobu s 22.4", "jp_tansu n 20.4" },
                    },
                    new()
                    {
                        Key = "Guest2", Area = MapArea.Bedroom, Rect = R(24f, 30f, 21f, 26f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (27.6f, 23.8f, 0.3f) },
                        A = new[] { "wardrobe n 26", "@jp_tea_table 26 23.2 90", "futon_bed n 28.6", "futon_bed n 27.3", "jp_tansu s 28.4", "nightstand_wood n 24.9", "lamp_square n 24.5" },
                        B = new[] { "wardrobe n 26", "@jp_kotatsu 27.4 23.8 0", "futon_bed n 28.7", "tv_cabinet e 24.5", "spots s 27.6", "jp_tansu n 27.4" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(30f, 33f, 21.5f, 24.5f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (31.6f, 23f, 0.4f) },
                        A = new[] { "bathtub e 22.6", "toilet e 23.7", "bath_sink n 31.3" },
                        B = new[] { "shower e 22.3", "toilet e 23.7", "bath_sink n 31.4", "bath_cabinet s 31.5" },
                    },
                    new()
                    {
                        Key = "Linen", Area = MapArea.Storage, Rect = R(17f, 21f, 17f, 21f), Floor = Up, Height = 3f, Loot = 2, WallLike = MapArea.Kitchen, Lamps = new[] { (19f, 18.8f, 0.3f) },
                        A = new[] { "jp_futon_shelf s 18.4", "steel_shelf e 18.4", "steel_shelf e 19.5", "cardboard_boxes s 19.9" },
                        B = new[] { "jp_futon_shelf e 18.6", "steel_shelf s 17.9", "pg_teoke s 19.2", "step_ladder w 18.6" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairWest", B = "Upper", X = 16f, Z = 21f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Guest2", X = 26f, Z = 21f, Width = 2f, Swing = 1 },
                    new() { A = "Guest1", B = "Upper", X = 14f, Z = 22f, Along = true },
                    new() { A = "Upper", B = "Banquet", X = 19f, Z = 23.2f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Upper", B = "Linen", X = 18f, Z = 21f },
                    new() { A = "Upper", B = "Guest3", X = 17.2f, Z = 24.5f },
                    new() { A = "Guest3", B = "Banquet", X = 19f, Z = 26.4f, Along = true },
                    new() { A = "Banquet", B = "Guest2", X = 24f, Z = 24.4f, Along = true },
                    new() { A = "Guest2", B = "Bath", X = 30f, Z = 22.8f, Along = true },
                },
                Hole = new() { A = "Guest1", B = "Guest3", X = 14f, Z = 25.25f, Along = true }, Breaks = false,
            },
            // the west stair comes up in the banquet room itself
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Banquet", Area = MapArea.Living, Rect = R(15f, 23f, 21f, 28f), Floor = Up, Height = 3.4f, Loot = 4, Lamps = new[] { (17.4f, 24.6f, 0.6f), (21.2f, 24.6f, 0.4f) }, Cores = new[] { R(18.8f, 19.2f, 21f, 22.2f), R(18.8f, 19.2f, 26.8f, 28f) },
                        A = new[] { "wardrobe s 20", "@jp_banquet 17.1 24.9 90", "@jp_banquet 21 24.6 90", "tv_cabinet n 20.7", "spots n 18.3", "jp_byobu n 16.6", "jp_tansu e 24" },
                        B = new[] { "wardrobe s 20", "@jp_banquet 18.6 24.6 0", "katana_chest n 17.9", "pg_war_drum n 16.2", "tv_cabinet e 25.3", "spots w 24.3", "jp_byobu n 21" },
                    },
                    new()
                    {
                        Key = "Guest1", Area = MapArea.Bedroom, Rect = R(10f, 15f, 22f, 27f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (12.4f, 24.4f, 0.3f) },
                        A = new[] { "futon_bed w 23.4", "futon_bed w 24.7", "tv_cabinet s 12.4", "spots n 13.3", "jp_tansu n 12", "nightstand_wood w 25.7" },
                        B = new[] { "futon_bed w 22.8", "wardrobe s 13.1", "@jp_kotatsu 12 24.3 0", "spots n 11.7", "jp_tansu n 12.7", "jp_butsudan s 14.3" },
                    },
                    new()
                    {
                        Key = "Upper", Area = MapArea.Hall, Rect = R(23f, 28f, 21f, 23.5f), Floor = Up, Height = 3f, WallLike = MapArea.Living, Tint = Paper, Lamps = new[] { (25.6f, 22.2f, 0.5f) },
                        A = new[] { "pg_andon n 26.5" },
                        B = new[] { "lantern n 26.6" },
                    },
                    new()
                    {
                        Key = "Guest2", Area = MapArea.Bedroom, Rect = R(23f, 28f, 23.5f, 28.5f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (25.4f, 26f, 0.3f) },
                        A = new[] { "futon_bed e 27", "futon_bed w 25.3", "jp_tansu s 26.8", "nightstand_wood n 26.5", "lamp_square n 27.4" },
                        B = new[] { "futon_bed e 27.6", "wardrobe s 26", "@jp_kotatsu 25 26.5 0", "jp_tansu n 23.8" },
                    },
                    new()
                    {
                        Key = "Linen", Area = MapArea.Storage, Rect = R(28f, 31.5f, 24.5f, 28.5f), Floor = Up, Height = 3f, Loot = 2, WallLike = MapArea.Kitchen, Lamps = new[] { (29.8f, 26.4f, 0.3f) },
                        A = new[] { "jp_futon_shelf n 29.6", "steel_shelf e 26", "steel_shelf e 27.1", "cardboard_boxes s 30.8" },
                        B = new[] { "jp_futon_shelf e 26.6", "steel_shelf n 29.2", "pg_teoke s 30.4", "step_ladder n 30.5" },
                    },
                    new()
                    {
                        Key = "Bath", Area = MapArea.Bath, Rect = R(28f, 31.5f, 21f, 24.5f), Floor = Up, Height = 3f, Loot = 1, Lamps = new[] { (29.8f, 22.7f, 0.4f) },
                        A = new[] { "bathtub n 30", "bath_sink e 22.8", "toilet e 21.8" },
                        B = new[] { "shower n 30.7", "toilet e 22.8", "bath_sink e 21.8", "bath_cabinet n 29.4" },
                    },
                    new()
                    {
                        Key = "Guest3", Area = MapArea.Living, Rect = R(19f, 25f, 16f, 21f), Floor = Up, Height = 3f, Loot = 2, Lamps = new[] { (22f, 18.4f, 0.3f) },
                        A = new[] { "@jp_kotatsu 21.4 18.6 0", "tv_cabinet s 21.4", "jp_butsudan s 20", "wood_shelves w 19.4", "jp_tansu s 23.6", "spots n 19.8" },
                        B = new[] { "@jp_tea_table 21.8 18.6 0", "jp_byobu s 20.4", "display_shelves w 18.6", "jp_tansu s 22.6", "lounge_chair_kn e 18.4", "spots s 24.2" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "StairWest", B = "Banquet", X = 16f, Z = 21f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "StairEast", B = "Upper", X = 26f, Z = 21f, Width = 2f, Open = true },
                    new() { A = "Guest1", B = "Banquet", X = 15f, Z = 25.6f, Along = true },
                    new() { A = "Banquet", B = "Upper", X = 23f, Z = 22.25f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Banquet", B = "Guest2", X = 23f, Z = 27f, Along = true },
                    new() { A = "Upper", B = "Guest2", X = 24.4f, Z = 23.5f },
                    new() { A = "Upper", B = "Guest3", X = 24f, Z = 21f },
                    new() { A = "Banquet", B = "Guest3", X = 21.6f, Z = 21f },
                    new() { A = "Upper", B = "Bath", X = 28f, Z = 22.2f, Along = true },
                    new() { A = "Guest2", B = "Linen", X = 28f, Z = 25.6f, Along = true },
                },
            },
        };

        // The bath house: it meets the garden's door (25, 10), the foot of the south slope (27, 5) and that of the way out (25, 2).
        private static readonly Wing[] Cellars =
        {
            // the changing room is the middle of it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(25f, 29f, 1f, 3f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (27.6f, 2f, 0.4f) }, A = Bare, B = Bare,
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(27f, 29f, 3f, 9f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (28f, 7.4f, 0.5f) }, A = new[] { "steam_pipe w 7.6" }, B = new[] { "steam_pipe w 7.2" },
                    },
                    new()
                    {
                        Key = "Changing", Area = MapArea.Utility, Rect = R(25f, 31f, 9f, 14f), Floor = Down, Height = 3f, Loot = 2, FloorLike = MapArea.Living, WallLike = MapArea.Bath, Lamps = new[] { (28.4f, 11.4f, 0.6f) },
                        A = new[] { "@bench 28.4 11.5 90", "pg_platform_scale s 30.2", "vending n 25.9", "jp_getabako n 27.4", "jp_basket_shelf w 12.3" },
                        B = new[] { "@bench 28.2 11.4 0", "lockers n 26.6", "vending s 29.5", "spots s 26.7", "jp_basket_shelf w 12.3", "bath_sink e 13.2" },
                    },
                    new()
                    {
                        Key = "Bathhall", Area = MapArea.Bath, Rect = R(31f, 38f, 8f, 15f), Floor = Down, Height = 4.2f, Loot = 2, Tint = Steam, Lamps = new[] { (33.2f, 11.6f, 0.6f), (36.4f, 11.6f, 0.4f) },
                        A = new[] { "@jp_ofuro 36.1 12.6 90", "jp_wash e 9", "jp_wash s 35", "jp_wash w 9", "pg_teoke e 10.3" },
                        B = new[] { "@jp_ofuro 35.6 11.4 0", "jp_wash n 35.7", "jp_wash e 9", "jp_wash e 13.3", "pg_teoke s 31.7" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(29f, 34f, 4f, 8f), Floor = Down, Height = 3.4f, Loot = 1, Tint = Ember, Lamps = new[] { (31.6f, 6f, 0.6f) },
                        A = new[] { "jp_boiler n 31", "steam_pipe s 31.3", "switch_cabinet s 30.4", "drum_red n 29.9" },
                        B = new[] { "jp_boiler n 30.9", "steam_pipe n 30", "drum_blue s 29.9", "enclosure s 30.6" },
                    },
                    new()
                    {
                        Key = "Arcade", Area = MapArea.Living, Rect = R(29f, 34f, -1f, 4f), Floor = Down, Height = 3f, Loot = 4, Tint = Neon, FloorLike = MapArea.Shop, WallLike = MapArea.Shop, Lamps = new[] { (31.6f, 1.6f, 1f) },
                        A = new[] { "@jp_pachinko 31.5 2.2 180", "jp_pachinko s 30.4", "jp_pachinko s 32.2", "spots e 0.7", "jp_gachapon n 31" },
                        B = new[] { "spot s 32.8", "jp_pachinko n 30.7", "jp_pachinko s 30.6", "tv_cabinet w 0", "spots e 0.7" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(34f, 39f, 0f, 8f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (35.4f, 4.2f, 0.5f) },
                        A = new[] { "wardrobe e 6", "@steel_shelf_wide 36.6 4.9 90", "steel_shelf_wide e 2.4", "spot n 36.9", "pg_sake s 36.4", "crate_military s 34.9", "cardboard_boxes n 34.7" },
                        B = new[] { "@pg_sake 36.4 4.4 0", "steel_shelf_wide e 4", "steel_shelf s 36", "wardrobe e 6.8", "spot s 38", "pg_teoke n 36.4", "crate_wood n 35" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(27f, 31f, 14f, 19f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (29f, 16.4f, 0.4f) },
                        A = new[] { "wardrobe w 16", "@chair_desk 28.2 17.6 0", "desk n 28.2", "spots n 29.4", "filing n 30.1", "bookcase e 14.7" },
                        B = new[] { "wardrobe w 16.4", "sofa_small n 28.2", "laptop_desk n 29.7", "spots w 15.2", "bookcase_doors e 14.7", "filing e 15.5" },
                    },
                    new()
                    {
                        Key = "Repair", Area = MapArea.Workshop, Rect = R(31f, 37f, 15f, 19.5f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (34f, 17f, 0.4f) },
                        A = new[] { "work_table n 32", "work_table n 33.4", "tool_chest n 34.9", "steel_shelf_wide e 17.4", "storage_cart s 35.6", "spots s 32" },
                        B = new[] { "steel_shelf n 32.1", "work_table n 33.8", "tool_chest n 35.3", "@long_table 34 17 0", "tool_cart e 17", "plastic_container s 35.8" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "WayOut", B = "Under", X = 25f, Z = 2f, Along = true, Width = 2f, Open = true },
                    new() { A = "Under", B = "Under2", X = 28f, Z = 3f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Down", B = "Under2", X = 27f, Z = 5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Garden", B = "Changing", X = 25f, Z = 10.4f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Under2", B = "Changing", X = 28f, Z = 9f },
                    new() { A = "Changing", B = "Bathhall", X = 31f, Z = 11.4f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Under2", B = "Boiler", X = 29f, Z = 6f, Along = true },
                    new() { A = "Boiler", B = "Bathhall", X = 33f, Z = 8f },
                    new() { A = "Under", B = "Arcade", X = 29f, Z = 2f, Along = true },
                    new() { A = "Arcade", B = "Warehouse", X = 34f, Z = 2.4f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Boiler", B = "Warehouse", X = 34f, Z = 5.4f, Along = true },
                    new() { A = "Changing", B = "Lounge", X = 29.4f, Z = 14f },
                    new() { A = "Bathhall", B = "Repair", X = 33.8f, Z = 15f, Width = 2f, Swing = 0.6 },
                    new() { A = "Lounge", B = "Repair", X = 31f, Z = 17f, Along = true },
                },
                Links = new Draft[]
                {
                    new()
                    {
                        Key = "Foot", Area = MapArea.Hall, Rect = R(25f, 29f, -2f, 1f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (27f, -0.6f, 0.4f) },
                        A = Bare,
                        B = Bare,
                    },
                },
                LinkWays = new Way[]
                {
                    new() { A = "Foot", B = "Under", X = 27.6f, Z = 1f, Width = 2f, Open = true },
                },
                Hole = new() { A = "Boiler", B = "Arcade", X = 32.6f, Z = 4f }, Breaks = true,
            },
            // a corridor from the garden to the bath, the store straight at the foot of the way out
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(25f, 32f, 9f, 11f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (29.6f, 10f, 0.4f) }, A = new[] { "steam_pipe s 30.6" }, B = new[] { "steam_pipe n 26.4" },
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(27f, 29f, 3f, 9f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (28f, 7f, 0.5f) }, A = Bare, B = Bare,
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(25f, 33f, -2f, 3f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (29.6f, 0.8f, 0.5f) },
                        A = new[] { "wardrobe s 31.8", "@steel_shelf_wide 30.5 0.45 90", "steel_shelf_wide s 28.4", "spot n 26.1", "pg_sake w 0.2", "crate_military s 30.2", "cardboard_boxes e -0.3" },
                        B = new[] { "wardrobe s 31.6", "@crate_stack 29.4 0.8 0", "steel_shelf_wide s 27.4", "steel_shelf_wide s 29.7", "spot n 30.2" },
                    },
                    new()
                    {
                        Key = "Changing", Area = MapArea.Utility, Rect = R(27f, 32f, 11f, 16f), Floor = Down, Height = 3f, Loot = 2, FloorLike = MapArea.Living, WallLike = MapArea.Bath, Lamps = new[] { (29.4f, 13.6f, 0.6f) },
                        A = new[] { "@bench 29.6 13.5 90", "pg_platform_scale s 31.1", "vending n 28", "jp_getabako w 12", "jp_basket_shelf w 13.5" },
                        B = new[] { "@bench 29.8 13.5 90", "lockers w 13.2", "vending w 15", "spots s 31.3", "jp_basket_shelf n 28.7", "bath_sink e 15.3" },
                    },
                    new()
                    {
                        Key = "Bathhall", Area = MapArea.Bath, Rect = R(32f, 39f, 9f, 16f), Floor = Down, Height = 4.2f, Loot = 2, Tint = Steam, Lamps = new[] { (34.2f, 12.6f, 0.6f), (37.4f, 12.6f, 0.4f) },
                        A = new[] { "@jp_ofuro 36.9 13 90", "jp_wash n 33.4", "jp_wash n 35.1", "jp_wash s 34", "pg_teoke e 9.8" },
                        B = new[] { "@jp_ofuro 36 13.2 0", "jp_wash s 34", "jp_wash e 10.4", "pg_teoke n 33", "jp_wash n 37.6" },
                    },
                    new()
                    {
                        Key = "Repair", Area = MapArea.Workshop, Rect = R(29f, 34f, 3f, 9f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (31.6f, 6.2f, 0.4f) },
                        A = new[] { "@long_table 31.4 5.8 0", "work_table n 30", "work_table n 31.3", "tool_chest n 32.7", "spots s 30.4", "steel_shelf e 3.8" },
                        B = new[] { "steel_shelf_wide n 30.4", "storage_cart s 30.3", "tool_cart w 5.1", "drill_bench n 32.2", "work_table e 4.8" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(34f, 39f, 3f, 9f), Floor = Down, Height = 3.4f, Loot = 1, Tint = Ember, Lamps = new[] { (36.6f, 6.4f, 0.6f) },
                        A = new[] { "jp_boiler e 7.4", "steam_pipe n 34.9", "switch_cabinet e 5.2", "drum_red n 37.4", "enclosure s 34.7" },
                        B = new[] { "jp_boiler e 6", "steam_pipe s 34.6", "steel_shelf n 37.4", "drum_blue n 38.3", "enclosure e 7.8" },
                    },
                    new()
                    {
                        Key = "Arcade", Area = MapArea.Living, Rect = R(33f, 39f, -2f, 3f), Floor = Down, Height = 3f, Loot = 4, Tint = Neon, FloorLike = MapArea.Shop, WallLike = MapArea.Shop, Lamps = new[] { (36f, 0.6f, 1f) },
                        A = new[] { "jp_pachinko s 34.6", "jp_pachinko s 36.4", "@jp_pachinko 36.2 1 180", "spot e 0.4", "spots s 38", "jp_gachapon n 34.2" },
                        B = new[] { "jp_pachinko n 35", "jp_pachinko s 35.4", "jp_pachinko s 37.2", "sofa_small e 0.6", "spot s 33.9" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(27f, 33f, 16f, 20.5f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (30f, 18.2f, 0.4f) },
                        A = new[] { "desk n 28.6", "@chair_desk 28.6 19 0", "bookcase_doors n 30.2", "wardrobe n 31.6", "filing w 17.4", "spots s 32.2" },
                        B = new[] { "@long_table 30 18.4 0", "bookcase_wide n 29", "wardrobe n 31.6", "filing w 17", "sofa_small e 17.6", "spots w 18.4" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "WayOut", B = "Warehouse", X = 25f, Z = 2f, Along = true, Width = 2f, Open = true },
                    new() { A = "Down", B = "Under2", X = 27f, Z = 5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Garden", B = "Under", X = 25f, Z = 10f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Under2", B = "Under", X = 28f, Z = 9f, Width = 2f, Swing = 0.5 },
                    new() { A = "Under2", B = "Warehouse", X = 28f, Z = 3f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Under", B = "Changing", X = 29.2f, Z = 11f },
                    new() { A = "Under", B = "Bathhall", X = 32f, Z = 10f, Along = true, Width = 2f, Swing = 0.6, Double = true },
                    new() { A = "Changing", B = "Bathhall", X = 32f, Z = 13.6f, Along = true },
                    new() { A = "Under2", B = "Repair", X = 29f, Z = 6.6f, Along = true },
                    new() { A = "Repair", B = "Boiler", X = 34f, Z = 6.4f, Along = true },
                    new() { A = "Boiler", B = "Bathhall", X = 36f, Z = 9f },
                    new() { A = "Warehouse", B = "Arcade", X = 33f, Z = 1.2f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Arcade", B = "Boiler", X = 37.4f, Z = 3f },
                    new() { A = "Changing", B = "Lounge", X = 30.4f, Z = 16f },
                },
                Hole = new() { A = "Repair", B = "Warehouse", X = 32f, Z = 3f }, Breaks = true,
            },
            // the garden opens straight onto the great bath
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Bathhall", Area = MapArea.Bath, Rect = R(25f, 33f, 7f, 14f), Floor = Down, Height = 4.2f, Loot = 2, Tint = Steam, Lamps = new[] { (27.4f, 10.4f, 0.6f), (31.2f, 10.4f, 0.4f) },
                        A = new[] { "@jp_ofuro 29.4 11.6 0", "jp_wash s 26.1", "jp_wash e 12.6", "jp_wash n 31.1", "pg_teoke n 26" },
                        B = new[] { "@jp_ofuro 29 10.8 90", "jp_wash n 26.4", "jp_wash e 12.4", "jp_wash e 10.6", "pg_teoke s 26" },
                    },
                    new()
                    {
                        Key = "Under", Area = MapArea.Hall, Rect = R(27f, 29f, 3f, 7f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (28f, 5f, 0.5f) }, A = Bare, B = Bare,
                    },
                    new()
                    {
                        Key = "Under2", Area = MapArea.Hall, Rect = R(25f, 32f, 1f, 3f), Floor = Down, Height = 2.8f, Corridor = true, Lamps = new[] { (29f, 2f, 0.4f) }, A = new[] { "steam_pipe n 29.7" }, B = new[] { "steam_pipe s 30.8" },
                    },
                    new()
                    {
                        Key = "Changing", Area = MapArea.Utility, Rect = R(29f, 34f, 3f, 7f), Floor = Down, Height = 3f, Loot = 2, FloorLike = MapArea.Living, WallLike = MapArea.Bath, Lamps = new[] { (31.4f, 5f, 0.6f) },
                        A = new[] { "jp_getabako n 32.9", "jp_basket_shelf s 32.9" },
                        B = new[] { "jp_basket_shelf s 32.9", "bath_sink s 29.6" },
                    },
                    new()
                    {
                        Key = "Boiler", Area = MapArea.Utility, Rect = R(33f, 38f, 7f, 12f), Floor = Down, Height = 3.4f, Loot = 1, Tint = Ember, Lamps = new[] { (35.6f, 9.4f, 0.6f) },
                        A = new[] { "jp_boiler n 35", "steam_pipe w 11", "switch_cabinet e 9.4", "drum_red n 37.4", "enclosure s 33.7" },
                        B = new[] { "jp_boiler e 9.6", "steam_pipe n 34.4", "drum_blue n 37.4", "steel_shelf n 35.8", "enclosure s 33.7" },
                    },
                    new()
                    {
                        Key = "Arcade", Area = MapArea.Living, Rect = R(34f, 39f, 1f, 7f), Floor = Down, Height = 3f, Loot = 4, Tint = Neon, FloorLike = MapArea.Shop, WallLike = MapArea.Shop, Lamps = new[] { (36.4f, 4f, 1f) },
                        A = new[] { "@jp_pachinko 36.6 3.6 270", "spot s 37", "jp_pachinko e 3", "jp_pachinko e 4.8", "spots e 6.2", "jp_gachapon e 1.7" },
                        B = new[] { "@jp_pachinko 36.8 4 0", "jp_pachinko s 37", "jp_pachinko n 37.4", "spot e 5", "spots e 2.4", "jp_gachapon e 3.4" },
                    },
                    new()
                    {
                        Key = "Repair", Area = MapArea.Workshop, Rect = R(32f, 37f, -4f, 1f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (34.6f, -1.6f, 0.4f) },
                        A = new[] { "work_table s 33.4", "work_table s 34.7", "tool_chest s 36.1", "steel_shelf_wide e -1.4", "spots n 33",  },
                        B = new[] { "@long_table 34.4 -1.5 0", "tool_cart e -1", "drill_bench s 33.4", "work_table s 35", "plastic_container n 32.7", "steel_shelf n 34" },
                    },
                    new()
                    {
                        Key = "Warehouse", Area = MapArea.Storage, Rect = R(25f, 32f, -4f, 1f), Floor = Down, Height = 3.8f, Loot = 4, Lamps = new[] { (28.6f, -1.6f, 0.5f) },
                        A = new[] { "wardrobe w -2.1", "@steel_shelf_wide 29.2 -1.6 90", "steel_shelf_wide s 26.8", "spot n 30.1", "pg_sake s 29.2", "crate_military s 31", "cardboard_boxes n 25.6" },
                        B = new[] { "wardrobe w -2.1", "@crate_stack 28.6 -1.4 0", "steel_shelf_wide s 26.8", "steel_shelf_wide s 29.4", "spot n 30.1", "pg_teoke s 31.2" },
                    },
                    new()
                    {
                        Key = "Lounge", Area = MapArea.Office, Rect = R(27f, 33f, 14f, 19f), Floor = Down, Height = 3f, Loot = 3, Lamps = new[] { (30f, 16.4f, 0.4f) },
                        A = new[] { "desk n 28.6", "@chair_desk 28.6 17.5 0", "bookcase_doors n 30.2", "wardrobe n 31.6", "filing w 15.4", "spots e 15" },
                        B = new[] { "@long_table 30.2 16.8 0", "bookcase_wide n 29", "wardrobe n 31.6", "filing w 15.4", "sofa_small e 16", "spots w 16.8" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "WayOut", B = "Under2", X = 25f, Z = 2f, Along = true, Width = 2f, Open = true },
                    new() { A = "Down", B = "Under", X = 27f, Z = 5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Garden", B = "Bathhall", X = 25f, Z = 10.4f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Under", B = "Under2", X = 28f, Z = 3f, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Under", B = "Bathhall", X = 28f, Z = 7f },
                    new() { A = "Under", B = "Changing", X = 29f, Z = 4.8f, Along = true },
                    new() { A = "Changing", B = "Bathhall", X = 31f, Z = 7f },
                    new() { A = "Changing", B = "Arcade", X = 34f, Z = 5f, Along = true, Width = 2f, Swing = 1 },
                    new() { A = "Bathhall", B = "Boiler", X = 33f, Z = 9f, Along = true },
                    new() { A = "Boiler", B = "Arcade", X = 35.8f, Z = 7f },
                    new() { A = "Under2", B = "Warehouse", X = 27f, Z = 1f, Width = 2f, Swing = 0 },
                    new() { A = "Warehouse", B = "Repair", X = 32f, Z = -1f, Along = true },
                    new() { A = "Repair", B = "Arcade", X = 35.4f, Z = 1f },
                    new() { A = "Bathhall", B = "Lounge", X = 29f, Z = 14f, Width = 2f, Swing = 1 },
                },
                Hole = new() { A = "Under2", B = "Changing", X = 31f, Z = 3f }, Breaks = false,
            },
        };

        // Stage 2 (2026-12-30): the pachinko parlour next door, out through the laundry: a counting room behind a power gate, the
        // workshop whose floor has fallen in, and a shrine under the night sky with two flights up to it. A second slope leads
        // back into the cellar.
        private static readonly Wing[] AnnexA =
        {
            // the prize counter by the slope, the parlour behind it; the workshop with the fallen floor leads round to the shrine
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Alley", Area = MapArea.Hall, Rect = R(12.5f, 14.5f, -8f, 0f), Height = 3.2f, Corridor = true, Lamps = new[] { (13.5f, -3f, 0.6f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Prize", Area = MapArea.Shop, Rect = R(14.5f, 19f, -4f, 0f), Height = 3f, Loot = 1, Tint = Paper, Lamps = new[] { (16.6f, -2f, 1f) },
                        A = new[] { "jp_prize n 16.4", "spots n 17.9" },
                        B = new[] { "jp_prize n 15.7", "spots n 17.2" },
                    },
                    new()
                    {
                        Key = "Drop", Area = MapArea.Hall, Rect = R(19f, 25f, -2f, 0f), Floor = Down, Height = 4.5f, Corridor = true, Lamps = new[] { (22f, -1f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Parlor", Area = MapArea.Shop, Rect = R(14.5f, 25f, -12f, -4f), Height = 3.4f, Loot = 4, Tint = Neon, Lamps = new[] { (17.4f, -7.6f, 1f), (21.8f, -8.6f, 0.5f) }, Cores = new[] { R(19.6f, 20.1f, -8.4f, -7.9f) },
                        A = new[] { "@jp_island 17.6 -8.2 90", "@jp_island 22.2 -8.2 90", "jp_pachinko s 17", "jp_pachinko s 19", "jp_balls s 21", "vending n 22.6", "spots n 20.4", "street_bench n 15.6" },
                        B = new[] { "@jp_island 17.4 -9.6 0", "@jp_island 22 -7.4 0", "jp_pachinko n 19.4", "jp_pachinko w -10", "jp_balls s 19.6", "jp_gachapon n 23.4", "spots s 21.4" },
                    },
                    new()
                    {
                        Key = "Count", Area = MapArea.Office, Rect = R(25f, 29.5f, -9f, -4.5f), Height = 3f, Loot = 2, Tint = Exit, Lamps = new[] { (27.4f, -6.8f, 1f) },
                        A = new[] { "spot e -7.8", "desk n 27", "pg_steel_shelf s 27.4", "spots e -6.6", "safe e -5.6" },
                        B = new[] { "spot s 26.6", "desk e -6.6", "pg_steel_shelf n 27", "spots e -8.3", "safe s 27.6" },
                    },
                    new()
                    {
                        Key = "Tuning", Area = MapArea.Workshop, Rect = R(25f, 30.5f, -17f, -9f), Height = 3.2f, Loot = 2, Tint = Ember, Lamps = new[] { (27.4f, -11f, 1f), (27f, -15.4f, 0.4f) }, Holes = new[] { R(28.3f, 30.5f, -14.4f, -12f) },
                        A = new[] { "work_table n 28.6", "jp_balls e -11", "steel_shelf s 28.6", "spots e -15.6", "crate_plastic s 26.2", "tool_chest w -13.1" },
                        B = new[] { "repair_bench n 28.6", "spots n 26.7", "jp_balls s 27.6", "steel_shelf e -16", "stool_folding e -11.2", "drill_bench w -13.1" },
                    },
                    new()
                    {
                        Key = "Steps", Area = MapArea.Hall, Rect = R(12.5f, 14.5f, -14f, -8f), Height = 4.6f, Corridor = true, Lamps = new[] { (13.5f, -11f, 0.4f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Yard", Area = MapArea.Storage, Rect = R(9f, 19f, -20f, -14f), Floor = Up, Height = 7f, Loot = 2, Tint = Moon, Sky = true, Lamps = new[] { (14.6f, -17f, 0.7f) },
                        A = new[] { "@jp_torii 11.6 -17 90", "jp_pine s 16.8", "spots e -17.1", "jp_tsukubai n 16.4", "pg_stone_lantern s 11", "pg_stone_lantern n 14.2" },
                        B = new[] { "@jp_torii 11.8 -17 90", "spots s 10.7", "jp_hokora n 16.8", "jp_bamboo s 16.4", "jp_tsukubai n 11", "pg_stone_lantern s 13.6" },
                    },
                    new()
                    {
                        Key = "Honden", Area = MapArea.Living, Rect = R(4f, 9f, -20f, -14f), Floor = Up, Height = 3f, Loot = 3, Tint = Paper, Lamps = new[] { (6.4f, -16.8f, 0.5f) },
                        A = new[] { "jp_saisen w -17", "pg_war_drum n 6.4", "jp_tansu s 5.4", "spots s 7", "pg_andon n 4.8" },
                        B = new[] { "jp_saisen w -16.6", "jp_byobu s 6.4", "pg_war_drum s 4.8", "spots n 5.2", "jp_tea_table n 7" },
                    },
                    new()
                    {
                        Key = "Steps2", Area = MapArea.Hall, Rect = R(19f, 25f, -16.5f, -14.5f), Height = 4.6f, Corridor = true, Lamps = new[] { (22f, -15.5f, 0.3f) },
                        A = Bare,
                        B = Bare,
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Laundry", B = "Alley", X = 13.4f, Z = 0f },
                    new() { A = "Alley", B = "Prize", X = 14.5f, Z = -2.4f, Along = true },
                    new() { A = "Alley", B = "Parlor", X = 14.5f, Z = -6f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Prize", B = "Parlor", X = 17.4f, Z = -4f },
                    new() { A = "Prize", B = "Drop", X = 19f, Z = -1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Drop", B = "?", X = 25f, Z = -1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Parlor", B = "Count", X = 25f, Z = -6.4f, Along = true, Width = 2f },
                    new() { A = "Parlor", B = "Tuning", X = 25f, Z = -10.6f, Along = true },
                    new() { A = "Alley", B = "Steps", X = 13.5f, Z = -8f, Width = 2f, Open = true },
                    new() { A = "Steps", B = "Yard", X = 13.5f, Z = -14f, Width = 2f, Open = true },
                    new() { A = "Tuning", B = "Steps2", X = 25f, Z = -15.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Steps2", B = "Yard", X = 19f, Z = -15.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Yard", B = "Honden", X = 9f, Z = -15.2f, Along = true },
                    new() { A = "Yard", B = "Honden", X = 9f, Z = -18.8f, Along = true },
                },
                Climbs = new Climb[]
                {
                    new() { Key = "Drop", X0 = 25f, Z0 = -1f, X1 = 19f, Z1 = -1f, Rise = -Down },
                    new() { Key = "Steps", X0 = 13.5f, Z0 = -8f, X1 = 13.5f, Z1 = -14f, Rise = Up },
                    new() { Key = "Steps2", X0 = 25f, Z0 = -15.5f, X1 = 19f, Z1 = -15.5f, Rise = Up },
                },
                Vault = "Count",
            },
            // the workshop comes first: round its hole to the parlour, with the prize counter and the staff room on either side of it
            new()
            {
                Rooms = new Draft[]
                {
                    new()
                    {
                        Key = "Alley", Area = MapArea.Hall, Rect = R(12.5f, 14.5f, -6.5f, 0f), Height = 3.2f, Corridor = true, Lamps = new[] { (13.5f, -3f, 0.6f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Tuning", Area = MapArea.Workshop, Rect = R(14.5f, 19f, -6f, 0f), Height = 3.2f, Loot = 1, Tint = Ember, Lamps = new[] { (17.4f, -4.6f, 1f) }, Holes = new[] { R(14.5f, 16.5f, -2.4f, 0f) },
                        A = new[] { "work_table e -3.6", "spots n 17.3" },
                        B = new[] { "step_ladder n 17.3", "jp_balls e -3.6" },
                    },
                    new()
                    {
                        Key = "Drop", Area = MapArea.Hall, Rect = R(19f, 25f, -2f, 0f), Floor = Down, Height = 4.5f, Corridor = true, Lamps = new[] { (22f, -1f, 0.5f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Parlor", Area = MapArea.Shop, Rect = R(19f, 28f, -12f, -4f), Height = 3.4f, Loot = 4, Tint = Neon, Lamps = new[] { (21.6f, -6.6f, 1f), (25.4f, -9.4f, 0.5f) }, Cores = new[] { R(23.4f, 23.9f, -8.4f, -7.9f) },
                        A = new[] { "@jp_island 21.8 -9 90", "@jp_island 25.4 -7.6 90", "jp_pachinko n 22", "jp_pachinko s 23.6", "vending n 24", "spots e -10.3", "jp_balls s 25.4" },
                        B = new[] { "@jp_island 23.6 -6.4 0", "@jp_island 23 -9.8 0", "jp_pachinko n 26.6", "street_bench s 25", "spots n 21", "jp_balls e -10.3", "jp_gachapon s 20.6" },
                    },
                    new()
                    {
                        Key = "Count", Area = MapArea.Office, Rect = R(28f, 32.5f, -10f, -5.5f), Height = 3f, Loot = 2, Tint = Exit, Lamps = new[] { (30.4f, -7.8f, 1f) },
                        A = new[] { "spot e -8.8", "desk n 30", "pg_steel_shelf s 30.4", "spots e -7.6", "safe e -6.6" },
                        B = new[] { "spot s 29.9", "desk e -7.6", "pg_steel_shelf n 30", "spots e -9.3", "safe s 28.9" },
                    },
                    new()
                    {
                        Key = "Prize", Area = MapArea.Shop, Rect = R(14.5f, 19f, -11f, -6f), Height = 3f, Loot = 1, Tint = Paper, Lamps = new[] { (16.6f, -8.4f, 1f) },
                        A = new[] { "jp_prize w -8.6", "spots s 17", "cardboard_boxes s 15.6" },
                        B = new[] { "jp_prize s 16", "spots w -7.4", "jp_magazines w -8.9" },
                    },
                    new()
                    {
                        Key = "Break", Area = MapArea.Living, Rect = R(26f, 31f, -17f, -12f), Height = 3f, Loot = 2, Lamps = new[] { (28.6f, -14.4f, 0.4f) },
                        A = new[] { "jp_kotatsu s 28.4", "lockers e -13.4", "tv_cabinet s 30", "spots e -15.8", "fridge_small n 29.5" },
                        B = new[] { "lockers s 28", "jp_futon_shelf s 29.7", "spots e -14.4", "jp_tea_table n 29.6", "fridge_small e -15.7" },
                    },
                    new()
                    {
                        Key = "Steps", Area = MapArea.Hall, Rect = R(12.5f, 14.5f, -12.5f, -6.5f), Height = 4.6f, Corridor = true, Lamps = new[] { (13.5f, -9.6f, 0.4f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Yard", Area = MapArea.Storage, Rect = R(10f, 20f, -18.5f, -12.5f), Floor = Up, Height = 7f, Loot = 2, Tint = Moon, Sky = true, Lamps = new[] { (15.4f, -15.4f, 0.7f) },
                        A = new[] { "@jp_torii 12.6 -15.5 90", "jp_pine s 17.6", "spots s 15", "jp_tsukubai n 17.4", "pg_stone_lantern s 12", "pg_stone_lantern n 14.2" },
                        B = new[] { "@jp_torii 12.8 -15.5 90", "spots s 11.7", "jp_hokora n 17.8", "jp_bamboo s 17.4", "jp_tsukubai n 11.8", "pg_stone_lantern s 14.6" },
                    },
                    new()
                    {
                        Key = "Steps2", Area = MapArea.Hall, Rect = R(20f, 26f, -15.5f, -13.5f), Height = 4.6f, Corridor = true, Lamps = new[] { (23f, -14.5f, 0.3f) },
                        A = Bare,
                        B = Bare,
                    },
                    new()
                    {
                        Key = "Honden", Area = MapArea.Living, Rect = R(5f, 10f, -18.5f, -12.5f), Floor = Up, Height = 3f, Loot = 3, Tint = Paper, Lamps = new[] { (7.4f, -15.4f, 0.5f) },
                        A = new[] { "jp_saisen w -15.5", "pg_war_drum n 7.4", "jp_tansu s 6.4", "spots s 8", "pg_andon n 5.8" },
                        B = new[] { "jp_saisen w -15.1", "jp_byobu s 7.4", "pg_war_drum s 5.8", "spots n 6.2", "jp_tea_table n 8" },
                    },
                },
                Ways = new Way[]
                {
                    new() { A = "Laundry", B = "Alley", X = 13.4f, Z = 0f },
                    new() { A = "Alley", B = "Tuning", X = 14.5f, Z = -4.4f, Along = true },
                    new() { A = "Tuning", B = "Drop", X = 19f, Z = -1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Drop", B = "?", X = 25f, Z = -1f, Along = true, Width = 2f, Open = true },
                    new() { A = "Tuning", B = "Parlor", X = 19f, Z = -5f, Along = true },
                    new() { A = "Tuning", B = "Prize", X = 17.4f, Z = -6f },
                    new() { A = "Prize", B = "Parlor", X = 19f, Z = -9.4f, Along = true, Width = 2f, Swing = 1, Double = true },
                    new() { A = "Parlor", B = "Count", X = 28f, Z = -7.8f, Along = true, Width = 2f },
                    new() { A = "Parlor", B = "Break", X = 27f, Z = -12f },
                    new() { A = "Alley", B = "Steps", X = 13.5f, Z = -6.5f, Width = 2f, Open = true },
                    new() { A = "Steps", B = "Yard", X = 13.5f, Z = -12.5f, Width = 2f, Open = true },
                    new() { A = "Break", B = "Steps2", X = 26f, Z = -14.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Steps2", B = "Yard", X = 20f, Z = -14.5f, Along = true, Width = 2f, Open = true },
                    new() { A = "Yard", B = "Honden", X = 10f, Z = -13.7f, Along = true },
                    new() { A = "Yard", B = "Honden", X = 10f, Z = -17.3f, Along = true },
                },
                Climbs = new Climb[]
                {
                    new() { Key = "Drop", X0 = 25f, Z0 = -1f, X1 = 19f, Z1 = -1f, Rise = -Down },
                    new() { Key = "Steps", X0 = 13.5f, Z0 = -6.5f, X1 = 13.5f, Z1 = -12.5f, Rise = Up },
                    new() { Key = "Steps2", X0 = 26f, Z0 = -14.5f, X1 = 20f, Z1 = -14.5f, Rise = Up },
                },
                Vault = "Count",
            },
        };

        // (after everything it is made of: static fields are set in the order they are written)
        internal static readonly Drawing Drawing = new()
        {
            Country = MapCountry.Japan, Rooms = Rooms, Ways = Ways, Fronts = Fronts, Homes = Homes, Cellars = Cellars, Annexes = new[] { AnnexA },
            Climbs = new Climb[]
            {
                new() { Key = "StairWest", X0 = 16f, Z0 = 16f, X1 = 16f, Z1 = 21f, Rise = Up },
                new() { Key = "StairEast", X0 = 26f, Z0 = 16f, X1 = 26f, Z1 = 21f, Rise = Up },
                new() { Key = "Down", X0 = 27f, Z0 = 5f, X1 = 22f, Z1 = 5f, Rise = -Down },
                new() { Key = "WayOut", X0 = 25f, Z0 = 2f, X1 = 17f, Z1 = 2f, Rise = -Down },
                new() { Key = "Garden", X0 = 22.6f, Z0 = 7f, X1 = 17f, Z1 = 7f, Rise = -Down, Free = true },
            },
            Overlooks = new[] { ("Garden", "West"), ("Garden", "North") },
        };
    }
}
