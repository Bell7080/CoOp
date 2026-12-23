using System;
using UnityEngine;

namespace CoOpHorror.Map
{
    // Everything the stage map generator builds from, made by the editor kit (CoOp/Setup/Build ElecMole map kit,
    // ElecMoleMapKit.cs): the four country themes, their furniture, the things that can be found on it, the
    // creatures, the networked fixtures (lamps, CCTV, doors, wardrobes, supply station) and the difficulty table.
    // Asset: Assets/_Game/Map/MapLibrary.asset. Read-only at runtime.
    [CreateAssetMenu(menuName = "CoOp/Map Library", fileName = "MapLibrary")]
    public sealed class MapLibrary : ScriptableObject
    {
        public ThemeDef[] Themes = Array.Empty<ThemeDef>();
        public FurnitureEntry[] Furniture = Array.Empty<FurnitureEntry>();
        public ItemEntry[] Items = Array.Empty<ItemEntry>();
        public CreatureEntry[] Creatures = Array.Empty<CreatureEntry>();
        public LevelDef[] Levels = Array.Empty<LevelDef>();

        [Header("Dressing (MapDecor: no colliders, not networked)")]
        public DecorEntry[] Decor = Array.Empty<DecorEntry>();
        public DecalEntry[] Decals = Array.Empty<DecalEntry>();
        public LampLook[] LampLooks = Array.Empty<LampLook>();

        [Header("Networked fixtures (registered network prefabs)")]
        public GameObject LampPrefab;
        public GameObject CctvPrefab;
        public GameObject SwingDoorDouble;
        public GameObject SwingDoorSingle;
        public GameObject WardrobePrefab;
        public GameObject SupplyStationPrefab;
        public GameObject BatteryPrefab;
        public GameObject PuddlePrefab;       // power spilled on the floor (PowerPuddle)
        public GameObject PowerGatePrefab, BreakerPrefab;   // v0.27 (PowerGate, BreakerPanel)
        public Material Water, Scorch;        // the water on the floor; a burnt patch where a wall leaks

        [Header("Lit things")]
        public Material ScreenOn;             // a TV set's picture (four frames side by side)

        [Header("Structure materials")]
        public Material Hazard;
        public Material Metal;
        public Material Grating;
        public Material Rust;
        public Material Railing;
        public Material PitWall;
        public Material Concrete;
        public Material Rubble;

        public ThemeDef Theme(MapCountry country)
        {
            foreach (var t in Themes) if (t != null && t.Country == country) return t;
            return Themes.Length > 0 ? Themes[0] : null;
        }

        public LevelDef Level(int level)
        {
            if (Levels.Length == 0) return new LevelDef();
            return Levels[Mathf.Clamp(level - 1, 0, Levels.Length - 1)];
        }

        public FurnitureEntry FindFurniture(string id)
        {
            foreach (var f in Furniture) if (f != null && f.Prefab != null && f.Prefab.Id == id) return f;
            return null;
        }
    }

    // One country's look: what its floors and walls are made of, the colour of its lamps, which rooms its
    // buildings have and how each room is furnished.
    [Serializable]
    public sealed class ThemeDef
    {
        public MapCountry Country;
        public string NameKey = "map.country.Korea";
        public Material Wall;            // inner walls of rooms
        public Material WallOuter;       // the building's shell and corridors
        public Material Ceiling;
        public Material HallFloor;       // corridors and lobbies
        public Material Solid;           // filled-in mass around corridors
        public AreaLook[] Looks = Array.Empty<AreaLook>();
        public Color WarmLamp = new(1f, 0.78f, 0.5f);    // homes: living rooms, bedrooms, kitchens, dining, baths
        public Color ColdLamp = new(0.86f, 0.93f, 1f);   // offices, shops, lobbies and corridors
        public Color HarshLamp = new(0.78f, 1f, 0.8f);   // storerooms, workshops, garages and boiler rooms
        public RoomRecipe[] Rooms = Array.Empty<RoomRecipe>();

        // The colour of a ceiling lamp in a room of this kind (the room's mood).
        public Color LampFor(MapArea area, bool corridor)
        {
            if (corridor) return ColdLamp;
            const MapArea home = MapArea.Living | MapArea.Bedroom | MapArea.Kitchen | MapArea.Dining | MapArea.Bath;
            const MapArea work = MapArea.Storage | MapArea.Utility | MapArea.Workshop;
            if ((area & home) != 0) return WarmLamp;
            if ((area & work) != 0) return HarshLamp;
            return ColdLamp;
        }

        public AreaLook Look(MapArea area)
        {
            foreach (var l in Looks) if (l != null && (l.Areas & area) != 0) return l;
            return null;
        }

        public RoomRecipe Recipe(MapArea area)
        {
            foreach (var r in Rooms) if (r != null && r.Area == area) return r;
            return null;
        }
    }

    [Serializable]
    public sealed class AreaLook
    {
        public MapArea Areas;
        public Material Floor;
        public Material Wall;            // null = the theme's wall
    }

    // How one kind of room is furnished in a country. Must: always placed (in order, against the walls first).
    // Optional: drawn at random until the room is full or OptionalMax is reached. Ids are FurniturePiece.Id.
    [Serializable]
    public sealed class RoomRecipe
    {
        public MapArea Area;
        public string NameKey;            // "map.room.Korea.Living": what the CCTV label calls it
        public float Weight = 1f;         // how often this room comes up when rooms are handed out
        public int MinLevel = 1;
        public bool Big;                  // prefers a merged double cell (halls, restaurants, shops)
        public string[] Must = Array.Empty<string>();
        public string[] Optional = Array.Empty<string>();
        // Big rooms (merged cells, tall halls): every cell past the first is a zone of its own that gets one of
        // these anchor sets, laid out like a room of that kind ("Dining:kn_round_set" = a dining corner,
        // "Shop:konbini_shelf,konbini_shelf" = more aisles, "Office:desk,desk" = another desk row). Drawn in turn.
        public string[] Zones = Array.Empty<string>();
        public int OptionalMax = 4;                    // accessories per 5 m cell
        public int ItemsMin = 2, ItemsMax = 4;
    }

    [Serializable]
    public sealed class FurnitureEntry
    {
        public FurniturePiece Prefab;
        public int Countries = 0b1111;    // bit per MapCountry
        public float Weight = 1f;
        public int MaxPerRoom = 2;
        public bool Single;               // a thing you expect one of: big rooms do not take more of it
        public bool Hideable;             // big enough to crawl under (desks, tables, beds)

        public bool In(MapCountry country) => (Countries & (1 << (int)country)) != 0;
        public int Cap(int cells) => Single ? MaxPerRoom : MaxPerRoom * Math.Max(1, cells); // per cell: big rooms take more
    }

    // Something worth finding: an appliance (drained by the nose), a map item, or a creature in disguise.
    [Serializable]
    public sealed class ItemEntry
    {
        public string Id;
        public GameObject Prefab;         // a registered network prefab, pivot at its bottom, front +Z
        public MapArea Areas = MapArea.Any;
        public ZoneKind[] Zones = { ZoneKind.Top, ZoneKind.Shelf };
        public Vector2 Footprint = new(0.5f, 0.4f);
        public float Height = 0.5f;
        public int Watts;                 // by its size and real power draw (AppliancePower); counted towards the transmitter's requirement
        public float Weight = 1f;
        public int MinLevel = 1;
        public int Countries = 0b1111;
        public int MaxPerMap = 99;

        public bool In(MapCountry country) => (Countries & (1 << (int)country)) != 0;

        public bool UsesZone(ZoneKind kind)
        {
            foreach (var z in Zones) if (z == kind) return true;
            return false;
        }
    }

    [Serializable]
    public sealed class CreatureEntry
    {
        public string Id;
        public GameObject Prefab;
        public int MinLevel = 1;
        public float Weight = 1f;
        public bool Disguised;            // starts as an appliance standing on furniture (the fan crawler)
        public MapArea Areas = MapArea.Any;   // where a disguised one waits
        public Vector2 Footprint = new(0.5f, 0.4f);
        public float Height = 0.8f;
    }

    // Difficulty 1..5 (Docs/MAP_GENERATION.md has the table and what each value does).
    [Serializable]
    public sealed class LevelDef
    {
        public int Columns = 6, Rows = 4;        // 5 m cells east of the ship
        public int ExtraLoops = 1;               // doorways added on top of the spanning tree
        public float CorridorShare = 0.3f;       // share of cells that are corridors
        public int BigRooms = 1;                 // merged double cells
        public int PitRooms;                     // rooms with holes in the floor (fall = death)
        public int CorridorGaps;                 // corridors with a broken floor and a narrow bridge
        public int Structures;                   // tall 2x2 halls with decks, stairs, catwalks over a pit
        public int Creatures = 1;
        public int DisguisedCreatures;
        public int Cameras = 6;
        public float LampsPerCell = 1.5f;
        public float DoorChance = 0.35f;         // doorways that get a swing door
        public int Wardrobes = 2;
        public float RequiredShare = 0.6f;       // transmitter requirement = share of the watts on the map
        public int MinRequired = 1500;           // ... and never less than this (the map is filled up for it)
    }
}
