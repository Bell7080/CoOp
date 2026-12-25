using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Player
{
    // Drives the mole's own skeleton for what it does with its body, so everything happens on the real model:
    // - the nose: the deep-rigged segment bones (ElecMoleNoseRig) are laid along a curve from the face to
    //   whatever the nose reaches for, stretching the real nose mesh (thinner the longer it gets), with bulges
    //   running along it while power flows;
    // - the arms: hanging down by the body while idle or walking (swinging a little with the steps), and raised
    //   bit by bit, waving like "woo-hoo!", when the mole gets excited: running, or drinking power in (bliss);
    //   while lifting a body with telekinesis, both arms reach toward it.
    // Runs after the clips and RigAnimator's spring chains. Purely presentational; never writes gameplay state.
    [DefaultExecutionOrder(200)]
    public sealed class MoleRig : MonoBehaviour
    {
        public Transform[] NoseSegments;    // root first; children of the original nose bones
        public Transform NoseTip;           // end of the nose (the bulb's front)
        public Transform ArmR1, ArmR2, ArmL1, ArmL2;

        // Arm poses, as directions in the mole's own frame (x out to that arm's side, y up, z forward).
        public Vector3 ArmsDown = new(0.75f, -0.55f, 0.3f);    // let down along the body, a little out and forward
        public Vector3 ArmsUp = new(0.5f, 0.85f, 0.15f);       // up in the air
        public float ElbowBend = 25f;                          // the forearm bends forward from the upper arm
        public float ExcitedFrom = 3.5f, ExcitedAt = 5.5f;     // m/s: from walking pace to a full run
        public float CheerTime = 0.35f;                        // seconds to raise or drop the arms
        // Set every frame by PlayerNose.
        [HideInInspector] public float NoseOut;        // 0 = resting, 1 = fully on its goal
        [HideInInspector] public Vector3 NoseGoal;     // where the tip should touch
        [HideInInspector] public Vector3? NoseOver;    // bends over this point on the way (over the edge of a pit, not through it)
        [HideInInspector] public float Pulse;          // travelling bulges (phase)
        [HideInInspector] public float Belly;          // how full the tank is, 0..1: the belly swells and glows with it
        [HideInInspector] public float Gulp;           // -1..1: swallowing the last of it
        [HideInInspector] public float Nod;            // 0..1: the head bobbing back as the nose pops off
        [HideInInspector] public int PulseDirection;   // +1 toward the player (drinking), -1 outward, 0 none

        private Vector3[] homePosition;
        private Quaternion[] homeRotation;
        private Vector3[] rest, curve;
        private Quaternion[] restRotation;
        private PlayerInteractor interactor;
        private float armReach, cheer, cheerVelocity, stride, groundSpeed;
        private Vector3 lastPosition;
        private PlayerAvatarVisual avatar;

        public Vector3 NoseRoot => NoseSegments != null && NoseSegments.Length > 0 && NoseSegments[0] != null ? NoseSegments[0].position : transform.position;

        private void Awake()
        {
            interactor = GetComponent<PlayerInteractor>();
            avatar = GetComponent<PlayerAvatarVisual>();
            lastPosition = transform.position;
            FindSpine();
            if (NoseSegments == null) return;
            var n = NoseSegments.Length;
            homePosition = new Vector3[n];
            homeRotation = new Quaternion[n];
            rest = new Vector3[n];
            curve = new Vector3[n];
            restRotation = new Quaternion[n];
            for (var i = 0; i < n; i++)
            {
                if (NoseSegments[i] == null) continue;
                homePosition[i] = NoseSegments[i].localPosition;
                homeRotation[i] = NoseSegments[i].localRotation;
            }
        }

        // ---------- the tank in the belly ----------

        // Full, the spine bone (its skin is the belly) is this much bigger. Everything that hangs on it (head, arms)
        // is scaled back, so only the belly grows; its hull is a child of the bone and grows with it
        // (SkinnedHitboxes), so the hitbox stays the model's.
        public const float BellySwell = 0.14f, GulpSwell = 0.06f;
        // Lying flat it spreads less, or a full mole would not fit under the bed it hides under.
        public const float FlatSwell = 0.3f;
        [HideInInspector] public bool Flat;
        private float flat;
        private Transform spine, head;
        private Transform[] onSpine;
        private Vector3[] raw, set;
        private Quaternion headRaw, headSet;
        private float belly;
        private Light bellyGlow;
        public float SpineScale => spine != null ? spine.localScale.x : 1f;

        private void FindSpine()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (spine == null && t.name == "Spine") spine = t;
                if (head == null && t.name == "Head" && t.parent != null && t.parent.name == "Spine") head = t;
            }
            if (spine == null) return;
            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in spine) if (!child.name.StartsWith("Hitbox")) list.Add(child);
            onSpine = list.ToArray();
            raw = new Vector3[onSpine.Length];
            set = new Vector3[onSpine.Length];
            for (var i = 0; i < onSpine.Length; i++) set[i] = Vector3.positiveInfinity;
        }

        private void SwellBelly()
        {
            if (spine == null) return;
            belly = Mathf.MoveTowards(belly, Belly, Time.deltaTime * 0.8f);
            flat = Mathf.MoveTowards(flat, Flat ? 1f : 0f, Time.deltaTime * 6f);
            // (in small steps: a hull that changes size every frame is work for the physics)
            var scale = 1f + Mathf.Round((belly * BellySwell + Gulp * GulpSwell) * Mathf.Lerp(1f, FlatSwell, flat) * 100f) / 100f;
            spine.localScale = Vector3.one * scale;
            for (var i = 0; i < onSpine.Length; i++)
            {
                var t = onSpine[i];
                if (t == null) continue;
                var at = t.localPosition;
                if (at == set[i]) at = raw[i];   // (no clip wrote it this frame: still ours from the last one)
                raw[i] = at;
                t.localPosition = set[i] = at / scale;
                t.localScale = Vector3.one / scale;
            }
            if (bellyGlow == null)
            {
                if (belly < 0.02f) return;
                bellyGlow = new GameObject("BellyGlow").AddComponent<Light>();
                bellyGlow.transform.SetParent(transform, false);
                bellyGlow.type = LightType.Point;
                bellyGlow.shadows = LightShadows.None;
                bellyGlow.color = new Color(0.45f, 1f, 0.9f);
                bellyGlow.range = 1.9f * FirstPersonController.BodyScale;
            }
            bellyGlow.enabled = belly > 0.02f;
            bellyGlow.transform.position = spine.position + (transform.forward * 0.95f - transform.up * 0.15f) * FirstPersonController.BodyScale; // (in front of it: the skin is lit from outside)
            bellyGlow.intensity = belly * 1.1f * (0.85f + 0.15f * Mathf.Sin(Time.time * 3.1f));
        }

        private void NodHead()
        {
            if (head == null) return;
            var turn = head.localRotation;
            if (turn == headSet) turn = headRaw;
            headRaw = headSet = turn;
            if (Nod <= 0.001f) return;
            head.rotation = Quaternion.AngleAxis(-16f * Nod, transform.right) * head.rotation;
            headSet = head.localRotation;
        }

        private void LateUpdate()
        {
            SwellBelly();
            NodHead();
            StretchNose();
            PoseArms();
            ReachArms();
        }

        private void StretchNose()
        {
            if (NoseSegments == null || homePosition == null) return;
            var n = NoseSegments.Length;
            // back to the bind offsets on their (animated, springy) nose bones: that is the resting nose
            for (var i = 0; i < n; i++)
            {
                var s = NoseSegments[i];
                if (s == null) return;
                s.localPosition = homePosition[i];
                s.localRotation = homeRotation[i];
                s.localScale = Vector3.one;
            }
            if (NoseOut <= 0.001f && PulseDirection == 0) return;

            for (var i = 0; i < n; i++) { rest[i] = NoseSegments[i].position; restRotation[i] = NoseSegments[i].rotation; }
            var tipEnd = NoseTip != null ? NoseTip.position : rest[n - 1] + restRotation[n - 1] * Vector3.up * 0.1f;
            var tipLength = Vector3.Distance(rest[n - 1], tipEnd);
            var restLength = tipLength;
            for (var i = 0; i < n - 1; i++) restLength += Vector3.Distance(rest[i], rest[i + 1]);

            // a soft curve: leaves the face along the resting nose, bends round to arrive straight at the goal.
            // The first few segments (the thin root hidden inside the snout) stay where they are.
            var anchor = Mathf.Clamp(n / 8, 0, n - 3);
            var start = rest[anchor];
            var toGoal = NoseGoal - start;
            var distance = Mathf.Max(0.01f, toGoal.magnitude);
            var startDir = (rest[anchor + 1] - rest[anchor]).normalized;
            var control = start + Vector3.Slerp(startDir, toGoal / distance, 0.55f) * (distance * 0.45f);
            if (NoseOver.HasValue) control = NoseOver.Value;
            var endDir = (NoseGoal - control).normalized;
            var last = NoseGoal - endDir * tipLength;
            var leave = start + (startDir * 0.12f + transform.forward * 0.26f + Vector3.up * 0.12f) * FirstPersonController.BodyScale;
            var stretch = Mathf.Clamp01((distance / Mathf.Max(0.01f, restLength) - 1f) / 3f);
            for (var i = 0; i < n; i++)
            {
                if (i < anchor) { curve[i] = rest[i]; continue; }
                var u = (i - anchor) / (float)(n - 1 - anchor);
                var v = 1f - u;
                // (over an edge: first out of the face, then up and over; a sharp fold there tore the skin open)
                curve[i] = NoseOver.HasValue ? v * v * v * start + 3f * v * v * u * leave + 3f * v * u * u * control + u * u * u * last
                    : v * v * start + 2f * v * u * control + u * u * last;
            }
            if (avatar != null && avatar.IsOwnerView && !NoseOver.HasValue) KeepClearOfEye(curve, avatar.OwnBodyHidden ? 0 : anchor + 1, n);

            // Orientations by parallel transport along the curve (each segment turns from the previous one's
            // tangent to its own, keeping the resting twist between them), so the nose never twists flat.
            Quaternion previous = Quaternion.identity;
            var previousTangent = Vector3.forward;
            var previousRestTangent = Vector3.forward;
            for (var i = 0; i < n; i++)
            {
                var restTangent = i < n - 1 ? (rest[i + 1] - rest[i]).normalized : (tipEnd - rest[i]).normalized;
                var u = i / (float)(n - 1);
                var tangent = i < n - 1 ? (curve[i + 1] - curve[i]).normalized : endDir;
                Quaternion bent;
                if (i < anchor) bent = restRotation[i];
                else if (i == anchor) bent = Quaternion.FromToRotation(restTangent, tangent) * restRotation[i];
                else
                {
                    // the resting twist of this segment relative to the previous one
                    var restCarried = Quaternion.FromToRotation(previousRestTangent, restTangent) * restRotation[i - 1];
                    var twist = Quaternion.Inverse(restCarried) * restRotation[i];
                    bent = Quaternion.FromToRotation(previousTangent, tangent) * previous * twist;
                }
                previous = bent;
                previousTangent = tangent;
                previousRestTangent = restTangent;
                var s = NoseSegments[i];
                s.SetPositionAndRotation(Vector3.Lerp(rest[i], curve[i], NoseOut), Quaternion.Slerp(restRotation[i], bent, NoseOut));
                // a long nose gets a little thinner in the middle (not at the root or the tip bulb); power
                // flowing bulges it in waves
                var middle = i <= anchor ? 0f : Mathf.Sin((i - anchor) / (float)(n - 1 - anchor) * Mathf.PI);
                var thickness = i == n - 1 ? 1f : Mathf.Lerp(1f, 0.8f, stretch * NoseOut * middle);
                if (PulseDirection != 0 && i > 0)
                {
                    var along = PulseDirection > 0 ? 1f - u : u;
                    var wave = Mathf.Repeat(along - Pulse, 0.34f) / 0.34f;
                    thickness *= 1f + 0.5f * Mathf.Exp(-Mathf.Pow((wave - 0.5f) * 6f, 2f));
                }
                s.localScale = new Vector3(thickness, 1f, thickness);
            }
        }

        // The owner's camera sits just in front of the face (FirstPersonController.FaceOffset) - crouched, right
        // under the snout - so the stretched nose (about 0.1 m thick) ran along just above or below the eye and
        // the near plane cut it open: its lower part went missing and you looked into the tube (2026-12-10, 우성).
        // Points of the curve are kept out of a cone around the view axis - EyeClearNear wide at the eye,
        // narrowing to EyeClearFar a metre out - on the side the nose already is, so it passes around the camera
        // (below it standing, above it crouched) and still reaches its goal. Crouched, the owner's head is hidden,
        // so the nose's root segments (inside the snout) move too.
        public const float EyeClearNear = 0.3f * FirstPersonController.BodyScale, EyeClearFar = 0.1f * FirstPersonController.BodyScale, EyeClearReach = 0.9f;
        public static Transform OwnerEye;   // the owner's view (null: Camera.main)

        private static void KeepClearOfEye(Vector3[] curve, int first, int n)
        {
            var eyeTransform = OwnerEye != null ? OwnerEye : Camera.main != null ? Camera.main.transform : null;
            if (eyeTransform == null) return;
            var eye = eyeTransform.position;
            var forward = eyeTransform.forward;
            // the side of the view axis the nose comes from (its root)
            var rootOffset = curve[0] - eye;
            var side = rootOffset - forward * Vector3.Dot(rootOffset, forward);
            side = side.sqrMagnitude > 1e-6f ? side.normalized : -eyeTransform.up;
            for (var i = Mathf.Max(0, first); i < n; i++)
            {
                var offset = curve[i] - eye;
                var along = Vector3.Dot(offset, forward);
                if (along < -0.1f) continue;   // behind the eye: never in view
                var need = Mathf.Lerp(EyeClearNear, EyeClearFar, Mathf.Clamp01(along / EyeClearReach));
                var perp = offset - forward * along;
                if (perp.sqrMagnitude >= need * need) continue;
                var dir = perp.sqrMagnitude > 1e-6f && Vector3.Dot(perp, side) > 0f ? perp.normalized : side;
                curve[i] = eye + forward * along + dir * need;
            }
        }

        // Arms down when calm, raised and waving when excited (running or in bliss), from replicated movement
        // and nose flow, so every player sees the same.
        private void PoseArms()
        {
            if (ArmR1 == null && ArmL1 == null) return;
            var dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var moved = transform.position - lastPosition;
            lastPosition = transform.position;
            var raw = new Vector2(moved.x, moved.z).magnitude / dt;
            if (raw > 30f) raw = 0f;   // a teleport or respawn, not a run
            // smoothed: a remote mole's interpolated positions arrive unevenly, and the raw speed would jerk the arms
            groundSpeed = Mathf.Lerp(groundSpeed, raw, 1f - Mathf.Exp(-6f * dt));
            var speed = groundSpeed;
            stride += speed * dt * 2.2f;
            var running = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ExcitedFrom, ExcitedAt, speed));
            var bliss = avatar != null ? avatar.Bliss : 0f;
            cheer = Mathf.SmoothDamp(cheer, Mathf.Max(running, bliss), ref cheerVelocity, CheerTime, 10f, dt);
            var walking = Mathf.Clamp01(speed / ExcitedFrom) * (1f - cheer);
            var t = Time.time;
            Pose(ArmR1, ArmR2, 1f, t, walking);
            Pose(ArmL1, ArmL2, -1f, t + 0.37f, walking);
        }

        private void Pose(Transform upper, Transform lower, float side, float t, float walking)
        {
            if (upper == null) return;
            var down = new Vector3(ArmsDown.x * side, ArmsDown.y, ArmsDown.z).normalized;
            var up = new Vector3(ArmsUp.x * side, ArmsUp.y, ArmsUp.z).normalized;
            var dir = Vector3.Slerp(down, up, cheer);
            // walking: swing forward and back against the steps; excited: wave side to side, woo-hoo
            var swing = Quaternion.AngleAxis(Mathf.Sin(stride + (side > 0f ? 0f : Mathf.PI)) * 18f * walking, Vector3.right);
            var wave = Quaternion.AngleAxis(Mathf.Sin(t * 9f) * 16f * cheer, Vector3.forward);
            dir = wave * swing * dir;
            var world = transform.TransformDirection(dir);
            Point(upper, lower, world);
            if (lower == null) return;
            // the forearm bends forward from the upper arm (and flaps a little when waving)
            var bend = ElbowBend + (0.5f + 0.5f * Mathf.Sin(t * 9f + 1f)) * 25f * cheer;
            Point(lower, lower.childCount > 0 ? lower.GetChild(0) : null, Vector3.RotateTowards(world, transform.forward, bend * Mathf.Deg2Rad, 0f));
        }

        // Turns a bone so its child (or its own up) points along dir.
        private static void Point(Transform bone, Transform child, Vector3 dir)
        {
            var tip = child != null ? child.position : bone.childCount > 0 ? bone.GetChild(0).position : bone.position + bone.up * 0.15f;
            var from = tip - bone.position;
            if (from.sqrMagnitude < 1e-8f || dir.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(from, dir) * bone.rotation;
        }

        // Both arms reach toward a body being lifted with telekinesis (every peer sees the holders list).
        private void ReachArms()
        {
            var held = interactor != null && interactor.IsSpawned ? interactor.HeldGrabbable : null;
            armReach = Mathf.MoveTowards(armReach, held != null ? 1f : 0f, Time.deltaTime * 5f);
            if (armReach <= 0.001f || held == null) return;
            var goal = held.transform.position + Vector3.up * 0.25f;
            Aim(ArmR1, ArmR2, goal);
            Aim(ArmL1, ArmL2, goal);
        }

        private void Aim(Transform upper, Transform lower, Vector3 goal)
        {
            if (upper == null) return;
            var tip = lower != null ? (lower.childCount > 0 ? lower.GetChild(0).position : lower.position + lower.up * 0.15f) : upper.position + upper.up * 0.3f;
            var from = tip - upper.position;
            var to = goal - upper.position;
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
            upper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), armReach) * upper.rotation;
            if (lower == null) return;
            // straighten the forearm along the same line
            var lowerTip = lower.childCount > 0 ? lower.GetChild(0).position : lower.position + lower.up * 0.15f;
            var f2 = lowerTip - lower.position;
            var t2 = goal - lower.position;
            if (f2.sqrMagnitude > 1e-6f && t2.sqrMagnitude > 1e-6f)
                lower.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(f2, t2), armReach) * lower.rotation;
        }

        // Where the right paw is (telekinesis beams start there).
        public Vector3 RightPaw
        {
            get
            {
                if (ArmR2 == null) return transform.position + transform.forward * 0.3f;
                return ArmR2.childCount > 0 ? ArmR2.GetChild(0).position : ArmR2.position;
            }
        }
    }
}
