using UnityEngine;

namespace CoOpHorror.Map
{
    // How much power the transmitter asks for: worked back from what the map holds (LevelDef.RequiredShare, 60 % of
    // the watts of every appliance put out, 2026-12-24 우성), so the goal always fits the map that came up.
    // MinRequired keeps poor maps from asking for too little: MapBuilder.Items puts out more appliances until the
    // map holds enough for it. Up to LastTableStage it is the difficulty table's; every stage after that is 15 %
    // more than the one before, rounded to 100 W, while noses stop getting faster (PlayerNose.MaxSuckStage).
    public static class StageCurve
    {
        public const int LastTableStage = 5;
        public const float Growth = 1.15f;
        public const int Step = 50;              // the requirement is a multiple of this

        public static int MinRequired(int stage, int table)
        {
            var watts = table;
            for (var s = LastTableStage + 1; s <= stage; s++) watts = Mathf.FloorToInt(watts * Growth / 100f + 0.5f) * 100;
            return watts;
        }

        // What the map must hold for the stage to ask for that much.
        public static int MinOnMap(int stage, LevelDef def) => Mathf.CeilToInt(MinRequired(stage, def.MinRequired) / def.RequiredShare);

        // The requirement of a finished map.
        public static int Settle(LevelDef def, int total) =>
            Mathf.Max(Step, Mathf.FloorToInt(total * def.RequiredShare / Step + 0.01f) * Step);
    }
}
