using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Map
{
    // A lampshade that shines with its lamp (MapDecor.DressLamp): paper, silk and glass glow as bright as the bulb
    // inside, and go dark when the lamp is drained.
    public sealed class LampGlow : MonoBehaviour
    {
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private PowerLamp lamp;
        private Renderer[] shades;
        private MaterialPropertyBlock block;
        private float strength;
        private float shown = -1f;

        public void Setup(PowerLamp owner, float glow)
        {
            lamp = owner;
            strength = glow;
            shades = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (lamp == null) return;
            var level = lamp.Level;
            if (Mathf.Abs(level - shown) < 0.005f) return;
            shown = level;
            var color = (lamp.Bulb != null ? lamp.Bulb.color : Color.white) * (strength * level);
            foreach (var r in shades)
            {
                r.GetPropertyBlock(block);
                block.SetColor(Emission, color);
                r.SetPropertyBlock(block);
            }
        }
    }
}
