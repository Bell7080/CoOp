using System.Collections;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // What the gambling machines share (v0.26.2): how their ring of bulbs behaves, tinting one material slot, and the
    // big win's sound. Local presentation only.
    public static class CasinoShow
    {
        public enum Mood { Idle, Play, Tense, Win, Jackpot }

        public static readonly Color Warm = new(1f, 0.78f, 0.42f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        // `turns`: how far the comets have run round (Play), in thirds of the ring.
        public static void Bulbs(Renderer[] bulbs, Mood mood, float turns, float sinceWin, MaterialPropertyBlock block)
        {
            var count = bulbs != null ? bulbs.Length : 0;
            for (var i = 0; i < count; i++) LampTint.Set(bulbs[i], Bulb(i, count, mood, turns, sinceWin), block);
        }

        private static Color Bulb(int i, int count, Mood mood, float turns, float sinceWin)
        {
            switch (mood)
            {
                case Mood.Jackpot: // a rainbow running round, with white sparks
                    return Mathf.FloorToInt(Time.time * 16f + i * 7f) % 5 == 0 ? new Color(2.2f, 2.1f, 1.8f)
                        : Color.HSVToRGB(Mathf.Repeat((float)i / count - Time.time * 0.9f, 1f), 0.85f, 1f) * 1.7f;
                case Mood.Win:
                    return Mathf.FloorToInt(sinceWin * 7f) % 2 == i % 2 ? new Color(1.9f, 1.5f, 0.65f) : new Color(0.25f, 0.16f, 0.06f);
                case Mood.Tense: // all of them, quickly
                    return new Color(1.9f, 0.9f, 0.4f) * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 14f)));
                case Mood.Play: // three comets
                    var tail = Mathf.Repeat((float)i / count * 3f + turns, 1f);
                    return Color.Lerp(new Color(0.22f, 0.13f, 0.05f), new Color(1.9f, 1.4f, 0.55f), tail * tail * tail);
                default: // a slow wave
                    return Color.Lerp(new Color(0.45f, 0.29f, 0.11f), new Color(1.35f, 1f, 0.42f), 0.5f + 0.5f * Mathf.Sin(Time.time * 1.6f + i * Mathf.PI * 6f / count));
            }
        }

        // The light the bulbs throw on the machine.
        public static void Glow(Light glow, Mood mood, float sinceWin, float idle = 0.6f)
        {
            if (glow == null) return;
            glow.color = mood == Mood.Jackpot ? Color.HSVToRGB(Mathf.Repeat(Time.time * 0.9f, 1f), 0.55f, 1f) : Warm;
            glow.intensity = idle * mood switch
            {
                Mood.Jackpot => 3.6f + 1.6f * Mathf.Sin(Time.time * 24f),
                Mood.Win => 1.8f + Mathf.Sin(sinceWin * 22f),
                Mood.Tense => 1.4f + 0.6f * Mathf.Sin(Time.time * 28f),
                Mood.Play => 1.5f,
                _ => 1f,
            };
        }

        public static void Tint(Renderer r, int slot, Color color, MaterialPropertyBlock block)
        {
            r.GetPropertyBlock(block, slot);
            block.SetColor(BaseColor, color);
            r.SetPropertyBlock(block, slot);
        }

        public static Color BaseOf(Material m) => m.GetColor(BaseColor);

        public static int SlotOf(Renderer r, string material)
        {
            var mats = r.sharedMaterials;
            for (var i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name == material) return i;
            return -1;
        }

        // The big win: a rising run of chimes, then a rain of coins.
        public static IEnumerator Fanfare(Vector3 at)
        {
            float[] run = { 1f, 1.26f, 1.5f, 2f, 1.5f, 2f, 2.52f };
            foreach (var pitch in run)
            {
                yield return new WaitForSeconds(0.13f);
                ProtoAudio.PlayPitched(ProtoSound.Beep, at, 0.4f, pitch);
            }
            yield return Coins(at, 26);
        }

        public static IEnumerator Coins(Vector3 at, int count)
        {
            for (var i = 0; i < count; i++)
            {
                yield return new WaitForSeconds(Random.Range(0.05f, 0.14f));
                ProtoAudio.PlayPitched(ProtoSound.Click, at, 0.35f, Random.Range(1.7f, 2.4f));
            }
        }
    }
}
