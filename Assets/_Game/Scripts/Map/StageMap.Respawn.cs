using System.Collections.Generic;
using CoOpHorror.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Map
{
    // Creatures that come onto the map while the crew is at work. Host only, but for the sound of it.
    //   Later ones: the part of a stage's set that is not there from the start, each at its voltage (CreatureGrades).
    //   Killed ones come back after a while (2026-12-28, 우성; after R.E.P.O.): the same kind, sooner the smaller it is
    //   (CreatureGrades.RespawnSeconds). It takes the dead one's place, so a stage never holds more than it would have,
    //   and until then its place counts as taken.
    //   Ones that found nobody for minutes go away and come in somewhere else, as weak as they were (after R.E.P.O.).
    // All of them come in out of everybody's sight, and the walls there are heard for ArriveSeconds before (after the
    // vents of Lethal Company).
    public sealed partial class StageMap
    {
        private sealed class Fallen
        {
            public NetSpawn Start;
            public TempMonster Body;
            public float DiedAt, BackAt;
            public bool Left;              // it went away by itself
            public bool CameBack;
            public float Power;            // ...with this much left
        }

        // One on its way in: it is heard at `At` already.
        private sealed class Coming
        {
            public NetSpawn Start;
            public Vector3 At;
            public int Room;
            public float When, Power;
            public bool Again;
        }

        public const float ArriveSeconds = 6f;
        private readonly List<NetSpawn> later = new();
        private readonly List<Coming> coming = new();

        private const float BodyStays = 10f;           // seconds: longer than every death takes to play out
        private readonly List<Fallen> fallen = new();
        private float nextRespawnTick;

        // Development checks: shorter waits.
        public static float RespawnScale { get; set; } = 1f;

        // How many of a kind there are on the map: the living ones and those on their way back.
        private int ServerPresent(string id) =>
            creatures.FindAll(c => c.Id == id && c.Monster != null && c.Monster.IsSpawned).Count + fallen.FindAll(f => f.Start.Id == id).Count
            + coming.FindAll(c => c.Start.Id == id).Count + later.FindAll(s => s.Id == id).Count;

        private void ServerTickRespawns()
        {
            var stage = StageDirector.Instance;
            if (stage.Phase.Value != StagePhase.Exploring || Time.time < nextRespawnTick) return;
            nextRespawnTick = Time.time + 0.5f;
            foreach (var monster in leaving)
                if (monster != null && monster.IsSpawned && monster.Mode.Value == CreatureMode.Active) ServerGoAway(monster);
            leaving.Clear();
            ServerTickComing();
            for (var i = later.Count - 1; i >= 0; i--)
                if (stage.Voltage.Value >= later[i].Voltage && ServerCall(later[i], false, 0f)) later.RemoveAt(i);
            for (var i = creatures.Count - 1; i >= 0; i--)
            {
                var (id, monster, start) = creatures[i];
                if (monster == null || !monster.IsSpawned || monster.Mode.Value != CreatureMode.Dead) continue;
                creatures.RemoveAt(i);
                var wait = CreatureGrades.RespawnSeconds(id, Difficulty.Value, stage.Tier, Random.value) * RespawnScale;
                fallen.Add(new Fallen { Start = start, Body = monster, DiedAt = Time.time, BackAt = Time.time + wait });
                Debug.Log($"[ElecMole] Respawn: {id} is down, back in {wait:F0} s");
            }
            for (var i = fallen.Count - 1; i >= 0; i--)
            {
                var f = fallen[i];
                if (Time.time < f.DiedAt + BodyStays) continue;
                if (f.Body != null)
                {
                    // the body has faded out by now; what it dropped is an object of its own and stays
                    spawned.Remove(f.Body.NetworkObject);
                    if (f.Body.IsSpawned) f.Body.NetworkObject.Despawn(true);
                    f.Body = null;
                }
                if (Time.time < f.BackAt) continue;
                if (!ServerBringBack(f)) { f.BackAt = Time.time + 2f; continue; }
                fallen.RemoveAt(i);
            }
        }

        private bool ServerBringBack(Fallen f)
        {
            var start = f.Start;
            // one that hid as an appliance hides in its old spot again
            if (!f.Left && start.Kind == SpawnKind.DisguisedCreature && HiddenFromPlayers(start.Position, StageDirector.ExtraCreatureAway) && SpotFree(start.Position))
            {
                SpawnCreature(start, true);
                Debug.Log($"[ElecMole] Respawn: {start.Id} hides in room {start.Room} again");
                return true;
            }
            return ServerCall(start, !f.Left || f.CameBack, f.Power);
        }

        // Finds it a room and lets it be heard there. False: no such place right now.
        private bool ServerCall(NetSpawn start, bool again, float power)
        {
            if (!ServerHiddenRoom(StageDirector.ExtraCreatureAway, new System.Random(Random.Range(0, int.MaxValue)), out var room, out var at)) return false;
            coming.Add(new Coming { Start = start, At = at, Room = room, When = Time.time + ArriveSeconds, Again = again, Power = power });
            ArrivingRpc(at);
            return true;
        }

        private void ServerTickComing()
        {
            for (var i = coming.Count - 1; i >= 0; i--)
            {
                var c = coming[i];
                if (Time.time < c.When) continue;
                // somebody went to look: it tries another room
                if (!HiddenFromPlayers(c.At, 8f))
                {
                    if (ServerCall(c.Start, c.Again, c.Power)) coming.RemoveAt(i);
                    else c.When = Time.time + 2f;
                    continue;
                }
                coming.RemoveAt(i);
                SpawnCreature(new NetSpawn { Kind = SpawnKind.Creature, Prefab = c.Start.Prefab, Position = c.At, Room = c.Room, Route = new List<int> { c.Room }, Id = c.Start.Id }, c.Again, c.Power);
                Debug.Log($"[ElecMole] Creatures: {c.Start.Id} comes in, room {c.Room}");
            }
        }

        // A living creature that found nobody goes away (TempMonster.Patrol asks, out of everybody's sight): with the
        // next tick, not in the middle of its own.
        private readonly HashSet<TempMonster> leaving = new();
        public bool ServerLetGo(TempMonster monster)
        {
            if (!IsServer || !creatures.Exists(c => c.Monster == monster)) return false;
            leaving.Add(monster);
            return true;
        }

        private bool ServerGoAway(TempMonster monster)
        {
            var i = creatures.FindIndex(c => c.Monster == monster);
            if (!IsServer || i < 0) return false;
            var (id, _, start) = creatures[i];
            creatures.RemoveAt(i);
            var away = CreatureGrades.AwaySeconds(StageDirector.CurrentTier, Random.value) * RespawnScale;
            fallen.Add(new Fallen { Start = start, DiedAt = Time.time - BodyStays, BackAt = Time.time + away, Left = true, CameBack = monster.CameBack, Power = monster.Power.Value });
            if (monster.Battery != null && monster.Battery.IsSpawned)
            {
                spawned.Remove(monster.Battery.NetworkObject);
                monster.Battery.NetworkObject.Despawn(true);
            }
            spawned.Remove(monster.NetworkObject);
            monster.NetworkObject.Despawn(true);
            Debug.Log($"[ElecMole] Creatures: {id} went away for {away:F0} s");
            return true;
        }

        // Every peer: something works its way through the wall, louder and quicker until it is there.
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ArrivingRpc(Vector3 at) => StartCoroutine(Arriving(at + Vector3.up * 1.6f));

        private static System.Collections.IEnumerator Arriving(Vector3 at)
        {
            var from = Time.time;
            while (Time.time < from + ArriveSeconds)
            {
                var t = (Time.time - from) / ArriveSeconds;
                ProtoAudio.PlayPitched(ProtoSound.StingerScrape, at + Random.insideUnitSphere * 0.4f, 0.15f + 0.5f * t, 0.6f + 0.1f * t);
                ProtoAudio.PlayPitched(ProtoSound.Clunk, at, 0.2f + 0.7f * t, 0.6f + 0.2f * t);
                yield return new WaitForSeconds(Mathf.Lerp(1.5f, 0.45f, t));
            }
            ProtoAudio.PlayPitched(ProtoSound.DoorThud, at, 1f, 0.7f);
        }

        // Something still stands under the spot, and nothing was put on it.
        private static bool SpotFree(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * 0.1f, Vector3.down, 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !Physics.CheckSphere(at + Vector3.up * 0.25f, 0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}
