using System;
using UnityEngine;

namespace CoOpHorror.Map
{
    public enum PowerSize : byte { Tiny, Small, Medium, Large, Huge }

    // What an appliance holds, worked out from what the player sees (2026-12-30 우성: by its size and shape): the
    // litres it fills at its size in the game, less the empty space its shape leaves (a lamp, a table on legs).
    // The watts climb with the litres without a jump between the five sizes, so of two things the bulkier one holds
    // more; the real thing's power draw only shifts it 15 % up or down. The scale is cut to the energy tank
    // (PlayerNose.TankCapacity, 500 W): a large one fills it at most, a huge one is work for two noses or two trips.
    public static class AppliancePower
    {
        public static readonly float[] LitresUpTo = { 4f, 40f, 200f, 500f };   // Tiny, Small, Medium, Large; past that Huge
        private static readonly float[] Litres = { 0.8f, 4f, 40f, 200f, 500f, 1400f };
        private static readonly float[] Watts = { 20f, 40f, 110f, 240f, 500f, 1000f };   // at those litres; between them by the logarithm
        public const float DrawSwing = 0.15f;
        public const float WeakestDraw = 5f, StrongestDraw = 3000f;   // real watts: a clock radio .. a tumble dryer
        public const int Least = 20, Most = 1000;

        // seen: width x height x depth in the game, in metres. solid: the share of that box the shape fills.
        public static float LitresOf(Vector3 seen, float solid = 1f) => seen.x * seen.y * seen.z * 1000f * solid;

        public static PowerSize SizeOf(float litres)
        {
            for (var i = 0; i < LitresUpTo.Length; i++) if (litres <= LitresUpTo[i]) return (PowerSize)i;
            return PowerSize.Huge;
        }

        // To the nearest 10 W. draw: the real thing's, in watts (each doubling counts the same).
        public static int WattsOf(float litres, float draw)
        {
            litres = Mathf.Clamp(litres, Litres[0], Litres[^1]);
            var i = 0;
            while (i < Litres.Length - 2 && litres > Litres[i + 1]) i++;
            var watts = Mathf.Lerp(Watts[i], Watts[i + 1], Mathf.Log(litres / Litres[i]) / Mathf.Log(Litres[i + 1] / Litres[i]));
            var share = Mathf.Clamp01(Mathf.Log(Mathf.Max(1f, draw) / WeakestDraw) / Mathf.Log(StrongestDraw / WeakestDraw));
            watts *= 1f + DrawSwing * (2f * share - 1f);
            return Mathf.Clamp((int)Math.Floor(watts / 10f + 0.5f) * 10, Least, Most);
        }
    }
}
