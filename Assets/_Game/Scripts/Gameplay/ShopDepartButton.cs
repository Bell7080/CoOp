using CoOpHorror.Localization;
using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The shop's big depart button by the arrival dock: anyone presses it and the next stage starts (trolls
    // welcome: nobody is asked). The team's money and every upgrade carry over (ShopFlow.ServerDepart).
    public sealed class ShopDepartButton : Interactable
    {
        public Renderer Lamp;

        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (!ShopFlow.InShop) { prompt = string.Empty; return InteractKind.None; }
            prompt = GameText.Get("store.depart");
            return InteractKind.Press;
        }

        public override string HoverInfo(PlayerInteractor who) => GameText.Get("store.departHover");

        public override void ServerUse(PlayerInteractor who)
        {
            if (!ShopFlow.InShop || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            ProtoAudio.Play(ProtoSound.Alarm, transform.position + Vector3.up, 0.6f);
            ShopFlow.ServerDepart();
        }

        private void Update()
        {
            if (Lamp == null) return;
            var on = ShopFlow.InShop && Mathf.PingPong(Time.time * 1.5f, 1f) > 0.35f;
            Lamp.GetPropertyBlock(block);
            block.SetColor(BaseColor, on ? new Color(1f, 0.25f, 0.15f) : new Color(0.3f, 0.06f, 0.04f));
            Lamp.SetPropertyBlock(block);
        }
    }
}
