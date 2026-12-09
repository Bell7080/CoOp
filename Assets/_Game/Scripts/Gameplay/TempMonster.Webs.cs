using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Clock spider: it spins webs wherever it goes (host decides, every peer draws them, SpiderWebs).
    //
    // Every few seconds it stops for a moment and leaves a web on whatever it is on: the floor, a wall halfway up
    // a climb, the ceiling, and now and then across the corner where a wall meets the ceiling. A player walking
    // through a floor web is slowed for a moment and tears it, and the spider that spun it feels the tug and comes
    // to see. Webs are presentation plus that slow; a peer joining late does not see the old ones.
    public sealed partial class TempMonster
    {
        public const float WebEveryMin = 5f, WebEveryMax = 9f;
        public const float WebWeaveSeconds = 0.7f;     // stands still spinning it (not while chasing)
        public const float WebSlowSeconds = 1.6f;
        public const float WebSlow = 0.55f;
        public const float WebTugRange = 30f;          // its spider feels a web torn this far away

        private float nextWebAt, webPauseUntil, nextWebCheck;
        private int webSerial;

        // Host: back to a fresh start: no webs, the first one a little while in.
        private void ServerResetWebs()
        {
            nextWebAt = Time.time + Random.Range(2f, 4f);
            webPauseUntil = 0f;
            if (Kind == CreatureKind.ClockSpider && IsSpawned) ClearWebsRpc();
        }

        // Host, every frame after the brain: time for a web? And anyone stuck in one?
        private void ServerTickWebs()
        {
            if (Kind != CreatureKind.ClockSpider || !IsSpawned) return;
            ServerCheckWebTouches();
            if (Mode.Value != CreatureMode.Active || Time.time < nextWebAt || ringUntil > 0f) return;
            if (surface != Surface.Floor && surface != Surface.Ceiling) return; // (walls: halfway up a climb)
            if (Lunging) return;
            nextWebAt = Time.time + Random.Range(WebEveryMin, WebEveryMax) * (target != null ? 1.6f : 1f);
            if (!ServerSpinWeb(Random.Range(0.85f, 1.35f))) return;
            if (target == null) webPauseUntil = Time.time + WebWeaveSeconds;
        }

        // Host: a web on the surface right under it (its own "down"). False: nothing flat enough there.
        private bool ServerSpinWeb(float size)
        {
            var up = OffFloor ? transform.up : Vector3.up;
            if (!SolidRay(transform.position + up * 0.4f, -up, 1.2f, out var hit)) return false;
            if (Vector3.Dot(hit.normal, up) < 0.8f) return false;
            // keep it off the walls: not wider than the room it has beside it
            var room = size * 0.5f;
            var side = Vector3.Cross(hit.normal, transform.forward).normalized;
            foreach (var d in new[] { transform.forward, -transform.forward, side, -side })
                if (SolidRay(hit.point + hit.normal * 0.05f, Vector3.ProjectOnPlane(d, hit.normal).normalized, room, out var wall))
                    room = Mathf.Max(0.3f, wall.distance);
            size = Mathf.Min(size, room * 2f);
            SpinWebRpc(++webSerial, hit.point, hit.normal, transform.forward, size, Random.Range(0f, 100f));
            return true;
        }

        // Host: across the inside corner where a wall (normal n) meets the ceiling at "edge".
        private void ServerSpinCornerWeb(Vector3 edge, Vector3 n)
        {
            var diagonal = (n + Vector3.down).normalized;
            var along = Vector3.Cross(Vector3.up, n);
            SpinWebRpc(++webSerial, edge + diagonal * 0.28f, diagonal, along, Random.Range(1.2f, 1.6f), Random.Range(0f, 100f));
        }

        // Host, a few times a second: a player standing in one of its floor webs is slowed and tears it.
        private void ServerCheckWebTouches()
        {
            if (Time.time < nextWebCheck || SpiderWebs.Count == 0) return;
            nextWebCheck = Time.time + 0.2f;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var feet = p.transform.position + Vector3.down; // the root sits 1 m above the feet
                if (!SpiderWebs.FindFloorWeb(NetworkObjectId, feet, out var id, out var at)) continue;
                if (p.TryGetComponent<FirstPersonController>(out var motor)) motor.SlowRpc(WebSlowSeconds, WebSlow);
                TearWebRpc(id, at);
                // the spider feels the tug and comes to look (unless it is busy with someone)
                if (Mode.Value == CreatureMode.Active && target == null && (at - transform.position).sqrMagnitude < WebTugRange * WebTugRange)
                {
                    investigating = true;
                    noisePosition = at;
                    lingerUntil = 0f;
                }
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SpinWebRpc(int serial, Vector3 position, Vector3 normal, Vector3 along, float size, float seed)
        {
            SpiderWebs.Spawn(WebId(serial), NetworkObjectId, position, normal, along, size, seed);
            ProtoAudio.PlayPitched(ProtoSound.StingerBreath, position, 0.22f, 1.65f); // a dry hiss of silk
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void TearWebRpc(int id, Vector3 at)
        {
            SpiderWebs.Tear(id);
            ProtoAudio.PlayPitched(ProtoSound.StingerScrape, at + Vector3.up * 0.2f, 0.25f, 1.7f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ClearWebsRpc() => SpiderWebs.Clear(NetworkObjectId);

        // Ids unique across spiders: (spider object id, serial).
        private int WebId(int serial) => unchecked((int)NetworkObjectId * 100003 + serial);
    }
}
