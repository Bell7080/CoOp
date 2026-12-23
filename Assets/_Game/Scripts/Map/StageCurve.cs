using UnityEngine;

namespace CoOpHorror.Map
{
    // How much power the transmitter asks for, stage by stage. Up to LastTableStage it is the difficulty table's
    // MinRequired (or the table's share of the map, when that is more); every stage after that asks for 15 % more
    // than the one before, rounded to 100 W, while noses stop getting faster (PlayerNose.MaxSuckStage).
    // A map always holds at least MapSlack times what it asks for, so no stage is unwinnable (MapBuilder.Items
    // puts out more appliances, and Settle is the last word).
    public static class StageCurve
    {
        public const int LastTableStage = 5;
        public const float Growth = 1.15f;
        public const float MapSlack = 1.8f;

        public static int MinRequired(int stage, int table)
        {
            var watts = table;
            for (var s = LastTableStage + 1; s <= stage; s++) watts = Mathf.FloorToInt(watts * Growth / 100f + 0.5f) * 100;
            return watts;
        }

        // What the map must hold for the stage to be fair, before anything is settled.
        public static int MinOnMap(int stage, int table) => Mathf.CeilToInt(MinRequired(stage, table) * MapSlack);

        // The requirement of a finished map.
        public static int Settle(int stage, LevelDef def, int total)
        {
            var share = Mathf.RoundToInt(total * def.RequiredShare / 50f) * 50;
            var most = Mathf.FloorToInt(total / MapSlack / 50f) * 50;
            return Mathf.Max(300, Mathf.Min(Mathf.Max(share, MinRequired(stage, def.MinRequired)), most));
        }
    }
}
