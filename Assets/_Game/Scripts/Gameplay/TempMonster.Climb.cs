using System.Collections.Generic;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace CoOpHorror.Gameplay
{
    // Clock spider on walls and ceilings (host only; every peer just sees the replicated transform).
    //
    // Pathfinding on the ceiling uses the floor NavMesh: the NavMeshAgent keeps running on the floor as the
    // spider's "shadow" (updatePosition off) and the body hangs from whatever ceiling is above that shadow,
    // so the usual brain (patrol, noises, chase) steers it over the ceiling through doorways and around the
    // room layout. Under a lower lintel or pipe it creeps down to that height and tilts with the slope.
    //
    // Getting up and down uses real walls: it probes for a plain wall face that goes all the way from the
    // floor to the ceiling (no door, nothing in the way of its body, walkable floor at its foot), then walks
    // a route along it: floor -> rounded inside corner -> straight up the wall -> rounded corner -> ceiling,
    // its body turning with the surface normal the whole way (and the same route backwards, head first, to
    // come down). Being stunned or drained flat up there makes it fall off.
    //
    // The ceiling attack: hanging over (or near) its target it goes still and silent for a moment, creaks,
    // then lets go and drops onto them, flipping over in the air. Touching them on the way down it clings to
    // their back (the usual 5 s alarm latch); missing, it lands with a thud and is dazed for a second.
    public sealed partial class TempMonster
    {
        public const float ClimbSpeed = 2f;               // along walls and around corners
        public const float CornerRadius = 0.7f;           // how wide it rounds an inside corner
        public const float WallProbe = 1.8f;              // how far from a wall it decides to climb it
        public const float CeilingStayMin = 20f, CeilingStayMax = 40f;
        public const float FloorStayMin = 6f, FloorStayMax = 16f;
        public const float DropRange = 3f;                // flat distance it pounces from
        public const float DropWindup = 0.45f;            // still and silent before letting go
        public const float DropGravity = 22f;
        public const float DropMaxSideSpeed = 6f;
        public const float DropLatchReach = 1.1f;         // touching the target on the way down
        public const float LandStun = 1f;                 // dazed after a missed drop
        public const float CeilingChaseGiveUp = 10f;      // can't get over them: drops down and runs instead
        private const float LookAhead = 0.5f;
        private const float SideRoom = 0.75f;             // ...and beside it on the ceiling
        private const float BodyRoom = 0.55f;             // clear space it needs around its body on a climb
        private const float HeaderProbe = 1.3f;           // how far ahead it notices a door header on the ceiling

        private enum Surface : byte { Floor, Route, Ceiling, Windup, Falling }

        private Surface surface;
        private readonly List<Vector3> routePos = new();
        private readonly List<Vector3> routeUp = new();
        private float routeAt;
        private int routeSegment;
        private bool routeToCeiling;
        private Vector3 routeShadow;     // floor point under the end of an upward route
        private float routeCeilingY;
        private float routeSpeed;
        private float routePauseAt, routePauseUntil; // clings still for a moment halfway up, looking out
        private float dropVisualUntil;   // every peer: in the air (its legs let go)
        private float nextSurfaceChange, nextWallProbe;
        private float ceilingY;
        private Vector3 ceilingNudge;    // off its shadow, to keep its legs clear of a wall beside it
        private float ceilingChaseSince = -1f;
        private float pounceAt;
        private PlayerHealth dropTarget;
        private Vector3 fallVelocity;
        private float fallFloorY;
        private float silentUntil;       // every peer: the ticking stops before a drop
        private static readonly RaycastHit[] ClimbHits = new RaycastHit[16];

        // Every peer: dropping from the ceiling (SpiderLegs lets the clip have its legs back).
        public bool Airborne => Time.time < dropVisualUntil || (IsServer && surface == Surface.Falling);

        // Host: hanging from or walking on something other than the floor.
        private bool OffFloor => surface != Surface.Floor;

        // Host: the surface it stands on faces this way (its own up; world up on the floor).
        private Vector3 SurfaceUp => surface == Surface.Floor ? Vector3.up : transform.up;

        // Host: everything that moves the spider by itself this frame (a wall route, the drop wind-up, a fall).
        // Also knocks it off a wall or ceiling when it is stunned or drained flat up there.
        private bool ServerTickClimbing()
        {
            if (Kind != CreatureKind.ClockSpider || surface == Surface.Floor) return false;
            if (Mode.Value == CreatureMode.Latched) { ServerResetSurface(); return false; }
            var knocked = Mode.Value == CreatureMode.Stunned || Mode.Value == CreatureMode.Dead;
            if (knocked && surface != Surface.Falling) ServerStartFall(null);
            if (Frozen) return surface != Surface.Ceiling;
            switch (surface)
            {
                case Surface.Route: ServerTickRoute(); return true;
                case Surface.Windup: ServerTickWindup(); return true;
                case Surface.Falling: ServerTickFall(); return true;
            }
            return false; // on the ceiling the usual brain steers the shadow (followed in LateUpdate)
        }

        // Host, after the usual brain: decide to go up a wall, come down one, or drop on someone.
        private void ServerSpiderThink()
        {
            if (Kind != CreatureKind.ClockSpider || Mode.Value != CreatureMode.Active || ringUntil > 0f) return;
            if (surface == Surface.Floor)
            {
                if (target != null || Time.time < nextSurfaceChange || Time.time < nextWallProbe) return;
                nextWallProbe = Time.time + 0.4f;
                if (FindClimbWall(false, out var foot, out var top, out var normal, out var floorY, out var ceilY))
                    ServerStartRoute(true, foot, top, normal, floorY, ceilY);
                return;
            }
            if (surface != Surface.Ceiling) return;
            if (target != null)
            {
                if (ceilingChaseSince < 0f) ceilingChaseSince = Time.time;
                var to = target.transform.position - transform.position;
                var seenNow = Time.time - lastSeenTime < 0.3f;
                if (seenNow && Time.time >= nextLunge && Flat(to).magnitude < DropRange && to.y < -1f
                    && ClearLine(transform.position + transform.up * 0.5f, target.transform.position))
                {
                    ServerStartPounce(target);
                    return;
                }
                if (Time.time - ceilingChaseSince > CeilingChaseGiveUp) ServerStartFall(null);
                return;
            }
            ceilingChaseSince = -1f;
            if (Time.time < nextSurfaceChange || Time.time < nextWallProbe) return;
            nextWallProbe = Time.time + 0.4f;
            if (FindClimbWall(true, out var downFoot, out var downTop, out var downNormal, out var downFloor, out var downCeil))
                ServerStartRoute(false, downFoot, downTop, downNormal, downFloor, downCeil);
        }

        // Host: back on the floor, upright, agent in charge again (spawn, teleport, latch).
        private void ServerResetSurface()
        {
            var wasOff = surface != Surface.Floor;
            surface = Surface.Floor;
            dropTarget = null;
            routePos.Clear();
            routeUp.Clear();
            ceilingChaseSince = -1f;
            if (agent != null)
            {
                agent.updatePosition = true;
                agent.updateRotation = true;
            }
            if (wasOff)
            {
                var forward = Flat(transform.forward);
                if (forward.sqrMagnitude < 0.01f) forward = Flat(-transform.up);
                transform.rotation = Quaternion.LookRotation(forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward);
            }
            nextSurfaceChange = Time.time + Random.Range(3f, 8f);
        }

        // ---------- walls ----------

        // Host: a plain wall within reach that goes from the floor all the way to the ceiling it can use.
        // fromCeiling: looked for from the ceiling (to climb down), at the same ceiling height it hangs from.
        private bool FindClimbWall(bool fromCeiling, out Vector3 bottom, out Vector3 top, out Vector3 normal, out float floorY, out float ceilY)
        {
            bottom = top = normal = default;
            floorY = ceilY = 0f;
            var p = transform.position;
            var baseY = fromCeiling ? agent.nextPosition.y : p.y;
            var probeY = fromCeiling ? p.y - 0.45f : baseY + 0.45f;
            var first = Random.Range(0, 8);
            for (var k = 0; k < 8; k++)
            {
                var dir = Quaternion.Euler(0f, (first + k) * 45f, 0f) * Vector3.forward;
                if (!SolidRay(new Vector3(p.x, probeY, p.z), dir, WallProbe, out var hit)) continue;
                if (Mathf.Abs(hit.normal.y) > 0.15f || IsDoor(hit.collider)) continue;
                var n = Flat(hit.normal).normalized;
                if (Vector3.Dot(n, dir) > -0.5f) continue; // too glancing
                var f = new Vector3(hit.point.x, baseY, hit.point.z);
                if (!CeilingOverWall(f, n, baseY, out var cy)) continue;
                if (fromCeiling && Mathf.Abs(cy - p.y) > 0.3f) continue; // not the ceiling it hangs from
                // Mostly a slanted climb (its body rolls over sideways on the wall), sometimes straight up.
                var along = Vector3.Cross(Vector3.up, n);
                var slant = Random.Range(0.9f, 2f) * (Random.value < 0.5f ? -1f : 1f);
                foreach (var shift in new[] { slant, -slant, 0f })
                {
                    // the end near the spider stays put; the far end slides along the wall
                    var lo = fromCeiling ? f + along * shift : f;
                    var hi = fromCeiling ? f : f + along * shift;
                    if (!ClimbableColumn(lo, hi, n, baseY, cy)) continue;
                    bottom = lo;
                    top = new Vector3(hi.x, cy, hi.z);
                    normal = n;
                    floorY = baseY;
                    ceilY = cy;
                    return true;
                }
            }
            return false;
        }

        private bool CeilingOverWall(Vector3 foot, Vector3 n, float baseY, out float y)
        {
            y = 0f;
            if (!SolidRay(foot + n * CornerRadius + Vector3.up * 0.3f, Vector3.up, 7f, out var top) || top.normal.y > -0.5f) return false;
            y = top.point.y;
            return y - baseY >= 2.4f && y - baseY <= 6.5f;
        }

        // One flat wall face along the whole (possibly slanted) climb, with nothing on it in the way of its body
        // (pipes, cameras, a shelf against the wall), the same ceiling at the top and walkable floor at the foot.
        private bool ClimbableColumn(Vector3 lo, Vector3 hi, Vector3 n, float baseY, float cy)
        {
            if (!CeilingOverWall(hi, n, baseY, out var topY) || Mathf.Abs(topY - cy) > 0.05f) return false;
            for (var i = 0; i <= 4; i++)
            {
                var t = i / 4f;
                if (!WallFaceAt(Vector3.Lerp(lo, hi, t), n, Mathf.Lerp(baseY + 0.4f, cy - 0.4f, t))) return false;
            }
            // (overlaps, not a cast: a cast ignores what it starts inside of, like the wall around the corner)
            var out0 = n * (BodyRoom + 0.2f);
            for (var i = 0; i <= 5; i++)
            {
                var t = i / 5f;
                var at = Vector3.Lerp(lo, hi, t) + out0;
                at.y = Mathf.Lerp(baseY + BodyRoom + 0.2f, cy - BodyRoom - 0.2f, t);
                if (Crowded(at, BodyRoom)) return false;
            }
            return NavMesh.SamplePosition(lo + n * (CornerRadius + 0.4f), out _, 0.6f, NavMesh.AllAreas);
        }

        private bool WallFaceAt(Vector3 foot, Vector3 n, float y)
        {
            var from = new Vector3(foot.x, y, foot.z) + n * 0.5f;
            return SolidRay(from, -n, 0.75f, out var h) && Mathf.Abs(h.distance - 0.5f) < 0.12f
                && Vector3.Dot(h.normal, n) > 0.9f && !IsDoor(h.collider);
        }

        // Host: the route floor -> corner -> up the wall (slanted: its body rolls onto its side) -> corner -> ceiling,
        // or the same backwards, head first.
        // foot: where it meets the floor; wallTop: where it meets the ceiling (off to the side on a slanted climb).
        private void ServerStartRoute(bool up, Vector3 foot, Vector3 wallTop, Vector3 n, float floorY, float ceilY)
        {
            HaltAgent();
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.updateUpAxis = false; // (otherwise the agent keeps standing its body upright)
            routePos.Clear();
            routeUp.Clear();
            var r = CornerRadius;
            var onFloor = foot + n * (r + 0.4f);
            var onCeiling = wallTop + n * (r + 0.4f);
            if (up) AddPoint(transform.position, Vector3.up);
            else AddPoint(onFloor, Vector3.up);
            AddPoint(foot + n * r, Vector3.up);
            // floor -> wall: an inside corner rounded about a line r off both faces
            var c1 = foot + n * r + Vector3.up * r;
            for (var i = 1; i <= 6; i++)
            {
                var a = i / 6f * Mathf.PI * 0.5f;
                var point = c1 + (-Vector3.up * Mathf.Cos(a) - n * Mathf.Sin(a)) * r;
                AddPoint(point, (c1 - point).normalized);
            }
            AddPoint(wallTop - Vector3.up * r, n);
            // wall -> ceiling
            var c2 = wallTop + n * r - Vector3.up * r;
            for (var i = 1; i <= 6; i++)
            {
                var a = i / 6f * Mathf.PI * 0.5f;
                var point = c2 + (-n * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * r;
                AddPoint(point, (c2 - point).normalized);
            }
            if (up) AddPoint(onCeiling, Vector3.down);
            else
            {
                AddPoint(transform.position, Vector3.down);
                routePos.Reverse();
                routeUp.Reverse();
            }
            routeToCeiling = up;
            routeCeilingY = ceilY;
            // the agent carries on under (or at) the end of the route
            var under = up ? new Vector3(onCeiling.x, floorY, onCeiling.z) : onFloor;
            routeShadow = NavMesh.SamplePosition(under, out var hit, 1f, NavMesh.AllAreas) ? hit.position : under;
            BeginRoute(ClimbSpeed);
            // now and then it stops on the wall and clings there, dial to the room
            var length = 0f;
            for (var i = 1; i < routePos.Count; i++) length += Vector3.Distance(routePos[i - 1], routePos[i]);
            routePauseAt = Random.value < 0.6f ? length * Random.Range(0.4f, 0.6f) : float.MaxValue;
            target = null;
            Chasing.Value = false;
        }

        private void BeginRoute(float speed)
        {
            routeAt = 0f;
            routeSegment = 0;
            routeSpeed = speed;
            routePauseAt = float.MaxValue;
            routePauseUntil = 0f;
            surface = Surface.Route;
        }

        // Host, on the ceiling: a door header (or the edge of a lower ceiling) ahead. It climbs over it: down its
        // face, round the edge, along the underside, and up the far face again, instead of sinking through it.
        private bool TryHeaderRoute(Vector3 heading)
        {
            var p = transform.position;
            if (!SolidRay(new Vector3(p.x, ceilingY - 0.1f, p.z), heading, HeaderProbe, out var face)) return false;
            if (Mathf.Abs(face.normal.y) > 0.15f || Vector3.Dot(face.normal, heading) > -0.35f || IsDoor(face.collider)) return false;
            var n = Flat(face.normal).normalized;
            var floor = agent.nextPosition.y;
            var near = new Vector3(face.point.x, 0f, face.point.z);
            // its underside, looking up from the doorway
            if (!UndersideAt(near - n * 0.08f, floor + 1f, out var bottom)) return false; // a wall down to the floor
            var drop = ceilingY - bottom;
            if (drop < 0.2f || bottom - floor < 1.7f) return false;
            // how deep it is, and the ceiling behind it
            var depth = 0f;
            var farY = bottom;
            for (var d = 0.15f; d <= 1.1f; d += 0.05f)
            {
                if (!UndersideAt(near - n * d, bottom - 0.2f, out var y)) return false;
                if (y < bottom + 0.2f) continue;
                depth = d;
                farY = y;
                break;
            }
            var end = depth > 0f ? near - n * (depth + CornerRadius + 0.2f) : near - n * 0.8f;
            if (!NavMesh.SamplePosition(new Vector3(end.x, floor, end.z), out var under, 0.8f, NavMesh.AllAreas)) return false;
            HaltAgent();
            routePos.Clear();
            routeUp.Clear();
            AddPoint(p, Vector3.down);
            InsideCorner(near, n, ceilingY, drop, true);
            OutsideCorner(near, bottom, n, Vector3.down);
            if (depth > 0f)
            {
                var far = near - n * depth;
                OutsideCorner(far, bottom, Vector3.down, -n);
                InsideCorner(far, -n, farY, farY - bottom, false);
            }
            AddPoint(new Vector3(end.x, farY, end.z), Vector3.down);
            routeToCeiling = true;
            routeCeilingY = farY;
            routeShadow = under.position;
            var stay = nextSurfaceChange;
            BeginRoute(Mathf.Max(ClimbSpeed, target != null ? ChaseSpeed * 0.8f : 0f));
            headerStay = stay;
            return true;
        }

        private float headerStay = -1f; // crossing a header does not restart its time on the ceiling

        private bool UndersideAt(Vector3 at, float fromY, out float y)
        {
            y = 0f;
            if (!SolidRay(new Vector3(at.x, fromY, at.z), Vector3.up, 8f, out var hit) || hit.normal.y > -0.5f) return false;
            y = hit.point.y;
            return true;
        }

        // Where a ceiling at "y" meets a face (normal n) hanging down from it; down: onto the face, else off it.
        private void InsideCorner(Vector3 foot, Vector3 n, float y, float drop, bool down)
        {
            var r = Mathf.Min(0.6f, drop * 0.45f);
            var c = new Vector3(foot.x, y - r, foot.z) + n * r;
            for (var i = 0; i <= 6; i++)
            {
                var a = (down ? i : 6 - i) / 6f * Mathf.PI * 0.5f;
                var dir = Vector3.up * Mathf.Cos(a) - n * Mathf.Sin(a);
                AddPoint(c + dir * r, -dir);
            }
        }

        // Round an outside edge, a little off it.
        private void OutsideCorner(Vector3 foot, float y, Vector3 fromUp, Vector3 toUp)
        {
            var edge = new Vector3(foot.x, y, foot.z);
            for (var i = 0; i <= 5; i++)
            {
                var dir = Vector3.Slerp(fromUp, toUp, i / 5f).normalized;
                AddPoint(edge + dir * (0.05f + 0.15f * Mathf.Sin(i / 5f * Mathf.PI)), dir);
            }
        }

        private void AddPoint(Vector3 position, Vector3 up)
        {
            if (routePos.Count > 0 && (routePos[^1] - position).sqrMagnitude < 0.0004f) return;
            routePos.Add(position);
            routeUp.Add(up);
        }

        private void ServerTickRoute()
        {
            if (Time.time < routePauseUntil) return;
            var step = routeSpeed * Time.deltaTime;
            routePauseAt -= step;
            if (routePauseAt <= 0f)
            {
                routePauseAt = float.MaxValue;
                routePauseUntil = Time.time + Random.Range(0.5f, 1.3f);
                return;
            }
            while (step > 0f && routeSegment < routePos.Count - 1)
            {
                var a = routePos[routeSegment];
                var b = routePos[routeSegment + 1];
                var length = Vector3.Distance(a, b);
                var left = length - routeAt;
                if (step < left) { routeAt += step; step = 0f; break; }
                step -= left;
                routeAt = 0f;
                routeSegment++;
            }
            if (routeSegment >= routePos.Count - 1) { ServerFinishRoute(); return; }
            var from = routePos[routeSegment];
            var to = routePos[routeSegment + 1];
            var span = Vector3.Distance(from, to);
            var t = span > 0.0001f ? routeAt / span : 1f;
            var position = Vector3.Lerp(from, to, t);
            var normal = Vector3.Slerp(routeUp[routeSegment], routeUp[routeSegment + 1], t).normalized;
            var tangent = Vector3.ProjectOnPlane(to - from, normal);
            if (tangent.sqrMagnitude < 0.0001f) tangent = transform.forward;
            transform.position = position;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(tangent.normalized, normal), 1f - Mathf.Exp(-14f * Time.deltaTime));
        }

        private void ServerFinishRoute()
        {
            var end = routePos[^1];
            routePos.Clear();
            routeUp.Clear();
            if (routeToCeiling)
            {
                agent.Warp(routeShadow); // the shadow on the floor below (updatePosition is off)
                ceilingNudge = Vector3.ClampMagnitude(Flat(end - agent.nextPosition), 0.8f);
                transform.position = end;
                ceilingY = routeCeilingY;
                surface = Surface.Ceiling;
                ceilingChaseSince = -1f;
                nextSurfaceChange = headerStay > 0f ? headerStay : Time.time + Random.Range(CeilingStayMin, CeilingStayMax);
                headerStay = -1f;
            }
            else
            {
                surface = Surface.Floor;
                agent.updatePosition = true;
                agent.updateRotation = true;
                agent.Warp(routeShadow);
                transform.position = routeShadow;
                nextSurfaceChange = Time.time + Random.Range(FloorStayMin, FloorStayMax);
            }
            nextRepath = 0f;
        }

        // ---------- ceiling ----------

        // Clinging to a head (every peer): smaller, gripping the skull. The victim's own camera sees it from
        // inside: the clock sits just above their brow, out of sight, tipped forward so its legs hang down over
        // the top and the sides of the screen and twitch there (its idle clip taps one leg after another).
        public const float ClingScale = 0.6f;
        public static readonly Vector3 ClingViewOffset = new(0f, 0.06f, 0.05f);   // from the camera (right, up, forward)
        public const float ClingViewPitch = 38f;                                    // tipped forward over the eyes
        private bool clingShown;

        private void UpdateClingVisual()
        {
            if (Kind != CreatureKind.ClockSpider) return;
            var latched = IsSpawned && Mode.Value == CreatureMode.Latched;
            CacheRestPose();
            if (deathVisual == null) return;
            if (!latched)
            {
                if (!clingShown) return;
                clingShown = false;
                deathVisual.localPosition = restPosition;
                deathVisual.localRotation = restRotation;
                deathVisual.localScale = restScale;
                return;
            }
            clingShown = true;
            deathVisual.localScale = restScale * ClingScale;
            if (LatchedToLocal) return; // placed in front of the camera just before it renders (OnBeginCamera)
            deathVisual.localPosition = restPosition;
            deathVisual.localRotation = restRotation;
        }

        private bool LatchedToLocal
        {
            get
            {
                var me = PlayerInteractor.Local;
                return IsSpawned && Mode.Value == CreatureMode.Latched && me != null && LatchedTo.Value == me.NetworkObjectId;
            }
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;

        // After the camera has moved this frame, so the legs stay glued to the view while looking around.
        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (Kind != CreatureKind.ClockSpider || cam != Camera.main || deathVisual == null || !clingShown || !LatchedToLocal) return;
            {
                var view = cam.transform;
                var shake = Mathf.PerlinNoise(Time.time * 9f, 0.7f) - 0.5f; // its grip shifting
                deathVisual.SetPositionAndRotation(
                    view.position + view.right * ClingViewOffset.x + view.up * (ClingViewOffset.y + 0.01f * shake) + view.forward * ClingViewOffset.z,
                    view.rotation * Quaternion.Euler(ClingViewPitch + 4f * shake, 0f, 3f * shake) * restRotation);
            }
        }

        private void LateUpdate()
        {
            UpdateClingVisual();
            if (!IsServer || !IsSpawned || Kind != CreatureKind.ClockSpider || surface != Surface.Ceiling) return;
            if (Mode.Value != CreatureMode.Active || !agent.enabled) return;
            ServerFollowCeiling();
        }

        // Host: hang from the ceiling over the agent's shadow, facing where it goes, tilted with the ceiling.
        private void ServerFollowCeiling()
        {
            var dt = Time.deltaTime;
            var shadow = agent.nextPosition;
            var velocity = Flat(agent.velocity);
            var heading = velocity.sqrMagnitude > 0.04f ? velocity.normalized : Flat(transform.forward);
            heading = heading.sqrMagnitude > 0.01f ? heading.normalized : Vector3.forward;
            if (velocity.sqrMagnitude > 0.04f && TryHeaderRoute(heading)) return;
            if (!CeilingAt(shadow, out var here)) { ServerStartFall(null); return; }
            var ahead = CeilingAt(shadow + heading * LookAhead, out var aheadY) ? aheadY : here;
            ceilingY = Mathf.MoveTowards(ceilingY, Mathf.Min(here, ahead), 4f * dt);
            var room = Vector3.zero;
            var sideways = Vector3.Cross(Vector3.up, heading);
            for (var s = -1; s <= 1; s += 2)
                if (SolidRay(new Vector3(shadow.x, ceilingY - 0.45f, shadow.z), sideways * s, SideRoom, out var wall) && !IsDoor(wall.collider))
                    room -= sideways * (s * (SideRoom - wall.distance));
            ceilingNudge = Vector3.Lerp(ceilingNudge, room, 1f - Mathf.Exp(-5f * dt));
            transform.position = new Vector3(shadow.x, ceilingY, shadow.z) + ceilingNudge;
            // tilt along the slope (creeping down to a lintel and back up)
            var slope = Mathf.Clamp((ahead - here) / LookAhead, -1.5f, 1.5f);
            var tangent = (heading + Vector3.up * slope).normalized;
            var right = Vector3.Cross(Vector3.up, heading).normalized;
            var normal = Vector3.Cross(tangent, right).normalized;
            if (normal.y > 0f) normal = -normal; // hanging: its feet point up into the ceiling
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(tangent, normal), 1f - Mathf.Exp(-10f * dt));
        }

        // Host: the underside of the ceiling (or lintel, or pipe) above this floor point, near the height it
        // hangs at (lamps hanging lower are not ceilings).
        private bool CeilingAt(Vector3 floorPoint, out float y)
        {
            y = 0f;
            var from = new Vector3(floorPoint.x, ceilingY - 1f, floorPoint.z);
            if (!SolidRay(from, Vector3.up, 2.5f, out var hit) || hit.normal.y > -0.5f) return false;
            y = hit.point.y;
            return true;
        }

        // ---------- the drop ----------

        private void ServerStartPounce(PlayerHealth who)
        {
            HaltAgent();
            surface = Surface.Windup;
            dropTarget = who;
            pounceAt = Time.time + DropWindup;
            PounceFxRpc();
        }

        private void ServerTickWindup()
        {
            if (dropTarget != null)
            {
                var direction = Flat(dropTarget.transform.position - transform.position);
                if (direction.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction, transform.up), 240f * Time.deltaTime);
            }
            if (Time.time < pounceAt) return;
            var valid = dropTarget != null && dropTarget.IsSpawned && !dropTarget.IsDead.Value
                && Flat(dropTarget.transform.position - transform.position).magnitude < DropRange + 1.5f;
            if (valid) ServerStartFall(dropTarget);
            else { surface = Surface.Ceiling; dropTarget = null; nextLunge = Time.time + 1f; }
        }

        // Host: let go. aim: the player it drops onto (null: just falls, e.g. stunned or out of ceiling).
        private void ServerStartFall(PlayerHealth aim)
        {
            if (agent.enabled) HaltAgent();
            var position = transform.position;
            fallFloorY = agent.enabled ? agent.nextPosition.y : homePosition.y;
            if (SolidRay(position + Vector3.down * 0.3f, Vector3.down, 10f, out var floor)) fallFloorY = Mathf.Max(fallFloorY, floor.point.y);
            if (fallFloorY > position.y) fallFloorY = position.y;
            fallVelocity = Vector3.zero;
            dropTarget = aim;
            if (aim != null)
            {
                var fallTime = Mathf.Sqrt(2f * Mathf.Max(0.5f, position.y - fallFloorY) / DropGravity);
                fallVelocity = Vector3.ClampMagnitude(Flat(aim.transform.position - position) / fallTime, DropMaxSideSpeed);
                DropFxRpc();
            }
            routePos.Clear();
            routeUp.Clear();
            headerStay = -1f;
            if (aim == null) FallFxRpc();
            surface = Surface.Falling;
            ceilingChaseSince = -1f;
        }

        private void ServerTickFall()
        {
            var dt = Time.deltaTime;
            var aim = dropTarget != null && dropTarget.IsSpawned && !dropTarget.IsDead.Value ? dropTarget : null;
            if (aim != null)
            {
                // a little steering toward where they are now (they still get to dodge)
                var wanted = Vector3.ClampMagnitude(Flat(aim.transform.position - transform.position) * 3f, DropMaxSideSpeed);
                var side = Vector3.MoveTowards(Flat(fallVelocity), wanted, 8f * dt);
                fallVelocity = new Vector3(side.x, fallVelocity.y, side.z);
            }
            fallVelocity.y -= DropGravity * dt;
            var position = transform.position + fallVelocity * dt;
            var face = Flat(fallVelocity).sqrMagnitude > 0.05f ? Flat(fallVelocity).normalized : Flat(transform.forward);
            if (face.sqrMagnitude < 0.01f) face = Vector3.forward;
            // flips over in the air to land on its feet
            transform.SetPositionAndRotation(position,
                Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), 620f * dt));
            if (aim != null && Mode.Value == CreatureMode.Active && Vector3.Distance(position, aim.transform.position) < DropLatchReach)
            {
                ServerLatch(aim);
                return;
            }
            if (position.y <= fallFloorY) ServerLand(aim != null);
        }

        private void ServerLand(bool missed)
        {
            var spot = new Vector3(transform.position.x, fallFloorY, transform.position.z);
            var face = Flat(transform.forward);
            surface = Surface.Floor;
            dropTarget = null;
            transform.rotation = Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : Vector3.forward);
            if (Mode.Value == CreatureMode.Dead || !agent.enabled) { transform.position = spot; return; }
            if (!NavMesh.SamplePosition(spot, out var hit, 3f, NavMesh.AllAreas)) hit.position = homePosition;
            agent.updatePosition = true;
            agent.updateRotation = true;
            transform.position = hit.position;
            agent.Warp(hit.position);
            if (sync != null && sync.CanCommitToTransform && (hit.position - spot).sqrMagnitude > 1f)
                sync.Teleport(hit.position, transform.rotation, transform.localScale);
            LandFxRpc(missed);
            nextSurfaceChange = Time.time + Random.Range(FloorStayMin, FloorStayMax);
            nextLunge = Time.time + 1.5f;
            nextAttack = Time.time + AttackCooldown;
            nextRepath = 0f;
            if (missed && Mode.Value == CreatureMode.Active) ServerStun(LandStun);
        }

        // ---------- physics helpers ----------

        private bool IsSolid(Collider c) =>
            c != null && !c.isTrigger && !c.transform.IsChildOf(transform)
            && c.GetComponentInParent<PlayerHealth>() == null && c.GetComponentInParent<TempMonster>() == null
            && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic);

        private static bool IsDoor(Collider c) =>
            c.GetComponentInParent<SwingDoor>() != null || c.GetComponentInParent<PoweredDoor>() != null;

        // Nearest solid hit, ignoring itself, players, creatures and loose objects.
        private bool SolidRay(Vector3 origin, Vector3 direction, float distance, out RaycastHit best)
        {
            best = default;
            var found = false;
            var nearest = float.MaxValue;
            var count = Physics.RaycastNonAlloc(origin, direction, ClimbHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var h = ClimbHits[i];
                if (h.distance >= nearest || !IsSolid(h.collider)) continue;
                nearest = h.distance;
                best = h;
                found = true;
            }
            return found;
        }

        private static readonly Collider[] Near = new Collider[24];

        private bool Crowded(Vector3 at, float radius)
        {
            var count = Physics.OverlapSphereNonAlloc(at, radius, Near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (IsSolid(Near[i])) return true;
            return false;
        }

        private bool ClearLine(Vector3 from, Vector3 to)
        {
            var offset = to - from;
            return !SolidRay(from, offset.normalized, offset.magnitude, out _);
        }

        // Where the creature's battery should drop: on the floor under it, even when it dies up on the ceiling.
        private Vector3 FloorUnder(Vector3 position)
        {
            if (!OffFloor) return position;
            if (SolidRay(position + Vector3.down * 0.3f, Vector3.down, 10f, out var floor)) return floor.point + Vector3.up * 0.05f;
            return agent.enabled ? agent.nextPosition : position;
        }

        // ---------- effects (every peer) ----------

        // Goes still: the ticking stops, a dry creak overhead.
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void PounceFxRpc()
        {
            silentUntil = Time.time + DropWindup + 0.6f;
            ProtoAudio.PlayPitched(ProtoSound.StingerScrape, transform.position, 0.55f, 1.35f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void FallFxRpc() => dropVisualUntil = Time.time + 0.6f;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void DropFxRpc()
        {
            dropVisualUntil = Time.time + 0.6f;
            ProtoAudio.Play(ProtoSound.MonsterLunge, transform.position, 0.9f);
            var rig = GetComponentInChildren<RigAnimator>();
            if (rig != null) rig.PlayOnce(rig.AttackState, 0.8f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void LandFxRpc(bool missed)
        {
            ProtoAudio.Play(ProtoSound.Land, transform.position, missed ? 0.9f : 0.6f);
            if (missed) ProtoAudio.PlayPitched(ProtoSound.Alarm, transform.position + Vector3.up * 0.5f, 0.25f, 1.6f); // a dazed ding
        }
    }
}
