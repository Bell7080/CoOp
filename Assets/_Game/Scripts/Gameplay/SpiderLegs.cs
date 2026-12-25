using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The clock spider's body and legs while it is off the floor (every peer, presentation only).
    //
    // Tilting the whole walk clip onto a wall left it standing on stilts, its feet sliding and, at a corner,
    // poking through the next surface. Here each foot is planted on the real wall, floor or ceiling under it and
    // stays there until the body has moved on, then steps (diagonal pairs), so at a corner the front feet
    // already hold the next surface while the back ones still push off the last. The body drops close to the
    // surface and the clock leans back until its dial lies along it, grinning out into the room.
    // On someone's head (TempMonster.ClingFrame) the feet grip round an invisible skull under the clock: one leg
    // at a time lets go, reaches a little further round and grips again, faster once the alarm is loud, while
    // the clock rattles. The skull sits under the clock wherever it is drawn, so the same grip shows on the
    // victim's head for everyone else and over the top of the victim's own view.
    // On the floor too: the walk clip's feet skated and its body bobbed out of step, so the same planted feet
    // walk it everywhere (diagonal pairs, longer strides on the floor, the body dipping as each pair lands).
    // It only looks at the replicated transform, so nothing has to be sent.
    [DefaultExecutionOrder(200)] // after TempMonster has hung it from the ceiling this frame
    public sealed class SpiderLegs : MonoBehaviour
    {
        public const float Lean = 58f;           // degrees the clock lies back
        public const float Drop = 0.12f;         // body closer to the surface
        public const float Shift = 0.02f;        // ...and forward, over its feet again
        public const float StepAt = 0.24f;       // a foot this far from where it should be steps
        public const float StepLift = 0.13f;
        public const float Crouch = 0.09f;       // the body lower than modelled while it walks (model metres)
        public const float Reach = 0.55f;        // how far past the foot plane a surface is looked for

        private sealed class Leg
        {
            public Transform Upper, Lower, Meta, Tarsus; // femur, tibia, metatarsus, tarsus (hip, knee, mid, ankle joints)
            public Vector3 TipLocal, Home;           // TipLocal: the claw in the tarsus bone's space
            public Vector3 FootNormal;               // the surface under the planted claw (for the ankle)
            public float Delay;                      // a pair's back leg lifts a moment after its front one
            public Vector3 RestKnee;
            public int Steps;                        // (debugging: how often it has stepped)                 // in the body's space: which way the knee juts out as modelled
            public int Group;
            public Vector3 Foot, Normal, From, To, ToNormal;
            public float Step = 1f;              // 1 = planted
            public Vector3 Grip, GripFrom, GripTo; // clinging: foot in the cling frame's space
            public float GripStep = 1f;
        }

        // Clinging to a head (in the cling frame, world metres)
        public const float GripDown = 0.75f;     // how far down the skull the feet reach (direction, y against the leg's outward reach)
        public const float GripLift = 0.05f;
        public const float LegThickness = 0.04f;  // the shins are drawn this thick: knees and shins stay this far off the scalp
        public const float ClawGap = 0f;          // ...but the pointed claw sits right on it
        private static readonly Vector3 ClingPole = new(1.1f, 0.35f, 0f); // knees out to the side and a little up (outward, up)
        private static readonly Vector3 DefaultPole = new(0.5f, 1f, 0f);  // walking: knees high over the feet, a little out
        public const float GripSeconds = 0.13f;
        private static readonly int[] GripOrder = { 0, 2, 1, 3 }; // round the head: front left, front right, back right, back left
        private int gripNext;
        private float nextGrip;
        private bool clinging;

        // Tips in the model's own space (cfg_clockspider.py's LEGS, x left -> Unity -x), and where the feet go.
        private static readonly (string name, Vector3 tip, Vector3 home, int group)[] Setup =
        {
            ("L0", new Vector3(0.49f, 0f, 0.31f), new Vector3(0.70f, 0f, 0.60f), 0),
            ("R1", new Vector3(-0.34f, 0.155f, -0.33f), new Vector3(-0.62f, 0f, -0.66f), 0),
            ("R0", new Vector3(-0.485f, 0f, 0.305f), new Vector3(-0.70f, 0f, 0.60f), 1),
            ("L1", new Vector3(0.425f, 0.075f, -0.23f), new Vector3(0.62f, 0f, -0.66f), 1),
        };
        private const float ModelScale = 1.4f;

        private readonly Leg[] legs = new Leg[4];
        private TempMonster monster;
        private Transform bodyBone, modelRoot;
        private CapsuleCollider capsule;
        private float capsuleRadius, capsuleHeight;
        private Vector3 capsuleCenter;
        private bool low;
        private bool ready;
        private float weight, lean, bob;
        private Vector3 last, velocity;
        private static readonly RaycastHit[] Hits = new RaycastHit[128];

        public float Weight => weight;

        // (debugging) per leg: steps taken, reach, how far the claw is from the hip and from where it should be
        public string Describe()
        {
            if (!ready) return "not ready";
            var sb = new System.Text.StringBuilder();
            foreach (var leg in legs)
            {
                var home = Ground(leg.Home, out _);
                sb.Append($"[{leg.Upper.name.Substring(5)} steps {leg.Steps} reach {LegReach(leg):0.00} hip-foot {Vector3.Distance(leg.Upper.position, leg.Foot):0.00} hip-claw {Vector3.Distance(leg.Upper.position, Claw(leg)):0.00} off {Vector3.Distance(leg.Foot, home):0.00} step {leg.Step:0.00}] ");
            }
            return sb.ToString();
        }

        private void Start()
        {
            monster = GetComponent<TempMonster>();
            var skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (monster == null || skin == null) return;
            var bones = skin.bones;
            Transform Bone(string n) { foreach (var b in bones) if (b != null && b.name == n) return b; return null; }
            bodyBone = Bone("Body");
            if (bodyBone == null) return;
            modelRoot = GetComponentInChildren<Animator>(true).transform;
            // Bind pose: a point in mesh space as the bone holds it.
            var binds = skin.sharedMesh.bindposes;
            for (var i = 0; i < 4; i++)
            {
                var s = Setup[i];
                var leg = new Leg { Upper = Bone("Upper" + s.name), Lower = Bone("Lower" + s.name), Meta = Bone("Meta" + s.name), Tarsus = Bone("Foot" + s.name), Home = s.home, Group = s.group };
                if (leg.Upper == null || leg.Lower == null || leg.Meta == null || leg.Tarsus == null) return;
                leg.Delay = s.home.z < 0f ? 0.08f : 0f;
                var tip = s.tip;
                // whichever side of the model this leg's hip is really on
                if (transform.InverseTransformPoint(leg.Upper.position).x * tip.x < 0f) { tip.x = -tip.x; leg.Home.x = -leg.Home.x; }
                leg.TipLocal = BindPoint(skin, System.Array.IndexOf(bones, leg.Tarsus), binds, tip);
                // the knee's side of the hip..claw line in the model's own pose: bending that way keeps the short
                // femur near where it was modelled (bent the other way its root folds into the body and creases)
                var hipNow = leg.Upper.position;
                var line = (leg.Tarsus.TransformPoint(leg.TipLocal) - hipNow).normalized;
                leg.RestKnee = modelRoot.InverseTransformDirection(Vector3.ProjectOnPlane(leg.Lower.position - hipNow, line).normalized);
                legs[i] = leg;
            }
            capsule = GetComponent<CapsuleCollider>();
            if (capsule != null) { capsuleRadius = capsule.radius; capsuleHeight = capsule.height; capsuleCenter = capsule.center; }
            // Where each foot rests: out along its own direction from its hip, as far as the leg comfortably
            // reaches with room for a stride either way (the model's back legs are shorter: a fixed spot left
            // them stretched straight and dragging behind).
            foreach (var leg in legs)
            {
                var hip = transform.InverseTransformPoint(leg.Upper.position) - Vector3.up * Crouch;
                var length = LegReach(leg) / Mathf.Max(transform.lossyScale.y, 0.0001f);
                var flat = new Vector3(leg.Home.x, 0f, leg.Home.z).normalized;
                var comfortable = length * 0.72f;
                var across = Mathf.Sqrt(Mathf.Max(0.01f, comfortable * comfortable - hip.y * hip.y)) - 0.12f;
                leg.Home = new Vector3(hip.x, 0f, hip.z) + flat * Mathf.Max(0.15f, across);
            }
            last = transform.position;
            ready = true;
        }

        // A point of the model (bind pose) in a bone's space.
        private Vector3 BindPoint(SkinnedMeshRenderer skin, int bone, Matrix4x4[] binds, Vector3 tip)
        {
            var model = GetComponentInChildren<Animator>(true).transform;
            var modelPoint = tip * ModelScale;
            // model space -> mesh space (the skin's bind space) -> bone space
            var mesh = skin.transform.worldToLocalMatrix.MultiplyPoint3x4(model.TransformPoint(modelPoint));
            return binds[bone].MultiplyPoint3x4(mesh);
        }

        private void LateUpdate()
        {
            if (!ready || Time.deltaTime <= 0f) return;
            var dt = Time.deltaTime;
            var moved = transform.position - last;
            last = transform.position;
            if (moved.magnitude > 1.5f) moved = Vector3.zero; // teleported
            velocity = Vector3.Lerp(velocity, moved / dt, 1f - Mathf.Exp(-12f * dt));

            var frame = monster.ClingFrame;
            if (frame != null) { Cling(frame, dt); return; }
            if (clinging)
            {
                clinging = false;
                weight = 0f;
                lean = 0f;
            }

            // Off the floor: anything but upright, while it is the one moving itself.
            var active = monster.IsSpawned && monster.Mode.Value == CreatureMode.Active && !monster.Airborne;
            var climbing = active && transform.up.y < 0.985f;
            var before = weight;
            var planted = active;
            weight = Mathf.MoveTowards(weight, planted ? 1f : 0f, dt * (active ? 6f : 12f));
            lean = Mathf.MoveTowards(lean, climbing ? 1f : 0f, dt * (active ? 4f : 12f));
            SetLow(climbing);
            if (weight <= 0f && lean <= 0f) return;

            // before the body moves: where the clip has the feet
            if (before <= 0f)
                foreach (var leg in legs) { leg.Foot = Claw(leg); leg.Normal = transform.up; leg.Step = 1f; }

            var w = Mathf.SmoothStep(0f, 1f, weight);
            var l = Mathf.SmoothStep(0f, 1f, lean);
            bodyBone.position += transform.up * (-Drop * l) + transform.forward * (Shift * l);
            bodyBone.rotation = Quaternion.AngleAxis(-Lean * l, transform.right) * bodyBone.rotation;

            Step(dt, climbing);
            // the body rides on its feet: up a little while a pair swings, down as it lands, leaning into the walk
            var swing = 0f;
            foreach (var leg in legs) if (leg.Step > 0f && leg.Step < 1f) swing = Mathf.Max(swing, Mathf.Sin(leg.Step * Mathf.PI));
            var pace = Mathf.Clamp01(velocity.magnitude / 3f);
            bob = Mathf.Lerp(bob, swing, 1f - Mathf.Exp(-18f * dt));
            // and it walks crouched, its body lower between its knees (so the shorter back legs reach their spots)
            bodyBone.position += transform.up * ((bob * 0.035f - 0.015f) * pace * w - Crouch * transform.lossyScale.y * w * (1f - l));
            var along = Vector3.ProjectOnPlane(velocity, transform.up);
            if (along.sqrMagnitude > 0.01f)
                bodyBone.rotation = Quaternion.AngleAxis(6f * pace * w, Vector3.Cross(transform.up, along.normalized)) * bodyBone.rotation;
            foreach (var leg in legs) Solve(leg, w);
        }

        private void Step(float dt, bool climbing)
        {
            var speed = velocity.magnitude;
            // on the floor: longer, quicker strides that keep up with a chase; on a wall: short careful ones
            // (the same stride for all four: the back legs are shorter, and a longer front stride left them
            // scrambling twice as often, which reads as a limp)
            var stepAt = climbing ? StepAt : 0.2f;
            var seconds = climbing ? Mathf.Clamp(0.22f / Mathf.Max(speed, 0.01f), 0.09f, 0.2f) : Mathf.Clamp(0.28f / Mathf.Max(speed, 0.01f), 0.09f, 0.16f);
            var busy0 = false;
            var busy1 = false;
            foreach (var leg in legs)
                if (leg.Step < 1f) { if (leg.Group == 0) busy0 = true; else busy1 = true; }
            var lead = Vector3.ClampMagnitude(velocity * (climbing ? 0.14f : 0.1f), climbing ? 0.2f : 0.24f);
            foreach (var leg in legs)
            {
                var ground = Ground(leg.Home, out var normal);
                var off = Vector3.Distance(leg.Foot, ground);
                if (leg.Step < 1f)
                {
                    leg.Step = Mathf.Min(1f, leg.Step + dt / seconds);
                    if (leg.Step <= 0f) continue; // (the back leg of a pair waits a beat)
                    // up fast, then a long reach forward and a soft touch-down, like a real leg
                    var s = leg.Step;
                    var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - 0.1f) / 0.85f));
                    var lift = Mathf.Sin(Mathf.PI * Mathf.Pow(s, 0.7f));
                    leg.Foot = Vector3.Lerp(leg.From, leg.To, t) + Vector3.Slerp(leg.Normal, leg.ToNormal, t) * (lift * StepLift);
                    if (leg.Step >= 1f) { leg.Foot = leg.To; leg.Normal = leg.ToNormal; }
                    continue;
                }
                var otherBusy = leg.Group == 0 ? busy1 : busy0;
                // a foot left behind at the end of the leg's reach steps now, whatever the other pair is doing
                // (a leg stretched straight and dragged is what makes it look lame)
                var stretched = Vector3.Distance(leg.Upper.position, leg.Foot) > LegReach(leg) * 0.93f;
                if (!stretched && (off < stepAt || (otherBusy && off < stepAt * 2.2f))) continue;
                leg.From = leg.Foot;
                leg.To = Ground(leg.Home + transform.InverseTransformDirection(lead), out leg.ToNormal);
                leg.Step = stretched ? 0f : -leg.Delay;
                leg.Steps++;
                if (leg.Group == 0) busy0 = true; else busy1 = true;
            }
        }

        // The surface a foot should hold: out from the body along its own plane (a wall in the way: hold that,
        // a bit up it), then down onto the plane, then (past an outside edge) back in under it.
        private Vector3 Ground(Vector3 home, out Vector3 normal)
        {
            var up = transform.up;
            var centre = transform.position + up * 0.3f;
            var flat = new Vector3(home.x, 0f, home.z);
            var outward = transform.TransformDirection(flat.normalized);
            var distance = flat.magnitude;
            if (Cast(centre, outward, distance, out var side))
            {
                var climb = Vector3.ProjectOnPlane(up, side.normal).normalized * Mathf.Min(0.3f, (distance - side.distance) * 0.8f);
                if (Cast(side.point + side.normal * 0.15f + climb, -side.normal, 0.3f, out var higher)) side = higher;
                normal = side.normal;
                return side.point;
            }
            var over = centre + outward * distance;
            if (Cast(over, -up, 0.3f + Reach, out var under)) { normal = under.normal; return under.point; }
            var beyond = over - up * 0.5f;
            if (Cast(beyond, -outward, distance, out var edge))
            {
                // hooked over the very edge (further round it and the leg would cut through the corner)
                normal = (up + edge.normal).normalized;
                return edge.point + up * Vector3.Dot(transform.position - edge.point, up) + normal * 0.01f;
            }
            normal = up;
            return transform.position + outward * distance;
        }

        private bool Cast(Vector3 from, Vector3 direction, float distance, out RaycastHit best)
        {
            best = default;
            var nearest = float.MaxValue;
            var count = Physics.RaycastNonAlloc(from, direction, Hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var h = Hits[i];
                if (h.distance >= nearest || h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;
                if (h.collider.GetComponentInParent<PlayerHealth>() != null || h.collider.GetComponentInParent<TempMonster>() != null) continue;
                // (doors swing away under it)
                if (h.collider.GetComponentInParent<SwingDoor>() != null || h.collider.GetComponentInParent<PoweredDoor>() != null) continue;
                nearest = h.distance;
                best = h;
            }
            return nearest < float.MaxValue;
        }

        // The long shin cannot fold up close to the hip: rather than poking through the surface it slides its foot
        // along it, just out of (or back into) reach.
        private Vector3 Reachable(Leg leg, Vector3 hip, float min, float max)
        {
            var normal = leg.Step < 1f ? Vector3.Slerp(leg.Normal, leg.ToNormal, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(leg.Step))) : leg.Normal;
            var foot = leg.Foot;
            // something solid in between (the edge it has just gone round): hold on there instead of through it
            var to = foot - hip;
            if (Cast(hip, to.normalized, to.magnitude - 0.04f, out var between)) { foot = between.point; normal = between.normal; }
            var distance = Vector3.Distance(hip, foot);
            if (distance >= min && distance <= max) return foot;
            var height = Vector3.Dot(hip - foot, normal);
            var below = hip - normal * height;
            var wanted = distance < min ? min : max;
            if (wanted <= Mathf.Abs(height)) return foot;
            var outward = Vector3.ProjectOnPlane(foot - below, normal);
            if (outward.sqrMagnitude < 0.0025f || distance < min)
                outward = outward.normalized * 0.5f + Vector3.ProjectOnPlane(transform.TransformDirection(new Vector3(leg.Home.x, 0f, leg.Home.z)).normalized + transform.up * 0.8f, normal);
            return below + outward.normalized * Mathf.Sqrt(wanted * wanted - height * height);
        }

        // ---------- clinging to a head ----------

        private void Cling(Transform frame, float dt)
        {
            SetLow(false);
            var up = frame.up;
            if (!clinging)
            {
                clinging = true;
                weight = 1f;
                foreach (var leg in legs) { leg.Grip = frame.InverseTransformPoint(GripPoint(frame, leg, 0f, out _)); leg.GripStep = 1f; }
                nextGrip = Time.time + 0.15f;
            }
            // one leg at a time lets go and grips again a little further round (faster once it is loud)
            var loud = monster.ClingLoud;
            if (Time.time >= nextGrip)
            {
                nextGrip = Time.time + (loud ? Random.Range(0.1f, 0.2f) : Random.Range(0.22f, 0.42f));
                var leg = legs[GripOrder[gripNext++ % GripOrder.Length]];
                leg.GripFrom = leg.Grip;
                leg.GripTo = frame.InverseTransformPoint(GripPoint(frame, leg, Random.Range(-1f, 1f), out _));
                leg.GripStep = 0f;
            }
            // the clock presses down on the scalp and rattles as it rings
            var rattle = loud ? 1f : 0.4f;
            bodyBone.position -= up * 0.01f;
            bodyBone.rotation = Quaternion.Euler(
                (Mathf.PerlinNoise(Time.time * 37f, 1.3f) - 0.5f) * 7f * rattle, 0f,
                (Mathf.PerlinNoise(2.1f, Time.time * 41f) - 0.5f) * 7f * rattle) * bodyBone.rotation;
            foreach (var leg in legs)
            {
                Vector3 foot;
                if (leg.GripStep < 1f)
                {
                    leg.GripStep = Mathf.Min(1f, leg.GripStep + dt / GripSeconds);
                    var t = Mathf.SmoothStep(0f, 1f, leg.GripStep);
                    foot = frame.TransformPoint(Vector3.Lerp(leg.GripFrom, leg.GripTo, t));
                    foot += Outward(frame, leg) * (Mathf.Sin(leg.GripStep * Mathf.PI) * GripLift); // lifted off the scalp
                    if (leg.GripStep >= 1f) leg.Grip = leg.GripTo;
                }
                else foot = frame.TransformPoint(leg.Grip);
                // a constant tiny kneading of the planted feet
                foot += up * (Mathf.Sin(Time.time * 9f + leg.Group * 2.1f) * 0.003f);
                var normal = up;
                if (monster.HeadCentre(out var centre) && monster.HeadSurface(foot - centre, out _, out var n)) normal = n;
                SolveTo(leg, foot, normal, frame, ClingPole, Vector3.zero, ClingTarsusSlant, ClingShinBow);
                KeepOutOfHead(leg, foot, normal, frame);
            }
        }

        private Vector3 Outward(Transform frame, Leg leg) => frame.TransformDirection(new Vector3(leg.Home.x, 0f, leg.Home.z).normalized);

        // Where a foot grips: out from its hip and as far down the victim's real scalp (TempMonster.HeadSurface) as
        // the leg reaches, a leg's thickness off it. With no head to hold (the victim's own view) a small sphere.
        private Vector3 GripPoint(Transform frame, Leg leg, float wiggle, out Vector3 normal)
        {
            var outward = new Vector3(leg.Home.x, 0f, leg.Home.z).normalized;
            var sideways = Vector3.Cross(Vector3.up, outward);
            if (monster.HeadCentre(out _))
            {
                var hip = leg.Upper.position;
                var reach = LegReach(leg) * 0.94f;
                var best = Vector3.zero;
                normal = frame.up;
                var found = false;
                // from the crown down: the lowest spot still in reach, so the legs wrap as far round as they can
                for (var down = -1.6f; down <= GripDown + 0.001f; down += 0.1f)
                {
                    var l = (outward + sideways * (0.2f * wiggle) + Vector3.down * (down + 0.1f * Mathf.Abs(wiggle))).normalized;
                    if (!monster.HeadSurface(frame.TransformDirection(l), out var point, out var n)) break;
                    point += n * ClawGap;
                    if (Vector3.Distance(hip, point) > reach) break;
                    best = point; normal = n; found = true;
                }
                if (found) return best;
            }
            var local = (outward + sideways * (0.2f * wiggle) + Vector3.down * (GripDown + 0.1f * Mathf.Abs(wiggle))).normalized;
            var direction = frame.TransformDirection(local).normalized;
            const float radius = 0.2f * CoOpHorror.Player.FirstPersonController.BodyScale;
            var skull = frame.position + frame.up * (TempMonster.ClingSink - radius);
            normal = direction;
            return skull + direction * (radius + ClawGap);
        }

        // The scalp is round: wherever a joint or the middle of a segment would sink into the head, solve the leg
        // again with its knee (and the shin's bow) pushed out along the scalp there, until it clears.
        private void KeepOutOfHead(Leg leg, Vector3 foot, Vector3 normal, Transform frame)
        {
            var extra = Vector3.zero;
            for (var pass = 0; pass < 4; pass++)
            {
                var joints = new[] { leg.Upper.position, leg.Lower.position, leg.Meta.position, leg.Tarsus.position };
                var worst = 0f;
                var push = Vector3.zero;
                for (var j = 0; j < 3; j++)
                    for (var k = 1; k <= 2; k++)
                    {
                        var p = Vector3.Lerp(joints[j], joints[j + 1], k * 0.5f);
                        if (!Inside(p, out var depth, out var n) || depth <= worst) continue;
                        worst = depth;
                        push = n;
                    }
                if (worst <= 0f) return;
                extra += push * (1.2f + worst * 10f);
                SolveTo(leg, foot, normal, frame, ClingPole, extra, ClingTarsusSlant, ClingShinBow);
            }
        }

        // How deep a point is under the victim's scalp (0 if outside), and the way out.
        private bool Inside(Vector3 point, out float depth, out Vector3 normal)
        {
            depth = 0f;
            normal = default;
            if (!monster.HeadCentre(out var centre)) return false;
            var direction = point - centre;
            if (!monster.HeadSurface(direction, out var surface, out normal)) return false;
            depth = Vector3.Dot(surface + normal * LegThickness - point, normal);
            return depth > 0f;
        }

        // ---------- the four-joint leg ----------
        // Like a real spider's: the femur rises from the hip to a high knee, the long shin (tibia, metatarsus)
        // comes down bowed a little at its middle joint, and the short tarsus rolls onto the surface at the ankle,
        // so the claw meets the floor at a slant instead of the leg spearing into it.
        public const float TarsusSlant = 55f;    // degrees from the surface the tarsus comes down at
        public const float ClingTarsusSlant = 12f; // ...and on a head, the tarsus laid along the scalp
        public const float ShinBow = 16f;        // the tibia/metatarsus joint's bend at rest, degrees
        public const float ShinBowMax = 95f;
        public const float ClingShinBow = 42f;   // on a head the shin curls round like a hook

        private Vector3 Claw(Leg leg) => leg.Tarsus.TransformPoint(leg.TipLocal);

        private static void Lengths(Leg leg, out float femur, out float tibia, out float meta, out float tarsus, Vector3 claw)
        {
            femur = Vector3.Distance(leg.Upper.position, leg.Lower.position);
            tibia = Vector3.Distance(leg.Lower.position, leg.Meta.position);
            meta = Vector3.Distance(leg.Meta.position, leg.Tarsus.position);
            tarsus = Vector3.Distance(leg.Tarsus.position, claw);
        }

        private float LegReach(Leg leg)
        {
            Lengths(leg, out var a, out var b, out var c, out var d, Claw(leg));
            return a + b + c + d * 0.6f;
        }

        // On the floor or a wall: the planted foot, moved just into (or back out of) reach.
        private void Solve(Leg leg, float w)
        {
            var hip = leg.Upper.position;
            var claw = Claw(leg);
            var normal = leg.Step < 1f ? Vector3.Slerp(leg.Normal, leg.ToNormal, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(leg.Step))) : leg.Normal;
            var goal = Vector3.Lerp(claw, Reachable(leg, hip, 0.12f, LegReach(leg) * 0.97f), w);
            SolveTo(leg, goal, Vector3.Slerp(transform.up, normal, w), transform, DefaultPole, Vector3.zero, TarsusSlant);
        }

        // The whole leg onto a claw spot on a surface facing `normal`. pole: where the knee points, as (outward,
        // up) in the basis' frame; the shin's middle joint bows the same way.
        private void SolveTo(Leg leg, Vector3 goal, Vector3 normal, Transform basis, Vector3 poleWeights, Vector3 extraPole, float slantDeg, float bowDeg = ShinBow)
        {
            var hip = leg.Upper.position;
            var claw = Claw(leg);
            Lengths(leg, out var a, out var tb, out var mt, out var ts, claw);
            if (a < 1e-4f || tb < 1e-4f || mt < 1e-4f) return;
            var outward = basis.TransformDirection(new Vector3(leg.Home.x, 0f, leg.Home.z)).normalized;
            normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : basis.up;

            // 1. the ankle: up off the claw and back toward the body, the tarsus slanting down onto the spot
            var along = Vector3.ProjectOnPlane(goal - hip, normal);
            along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.ProjectOnPlane(outward, normal).normalized;
            var slant = slantDeg * Mathf.Deg2Rad;
            var ankle = goal + normal * (ts * Mathf.Sin(slant)) - along * (ts * Mathf.Cos(slant));

            // 2. the shin's bow: as much as it takes for hip..ankle to be reachable by femur + bowed shin
            var d = Vector3.Distance(hip, ankle);
            float Shin(float bowDeg) => Mathf.Sqrt(tb * tb + mt * mt + 2f * tb * mt * Mathf.Cos(bowDeg * Mathf.Deg2Rad));
            var bow = bowDeg;
            var shin = Shin(bow);
            if (d > a + shin - 0.005f)
            {
                // stretched: straighten the shin (and if that is still short, the ankle just falls short)
                var need = Mathf.Clamp(d - a + 0.005f, Mathf.Abs(tb - mt), tb + mt - 0.001f);
                bow = Mathf.Acos(Mathf.Clamp((need * need - tb * tb - mt * mt) / (2f * tb * mt), -1f, 1f)) * Mathf.Rad2Deg;
                shin = Shin(bow);
            }
            else if (d < Mathf.Abs(a - shin) + 0.01f)
            {
                // crouched: fold the shin up
                var need = Mathf.Max(0.02f, a - d + 0.01f);
                bow = Mathf.Min(ShinBowMax, Mathf.Acos(Mathf.Clamp((need * need - tb * tb - mt * mt) / (2f * tb * mt), -1f, 1f)) * Mathf.Rad2Deg);
                shin = Shin(bow);
            }

            // 3. femur and the (straightened) shin as two bones: the knee up and out
            var line = ankle - hip;
            if (line.sqrMagnitude < 1e-6f) return;
            var dist = Mathf.Clamp(line.magnitude, Mathf.Abs(a - shin) + 0.005f, a + shin - 0.002f);
            var dir = line.normalized;
            var pole = basis.up * poleWeights.y + outward * poleWeights.x + extraPole;
            // mostly the way the knee was modelled (a short femur only bends well its own way)
            if (leg.RestKnee.sqrMagnitude > 0.5f) pole = pole.normalized * 0.4f + modelRoot.TransformDirection(leg.RestKnee) * 0.6f + extraPole;
            // the back legs trail: their knees out and back rather than straight up, so the short femur is not
            // folded against the shin
            if (leg.Home.z < 0f) pole += outward * 0.9f - basis.up * 0.2f;
            pole = Vector3.ProjectOnPlane(pole, dir);
            if (pole.sqrMagnitude < 1e-6f) pole = Vector3.ProjectOnPlane(outward, dir);
            pole.Normalize();
            var cos = Mathf.Clamp((a * a + dist * dist - shin * shin) / (2f * a * dist), -1f, 1f);
            var knee = hip + dir * (a * cos) + pole * (a * Mathf.Sqrt(1f - cos * cos));
            var ankleReached = hip + dir * dist;

            // 4. the middle joint: on the knee..ankle line's side the knee is on (the shin bows out, not in)
            var shinDir = (ankleReached - knee).normalized;
            var bowPole = Vector3.ProjectOnPlane(knee - (hip + dir * (a * cos)), shinDir);
            if (bowPole.sqrMagnitude < 1e-6f) bowPole = Vector3.ProjectOnPlane(pole, shinDir);
            bowPole.Normalize();
            var sl = Vector3.Distance(knee, ankleReached);
            var cos2 = Mathf.Clamp((tb * tb + sl * sl - mt * mt) / (2f * tb * Mathf.Max(sl, 1e-4f)), -1f, 1f);
            var mid = knee + shinDir * (tb * cos2) + bowPole * (tb * Mathf.Sqrt(1f - cos2 * cos2));

            // 5. turn each bone onto its new segment, from the hip down
            Aim(leg.Upper, leg.Lower.position, knee);
            Aim(leg.Lower, leg.Meta.position, mid);
            Aim(leg.Meta, leg.Tarsus.position, ankleReached);
            // the tarsus onto the claw spot (moved along with the ankle if the leg fell short)
            Aim(leg.Tarsus, Claw(leg), goal + (ankleReached - ankle));
        }

        private static void Aim(Transform bone, Vector3 childNow, Vector3 childWanted)
        {
            var from = childNow - bone.position;
            var to = childWanted - bone.position;
            if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;
        }

        // Its collider follows the flatter body (nothing to bump into where there is no spider).
        private void SetLow(bool on)
        {
            if (capsule == null || on == low) return;
            low = on;
            capsule.radius = on ? 0.42f : capsuleRadius;
            capsule.height = on ? 0.84f : capsuleHeight;
            capsule.center = on ? new Vector3(0f, 0.43f, 0f) : capsuleCenter;
        }
    }
}
