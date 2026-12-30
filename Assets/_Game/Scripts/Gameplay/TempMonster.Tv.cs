using CoOpHorror.Map;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Gameplay
{
    // What the TV walker is doing, for every peer: its clip (HeldClip), its screen (TempMonster.TvScreen) and
    // whether its hulls may shove the local player.
    public enum TvAct : byte { None, Windup, Charge, Attack, Back, Leap, Land, Peek, Kick }

    // The TV walker's attacks (host), besides the straight charge (TempMonster.Creatures):
    //  - close up it rears back first and then butts (TvButtSeconds; the blow lands at TvButtFrom);
    //  - somebody standing on furniture, where the floor does not lead: it backs off facing them, winds up and
    //    leaps at them. It cannot steer in the air: step aside and it lands past you, or hits the wall;
    //  - somebody under furniture that it still knows about: it bends down to look (TvPeekSeconds) and kicks.
    // A blow only counts where its real body (the bone hulls) touches the player, in front of it, with nothing solid
    // in between. Under furniture its foot is allowed a little more (TvKickReach).
    public sealed partial class TempMonster
    {
        // (its butt and its kick: CreatureSenses.Tune) at full speed, and thrown off the furniture it runs into
        public const int TvRamDamage = 90, TvShakeDamage = 45;
        public const float TvButtSeconds = 0.8f, TvButtFrom = 0.36f, TvButtTo = 0.56f, TvButtAim = 0.25f;
        public const float TvButtRange = 1.4f, TvButtStep = 1.6f;      // starts this close; metres a second into the blow
        public const float TvTouch = 0.16f;                            // slack for a player who is a few frames further on
        public const float TvChargeTouch = 0.05f;                      // (the charge sweeps on past: brushing by is not a hit)
        public const float TvPeekSeconds = 0.9f, TvKickSeconds = 0.7f, TvKickAt = 0.36f;
        public const float TvKickReach = 2.1f, TvKickHalfAngle = 55f, TvKickPush = 6f;
        public const float TvPerchHeight = 0.4f, TvPerchTop = 2.8f;    // feet this far above its floor: up on something
        public const float TvPerchAfter = 0.6f;                        // for this long (a jump is shorter)
        public const float TvLeapNear = 2.6f, TvLeapFar = 6.5f;        // it leaps from between these distances
        public const float TvBackSpeed = 2.2f, TvBackSeconds = 2.6f, TvLeapCooldown = 3f;
        public const float TvLeapSpeed = 8f, TvLandSeconds = 0.5f;
        private const float TvLeapReach = 0.95f;                      // this close in the air, its body is on them
        public const float TvBodyHeight = 2.05f, TvBodyMiddle = 1.15f;

        public readonly NetworkVariable<TvAct> TvDoing = new(TvAct.None);
        private TvAct tvAct;
        private PlayerHealth tvTarget;
        private float tvSince, tvPerchedSince = -1f, tvNextLook;
        private bool tvStruck, tvLandHard, tvLandDazed, tvKickSearch;
        private Vector3 tvBackPoint, tvWay;
        // the leap: from, through the player, down on the floor
        private Vector3 leapFrom, leapOver, leapTo;
        private float leapRise, leapFall;
        private bool tvLeaping;
        private bool tvWalkRound;                                      // its last charge ended in something in between

        // (development checks)
        public int TvLeaps { get; private set; }
        public int TvKicks { get; private set; }
        public int TvButts { get; private set; }
        public int TvHits { get; private set; }

        private bool IsTv => Kind == CreatureKind.TvWalker;
        private float TvFor => Time.time - tvSince;

        private void ServerTvAct(TvAct act)
        {
            tvAct = act;
            tvSince = Time.time;
            tvStruck = false;
            if (act is TvAct.None or TvAct.Back) agent.updateRotation = act == TvAct.None;
        }

        // Host, whatever it was at: over (stunned, dead, teleported, a new stage).
        private void ServerEndTv()
        {
            if (!IsTv) return;
            if (tvLeaping)
            {
                // caught in the air: straight down
                tvLeaping = false;
                var floor = LeapFloorUnder();
                transform.position = floor;
                if (IsSpawned && !agent.enabled) { agent.enabled = true; agent.Warp(floor); }
            }
            tvTarget = null;
            tvPerchedSince = -1f;
            agent.updateRotation = true;
            tvAct = TvAct.None;
        }

        // Host, every frame: what the others see.
        private void ServerShowTvAct()
        {
            var act = Mode.Value != CreatureMode.Active ? TvAct.None
                : tvAct != TvAct.None ? tvAct
                : windupUntil > 0f ? TvAct.Windup
                : Lunging ? TvAct.Charge : TvAct.None;
            if (TvDoing.Value != act) TvDoing.Value = act;
        }

        // ---------- choosing ----------

        // Host, while it is after somebody (before it charges or walks on). True: this frame is taken.
        private bool ServerTvDecide()
        {
            if (!IsTv || target == null || Lunging || windupUntil > 0f) return false;
            target.TryGetComponent<FirstPersonController>(out var who);
            var gap = Flat(target.transform.position - transform.position).magnitude;
            var seen = Time.time - lastSeenTime < 0.3f;

            // under something, and it knows
            if (who != null && who.IsTucked())
            {
                tvPerchedSince = -1f;
                return ServerTvGoUnder(target);
            }

            // up on something
            var feet = target.transform.position + Vector3.down;
            var up = feet.y - transform.position.y;
            var perched = up > TvPerchHeight && up < TvPerchTop && gap < 12f && !TvCanWalkTo(feet);
            if (!perched) tvPerchedSince = -1f;
            else if (tvPerchedSince < 0f) tvPerchedSince = Time.time;
            if (perched && Time.time - tvPerchedSince > TvPerchAfter)
            {
                if (!seen) return false;
                if (gap > TvLeapFar)
                {
                    agent.speed = ChaseSpeed * SurgeHaste;
                    MoveTo(new Vector3(feet.x, transform.position.y, feet.z));
                    return true;
                }
                tvTarget = target;
                nextRepath = 0f;
                tvBackPoint = transform.position;
                if (gap < TvLeapNear || !TvFlight(transform.position, feet, out _, out _)) FindBackPoint(feet);
                HaltAgent(); // (it does not glide on forwards while its feet already go back)
                ServerTvAct(TvAct.Back);
                return true;
            }
            if (perched)
            {
                // (only just up there: come closer, but no straight charge into the furniture)
                nextLunge = Mathf.Max(nextLunge, Time.time + 0.05f);
                return false;
            }

            // toe to toe: it does not walk on into them
            if (seen && gap < 1.2f && Time.time < nextAttack)
            {
                HaltAgent();
                FaceTowards(target.transform.position, 240f);
                return true;
            }

            // right in front of it
            if (seen && gap < TvButtRange && Time.time >= nextAttack && TvClear(target)
                && Vector3.Angle(Flat(transform.forward), Flat(target.transform.position - transform.position)) < 50f)
            {
                HaltAgent();
                tvTarget = target;
                TvButts++;
                ServerTvAct(TvAct.Attack);
                TvStrikeFxRpc(false);
                return true;
            }

            // Ran into what stands between them (it sees over a table): not into it again and again, round it on foot
            // until the floor leads straight to them.
            if (tvWalkRound)
            {
                if (TvStraightTo(feet)) tvWalkRound = false;
                else nextLunge = Mathf.Max(nextLunge, Time.time + 0.05f);
            }

            // up some stairs (or down them): round to their foot first, no charge into their side
            if (Mathf.Abs(up) > 0.3f && !TvStraightTo(feet)) nextLunge = Mathf.Max(nextLunge, Time.time + 0.05f);
            return false;
        }

        // Does the floor lead to that spot in a straight line?
        private bool TvStraightTo(Vector3 feet) =>
            NavMesh.SamplePosition(feet, out var there, 0.6f, NavMesh.AllAreas) && !NavMesh.Raycast(transform.position, there.position, out _, NavMesh.AllAreas);

        // Is there floor under (or right beside) that spot that it can walk to?
        private bool TvCanWalkTo(Vector3 feet) =>
            Reachable(feet, out var floor) && feet.y - floor.y < TvPerchHeight && Flat(feet - floor).magnitude < 0.8f
            && !(feet.y - transform.position.y > TvPerchHeight && TvOnFurniture(feet));

        // The NavMesh also runs over the tops of beds, desks and counters: those are for leaping at, stairs are not.
        private bool TvOnFurniture(Vector3 feet)
        {
            var who = tvTarget != null ? tvTarget : target;
            return SkinnedHitboxes.Cast(feet + Vector3.up * 0.3f, Vector3.down, 0.5f, transform, who != null ? who.transform : null, out var stands, 0.2f)
                && stands.collider.GetComponentInParent<FurniturePiece>() != null;
        }

        // Host: to the edge of whatever they are under, then look and kick.
        private bool ServerTvGoUnder(PlayerHealth p)
        {
            if (Time.time < nextAttack - TvPeekSeconds) { HaltAgent(); FaceTowards(p.transform.position, 240f); return true; }
            if (InKickReach(p, transform.position)) { ServerStartPeek(p, false); return true; }
            if (Time.time >= tvNextLook)
            {
                tvNextLook = Time.time + 0.3f;
                if (!FindKickStand(p, out tvBackPoint)) { nextRepath = 0f; tvBackPoint = p.transform.position; }
            }
            agent.speed = ChaseSpeed * SurgeHaste;
            MoveTo(tvBackPoint, true);
            return true;
        }

        private void ServerStartPeek(PlayerHealth p, bool searched)
        {
            HaltAgent();
            ServerEndSearch();
            tvTarget = p;
            tvKickSearch = searched;
            ServerTvAct(TvAct.Peek);
            TvPeekFxRpc();
        }

        private bool FindKickStand(PlayerHealth p, out Vector3 stand)
        {
            var floor = p.transform.position + Vector3.down;
            stand = floor;
            var best = float.MaxValue;
            for (var ring = 0; ring < 3; ring++)
                for (var i = 0; i < 12; i++)
                {
                    var at = floor + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * (0.9f + ring * 0.45f);
                    if (!NavMesh.SamplePosition(at, out var hit, 0.4f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - floor.y) > 0.5f) continue;
                    // (short of the furthest it can kick, and mostly the side it is on)
                    var cost = Flat(hit.position - floor).magnitude * 1.5f + Flat(hit.position - transform.position).magnitude;
                    if (cost >= best || !InKickReach(p, hit.position) || !Reachable(hit.position, out _)) continue;
                    best = cost;
                    stand = hit.position;
                }
            return best < float.MaxValue;
        }

        // From this spot its foot gets to them: near enough, and no wall in between (furniture is what they are under).
        private bool InKickReach(PlayerHealth p, Vector3 from)
        {
            var at = p.transform.position + Vector3.down * 0.82f;
            var offset = at - from;
            if (Flat(offset).magnitude > TvKickReach - 0.1f || Mathf.Abs(offset.y - 0.18f) > 0.7f) return false;
            return !TvWallBetween(from + Vector3.up * 0.18f, at);
        }

        private static readonly RaycastHit[] TvRay = new RaycastHit[64];
        private bool TvWallBetween(Vector3 from, Vector3 to)
        {
            var way = to - from;
            var count = Physics.RaycastNonAlloc(from, way.normalized, TvRay, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var c = TvRay[i].collider;
                if (c == null || c is CharacterController || c.attachedRigidbody != null || c.bounds.size.y < 1.5f) continue; // (walls and doors)
                if (c.GetComponentInParent<FurniturePiece>() != null || c.GetComponentInParent<PlayerHealth>() != null || c.GetComponentInParent<TempMonster>() != null) continue;
                return true;
            }
            return false;
        }

        // ---------- doing ----------

        // Host, from ServerTickBusy: the attack it is in the middle of. True while it lasts.
        private bool ServerTickTv()
        {
            if (!IsTv || tvAct is TvAct.None or TvAct.Leap) return false;
            if (tvTarget == null || !tvTarget.IsSpawned || tvTarget.IsDead.Value)
            {
                tvTarget = null;
                if (tvAct is TvAct.Back or TvAct.Windup or TvAct.Peek) { windupUntil = 0f; ServerTvAct(TvAct.None); return false; }
            }
            ServerTvWatch();
            switch (tvAct)
            {
                case TvAct.Back: ServerTickBackOff(); break;
                case TvAct.Windup:
                    HaltAgent();
                    FaceTowards(tvTarget.transform.position, 360f);
                    if (TvFor >= TvWindup + AttackDelay) ServerLeap();
                    break;
                case TvAct.Land:
                    HaltAgent();
                    if (TvFor >= TvLandSeconds) ServerTvAct(TvAct.None);
                    break;
                case TvAct.Attack: ServerTickButt(); break;
                case TvAct.Peek:
                    HaltAgent();
                    if (TvFor < TvPeekSeconds * 0.7f) FaceTowards(tvTarget.transform.position, 300f);
                    if (TvFor >= TvPeekSeconds + AttackDelay)
                    {
                        TvKicks++;
                        ServerTvAct(TvAct.Kick);
                        TvStrikeFxRpc(true);
                    }
                    break;
                case TvAct.Kick:
                    HaltAgent();
                    if (!tvStruck && TvFor >= TvKickAt) { tvStruck = true; ServerKickUnder(); }
                    if (TvFor < TvKickSeconds) break;
                    nextAttack = Time.time + AttackCooldown + AttackDelay;
                    ServerTvAct(TvAct.None);
                    break;
            }
            return true;
        }

        // It keeps its eyes on them meanwhile, so that whoever stays in sight is not forgotten and whoever hides is.
        private void ServerTvWatch()
        {
            if (Time.time < nextScan || target == null) return;
            nextScan = Time.time + 0.15f;
            var seen = FindVisiblePlayer(out var hidden);
            targetHidden = hidden;
            if (seen != target) return;
            lastSeenTime = Time.time;
            lastSeenPosition = seen.transform.position;
        }

        private void ServerTickButt()
        {
            if (agent.hasPath) agent.ResetPath();
            agent.isStopped = true;
            if (TvFor < TvButtAim && tvTarget != null) FaceTowards(tvTarget.transform.position, 220f);
            if (TvFor >= TvButtAim && TvFor < TvButtTo) agent.Move(Flat(transform.forward).normalized * (TvButtStep * Time.deltaTime));
            if (!tvStruck && TvFor >= TvButtFrom && TvFor <= TvButtTo)
            {
                Physics.SyncTransforms();
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value || !TvTouches(p)) continue;
                    tvStruck = true;
                    TvHits++;
                    Slam(p, Flat(p.transform.position - transform.position).normalized + Flat(transform.forward).normalized);
                }
            }
            if (TvFor < TvButtSeconds) return;
            nextAttack = Time.time + AttackCooldown + AttackDelay;
            ServerTvAct(TvAct.None);
        }

        private void ServerKickUnder()
        {
            var forward = Flat(transform.forward).normalized;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var offset = Flat(p.transform.position - transform.position);
                if (offset.magnitude > TvKickReach || (offset.sqrMagnitude > 0.09f && Vector3.Angle(forward, offset) > TvKickHalfAngle)) continue;
                if (!InKickReach(p, transform.position)) continue;
                TvHits++;
                Slam(p, offset, TvKickPush, 0f);
                // it knows exactly where they are now
                target = p;
                lastSeenTime = Time.time;
                lastSeenPosition = p.transform.position;
                sawHide = targetWasIn = false;
                Recognizing.Value = false;
                Chasing.Value = true;
            }
            if (tvKickSearch && target == null) { investigating = true; noisePosition = transform.position; lingerUntil = 0f; } // (they slipped out in time)
        }

        // Its body against theirs: in front of it and with nothing solid in between.
        private bool TvTouches(PlayerHealth p, bool anywhere = false, float slack = TvTouch)
        {
            if (hitboxes == null || !p.TryGetComponent<CharacterController>(out var shape)) return false;
            var offset = Flat(p.transform.position - transform.position);
            if (offset.magnitude > 2.4f) return false;
            if (!anywhere && offset.sqrMagnitude > 0.04f && Vector3.Dot(offset.normalized, Flat(transform.forward).normalized) < 0.2f) return false;
            return TvAgainst(shape, slack) && TvClear(p);
        }

        // Is its body within `slack` of this movement capsule?
        private bool TvAgainst(CharacterController shape, float slack)
        {
            var middle = shape.transform.TransformPoint(shape.center);
            var half = Mathf.Max(0f, shape.height * 0.5f - shape.radius);
            for (var i = -1; i <= 1; i++)
            {
                var at = middle + Vector3.up * (half * i);
                var near = hitboxes.ClosestPoint(at);
                if (near.HasValue && (near.Value - at).magnitude < shape.radius + slack) return true;
            }
            return false;
        }

        // (as thick as a wrist: a bare line slips through the slit between the leaves of a shut double door)
        private bool TvOpenTo(Vector3 from, Vector3 to, PlayerHealth p) =>
            !SkinnedHitboxes.Cast(from, (to - from).normalized, (to - from).magnitude, transform, p.transform, out _, 0.08f);

        private bool TvClear(PlayerHealth p)
        {
            var from = transform.position + Vector3.up * TvBodyMiddle;
            var at = p.transform.position;
            return TvOpenTo(from, at, p) || TvOpenTo(from, at + Vector3.up * 0.4f, p);
        }

        // Host, the straight charge: whoever its body runs into, once each.
        private void ServerTvChargeHits()
        {
            Physics.SyncTransforms();
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value || chargeHits.Contains(p) || !TvTouches(p, false, TvChargeTouch)) continue;
                chargeHits.Add(p);
                TvHits++;
                Slam(p, Flat(p.transform.position - transform.position).normalized + chargeDirection, TvRamDamage);
            }
        }

        // ---------- up on something: back off, leap ----------

        // Somewhere behind it (or off to a side) to take a run from, that it can walk to and leap from.
        private void FindBackPoint(Vector3 feet)
        {
            var away = Flat(transform.position - feet);
            away = away.sqrMagnitude > 0.04f ? away.normalized : -Flat(transform.forward).normalized;
            var best = float.MaxValue;
            foreach (var distance in new[] { 4.6f, 3.6f, 2.8f })
                for (var i = 0; i < 11; i++)
                {
                    var turn = (i + 1) / 2 * 30f * (i % 2 == 0 ? 1f : -1f);
                    var at = new Vector3(feet.x, transform.position.y, feet.z) + Quaternion.Euler(0f, turn, 0f) * away * distance;
                    var cost = Mathf.Abs(turn) / 30f + (4.6f - distance) * 1.2f;
                    if (cost >= best || !NavMesh.SamplePosition(at, out var hit, 0.6f, NavMesh.AllAreas)) continue;
                    if (!TvSeesFrom(hit.position) || !TvFlight(hit.position, feet, out _, out var lower)) continue;
                    cost += lower * 3f;   // (from another side rather than flat into what they stand on)
                    if (cost >= best || !Reachable(hit.position, out _) || PathLength(probe) > 9f) continue;
                    best = cost;
                    tvBackPoint = hit.position;
                }
        }

        // Would it still see them from there? (A chair back or a table top on the way made it back off, lose them, walk
        // up again and never leap.)
        private bool TvSeesFrom(Vector3 spot)
        {
            if (tvTarget == null) return true;
            var crouched = tvTarget.TryGetComponent<FirstPersonController>(out var who) && who.IsSpawned && who.Crouched.Value;
            return !SkinnedHitboxes.Linecast(spot + Vector3.up * EyeHeight, SightPoint(tvTarget, crouched), transform, null, out var hit)
                || hit.collider.GetComponentInParent<PlayerHealth>() == tvTarget;
        }

        private static float PathLength(NavMeshPath path)
        {
            var corners = path.corners;
            var length = 0f;
            for (var i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }

        // How high a leap from there to them can go without its body running into something on the way: over a lamp's
        // cage it does not get, but lower or from another side it may. `lower`: metres below a full leap.
        private bool TvFlight(Vector3 from, Vector3 feet, out float height, out float lower)
        {
            var body = feet + Vector3.up;
            var who = tvTarget != null ? tvTarget : target;
            // as high as they stand, but not through the ceiling
            var roof = SkinnedHitboxes.Cast(body + Vector3.up * 0.3f, Vector3.up, 8f, transform, who != null ? who.transform : null, out var ceiling) ? ceiling.point.y : body.y + 8f;
            var top = Mathf.Clamp(feet.y, from.y + 0.1f, Mathf.Max(from.y + 0.1f, roof - TvBodyHeight - 0.1f));
            for (lower = 0f; lower < 1.1f; lower += 0.35f)
            {
                height = top - lower;
                if (lower > 0f && height < from.y + 0.1f) break;
                if (TvFlightOpen(from, body, height)) return true;
            }
            height = top;
            lower = 0f;
            return false;
        }

        // The very test of the flight (ServerTickTvLeap), all the way until it reaches them.
        private bool TvFlightOpen(Vector3 from, Vector3 body, float height)
        {
            var way = Flat(body - from);
            var distance = way.magnitude;
            if (distance < 0.05f) return true;
            way /= distance;
            for (var gone = 0f; gone < distance - TvLeapReach; gone += 0.2f)
            {
                var at = from + way * gone;
                at.y = Mathf.Lerp(from.y, height, Mathf.Sin(gone / distance * Mathf.PI * 0.5f));
                if (TvFlightBlocked(at, way, out _)) return false;
            }
            return true;
        }

        private void ServerTickBackOff()
        {
            var at = tvTarget.transform.position;
            FaceTowards(at, 300f);
            var lost = Time.time - lastSeenTime > (targetHidden ? senses.HiddenGiveUp : LoseTargetAfter);
            var down = TvCanWalkTo(at + Vector3.down);
            // gone, or back on the floor: the usual chase
            if (!down) tvPerchedSince = Time.time;
            if (lost || Time.time - tvPerchedSince > 0.25f) { HaltAgent(); ServerTvAct(TvAct.None); return; }
            var there = Flat(tvBackPoint - transform.position).magnitude < 0.35f || TvFor > TvBackSeconds;
            if (!there)
            {
                agent.isStopped = false;
                agent.speed = TvBackSpeed * SurgeHaste;
                MoveTo(tvBackPoint);
                return;
            }
            HaltAgent();
            if (Time.time < nextLunge || Time.time - lastSeenTime > 0.3f || !tvTarget.TryGetComponent<FirstPersonController>(out _)) return;
            if (Vector3.Angle(Flat(transform.forward), Flat(at - transform.position)) > 12f) return;
            if (Flat(at - transform.position).magnitude > TvLeapFar + 1f) { ServerTvAct(TvAct.None); return; }
            ServerTvAct(TvAct.Windup);
            WindupFxRpc();
        }

        private void ServerLeap()
        {
            var body = tvTarget.transform.position;
            var feet = body + Vector3.down;
            leapFrom = transform.position;
            tvWay = Flat(body - leapFrom);
            var distance = tvWay.magnitude;
            tvWay = distance > 0.05f ? tvWay / distance : Flat(transform.forward).normalized;
            TvFlight(leapFrom, feet, out var height, out _);
            leapOver = new Vector3(body.x, height, body.z);
            leapTo = leapFrom;
            // down past them if there is floor there, otherwise beside whatever they stand on
            var found = false;
            for (var past = 1.2f; past <= 3f && !found; past += 0.45f)
            {
                var spot = new Vector3(body.x, leapFrom.y, body.z) + tvWay * past;
                if (!NavMesh.SamplePosition(spot, out var hit, 0.5f, NavMesh.AllAreas)) continue;
                if (!TvFirm(hit.position) || TvWallBetween(leapOver + Vector3.up * TvBodyMiddle, hit.position + Vector3.up * TvBodyMiddle) || !Reachable(hit.position, out _)) continue;
                leapTo = hit.position;
                found = true;
            }
            for (var back = 0.8f; back < distance && !found; back += 0.4f)
            {
                var spot = new Vector3(body.x, leapFrom.y, body.z) - tvWay * back;
                if (!NavMesh.SamplePosition(spot, out var hit, 0.4f, NavMesh.AllAreas) || !TvFirm(hit.position) || !Reachable(hit.position, out _)) continue;
                leapTo = hit.position;
                found = true;
            }
            leapRise = Mathf.Clamp(distance / TvLeapSpeed, 0.42f, 0.85f);
            leapFall = Mathf.Clamp(Flat(leapTo - leapOver).magnitude / TvLeapSpeed + 0.12f, 0.3f, 0.6f);
            transform.rotation = Quaternion.LookRotation(tvWay);
            chargeHits.Clear();
            tvLandHard = false;
            HaltAgent();
            agent.enabled = false;          // (off the floor until it is down again)
            tvLeaping = true;
            TvLeaps++;
            nextLunge = Time.time + leapRise + leapFall + TvLeapCooldown;
            ServerTvAct(TvAct.Leap);
            TvLeapFxRpc();
        }

        // Host: in the air. Runs before anything that needs the agent. True while it flies.
        private bool ServerTickTvLeap()
        {
            if (!tvLeaping) return false;
            if (Frozen) return true;
            var t = TvFor;
            Vector3 at;
            if (t < leapRise)
            {
                var u = t / leapRise;
                at = Vector3.Lerp(leapFrom, leapOver, u);
                at.y = Mathf.Lerp(leapFrom.y, leapOver.y, Mathf.Sin(u * Mathf.PI * 0.5f));
            }
            else
            {
                var u = Mathf.Clamp01((t - leapRise) / leapFall);
                at = Vector3.Lerp(leapOver, leapTo, u);
                at.y = Mathf.Lerp(leapOver.y, leapTo.y, u * u);
            }
            // a wall, or a cupboard at the height of its body: it smashes into it and drops
            var step = Flat(at - transform.position);
            if (!tvLandHard && t < leapRise && step.sqrMagnitude > 1e-6f && TvFlightBlocked(transform.position, step.normalized, out var into))
            {
                tvLandHard = true;
                // dazed only when it missed: most furniture stands against a wall, and a hit would always end in one
                tvLandDazed = chargeHits.Count == 0 && !ServerShakeOff(into);
                leapOver = transform.position;
                leapTo = LeapFloorUnder();
                leapRise = t;
                leapFall = Mathf.Clamp(Flat(leapTo - leapOver).magnitude / TvLeapSpeed + 0.2f, 0.35f, 0.6f);
                ImpactFxRpc();
                return true;
            }
            transform.position = at;
            if (!tvLandHard && t < leapRise + leapFall * 0.6f)
            {
                Physics.SyncTransforms();
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value || chargeHits.Contains(p) || !TvTouches(p, t > leapRise * 0.7f)) continue;
                    chargeHits.Add(p);
                    TvHits++;
                    Slam(p, Flat(p.transform.position - transform.position).normalized * 0.5f + tvWay, TvRamDamage);
                }
            }
            if (t < leapRise + leapFall) return true;
            // down
            tvLeaping = false;
            transform.position = leapTo;
            agent.enabled = true;
            agent.Warp(leapTo);
            nextRepath = 0f;
            tvPerchedSince = Time.time - TvPerchAfter;   // (still up there: straight on with the next one)
            nextAttack = Mathf.Max(nextAttack, Time.time + 0.6f);
            ServerTvAct(TvAct.Land);
            TvLandFxRpc();
            if (tvLandHard && tvLandDazed) ServerStun(TvWallStun);
            return true;
        }

        // The floor below it in the air, or the nearest firm floor back the way it came (the agent is off: judged from
        // where it took off).
        private Vector3 LeapFloorUnder()
        {
            probe ??= new NavMeshPath();
            var distance = Flat(transform.position - leapFrom).magnitude;
            for (var back = 0f; back < distance; back += 0.25f)
            {
                var over = transform.position - tvWay * back;
                if (!SkinnedHitboxes.Cast(over + Vector3.up * 0.5f, Vector3.down, 6f, transform, tvTarget != null ? tvTarget.transform : null, out var ground, 0.08f)) continue;
                if (NavMesh.SamplePosition(ground.point, out var under, 0.3f, NavMesh.AllAreas) && TvFirm(under.position)
                    && NavMesh.CalculatePath(leapFrom, under.position, NavMesh.AllAreas, probe) && probe.status == NavMeshPathStatus.PathComplete) return under.position;
            }
            return leapFrom;
        }

        // Can it stand right there? The NavMesh slants from the floor up onto low furniture: half way its legs would be in it.
        private bool TvFirm(Vector3 spot) =>
            SkinnedHitboxes.Cast(spot + Vector3.up * 1.2f, Vector3.down, 1.5f, transform, tvTarget != null ? tvTarget.transform : null, out var ground, 0.08f)
            && Mathf.Abs(ground.point.y - spot.y) < 0.15f;

        // Host: too high for it to reach over the top (a wardrobe under a low ceiling): it rams what they stand on, and
        // that knocks them off it.
        private bool ServerShakeOff(Collider into)
        {
            var piece = into.GetComponentInParent<FurniturePiece>();
            if (piece == null) return false;
            var any = false;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value || chargeHits.Contains(p)) continue;
                if (!SkinnedHitboxes.Cast(p.transform.position, Vector3.down, 1.6f, transform, p.transform, out var stands)
                    || stands.collider.GetComponentInParent<FurniturePiece>() != piece) continue;
                chargeHits.Add(p);
                TvHits++;
                Slam(p, tvWay, Knockback * 0.6f, KnockUp * 0.6f, TvShakeDamage);
                any = true;
            }
            return any;
        }

        private bool TvFlightBlocked(Vector3 at, Vector3 way, out Collider into)
        {
            into = null;
            var from = at + Vector3.up * (TvBodyMiddle + 0.15f);
            var count = Physics.SphereCastNonAlloc(from, 0.3f, way, CastHits, 0.65f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var c = CastHits[i].collider;
                if (c == null || c is CharacterController || c.attachedRigidbody != null || c.transform.IsChildOf(transform)) continue;
                if (CastHits[i].distance <= 0f && CastHits[i].point == Vector3.zero) continue;
                if (c.GetComponentInParent<PlayerHealth>() != null || c.GetComponentInParent<TempMonster>() != null) continue;
                into = c;
                return true;
            }
            return false;
        }

        // ---------- every peer ----------

        private float tvShownAt;
        private TvAct tvShown;
        private CreatureMode tvShownMode;
        private float TvShownFor => Time.time - tvShownAt;

        // The clip that goes with it (RigAnimator holds it).
        private string TvClip
        {
            get
            {
                if (Mode.Value == CreatureMode.Dead) return "Die";
                if (Mode.Value == CreatureMode.Stunned) return tvShownMode == CreatureMode.Stunned && TvShownFor < 0.8f ? "Crash" : "Stunned";
                if (Recognizing.Value) return "Notice";
                return TvDoing.Value switch
                {
                    TvAct.Windup => "Windup",
                    TvAct.Charge => "Charge",
                    TvAct.Attack => "Attack",
                    TvAct.Back => shownBacking ? "Back" : "Idle",
                    TvAct.Leap => "Leap",
                    TvAct.Land => "Land",
                    TvAct.Peek => "Peek",
                    TvAct.Kick => "Kick",
                    _ => null,
                };
            }
        }

        // How fast that clip runs: the feet keep up with the floor.
        public float HeldSpeed => !IsTv || !IsSpawned || Mode.Value != CreatureMode.Active ? 1f : TvDoing.Value switch
        {
            TvAct.Charge => LungeSpeed * HurtHaste * 0.19f,
            TvAct.Back when shownBacking => Mathf.Clamp(shownSpeed * 0.86f, 0.5f, 2.4f),
            _ => 1f,
        };
        public float HeldFade => IsTv ? Mode.Value == CreatureMode.Dead ? 0.12f : 0.08f : 0.2f;
        public bool HeldSteps => IsTv && IsSpawned && Mode.Value == CreatureMode.Active && (TvDoing.Value == TvAct.Charge || (TvDoing.Value == TvAct.Back && shownBacking));

        private Vector3 shownAt;
        private float shownSpeed;
        private bool shownBacking;
        private bool shoveOff;

        private void UpdateTvFx()
        {
            if (!IsTv) return;
            if (IsServer && IsSpawned) ServerShowTvAct();
            var mode = IsSpawned ? Mode.Value : CreatureMode.Active;
            var act = IsSpawned ? TvDoing.Value : TvAct.None;
            if (act != tvShown && act == TvAct.Back) { shownSpeed = 0f; shownBacking = false; }
            if (mode != tvShownMode || act != tvShown) { tvShownMode = mode; tvShown = act; tvShownAt = Time.time; }
            var dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var pace = Flat(transform.position - shownAt).magnitude / dt;
            shownAt = transform.position;
            if (pace < 20f) shownSpeed = Mathf.Lerp(shownSpeed, pace, 1f - Mathf.Exp(-10f * dt));
            shownBacking = shownSpeed > (shownBacking ? 0.25f : 0.5f);
            UpdateTvShove(act);
            UpdateTvScreen(mode, act);
            UpdateTvVoice(mode, act);
        }

        // Every peer: its 1.5 m wide body, moving at 8 m/s, used to press the local player into the wall behind them until
        // their movement capsule came out on the other side. The blow is the host's business (Slam), so while it
        // attacks, and until the two are apart again, its hulls do not push this player's capsule.
        private void UpdateTvShove(TvAct act)
        {
            var me = FirstPersonController.Local;
            if (me == null || hitboxes == null || !me.TryGetComponent<CharacterController>(out var capsule)) { shoveOff = false; return; }
            var strikes = IsSpawned && act is TvAct.Charge or TvAct.Leap or TvAct.Attack or TvAct.Kick or TvAct.Land;
            var on = strikes || (shoveOff && TvAgainst(capsule, 0.05f));
            if (on == shoveOff) return;
            shoveOff = on;
            hitboxes.IgnoreWith(capsule, on);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void TvStrikeFxRpc(bool kick) =>
            ProtoAudio.PlayPitched(LungeSound, transform.position + Vector3.up, kick ? 0.55f : 0.6f, kick ? 1.1f : 1.25f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void TvPeekFxRpc() => ProtoAudio.PlayPitched(NoticeSound, transform.position + Vector3.up * 0.8f, 0.6f, 0.8f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void TvLeapFxRpc() => ProtoAudio.Play(LungeSound, transform.position + Vector3.up, 0.85f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void TvLandFxRpc()
        {
            ProtoAudio.PlayPitched(StepSound, transform.position, 0.9f, 0.7f);
            ProtoAudio.PlayPitched(ProtoSound.DoorThud, transform.position, 0.6f, 0.8f);
        }
    }
}
