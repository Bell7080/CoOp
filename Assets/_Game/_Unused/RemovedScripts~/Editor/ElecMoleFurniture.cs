using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // Furniture quality pass (user request 2026-11-28): the bright, toy-like Kenney pieces that stand where the
    // player looks most are swapped for CC0 Poly Haven furniture (converted by tools/blender/polyhaven_to_prop.py)
    // everywhere they are used, without touching the places that use them. Kenney models face their local -Z and
    // Poly Haven ones +Z, so a swapped model turns half round. The kitchen cupboards, lockers and wardrobes
    // (openable, ElecMoleOpenables) are left as they are.
    public static partial class ElecMolePrototypeSetup
    {
        private static readonly Dictionary<string, string> FurnitureUpgrades = new()
        {
            ["KenneyFurniture/loungeSofa"] = PH("sofa_02"),
            ["KenneyFurniture/loungeChair"] = PH("ArmChair_01"),
            ["KenneyFurniture/chairDesk"] = PH("SchoolChair_01"),
            ["KenneyFurniture/bookcaseOpen"] = PH("wooden_bookshelf_worn"),
            ["KenneyFurniture/bookcaseClosedWide"] = PH("vintage_cabinet_01"),
            ["KenneyFurniture/bookcaseOpenLow"] = PH("painted_wooden_shelves"),
            ["KenneyFurniture/sideTableDrawers"] = PH("painted_wooden_nightstand"),
            ["KenneyFurniture/cabinetTelevision"] = PH("modern_wooden_cabinet"),
        };

        private static string UpgradedModel(string path) => FurnitureUpgrades.TryGetValue(path, out var better) ? better : path;

        private static float UpgradeYaw(string path) => FurnitureUpgrades.ContainsKey(path) ? 180f : 0f;
    }
}
