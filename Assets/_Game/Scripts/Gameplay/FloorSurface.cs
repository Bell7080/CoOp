using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum FloorKind { Concrete, Metal, Jangpan, Tatami, Tile, Wood, Carpet }

    // What a mole is standing on, read from the material of whatever its feet touch (the map's floors, decks and
    // stairs, the ship, the shop, furniture). Each floor has its own footstep and carries it a different distance.
    public static class FloorSurface
    {
        private static readonly Dictionary<Material, FloorKind> Known = new();

        // First match wins ("FloorSmallTile" is a tile whatever else is in its name).
        private static readonly (string word, FloorKind kind)[] Words =
        {
            ("Tatami", FloorKind.Tatami),
            ("Carpet", FloorKind.Carpet), ("DockMat", FloorKind.Carpet), ("Rug", FloorKind.Carpet), ("Blanket", FloorKind.Carpet), ("Mattress", FloorKind.Carpet),
            ("Jangpan", FloorKind.Jangpan), ("Linoleum", FloorKind.Jangpan), ("Vinyl", FloorKind.Jangpan),
            ("Tile", FloorKind.Tile), ("Checker", FloorKind.Tile), ("Terrazzo", FloorKind.Tile), ("Marble", FloorKind.Tile),
            ("Wood", FloorKind.Wood), ("Mahogany", FloorKind.Wood), ("Plank", FloorKind.Wood),
            ("Metal", FloorKind.Metal), ("Grat", FloorKind.Metal), ("Steel", FloorKind.Metal), ("Rail", FloorKind.Metal),
        };

        // How far a footstep on it carries, against bare concrete.
        public static float Reach(FloorKind kind) => kind switch
        {
            FloorKind.Tatami => CoOpHorror.Map.StageMap.In(CoOpHorror.Map.MapCountry.Japan) ? CoOpHorror.Map.StageMap.QuietTatami : 0.6f,
            FloorKind.Carpet => 0.6f,
            FloorKind.Jangpan => 0.8f,
            FloorKind.Wood => 1.1f,
            FloorKind.Tile => 1.2f,
            FloorKind.Metal => 1.3f,
            _ => 1f,
        };

        public static ProtoSound Step(FloorKind kind) => kind switch
        {
            FloorKind.Tatami => ProtoSound.StepTatami,
            FloorKind.Carpet => ProtoSound.StepCarpet,
            FloorKind.Jangpan => ProtoSound.StepJangpan,
            FloorKind.Wood => ProtoSound.StepWood,
            FloorKind.Tile => ProtoSound.StepTile,
            FloorKind.Metal => ProtoSound.FootstepMetal,
            _ => ProtoSound.FootstepConcrete,
        };

        public static FloorKind Of(Collider ground)
        {
            if (ground == null) return FloorKind.Concrete;
            var renderer = ground.GetComponent<Renderer>();
            if (renderer == null) renderer = ground.GetComponentInParent<Renderer>();
            return Of(renderer != null ? renderer.sharedMaterial : null);
        }

        public static FloorKind Of(Material material)
        {
            if (material == null) return FloorKind.Concrete;
            if (Known.TryGetValue(material, out var kind)) return kind;
            kind = FloorKind.Concrete;
            foreach (var (word, k) in Words)
                if (material.name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0) { kind = k; break; }
            Known[material] = kind;
            return kind;
        }
    }
}
