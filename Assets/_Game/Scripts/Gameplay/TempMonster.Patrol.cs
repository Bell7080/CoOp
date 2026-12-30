using System.Collections.Generic;
using CoOpHorror.Map;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Gameplay
{
    // Where a creature goes when it has nobody to chase and nothing to look at (host), and what the blackout does
    // to each of them.
    //
    // Patrol: a new room every 25-40 s. Six times out of ten it is a room next to (never the same as) the one a
    // living player is in, otherwise any room on the map: it wanders over, it does not know where you are. For
    // the first 45 s of a stage it keeps away from the players. Until the next draw it strolls about its room.
    //
    // Rest: one that is there from the start stays in its room for a while (CreatureGrades.RestSeconds), until somebody
    // comes near or something catches its attention. Going away: after three to four minutes up and about, one that has
    // had nobody near it for half a minute leaves the map and comes in elsewhere later (StageMap.Respawn).
    //
    // Blackout (the transmitter has fired, until the shop): the TV's screen lights its own way and it sees far in
    // the dark, the fan runs for the ship and searches around its door, the clock spider rings at once and
    // every few seconds after that.
    public sealed partial class TempMonster
    {
        public const float PatrolMin = 25f, PatrolMax = 40f;   // seconds between draws
        public const float PatrolNearPlayers = 0.6f;           // share of draws that lead to a room near a player's
        public const float PatrolGrace = 45f;                  // seconds at the start of a stage it keeps away from them
        public const float ShipSearchSeconds = 5f;
        public const float FarAlarm = 24f;                     // the blackout alarm is heard from this close at least

        private float patrolUntil, patrolPause, nextShipSearch, blackoutAlarmAt = -1f;
        private Vector3 patrolPoint, shipSearchPoint;
        private bool patrolSet;
        private static readonly List<PlanRoom> Candidates = new();
        private static readonly HashSet<int> NearRooms = new(), PlayerRooms = new();
        private static NavMeshPath probe;

        // The room it is heading for or strolling in (-1: none yet), and how the last draw went (development checks).
        public int PatrolRoom { get; private set; } = -1;
        public bool PatrolledNear { get; private set; }
        public int PatrolDraws { get; private set; }

        private float BlackoutHaste => Kind == CreatureKind.FanCrawler && Blackout ? FanBlackoutHaste : 1f;

        // The building's voltage at its worst (StageDirector.Voltage): every one of them walks and climbs faster.
        private float SurgeHaste => StageDirector.SurgeHaste * HurtHaste;   // (and slower when nearly empty)

        private void ServerResetPatrol()
        {
            patrolUntil = patrolPause = nextShipSearch = 0f;
            blackoutAlarmAt = -1f;
            patrolSet = false;
            PatrolRoom = -1;
            PatrolDraws = 0;
        }

        public const float RestWakes = 12f, LonelyAt = 20f;    // metres
        public float RestFor { get; set; }                     // host, set before it spawns
        public bool Resting => !Blackout && Time.time < restUntil && Time.time - lastPatrol < 0.5f;
        private float restUntil = -1f, lastPatrol = -10f, leaveAfter = -1f, lonely, lonelyFor;

        // True: it does not go anywhere now (or it is about to be gone).
        private bool ServerRestOrLeave()
        {
            var calledAway = Time.time - lastPatrol > 0.5f;    // it was after something, or stunned
            lastPatrol = Time.time;
            if (restUntil < 0f) restUntil = Time.time + RestFor;
            else if (calledAway) restUntil = 0f;
            var near = float.MaxValue;
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && !p.IsDead.Value) near = Mathf.Min(near, (p.transform.position - transform.position).sqrMagnitude);
            if (near < RestWakes * RestWakes) restUntil = 0f;
            if (Resting)
            {
                if (agent.hasPath) agent.ResetPath();
                return true;
            }
            if (leaveAfter < 0f)
            {
                leaveAfter = Time.time + Random.Range(180f, 240f);
                lonelyFor = Random.Range(20f, 40f);
            }
            lonely = near > LonelyAt * LonelyAt ? lonely + Time.deltaTime : 0f;
            if (Time.time < leaveAfter || lonely < lonelyFor || Blackout || Loot.Value > 0f) return false;
            return StageMap.Instance != null && StageMap.HiddenFromPlayers(transform.position, LonelyAt) && StageMap.Instance.ServerLetGo(this);
        }

        private void ServerPatrol()
        {
            if (ServerRestOrLeave()) return;
            agent.speed = PatrolSpeed * SurgeHaste;
            if (Time.time >= patrolUntil)
            {
                patrolUntil = Time.time + Random.Range(PatrolMin, PatrolMax);
                patrolPause = 0f;
                patrolSet = ServerDrawPatrol();
                nextRepath = 0f;
            }
            if (!patrolSet)
            {
                // no map plan (an old test scene): round its fixed waypoints
                if (Waypoints == null || Waypoints.Length == 0) return;
                MoveTo(Waypoints[waypoint % Waypoints.Length].position);
                if (Arrived(1.2f)) waypoint = (waypoint + 1) % Waypoints.Length;
                return;
            }
            if (patrolPause > 0f)
            {
                if (Time.time < patrolPause) return;
                patrolPause = 0f;
                if (RandomSpot(PatrolRoom, out var spot)) patrolPoint = spot;
                nextRepath = 0f;
            }
            MoveTo(patrolPoint);
            if (Arrived(1.2f)) patrolPause = Time.time + Random.Range(1.5f, 3.5f); // looks about, then strolls on
        }

        // (MoveTo found no floor there)
        private void ServerPatrolBlocked()
        {
            if (patrolSet) patrolUntil = 0f;
            else if (Waypoints != null && Waypoints.Length > 0) waypoint = (waypoint + 1) % Waypoints.Length;
        }

        private bool ServerDrawPatrol()
        {
            var map = StageMap.Instance;
            var plan = map != null ? map.Plan : null;
            if (plan == null || plan.Rooms.Count == 0) return false;
            var stage = StageDirector.Instance;
            var early = stage != null && stage.IsSpawned && stage.NetTime - stage.IntroStart.Value < PatrolGrace;

            // The rooms players are in; somebody in the ship counts as nowhere, except at the start.
            PlayerRooms.Clear();
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var room = plan.RoomAt(p.transform.position);
                if (room != null) PlayerRooms.Add(room.Parent >= 0 ? room.Parent : room.Index);
                else if (early) PlayerRooms.Add(plan.EntranceRoom);
            }
            NearRooms.Clear();
            foreach (var index in PlayerRooms) Neighbours(plan, index);
            NearRooms.ExceptWith(PlayerRooms);

            var here = plan.RoomAt(transform.position);
            PatrolledNear = !early && NearRooms.Count > 0 && Random.value < PatrolNearPlayers;
            var wanted = PatrolledNear;
            for (var pass = 0; pass < 2; pass++)
            {
                Candidates.Clear();
                foreach (var room in plan.Rooms)
                {
                    if (room.IsSide || room.Entrance || room.Depth == int.MaxValue || (here != null && room.Index == here.Index)) continue;
                    if (pass == 0 && PatrolledNear && !NearRooms.Contains(room.Index)) continue;
                    if (pass == 0 && early && (NearRooms.Contains(room.Index) || PlayerRooms.Contains(room.Index))) continue;
                    if (pass == 1 && wanted && PlayerRooms.Contains(room.Index)) continue;
                    Candidates.Add(room);
                }
                // The rooms by the player are across a hole it cannot walk over: the closest it can get to them.
                if (pass == 1 && wanted && DrawClosest(plan)) { PatrolledNear = true; return true; }
                for (var tries = 0; tries < 8 && Candidates.Count > 0; tries++)
                {
                    var pick = Random.Range(0, Candidates.Count);
                    var room = Candidates[pick];
                    Candidates.RemoveAt(pick);
                    if (!Reachable(MapBuilder.Anchor(plan, room), out var point)) continue;
                    patrolPoint = point;
                    PatrolRoom = room.Index;
                    PatrolDraws++;
                    return true;
                }
                PatrolledNear = false; // nothing near them it can walk to: anywhere, then
            }
            return false;
        }

        // One of the three rooms it can walk to that lie closest to a player's.
        private bool DrawClosest(MapPlan plan)
        {
            float Away(PlanRoom room)
            {
                var best = float.MaxValue;
                foreach (var index in PlayerRooms) best = Mathf.Min(best, (plan.Rooms[index].Center - room.Center).sqrMagnitude);
                return best;
            }
            Candidates.Sort((a, b) => Away(a).CompareTo(Away(b)));
            var found = 0;
            foreach (var room in Candidates)
            {
                if (!Reachable(MapBuilder.Anchor(plan, room), out var point)) continue;
                if (Random.Range(0, ++found) == 0) { patrolPoint = point; PatrolRoom = room.Index; }
                if (found == 3) break;
            }
            if (found > 0) PatrolDraws++;
            return found > 0;
        }

        // Rooms up to two doorways away.
        private static void Neighbours(MapPlan plan, int index)
        {
            if (index < 0 || index >= plan.Rooms.Count) return;
            foreach (var id in plan.Rooms[index].DoorIds)
            {
                var other = Other(plan.Doors[id], index);
                if (other < 0) continue;
                NearRooms.Add(other);
                foreach (var next in plan.Rooms[other].DoorIds)
                {
                    var far = Other(plan.Doors[next], other);
                    if (far >= 0) NearRooms.Add(far);
                }
            }
        }

        private static int Other(PlanDoor door, int room) => door.A == room ? door.B : door.A;

        private bool RandomSpot(int index, out Vector3 point)
        {
            point = default;
            var plan = StageMap.Instance != null ? StageMap.Instance.Plan : null;
            if (plan == null || index < 0 || index >= plan.Rooms.Count) return false;
            var r = plan.Rooms[index].Rect;
            var floor = plan.Rooms[index].Center.y;
            for (var i = 0; i < 5; i++)
            {
                var at = new Vector3(Random.Range(r.xMin + 0.8f, r.xMax - 0.8f), floor, Random.Range(r.yMin + 0.8f, r.yMax - 0.8f));
                if (Reachable(at, out point)) return true;
            }
            return false;
        }

        private bool Reachable(Vector3 at, out Vector3 point)
        {
            point = at;
            if (!NavMesh.SamplePosition(at, out var hit, 2.5f, NavMesh.AllAreas)) return false;
            point = hit.position;
            probe ??= new NavMeshPath();
            return agent.CalculatePath(point, probe) && probe.status == NavMeshPathStatus.PathComplete;
        }

        // ---------- blackout ----------

        // Fan: runs for the ship, then back and forth in front of its door.
        private bool ServerSearchShip()
        {
            if (Kind != CreatureKind.FanCrawler || !Blackout) return false;
            agent.speed = ChaseSpeed * FanBlackoutHaste * SurgeHaste;
            var door = StageDirector.Instance.ShipDoor != null ? StageDirector.Instance.ShipDoor.transform.position : MapPlan.ShipDoor;
            if (Time.time >= nextShipSearch || Arrived(1.2f))
            {
                nextShipSearch = Time.time + ShipSearchSeconds;
                var far = Flat(door - transform.position).magnitude > 12f;
                shipSearchPoint = door + (far ? Vector3.right * 2f : new Vector3(Random.Range(1.5f, 9f), 0f, Random.Range(-6f, 6f)));
                if (Reachable(shipSearchPoint, out var point)) shipSearchPoint = point;
                nextRepath = 0f;
            }
            MoveTo(shipSearchPoint);
            return true;
        }

        // Spider: rings within a second of the lights going out, then every AlarmEveryBlackout, without stopping.
        private void ServerTickBlackoutAlarm()
        {
            if (Kind != CreatureKind.ClockSpider) return;
            if (!Blackout || Frozen) { blackoutAlarmAt = -1f; return; }
            if (blackoutAlarmAt < 0f) blackoutAlarmAt = Time.time + Random.Range(0.2f, 0.8f);
            if (Time.time < blackoutAlarmAt || Mode.Value is CreatureMode.Dead or CreatureMode.Latched) return;
            blackoutAlarmAt = Time.time + AlarmEveryBlackout;
            Noise.Emit(transform.position, AlarmRadius, NoiseKind.Alarm);
            BlackoutAlarmFxRpc();
        }

        // Every peer: heard all over the map (brought near enough to be heard, from its real direction).
        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        private void BlackoutAlarmFxRpc()
        {
            var at = transform.position + Vector3.up;
            var cam = Camera.main;
            if (cam != null)
            {
                var from = cam.transform.position;
                var way = at - from;
                if (way.magnitude > FarAlarm) at = from + way.normalized * FarAlarm;
            }
            ProtoAudio.PlayPitched(ProtoSound.ClockAlarm, at, 1f, 1f);
        }

        // Every peer, TV: its screen is the only light left.
        private Light screenGlow;

        public static readonly List<TempMonster> Glowing = new();   // (PowerLamp clears the dark around them)
        public Vector3 GlowPosition => transform.position + Vector3.up * EyeHeight + Flat(transform.forward).normalized * 0.6f;

        private void UpdateBlackoutGlow()
        {
            if (Kind != CreatureKind.TvWalker) return;
            var on = IsSpawned && Blackout && !PoweredDown;
            if (on != Glowing.Contains(this))
            {
                if (on) { Glowing.Add(this); ProtoAudio.Play(ProtoSound.StingerStatic, GlowPosition, 1f); }
                else Glowing.Remove(this);
            }
            if (screenGlow == null)
            {
                if (!on) return;
                screenGlow = new GameObject("ScreenGlow").AddComponent<Light>();
                screenGlow.transform.SetParent(transform, false);
                screenGlow.type = LightType.Spot;
                screenGlow.spotAngle = 95f;
                screenGlow.innerSpotAngle = 40f;
                screenGlow.range = BlackoutSight;
                screenGlow.color = new Color(0.72f, 0.86f, 1f);
                screenGlow.shadows = LightShadows.None;
            }
            screenGlow.enabled = on;
            if (!on) return;
            screenGlow.transform.SetPositionAndRotation(GlowPosition, Quaternion.LookRotation(Flat(transform.forward).sqrMagnitude > 0.01f ? Flat(transform.forward) : Vector3.forward));
            screenGlow.intensity = 60f * (0.65f + 0.35f * Mathf.PerlinNoise(Time.time * 11f, transform.position.x));
        }
    }
}
