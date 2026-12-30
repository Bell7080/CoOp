using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The old sets on the shop's TV rack: snow that jumps on every screen still on, and their light wavering with it.
    // Local only, nothing gameplay hangs on it.
    public sealed class ShopStatic : MonoBehaviour
    {
        public Renderer Screens;
        public int Slot;               // the material slot the lit screens share
        public Light Glow;
        public float Step = 0.07f;

        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");
        private MaterialPropertyBlock block;
        private Vector4 tiling;
        private float intensity;
        private float next;

        private void Start()
        {
            block = new MaterialPropertyBlock();
            if (Screens != null) tiling = Screens.sharedMaterials[Slot].GetVector(BaseMapSt);
            if (Glow != null) intensity = Glow.intensity;
        }

        private void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Step;
            if (Screens != null)
            {
                Screens.GetPropertyBlock(block, Slot);
                block.SetVector(BaseMapSt, new Vector4(tiling.x, tiling.y, Random.value, Random.value));
                Screens.SetPropertyBlock(block, Slot);
            }
            if (Glow != null) Glow.intensity = intensity * Random.Range(0.82f, 1.12f);
        }
    }
}
