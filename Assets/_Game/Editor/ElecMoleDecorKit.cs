using System;
using System.Collections.Generic;
using System.IO;
using CoOpHorror.Map;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoOpHorror.Editor
{
    // The dressing of the stage maps: pictures, fuse boxes, tools, pipes, litter, rugs, stains and lampshades. Made
    // here from CC0 models into MapLibrary.Decor / Decals / LampLooks; MapDecor places them at run time.
    public static partial class ElecMolePrototypeSetup
    {
        private const string KitDecorDir = KitDir + "/Decor";
        private const string DecalDir = "Assets/_Game/Art/Decals";

        // One model of a decor prefab: scaled to `height` metres (its own up, before the turn; 0 = as modelled) times
        // scale, turned by euler, its middle at `at` (wall pieces: x along the wall, y up; floor pieces: x, z).
        private readonly struct DecorPart
        {
            public readonly string Model;
            public readonly float Height, Scale;
            public readonly Vector3 Euler;
            public readonly Vector2 At;
            public DecorPart(string model, float height = 0f, Vector3 euler = default, Vector2 at = default, float scale = 1f)
            { Model = model; Height = height; Euler = euler; At = at; Scale = scale; }
        }

        private static void BuildDecorKit(MapLibrary library)
        {
            Directory.CreateDirectory(KitDecorDir);
            AssetDatabase.Refresh();
            const MapArea Liv = MapArea.Living, Bed = MapArea.Bedroom, Kit = MapArea.Kitchen, Din = MapArea.Dining, Bath = MapArea.Bath,
                Off = MapArea.Office, Shop = MapArea.Shop, Sto = MapArea.Storage, Uti = MapArea.Utility, Wor = MapArea.Workshop, Hall = MapArea.Hall;
            const MapArea Work = Sto | Uti | Wor;
            const MapArea Rooms = Liv | Bed | Din;
            var list = new List<DecorEntry>();
            Vector3 E(float x, float y, float z) => new(x, y, z);
            Vector2 V(float x, float y) => new(x, y);
            void Add(DecorKind kind, string id, MapArea areas, int countries, float weight, int max, float y0, float y1, params DecorPart[] parts)
            {
                if (KeepDecor(library, list, id)) return;
                var prefab = DecorPrefab(kind, id, parts, out var size);
                if (prefab != null) list.Add(new DecorEntry { Id = id, Prefab = prefab, Kind = kind, Areas = areas, Countries = countries, Weight = weight, MaxPerRoom = max, YMin = y0, YMax = y1, Size = size });
            }
            void OnWall(string id, MapArea areas, int countries, float weight, float y0, float y1, params DecorPart[] parts) => Add(DecorKind.Wall, id, areas, countries, weight, 1, y0, y1, parts);
            void OnFloor(string id, MapArea areas, int countries, float weight, params DecorPart[] parts) => Add(DecorKind.Floor, id, areas, countries, weight, 1, 0f, 0f, parts);

            // homes
            OnWall("frame_1", Rooms | Hall | Off, All, 1f, 1.45f, 1.75f, new DecorPart(PH("hanging_picture_frame_01"), 0.55f));
            OnWall("frame_2", Rooms | Hall, J | C | U, 1f, 1.45f, 1.75f, new DecorPart(PH("hanging_picture_frame_02"), 0.55f));
            OnWall("frame_3", Rooms | Off, J | C | U, 1f, 1.45f, 1.75f, new DecorPart(PH("hanging_picture_frame_03"), 0.5f));
            OnWall("family_photo", Liv | Bed | Din, K, 1.6f, 1.45f, 1.75f, new DecorPart(FN("family_photo")));
            OnWall("calendar", Rooms | Kit | Off | Shop | Wor, K, 1.6f, 1.45f, 1.7f, new DecorPart(FN("calendar")));
            OnWall("gilt_1", Rooms | Hall | Off, U, 2.4f, 1.55f, 1.8f, new DecorPart(PH("fancy_picture_frame_01"), 0.85f));
            OnWall("gilt_2", Rooms | Hall | Off, U, 2.4f, 1.55f, 1.8f, new DecorPart(PH("fancy_picture_frame_02"), 0.95f));
            OnWall("postcards", Liv | Bed | Off, All, 0.7f, 1.4f, 1.6f, new DecorPart(PH("postcards")));
            OnWall("clock", Liv | Kit | Din | Off | Shop | Hall, All, 1f, 1.9f, 2.1f, new DecorPart(PH("wall_clock"), 0.36f));
            OnWall("old_phone", Hall | Kit | Liv | Din, U, 1.2f, 1.35f, 1.5f, new DecorPart(PH("vintage_telephone_wall_clock")));
            OnWall("dartboard", Din | Wor | Bed | Uti, U, 1f, 1.55f, 1.7f, new DecorPart(PH("dartboard")));
            OnWall("swords", Liv | Bed | Hall, J, 1.2f, 1.6f, 1.8f,
                new DecorPart(PH("antique_katana_01"), euler: E(0f, 0f, 90f), at: V(0f, 0.12f)),
                new DecorPart(PH("antique_katana_01"), euler: E(0f, 0f, 90f), at: V(0f, -0.12f), scale: 0.75f));
            OnWall("first_aid_kr", Off | Wor | Bath | Kit | Hall | Shop, K, 0.8f, 1.5f, 1.65f, new DecorPart(FN("first_aid")));
            OnWall("first_aid", Off | Wor | Bath | Kit | Hall | Shop, J | C | U, 0.8f, 1.5f, 1.65f, new DecorPart(IT("psx_firstaid"), euler: E(90f, 0f, 0f)));
            OnWall("clipboard", Off | Sto | Wor | Shop, All, 0.7f, 1.4f, 1.55f, new DecorPart(PH("clipboard"), euler: E(90f, 0f, 0f)));
            OnWall("roman_clock", Liv | Din | Hall | Off | Shop, U, 1f, 1.8f, 2.1f, new DecorPart(PG("roman_clock")));
            OnWall("mirror", Bed | Hall | Liv | Bath, U | C | K, 1f, 1.45f, 1.65f, new DecorPart(FN("mirror")));
            OnWall("hook_shelf", Hall | Kit | Wor | Bed, U | K | J, 0.9f, 1.6f, 1.75f, new DecorPart(PG("hook_shelf"), scale: 1.2f));
            OnWall("hook_rail", Hall | Bath | Bed | Wor, All, 0.8f, 1.55f, 1.7f, new DecorPart(PG("hook_rail")));
            OnWall("oni_mask", Liv | Hall | Bed | Shop | Din, J, 1.3f, 1.7f, 1.95f, new DecorPart(PG("oni_mask")));
            OnWall("noren", Din | Shop | Kit | Hall, J, 1.6f, 1.9f, 2.1f, new DecorPart(PG("noren")));
            OnWall("naginata", Liv | Hall, J | C, 1f, 1.7f, 1.95f, new DecorPart(PG("naginata"), euler: E(0f, 0f, 90f)));
            OnWall("iron_face", Work | Hall, U | C, 0.6f, 1.6f, 1.8f, new DecorPart(PG("rust_mask")));
            OnWall("hose_reel", Work, All, 1f, 1.5f, 1.8f, new DecorPart(PG("hose_reel")));
            // vents and boxes
            OnWall("vent", Off | Shop | Hall | Kit | Bath | Liv | Bed, All, 1.1f, 2.5f, 3.4f, new DecorPart(PH("duct_vent")));
            OnWall("wall_fan", Kit | Work | Bath | Din, All, 1.1f, 2.5f, 3.3f, new DecorPart(PH("duct_fan")));
            OnWall("fuse_box", Work | Hall | Shop, All, 1.4f, 1.4f, 1.6f, new DecorPart(IT("cc_elecbox")));
            OnWall("power_box", Work | Hall | Kit, All, 1f, 1.4f, 1.7f, new DecorPart(PH("power_box_01"), 0.5f));
            OnWall("utility_box_1", Work | Hall, All, 1f, 1.3f, 1.6f, new DecorPart(PH("utility_box_01"), 0.6f));
            OnWall("utility_box_2", Work | Hall, All, 1f, 1.3f, 1.6f, new DecorPart(PH("utility_box_02"), 0.6f));
            OnWall("old_switch", Work | Hall | Kit, All, 1f, 1.3f, 1.6f, new DecorPart(PH("cable_switch"), scale: 1.3f));
            OnWall("fire_alarm_kr", Hall | Off | Shop | Sto, K, 1f, 1.5f, 1.7f, new DecorPart(FN("fire_alarm")));
            OnWall("fire_alarm", Hall | Off | Shop | Sto, J | C | U, 0.8f, 1.6f, 1.8f, new DecorPart(PH("fire_alarm"), 0.2f));
            OnWall("extinguisher", Hall | Off | Shop | Work | Kit, All, 1.2f, 0.95f, 1.1f, new DecorPart(IT("cc_extinguisher")));
            OnWall("hose", Uti | Wor | Hall, K | U | J, 0.9f, 1.2f, 1.4f, new DecorPart(PH("garden_hose_wall_mounted_01")));
            // tools on nails
            OnWall("tools", Work, All, 1.6f, 1.45f, 1.65f,
                new DecorPart(PH("adjustable_wrench"), at: V(-0.45f, 0.06f), scale: 1.2f), new DecorPart(PH("pipe_wrench"), at: V(-0.2f, 0f)),
                new DecorPart(PH("crowbar_01"), at: V(0.08f, -0.06f), euler: E(0f, 90f, 0f)), new DecorPart(PH("sledgehammer_01"), at: V(0.42f, -0.22f)));
            OnWall("gas_mask", Work, All, 0.9f, 1.4f, 1.5f, new DecorPart(PH("old_gas_mask")));
            // litter
            OnFloor("papers", Off | Hall | Sto | Bed | Shop, All, 1.4f, new DecorPart(PH("papers"), scale: 1.1f));
            OnFloor("cans", Work | Hall | Kit, All, 1f, new DecorPart(PH("can_rusted"), at: V(-0.1f, 0f), scale: 1.2f), new DecorPart(PH("oil_tin"), at: V(0.12f, 0.05f), scale: 1.2f),
                new DecorPart(PH("can_rusted"), at: V(0.05f, 0.24f), euler: E(90f, 30f, 0f), scale: 1.2f));
            OnFloor("gallon", Work | Kit | Bath, All, 0.9f, new DecorPart(PH("plastic_bottle_gallon")));
            OnFloor("wheel_rim", Work, All, 0.9f, new DecorPart(PH("rusted_wheel_rim_01"), euler: E(90f, 0f, 0f)));
            OnFloor("boots", Hall | Work, All, 0.9f, new DecorPart(PH("rubber_boots")));
            OnFloor("books", Liv | Off | Bed, All, 0.9f, new DecorPart(PH("book_encyclopedia_set_01")));
            OnFloor("ball_and_bat", Bed | Liv | Hall, U, 1f, new DecorPart(PH("american_football"), at: V(0f, 0.2f), scale: 0.8f), new DecorPart(PH("baseball_bat"), euler: E(0f, 0f, 90f)));
            OnFloor("copper_pot", Kit | Din, C | J | U, 1f, new DecorPart(PH("brass_pot_01")));
            OnFloor("loose_tools", Wor | Uti, All, 0.8f, new DecorPart(PH("pipe_wrench"), euler: E(90f, 25f, 0f)), new DecorPart(PH("crowbar_01"), at: V(0.3f, 0f), euler: E(0f, 20f, 90f)));
            OnFloor("bones", Sto | Uti | Hall, U | C | J, 0.5f, new DecorPart(PG("skull_bones"), scale: 0.7f));
            OnFloor("carton", Sto | Shop | Off | Hall | Bed, All, 1.2f, new DecorPart(PG("carton"), scale: 0.8f));
            OnFloor("tyre", Wor | Uti | Sto, All, 1.2f, new DecorPart(PG("car_tire"), euler: E(90f, 0f, 0f)), new DecorPart(PG("car_tire"), euler: E(78f, 30f, 0f), at: V(0.1f, 0.35f)));
            OnFloor("oil_lantern", Work | Hall, All, 0.8f, new DecorPart(PG("oil_lantern")));
            OnFloor("bottles", Din | Kit | Liv | Shop, All, 1f, new DecorPart(PG("wine_bottles")));
            OnFloor("broom", Hall | Kit | Work, All, 0.8f, new DecorPart(PG("wooden_broom"), euler: E(0f, 25f, 90f)));
            OnFloor("brass_vase", Liv | Hall | Din, C | U, 0.8f, new DecorPart(PG("brass_vase")));
            // 2026-12-29: more free models
            OnWall("cork_board_kr", Off | Shop | Hall | Kit, All, 1f, 1.45f, 1.6f, new DecorPart(PG("cork_board")));
            OnWall("pans_kr", Kit | Din, All, 1.6f, 1.5f, 1.65f, new DecorPart(PG("pan_red"), euler: E(0f, 90f, 90f), at: V(-0.2f, 0f)), new DecorPart(PG("pan_grey"), euler: E(0f, 90f, 90f), at: V(0.18f, -0.03f)));
            OnWall("tools_kr", Work, All, 1.4f, 1.4f, 1.6f, new DecorPart(PG("bolt_cutters"), at: V(-0.42f, -0.05f)), new DecorPart(PG("hammer"), at: V(-0.12f, 0.1f), scale: 1.2f), new DecorPart(PG("handsaw"), euler: E(0f, 90f, 0f), at: V(0.35f, 0.08f)));
            OnWall("spade_kr", Uti | Sto, All, 0.8f, 1.1f, 1.25f, new DecorPart(PG("spade")));
            // what hangs in the corridors and shops of a Korean building (tools/blender/make_korean_signs.py)
            OnWall("mailbox_kr", Hall, K, 2.4f, 1.35f, 1.45f, new DecorPart(KR("mailbox")));
            OnWall("meters_kr", Hall | Uti, K, 2.2f, 1.6f, 1.75f, new DecorPart(KR("meters")));
            OnWall("menu_kr", Din | Kit, K, 4f, 1.7f, 1.8f, new DecorPart(KR("menu")));
            OnWall("flyers_kr", Hall | Off | Sto, K, 2f, 1.45f, 1.6f, new DecorPart(KR("flyers")));
            OnWall("notice_kr", Hall | Uti | Off, K, 1.6f, 1.45f, 1.6f, new DecorPart(KR("notice")));
            OnWall("nocredit_kr", Shop | Din, K, 2.4f, 1.55f, 1.7f, new DecorPart(KR("nocredit")));
            // Japan, China and the USA (tools/blender/country_signs.py)
            OnWall("jp_menu", Din | Kit, J, 4f, 1.7f, 1.8f, new DecorPart(KR("jp_menu")));
            OnWall("jp_keys", Hall | Off, J, 2.2f, 1.45f, 1.6f, new DecorPart(KR("jp_keys")));
            OnWall("jp_fire", Hall | Kit | Uti, J, 2f, 1.45f, 1.6f, new DecorPart(KR("jp_fire")));
            OnWall("jp_notice", Hall | Uti | Off, J, 1.8f, 1.45f, 1.6f, new DecorPart(KR("jp_notice")));
            OnWall("jp_exit", Hall, J, 1.8f, 1.95f, 2.05f, new DecorPart(KR("jp_exit")));
            OnWall("jp_sake", Shop | Din | Hall, J, 2f, 1.5f, 1.7f, new DecorPart(KR("jp_sake")));
            OnWall("jp_yu", Uti | Bath, J, 2.6f, 1.6f, 1.75f, new DecorPart(KR("jp_yu")));
            OnWall("cn_fu", Hall | Liv | Kit | Din, C, 2.4f, 1.6f, 1.75f, new DecorPart(KR("cn_fu")));
            OnWall("cn_verses", Hall | Liv | Shop, C, 2f, 1.5f, 1.6f, new DecorPart(KR("cn_verses")));
            OnWall("cn_menu", Din | Kit, C, 4f, 1.7f, 1.8f, new DecorPart(KR("cn_menu")));
            OnWall("cn_bills", Hall | Sto | Uti, C, 2.2f, 1.45f, 1.6f, new DecorPart(KR("cn_bills")));
            OnWall("cn_pawn", Shop | Hall, C, 1.4f, 1.6f, 1.7f, new DecorPart(KR("cn_pawn")));
            OnWall("cn_nosmoke", Hall | Wor | Off | Uti, C, 1.8f, 1.6f, 1.75f, new DecorPart(KR("cn_nosmoke")));
            OnWall("cn_mailbox", Hall, C, 2.2f, 1.35f, 1.45f, new DecorPart(KR("cn_mailbox")));
            OnWall("us_menu", Din | Kit, U, 4f, 1.65f, 1.75f, new DecorPart(KR("us_menu")));
            OnWall("us_exit", Hall | Uti | Sto, U, 1.8f, 1.95f, 2.05f, new DecorPart(KR("us_exit")));
            OnWall("us_soda", Shop | Din | Hall, U, 2f, 1.55f, 1.7f, new DecorPart(KR("us_soda")));
            OnWall("us_road", Wor | Sto | Hall, U, 1.3f, 1.55f, 1.7f, new DecorPart(KR("us_road")));
            OnWall("us_lost", Hall | Off | Shop, U, 1.8f, 1.45f, 1.6f, new DecorPart(KR("us_lost")));
            OnWall("us_plates", Wor | Din | Hall, U, 1.8f, 1.5f, 1.65f, new DecorPart(KR("us_plates")));
            OnWall("us_danger", Uti | Wor, U, 2.2f, 1.5f, 1.65f, new DecorPart(KR("us_danger")));
            OnFloor("cleaners_kr", Kit | Bath | Uti, All, 1.3f, new DecorPart(PG("bleach"), at: V(-0.2f, 0f), scale: 1.15f), new DecorPart(PG("cleaner_pink"), at: V(-0.03f, 0.03f), scale: 1.15f), new DecorPart(PG("cleaner_5l"), at: V(0.2f, 0f), scale: 1.15f));
            OnFloor("plunger_kr", Bath, All, 1.2f, new DecorPart(PG("plunger")));
            OnFloor("bucket_kr", Kit | Bath | Uti | Hall, All, 1f, new DecorPart(PG("bucket_grey"), at: V(-0.18f, 0f)), new DecorPart(PG("dustpan"), at: V(0.22f, 0.02f)));
            OnFloor("pail_kr", Kit | Bath | Uti | Shop, All, 1f, new DecorPart(PG("pail_red"), scale: 1.5f));
            OnFloor("toolbox_kr", Wor | Uti | Sto, All, 1.3f, new DecorPart(PG("toolbox"), at: V(-0.18f, 0f)), new DecorPart(PG("hard_hat"), at: V(0.28f, 0.03f)));
            OnFloor("spray_kr", Wor | Hall | Sto, All, 0.8f, new DecorPart(PG("spray_cans"), scale: 1.2f));
            OnFloor("fuel_kr", Wor | Uti, All, 1f, new DecorPart(PG("jerrycan"), at: V(-0.15f, 0f)), new DecorPart(PG("oil_can"), at: V(0.2f, 0.03f)));
            OnFloor("mousetrap_kr", Kit | Sto | Uti, K, 0.7f, new DecorPart(PG("mousetrap"), scale: 1.5f));
            OnFloor("parcels_kr", Hall | Off | Sto | Shop | Liv, K, 1.2f, new DecorPart(PG("parcel"), at: V(-0.25f, 0f)), new DecorPart(PG("parcel"), euler: E(0f, 70f, 0f), at: V(0.2f, 0.02f), scale: 0.8f));
            OnFloor("magazines_kr", Liv | Bed | Off, K, 1f, new DecorPart(PG("magazines"), scale: 1.2f));
            OnFloor("pots_kr", Hall | Liv | Kit, K, 0.9f, new DecorPart(PG("clay_pot"), at: V(-0.2f, 0f)), new DecorPart(PG("plant_aloe"), at: V(0.1f, 0f), scale: 1.2f), new DecorPart(PG("watering_can"), at: V(0.4f, 0.03f), euler: E(0f, 40f, 0f)));
            OnFloor("stool_kr", Kit | Uti | Hall, K, 0.8f, new DecorPart(PG("stool_painted")));
            // pipes and ducts (along X)
            Add(DecorKind.Run, "duct", Shop | Off | Sto | Wor | Hall | Din, All, 1.1f, 99, 0f, 0f, new DecorPart(PH("duct_straight"), euler: E(0f, 90f, 0f)));
            Add(DecorKind.Run, "pipe_fat", Work | Hall, All, 1.2f, 99, 0f, 0f, new DecorPart(PH("ipipe_long"), euler: E(0f, 0f, 90f)));
            Add(DecorKind.Run, "pipes_three", Work | Hall | Shop | Off, All, 1.4f, 99, 0f, 0f,
                new DecorPart(PH("pipe_straight"), euler: E(0f, 0f, 90f)), new DecorPart(PH("pipe_straight"), euler: E(0f, 0f, 90f), at: V(0f, -0.17f)), new DecorPart(PH("pipe_thin"), at: V(0f, -0.3f)));
            Add(DecorKind.Riser, "riser_fat", Work | Hall, All, 1f, 1, 0f, 0f, new DecorPart(PH("ipipe_long")));
            Add(DecorKind.Riser, "riser_pair", Work | Hall | Shop | Off, All, 1f, 1, 0f, 0f, new DecorPart(PH("pipe_straight")), new DecorPart(PH("pipe_straight"), at: V(0.17f, 0f)));
            // rugs
            if (onlyKit != null)
            {
                foreach (var d in library.Decor) if (d.Kind == DecorKind.Rug) list.Add(d);
                library.Decor = list.ToArray();
                return;
            }
            Rug(list, "rug_red", U, "RugRed", V(3f, 2.1f), 1f, Liv | Bed);
            Rug(list, "rug_green", U, "RugGreen", V(2.7f, 1.9f), 0.7f, Liv | Bed);
            Rug(list, "rug_medallion", C, "RugMedallion", V(2.7f, 2.1f), 1f, Liv | Bed);
            Rug(list, "rug_flat", K, "RugFlat", V(2.6f, 1.9f), 1f, Liv | Bed);
            library.Decor = list.ToArray();

            library.LampLooks = LampLooks();
            library.Decals = DecalKit();
            Debug.Log($"[ElecMole] Dressing: {library.Decor.Length} pieces, {library.Decals.Length} decals, {library.LampLooks.Length} lamp looks");
        }

        // RebuildPieces: a piece that is not asked for stays exactly what it was.
        private static bool KeepDecor(MapLibrary library, List<DecorEntry> list, string id)
        {
            var old = Kept(id) && library.Decor != null ? System.Array.Find(library.Decor, d => d.Id == id && d.Prefab != null) : null;
            if (old != null) list.Add(old);
            return old != null;
        }

        private static Vector3 NativeSize(string model)
        {
            var source = PropModel(model);
            if (source == null) return Vector3.zero;
            var probe = (GameObject)Object.Instantiate(source);
            var size = Bounds(probe).size;
            Object.DestroyImmediate(probe);
            return size;
        }

        private static GameObject DecorPrefab(DecorKind kind, string id, DecorPart[] parts, out Vector3 size)
        {
            size = default;
            var root = new GameObject(id);
            try
            {
                foreach (var part in parts)
                {
                    var native = NativeSize(part.Model);
                    if (native == Vector3.zero) return null;
                    var scale = (part.Height > 0f ? part.Height / Mathf.Max(0.001f, native.y) : 1f) * part.Scale;
                    var holder = Dress(root.transform, part.Model, Vector3.zero, native * scale, 0f, true);
                    if (holder == null) return null;
                    holder.localRotation = Quaternion.Euler(part.Euler);
                    var b = Bounds(holder.gameObject);
                    // every part touches the wall (or the floor), whatever its thickness
                    holder.localPosition += kind is DecorKind.Floor or DecorKind.Rug
                        ? new Vector3(part.At.x - b.center.x, -b.min.y, part.At.y - b.center.z)
                        : new Vector3(part.At.x - b.center.x, part.At.y - b.center.y, -b.min.z);
                }
                var whole = Bounds(root);
                size = whole.size;
                var pivot = kind switch
                {
                    DecorKind.Run => new Vector3(whole.center.x, whole.max.y, 0f),
                    DecorKind.Riser => new Vector3(whole.center.x, whole.min.y, 0f),
                    DecorKind.Wall => new Vector3(whole.center.x, whole.center.y, 0f),
                    _ => new Vector3(whole.center.x, 0f, whole.center.z),
                };
                for (var i = 0; i < root.transform.childCount; i++) root.transform.GetChild(i).localPosition -= pivot;
                return SaveDecor(root, id);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject SaveDecor(GameObject root, string id)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            }
            ElecMoleHitboxes.Fit(root, false); // HIGHEST RULE (AGENTS.md): what is seen is solid, exactly
            return PrefabUtility.SaveAsPrefabAsset(root, $"{KitDecorDir}/{id}.prefab");
        }

        private static void Rug(List<DecorEntry> list, string id, int countries, string texture, Vector2 size, float weight, MapArea areas)
        {
            var root = new GameObject(id);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.transform.SetParent(root.transform, false);
            cube.transform.localScale = new Vector3(size.x, 0.012f, size.y);
            cube.transform.localPosition = new Vector3(0f, 0.006f, 0f);
            cube.GetComponent<Renderer>().sharedMaterial = KitMat(texture, new Color(0.5f, 0.48f, 0.45f), texture, 1f);
            var prefab = SaveDecor(root, id);
            Object.DestroyImmediate(root);
            list.Add(new DecorEntry { Id = id, Prefab = prefab, Kind = DecorKind.Rug, Areas = areas, Countries = countries, Weight = weight, MaxPerRoom = 1, Size = new Vector3(size.x, 0.012f, size.y) });
        }

        // The ceiling lamps' looks. Corridors and the lobby (Hall) are cold, bare concrete in every country, so they
        // get what such a building would hang there - Lethal Company's facility, not a home: a caged fluorescent
        // fitting on chains, a bare bulb in a pull-chain socket, or an enamel factory shade (one of them per map,
        // MapDecor.DressLamp). The paper lanterns, the Chinese lantern lamp and the hall chandelier stay in rooms
        // (2026-12-06; the hall chandelier's model went to Assets/_Game/_Unused).
        private static LampLook[] LampLooks() => new[]
        {
            Lamp("HallCagedTube", PG("caged_light"), MapArea.Hall, All, 0f, 0.9f, 0.72f, 0.6f, 0f),
            Lamp("HallBareBulb", PH("pull_chain_light_socket"), MapArea.Hall, All, 0f, 1.5f, 0.1f, 0.62f, 0f),
            Lamp("HallFactory", PH("hanging_industrial_lamp"), MapArea.Hall, All, 0f, 0.85f, 1.2f, 0.75f, 0f),
            Lamp("IronRing", PG("iron_chandelier"), MapArea.Dining, U, 0f, 0.8f, 1f, 0.8f, 0f),
            Lamp("PaperLantern", PG("paper_lantern"), MapArea.Shop, J, 0.75f, 1f, 0.4f, 0.6f, 1f),
            Lamp("CagedTube", PG("caged_light"), MapArea.Office | MapArea.Shop, K, 0f, 0.9f, 0.72f, 0.6f, 0f),
            Lamp("Chandelier", PH("Chandelier_01"), MapArea.Living | MapArea.Bedroom, U, 0f, 1.15f, 0.42f, 0.7f, 0.9f),
            Lamp("PaperGlobe", PH("modern_ceiling_lamp_01"), MapArea.Living | MapArea.Bedroom | MapArea.Dining | MapArea.Kitchen, J, 0f, 0.7f, 0.73f, 0.6f, 1f),
            Lamp("LanternLamp", PH("chinese_chandelier"), MapArea.Living | MapArea.Bedroom | MapArea.Dining | MapArea.Shop, C, 0.9f, 1f, 0.6f, 0.8f, 1.2f),
            Lamp("FactoryLamp", PH("hanging_industrial_lamp"), MapArea.Storage | MapArea.Utility | MapArea.Workshop, All, 0f, 0.85f, 1.2f, 0.75f, 0f),
        };

        // Only the lamp looks again (CoOp/Setup/Rebuild ElecMole lamp looks), without rebuilding the scene.
        [MenuItem("CoOp/Setup/Rebuild ElecMole lamp looks")]
        public static void RebuildLampLooks()
        {
            var library = AssetDatabase.LoadAssetAtPath<MapLibrary>(LibraryPath);
            if (library == null) { Debug.LogError("[ElecMole] MapLibrary is missing: build the scene first."); return; }
            library.LampLooks = LampLooks();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ElecMole] {library.LampLooks.Length} lamp looks");
        }

        // bulbDrop: from the top of the model (before scale) down to where its light is
        private static LampLook Lamp(string id, string model, MapArea areas, int countries, float height, float scale, float bulbDrop, float bulbScale, float glow)
        {
            var native = NativeSize(model);
            if (native == Vector3.zero) return null;
            var root = new GameObject("Lamp" + id);
            try
            {
                var s = (height > 0f ? height / Mathf.Max(0.001f, native.y) : 1f) * scale;
                var holder = Dress(root.transform, model, Vector3.zero, native * s, 0f, true);
                holder.localPosition = new Vector3(0f, -native.y * s, 0f);
                if (glow > 0f)
                    foreach (var r in root.GetComponentsInChildren<Renderer>())
                        r.sharedMaterials = Array.ConvertAll(r.sharedMaterials, GlowMaterial);
                return new LampLook { Prefab = SaveDecor(root, "Lamp" + id), Areas = areas, Countries = countries, BulbDrop = bulbDrop * scale, BulbScale = bulbScale, Glow = glow };
            }
            finally { Object.DestroyImmediate(root); }
        }

        // The shade's own material, able to shine (LampGlow sets how much; its own texture keeps wood and wire dark).
        private static Material GlowMaterial(Material source)
        {
            var path = $"{PropMaterialDir}/{source.name}_Glow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(source); AssetDatabase.CreateAsset(material, path); }
            else material.CopyPropertiesFromMaterial(source);
            material.SetTexture("_EmissionMap", source.GetTexture("_BaseMap"));
            material.SetColor("_EmissionColor", new Color(0.02f, 0.02f, 0.02f)); // not black: URP would switch emission off
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }

        // The decal textures of v0.14 (tools/textures/make_decals.py), now on a shader that multiplies the surface.
        private static DecalEntry[] DecalKit()
        {
            var list = new List<DecalEntry>();
            var dir = MaterialDir + "/Decals";
            Directory.CreateDirectory(dir);
            void Kind(string prefix, DecalPlace place, float weight, float min, float max, float spin, Color tint, float own, float opacity, bool solid = false)
            {
                var files = Directory.GetFiles(DecalDir, prefix + "_*.png");
                Array.Sort(files, StringComparer.Ordinal);
                foreach (var file in files)
                {
                    var path = file.Replace('\\', '/');
                    if (AssetImporter.GetAtPath(path) is TextureImporter t && (t.maxTextureSize != 256 || t.filterMode != FilterMode.Point || t.wrapMode != TextureWrapMode.Clamp))
                    {
                        t.alphaIsTransparency = true;
                        t.maxTextureSize = 256;
                        t.filterMode = FilterMode.Point;
                        t.wrapMode = TextureWrapMode.Clamp;
                        t.mipmapEnabled = true;
                        t.SaveAndReimport();
                    }
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    var asset = $"{dir}/{Path.GetFileNameWithoutExtension(path)}_{place}.mat";
                    var shader = Shader.Find(solid ? "Universal Render Pipeline/Lit" : "CoOp/MapDecal");
                    if (shader == null) throw new InvalidOperationException("Decal shader is missing.");
                    var material = AssetDatabase.LoadAssetAtPath<Material>(asset);
                    if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, asset); }
                    material.shader = shader;
                    material.SetTexture("_BaseMap", texture);
                    if (solid)
                    {
                        material.SetColor("_BaseColor", tint);
                        material.SetFloat("_Smoothness", 0f);
                        material.SetFloat("_AlphaClip", 1f);
                        material.SetFloat("_Cutoff", 0.5f);
                        material.EnableKeyword("_ALPHATEST_ON");
                        material.renderQueue = 2450;
                    }
                    else
                    {
                        material.SetColor("_Tint", tint);
                        material.SetFloat("_Own", own);
                        material.SetFloat("_Opacity", opacity);
                    }
                    EditorUtility.SetDirty(material);
                    list.Add(new DecalEntry { Material = material, Place = place, SizeMin = min, SizeMax = max, Spin = spin, Weight = weight / files.Length });
                }
            }
            var dark = new Color(0.32f, 0.3f, 0.27f);
            var damp = new Color(0.5f, 0.45f, 0.34f);
            var green = new Color(0.38f, 0.42f, 0.3f);
            // (no cracks and no torn wallpaper with bricks in it: walls are broken for real, MapDamage / BrokenWall)
            Kind("scratch", DecalPlace.Wall, 0.8f, 0.6f, 1.2f, 40f, dark, 0.3f, 0.8f);
            Kind("splatter", DecalPlace.Wall, 0.7f, 0.7f, 1.3f, 6f, new Color(0.45f, 0.16f, 0.12f), 0.2f, 0.85f);
            Kind("leak", DecalPlace.WallTop, 2f, 1f, 1.9f, 0f, damp, 0.4f, 0.75f);
            Kind("mould", DecalPlace.WallFoot, 1f, 0.8f, 1.6f, 0f, green, 0.4f, 0.75f);
            Kind("scorch", DecalPlace.WallFoot, 0.6f, 0.7f, 1.3f, 6f, new Color(0.2f, 0.18f, 0.16f), 0.2f, 0.8f);
            Kind("stain", DecalPlace.Floor, 1.6f, 0.8f, 1.9f, 180f, damp, 0.4f, 0.7f);
            Kind("footprints", DecalPlace.Floor, 0.6f, 1.6f, 2.3f, 180f, dark, 0.3f, 0.6f);
            Kind("splatter", DecalPlace.FloorWork, 0.6f, 0.8f, 1.6f, 180f, new Color(0.2f, 0.17f, 0.15f), 0.2f, 0.8f); // oil
            Kind("paper", DecalPlace.FloorWork, 0.6f, 0.8f, 1.2f, 180f, new Color(0.6f, 0.58f, 0.52f), 0f, 1f, true);
            Kind("mould", DecalPlace.Ceiling, 1f, 1f, 2.1f, 180f, green, 0.4f, 0.75f);
            Kind("stain", DecalPlace.Ceiling, 1f, 1f, 2.1f, 180f, damp, 0.4f, 0.7f);
            return list.ToArray();
        }

        // Rugs, drawn like the rest of the kit's textures (32x32, one tile = the whole rug).
        private static bool RugPixel(string name, int x, int y, float noise, out Color color)
        {
            color = default;
            if (!name.StartsWith("Rug")) return false;
            var n = (noise - 0.5f) * 0.07f;
            var edge = Mathf.Min(Mathf.Min(x, 31 - x), Mathf.Min(y, 31 - y));
            var cx = Mathf.Abs(x - 15.5f);
            var cy = Mathf.Abs(y - 15.5f);
            Color field, band, line;
            switch (name)
            {
                case "RugGreen": field = new Color(0.16f, 0.3f, 0.24f); band = new Color(0.42f, 0.16f, 0.13f); line = new Color(0.72f, 0.6f, 0.38f); break;
                case "RugMedallion": field = new Color(0.62f, 0.13f, 0.1f); band = new Color(0.13f, 0.16f, 0.32f); line = new Color(0.82f, 0.64f, 0.26f); break;
                case "RugFlat": field = new Color(0.5f, 0.42f, 0.32f); band = new Color(0.34f, 0.25f, 0.2f); line = new Color(0.68f, 0.6f, 0.46f); break;
                default: field = new Color(0.45f, 0.11f, 0.1f); band = new Color(0.15f, 0.14f, 0.24f); line = new Color(0.75f, 0.62f, 0.4f); break;
            }
            var c = field;
            if (edge == 0) c = line;                                   // the fringe
            else if (edge == 1 || edge == 5) c = Color.Lerp(band, line, 0.6f);
            else if (edge < 5) c = (x + y) % 4 == 0 ? line : band;      // the border's little diamonds
            else if (name == "RugFlat") c = y % 4 == 0 ? line : field;
            else if (name == "RugMedallion")
            {
                var d = Mathf.Sqrt(cx * cx + cy * cy);
                if (d < 2f || (d > 5f && d < 6.4f)) c = line;
                else if (d < 5f) c = band;
                else if (cx > 7f && cy > 7f && (int)(cx + cy) % 3 == 0) c = line; // corner clouds
            }
            else
            {
                var d = cx + cy * 0.8f;
                if (d < 2.5f || (d > 7f && d < 8.2f)) c = line;
                else if (d < 7f) c = band;
                else if ((x * 3 + y * 5) % 11 == 0) c = line;           // scattered flowers
            }
            if (noise > 0.93f) c *= 0.72f;                              // worn patches
            color = new Color(c.r + n, c.g + n, c.b + n);
            return true;
        }
    }
}
