using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Map
{
    // v0.27: what the building itself does. Everything here stands in the same place on every peer (built from the
    // seed), so only what happens is sent: furniture set off as a lure, water that stings, the country's own rule
    // (Korea's office announcements, Japan's quiet floors, China's leaking walls, America's car alarms).
    public sealed partial class StageMap
    {
        private const float ZapPeriod = 0.5f;
        private float nextZap, waterDebt;
        private readonly Dictionary<PlayerHealth, float> leaks = new();

        private static bool Playing => StageDirector.Instance != null && StageDirector.Instance.IsSpawned
            && StageDirector.Instance.Phase.Value is StagePhase.Exploring or StagePhase.Launching;

        public static bool In(MapCountry country) => Instance != null && Instance.IsSpawned && Instance.Country.Value == country
            && (StageDirector.Instance == null || StageDirector.Instance.Phase.Value != StagePhase.Shop);

        private void ResetFeatures()
        {
            nextZap = 0f;
            leaks.Clear();
            nextBroadcast = Time.time + Random.Range(BroadcastFirst.x, BroadcastFirst.y);
            BroadcastUntil = -1f;
            LureTarget = null;
            ClearSpilled();
        }

        // The fog stage: the dark is this much thicker (WorldVision.hlsl, WorldSight). Lit lamps still cut through.
        public const float FogThickness = 1.2f;
        private static readonly int FogId = Shader.PropertyToID("_ElecFog");

        private void Update()
        {
            var fog = IsSpawned && Special.Value == SpecialStage.Fog && !ShopFlow.InShop;
            Shader.SetGlobalFloat(FogId, fog ? FogThickness : 0f);
            if (!IsSpawned || Plan == null || Built == null) return;
            UpdateLures();
            UpdateLeaks();
            UpdateSpilled();
            if (!IsServer || !Playing) return;
            ServerTickExtra();
            ServerTickRespawns();
            ServerTickLures();
            ServerTickWater();
            ServerTickWallLeaks();
            ServerTickBroadcast();
        }

        // ---------------- furniture as a lure ----------------

        public static LureFurniture LureTarget { get; private set; }      // what this player could set off right now
        public static bool AutomationLure { get; set; }
        public const float LureReach = 2.6f;
        private float nextLook;

        private void UpdateLures()
        {
            var me = PlayerInteractor.Local;
            var able = me != null && Playing && FirstPersonController.Local != null && PlayerHealth.Local != null && !PlayerHealth.Local.IsDead.Value
                && !TempMonster.LocalPinned && !PlayerReviver.LocalLookingAtBody && PlayerReviver.LocalPullTarget == null;
            if (!able) { LureTarget = null; AutomationLure = false; return; }
            if (Time.time >= nextLook || AutomationLure)
            {
                nextLook = Time.time + 0.1f;
                LureTarget = null;
                if (SkinnedHitboxes.Cast(me.EyePosition, me.AimForward, LureReach, me.transform, null, out var hit))
                {
                    var found = hit.collider.GetComponentInParent<LureFurniture>();
                    if (found != null && found.Ready) LureTarget = found;
                }
            }
            var k = Keyboard.current;
            var press = (FirstPersonController.GameplayInputReady && k != null && k.eKey.wasPressedThisFrame) || AutomationLure;
            AutomationLure = false;
            if (!press || LureTarget == null) return;
            LureRpc(LureTarget.Kind, LureTarget.transform.position);
            LureTarget = null;
        }

        // Walking into a parked car sets off its alarm (America).
        private float nextBump;
        public void Bumped(Collider what, float speed)
        {
            if (speed < 1.2f || Time.time < nextBump || !In(MapCountry.Usa)) return;
            var car = what.GetComponentInParent<LureFurniture>();
            if (car == null || car.Kind != LureKind.Car || !car.Ready) return;
            nextBump = Time.time + 1f;
            LureRpc(LureKind.Car, car.transform.position);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void LureRpc(LureKind kind, Vector3 at, RpcParams sent = default)
        {
            var lure = LureFurniture.Find(kind, at);
            if (!Playing || lure == null || !lure.Ready) return;
            PlayerHealth who = null;
            foreach (var p in PlayerHealth.All) if (p != null && p.IsSpawned && p.OwnerClientId == sent.Receive.SenderClientId) who = p;
            if (who == null || who.IsDead.Value || (who.transform.position - lure.Middle).sqrMagnitude > 5f * 5f) return;
            if (lure.Machine != null) lure.Machine.ServerRun(LureFurniture.SecondsOf(kind), LureFurniture.RadiusOf(kind));
            LuredRpc(kind, lure.transform.position);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void LuredRpc(LureKind kind, Vector3 at)
        {
            var lure = LureFurniture.Find(kind, at);
            if (lure == null) return;
            ProtoAudio.Play(ProtoSound.Click, lure.Middle, 0.7f);
            lure.Begin();
        }

        private static void ServerTickLures()
        {
            foreach (var lure in LureFurniture.All)
            {
                if (lure == null || lure.Machine != null || !lure.Playing || Time.time < lure.NextNoise) continue;
                lure.NextNoise = Time.time + LureFurniture.Period;
                Noise.Emit(lure.Middle, LureFurniture.RadiusOf(lure.Kind), NoiseKind.Lure);
            }
        }

        // ---------------- marks on the Tab map ----------------

        public const int MarksEach = 3;
        public NetworkList<TeamMark> TeamMarks;

        // Owner: a click on the map (PlayerMapView). `reach` metres: how near counts as clicking your own mark.
        public void RequestMark(MarkKind kind, Vector3 at, float reach) => MarkRpc(kind, at, reach);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void MarkRpc(MarkKind kind, Vector3 at, float reach, RpcParams sent = default)
        {
            if (kind is not (MarkKind.Danger or MarkKind.Appliance or MarkKind.Meet) || float.IsNaN(at.x + at.y + at.z)) return;
            var who = sent.Receive.SenderClientId;
            reach = Mathf.Clamp(reach, 0.2f, 3f);
            var mine = 0;
            var first = -1;
            for (var i = 0; i < TeamMarks.Count; i++)
            {
                var m = TeamMarks[i];
                if (m.Owner != who) continue;
                if ((new Vector2(m.Position.x, m.Position.z) - new Vector2(at.x, at.z)).magnitude <= reach && Mathf.Abs(m.Position.y - at.y) < 1.5f)
                {
                    TeamMarks.RemoveAt(i);
                    return;
                }
                mine++;
                if (first < 0) first = i;
            }
            if (mine >= MarksEach) TeamMarks.RemoveAt(first);    // the oldest makes room
            TeamMarks.Add(new TeamMark { Owner = who, Kind = kind, Position = at });
        }

        // Somebody left the room: their marks go with them.
        public void ServerForgetMarks(ulong who)
        {
            if (!IsServer || !IsSpawned) return;
            for (var i = TeamMarks.Count - 1; i >= 0; i--) if (TeamMarks[i].Owner == who) TeamMarks.RemoveAt(i);
        }

        // ---------------- water ----------------

        private void ServerTickWater()
        {
            if (Time.time < nextZap) return;
            nextZap = Time.time + ZapPeriod;
            for (var i = 0; i < Built.Water.Count + spilled.Count; i++)
            {
                var water = i < Built.Water.Count ? Built.Water[i] : spilled[i - Built.Water.Count].Water;
                if (water == null) continue;
                var live = false;
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value || !water.Holds(WaterPuddle.Feet(p))) continue;
                    if (!p.TryGetComponent<PlayerNose>(out var nose) || nose.Fraction < WaterPuddle.LiveShare) continue;
                    nose.ServerTake(WaterPuddle.LeakPerSecond * ZapPeriod);
                    live = true;
                }
                if (!live) continue;
                foreach (var p in new List<PlayerHealth>(PlayerHealth.All))
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                    var away = WaterPuddle.Feet(p) - water.transform.position;
                    if (Mathf.Abs(away.y) > 1.5f || new Vector2(away.x, away.z).sqrMagnitude > WaterPuddle.StingRadius * WaterPuddle.StingRadius) continue;
                    p.ServerDrain(Mathf.RoundToInt(WaterPuddle.StingPerSecond * ZapPeriod));
                }
                StingRpc(water.transform.position, water.Radius);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void StingRpc(Vector3 at, float radius)
        {
            ElectricSpark.Burst(new Bounds(at + Vector3.up * 0.05f, new Vector3(radius * 1.3f, 0.06f, radius * 1.3f)), 5);
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var feet = WaterPuddle.Feet(p);
                if ((feet - at).sqrMagnitude > WaterPuddle.StingRadius * WaterPuddle.StingRadius) continue;
                var side = Random.insideUnitCircle * radius * 0.5f;
                ShockArc.Play(at + new Vector3(side.x, 0.03f, side.y), feet + Vector3.up * 0.35f, null, 0f);
            }
        }

        // Water a wet creature leaves where it walks (shop: the short-circuit water gun): the same water, dry again after
        // SpillSeconds. Laid on every peer as the host says.
        public const float SpillSeconds = 20f;
        public const int MostSpilled = 40;
        private readonly List<(WaterPuddle Water, float Until)> spilled = new();
        public int SpilledCount => spilled.Count;

        public void ServerSpillWater(Vector3 floor, float radius)
        {
            if (IsServer && IsSpawned) SpillWaterRpc(floor, radius, Random.Range(0f, 360f));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SpillWaterRpc(Vector3 floor, float radius, float turn)
        {
            if (Library == null || Library.Water == null) return;
            if (spilled.Count >= MostSpilled) DrySpilled(0);
            spilled.Add((WaterPuddle.Lay(transform, Library.Water, floor, radius, turn), Time.time + SpillSeconds));
        }

        private void UpdateSpilled()
        {
            for (var i = spilled.Count - 1; i >= 0; i--)
            {
                var (water, until) = spilled[i];
                if (water == null || Time.time >= until) { DrySpilled(i); continue; }
                water.transform.localScale = new Vector3(1f, 1f, 1f) * Mathf.Clamp01((until - Time.time) / 2f);   // (it dries from the edge)
            }
        }

        private void DrySpilled(int i)
        {
            if (spilled[i].Water != null) Destroy(spilled[i].Water.gameObject);
            spilled.RemoveAt(i);
        }

        private void ClearSpilled()
        {
            for (var i = spilled.Count - 1; i >= 0; i--) DrySpilled(i);
        }

        // ---------------- China: walls that leak ----------------

        public const float LeakReach = 1.2f, LeakPeriod = 2f, LeakWatts = 20f;
        private float nextLeakSpark;

        private void ServerTickWallLeaks()
        {
            foreach (var spot in Built.Leaks)
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                    if (leaks.TryGetValue(p, out var next) && Time.time < next) continue;
                    var away = p.transform.position - spot.Point;
                    var flat = new Vector2(away.x, away.z);
                    if (flat.sqrMagnitude > LeakReach * LeakReach || Vector3.Dot(away, spot.Normal) < 0f || Mathf.Abs(away.y) > 1.6f) continue;
                    if (!p.TryGetComponent<PlayerNose>(out var nose) || nose.Energy.Value < 1f) continue;
                    leaks[p] = Time.time + LeakPeriod;
                    nose.ServerTake(LeakWatts);
                    LeakRpc(spot.Point + spot.Normal * 0.03f, p.transform.position);
                }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void LeakRpc(Vector3 wall, Vector3 body) => ShockArc.Play(wall, body, null, 0f);

        // Every peer: the hint. A spark now and then at each spot near the camera.
        private void UpdateLeaks()
        {
            if (Built.Leaks.Count == 0 || Time.time < nextLeakSpark || Camera.main == null) return;
            nextLeakSpark = Time.time + Random.Range(0.7f, 1.6f);
            var eye = Camera.main.transform.position;
            LeakSpot? pick = null;
            var seen = 0;
            foreach (var spot in Built.Leaks)
                if ((spot.Point - eye).sqrMagnitude < 14f * 14f && Random.Range(0, ++seen) == 0) pick = spot;
            if (pick is not { } at) return;
            ElectricSpark.Burst(new Bounds(at.Point + at.Normal * 0.04f, Vector3.one * 0.12f), 5);
            ProtoAudio.PlayPitched(ProtoSound.Spark, at.Point + at.Normal * 0.1f, 0.4f, Random.Range(0.9f, 1.15f));
        }

        // ---------------- Korea: the management office ----------------

        public static readonly Vector2 BroadcastFirst = new(60f, 110f), BroadcastEvery = new(120f, 180f);
        public const float BroadcastSeconds = 10f;
        public const int BroadcastLines = 6;
        private float nextBroadcast;
        public static float BroadcastUntil { get; private set; } = -1f;
        public static bool Broadcasting => Time.time < BroadcastUntil && In(MapCountry.Korea);

        private void ServerTickBroadcast()
        {
            if (Country.Value != MapCountry.Korea || Time.time < nextBroadcast) return;
            nextBroadcast = Time.time + Random.Range(BroadcastEvery.x, BroadcastEvery.y);
            BroadcastRpc((byte)Random.Range(0, BroadcastLines));
        }

        public void ServerBroadcastNow() => nextBroadcast = 0f;    // development checks

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BroadcastRpc(byte line)
        {
            BroadcastUntil = Time.time + BroadcastSeconds;
            ItemHud.Notice(GameText.Get("broadcast." + line), false);
            var cam = Camera.main;
            if (cam == null) return;
            // out of the nearest speaker in the ceiling
            var inShip = StageDirector.Instance != null && StageDirector.Instance.InShip(cam.transform.position);
            ProtoAudio.PlayPitched(ProtoSound.OfficeBroadcast, cam.transform.position + Vector3.up * 1.4f + cam.transform.forward * 1.2f, inShip ? 0.25f : 0.8f, 1f);
        }

        // How far a noise really carries in this building (Noise.Emit). Japan's sliding doors: DragOpenable.HitStop.
        public static float Carries(float radius, NoiseKind kind)
        {
            if (kind == NoiseKind.Footstep && Broadcasting) return 0f;
            return radius;
        }
        public const float QuietDoors = 0.55f;
        public const float QuietTatami = 0.4f;      // (elsewhere 0.6)
    }

    // One mark a player put on the Tab map.
    public struct TeamMark : INetworkSerializable, System.IEquatable<TeamMark>
    {
        public ulong Owner;
        public MarkKind Kind;
        public Vector3 Position;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Owner);
            serializer.SerializeValue(ref Kind);
            serializer.SerializeValue(ref Position);
        }

        public bool Equals(TeamMark other) => Owner == other.Owner && Kind == other.Kind && Position == other.Position;
        public override bool Equals(object obj) => obj is TeamMark other && Equals(other);
        public override int GetHashCode() => System.HashCode.Combine(Owner, Kind, Position);
    }

    public struct LeakSpot
    {
        public Vector3 Point, Normal;
    }
}
