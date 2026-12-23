using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The shop's living lights, local only (nothing gameplay hangs on them): every bulb on the machines and the
    // neon frame is in one of two material slots (ShopLampA / ShopLampB) and the two take turns being bright, so
    // the bulbs chase; and the store's fluorescent fittings listed in Flicker stutter now and then like old tubes.
    public sealed class ShopLamps : MonoBehaviour
    {
        public float ChaseSeconds = 0.32f;
        public Color On = new(1f, 0.82f, 0.38f);
        public Color Off = new(0.28f, 0.2f, 0.12f);
        public Light[] Flicker;
        public Renderer[] FlickerTubes;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private readonly List<(Renderer renderer, int index, bool a)> bulbs = new();
        private MaterialPropertyBlock block;
        private float[] baseIntensity;
        private float nextStutter;
        private float stutterUntil;
        private int lastPhase = -1;

        private void Start()
        {
            block = new MaterialPropertyBlock();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!IsShopChild(r.transform)) continue;
                var mats = r.sharedMaterials;
                for (var i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name == "ShopLampA") bulbs.Add((r, i, true));
                    else if (mats[i].name == "ShopLampB") bulbs.Add((r, i, false));
                }
            }
            baseIntensity = new float[Flicker?.Length ?? 0];
            for (var i = 0; i < baseIntensity.Length; i++) baseIntensity[i] = Flicker[i] != null ? Flicker[i].intensity : 0f;
            nextStutter = Time.time + Random.Range(2f, 5f);
        }

        private static bool IsShopChild(Transform t)
        {
            for (; t != null; t = t.parent) if (t.name.StartsWith("Proto_Shop")) return true;
            return false;
        }

        private void Update()
        {
            var phase = Mathf.FloorToInt(Time.time / ChaseSeconds) & 1;
            if (phase != lastPhase)
            {
                lastPhase = phase;
                foreach (var (r, index, a) in bulbs)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block, index);
                    block.SetColor(BaseColor, a == (phase == 0) ? On : Off);
                    r.SetPropertyBlock(block, index);
                }
            }
            if (Flicker == null || Flicker.Length == 0) return;
            if (Time.time >= nextStutter)
            {
                stutterUntil = Time.time + Random.Range(0.25f, 0.9f);
                nextStutter = stutterUntil + Random.Range(2.5f, 7f);
            }
            var stutter = Time.time < stutterUntil;
            var lit = !stutter || Mathf.PerlinNoise(Time.time * 23f, 0.5f) > 0.55f;
            for (var i = 0; i < Flicker.Length; i++)
                if (Flicker[i] != null) Flicker[i].intensity = lit ? baseIntensity[i] : baseIntensity[i] * 0.08f;
            if (FlickerTubes != null)
                foreach (var tube in FlickerTubes)
                {
                    if (tube == null) continue;
                    // (it goes dark, it does not vanish: a tube nobody sees would still be solid)
                    tube.GetPropertyBlock(block);
                    block.SetColor(BaseColor, lit ? tube.sharedMaterial.GetColor(BaseColor) : new Color(0.3f, 0.32f, 0.3f));
                    tube.SetPropertyBlock(block);
                }
        }
    }
}
