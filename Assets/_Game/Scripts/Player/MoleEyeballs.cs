using UnityEngine;

namespace CoOpHorror.Player
{
    // The mole's round eyes roll where the player looks: up and down with the replicated aim pitch (so other
    // players see it too), into turns first, and in small glances while the mole is calm. They can also grow
    // (Size, e.g. for a scare or a surprised look). Each eyeball sits on a pivot at its centre, carried by the bones exactly as its socket's rim is skinned
    // (tools/blender/make_eyeballs.py, ElecMolePrototypeSetup.AttachEyeballs); a sphere turning or growing in
    // place never opens a gap with its socket.
    // The eyes are also the mole's bulbs: with the torch on they glow warm white, a small light at them lights
    // the face around, and everyone else sees the torch beam come out of them. While the nose drinks power in,
    // they go into bliss: "whoaaa, the current, it feels SO good!": rolled up, half shut and fluttering, swollen,
    // swaying happily and glowing bulb yellow with every gulp, while the nose gulps it in.
    // Not scary: drunk on electricity.
    // Everything here but blinks is driven by replicated state (torch on, nose flow, aim pitch), so every player
    // sees the same. Purely presentational; never writes gameplay state.
    // Each eye has an upper and a lower lid: skin-coloured half shells just over the ball, folded back into the
    // head while open, swinging shut over the ball now and then for a blink (each player's own timing: a blink is
    // too short to be worth sending). They follow the socket, not the eye's roll, and grow with the eye.
    // After MoleRig (200): its belly moves and widens the sockets, and the eyes go with them.
    [DefaultExecutionOrder(210)]
    public sealed class MoleEyeballs : MonoBehaviour
    {
        public Transform LeftEye;   // pivots; their rest rotation is the model's own frame (+Z forward, +X right)
        public Transform RightEye;
        // The bones an eye rides on, as its socket's rim is skinned to them: the weighted sum of each bone's pose
        // times its bind pose takes the sockets' mesh space to the world (as linear blend skinning does); the eye
        // centres and rest rotation are in that space.
        [System.Serializable]
        public struct Skin
        {
            public Transform[] Bones;
            public Matrix4x4[] Bindposes;
            public float[] Weights;

            // How much of the socket hangs on the swelling belly bone (MoleRig).
            public float OnSpine()
            {
                var share = 0f;
                for (var i = 0; i < Bones.Length; i++) if (Bones[i] != null && Bones[i].name == "Spine") share += Weights[i];
                return share;
            }

            public bool Valid => Bones != null && Bones.Length > 0;

            public Matrix4x4 Pose()
            {
                var m = new Matrix4x4();
                for (var i = 0; i < Bones.Length; i++)
                {
                    var b = Bones[i].localToWorldMatrix * Bindposes[i];
                    for (var k = 0; k < 16; k++) m[k] += b[k] * Weights[i];
                }
                return m;
            }
        }

        public Skin LeftSkin, RightSkin;
        public Vector3 LeftCentre, RightCentre;
        public Quaternion RestRotation = Quaternion.identity;

        // Lids: pivots at the eye centres, their shells in the model's frame (closed: the upper one over the
        // ball's top half, the lower one over its bottom half).
        public Transform LeftLidUp, LeftLidDown, RightLidUp, RightLidDown;
        public float LidOpen = 100f;                        // degrees a lid folds back into the head when open
        public Vector2 BlinkEvery = new(2.5f, 6.5f);        // seconds between blinks
        public float BlinkTime = 0.16f;                     // one blink, shut and open again
        [Range(0f, 1f)] public float DoubleBlink = 0.2f;    // share of blinks that come twice

        // How far the eyes may roll (degrees).
        public float MaxPitch = 30f;
        public float MaxYaw = 32f;
        // Share of the aim pitch the eyes show (the body never tilts its head, so the eyes carry it).
        public float PitchShare = 0.6f;
        // Degrees of eye roll per degree/second of body turn (the eyes look into the turn first).
        public float TurnLead = 0.12f;
        public float Smoothing = 0.05f;

        // Eye size: 1 = as modelled. Set it from gameplay or effects; the eyes ease towards it.
        [Range(1f, 2f)] public float Size = 1f;   // never under 1: the ball fills its hole, a smaller one would show the socket
        public float SizeSmoothing = 0.08f;

        // Bulb: the eyes' glow with the torch on, and the small light they shed on the face.
        public Color TorchGlow = new(1f, 0.93f, 0.78f);
        public float TorchGlowIntensity = 1.6f;
        public float BulbRange = 2.2f;
        public float BulbIntensity = 0.35f;
        // Bliss while drinking power in.
        public Color BlissGlow = new(1f, 0.82f, 0.32f);   // warm bulb yellow, the colour of the power itself
        public float BlissGlowIntensity = 2.6f;
        public float BlissLookUp = -26f;      // degrees (negative = up): eyes rolled back in delight
        public float BlissSway = 7f;          // degrees of slow, happy sway
        public float BlissSize = 1.25f;
        [Range(0f, 1f)] public float BlissLids = 0.45f;   // how far the lids droop, fluttering about it
        public float BlissRamp = 0.25f;       // seconds to go in or out

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private PlayerFlashlight torch;
        private PlayerNose nose;
        private PlayerHealth health;
        private PlayerAvatarVisual avatar;
        private Renderer[] eyeRenderers;
        private MaterialPropertyBlock glowBlock;
        private Light bulb;
        private float bliss, blissVelocity, torchGlow, torchVelocity;
        private float squeezeUntil;

        // Eyes squeezed shut for a moment (a hit).
        public void Squeeze(float seconds) => squeezeUntil = Time.time + seconds;

        private FirstPersonController motor;
        private Quaternion leftRest, rightRest;
        private Vector3 leftScale, rightScale, lidScale = Vector3.one;
        private float nextBlink, blinkStart = -10f;
        private bool blinkAgain;
        private Vector2 look, lookVelocity, glance;
        private float lastYaw, nextGlance, size = 1f, sizeVelocity;
        private bool ready;
        private MoleRig rig;
        private float leftOnSpine = -1f;

        private void Awake()
        {
            motor = GetComponent<FirstPersonController>();
            torch = GetComponent<PlayerFlashlight>();
            nose = GetComponent<PlayerNose>();
            health = GetComponent<PlayerHealth>();
            avatar = GetComponent<PlayerAvatarVisual>();
            var list = new System.Collections.Generic.List<Renderer>();
            if (LeftEye != null) list.AddRange(LeftEye.GetComponentsInChildren<Renderer>(true));
            if (RightEye != null) list.AddRange(RightEye.GetComponentsInChildren<Renderer>(true));
            eyeRenderers = list.ToArray();
            glowBlock ??= new MaterialPropertyBlock();
            if (bulb == null && (LeftEye != null || RightEye != null) && Application.isPlaying)
            {
                var go = new GameObject("EyeBulb");
                go.transform.SetParent(transform, false);
                bulb = go.AddComponent<Light>();
                bulb.type = LightType.Point;
                bulb.shadows = LightShadows.None;
                bulb.enabled = false;
            }
            if (LeftEye != null) { leftRest = LeftEye.localRotation; leftScale = LeftEye.localScale; }
            if (RightEye != null) { rightRest = RightEye.localRotation; rightScale = RightEye.localScale; }
            if (LeftLidUp != null) lidScale = LeftLidUp.localScale;
            nextBlink = Time.time + Random.Range(BlinkEvery.x, BlinkEvery.y);
            lastYaw = transform.eulerAngles.y;
            ready = LeftEye != null || RightEye != null;
        }

        // After the Animator and RigAnimator have posed the bones.
        private void LateUpdate()
        {
            if (!ready) return;
            var dt = Mathf.Max(Time.deltaTime, 0.0001f);

            // up/down: where the player aims (positive = down, as AimPivot)
            var aimPitch = 0f;
            if (motor != null)
            {
                if (motor.IsSpawned) aimPitch = motor.Pitch.Value;
                else if (motor.AimPivot != null) aimPitch = Mathf.DeltaAngle(0f, motor.AimPivot.localEulerAngles.x);
            }
            // left/right: into the turn (positive = to the mole's right)
            var yaw = transform.eulerAngles.y;
            var turnRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            lastYaw = yaw;

            if (Time.time >= nextGlance)
            {
                nextGlance = Time.time + Random.Range(1.2f, 3.5f);
                glance = Random.value < 0.35f ? Vector2.zero : new Vector2(Random.Range(-6f, 6f), Random.Range(-12f, 12f));
            }
            var calm = Mathf.Clamp01(1f - Mathf.Abs(turnRate) / 90f);

            var target = new Vector2(
                Mathf.Clamp(aimPitch * PitchShare + glance.x * calm, -MaxPitch, MaxPitch),
                Mathf.Clamp(turnRate * TurnLead + glance.y * calm, -MaxYaw, MaxYaw));
            look = Vector2.SmoothDamp(look, target, ref lookVelocity, Smoothing, 2000f, dt);
            size = Mathf.SmoothDamp(size, Size, ref sizeVelocity, SizeSmoothing, 20f, dt);

            // bulb and bliss (replicated: torch on, nose drinking in)
            var alive = health == null || !health.IsDead.Value;
            var torchOn = alive && torch != null && torch.IsSpawned && torch.On.Value;
            var drinking = alive && nose != null && nose.IsSpawned && nose.Flow.Value == PlayerNose.FlowIn;
            torchGlow = Mathf.SmoothDamp(torchGlow, torchOn ? 1f : 0f, ref torchVelocity, 0.06f, 100f, dt);
            bliss = Mathf.SmoothDamp(bliss, drinking ? 1f : 0f, ref blissVelocity, BlissRamp, 100f, dt);

            var shownLook = look;
            var shownSize = size;
            var lids = Time.time < squeezeUntil ? 1f : Blink();
            if (bliss > 0.001f)
            {
                // rolled up, swaying slowly from side to side, swelling with each gulp, lids drooping and fluttering
                var t = Time.time;
                var sway = new Vector2(
                    0.35f * Mathf.Sin(t * 5.3f) + 0.25f * (Mathf.PerlinNoise(t * 3f, 0.3f) - 0.5f),
                    Mathf.Sin(t * 2.6f) + 0.3f * (Mathf.PerlinNoise(0.7f, t * 4f) - 0.5f)) * BlissSway;
                var gulp = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 9f), 3f);
                shownLook = Vector2.Lerp(look, new Vector2(BlissLookUp, 0f) + sway, bliss);
                shownSize = size * Mathf.Lerp(1f, BlissSize + 0.1f * gulp, bliss);
                var flutter = BlissLids + 0.12f * Mathf.Sin(t * 23f) + 0.1f * gulp;
                lids = Mathf.Lerp(lids, flutter, bliss);
            }
            Apply(shownLook, shownSize, lids);
            if (avatar != null) avatar.Bliss = bliss;   // MoleRig raises the arms with it
            Glow(torchGlow, bliss);
        }

        // 0 open .. 1 shut: quick down, a little slower up; now and then twice in a row.
        private float Blink()
        {
            var now = Time.time;
            if (now >= nextBlink)
            {
                blinkStart = now;
                blinkAgain = !blinkAgain && Random.value < DoubleBlink;
                nextBlink = now + (blinkAgain ? BlinkTime * 1.6f : Random.Range(BlinkEvery.x, BlinkEvery.y));
            }
            var t = (now - blinkStart) / Mathf.Max(BlinkTime, 0.01f);
            if (t >= 1f) return 0f;
            return t < 0.4f ? Mathf.SmoothStep(0f, 1f, t / 0.4f) : Mathf.SmoothStep(1f, 0f, (t - 0.4f) / 0.6f);
        }

        private void Glow(float torchAmount, float blissAmount)
        {
            var flicker = 0.7f + 0.3f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 9f), 3f) + 0.08f * Mathf.PerlinNoise(Time.time * 13f, 0.5f);   // pulsing with the gulps
            var torchColor = TorchGlow * (TorchGlowIntensity * torchAmount);
            var blissColor = BlissGlow * (BlissGlowIntensity * blissAmount * flicker);
            var emission = Color.Lerp(torchColor, blissColor, blissAmount);
            glowBlock.SetColor(EmissionId, emission);
            foreach (var r in eyeRenderers) if (r != null) r.SetPropertyBlock(glowBlock);

            var lit = Mathf.Max(torchAmount, blissAmount);
            if (bulb != null)
            {
                bulb.enabled = lit > 0.01f;
                if (bulb.enabled)
                {
                    bulb.transform.position = EyesMiddle() + (transform.forward * 0.3f + transform.up * 0.12f) * FirstPersonController.BodyScale;   // ahead of the face, over the nose
                    bulb.color = Color.Lerp(TorchGlow, BlissGlow, blissAmount);
                    bulb.range = BulbRange * Mathf.Lerp(1f, 1.5f, blissAmount);
                    bulb.intensity = BulbIntensity * Mathf.Max(torchAmount, blissAmount * 2.2f * flicker);
                }
            }

            // everyone else sees the torch beam come out of the eyes (your own stays by your view, for its shadows)
            if (torch != null && torch.IsSpawned && !torch.IsOwner && torch.Beam != null && torch.Beam.enabled)
                torch.Beam.transform.position = EyesMiddle();
        }

        private Vector3 EyesMiddle()
        {
            if (LeftEye != null && RightEye != null) return (LeftEye.position + RightEye.position) * 0.5f;
            return LeftEye != null ? LeftEye.position : RightEye != null ? RightEye.position : transform.position;
        }

        // Puts the eyes in their sockets for the current pose, rolled by look (degrees: x down, y right) and
        // scaled by scale, the lids shut by blink (0 open, 1 shut). Public so editor tools can pose them.
        public void Apply(Vector2 look, float scale, float blink = 0f)
        {
            if (!ready) Awake();
            scale = Mathf.Max(1f, scale);   // the ball is the hole's size: smaller, the face would come apart from it
            var roll = Quaternion.Euler(look.x, look.y, 0f);
            var fold = LidOpen * (1f - Mathf.Clamp01(blink));
            if (LeftSkin.Valid && RightSkin.Valid)
            {
                // where the sockets' openings are this frame (as the skinning puts them)
                Place(LeftEye, LeftLidUp, LeftLidDown, LeftSkin.Pose(), LeftCentre, roll, fold);
                Place(RightEye, RightLidUp, RightLidDown, RightSkin.Pose(), RightCentre, roll, fold);
            }
            else
            {
                if (LeftEye != null) LeftEye.localRotation = leftRest * roll;
                if (RightEye != null) RightEye.localRotation = rightRest * roll;
            }
            if (leftOnSpine < 0f)
            {
                rig = GetComponentInChildren<MoleRig>();
                leftOnSpine = LeftSkin.Valid ? LeftSkin.OnSpine() : 0f;
            }
            // a full tank stretches the holes: the balls grow with them
            if (rig != null) scale *= 1f + (rig.SpineScale - 1f) * leftOnSpine;
            if (LeftEye != null) LeftEye.localScale = leftScale * scale;
            if (RightEye != null) RightEye.localScale = rightScale * scale;
            foreach (var lid in new[] { LeftLidUp, LeftLidDown, RightLidUp, RightLidDown })
                if (lid != null) lid.localScale = lidScale * scale;
        }

        // The upper lid folds back up and over (about the eye's left-right axis), the lower one back down.
        private void Place(Transform eye, Transform lidUp, Transform lidDown, Matrix4x4 m, Vector3 centre, Quaternion roll, float fold)
        {
            if (eye == null) return;
            var frame = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)) * RestRotation;
            var at = m.MultiplyPoint3x4(centre);
            eye.SetPositionAndRotation(at, frame * roll);
            if (lidUp != null) lidUp.SetPositionAndRotation(at, frame * Quaternion.Euler(-fold, 0f, 0f));
            if (lidDown != null) lidDown.SetPositionAndRotation(at, frame * Quaternion.Euler(fold, 0f, 0f));
        }
    }
}
