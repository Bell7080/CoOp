using CoOpHorror.Localization;
using CoOpHorror.Map;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Hurting a creature with something from the shop (the attack items: PlayerItems.Attack, Gadget.Attack). One way
    // in, host only: ServerHurt. A watt of damage is a watt of its power; at nothing it dies as if it had been drunk
    // dry (battery, bounty). Nothing of it reaches anybody's tank.
    //  - The TV walker only takes all of it on its screen: from any other side, half.
    //  - Wet (squirted with the water gun, WetSeconds): half as much again. Nothing else stacks. A wet creature leaves
    //    water behind where it walks, the same water that lies in bathrooms. A kettle goes cold at once.
    public sealed partial class TempMonster
    {
        public const float WetSeconds = 10f, WetBonus = 1.5f;
        public const float TvFrontAngle = 55f, TvOtherSide = 0.5f;
        public const float FlinchSeconds = 0.3f;
        public const float DripEvery = 0.9f, DripRadius = 0.45f;
        private const float SteadyShown = 0.5f;                  // steady damage is shown added up, this often

        public readonly NetworkVariable<double> WetUntil = new(0d);
        public bool Wet => Alive && NetTime < WetUntil.Value;
        public bool Flinching => Time.time < flinchShown;        // every peer: held still for a moment (RigAnimator)

        private float flinchUntil, flinchShown, steady, nextSteady;
        private bool steadyHalf;
        private Vector3 lastDrip;
        private ParticleSystem drips;

        // Is `from` in front of the TV's screen?
        private bool AtScreen(Vector3 from)
        {
            var way = Flat(from - transform.position);
            return way.sqrMagnitude > 0.09f && Vector3.Angle(Flat(transform.forward), way) < TvFrontAngle;
        }

        // How much of a blow from there gets through.
        public float HitShare(Vector3 from) => !IsTv || AtScreen(from) ? 1f : TvOtherSide;

        // Host: `watts` of electricity hit it from `from`. lasting: part of a steady stream (the numbers are added up).
        // Returns the power it lost.
        public float ServerHurt(float watts, Vector3 from, bool lasting = false)
        {
            if (!IsServer || !Alive || watts <= 0f) return 0f;
            ServerGiveAway();
            var share = HitShare(from);
            var lost = ServerTakePower(watts * share * (Wet ? WetBonus : 1f));
            ServerShowLoss(lost, share < 1f, lasting);
            if (Alive) ServerFeelHit(from);
            return lost;
        }

        // Host: a plug in its side (the outlet harpoon) drinks from it. `share`: HitShare where it struck.
        public float ServerSiphon(PlayerInteractor who, float watts, float share, float dt)
        {
            if (!IsServer || !Alive || who == null) return 0f;
            var lost = ServerTakePower(watts * share);
            if (who.TryGetComponent<PlayerNose>(out var nose))
                nose.ServerAdd(lost * (PlayerItems.Level(who, Perk.Transformer) > 0 ? TransformerShare : TankShare));
            ServerCoolDown(dt);
            ServerShowLoss(lost, share < 1f, true);
            return lost;
        }

        // Host: a "desk fan" hit by anything stops pretending.
        public void ServerGiveAway()
        {
            if (IsServer && Mode.Value == CreatureMode.Disguised) ServerWake(false);
        }

        // Host: it stops for a moment; a spider is swatted off the wall, the ceiling or somebody's head.
        public void ServerFlinch(Vector3 from)
        {
            if (!IsServer || !Alive) return;
            var away = Flat(transform.position - from);
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            FlinchRpc();
            if (Mode.Value == CreatureMode.Latched) { ServerRelease(true, away); return; }
            if (OffFloor)
            {
                if (surface == Surface.Falling) return;
                ServerStartFall(null);
                fallVelocity = away * 2f;
                return;
            }
            flinchUntil = Time.time + FlinchSeconds;
            if (agent.enabled && agent.isOnNavMesh) agent.Move(away * 0.12f);
        }

        // Host, from ServerTickBusy.
        private bool ServerTickFlinch()
        {
            if (Time.time >= flinchUntil) return false;
            HaltAgent();
            return true;
        }

        // Host: squirted. No damage of its own.
        public void ServerSoak()
        {
            if (!IsServer || !Alive) return;
            ServerGiveAway();
            WetUntil.Value = NetTime + WetSeconds;
            lastDrip = Vector3.one * float.MaxValue;
            if (Kind != CreatureKind.KettleWalker) return;
            Boil.Value = 0f;                 // cold at once: it has to come to the boil all over again
            coolingUntil = whistleUntil = 0f;
            if (!Whistling.Value) return;
            Whistling.Value = false;
        }

        // It goes to see where that came from (unless it already has somebody).
        private void ServerFeelHit(Vector3 from)
        {
            if (Mode.Value != CreatureMode.Active || target != null || NewKind || siegeUntil > 0f || investigating) return;
            investigating = true;
            noisePosition = from;
            lingerUntil = 0f;
        }

        private void ServerShowLoss(float lost, bool half, bool lasting)
        {
            if (lost <= 0f) return;
            if (!lasting) { HurtFxRpc(lost, half, Wet); return; }
            steady += lost;
            steadyHalf = half;
            if (!Alive) ServerFlushLoss();
        }

        private void ServerFlushLoss()
        {
            if (steady < 1f) return;
            HurtFxRpc(steady, steadyHalf, Wet);
            steady = 0f;
            nextSteady = Time.time + SteadyShown;
        }

        // Host, every frame.
        private void ServerTickHurt()
        {
            if (steady > 0f && Time.time >= nextSteady) ServerFlushLoss();
            if (!Wet || OffFloor || Mode.Value is CreatureMode.Latched or CreatureMode.Disguised) return;
            if (Flat(transform.position - lastDrip).sqrMagnitude < DripEvery * DripEvery) return;
            lastDrip = transform.position;
            if (StageMap.Instance != null) StageMap.Instance.ServerSpillWater(FloorUnder(transform.position), DripRadius);
        }

        // ---------- every peer ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void FlinchRpc() => flinchShown = Time.time + FlinchSeconds;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void HurtFxRpc(float watts, bool half, bool wet)
        {
            var middle = transform.position + transform.up * (EyeHeight * 0.75f);
            var side = Random.insideUnitCircle * 0.2f;
            // (in front of its body, on the side of whoever looks)
            var eye = Camera.main;
            var near = eye != null ? NosePoint(eye.transform.position) : middle;
            var shown = eye != null ? Vector3.MoveTowards(near, eye.transform.position, 0.12f) : middle;
            ShopPopup.Show(shown + new Vector3(side.x, 0.12f, side.y), GameText.Format(half ? "attack.half" : "attack.hit", Mathf.RoundToInt(watts)),
                half ? new Color(0.72f, 0.75f, 0.78f) : wet ? new Color(0.45f, 0.85f, 1f) : new Color(1f, 0.86f, 0.3f),
                eye != null ? Mathf.Clamp(Vector3.Distance(shown, eye.transform.position) * 0.42f, 0.35f, 2.2f) : 0.8f);   // (as big on the screen near and far)
            ElectricSpark.Burst(new Bounds(middle, new Vector3(0.7f, 0.7f, 0.7f)), watts >= 100f ? 7 : 3);
            ProtoAudio.PlayPitched(ProtoSound.Spark, middle, watts >= 100f ? 0.9f : 0.5f, Random.Range(0.8f, 1.05f));
        }

        // Dripping wet.
        private void UpdateDrips()
        {
            var on = IsSpawned && Wet;
            if (drips == null)
            {
                if (!on) return;
                drips = AttackFx.Drips(transform);
            }
            drips.transform.position = transform.position + transform.up * (EyeHeight * 0.7f);
            var emission = drips.emission;
            emission.rateOverTime = on ? 38f : 0f;
        }
    }
}
