using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Tints only the lamp parts of a renderer: the material slots named ShopLampA / ShopLampB (bulbs, LEDs,
    // indicator windows modelled into a prop), leaving its other slots alone.
    public static class LampTint
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public static void Set(Renderer r, Color color, MaterialPropertyBlock block)
        {
            if (r == null) return;
            var mats = r.sharedMaterials;
            var any = false;
            for (var i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].name.StartsWith("ShopLamp", System.StringComparison.Ordinal)) continue;
                r.GetPropertyBlock(block, i);
                block.SetColor(BaseColor, color);
                r.SetPropertyBlock(block, i);
                any = true;
            }
            if (any || mats.Length != 1) return;
            r.GetPropertyBlock(block);          // a lamp that is nothing but its bulb
            block.SetColor(BaseColor, color);
            r.SetPropertyBlock(block);
        }
    }
}
