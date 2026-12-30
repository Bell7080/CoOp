using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Door leaves and bodies (2026-12-29, 우성: the doors felt wrong and people got stuck in them).
    // A leaf and a body never share a place: seen from above a leaf is a line from its hinge and a body a circle, so there
    // is an exact angle at which they touch. Somebody walking into a leaf turns it just ahead of them; a leaf that swings,
    // is pulled or shuts by itself stops against whoever stands in its way. The host does this for everybody; every owner
    // also does it for their own body on the leaf they see, so a door gives way at once however slow the connection is.
    // A tap opens a door away from you or shuts it; a leaf that comes back to its frame stays there; one left almost shut
    // shuts; one left open across a narrow passage shuts by itself when nobody is about.
    public sealed partial class SwingDoor
    {
        public const float TapSeconds = 0.25f;      // held no longer than this: a tap
        public const float TapAngle = 95f;
        public const float MoveSpeed = 230f;        // degrees per second, moving by itself
        public const float CloserSpeed = 80f;
        public const float AjarBelow = 14f;         // left this little open it shuts
        public const float NarrowGap = 1.3f;        // less than this left past the end of an open leaf: a narrow passage
        public const float CloserAfter = 2.5f;      // ...where it shuts by itself after this long with nobody near
        public const float SlideSpeed = 1.8f;       // walking against a leaf at its stop: round its end
        public const float TurnLimit = 600f;        // no leaf is turned out of the way faster than this
        // Pushed only at the skin a leaf filled the whole view for a third of a second (its face 15 cm from the eyes), so
        // it opens this much ahead of somebody who walks at it. Passing by it, or a wardrobe: only when touched.
        public const float LeadRoom = 0.8f;
        public const float LeadLimit = 480f;
        private const float HalfThick = 0.045f; // (half the board and most of a handle)
        private const float Skin = 0.03f;           // what the movement capsule keeps from things
        private const float WardrobeGive = 0.12f;   // shutting yourself in: the leaves press you back this much

        // Host, per leaf.
        private readonly float[] goal = { float.NaN, float.NaN };
        private readonly float[] goalSpeed = new float[2];
        private readonly float[] quietFor = new float[2];
        private readonly bool[] wasHeld = new bool[2], swept = new bool[2];
        private readonly int[] grabbedOn = new int[2];  // the side a leaf was open on when a nose took it, 0: shut
        private readonly int[] narrow = new int[4];  // leaf * 2 + (open towards + ? 1 : 0): 0 not looked yet, 1 narrow, 2 not

        // Host: move a leaf there by itself (it still stops for bodies, and a nose or a push takes it over).
        private void ServerMoveTo(int part, float angle, float speed = MoveSpeed)
        {
            if (part >= Parts.Length) return;
            goal[part] = angle;
            goalSpeed[part] = speed;
            quietFor[part] = 0f;
        }

        protected override bool LatchesByItself => false;
        protected override bool TapWorks => true;
        protected override float Grip => 2.2f;

        protected override void ServerReleased(PlayerInteractor who, int part, float seconds)
        {
            if (seconds > TapSeconds || Locked || ShutTo(who.transform.position)) return;
            var open = Mathf.Abs(Position(part)) > AjarBelow || grabbedOn[part] != 0;
            var away = OneWay || Vector3.Dot(who.transform.position - transform.position, transform.forward) <= 0f ? 1f : -1f;
            for (var i = 0; i < Parts.Length; i++)
                if (!ServerFollows(i)) ServerMoveTo(i, open ? 0f : Mathf.Sign(OpenAngle(i == 0 ? SideA : SideB, away)) * TapAngle);
        }

        protected override void ServerSettle(int part, float before, ref float q, ref float speed, bool held)
        {
            var dt = Time.fixedDeltaTime;
            if (held && !wasHeld[part]) grabbedOn[part] = Mathf.Abs(before) > 4f ? (int)Mathf.Sign(before) : 0;
            wasHeld[part] = held;
            if (held) goal[part] = float.NaN;

            // by itself: eases in and out, at one speed in between
            if (!float.IsNaN(goal[part]))
            {
                var left = goal[part] - before;
                var want = Mathf.Clamp(left * 7f, -goalSpeed[part], goalSpeed[part]);
                speed = Mathf.MoveTowards(speed, want, 1400f * dt);
                q = before + speed * dt;
                if (Mathf.Abs(left) < 0.8f && Mathf.Abs(speed) < 30f)
                {
                    q = goal[part];
                    speed = 0f;
                    if (q == 0f && before != 0f) LatchFxRpc(part);
                    goal[part] = float.NaN;
                }
            }
            else if (!held && Mathf.Abs(speed) < 260f)
            {
                // the last bit before its stop is damped: only a door that is really thrown bangs
                var room = speed > 0f ? Parts[part].Max - q : q - Parts[part].Min;
                if (room < 18f && Mathf.Abs(before) > 40f) speed *= Mathf.Exp(-9f * dt);
            }

            // back in its frame it stays: it does not swing on through to the other side
            var pushed = Bodies(part, before, ref q, ref speed, held);
            if (!pushed && (held ? grabbedOn[part] != 0 && q * grabbedOn[part] <= 0f : before > 0f && q <= 0f || before < 0f && q >= 0f))
            {
                q = 0f;
                if (before != 0f) HitFrame(part, held);
                speed = 0f;
                if (goal[part] != 0f) goal[part] = float.NaN;
            }

            if (pushed || held || q == 0f || !float.IsNaN(goal[part]) || Mathf.Abs(speed) > 12f) { quietFor[part] = 0f; return; }
            quietFor[part] += dt;
            if (quietFor[part] > 0.35f && Mathf.Abs(q) < AjarBelow) ServerMoveTo(part, 0f, CloserSpeed);
            else if (quietFor[part] > CloserAfter && !IsWardrobe && Narrow(part, q))
            {
                quietFor[part] = 0f; // (look again later)
                if (!SomebodyNear(1.5f)) ServerMoveTo(part, 0f, CloserSpeed);
            }
        }

        private void HitFrame(int part, bool held)
        {
            if (Mathf.Abs(Speed(part)) * LeafWidth * Mathf.Deg2Rad >= SlamSpeed && !held) HitStop(part, true);
            else LatchFxRpc(part);
        }

        // Is there little room left past the end of this leaf when it stands open on this side?
        private bool Narrow(int part, float q)
        {
            var slot = part * 2 + (q > 0f ? 1 : 0);
            if (narrow[slot] == 0)
            {
                var leaf = part == 0 ? LeafA : LeafB;
                var way = Quaternion.AngleAxis(Mathf.Sign(q) * 90f, Vector3.up) * Along0(part);
                var from = leaf.position + Vector3.up * 1f + way * (LeafWidth + 0.05f);
                narrow[slot] = 2;
                foreach (var hit in Physics.RaycastAll(from, way, NarrowGap, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (hit.collider.attachedRigidbody == null && hit.collider.GetComponentInParent<PlayerHealth>() == null
                        && hit.collider.GetComponentInParent<TempMonster>() == null && hit.collider.GetComponentInParent<DragOpenable>() == null) narrow[slot] = 1;
            }
            return narrow[slot] == 1;
        }

        // ---------- where a leaf and a body touch ----------

        private Vector3 Along0(int part) => transform.rotation * new Vector3(-(part == 0 ? SideA : SideB), 0f, 0f); // hinge -> free end, shut

        // Seen from the hinge a body of this radius fills the angles at - half .. at + half.
        private bool Touches(int part, Vector3 body, float radius, out float at, out float half)
        {
            at = half = 0f;
            var leaf = part == 0 ? LeafA : LeafB;
            if (leaf == null) return false;
            var r = body - leaf.position;
            if (r.y < -0.6f || r.y > 3f) return false; // another floor
            r.y = 0f;
            radius += HalfThick;
            var far = r.magnitude;
            var length = LeafWidth - 0.02f;
            if (far >= length + radius || far < 0.05f) return false;
            radius = Mathf.Min(radius, far * 0.985f); // (right beside the hinge: the leaf stands almost square to them)
            at = Vector3.SignedAngle(Along0(part), r, Vector3.up);
            var tangent = Mathf.Sqrt(far * far - radius * radius);
            half = Mathf.Rad2Deg * (tangent <= length ? Mathf.Asin(radius / far)
                : Mathf.Acos(Mathf.Clamp((far * far + length * length - radius * radius) / (2f * far * length), -1f, 1f)));
            return true;
        }

        // How fast something goes at this leaf's face (m/s), from the side it is on.
        private float Into(int part, float q, float side, Vector3 velocity)
        {
            var along = Quaternion.AngleAxis(q, Vector3.up) * Along0(part);
            return Vector3.Dot(velocity, Vector3.Cross(Vector3.up, along)) * side;
        }

        // Square to the leaf, towards the side this place is on.
        private Vector3 AwayFrom(int part, float q, Vector3 at)
        {
            var normal = Vector3.Cross(Vector3.up, Quaternion.AngleAxis(q, Vector3.up) * Along0(part));
            return Vector3.Dot(at - (part == 0 ? LeafA : LeafB).position, normal) >= 0f ? normal : -normal;
        }

        // Keep a leaf out of one body: going from `before` to `q`, on the side of the body it is on.
        private bool KeepOut(int part, Vector3 body, float radius, float before, ref float q, out float side)
        {
            side = 0f;
            if (!Touches(part, body, radius, out var at, out var half)) return false;
            var off = Mathf.DeltaAngle(at, before);
            side = off >= 0f ? 1f : -1f;
            var edge = before - off + side * half;     // (the same turn as `before`)
            if (side > 0f ? q >= edge : q <= edge) return false;
            q = edge;
            return true;
        }

        // The leaf ahead of a walker: `q` as far on as they need it to see past it. Never through its stops.
        private void Lead(int part, Vector3 body, float radius, float before, float into, Vector3 velocity, float dt, ref float q)
        {
            if (into < 0.25f || part >= Parts.Length || !GoesThrough(body, velocity)) return;
            var far = before;
            if (!KeepOut(part, body, radius + LeadRoom * Mathf.Clamp01(into / 0.6f), before, ref far, out var side)) return;
            far = Mathf.Clamp(Mathf.MoveTowards(before, far, LeadLimit * dt), Parts[part].Min, Parts[part].Max);
            if ((far - q) * side > 0f) q = far;
        }

        // Does this way lead through the opening (not along the wall, not past it)?
        private bool GoesThrough(Vector3 body, Vector3 velocity)
        {
            if (IsWardrobe) return false;
            var at = transform.InverseTransformPoint(body);
            var way = transform.InverseTransformDirection(velocity);
            if (Mathf.Abs(way.z) < 0.35f * new Vector2(way.x, way.z).magnitude || Mathf.Abs(way.z) < 0.1f || Mathf.Abs(at.z) > 1.6f) return false;
            var x = at.x - way.x * at.z / way.z;  // where the way crosses the doorway
            var a = LeafA.localPosition.x;
            var b = LeafB != null ? LeafB.localPosition.x : a - SideA * LeafWidth;
            return x > Mathf.Min(a, b) - 0.1f && x < Mathf.Max(a, b) + 0.1f;
        }

        // Host. True: somebody is walking it out of their way.
        private bool Bodies(int part, float before, ref float q, ref float speed, bool held)
        {
            var pushed = false;
            var turned = false;
            var fastest = 0f;
            var result = q;
            void One(int leaf, float sign, Vector3 at, float radius, Vector3 velocity, UnityEngine.AI.NavMeshAgent creature)
            {
                var mine = result * sign;
                var r = radius;
                Touches(leaf, at, r, out var where, out _);
                var into = Into(leaf, before * sign, Mathf.DeltaAngle(where, before * sign) >= 0f ? 1f : -1f, velocity);
                var walking = into > 0.25f;
                if (IsWardrobe && !walking && Contains(at)) r -= WardrobeGive;
                if (walking) r += 0.01f + into * Time.fixedDeltaTime;
                var kept = KeepOut(leaf, at, r, before * sign, ref mine, out _);
                var bare = mine;
                Lead(leaf, at, radius, before * sign, into, velocity, Time.fixedDeltaTime, ref mine);
                if (!kept && mine == bare) return;
                result = mine * sign;
                // a creature against a leaf at its stop goes round its end too (its path does not know about open leaves)
                if (creature != null && leaf == part && velocity.sqrMagnitude > 0.1f && (mine > Parts[part].Max + 0.5f || mine < Parts[part].Min - 0.5f) && creature.isOnNavMesh)
                {
                    var along = Quaternion.AngleAxis(before, Vector3.up) * Along0(part);
                    creature.Move((into > 0.3f ? along : AwayFrom(part, before, at)) * SlideSpeed * Time.fixedDeltaTime);
                }
                turned = true;
                if (!walking) return;
                pushed = true;
                fastest = Mathf.Max(fastest, creature != null ? 380f : into > FirstPersonController.WalkSpeed * 1.15f ? 270f : into > 1.2f ? 120f : 45f);
            }
            void All(int leaf, float sign)
            {
                foreach (var p in PlayerHealth.All)
                    if (p != null && p.IsSpawned && !p.IsDead.Value && !ShutTo(p.transform.position) && p.TryGetComponent<PlayerInteractor>(out var hand) && p.TryGetComponent<CharacterController>(out var body))
                        One(leaf, sign, p.transform.position, body.radius, hand.MotionVelocity, null);
                foreach (var m in TempMonster.All)
                    if (m != null && m.IsSpawned && !m.Slipping.Value && m.Mode.Value != CreatureMode.Latched // (cloth through the gap; clinging to somebody)
                        && m.TryGetComponent<UnityEngine.AI.NavMeshAgent>(out var agent))
                        One(leaf, sign, m.transform.position, Mathf.Clamp(agent.radius, 0.2f, 0.45f), agent.velocity, agent);
            }
            All(part, 1f);
            if (LeavesTogether && LeafB != null) All(1 - part, -1f); // (the other leaf goes the opposite way)
            if (!turned) return false;
            // no snapping: a body that appears in a leaf (a teleport) turns it quickly, not at once
            q = Mathf.MoveTowards(before, result, TurnLimit * Time.fixedDeltaTime);
            q = Mathf.Clamp(q, Parts[part].Min, Parts[part].Max);
            if (pushed)
            {
                speed = Mathf.Clamp((q - before) / Time.fixedDeltaTime * 1.1f, -fastest, fastest); // it swings on a little ahead of them
                goal[part] = float.NaN;
            }
            else
            {
                speed = 0f;                            // it came to rest against somebody
                if (!float.IsNaN(goal[part]) && goal[part] != 0f) goal[part] = float.NaN;
            }
            return pushed;
        }

        // Every peer: the leaf this player sees gives way to their own body in the same frame.
        protected override float ShownAt(int part, float before, float next)
        {
            var local = FirstPersonController.Local;
            if (local == null || !IsSpawned || Locked || part > 1 || ShutTo(local.transform.position)) return next;
            var at = local.transform.position;
            if ((at - transform.position).sqrMagnitude > 9f || !local.TryGetComponent<CharacterController>(out var body) || !body.enabled) return next;
            if (!Touches(part, at, body.radius + 0.2f + LeadRoom, out var where, out _)) return next;
            var side = Mathf.DeltaAngle(where, before) >= 0f ? 1f : -1f;
            var into = Into(part, before, side, local.Wish);
            var radius = body.radius;
            var walking = Mathf.Clamp01(into / 0.6f);  // (faded in: a margin that comes and goes made the leaf shiver)
            if (walking > 0f) radius += walking * (Skin + 0.02f + into * Time.deltaTime * 2f);
            else if (IsWardrobe && Contains(at)) radius -= WardrobeGive;
            var rounding = false;
            var q = next;
            // while they are on their way past it, it does not come back at them (the host's leaf is a moment behind)
            if (local.Wish.sqrMagnitude > 0.1f && (next - before) * side < 0f && KeepOut(part, at, body.radius + 0.12f, before + side * 0.01f, ref q, out _)) q = before;
            else q = next;
            if (KeepOut(part, at, radius, before, ref q, out side))
            {
                q = Mathf.MoveTowards(before, q, TurnLimit * Time.deltaTime);
                var free = Mathf.Clamp(q, Parts[part].Min, Parts[part].Max);
                // open as far as it goes and still in the way: slip round its end instead of standing there
                var along = Quaternion.AngleAxis(free, Vector3.up) * Along0(part);
                var steep = into / Mathf.Max(0.01f, local.Wish.magnitude);
                var nearEnd = Vector3.Dot(at - (part == 0 ? LeafA : LeafB).position, along) > LeafWidth - 0.35f;
                if (free != q && into > 0.3f && (steep > 0.6f || nearEnd && steep > 0.3f))
                {
                    // (close to the end even somebody who walks slanting inwards gets round it)
                    var inward = nearEnd ? Mathf.Max(0f, -Vector3.Dot(local.Wish, along)) : 0f;
                    local.SlideAlongDoor(along * (Mathf.Min(SlideSpeed, into) + inward));
                    rounding = true;
                }
                q = free;
            }
            Lead(part, at, body.radius, before, into, local.Wish, Time.deltaTime, ref q);
            q = Mathf.MoveTowards(before, q, TurnLimit * Time.deltaTime); // (also when the host's leaf went another way for a moment)
            // walking straight at the end of a leaf, which cannot turn out of the way: round it
            var end = (part == 0 ? LeafA : LeafB).position + Quaternion.AngleAxis(q, Vector3.up) * Along0(part) * LeafWidth - at;
            end.y = 0f;
            var wish = local.Wish.magnitude;
            if (!rounding && wish > 0.3f && into < 0.6f * wish && end.magnitude < body.radius + HalfThick + 0.08f && Vector3.Dot(local.Wish, end.normalized) > 0.6f * wish)
                local.SlideAlongDoor(AwayFrom(part, q, at) * Mathf.Min(SlideSpeed, wish));
            swept[part] = Mathf.Abs(q - before) > 0.01f;
            return q;
        }

        // The movement capsule must meet the leaf where it is now, not where it was at the last physics step.
        protected override void Update()
        {
            swept[0] = swept[1] = false;
            base.Update();
            if (swept[0] || swept[1]) Physics.SyncTransforms();
        }
    }
}
