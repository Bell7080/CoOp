using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum GadgetKind : byte { Mat, Emp, Battery, Kettle, Overload, Mine, Coil }   // (on prefabs: only append)

    // The shop's monster counters that lie in the world (v0.25), spawned by the host from PlayerItems.
    // Mat (overvoltage mat, set down): the first creature to step on it is stunned for MatStun seconds and
    //   MatWatts of its power go into the mat; a nose drinks it back out (left button).
    // Emp (EMP grenade, thrown): goes off EmpFuse seconds after it leaves the paw: creatures within EmpRadius are
    //   stunned for EmpStun seconds and the lamps around go dark for EmpDarkSeconds.
    // Battery (portable battery, thrown): holds what the thrower's tank gave it (BatteryWatts at most). Anyone
    //   drinks it (left button) or fills it again (right button).
    // Kettle (fake appliance, set down): looks like the electric kettle, watts and all. The nose that bites it gets a
    //   shock instead (KettleDamage, a scream) and the fake pops. Pure troll.
    // Overload, Mine, Coil: the attack items (Gadget.Attack).
    // The host simulates the rigidbody and ends it; its colliders are hulls of its own model.
    [RequireComponent(typeof(Rigidbody))]
    public sealed partial class Gadget : Interactable, INoseTarget, IChargeGauge
    {
        public const float MatStun = 4f, MatWatts = 200f, MatReach = 0.45f;
        public const float EmpFuse = 1.3f, EmpRadius = 6f, EmpStun = 3f, EmpDarkSeconds = 20f;
        public const float BatteryWatts = 200f;
        public const int KettleWatts = 190, KettleDamage = 5;
        public const float LifeSeconds = 600f;   // a forgotten gadget clears itself after ten minutes

        public static readonly List<Gadget> All = new();

        public GadgetKind Kind;
        public Renderer Indicator;     // glows with what is stored / the fuse blinking
        public Light Glow;

        public readonly NetworkVariable<float> Power = new(0f);
        public readonly NetworkVariable<bool> Armed = new(true);   // mat not yet stepped on, grenade not gone off, kettle not bitten
        public readonly NetworkVariable<double> BornAt = new(0d);

        private Rigidbody body;
        private Collider[] colliders;
        private MaterialPropertyBlock block;
        private float preset = -1f, restoreAt, nextKnock, nextNoise, endAt = -1f;
        private readonly List<(Collider mine, Collider theirs)> ignored = new();
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private double Now => NetworkManager != null ? NetworkManager.ServerTime.Time : 0d;
        private float Capacity => Kind == GadgetKind.Mat ? MatWatts : Kind == GadgetKind.Coil ? CoilCharge : BatteryWatts;
        public bool NoseDrainable => IsSpawned && ((Kind is GadgetKind.Mat or GadgetKind.Battery && Power.Value > 0.5f) || (Kind == GadgetKind.Kettle && Armed.Value) || CoilTakes);
        public float GaugeFraction => IsSpawned && Kind is GadgetKind.Mat or GadgetKind.Battery or GadgetKind.Coil ? Mathf.Clamp01(Power.Value / Capacity) : 0f;
        public bool GaugeCharging => false;
        public override bool StickyHold => true;
        private int Remaining => Mathf.CeilToInt(Power.Value - 0.01f);

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
            block = new MaterialPropertyBlock();
            All.Add(this);
        }

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        // Host, before Spawn: the watts it starts with (the portable battery).
        public void ServerPreset(float watts) => preset = watts;

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            Power.Value = Mathf.Max(0f, preset);
            Armed.Value = true;
            BornAt.Value = Now;
        }

        // Host: every gadget lying around goes (a new stage, the trip to the shop).
        public static void ServerClear()
        {
            foreach (var g in new List<Gadget>(All))
                if (g != null && g.IsSpawned && g.IsServer) g.NetworkObject.Despawn(true);
        }

        // Host: out of the thrower's paw. It passes the thrower's own body for the first moment only.
        public void ServerThrow(PlayerItems who, Vector3 velocity)
        {
            body.linearVelocity = velocity;
            body.angularVelocity = who.transform.right * 4f;
            foreach (var mine in colliders)
            foreach (var theirs in who.GetComponentsInChildren<Collider>())
            {
                if (!theirs.enabled) continue;
                Physics.IgnoreCollision(mine, theirs, true);
                ignored.Add((mine, theirs));
            }
            restoreAt = Time.time + 0.7f;
        }

        // ---------- what the crosshair says ----------

        private string Name => Kind switch
        {
            GadgetKind.Mat => GameText.Get("store.mat"),
            GadgetKind.Emp => GameText.Get("store.emp"),
            GadgetKind.Battery => GameText.Get("store.battery"),
            _ => GameText.Get("gadget.kettle"),      // what it pretends to be
        };

        public override string HoverInfo(PlayerInteractor who)
        {
            if (!IsSpawned) return string.Empty;
            if (Attacks) return AttackHover();
            switch (Kind)
            {
                case GadgetKind.Kettle:
                    return Armed.Value ? Name + "\n" + GameText.Format("hover.watts", KettleWatts, KettleWatts) : string.Empty;
                case GadgetKind.Emp:
                    return Name;
                case GadgetKind.Mat:
                    return Name + "\n" + (Armed.Value ? GameText.Get("gadget.matArmed") : Power.Value > 0.5f ? GameText.Format("hover.watts", Remaining, Mathf.RoundToInt(MatWatts)) : GameText.Get("hover.drained"));
                default:
                    return Name + "\n" + GameText.Format("hover.watts", Remaining, Mathf.RoundToInt(BatteryWatts));
            }
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (!IsSpawned) return InteractKind.None;
            if (Kind == GadgetKind.Kettle)
            {
                if (!Armed.Value) return InteractKind.None;
                if (PlayerNose.TankFull(who)) { prompt = PlayerNose.FullPrompt(who); return InteractKind.None; }
                prompt = GameText.Format("interact.suck", Name, KettleWatts);
                return InteractKind.Hold;
            }
            if (Attacks || Kind == GadgetKind.Emp || Power.Value <= 0.5f) return InteractKind.None;
            if (PlayerNose.TankFull(who)) { prompt = PlayerNose.FullPrompt(who); return InteractKind.None; }
            prompt = GameText.Format("interact.suck", Name, Remaining);
            return InteractKind.Hold;
        }

        public override InteractKind DescribeRight(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            var fills = Kind == GadgetKind.Battery ? Power.Value < BatteryWatts - 0.5f : CoilTakes;
            if (!IsSpawned || !fills) return InteractKind.None;
            if (!who.TryGetComponent<PlayerNose>(out var nose) || nose.Energy.Value < 1f) return InteractKind.None;
            prompt = GameText.Format("gadget.batteryFill", Kind == GadgetKind.Coil ? GameText.Get("store.coil") : Name);
            return InteractKind.Hold;
        }

        public override bool ServerHold(PlayerInteractor who, float dt)
        {
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null || PlayerNose.TankFull(who)) return false;
            if (Kind == GadgetKind.Kettle)
            {
                if (!Armed.Value) return false;
                Armed.Value = false;
                endAt = Time.time + 0.6f;
                var hurt = who.GetComponent<PlayerHealth>();
                if (hurt != null) hurt.ServerApplyDamage(KettleDamage, Vector3.zero);
                KettleFxRpc(who.OwnerClientId);
                return false;
            }
            if (Attacks || Kind == GadgetKind.Emp || Power.Value <= 0.5f) return false;
            var taken = Suction.ServerDrink(who, nose, Power.Value, dt, false);
            Power.Value = Mathf.Max(0f, Power.Value - taken);
            nose.ServerSetFlow(taken > 0f ? PlayerNose.FlowIn : PlayerNose.FlowNone);
            if (taken > 0f && Time.time >= nextNoise)
            {
                nextNoise = Time.time + Appliance.NoisePeriod;
                Noise.Emit(transform.position, Noise.DrainRadius(Mathf.RoundToInt(Capacity)) * Suction.NoiseFactor(this), NoiseKind.Drain);
            }
            return Power.Value > 0.5f;
        }

        public override bool ServerHoldRight(PlayerInteractor who, float dt)
        {
            if (Kind == GadgetKind.Coil) return ServerChargeCoil(who, dt);
            if (Kind != GadgetKind.Battery || Power.Value >= BatteryWatts - 0.5f) return false;
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null || nose.Energy.Value < 0.5f) return false;
            var given = nose.ServerTake(Mathf.Min(PlayerNose.SuckRate * dt, BatteryWatts - Power.Value));
            Power.Value = Mathf.Min(BatteryWatts, Power.Value + given);
            nose.ServerSetFlow(given > 0f ? PlayerNose.FlowOut : PlayerNose.FlowNone);
            return given > 0f && Power.Value < BatteryWatts - 0.5f;
        }

        public Vector3 NosePoint(Vector3 from)
        {
            var piece = SkinnedHitboxes.Nearest(colliders, from, out var surface);
            if (piece == null) return transform.position + Vector3.up * 0.1f;
            return Vector3.Lerp(surface, piece.bounds.center, 0.1f);
        }

        // ---------- host ----------

        private void FixedUpdate()
        {
            if (!IsServer || !IsSpawned) return;
            if (restoreAt > 0f && Time.time >= restoreAt)
            {
                restoreAt = 0f;
                foreach (var (mine, theirs) in ignored) if (mine != null && theirs != null) Physics.IgnoreCollision(mine, theirs, false);
                ignored.Clear();
            }
            if ((endAt > 0f && Time.time >= endAt) || Now > BornAt.Value + LifeSeconds || transform.position.y < PlayerHealth.FallKillHeight)
            {
                NetworkObject.Despawn(true);
                return;
            }
            if (Kind == GadgetKind.Mat && Armed.Value) ServerMatStep();
            if (Kind == GadgetKind.Emp && Armed.Value && Now >= BornAt.Value + EmpFuse) ServerBlow();
            if (Attacks) ServerTickAttack();
        }

        private void ServerMatStep()
        {
            var up = transform.position;
            foreach (var m in TempMonster.All)
            {
                if (m == null || !m.IsSpawned || !m.Alive || m.Mode.Value is CreatureMode.Latched or CreatureMode.Disguised) continue;
                var offset = m.transform.position - up;
                if (Mathf.Abs(offset.y) > 1.2f || new Vector2(offset.x, offset.z).magnitude > MatReach + m.FootRadius) continue;
                Armed.Value = false;
                m.ServerZap(MatStun);
                Power.Value = Mathf.Min(MatWatts, m.ServerTakePower(MatWatts));
                ZapFxRpc(m.NetworkObject, false);
                return;
            }
        }

        private void ServerBlow()
        {
            Armed.Value = false;
            endAt = Time.time + 0.4f;
            var at = transform.position;
            foreach (var m in TempMonster.All)
            {
                if (m == null || !m.IsSpawned || !m.Alive) continue;
                if (Vector3.Distance(m.transform.position + Vector3.up * 0.5f, at) > EmpRadius) continue;
                if (m.ServerZap(EmpStun)) ZapFxRpc(m.NetworkObject, true);
            }
            PowerLamp.ServerDarken(at, EmpRadius, EmpDarkSeconds);
            BlowFxRpc(at);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsServer || !IsSpawned || Time.time < nextKnock || collision.relativeVelocity.magnitude < 1.2f) return;
            nextKnock = Time.time + 0.15f;
            KnockRpc(Mathf.Clamp01(collision.relativeVelocity.magnitude / 8f));
        }

        // ---------- every peer ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void KnockRpc(float strength) => ProtoAudio.PlayPitched(ProtoSound.Clunk, transform.position, 0.2f + 0.4f * strength, 1.2f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ZapFxRpc(NetworkObjectReference monsterRef, bool emp)
        {
            monsterRef.TryGet(out var obj);
            var monster = obj != null ? obj.GetComponent<TempMonster>() : null;
            ProtoAudio.PlayPitched(ProtoSound.Zap, transform.position, 0.9f, emp ? 0.8f : 1.1f);
            if (monster == null) return;
            ShockArc.Play(transform.position + Vector3.up * 0.05f, monster.transform.position + Vector3.up * 0.6f, monster, emp ? EmpStun : MatStun);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BlowFxRpc(Vector3 at)
        {
            ProtoAudio.PlayPitched(ProtoSound.Bang, at, 1f, 0.6f);
            ProtoAudio.PlayPitched(ProtoSound.StingerStatic, at, 0.6f, 1.3f);
            for (var i = 0; i < 8; i++)
            {
                var dir = Quaternion.Euler(Random.Range(-20f, 40f), i * 45f + Random.Range(-15f, 15f), 0f) * Vector3.forward;
                ShockArc.Play(at, at + dir * Random.Range(2f, EmpRadius * 0.8f), null, 0f);
            }
            var flash = new GameObject("EmpFlash").AddComponent<Light>();
            flash.transform.position = at + Vector3.up * 0.5f;
            flash.type = LightType.Point;
            flash.color = new Color(0.55f, 0.8f, 1f);
            flash.range = EmpRadius * 1.6f;
            flash.intensity = 12f;
            Destroy(flash.gameObject, 0.18f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void KettleFxRpc(ulong victim)
        {
            var at = transform.position + Vector3.up * 0.2f;
            ProtoAudio.PlayPitched(ProtoSound.Zap, at, 1f, 0.9f);
            ProtoAudio.PlayPitched(ProtoSound.PlayerHurt, at, 1f, 1.35f);   // the scream
            ProtoAudio.PlayPitched(ProtoSound.Pop, at, 0.8f, 0.8f);
            if (NetworkManager.LocalClientId == victim) CrashIntro.Scare(0.6f, 0.5f);
            for (var i = 0; i < 4; i++) ShockArc.Play(at, at + Random.onUnitSphere * 0.7f + Vector3.up * 0.3f, null, 0f);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            ShowCoil();
            var color = Kind switch
            {
                GadgetKind.Overload or GadgetKind.Mine or GadgetKind.Coil => AttackColor(),
                GadgetKind.Emp => Armed.Value ? (Mathf.PingPong(Time.time * 6f, 1f) > 0.5f ? new Color(1.6f, 0.3f, 0.2f) : new Color(0.2f, 0.03f, 0.03f)) : new Color(0.6f, 0.85f, 1.6f),
                GadgetKind.Mat => Armed.Value ? new Color(1.2f, 0.75f, 0.1f) * (0.6f + 0.4f * Mathf.PingPong(Time.time, 1f)) : Color.Lerp(new Color(0.08f, 0.08f, 0.08f), new Color(0.35f, 1.2f, 1f), GaugeFraction),
                GadgetKind.Battery => Color.Lerp(new Color(0.12f, 0.03f, 0.03f), new Color(0.35f, 1.2f, 0.85f), GaugeFraction),
                _ => Armed.Value ? new Color(0.1f, 1f, 0.2f) : new Color(0.05f, 0.05f, 0.05f),
            };
            if (Glow != null)
            {
                Glow.enabled = Kind != GadgetKind.Kettle && (Armed.Value || GaugeFraction > 0.01f);
                Glow.color = color;
            }
            if (Indicator == null) return;
            LampTint.Set(Indicator, color, block);
        }
    }
}
