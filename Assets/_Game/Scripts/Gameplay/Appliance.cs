using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A household appliance holding electricity (Watts). Hold the left button on it and your nose latches on
    // and drinks it into your energy tank (PlayerNose) at a flat, slow rate (PlayerNose.SuckRate, faster on
    // later stages), so bigger appliances simply take longer. No minigame. Drained, it stays where it is; nothing
    // is carried. It has no light of its own: looking at it shows its watts and an outline (ItemFeedback), no more. The host writes the remaining power; every peer shows it.
    // Draining it is not quiet: while a nose drinks, the appliance flares and ticks like a charger, and the host emits
    // a Noise every NoisePeriod with a radius that grows with its Watts (Noise.DrainRadius). Monsters in
    // range come over; once there they find the drinker by sight (TempMonster's usual chase).
    public sealed class Appliance : Interactable, IChargeGauge, INoseTarget
    {
        public static readonly List<Appliance> All = new();

        public string NameKey = "appliance.tv";
        public int Watts = 100;                   // how much power it holds (its worth; the host may spawn it with more)

        public const float NoisePeriod = 0.5f;

        public readonly NetworkVariable<float> Power = new(0f);
        public readonly NetworkVariable<bool> Draining = new(false);   // a nose is drinking from it right now
        private readonly NetworkVariable<int> rated = new(0);          // the host's Watts (every peer reads the same worth)

        // Overcharged (one per map, the host's MapBuilder picks it): three times the power and it shows - sparks,
        // trembling, a mark before the name. The first nose on it is heard all over the map, and every drink
        // from it carries twice as far.
        public const int OverchargedPower = 3;
        public const float OverchargedAlarm = 200f;
        public readonly NetworkVariable<bool> Overcharged = new(false);
        private bool alarmed;

        // Switched on by a nose pumping power in (Filling), or left running for a while as a lure: RunWatts pumped
        // into a radio, a toy, a TV or a tape player and it plays by itself for RunSeconds.
        public const float RunWatts = 30f, RunSeconds = 15f, RunRadius = 14f, RunNoisePeriod = 1f;
        public readonly NetworkVariable<bool> Filling = new(false);
        public readonly NetworkVariable<double> RunsUntil = new(0d);
        public bool Running => IsSpawned && NetTime < RunsUntil.Value && !IsEmpty;
        private float pumped, lastFillTime = -10f, nextLure, runRadius = RunRadius;
        private ApplianceReaction reaction;
        public ApplianceReaction Reaction => reaction;

        // How far a drink from it is heard now: its size, the noses on it, overload, overcharge.
        public float DrainRadius => Noise.DrainRadius(Overcharged.Value ? Watts / OverchargedPower : Watts)
            * (Overcharged.Value ? Suction.OverchargedNoise : 1f) * Suction.NoiseFactor(this);

        public bool IsEmpty => IsSpawned && Power.Value <= 0.5f;
        public bool IsGone => false;              // (kept for the HUD / labels: nothing hides appliances now)
        public int Remaining => IsSpawned ? Mathf.CeilToInt(Power.Value - 0.01f) : Watts;
        public float GaugeFraction => IsSpawned && Watts > 0 ? Mathf.Clamp01(Power.Value / Watts) : 0f;
        public bool GaugeCharging => false;
        public string DisplayName => IsSpawned && Overcharged.Value ? GameText.Format("appliance.overcharged", GameText.Get(NameKey)) : GameText.Get(NameKey);
        public override bool StickyHold => true;   // the nose stays latched while you look around

        private Rigidbody body;
        private Collider[] allColliders;
        private Collider mainCollider;
        private Renderer[] renderers;
        private bool wasEmpty;
        private float lastDrainTime = -10f, nextNoise;
        private Light flare;
        private float nextTick;

        protected override void Awake()
        {
            base.Awake();
            All.Add(this);
            body = GetComponent<Rigidbody>();
            allColliders = GetComponentsInChildren<Collider>(true);
            foreach (var c in allColliders) if (!c.isTrigger) { mainCollider = c; break; }
            // Only the renderers that are on in the scene: the primitive stand-ins under a dressed model are
            // switched off at build time and must stay off (they are larger than the model and would cover it).
            var shown = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.enabled) shown.Add(r);
            renderers = shown.ToArray();
            CoOpHorror.UI.ItemFeedback.Ensure();
            reaction = gameObject.AddComponent<ApplianceReaction>();
            reaction.Bind(this);
            if (CoOpHorror.Map.LureFurniture.KindOf(this) is { } lure) CoOpHorror.Map.LureFurniture.Put(gameObject, lure, this);
        }

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            wasEmpty = false;
            if (IsServer) rated.Value = Watts;
            else if (rated.Value > 0) Watts = rated.Value;
            // (after the host's figure is in: an overcharged small one counts as big on every peer)
            if (Watts >= TempMonster.BigWatts) StartCoroutine(PlugInSoon());
            if (!IsServer) return;
            // Every new room starts full.
            Power.Value = Watts;
            Draining.Value = Filling.Value = false;
            RunsUntil.Value = 0d;
            alarmed = false;
            pumped = nextLure = 0f;
            lastDrainTime = lastFillTime = -10f;
            nextNoise = 0f;
            if (body != null) body.isKinematic = true;
        }

        // Host: set off by a player (LureFurniture): it runs by itself and is heard `radius` away.
        public void ServerRun(float seconds, float radius)
        {
            if (!IsServer || !IsSpawned || IsEmpty) return;
            runRadius = radius;
            RunsUntil.Value = NetTime + seconds;
        }

        // Its lead to a socket on the wall, once this peer's map stands around it (WallCord).
        private System.Collections.IEnumerator PlugInSoon()
        {
            yield return new WaitForSeconds(1f);
            if (IsSpawned) WallCord.Plug(transform);
        }

        // "헤어드라이어 / 100W" / "헤어드라이어 / 방전됨": its name and what it is worth (2026-12-06 우성: name too)
        public override string HoverInfo(PlayerInteractor who)
        {
            if (!IsSpawned || IsGone) return string.Empty;
            return HoverText(DisplayName, IsEmpty ? -1 : Remaining);
        }

        // The hover text of an appliance (also worn by the fan creature's disguise, so it reads the same). watts < 0: drained.
        public static string HoverText(string name, int watts) =>
            watts < 0 ? GameText.Format("hover.applianceDrained", name) : GameText.Format("hover.applianceNameWatts", name, watts);

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (IsGone) return InteractKind.None;
            if (IsEmpty)
            {
                prompt = GameText.Format("interact.drained", DisplayName);
                return InteractKind.None;
            }
            if (PlayerNose.TankFull(who))
            {
                prompt = PlayerNose.FullPrompt(who);
                return InteractKind.None;
            }
            prompt = GameText.Format("interact.suck", DisplayName, Remaining);
            return InteractKind.Hold;
        }

        // The nose drinks: power moves from the appliance into the holder's tank (until the tank is full).
        public override bool ServerHold(PlayerInteractor who, float dt)
        {
            if (IsGone || IsEmpty || PlayerNose.TankFull(who)) return false;
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null) return false;
            var taken = Suction.ServerDrink(who, nose, Power.Value, dt);
            Power.Value = Mathf.Max(0f, Power.Value - taken);
            if (taken > 0f) ServerDrainSignal();
            if (IsEmpty)
            {
                Power.Value = 0f;
                if (StageDirector.Instance != null) StageDirector.Instance.ServerEmptied(this);
                return false;
            }
            return true;
        }

        // Host: the vacuum creature drinks from it (TempMonster.V36): it flares as under a nose, but calls nobody over.
        public float ServerSuckedDry(float watts)
        {
            if (!IsServer || !IsSpawned || IsEmpty || watts <= 0f) return 0f;
            var taken = Mathf.Min(watts, Power.Value);
            Power.Value -= taken;
            lastDrainTime = Time.time;
            if (!Draining.Value) Draining.Value = true;
            return taken;
        }

        // Host: the drink is loud and bright. Emits right away when a drink starts, then every NoisePeriod.
        private void ServerDrainSignal()
        {
            lastDrainTime = Time.time;
            if (!Draining.Value) Draining.Value = true;
            if (Overcharged.Value && !alarmed)
            {
                alarmed = true;
                Noise.Emit(transform.position, OverchargedAlarm);
                OverchargedFxRpc();
            }
            if (Time.time < nextNoise) return;
            nextNoise = Time.time + NoisePeriod;
            Noise.Emit(transform.position, DrainRadius, NoiseKind.Drain);
        }

        // Right button: the nose pumps power back in from the tank (switches it on again).
        public override InteractKind DescribeRight(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (!IsSpawned || Power.Value >= Watts - 0.5f) return InteractKind.None;
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null || nose.Energy.Value < 0.5f) return InteractKind.None;
            prompt = GameText.Format("interact.giveBack", DisplayName, Remaining, Watts);
            return InteractKind.Hold;
        }

        public override bool ServerHoldRight(PlayerInteractor who, float dt)
        {
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null || Power.Value >= Watts - 0.01f) return false;
            var given = nose.ServerTake(Mathf.Min(PlayerNose.SuckRate * dt, Watts - Power.Value));
            Power.Value = Mathf.Min(Watts, Power.Value + given);
            nose.ServerSetFlow(given > 0f ? PlayerNose.FlowOut : PlayerNose.FlowNone);
            if (given > 0f)
            {
                lastFillTime = Time.time;
                if (!Filling.Value) Filling.Value = true;
                pumped += given;
                if (reaction != null && reaction.Plays && pumped >= Mathf.Min(RunWatts, Watts - 1f))
                {
                    pumped = 0f;
                    runRadius = RunRadius;
                    RunsUntil.Value = NetTime + RunSeconds;
                }
            }
            return Power.Value < Watts - 0.01f && nose.Energy.Value > 0.01f;
        }

        // The surge of an overcharged one, heard everywhere (nearer than it is, from where it is).
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void OverchargedFxRpc()
        {
            var at = transform.position + Vector3.up * 0.4f;
            ProtoAudio.PlayPitched(ProtoSound.Zap, at, 1f, 0.6f);
            var cam = Camera.main;
            if (cam == null) return;
            var from = cam.transform.position;
            var way = at - from;
            ProtoAudio.PlayPitched(ProtoSound.Bang, way.magnitude > 18f ? from + way.normalized * 18f : at, 0.9f, 0.62f);
            PowerLamp.FlickerNear(at, 20f, 2, 1.5f);
        }

        // Blackout (the transmitter fired): whatever is left on the map loses its power.
        public void ServerDischarge()
        {
            if (IsServer) Power.Value = 0f;
        }

        public Vector3 NosePoint(Vector3 from)
        {
            // the nearest of its real pieces (its hulls), a little into it
            var piece = SkinnedHitboxes.Nearest(allColliders, from, out var surface);
            if (piece == null) return transform.position + Vector3.up * 0.2f;
            return Vector3.Lerp(surface, piece.bounds.center, 0.08f);
        }

        private void Update()
        {
            if (!IsSpawned) return; // outside a room it stays as the scene placed it
            // Nobody drank for a moment (let go, drained, nose knocked off): the flare dies down.
            if (IsServer && Draining.Value && Time.time - lastDrainTime > 0.25f) Draining.Value = false;
            if (IsServer && Filling.Value && Time.time - lastFillTime > 0.25f) { Filling.Value = false; pumped = 0f; }
            if (IsServer && Running && Time.time >= nextLure)
            {
                nextLure = Time.time + RunNoisePeriod;
                Noise.Emit(transform.position, runRadius, NoiseKind.Lure);
            }

            var gone = IsGone;
            foreach (var r in renderers) if (r != null) r.enabled = !gone;
            foreach (var c in allColliders) if (c != null) c.enabled = !gone;

            var empty = IsEmpty;
            if (empty && !wasEmpty && !gone) ProtoAudio.Play(ProtoSound.Zap, transform.position + Vector3.up * 0.3f, 0.7f);
            wasEmpty = empty;

            UpdateDrainFx(!gone && !empty && Draining.Value);
        }

        // Every peer: while it is being drained, a flickering light reaching about as far as the monsters can
        // hear it, and a soft charging tick. Bigger appliances flare wider and louder.
        private void UpdateDrainFx(bool on)
        {
            if (on && flare == null)
            {
                var go = new GameObject("DrainFlare");
                go.transform.SetParent(transform, false);
                go.transform.position = mainCollider != null ? mainCollider.bounds.center + Vector3.up * 0.3f : transform.position + Vector3.up * 0.5f;
                flare = go.AddComponent<Light>();
                flare.type = LightType.Point;
                flare.color = new Color(1f, 0.86f, 0.62f);
                flare.shadows = LightShadows.None;
            }
            if (flare == null) return;
            flare.enabled = on;
            if (!on) return;
            var size = Mathf.InverseLerp(Noise.DrainRadius(20), Noise.DrainRadius(1000), DrainRadius);
            flare.range = DrainRadius * 0.75f;
            flare.intensity = Mathf.Lerp(1.2f, 3f, size) * (0.55f + 0.45f * Mathf.PerlinNoise(Time.time * 18f, GetInstanceID() * 0.01f));
            if (Time.time >= nextTick)
            {
                // a soft charging tick from the appliance itself; bigger ones are a bit louder and deeper
                nextTick = Time.time + Random.Range(0.55f, 0.8f);
                ProtoAudio.PlayPitched(ProtoSound.Charge, flare.transform.position, Mathf.Lerp(0.12f, 0.3f, size), Mathf.Lerp(1f, 0.85f, size));
            }
        }
    }
}
