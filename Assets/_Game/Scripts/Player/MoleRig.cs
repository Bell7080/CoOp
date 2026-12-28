using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Player
{
    // Drives the mole's own skeleton for what it does with its body, so everything happens on the real model:
    // - the nose: the deep-rigged segment bones (ElecMoleNoseRig) are laid along a curve from the face to
    //   whatever the nose reaches for, stretching the real nose mesh (thinner the longer it gets), with bulges
    //   running along it while power flows;
    // - the arms: as the clips move them, but raised and waving like "woo-hoo!" while drinking power in (bliss), thrown
    //   up at a hit, held to the face in fear; while lifting a body with telekinesis, both arms reach toward it.
    // - the body: leans and the nose bends a little to where the player looks up or down, so others can see it from
    //   afar; it is knocked back by a hit and shivers in fear (MoleFear). It tips as one firm piece, never bending.
    // Runs after the clips and RigAnimator's spring chains. Purely presentational; never writes gameplay state.
    [DefaultExecutionOrder(200)]
    public sealed class MoleRig : MonoBehaviour
    {
        public Transform[] NoseSegments;    // root first; children of the original nose bones
        public Transform NoseTip;           // end of the nose (the bulb's front)
        public Transform ArmR1, ArmR2, ArmL1, ArmL2;

        // Arm poses, as directions in the mole's own frame (x out to that arm's side, y up, z forward).
        public Vector3 ArmsUp = new(0.5f, 0.85f, 0.15f);       // up in the air
        public Vector3 ArmsAfraid = new(0.42f, 0.3f, 0.85f);   // paws before the mouth
        public float ElbowBend = 25f;                          // the forearm bends forward from the upper arm
        public float CheerTime = 0.35f;                        // seconds to raise or drop the arms
        // Set every frame by PlayerNose.
        [HideInInspector] public float NoseOut;        // 0 = the resting nose, 1 = the reaching one
        [HideInInspector] public float NoseReach = 1f; // how far the tip has shot toward its goal (a little past 1 into empty air)
        [HideInInspector] public float NosePress;      // 0..1: the bulb spreading as it lands on something
        [HideInInspector] public bool NoseStuck;       // on something: the bulb sits wide on it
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
        private Vector3 reachGoal;
        private float armReach, noseLean, cheer, cheerVelocity;
        private FirstPersonController motor;
        private PlayerAvatarVisual avatar;

        public Vector3 NoseRoot => NoseSegments != null && NoseSegments.Length > 0 && NoseSegments[0] != null ? NoseSegments[0].position : transform.position;

        private void Awake()
        {
            interactor = GetComponent<PlayerInteractor>();
            avatar = GetComponent<PlayerAvatarVisual>();
            motor = GetComponent<FirstPersonController>();
            lastYaw = transform.eulerAngles.y;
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
            hips = spine.parent;
            hipsHome = hips.localPosition;
            hipsUpright = hips.localRotation;
            spineHome = spine.localPosition;
            spineUpright = spine.localRotation;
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
            // (put back first: no clip turns the head, so the nods added up and left the nose standing on top of it)
            head.localRotation = turn;
            if (Nod <= 0.001f) return;
            head.rotation = Quaternion.AngleAxis(-16f * Nod, transform.right) * head.rotation;
            headSet = head.localRotation;
        }

        // ---------- where it looks, hits and fear ----------
        // Not on the owner's own screen when it is about looking: their camera is right in front of this face.
        public const float BodyLook = 0.13f;                      // share of the view's pitch the body tips
        public const float NoseLookUp = 28f, NoseLookDown = 8f;   // degrees the nose bends at the end of the view's range
        public const float NoseTrail = 0.06f, MostTrail = 9f;     // the nose trails a turn: degrees per degree/second
        public const float FlinchSeconds = 0.4f;
        [HideInInspector] public float Fear;                      // 0..1 (MoleFear)
        private float flinch, lookPitch, noseTurn, lastYaw;
        private Quaternion spineRaw, spineSet;
        // On the owner's own screen the standing body stays upright and level: the clips lean and hop it, and the head
        // (its eyes first) came up into the camera just in front of the face. Everyone else sees the clip as it is.
        private Transform hips;
        private Vector3 hipsHome, spineHome;
        private Quaternion hipsUpright, spineUpright;
        private float upright;

        public void Flinch() => flinch = 1f;
        public float Thrown => Mathf.Sin(Mathf.Clamp01(flinch) * Mathf.PI); // 0..1..0 through a hit

        private void TipBody()
        {
            var dt = Mathf.Max(Time.deltaTime, 0.0001f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt / FlinchSeconds);
            var others = avatar == null || !avatar.IsOwnerView;
            var free = motor != null && motor.IsSpawned && !motor.Crouched.Value && !motor.Hanging.Value;
            var yaw = transform.eulerAngles.y;
            var turn = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            lastYaw = yaw;
            lookPitch = Mathf.Lerp(lookPitch, others && free ? motor.Pitch.Value : 0f, 1f - Mathf.Exp(-9f * dt));
            noseTurn = Mathf.Lerp(noseTurn, others && free ? Mathf.Clamp(-turn * NoseTrail, -MostTrail, MostTrail) : 0f, 1f - Mathf.Exp(-9f * dt));
            if (spine == null) return;
            var now = spine.localRotation;
            if (now == spineSet) now = spineRaw;   // (no clip wrote it this frame: still ours from the last one)
            spineRaw = spineSet = now;
            var standing = motor != null && motor.IsSpawned && !motor.Crouched.Value && !motor.Hanging.Value;
            upright = others ? 0f : Mathf.MoveTowards(upright, standing ? 1f : 0f, dt * 8f);
            if (upright > 0f)
            {
                var turned = hips.parent.rotation * hipsUpright;
                var at = hips.parent.TransformPoint(hipsHome) + turned * Vector3.Scale(hips.lossyScale, spineHome);
                spine.position = Vector3.Lerp(spine.position, at, upright);
                spine.localRotation = now;
                spine.rotation = Quaternion.Slerp(spine.rotation, turned * spineUpright, upright);
                now = spineSet = spine.localRotation;
            }
            // squeezed under something there is no room to tip
            var room = motor != null && motor.IsSpawned && motor.Crouched.Value ? 0f : 1f;
            var back = Mathf.Sin(Mathf.Clamp01(flinch) * Mathf.PI) * 11f * room;
            var shiver = Fear * (0.4f + 0.6f * room) * Mathf.Sin(Time.time * 68f) * 1.1f;
            // it leans into the nose reaching out (seen by the others: the owner's eye is right in front of the face)
            noseLean = Mathf.Lerp(noseLean, others && free && NoseOut > 0.05f ? (NoseStuck ? 5f : 3f) * Mathf.Clamp01(NoseReach) : 0f, 1f - Mathf.Exp(-14f * dt));
            var tip = lookPitch * BodyLook - back + noseLean * room;
            if (Mathf.Abs(tip) < 0.01f && Mathf.Abs(shiver) < 0.01f) return;
            spine.localRotation = now;
            spine.rotation = Quaternion.AngleAxis(tip, transform.right) * Quaternion.AngleAxis(shiver, transform.forward) * spine.rotation;
            spineSet = spine.localRotation;
        }

        // The resting nose, bent evenly from its root on: up or down with the view, trailing a turn.
        private void BendNose()
        {
            var up = lookPitch < 0f ? lookPitch / FirstPersonController.MaxPitch * NoseLookUp : lookPitch / FirstPersonController.MaxPitch * NoseLookDown;
            if (Mathf.Abs(up) < 0.05f && Mathf.Abs(noseTurn) < 0.05f) return;
            var n = NoseSegments.Length;
            for (var i = 0; i < n; i++) { rest[i] = NoseSegments[i].position; restRotation[i] = NoseSegments[i].rotation; }
            var at = rest[0];
            for (var i = 0; i < n; i++)
            {
                var share = i / (float)(n - 1);
                var bend = Quaternion.AngleAxis(noseTurn * share, transform.up) * Quaternion.AngleAxis(up * share, transform.right);
                NoseSegments[i].SetPositionAndRotation(at, bend * restRotation[i]);
                if (i < n - 1) at += bend * (rest[i + 1] - rest[i]);
            }
        }

        private void LateUpdate()
        {
            TipBody();
            SwellBelly();
            NodHead();
            StretchNose();
            DrawOwnNose();
            PoseArms();
            ReachArms();
        }

        private MoleOwnNose ownNose;
        private bool heldByNose;
        public bool HeldByNose => heldByNose;   // hanging or climbing by the nose, or it is still coming back from that

        private void DrawOwnNose()
        {
            if (avatar == null || NoseSegments == null || homePosition == null) return;
            // (hanging by it, climbing up it, and until it is back in the face)
            heldByNose = motor != null && motor.IsSpawned && (motor.Hanging.Value || motor.Climbing || (heldByNose && NoseOut > 0.05f));
            var wanted = avatar.IsOwnerView && (avatar.OwnBodyHidden || heldByNose);
            if (ownNose == null)
            {
                if (!wanted || avatar.Nose == null || avatar.Nose.Length == 0 || avatar.Nose[0] is not SkinnedMeshRenderer nose) return;
                ownNose = new MoleOwnNose(nose, NoseSegments);
            }
            ownNose.Draw(wanted, NoseOut > 0.05f, EyeOfOwner, !heldByNose);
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
            BendNose();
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
            // the tip shoots out along its way and the rest pays out behind it (over an edge it is laid there)
            var goal = NoseOver.HasValue ? NoseGoal : Vector3.LerpUnclamped(tipEnd, NoseGoal, NoseReach);
            var toGoal = goal - start;
            var distance = Mathf.Max(0.01f, toGoal.magnitude);
            var startDir = (rest[anchor + 1] - rest[anchor]).normalized;
            var control = start + Vector3.Slerp(startDir, toGoal / distance, 0.55f) * (distance * 0.45f);
            if (NoseOver.HasValue) control = NoseOver.Value;
            var endDir = (goal - control).normalized;
            var last = goal - endDir * tipLength;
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
            if (avatar != null && avatar.IsOwnerView && !NoseOver.HasValue && !avatar.OwnBodyHidden) KeepClearOfEye(curve, anchor + 1, n);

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
                // the bulb sits wide on what it is stuck to, wider still as it lands
                if (i >= n - 3) thickness *= 1f + ((NoseStuck ? 0.1f : 0f) + 0.22f * NosePress) * NoseOut * (i - n + 4) / 3f;
                s.localScale = new Vector3(thickness, 1f, thickness);
            }
        }

        // The owner's camera sits just in front of the face (FirstPersonController.FaceOffset) - crouched, right
        // under the snout - so the stretched nose (about 0.1 m thick) ran along just above or below the eye and
        // the near plane cut it open: its lower part went missing and you looked into the tube (2026-12-10, 우성).
        // Points of the curve are kept out of a cone around the view axis - EyeClearNear wide at the eye,
        // narrowing to EyeClearFar a metre out - on the side the nose already is, so it passes around the camera
        // (below it standing, above it crouched) and still reaches its goal. Crouched, only the owner's drawn copy
        // (MoleOwnNose) is bent, its root too.
        public const float EyeClearNear = 0.3f * FirstPersonController.BodyScale, EyeClearFar = 0.1f * FirstPersonController.BodyScale, EyeClearReach = 0.9f;
        public static Transform OwnerEye;   // the owner's view (null: Camera.main)

        private static Transform EyeOfOwner => OwnerEye != null ? OwnerEye : Camera.main != null ? Camera.main.transform : null;

        public static void KeepClearOfEye(Vector3[] curve, int first, int n, Vector3? from = null)
        {
            var eyeTransform = EyeOfOwner;
            if (eyeTransform == null) return;
            var eye = eyeTransform.position;
            var forward = eyeTransform.forward;
            // the side of the view axis the nose comes from (its root, unless told)
            var rootOffset = curve[0] - eye;
            var side = rootOffset - forward * Vector3.Dot(rootOffset, forward);
            side = from ?? (side.sqrMagnitude > 1e-6f ? side.normalized : -eyeTransform.up);
            if (!Push(1f)) return;
            // (pushed aside point by point it has a corner where the pushing starts: rounded off)
            for (var pass = 0; pass < 3; pass++)
            {
                var before = curve[Mathf.Max(0, first - 1)];
                for (var i = Mathf.Max(1, first); i < n - 1; i++)
                {
                    var now = curve[i];
                    curve[i] = now * 0.5f + (before + curve[i + 1]) * 0.25f;
                    before = now;
                }
            }
            Push(0.9f); // (rounding it off drew it back in)

            // (the last of it is left alone once it is well in front of the eye: pushed as well, the tip hung 8 to 13 cm
            // beside whatever it was drinking from)
            bool Push(float share)
            {
                var moved = false;
                for (var i = Mathf.Max(0, first); i < n; i++)
                {
                    var offset = curve[i] - eye;
                    var along = Vector3.Dot(offset, forward);
                    if (along < -0.1f) continue;   // behind the eye: never in view
                    var need = Mathf.Lerp(EyeClearNear, EyeClearFar, Mathf.Clamp01(along / EyeClearReach)) * share
                        * Mathf.Lerp(1f, Mathf.Clamp01((n - 1 - i) / (n * 0.35f)), Mathf.InverseLerp(0.3f, 0.5f, along));
                    var perp = offset - forward * along;
                    if (perp.sqrMagnitude >= need * need) continue;
                    var dir = perp.sqrMagnitude > 1e-6f && Vector3.Dot(perp, side) > 0f ? perp.normalized : side;
                    curve[i] = eye + forward * along + dir * need;
                    moved = true;
                }
                return moved;
            }
        }

        // Over the clip's arms: raised and waving in bliss (from the replicated nose flow, so every player sees the same),
        // thrown up at a hit, paws to the face in fear.
        private void PoseArms()
        {
            if (ArmR1 == null && ArmL1 == null) return;
            var dt = Mathf.Max(Time.deltaTime, 0.0001f);
            cheer = Mathf.SmoothDamp(cheer, avatar != null ? avatar.Bliss : 0f, ref cheerVelocity, CheerTime, 10f, dt);
            var up = Mathf.Max(cheer, Mathf.Sin(Mathf.Clamp01(flinch) * Mathf.PI));
            var afraid = Fear * (1f - up);
            if (up <= 0.001f && afraid <= 0.001f) return;
            var t = Time.time;
            Pose(ArmR1, ArmR2, 1f, t, up, afraid);
            Pose(ArmL1, ArmL2, -1f, t + 0.37f, up, afraid);
        }

        private void Pose(Transform upper, Transform lower, float side, float t, float up, float afraid)
        {
            if (upper == null) return;
            var share = Mathf.Clamp01(up + afraid);
            var raised = new Vector3(ArmsUp.x * side, ArmsUp.y, ArmsUp.z).normalized;
            var scared = new Vector3(ArmsAfraid.x * side, ArmsAfraid.y, ArmsAfraid.z).normalized;
            var dir = Quaternion.AngleAxis(Mathf.Sin(t * 9f) * 16f * cheer, Vector3.forward) * Vector3.Slerp(scared, raised, up / Mathf.Max(0.001f, up + afraid));
            var world = transform.TransformDirection(dir);
            var forearm = lower != null ? lower.localRotation : Quaternion.identity;
            var from = upper.rotation;
            Point(upper, lower, world);
            upper.rotation = Quaternion.Slerp(from, upper.rotation, share);
            if (lower == null) return;
            // the forearm bends forward from the upper arm (and flaps a little when waving)
            lower.localRotation = forearm;
            from = lower.rotation;
            var bend = ElbowBend + (0.5f + 0.5f * Mathf.Sin(t * 9f + 1f)) * 25f * cheer;
            Point(lower, lower.childCount > 0 ? lower.GetChild(0) : null, Vector3.RotateTowards(world, transform.forward, bend * Mathf.Deg2Rad, 0f));
            lower.rotation = Quaternion.Slerp(from, lower.rotation, share);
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
            if (held != null) reachGoal = held.transform.position + Vector3.up * 0.25f;
            if (armReach <= 0.001f) return;   // (let go, they come down from where they were)
            var goal = reachGoal;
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
