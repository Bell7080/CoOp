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
    // It only looks at the replicated transform, so nothing has to be sent.
    [DefaultExecutionOrder(200)] // after TempMonster has hung it from the ceiling this frame
    public sealed class SpiderLegs : MonoBehaviour
    {
        public const float Lean = 58f;           // degrees the clock lies back
        public const float Drop = 0.12f;         // body closer to the surface
        public const float Shift = 0.02f;        // ...and forward, over its feet again
        public const float StepAt = 0.24f;       // a foot this far from where it should be steps
        public const float StepLift = 0.13f;
        public const float Reach = 0.55f;        // how far past the foot plane a surface is looked for

        private sealed class Leg
        {
            public Transform Upper, Lower;
            public Vector3 TipLocal, Home;
            public int Group;
            public Vector3 Foot, Normal, From, To, ToNormal;
            public float Step = 1f;              // 1 = planted
        }

        // Tips in the model's own space (cfg_clockspider.py's LEGS, x left -> Unity -x), and where the feet go.
        private static readonly (string name, Vector3 tip, Vector3 home, int group)[] Setup =
        {
            ("L0", new Vector3(0.49f, 0f, 0.31f), new Vector3(0.70f, 0f, 0.60f), 0),
            ("R1", new Vector3(-0.34f, 0.155f, -0.33f), new Vector3(-0.56f, 0f, -0.42f), 0),
            ("R0", new Vector3(-0.485f, 0f, 0.305f), new Vector3(-0.70f, 0f, 0.60f), 1),
            ("L1", new Vector3(0.425f, 0.075f, -0.23f), new Vector3(0.56f, 0f, -0.42f), 1),
        };
        private const float ModelScale = 1.4f;

        private readonly Leg[] legs = new Leg[4];
        private TempMonster monster;
        private Transform bodyBone;
        private CapsuleCollider capsule;
        private float capsuleRadius, capsuleHeight;
        private Vector3 capsuleCenter;
        private bool low;
        private bool ready;
        private float weight, lean;
        private Vector3 last, velocity;
        private static readonly RaycastHit[] Hits = new RaycastHit[12];

        public float Weight => weight;

        private void Start()
        {
            monster = GetComponent<TempMonster>();
            var skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (monster == null || skin == null) return;
            var bones = skin.bones;
            Transform Bone(string n) { foreach (var b in bones) if (b != null && b.name == n) return b; return null; }
            bodyBone = Bone("Body");
            if (bodyBone == null) return;
            // Bind pose: a point in mesh space as the bone holds it.
            var binds = skin.sharedMesh.bindposes;
            for (var i = 0; i < 4; i++)
            {
                var s = Setup[i];
                var leg = new Leg { Upper = Bone("Upper" + s.name), Lower = Bone("Lower" + s.name), Home = s.home, Group = s.group };
                if (leg.Upper == null || leg.Lower == null) return;
                var tip = s.tip;
                // whichever side of the model this leg's hip is really on
                if (transform.InverseTransformPoint(leg.Upper.position).x * tip.x < 0f) { tip.x = -tip.x; leg.Home.x = -leg.Home.x; }
                leg.TipLocal = BindPoint(skin, System.Array.IndexOf(bones, leg.Lower), binds, tip);
                legs[i] = leg;
            }
            capsule = GetComponent<CapsuleCollider>();
            if (capsule != null) { capsuleRadius = capsule.radius; capsuleHeight = capsule.height; capsuleCenter = capsule.center; }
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

            // Off the floor: anything but upright, while it is the one moving itself.
            var active = monster.IsSpawned && monster.Mode.Value == CreatureMode.Active && !monster.Airborne;
            var climbing = active && transform.up.y < 0.985f;
            var before = weight;
            // Walking up to a wall (or just off one) its feet are already planted, so it reaches for the wall
            // instead of walking its front legs into it.
            var planted = climbing || (active && velocity.magnitude < 2.6f
                && Cast(transform.position + transform.up * 0.3f, transform.forward, 1.1f, out _));
            weight = Mathf.MoveTowards(weight, planted ? 1f : 0f, dt * (active ? 6f : 12f));
            lean = Mathf.MoveTowards(lean, climbing ? 1f : 0f, dt * (active ? 4f : 12f));
            SetLow(climbing);
            if (weight <= 0f && lean <= 0f) return;

            // before the body moves: where the clip has the feet
            if (before <= 0f)
                foreach (var leg in legs) { leg.Foot = leg.Lower.TransformPoint(leg.TipLocal); leg.Normal = transform.up; leg.Step = 1f; }

            var w = Mathf.SmoothStep(0f, 1f, weight);
            var l = Mathf.SmoothStep(0f, 1f, lean);
            bodyBone.position += transform.up * (-Drop * l) + transform.forward * (Shift * l);
            bodyBone.rotation = Quaternion.AngleAxis(-Lean * l, transform.right) * bodyBone.rotation;

            Step(dt);
            foreach (var leg in legs) Solve(leg, w);
        }

        private void Step(float dt)
        {
            var speed = velocity.magnitude;
            var seconds = Mathf.Clamp(0.22f / Mathf.Max(speed, 0.01f), 0.09f, 0.2f);
            var busy0 = false;
            var busy1 = false;
            foreach (var leg in legs)
                if (leg.Step < 1f) { if (leg.Group == 0) busy0 = true; else busy1 = true; }
            var lead = Vector3.ClampMagnitude(velocity * 0.14f, 0.2f);
            foreach (var leg in legs)
            {
                var ground = Ground(leg.Home, out var normal);
                var off = Vector3.Distance(leg.Foot, ground);
                if (leg.Step < 1f)
                {
                    leg.Step = Mathf.Min(1f, leg.Step + dt / seconds);
                    var t = Mathf.SmoothStep(0f, 1f, leg.Step);
                    leg.Foot = Vector3.Lerp(leg.From, leg.To, t) + Vector3.Slerp(leg.Normal, leg.ToNormal, t) * (Mathf.Sin(leg.Step * Mathf.PI) * StepLift);
                    if (leg.Step >= 1f) { leg.Foot = leg.To; leg.Normal = leg.ToNormal; }
                    continue;
                }
                var otherBusy = leg.Group == 0 ? busy1 : busy0;
                if (off < StepAt || (otherBusy && off < StepAt * 2.2f)) continue;
                leg.From = leg.Foot;
                leg.To = Ground(leg.Home + transform.InverseTransformDirection(lead), out leg.ToNormal);
                leg.Step = 0f;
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
            var normal = leg.Step < 1f ? Vector3.Slerp(leg.Normal, leg.ToNormal, Mathf.SmoothStep(0f, 1f, leg.Step)) : leg.Normal;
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

        // Two bones: the knee bends away from the surface and outward, the tip goes onto the foot's spot.
        private void Solve(Leg leg, float w)
        {
            var hip = leg.Upper.position;
            var knee = leg.Lower.position;
            var tip = leg.Lower.TransformPoint(leg.TipLocal);
            var a = Vector3.Distance(hip, knee);
            var b = Vector3.Distance(knee, tip);
            var goal = Vector3.Lerp(tip, Reachable(leg, hip, Mathf.Abs(a - b) + 0.03f, a + b - 0.02f), w);
            var line = goal - hip;
            if (line.sqrMagnitude < 0.0001f) return;
            var d = Mathf.Clamp(line.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.005f);
            var dir = line.normalized;
            var pole = transform.up + transform.TransformDirection(new Vector3(leg.Home.x, 0f, leg.Home.z)).normalized * 0.35f;
            pole = Vector3.ProjectOnPlane(pole, dir).normalized;
            var cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            var bend = hip + dir * (a * cos) + pole * (a * Mathf.Sqrt(1f - cos * cos));
            leg.Upper.rotation = Quaternion.FromToRotation(knee - hip, bend - hip) * leg.Upper.rotation;
            knee = leg.Lower.position;
            tip = leg.Lower.TransformPoint(leg.TipLocal);
            leg.Lower.rotation = Quaternion.FromToRotation(tip - knee, hip + dir * d - knee) * leg.Lower.rotation;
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
