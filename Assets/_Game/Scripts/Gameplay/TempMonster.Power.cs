using CoOpHorror.Localization;
using CoOpHorror.Player;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Creatures are lumps of electricity: their health is power (Power, out of CreatureSenses.Watts, 1000 W for
    // the small clock spider up to 5000 W for the TV walker). A nose can latch onto one at any time (it keeps
    // moving and attacking; a stun is just an easier moment) and drains its power at the usual flat rate, but
    // only a tenth of what it drains reaches the tank. Draining is as loud as any appliance. Drained to nothing,
    // the creature dies: it keels over on its side, fades away and leaves a battery (CreatureBattery) holding
    // a fifth of its power, which noses can only drink from.
    // The disguised fan looks like a 50 W desk fan to the nose; drinking from it turns it into the creature.
    // A teammate holding the left button on a clinging spider tears it off instead.
    public sealed partial class TempMonster : IChargeGauge
    {
        public const float TankShare = 0.1f;      // share of the drained power that reaches the drinker's tank
        public const float TransformerShare = 0.25f; // ... with the transformer adapter (shop)
        public const float BatteryShare = 0.2f;   // share of its power the dead creature leaves in its battery
        public const int DisguiseWatts = 100;     // what the disguised fan claims to hold

        // The hidden battery this creature drops when it dies (built with it).
        public CreatureBattery Battery;

        private float nextDrainNoise, ambushProgress;
        private Collider noseCollider;

        public override bool StickyHold => true;

        public string DisplayName => Kind switch
        {
            CreatureKind.TvWalker => GameText.Get("creature.tv"),
            CreatureKind.FanCrawler => GameText.Get("creature.fan"),
            CreatureKind.ClockSpider => GameText.Get("creature.clock"),
            CreatureKind.PowerStrip => GameText.Get("creature.strip"),
            CreatureKind.BlanketGhost => GameText.Get("creature.blanket"),
            CreatureKind.KettleWalker => GameText.Get("creature.kettle"),
            CreatureKind.SnapCamera => GameText.Get("creature.camera"),
            CreatureKind.MicrowaveWalker => GameText.Get("creature.microwave"),
            CreatureKind.VacuumBeast => GameText.Get("creature.vacuum"),
            CreatureKind.ClockMan => GameText.Get("creature.clockman"),
            _ => GameText.Get("creature.generic"),
        };

        public int Capacity => senses != null ? senses.Watts : 1000;
        public float FootRadius => body != null ? body.radius : 0.45f;   // (gadgets on the floor)
        private int RemainingWatts => Mathf.CeilToInt(Power.Value - 0.01f);
        private int DisguiseRemaining => Mathf.Max(1, Mathf.CeilToInt(DisguiseShownWatts - ambushProgress * PlayerNose.SuckRate));
        public bool Alive => IsSpawned && Mode.Value != CreatureMode.Dead;

        // The nose finds it (PlayerInteractor's nose assist) while it can be drunk from.
        public bool NoseDrainable => Alive && Power.Value > 0.5f && Mode.Value != CreatureMode.Latched;

        // The HUD gauge under the crosshair: its health (a disguised fan shows a desk fan's 50 W).
        public float GaugeFraction => !IsSpawned ? 0f
            : Mode.Value == CreatureMode.Disguised ? DisguiseRemaining / (float)DisguiseShownWatts
            : Capacity > 0 ? Mathf.Clamp01(Power.Value / Capacity) : 0f;
        public bool GaugeCharging => false;

        public override string HoverInfo(PlayerInteractor who)
        {
            if (!IsSpawned) return string.Empty;
            switch (Mode.Value)
            {
                case CreatureMode.Disguised: // exactly what a real fan shows
                    return Appliance.HoverText(GameText.Get(DisguiseNameKey), DisguiseRemaining);
                case CreatureMode.Dead:
                    return string.Empty;
                default:
                    return DisplayName + "\n" + GameText.Format("hover.watts", RemainingWatts, Capacity)
                        + (Kind is CreatureKind.PowerStrip or CreatureKind.VacuumBeast && Loot.Value >= 1f ? "\n" + GameText.Format("creature.stolen", Mathf.RoundToInt(Loot.Value)) : string.Empty);
            }
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (!Alive) return InteractKind.None;
            if (Mode.Value == CreatureMode.Latched)
            {
                if (LatchedTo.Value == who.NetworkObjectId) return InteractKind.None;
                prompt = GameText.Format(Kind == CreatureKind.ClockMan ? "interact.openCase" : "interact.pullOff", DisplayName);
                return InteractKind.Hold;
            }
            if (Power.Value <= 0.5f) return InteractKind.None;
            prompt = Mode.Value == CreatureMode.Disguised
                ? GameText.Format("interact.suck", GameText.Get(DisguiseNameKey), DisguiseRemaining)
                : GameText.Format("interact.suck", DisplayName, RemainingWatts);
            return InteractKind.Hold;
        }

        public override bool ServerHold(PlayerInteractor who, float dt)
        {
            if (!Alive) return false;
            if (Mode.Value == CreatureMode.Latched)
            {
                if (victim == null || who.gameObject == victim.gameObject) return false;
                pullProgress += dt;
                if (pullProgress < (Kind == CreatureKind.ClockMan ? JailOpenSeconds : PullSeconds)) return true;
                ServerRelease(true, Flat(victim.transform.position - who.transform.position));
                return false;
            }
            if (!ServerDrink(who, dt)) return false;
            if (Power.Value <= 0.5f) { ServerDie(); return false; }
            if (Mode.Value != CreatureMode.Disguised) return true;
            ambushProgress += dt;
            if (ambushProgress < AmbushAfter) return true;
            ServerAmbush(who.GetComponent<PlayerHealth>());
            return false;
        }

        // Host: the nose drains the creature's power; only a tenth of it reaches the tank.
        private bool ServerDrink(PlayerInteractor who, float dt)
        {
            if (Power.Value <= 0.5f) return false;
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null) return false;
            // (the overdrive nozzle, shop: three times as fast, but only the nose's own share of it is swallowed)
            var boost = PlayerItems.NozzleBoost(who);
            var drained = Mathf.Min(PlayerNose.SuckRateFor(who) * boost * dt, Power.Value);
            Power.Value = Mathf.Max(0f, Power.Value - drained);
            nose.ServerAdd(drained / boost * (PlayerItems.Level(who, Perk.Transformer) > 0 ? TransformerShare : TankShare));
            nose.ServerSetFlow(drained > 0f ? PlayerNose.FlowIn : PlayerNose.FlowNone);
            ServerCoolDown(dt); // (the kettle comes off the boil)
            if (drained <= 0f) return true;
            if (Time.time >= nextDrainNoise)
            {
                nextDrainNoise = Time.time + Appliance.NoisePeriod;
                Noise.Emit(transform.position, Noise.DrainRadius(Mathf.Min(Capacity, 1000)) * (PlayerItems.Level(who, Perk.Turbo) > 0 ? Suction.TurboNoise : 1f) * (boost > 1f ? PlayerItems.NozzleNoise : 1f), NoiseKind.Drain);
            }
            return true;
        }

        public Vector3 NosePoint(Vector3 from)
        {
            var onBody = hitboxes != null ? hitboxes.ClosestPoint(from) : null; // the nearest point of its real body
            if (onBody.HasValue) return onBody.Value;
            // disguised: its desk-fan pieces
            Vector3? piece = null;
            foreach (var c in GetComponentsInChildren<Collider>(false))
            {
                if (!c.enabled || c.isTrigger) continue;
                var p = SkinnedHitboxes.PointOn(c, from);
                if (piece == null || (p - from).sqrMagnitude < (piece.Value - from).sqrMagnitude) piece = p;
            }
            if (piece.HasValue) return piece.Value;
            if (noseCollider == null) noseCollider = body != null ? body : GetComponent<Collider>();
            if (noseCollider == null || !noseCollider.enabled) return transform.position + Vector3.up * EyeHeight;
            return Vector3.Lerp(SkinnedHitboxes.PointOn(noseCollider, from), noseCollider.bounds.center, 0.15f);
        }

        // ---------- mode changes (host) ----------

        // A breather (TV after a wall hit, fan overheated, spider torn off): it stands still; its power is untouched.
        private void ServerStun(float seconds)
        {
            ServerEndTv();
            HaltAgent();
            Chasing.Value = false;
            Recognizing.Value = false;
            lungeUntil = windupUntil = gustUntil = 0f;
            gustPending = false;
            modeUntil = Time.time + seconds;
            Mode.Value = CreatureMode.Stunned;
            StunFxRpc();
        }

        // Host: a discharge nose (PlayerItems) shocked it: it stands stunned for `seconds`, whatever it was doing. A
        // spider on somebody's head is knocked off (not by its own victim), one on the ceiling falls, and a "desk
        // fan" gives itself away.
        public bool ServerShock(PlayerInteractor who, float seconds)
        {
            if (!IsServer || !Alive || who == null) return false;
            switch (Mode.Value)
            {
                case CreatureMode.Latched:
                    if (victim == null || who.gameObject == victim.gameObject) return false;
                    ServerRelease(true, Flat(victim.transform.position - who.transform.position));
                    return true;
                case CreatureMode.Disguised:
                    ServerWake(false);
                    break;
                case CreatureMode.Stunned:
                    modeUntil = Mathf.Max(modeUntil, Time.time + seconds);
                    return true;
            }
            ServerStun(seconds);
            return true;
        }

        // Host: a gadget zaps it (EMP grenade, overvoltage mat, static fur): stunned for `seconds` whatever it was
        // doing. A spider on somebody's head is knocked off; a "desk fan" gives itself away.
        public bool ServerZap(float seconds)
        {
            if (!IsServer || !Alive) return false;
            switch (Mode.Value)
            {
                case CreatureMode.Latched:
                    ServerRelease(true, victim != null ? -victim.transform.forward : transform.forward);
                    modeUntil = Mathf.Max(modeUntil, Time.time + seconds);
                    return true;
                case CreatureMode.Disguised:
                    ServerWake(false);
                    break;
                case CreatureMode.Stunned:
                    modeUntil = Mathf.Max(modeUntil, Time.time + seconds);
                    StunFxRpc();
                    return true;
            }
            ServerStun(seconds);
            return true;
        }

        // Host: the wind-up clamp (shop): the spider on this player's head lets go at once, ringing and all.
        public static bool ServerClampOff(PlayerHealth p)
        {
            if (p == null) return false;
            foreach (var m in All)
            {
                if (m == null || !m.IsSpawned || m.Kind != CreatureKind.ClockSpider || m.Mode.Value != CreatureMode.Latched || m.LatchedTo.Value != p.NetworkObjectId) continue;
                m.ServerRelease(true, -p.transform.forward);
                return true;
            }
            return false;
        }

        // Host: up to `watts` of its power is taken out of it (the overvoltage mat). Returns what was taken.
        public float ServerTakePower(float watts)
        {
            if (!IsServer || !Alive || watts <= 0f) return 0f;
            var taken = Mathf.Min(watts, Power.Value);
            Power.Value = Mathf.Max(0f, Power.Value - taken);
            if (Power.Value <= 0.5f) ServerDie();
            return taken;
        }

        // Host: killed before and back again (StageMap.Respawn). It pays half, so nobody farms it.
        public bool CameBack { get; set; }

        // Bounty for a creature drained to death, paid to the team (2026-12-21 plan: spider low, TV high).
        public int Bounty => CameBack ? FullBounty / 2 : FullBounty;
        private int FullBounty => Kind switch
        {
            CreatureKind.ClockSpider => 20,
            CreatureKind.FanCrawler => 35,
            CreatureKind.TvWalker => 50,
            CreatureKind.PowerStrip => 40,
            CreatureKind.BlanketGhost => 30,
            CreatureKind.KettleWalker => 25,
            CreatureKind.SnapCamera => 20,
            CreatureKind.MicrowaveWalker => 35,
            CreatureKind.VacuumBeast => 40,
            CreatureKind.ClockMan => 60,
            _ => 25,
        };

        // Drained to nothing: it keels over, fades out (every peer, TempMonster.Creatures) and leaves a battery.
        private void ServerDie()
        {
            if (Mode.Value == CreatureMode.Dead) return;
            var dropAt = FloorUnder(transform.position); // (a spider drained on the ceiling falls; its battery lands below)
            if (Mode.Value == CreatureMode.Latched) ServerRelease(false, Vector3.zero);
            if (Mode.Value == CreatureMode.Disguised) ServerDropToFloor();
            ServerEndTv();
            HaltAgent();
            if (agent.enabled) agent.enabled = false;
            target = null;
            investigating = false;
            Chasing.Value = false;
            Recognizing.Value = false;
            lungeUntil = windupUntil = gustUntil = ringUntil = 0f;
            gustPending = false;
            Power.Value = 0f;
            Mode.Value = CreatureMode.Dead;
            if (StageDirector.Instance != null) StageDirector.Instance.ServerCreatureDown();
            if (Battery != null) Battery.ServerDrop(dropAt + Flat(transform.right).normalized * 0.6f, Mathf.RoundToInt(Capacity * BatteryShare + Loot.Value)); // (and everything the power strip stole)
            ServerResetNew();
            ServerEndSearch();
            ServerEndSiege();
            DeathFxRpc();
            if (StageDirector.Instance != null && StageDirector.Instance.Phase.Value != StagePhase.Shop)
            {
                StageDirector.Instance.ServerAddMoney(Bounty);
                BountyFxRpc(Bounty);
            }
        }

        // Back to the usual brain. A target it had before a stun or its gust is still remembered as just seen
        // (a wind-up or an overheat is no reason to forget).
        private void ServerWake(bool loud)
        {
            var wasDisguised = Mode.Value == CreatureMode.Disguised;
            Mode.Value = CreatureMode.Active;
            if (wasDisguised) ServerDropToFloor();
            nextLunge = Time.time + 1f;
            nextRepath = 0f;
            if (target != null && target.IsSpawned && !target.IsDead.Value)
            {
                lastSeenTime = Time.time;
                lastSeenPosition = target.transform.position;
            }
            if (loud) NoticeFxRpc();
        }

        // The disguised fan turns into the creature in the face of whoever drank from it (no recognition pause).
        private void ServerAmbush(PlayerHealth who)
        {
            ServerWake(false);
            if (who == null) return;
            AmbushFxRpc(who.OwnerClientId);
            target = who;
            lastSeenTime = Time.time;
            lastSeenPosition = who.transform.position;
            Recognizing.Value = false;
            Chasing.Value = true;
            nextLunge = 0f;
            transform.rotation = Quaternion.LookRotation(Flat(who.transform.position - transform.position).sqrMagnitude > 0.01f
                ? Flat(who.transform.position - transform.position) : transform.forward);
            NoticeFxRpc();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void AmbushFxRpc(ulong drinker)
        {
            if (NetworkManager != null && drinker == NetworkManager.LocalClientId) CrashIntro.Scare(0.5f, 0.7f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void StunFxRpc() => ProtoAudio.Play(ProtoSound.Stun, transform.position + Vector3.up, 0.6f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BountyFxRpc(int dollars)
        {
            var at = transform.position + Vector3.up * 1.2f;
            ProtoAudio.Play(ProtoSound.Purchase, at, 0.6f);
            ShopPopup.Show(at, GameText.Format("bounty.paid", dollars), new Color(1f, 0.85f, 0.3f), 0.5f);
            ItemHud.Notice(GameText.Format("bounty.notice", DisplayName, dollars), false);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void DeathFxRpc()
        {
            ProtoAudio.Play(ProtoSound.Zap, transform.position + Vector3.up, 0.9f);
            ProtoAudio.PlayPitched(ProtoSound.StingerStatic, transform.position + Vector3.up, 0.5f, 0.7f);
        }
    }
}
