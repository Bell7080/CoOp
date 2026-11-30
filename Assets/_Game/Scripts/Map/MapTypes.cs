using System;

namespace CoOpHorror.Map
{
    // Country themes a stage map is drawn from (Docs/MAP_GENERATION.md). The host picks one per stage.
    public enum MapCountry : byte { Korea, Japan, China, Usa }

    // What a room is used for. Furniture lists the rooms it belongs in, item spawn zones the rooms whose
    // things they may hold (a kitchen counter gives kitchen appliances, an office desk a desk fan or a radio).
    [Flags]
    public enum MapArea
    {
        None = 0,
        Living = 1 << 0,     // living room, tatami room, lounge
        Bedroom = 1 << 1,
        Kitchen = 1 << 2,
        Dining = 1 << 3,     // dining room, restaurant hall, diner
        Bath = 1 << 4,
        Office = 1 << 5,
        Shop = 1 << 6,       // corner shop, convenience store, stall
        Storage = 1 << 7,    // storeroom, warehouse
        Utility = 1 << 8,    // boiler room, laundry, garage
        Workshop = 1 << 9,   // electronics workshop, factory floor
        Hall = 1 << 10,      // corridors and lobbies
        Any = ~0,
    }

    // Where on a piece of furniture an item spawn zone is.
    public enum ZoneKind : byte
    {
        Top,      // on the top surface (counter, desk, TV cabinet, side table)
        Shelf,    // on an open shelf inside the furniture's frame
        Inside,   // behind a door (cupboard, wardrobe): found once it is opened
        Floor,    // floor area next to / under the furniture, or a structure's deck
    }

    // How a piece of furniture stands in a room.
    public enum FurniturePlacement : byte
    {
        Wall,      // back against a wall, front into the room
        Center,    // free-standing, away from the walls (tables, sofas facing a TV)
        Corner,    // in a corner, back against one wall
    }

    public static class MapAreaNames
    {
        // Text key of the room kind shown on CCTV labels ("map.area.Kitchen").
        public static string Key(MapArea area) => "map.area." + area;

        // The single area of a mask (rooms are exactly one area).
        public static MapArea First(MapArea mask)
        {
            for (var i = 0; i < 11; i++)
            {
                var a = (MapArea)(1 << i);
                if ((mask & a) != 0) return a;
            }
            return MapArea.Hall;
        }
    }
}
