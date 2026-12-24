using System.Collections.Generic;
using CoOpHorror.Map;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Gameplay
{
    // Searching hiding places (host). A creature that loses somebody does not just stand where they vanished: it
    // goes to one or two things within SearchRange of that spot that a mole could be in (a shut wardrobe, or the
    // space under a table, bed or desk), stops in front, listens, and opens it. Whoever is inside is dragged out.
    // Holding your breath (Shift while hidden, FirstPersonController.HoldingBreath) makes it turn away just before it
    // opens three times out of four. If it watched you go in, it comes straight over and does not listen.
    public sealed partial class TempMonster
    {
        public const float SearchRange = 6f;
        public const float SearchListen = 0.9f;        // seconds it stands in front before opening
        public const float SearchLook = 1.3f;          // seconds it looks into an empty one
        public const float TurnAwayChance = 0.75f;
        public const float SawHideWithin = 0.7f;       // hidden this soon after it last saw them: it saw them go in
        public const float DragOutSpeed = 7f;

        private struct HideSpot
        {
            public Vector3 Centre, Stand;
            public SwingDoor Wardrobe;                 // null: under a piece of furniture
            public bool Seen;                          // it watched somebody go in here
        }

        private readonly List<HideSpot> searchSpots = new();
        private enum SearchStep : byte { Walk, Listen, Look, Reach }
        private SearchStep searchStep;
        private float searchUntil;
        private bool sawHide, targetWasIn;
        private static readonly RaycastHit[] UpHits = new RaycastHit[128];

        public bool Searching => searchSpots.Count > 0;
        // (development checks) how the last places went
        public int SearchOpened { get; private set; }
        public int SearchTurnedAway { get; private set; }
        public int SearchDraggedOut { get; private set; }

        private bool Searches => Kind is CreatureKind.TvWalker or CreatureKind.FanCrawler or CreatureKind.ClockSpider or CreatureKind.Generic;

        // Any peer: this player is inside something a creature would have to open or look under.
        public static bool InHidingPlace(FirstPersonController p) =>
            p != null && p.IsSpawned && (p.IsTucked() || SwingDoor.InClosedWardrobe(p.transform.position));

        // Host, every scan while it is after somebody: did it see them go in?
        private void ServerWatchHiding()
        {
            if (target == null) { targetWasIn = sawHide = false; return; }
            var inside = target.TryGetComponent<FirstPersonController>(out var p) && InHidingPlace(p);
            if (inside && !targetWasIn) sawHide = Time.time - lastSeenTime < SawHideWithin;
            else if (!inside) sawHide = false;
            targetWasIn = inside;
        }

        // Host: it has lost `lost`: which places it goes through. False: nothing to hide in round there.
        private bool ServerBeginSearch(PlayerHealth lost)
        {
            searchSpots.Clear();
            if (!Searches || OffFloor) return false;
            if (sawHide && lost != null && SpotOf(lost, out var known))
            {
                known.Seen = true;
                searchSpots.Add(known);
            }
            else
            {
                var found = FindSpots(lastSeenPosition);
                for (var n = Random.Range(1, 3); n > 0 && found.Count > 0; n--)
                {
                    // the nearer ones first, but not always the nearest
                    var pick = Random.Range(0, Mathf.Min(3, found.Count));
                    searchSpots.Add(found[pick]);
                    found.RemoveAt(pick);
                }
            }
            sawHide = targetWasIn = false;
            searchStep = SearchStep.Walk;
            searchUntil = Time.time + 9f;
            nextRepath = 0f;
            return searchSpots.Count > 0;
        }

        private const float ReachRoom = 2.3f;
        private void ServerEndSearch() => searchSpots.Clear();

        // Host, instead of walking to a noise or patrolling. False: done.
        private bool ServerTickSearch()
        {
            if (searchSpots.Count == 0) return false;
            var spot = searchSpots[0];
            switch (searchStep)
            {
                case SearchStep.Walk:
                    agent.speed = (spot.Seen ? ChaseSpeed : InvestigateSpeed) * SurgeHaste;
                    MoveTo(spot.Stand, IsTv && spot.Seen && spot.Wardrobe == null);
                    if (Time.time > searchUntil) { NextSpot(); return true; }
                    // (the TV, to kick: until its foot gets to them, not just until it is near)
                    var kickAt = IsTv && spot.Seen && spot.Wardrobe == null ? Occupant(spot) : null;
                    if (kickAt != null ? !InKickReach(kickAt.GetComponent<PlayerHealth>(), transform.position) && Flat(spot.Stand - transform.position).magnitude > 0.2f
                            : Flat(spot.Stand - transform.position).magnitude > 0.7f) return true;
                    searchStep = SearchStep.Listen;
                    searchUntil = Time.time + (spot.Seen ? 0.2f : SearchListen);
                    return true;
                case SearchStep.Listen:
                    HaltAgent();
                    FaceTowards(spot.Centre, 360f);
                    if (Time.time < searchUntil) return true;
                    var inside = Occupant(spot);
                    if (inside != null && !spot.Seen && inside.HoldingBreath.Value && Random.value < TurnAwayChance)
                    {
                        SearchTurnedAway++;
                        TurnAwayFxRpc();
                        NextSpot();
                        return true;
                    }
                    SearchOpened++;
                    // the TV saw them crawl in there: no reaching under, it bends down and kicks
                    if (IsTv && spot.Seen && spot.Wardrobe == null && inside != null) { ServerStartPeek(inside.GetComponent<PlayerHealth>(), true); return true; }
                    if (spot.Wardrobe != null) spot.Wardrobe.ServerBlow(spot.Wardrobe.transform.position - spot.Wardrobe.transform.forward);
                    SearchFxRpc(spot.Centre);
                    if (inside != null)
                    {
                        if (spot.Wardrobe == null) { ServerDragOut(inside, spot); return true; }
                        searchStep = SearchStep.Reach;      // (once the doors are out of the way)
                        searchUntil = Time.time + 0.45f;
                        return true;
                    }
                    searchStep = SearchStep.Look;
                    searchUntil = Time.time + SearchLook;
                    return true;
                case SearchStep.Reach:
                    // a step back, out of the way of the doors and of whoever comes flying out
                    HaltAgent();
                    var back = Flat(transform.position - spot.Centre);
                    if (back.magnitude < ReachRoom) agent.Move(back.normalized * (3.5f * Time.deltaTime));
                    FaceTowards(spot.Centre, 360f);
                    if (Time.time < searchUntil) return true;
                    var still = Occupant(spot);
                    if (still != null) { ServerDragOut(still, spot); return true; }
                    NextSpot();
                    return true;
                default:
                    HaltAgent();
                    if (Time.time >= searchUntil) NextSpot();
                    return true;
            }
        }

        private void NextSpot()
        {
            if (searchSpots.Count > 0) searchSpots.RemoveAt(0);
            searchStep = SearchStep.Walk;
            searchUntil = Time.time + 9f;
            nextRepath = 0f;
        }

        // Out they come, past it, and it is after them at once.
        private void ServerDragOut(FirstPersonController who, HideSpot spot)
        {
            SearchDraggedOut++;
            searchSpots.Clear();
            var p = who.GetComponent<PlayerHealth>();
            var way = Flat(transform.position - who.transform.position);
            way = way.sqrMagnitude > 0.01f ? way.normalized : Flat(spot.Stand - spot.Centre).normalized;
            p.ServerPush(way * DragOutSpeed + Vector3.up * 1.5f);
            target = p;
            lastSeenTime = Time.time;
            lastSeenPosition = p.transform.position;
            investigating = false;
            Recognizing.Value = false;
            Chasing.Value = true;
            nextAttack = Time.time + 0.7f;             // (a moment to get away)
            nextLunge = Mathf.Max(nextLunge, Time.time + 1.2f);
            DragOutFxRpc(p.OwnerClientId);
        }

        // Host: somebody in the place it is standing at is not "seen" through the gap before it has looked, and
        // somebody holding their breath is not noticed in passing (unless it watched them go in).
        private bool ServerOverlooks(PlayerHealth p, FirstPersonController who)
        {
            if (!Searches || who == null) return false;
            if (p == target && sawHide) return false;
            if (who.HoldingBreath.Value && InHidingPlace(who)) return true;
            return searchSpots.Count > 0 && Occupant(searchSpots[0]) == who;
        }

        private static FirstPersonController Occupant(HideSpot spot)
        {
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value || !p.TryGetComponent<FirstPersonController>(out var who)) continue;
                if (spot.Wardrobe != null)
                {
                    if (spot.Wardrobe.Contains(p.transform.position)) return who;
                }
                else if (Flat(p.transform.position - spot.Centre).sqrMagnitude < 1.1f * 1.1f && who.IsTucked()) return who;
            }
            return null;
        }

        // The place this hidden player is in.
        private bool SpotOf(PlayerHealth p, out HideSpot spot)
        {
            spot = default;
            foreach (var door in SwingDoor.All)
                if (door != null && door.IsSpawned && door.IsWardrobe && door.Contains(p.transform.position)) return WardrobeSpot(door, out spot);
            var floor = p.transform.position + Vector3.down;
            // (the TV kicks from the floor beside it: under the middle of a wide bed the nearest place to stand is on top)
            if (IsTv && FindKickStand(p, out spot.Stand)) return Set(ref spot.Centre, floor);
            return Stand(floor, out spot.Stand) && Set(ref spot.Centre, floor);
        }

        private static bool Set(ref Vector3 to, Vector3 value) { to = value; return true; }

        private bool WardrobeSpot(SwingDoor door, out HideSpot spot)
        {
            spot = new HideSpot { Centre = door.transform.position, Wardrobe = door };
            return Stand(door.transform.position + door.transform.forward * 1.5f, out spot.Stand);
        }

        private bool Stand(Vector3 near, out Vector3 stand) => Reachable(near, out stand) && Flat(stand - near).magnitude < 2.4f;

        // Every place to hide within SearchRange of a point, the nearest first.
        private List<HideSpot> FindSpots(Vector3 around)
        {
            var found = new List<HideSpot>();
            foreach (var door in SwingDoor.All)
            {
                if (door == null || !door.IsSpawned || !door.IsWardrobe || door.IsOpen) continue;
                if (Flat(door.transform.position - around).magnitude <= SearchRange && WardrobeSpot(door, out var s)) found.Add(s);
            }
            // under things: look up from the floor on a grid; an underside at crawling height is somewhere to be
            var floorY = NavMesh.SamplePosition(around, out var ground, 3f, NavMesh.AllAreas) ? ground.position.y : around.y - 1f;
            var under = new Dictionary<FurniturePiece, (Vector3 sum, int n)>();
            for (var x = -SearchRange; x <= SearchRange; x += 0.45f)
                for (var z = -SearchRange; z <= SearchRange; z += 0.45f)
                {
                    if (x * x + z * z > SearchRange * SearchRange) continue;
                    var at = new Vector3(around.x + x, floorY + 0.08f, around.z + z);
                    var count = Physics.RaycastNonAlloc(at, Vector3.up, UpHits, 1.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    var best = -1;
                    for (var i = 0; i < count; i++) if (best < 0 || UpHits[i].distance < UpHits[best].distance) best = i;
                    if (best < 0 || UpHits[best].distance < 0.4f) continue;
                    var piece = UpHits[best].collider.GetComponentInParent<FurniturePiece>();
                    if (piece == null) continue;
                    under[piece] = under.TryGetValue(piece, out var had) ? (had.sum + at, had.n + 1) : (at, 1);
                }
            foreach (var pair in under)
            {
                if (pair.Value.n < 3) continue; // (a sliver under a leg is no place to hide)
                var centre = pair.Value.sum / pair.Value.n;
                if (!Stand(centre, out var stand)) continue;
                // really open to it, not the inside of a closed cabinet
                if (SkinnedHitboxes.Linecast(stand + Vector3.up * 0.3f, centre + Vector3.up * 0.15f, transform, null, out var wall)
                    && Flat(wall.point - centre).magnitude > 0.9f) continue;
                found.Add(new HideSpot { Centre = centre, Stand = stand });
            }
            found.Sort((a, b) => Flat(a.Centre - around).sqrMagnitude.CompareTo(Flat(b.Centre - around).sqrMagnitude));
            return found;
        }

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        private void SearchFxRpc(Vector3 at)
        {
            ProtoAudio.PlayPitched(ProtoSound.DoorThud, at + Vector3.up * 0.6f, 0.8f, 1.1f);
            var rig = GetComponentInChildren<RigAnimator>();
            if (rig != null) rig.PlayOnce(rig.AttackState, 0.5f);
        }

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        private void TurnAwayFxRpc() => ProtoAudio.PlayPitched(NoticeSound, transform.position + Vector3.up, 0.3f, 0.7f);

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        private void DragOutFxRpc(ulong victimClient)
        {
            ProtoAudio.Play(NoticeSound, transform.position + Vector3.up, 0.8f);
            if (NetworkManager != null && victimClient == NetworkManager.LocalClientId) CrashIntro.Scare(0.4f, 0.6f);
        }
    }
}
