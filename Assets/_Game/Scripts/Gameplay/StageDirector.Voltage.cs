using CoOpHorror.Map;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The building's voltage, 0-100 and only ever up: time, the share of the required power the team has drunk
    // out of the building, and a little for every noise a player makes. It limits nothing; it wakes the place up.
    //   1 (0)  steady.
    //   2 (25) lamps stutter now and then and the hum of the wiring comes up under everything.
    //   3 (50) one more creature (a small one: CreatureGrades) comes in, out of everybody's sight; now and then a door closes by itself.
    //   4 (75) surge: one more creature (small or medium, never a TV), all of them faster, and the emergency lights are on.
    // The ship's screen shows it and a groan through the building marks each step; no text on the players' HUD.
    public sealed partial class StageDirector
    {
        public const float VoltagePerMinute = 4f;
        public const float VoltageForPower = 50f;      // once the whole requirement has been drunk
        // The first two stages wake up more slowly: a crew still learning the rules can be away with the power before
        // the surge (measured solo: 82 at the end of stage 1 with the full 50, two creatures more than its one).
        public static float PowerShare(int stage) => stage <= 1 ? 30f : stage == 2 ? 40f : VoltageForPower;
        public const float SurgeHaste = 1.15f;
        public const float ExtraCreatureAway = 20f;    // metres from every living player
        public static readonly float[] TierAt = { 25f, 50f, 75f };

        public readonly NetworkVariable<float> Voltage = new(0f);
        public static int TierOf(float voltage)
        {
            var tier = 1;
            foreach (var at in TierAt) if (voltage >= at) tier++;
            return tier;
        }
        public int Tier => IsSpawned ? TierOf(Voltage.Value) : 1;
        public static int CurrentTier => Instance != null && Instance.IsSpawned && Instance.Phase.Value == StagePhase.Exploring ? Instance.Tier : 1;
        public static bool Surging => Instance != null && Instance.IsSpawned && Instance.Tier >= 4 && Instance.Phase.Value != StagePhase.Shop;

        // Host: where the voltage comes from (development checks read the parts).
        public float VoltageTime { get; private set; }
        public float VoltageNoise { get; private set; }
        public float AbsorbedWatts { get; private set; }
        public int ExtraCreatures { get; private set; }
        private float nextExtra, nextDoor;

        public void ServerAbsorbed(float watts)
        {
            if (IsServer && Phase.Value == StagePhase.Exploring) AbsorbedWatts += watts;
        }

        private void ServerResetVoltage()
        {
            Voltage.Value = 0f;
            VoltageTime = VoltageNoise = AbsorbedWatts = 0f;
            ExtraCreatures = 0;
            nextExtra = 0f;
            nextDoor = Time.time + 20f;
            StageTally.Clear();
            Titles.Clear();
            Noise.Server -= OnServerNoise;
            Noise.Server += OnServerNoise;
        }

        // Every noise a player made: theirs in the results, and a little voltage. Creatures' own noises (an alarm, a
        // door they pushed) have nobody beside them and count for nothing.
        private void OnServerNoise(Vector3 at, float radius, NoiseKind kind)
        {
            if (!IsServer || !IsSpawned || Phase.Value != StagePhase.Exploring || kind == NoiseKind.Alarm) return;
            if (kind != NoiseKind.Lure)
            {
                PlayerHealth who = null;
                var near = kind == NoiseKind.Bang || radius >= HornRadius ? 36f : 12f;
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                    var distance = (p.transform.position - at).sqrMagnitude;
                    if (distance >= near) continue;
                    near = distance;
                    who = p;
                }
                if (who == null) return;
                StageTally.Of(who.OwnerClientId).Noise += Mathf.Min(radius, 40f);
            }
            VoltageNoise += NoiseVoltage(radius, kind);
        }

        public static float NoiseVoltage(float radius, NoiseKind kind) => kind switch
        {
            NoiseKind.Footstep => radius > Noise.WalkRadius ? 0.012f : 0f,   // running only
            NoiseKind.Drain => radius * 0.001f,                              // (twice a second)
            NoiseKind.Door => 0.06f,
            NoiseKind.Radio => radius >= HornRadius ? 1.5f : 0.1f,
            NoiseKind.Lure => 0.02f,
            _ => radius >= HornRadius ? 2f : 0.6f,
        };

        // Host, while exploring.
        private void ServerTickVoltage()
        {
            VoltageTime += VoltagePerMinute / 60f * Time.deltaTime;
            var needed = Transmitter.Instance != null ? Mathf.Max(1, Transmitter.Instance.RequiredWatts) : 2500;
            var total = Mathf.Min(100f, VoltageTime + PowerShare(Level.Value) * Mathf.Clamp01(AbsorbedWatts / needed) + VoltageNoise);
            if (total >= Voltage.Value + 0.25f || (total > Voltage.Value && TierOf(total) != Tier)) Voltage.Value = total;

            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && !p.IsDead.Value && InShip(p.transform.position)) StageTally.Of(p.OwnerClientId).Aboard += Time.deltaTime;

            var tier = Tier;
            if (ExtraCreatures < tier - 2 && Time.time >= nextExtra)
            {
                nextExtra = Time.time + 2f;
                if (StageMap.Instance != null && StageMap.Instance.ServerSpawnExtra(ExtraCreatureAway, CreatureGrades.ExtraGrade(ExtraCreatures))) ExtraCreatures++;
            }
            if (tier >= 3 && Time.time >= nextDoor)
            {
                nextDoor = Time.time + (SwingDoor.ServerCloseOne() ? Random.Range(18f, 40f) : 4f);
            }
        }

        // Development checks: jump to a voltage.
        public void ServerSetVoltage(float voltage)
        {
            if (!IsServer) return;
            VoltageTime += Mathf.Max(0f, voltage - Voltage.Value);
        }

        // ---------- every peer ----------

        private int shownTier;
        private float nextStutter;

        private void UpdateGrid()
        {
            if (!IsSpawned || Phase.Value != StagePhase.Exploring) { shownTier = 0; return; }
            var tier = Tier;
            if (shownTier == 0) shownTier = tier;   // (just arrived: nothing to announce)
            if (tier > shownTier) AnnounceTier(tier);
            shownTier = tier;
            if (tier < 2 || Time.time < nextStutter) return;
            nextStutter = Time.time + (tier == 2 ? Random.Range(5f, 11f) : tier == 3 ? Random.Range(3f, 7f) : Random.Range(1.5f, 4f));
            var cam = Camera.main;
            if (cam != null) PowerLamp.FlickerNear(cam.transform.position, 14f, Random.Range(1, 3), Random.Range(0.25f, 0.7f));
        }

        // The ship's screen sounds it, and the building groans where you stand.
        private void AnnounceTier(int tier)
        {
            var screen = Transmitter.Instance != null ? Transmitter.Instance.transform.position + Vector3.up * 1.5f : (ShipMin + ShipMax) * 0.5f;
            var pitch = 0.85f + 0.1f * tier;
            ProtoAudio.PlayPitched(ProtoSound.VoltageRise, screen, 0.9f, pitch);
            var cam = Camera.main;
            if (cam == null) return;
            var from = cam.transform.position;
            if (!InShip(from)) ProtoAudio.PlayPitched(ProtoSound.Rumble, from + Random.onUnitSphere * 6f, 0.25f + 0.1f * tier, 0.7f);
            PowerLamp.FlickerNear(from, 30f, 2, 1.2f);
        }

        // ---------- the results ----------

        public NetworkList<StageTitle> Titles;
        private ulong launchedBy = ulong.MaxValue;   // host: who pressed the launch button

        // Host: before the results are shown (the shop, or a defeat).
        private void ServerMakeTitles()
        {
            if (leftBehind.Count > 0 && launchedBy != ulong.MaxValue && !leftBehind.Contains(launchedBy))
                StageTally.Of(launchedBy).Abandoned += leftBehind.Count;
            Titles.Clear();
            foreach (var title in StageTally.Titles()) Titles.Add(title);
        }
    }
}
