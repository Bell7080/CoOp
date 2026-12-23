using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Power knocked out of a tank by a creature: it lies on the floor for LifeSeconds, sparking, and anyone may drink
    // it back up. It seeps away as it lies there. A flat look and a trigger: nothing solid, nobody trips over it.
    public sealed class PowerPuddle : Interactable, INoseTarget
    {
        public const float LifeSeconds = 20f;
        public const float LeastWatts = 5f;        // less than this is not worth a puddle
        public static readonly List<PowerPuddle> All = new();

        public Transform Look;                     // the flat surface, scaled with what was spilled
        public Renderer Surface;
        public Light Glow;

        public readonly NetworkVariable<float> Power = new(0f);
        public readonly NetworkVariable<float> Spilled = new(0f);
        public readonly NetworkVariable<double> SpilledAt = new(0d);

        public bool IsEmpty => !IsSpawned || Power.Value <= 0.5f;
        public bool NoseDrainable => !IsEmpty;
        public override bool StickyHold => true;
        public float Age => IsSpawned ? (float)(NetTime - SpilledAt.Value) : 0f;
        private float Strength => IsSpawned ? Mathf.Clamp01(Power.Value / Mathf.Max(1f, Spilled.Value)) : 0f;

        private MaterialPropertyBlock block;
        private float nextNoise, nextBuzz, glow;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly RaycastHit[] Hits = new RaycastHit[128];

        protected override void Awake()
        {
            base.Awake();
            All.Add(this);
            block = new MaterialPropertyBlock();
            if (Glow != null) glow = Glow.intensity;
        }

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        // Host: `watts` land on the floor under (or just beside) `at`. Nothing under it (a pit): they are gone.
        public static PowerPuddle ServerSpill(Vector3 at, float watts)
        {
            var library = CoOpHorror.Map.StageMap.Instance != null ? CoOpHorror.Map.StageMap.Instance.Library : null;
            if (library == null || library.PuddlePrefab == null || watts < LeastWatts) return null;
            var side = Random.insideUnitCircle * 0.5f;
            if (!Floor(at + new Vector3(side.x, 0f, side.y), out var floor) && !Floor(at, out floor)) return null;
            var go = Instantiate(library.PuddlePrefab, floor.point + floor.normal * 0.012f,
                Quaternion.FromToRotation(Vector3.up, floor.normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            var puddle = go.GetComponent<PowerPuddle>();
            puddle.Power.Value = puddle.Spilled.Value = watts;
            puddle.SpilledAt.Value = NetworkManager.Singleton.ServerTime.Time;
            go.GetComponent<NetworkObject>().Spawn(true);
            return puddle;
        }

        // The floor, not a player, a creature or a body lying in the way.
        private static bool Floor(Vector3 from, out RaycastHit floor)
        {
            floor = default;
            var best = float.MaxValue;
            var count = Physics.RaycastNonAlloc(from + Vector3.up * 0.2f, Vector3.down, Hits, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.distance >= best || hit.normal.y < 0.6f || hit.collider.attachedRigidbody != null
                    || hit.collider.GetComponentInParent<PlayerHealth>() != null || hit.collider.GetComponentInParent<TempMonster>() != null) continue;
                best = hit.distance;
                floor = hit;
            }
            return best < float.MaxValue;
        }

        public static void ServerClear()
        {
            foreach (var p in new List<PowerPuddle>(All))
                if (p != null && p.IsSpawned && p.IsServer) p.NetworkObject.Despawn(true);
        }

        public override string HoverInfo(PlayerInteractor who) =>
            IsEmpty ? string.Empty : GameText.Get("puddle.name") + "\n" + GameText.Format("hover.applianceWatts", Mathf.CeilToInt(Power.Value));

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (IsEmpty) return InteractKind.None;
            if (PlayerNose.TankFull(who))
            {
                prompt = PlayerNose.FullPrompt(who);
                return InteractKind.None;
            }
            prompt = GameText.Format("interact.suck", GameText.Get("puddle.name"), Mathf.CeilToInt(Power.Value));
            return InteractKind.Hold;
        }

        public override bool ServerHold(PlayerInteractor who, float dt)
        {
            if (IsEmpty || PlayerNose.TankFull(who) || !who.TryGetComponent<PlayerNose>(out var nose)) return false;
            var taken = Suction.ServerDrink(who, nose, Power.Value, dt, false);
            Power.Value = Mathf.Max(0f, Power.Value - taken);
            if (taken > 0f && Time.time >= nextNoise)
            {
                nextNoise = Time.time + Appliance.NoisePeriod;
                Noise.Emit(transform.position, Noise.DrainRadius(Mathf.RoundToInt(Spilled.Value)) * Suction.NoiseFactor(this), NoiseKind.Drain);
            }
            return !IsEmpty;
        }

        public Vector3 NosePoint(Vector3 from) => transform.position + transform.up * 0.02f;

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                // seeps away: whatever nobody drinks is gone when its time is up
                Power.Value = Mathf.Max(0f, Power.Value - Spilled.Value / LifeSeconds * Time.deltaTime);
                if (Age >= LifeSeconds || Power.Value <= 0f) { NetworkObject.Despawn(true); return; }
            }
            var strength = Strength;
            var spread = Mathf.SmoothStep(0.25f, 1f, Age / 0.35f) * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(Spilled.Value / 125f));
            if (Look != null) Look.localScale = new Vector3(spread, 1f, spread);
            var flicker = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 14f, transform.position.x);
            if (Surface != null)
            {
                Surface.GetPropertyBlock(block);
                block.SetColor(BaseColor, new Color(flicker, flicker, flicker, Mathf.Sqrt(strength) * 0.95f));
                Surface.SetPropertyBlock(block);
            }
            if (Glow != null) Glow.intensity = glow * strength * flicker;
            if (Time.time < nextBuzz) return;
            nextBuzz = Time.time + Random.Range(1.4f, 2.6f);
            ProtoAudio.PlayPitched(Random.value < 0.4f ? ProtoSound.Spark : ProtoSound.PuddleBuzz, transform.position, 0.12f + 0.2f * strength, Random.Range(0.9f, 1.15f));
        }
    }
}
