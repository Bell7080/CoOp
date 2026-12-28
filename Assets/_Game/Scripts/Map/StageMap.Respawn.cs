using System.Collections.Generic;
using CoOpHorror.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Map
{
    // A creature the players killed comes back after a while (2026-12-28, 우성; after R.E.P.O.): the same kind, sooner
    // the smaller it is (CreatureGrades.RespawnSeconds). It takes the dead one's place, so a stage never holds more
    // than it would have, and until then its place counts as taken. Host only.
    public sealed partial class StageMap
    {
        private sealed class Fallen
        {
            public NetSpawn Start;
            public TempMonster Body;
            public float DiedAt, BackAt;
        }

        private const float BodyStays = 10f;           // seconds: longer than every death takes to play out
        private readonly List<Fallen> fallen = new();
        private float nextRespawnTick;

        // Development checks: shorter waits.
        public static float RespawnScale { get; set; } = 1f;

        // How many of a kind there are on the map: the living ones and those on their way back.
        private int ServerPresent(string id) =>
            creatures.FindAll(c => c.Id == id && c.Monster != null && c.Monster.IsSpawned).Count + fallen.FindAll(f => f.Start.Id == id).Count;

        private void ServerTickRespawns()
        {
            var stage = StageDirector.Instance;
            if (stage.Phase.Value != StagePhase.Exploring || Time.time < nextRespawnTick) return;
            nextRespawnTick = Time.time + 0.5f;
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
                if (!ServerBringBack(f.Start)) { f.BackAt = Time.time + 2f; continue; }
                fallen.RemoveAt(i);
            }
        }

        private bool ServerBringBack(NetSpawn start)
        {
            // one that hid as an appliance hides in its old spot again
            if (start.Kind == SpawnKind.DisguisedCreature && HiddenFromPlayers(start.Position, StageDirector.ExtraCreatureAway) && SpotFree(start.Position))
            {
                SpawnCreature(start, true);
                Debug.Log($"[ElecMole] Respawn: {start.Id} hides in room {start.Room} again");
                return true;
            }
            if (!ServerHiddenRoom(StageDirector.ExtraCreatureAway, new System.Random(Random.Range(0, int.MaxValue)), out var room, out var at)) return false;
            SpawnCreature(new NetSpawn { Kind = SpawnKind.Creature, Prefab = start.Prefab, Position = at, Room = room, Route = new List<int> { room }, Id = start.Id }, true);
            Debug.Log($"[ElecMole] Respawn: {start.Id} is back in room {room}");
            return true;
        }

        // Something still stands under the spot, and nothing was put on it.
        private static bool SpotFree(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * 0.1f, Vector3.down, 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !Physics.CheckSphere(at + Vector3.up * 0.25f, 0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}
