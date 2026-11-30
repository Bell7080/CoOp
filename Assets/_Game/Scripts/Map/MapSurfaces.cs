using System.Collections.Generic;
using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Map
{
    // Puts the textured (PBR) surfaces on a stage map right after MapBuilder.Build, on every peer, before the
    // NavMesh bake: walls, floors and ceilings get the materials of Resources/SurfaceLibrary.asset (made by the
    // surfaces work, ElecMoleSurfaces) with UVs in metres, and the plaster walls of homes get wallpaper.
    // The library knows the old fixed map's materials; the map kit's own ones are mapped onto those here (on a
    // copy made at run time, the asset itself is left alone). The country looks with no PBR counterpart yet
    // (tatami, shoji, lacquer, striped wallpaper, wood panels and floors, red tiles, terrazzo, pit walls) keep
    // their own materials.
    public static class MapSurfaces
    {
        private static readonly Dictionary<string, string> Aliases = new()
        {
            ["MapFloorSmallTile"] = "FloorTile",       // kitchens, baths (the small 32 px tile shimmered)
            ["MapFloorChecker"] = "FloorTile",         // US kitchens and diners
            ["MapWallTile"] = "WallConcrete",          // kitchen / bath walls: painted block instead of tiny tiles
            ["MapFloorConcrete"] = "FloorConcrete",
            ["MapFloorLinoleum"] = "FloorJangpan",     // the library's linoleum
            ["MapFloorBeigeCarpet"] = "FloorCarpet",
            ["MapWallPlasterCream"] = "WallPlaster",
            ["MapWallPlasterWhite"] = "WallPlaster",
            ["MapWallPlasterGreen"] = "WallPlaster",
            ["MapMass"] = "WallConcrete",
        };

        private static SurfaceLibrary extended;

        public static int Apply(MapBuild build)
        {
            if (build == null) return 0;
            var library = Library();
            if (library == null) return 0;
            var homes = build.HomeRoomNames;
            var changed = library.Apply(build.Root, homes);
            if (build.Ceilings != null) changed += library.Apply(build.Ceilings, homes);
            return changed;
        }

        private static SurfaceLibrary Library()
        {
            if (extended != null) return extended;
            var source = SurfaceLibrary.Load();
            if (source == null) { Debug.LogWarning("[Surfaces] Resources/SurfaceLibrary.asset is missing"); return null; }
            extended = Object.Instantiate(source);
            extended.hideFlags = HideFlags.DontSave;
            var entries = new List<SurfaceLibrary.Entry>(source.Entries);
            foreach (var pair in Aliases)
            {
                if (entries.Exists(e => e.OldMaterial == pair.Key)) continue;
                var target = entries.Find(e => e.OldMaterial == pair.Value);
                if (target.Box == null && target.PerObject == null) continue;
                target.OldMaterial = pair.Key;
                entries.Add(target);
            }
            extended.Entries = entries.ToArray();
            return extended;
        }
    }
}
