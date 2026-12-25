using System;
using UnityEngine;

namespace CoOpHorror.Map
{
    public enum PowerSize : byte { Tiny, Small, Medium, Large, Huge }

    // What an appliance holds, worked out from the real thing (2026-12-24 우성: by size, in five sizes). Its real
    // bulk (width x height x depth) picks the size and with it a band of watts; its real power draw says where in
    // the band it lands. The bands are cut to the energy tank (PlayerNose.TankCapacity, 500 W): the best large one
    // fills an empty tank, a huge one is work for two noses or two trips. Each band is about twice the one before.
    public static class AppliancePower
    {
        public static readonly float[] LitresUpTo = { 1.5f, 18f, 200f, 500f };   // Tiny, Small, Medium, Large; past that Huge
        public static readonly (int least, int most)[] Bands = { (20, 40), (60, 110), (130, 240), (300, 500), (600, 1000) };
        public const float WeakestDraw = 5f, StrongestDraw = 3000f;   // real watts: a clock radio .. a tumble dryer

        public static PowerSize SizeOf(Vector3 metres)
        {
            var litres = metres.x * metres.y * metres.z * 1000f;
            for (var i = 0; i < LitresUpTo.Length; i++) if (litres <= LitresUpTo[i]) return (PowerSize)i;
            return PowerSize.Huge;
        }

        // To the nearest 10 W. draw: the real thing's, in watts (each doubling counts the same).
        public static int WattsOf(Vector3 metres, float draw)
        {
            var (least, most) = Bands[(int)SizeOf(metres)];
            var share = Mathf.Clamp01(Mathf.Log(Mathf.Max(1f, draw) / WeakestDraw) / Mathf.Log(StrongestDraw / WeakestDraw));
            return (int)Math.Floor(Mathf.Lerp(least, most, share) / 10f + 0.5f) * 10;
        }
    }
}
