using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Player
{
    // Any nose can bite a teammate and drink from their tank (left button), but slowly (PlainShare of the usual
    // rate, v0.27); nose-to-nose from the shop drinks at full speed. Troll play allowed (2026-12-21 plan). Sits on
    // the player object's root so the look ray finds it through the teammate's body hulls.
    public sealed class PlayerTankTap : Interactable, INoseTarget
    {
        public const float PlainShare = 0.4f;
        public static float ShareOf(PlayerInteractor who) => PlayerItems.Level(who, Perk.NoseToNose) > 0 ? 1f : PlainShare;

        private PlayerNose tank;
        private PlayerHealth health;
        private Collider[] hulls;
        private float nextNoise;

        public override bool StickyHold => true;

        protected override void Awake()
        {
            base.Awake();
            tank = GetComponent<PlayerNose>();
            health = GetComponent<PlayerHealth>();
        }

        private bool Open => IsSpawned && !IsOwnerLocal && health != null && !health.IsDead.Value && tank != null && tank.IsSpawned;
        private bool IsOwnerLocal => IsSpawned && IsOwner;

        public override bool TargetedBy(Collider c) => Open && !c.isTrigger;

        public override string HoverInfo(PlayerInteractor who)
        {
            if (!Open) return string.Empty;
            return GameText.Format("tap.hover", Mathf.RoundToInt(tank.Energy.Value), Mathf.RoundToInt(tank.Capacity));
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (!Open) return InteractKind.None;
            if (tank.Energy.Value < 0.5f) { prompt = GameText.Get("tap.empty"); return InteractKind.None; }
            if (PlayerNose.TankFull(who)) { prompt = PlayerNose.FullPrompt(who); return InteractKind.None; }
            prompt = GameText.Format("tap.suck", Mathf.RoundToInt(tank.Energy.Value));
            return InteractKind.Hold;
        }

        public override bool ServerHold(PlayerInteractor who, float dt)
        {
            if (who == null || who.gameObject == gameObject) return false;
            if (health == null || health.IsDead.Value || tank == null || tank.Energy.Value < 0.5f || PlayerNose.TankFull(who)) return false;
            var mine = who.GetComponent<PlayerNose>();
            if (mine == null) return false;
            var taken = Suction.ServerDrink(who, mine, tank.Energy.Value, dt, false, ShareOf(who));
            tank.ServerTake(taken);
            mine.ServerSetFlow(taken > 0f ? PlayerNose.FlowIn : PlayerNose.FlowNone);
            if (taken > 0f && Time.time >= nextNoise)
            {
                nextNoise = Time.time + Appliance.NoisePeriod;
                Noise.Emit(transform.position, Noise.DrainRadius(500) * (PlayerItems.Level(who, Perk.Turbo) > 0 ? Suction.TurboNoise : 1f), NoiseKind.Drain);
            }
            return tank.Energy.Value > 0.5f;
        }

        public Vector3 NosePoint(Vector3 from)
        {
            hulls ??= System.Array.FindAll(GetComponentsInChildren<Collider>(true), c => c is not CharacterController); // the body hulls, not the capsule
            var piece = SkinnedHitboxes.Nearest(hulls, from, out var surface);
            return piece != null ? surface : transform.position + Vector3.up * 0.8f;
        }
    }
}
