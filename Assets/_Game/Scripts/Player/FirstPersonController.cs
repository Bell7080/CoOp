using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoOpHorror.Player
{
    // First-person movement for the squishy mole alien. Ctrl squeezes the body down (crouch) to crawl under
    // desks and beds; tucked under something, monsters only notice you up close.
    // Movement stays owner-authoritative through the Owner NetworkTransform (prototype, not anti-cheat).
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : NetworkBehaviour
    {
        // Slower all round (2026-12-09 응태: players swept the map too fast): walk -30 %, a smaller sprint gain,
        // a clearly slow crouch, and stamina that runs out sooner and comes back much later.
        public const float WalkSpeed = 2.8f;
        public const float RunSpeed = 4.1f;
        public const float JumpHeight = 1.1f;
        public const float Gravity = -20f;
        public const float MaxPitch = 85f;
        public const float LookSensitivity = 0.08f;
        public const float StaminaDrain = 0.3f;     // per second while running (about 3.3 s from full)
        public const float StaminaRegen = 0.07f;    // per second after the delay (about 14 s back to full)
        public const float StaminaRegenDelay = 1.6f;
        public const float StaminaResume = 0.35f;   // after running dry, wait until this much is back
        public const float CrouchSpeed = 1.0f;
        public const float StandHeight = 1.5f;      // CharacterController; the root sits 1 m above the feet
        public const float StandCenterY = -0.25f;
        public const float CrouchHeight = 0.54f;
        public const float CrouchCenterY = -0.73f; // keep the feet at root Y - 1
        public const float StandEyeY = 0.25f;
        public const float CrouchEyeY = -0.57f;
        public const float CoyoteTime = 0.12f;
        public const float JumpBufferTime = 0.14f;
        public const float CrouchRadius = 0.24f;
        // Squashed flat (2026-12-06, 우성: crawl under beds and hide): crouched against a gap too low for the crouch
        // (a bed, a low cabinet), the squishy body flattens out and squeezes in; it stays flat while the gap is low.
        public const float FlatHeight = 0.26f;
        public const float FlatRadius = 0.13f;
        public const float FlatCenterY = -1f + FlatHeight / 2f + 0.01f;
        public const float FlatEyeY = -0.82f;
        public const float FlatSpeed = 0.7f;
        // First person looks from just in front of the mole's face (yaw only, not pitched), so looking down
        // you see your own whole body - snout, nose, belly, arms, feet - instead of seeing out of the inside of
        // the head, where only cut-out pieces could be drawn. Aiming still starts at AimPivot.
        public const float FaceOffset = 0.4f;
        private float lastGroundedAt = float.NegativeInfinity;
        private float jumpPressedAt = float.NegativeInfinity;
        private bool jumpConsumed;
        private float standingRadius;
        private Collider[] clearanceHits = new Collider[64];
        public const float TuckedCheck = 1.3f;      // something solid this close above a crouched player hides them

        public Transform AimPivot;

        // Owner-local stamina 0..1 (presentation and movement only; not replicated).
        public float Stamina { get; private set; } = 1f;
        public bool Boosted => Time.time < boostUntil;   // adrenaline: running costs no stamina
        private float boostUntil;

        // Server -> owner: an adrenaline shot from the supply station.
        [Rpc(SendTo.Owner)]
        public void BoostRpc(float seconds)
        {
            boostUntil = Time.time + seconds;
            Stamina = 1f;
            Exhausted = false;
        }
        public bool Exhausted { get; private set; }

        // Server -> owner: something heavy clings to you (the clock spider): slower, no running, until released.
        [Rpc(SendTo.Owner)]
        public void SlowRpc(float seconds, float factor)
        {
            slowUntil = seconds > 0f ? Time.time + seconds : 0f;
            slowFactor = Mathf.Clamp(factor, 0.1f, 1f);
        }
        public bool Slowed => Time.time < slowUntil;
        private float slowUntil, slowFactor = 1f;

        // Owner-written so remote players see roughly where the attacker is looking.
        public readonly NetworkVariable<float> Pitch = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<bool> Crouched = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<bool> Flat = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public bool IsFlat => IsSpawned && Crouched.Value && Flat.Value;

        public bool AutomationCrouch { get; set; }

        public static FirstPersonController Local { get; private set; }
        public static bool CursorCaptured { get; private set; }
        // A full-screen view (CCTV) owns the mouse and keys: no walking, looking or interacting.
        public static bool ViewLocked { get; set; }
        // True when gameplay mouse buttons belong to the game (not the frame that re-captured the cursor).
        public static bool GameplayInputReady => CursorCaptured && !ViewLocked && Time.frameCount != captureFrame && !IsTyping();

        private static int captureFrame = -1;
        private static float captureTime = -10f;
        private static Transform cameraHomeParent;
        private static Vector3 cameraHomePosition;
        private static Quaternion cameraHomeRotation;
        private static bool cameraHomeSaved;

        private CharacterController controller;
        private PlayerHealth health;
        private PlayerInteractor interactor;
        private ConnectionAvatar signal;
        private float staminaRestAt;
        private float verticalVelocity;
        private Vector3 impulse;
        private float pitch;
        private Camera attachedCamera;
        private float bobPhase, bobAmount;
        private Vector3 bobApplied;
        private Quaternion bobTiltApplied = Quaternion.identity;
        private PlayerFoley foley;
        private float lastStep, stepKick;
        private Vector3 faceApplied;
        private PlayerAvatarVisual faceVisual;

        // Automation hook for CLI/Play Mode verification (clone editors drop synthetic keyboard input
        // while unfocused). Owner only; real input is unaffected.
        public Vector2 AutomationMove { get; set; }
        public bool AutomationRun { get; set; }
        private bool automationJump;
        public void RequestJump() => automationJump = true;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            standingRadius = controller.radius;
            controller.skinWidth = Mathf.Max(controller.skinWidth, 0.026f);
            if (GetComponent<PlayerFoley>() == null) gameObject.AddComponent<PlayerFoley>();
            health = GetComponent<PlayerHealth>();
            interactor = GetComponent<PlayerInteractor>();
            signal = GetComponent<ConnectionAvatar>();
            if (AimPivot == null) AimPivot = transform.Find("AimPivot");
            // HIGHEST RULE (AGENTS.md): the body is hit and bumped through its bone hulls (nose, arms, head). The
            // movement capsule is the one allowed approximation: it only walks the world. It is on Ignore Raycast,
            // so rays and overlaps find the exact hulls, and it never meets another player's capsule (players
            // touch through their hulls) or its own hulls.
            var visual = GetComponent<PlayerAvatarVisual>();
            hitboxes = SkinnedHitboxes.Ensure(gameObject, visual != null && visual.BodyRoot != null ? visual.BodyRoot : transform);
            hitboxes.IgnoreWith(controller);
            gameObject.layer = 2;
            foreach (var other in Movers) if (other != null) Physics.IgnoreCollision(controller, other);
            Movers.Add(controller);
        }

        private static readonly List<CharacterController> Movers = new();
        private SkinnedHitboxes hitboxes;
        public SkinnedHitboxes Hitboxes => hitboxes;

        public override void OnNetworkSpawn()
        {
            var visual = GetComponent<PlayerAvatarVisual>();
            if (visual != null) visual.Configure(IsOwner, OwnerClientId);
            if (!IsOwner) return;
            // The approved spawn pose is applied to the transform after the CharacterController was
            // created; re-enable it so its capsule starts from that pose instead of falling through the floor.
            controller.enabled = false;
            controller.enabled = true;
            Physics.SyncTransforms();
            Local = this;
            HorrorAudio.Ensure();
            AttachCamera();
            SetCaptured(true);
        }

        public override void OnNetworkDespawn()
        {
            if (!IsOwner) return;
            DetachCamera();
            if (Local == this)
            {
                Local = null;
                ViewLocked = false;
                SetCaptured(false);
            }
        }

        public override void OnDestroy()
        {
            DetachCamera();
            Movers.Remove(controller);
            if (Local == this) { Local = null; SetCaptured(false); }
            base.OnDestroy();
        }

        // Head bob, owner only, in step with the footsteps (PlayerFoley.StepPhase): the view is lowest the moment a
        // foot lands and its sound plays, highest and furthest over the standing foot between steps. A gentle
        // bounce walking; running lands harder (a small dip and nod on each footfall, a little sway and roll),
        // still well short of queasy. Additive on the camera so it combines with shakes; eases out when you stop.
        private void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || attachedCamera == null || attachedCamera.transform.parent != AimPivot) return;
            var cam = attachedCamera.transform;
            cam.localPosition -= bobApplied + faceApplied;
            cam.localRotation *= Quaternion.Inverse(bobTiltApplied);
            var v = controller.velocity;
            var flat = new Vector2(v.x, v.z).magnitude;
            var grounded = controller.isGrounded;
            var target = !grounded || flat < 0.3f || ViewLocked ? 0f : flat > WalkSpeed + 0.5f ? 1f : Crouched.Value ? 0.25f : 0.45f;
            bobAmount = Mathf.MoveTowards(bobAmount, target, Time.deltaTime * 3f);
            if (foley == null) foley = GetComponent<PlayerFoley>();
            var steps = foley != null ? foley.StepPhase : lastStep + Time.deltaTime * 2f;
            // a new footfall: the knees take it - a short smooth extra dip just after the sound (no jump), and the
            // phase follows the footsteps (π per step: |sin| = 0 on each)
            if (Mathf.Floor(steps) != Mathf.Floor(lastStep) && grounded) stepKick = 0.0001f;
            lastStep = steps;
            var since = stepKick > 0f ? stepKick + Time.deltaTime : 0f;
            stepKick = since > 0.16f ? 0f : since;
            bobPhase = steps * Mathf.PI;
            var run = Mathf.Clamp01((bobAmount - 0.45f) / 0.55f);           // 0 walking .. 1 running
            var lift = Mathf.Abs(Mathf.Sin(bobPhase));                       // 0 as a foot lands, 1 mid-stride
            var side = Mathf.Sin(bobPhase);                                  // over the left foot, then the right
            var kick = stepKick > 0f ? Mathf.Sin(stepKick / 0.16f * Mathf.PI) * run : 0f; // only running thumps
            var height = Mathf.Lerp(0.032f, 0.05f, run);
            bobApplied = new Vector3(side * Mathf.Lerp(0.012f, 0.02f, run), (lift - 0.5f) * height - kick * 0.012f, 0f) * bobAmount;
            // roll with the sway and a little nod down on each running footfall
            bobTiltApplied = Quaternion.Euler(kick * 0.9f, 0f, side * Mathf.Lerp(0.15f, 0.8f, run) * bobAmount);
            // out in front of the face, level whatever the pitch (scaled with the crouch squash of the body)
            if (faceVisual == null) faceVisual = GetComponent<PlayerAvatarVisual>();
            var squash = faceVisual != null && faceVisual.BodyRoot != null ? faceVisual.BodyRoot.localScale.z : 1f;
            // never pushed into a wall or furniture in front (pressed against one, or crouched under a table)
            var reach = FaceOffset * squash;
            var flatForward = transform.forward;
            if (SkinnedHitboxes.Cast(AimPivot.position, flatForward, reach + 0.04f, transform, null, out var wall, 0.06f)
                && !wall.collider.transform.IsChildOf(transform))
                reach = Mathf.Max(0f, wall.distance - 0.04f);
            faceApplied = Quaternion.Inverse(AimPivot.localRotation) * (Vector3.forward * reach);
            cam.localPosition += bobApplied + faceApplied;
            cam.localRotation *= bobTiltApplied;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            ApplyStance();
            if (!IsOwner)
            {
                if (AimPivot != null)
                    AimPivot.localRotation = Quaternion.Slerp(AimPivot.localRotation, Quaternion.Euler(Pitch.Value, 0, 0), 1f - Mathf.Exp(-20f * Time.deltaTime));
                return;
            }

            UpdateCursor();
            var alive = health == null || !health.IsDead.Value;
            var typing = IsTyping();
            var k = Keyboard.current;
            var dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);

            // Dead: an invisible ghost spectating the living.
            if (!alive) { ResetJumpGrace(); UpdateSpectator(dt); return; }
            if (spectating) StopSpectating();

            // Locking the cursor produces one large delta; ignore the first frames after capture.
            var turningHeld = interactor != null && interactor.RotatingHeld;
            if (CursorCaptured && !ViewLocked && !turningHeld && Mouse.current != null && Time.frameCount > captureFrame + 2 && Time.unscaledTime > captureTime + 0.2f)
            {
                // Clamp per-frame jumps (cursor warp on lock/focus) so the view never snaps.
                var delta = Vector2.ClampMagnitude(Mouse.current.delta.ReadValue(), 250f) * LookSensitivity;
                transform.Rotate(0f, delta.x, 0f, Space.Self);
                pitch = Mathf.Clamp(pitch - delta.y, -MaxPitch, MaxPitch);
                if (AimPivot != null) AimPivot.localRotation = Quaternion.Euler(pitch, 0, 0);
                if (Mathf.Abs(Pitch.Value - pitch) > 0.5f) Pitch.Value = pitch;
            }

            var input = Vector2.zero;
            var run = false;
            var jump = false;
            var crouch = AutomationCrouch;
            if (k != null && !typing && alive && !ViewLocked)
            {
                crouch |= k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
                input = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
                run = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                // Space is the skill-check key while holding the use button on something.
                jump = k.spaceKey.wasPressedThisFrame && (interactor == null || !interactor.HoldingUse);
                // E is reserved for the radio (planned); the dev sync signal is on G.
                if (k.gKey.wasPressedThisFrame && signal != null) signal.SendSignal();
            }

            if (alive && AutomationMove != Vector2.zero) { input = AutomationMove; run |= AutomationRun; }
            jump |= alive && automationJump;
            automationJump = false;

            // Stay squeezed while something is overhead.
            if (!crouch && Crouched.Value && !CanStandUp()) crouch = true;
            if (Crouched.Value != crouch) Crouched.Value = crouch;
            if (crouch) { run = false; jump = false; }
            var flat = crouch && WantsFlat(input);
            if (Flat.Value != flat) Flat.Value = flat;
            ApplyStance(); // resize before this frame's movement, not one frame later
            if (ViewLocked) { input = Vector2.zero; run = false; jump = false; ResetJumpGrace(); }

            var running = run && !Exhausted && !Slowed && input != Vector2.zero;
            if (running)
            {
                if (!Boosted) Stamina = Mathf.Max(0f, Stamina - StaminaDrain * dt);
                staminaRestAt = Time.time + StaminaRegenDelay;
                if (Stamina <= 0f) Exhausted = true;
            }
            else if (Time.time >= staminaRestAt)
            {
                Stamina = Mathf.Min(1f, Stamina + StaminaRegen * dt);
                if (Exhausted && Stamina >= StaminaResume) Exhausted = false;
            }

            var move = (transform.right * input.x + transform.forward * input.y);
            move = Vector3.ClampMagnitude(move, 1f) * (flat ? FlatSpeed : crouch ? CrouchSpeed : running ? RunSpeed : WalkSpeed) * (Slowed ? slowFactor : 1f);
            var grounded = controller.isGrounded;
            if (grounded && verticalVelocity <= 0f)
            {
                lastGroundedAt = Time.time;
                jumpConsumed = false;
            }
            if (jump) jumpPressedAt = Time.time;
            if (crouch || ViewLocked || typing || (interactor != null && interactor.HoldingUse))
                jumpPressedAt = float.NegativeInfinity;
            if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
            var wedgedJump = squeeze > 0.5f && Time.time >= nextWedgeJumpAt && Time.time - jumpPressedAt <= JumpBufferTime;
            if (wedgedJump || !jumpConsumed && Time.time - lastGroundedAt <= CoyoteTime && Time.time - jumpPressedAt <= JumpBufferTime)
            {
                if (wedgedJump)
                {
                    // wedged and off the floor: the squeezed body still kicks off whatever pins it
                    nextWedgeJumpAt = Time.time + 0.35f;
                    if (Wedged()) Unwedge();
                }
                verticalVelocity = Mathf.Sqrt(2f * JumpHeight * -Gravity);
                jumpConsumed = true;
                jumpPressedAt = lastGroundedAt = float.NegativeInfinity;
            }
            controller.stepOffset = grounded && verticalVelocity <= 0f ? (crouch ? 0.12f : 0.3f) : 0f;
            verticalVelocity += Gravity * dt;
            impulse = Vector3.MoveTowards(impulse, Vector3.zero, (grounded ? 14f : 4f) * dt);
            if (controller.enabled)
            {
                var before = transform.position;
                var collisions = controller.Move((move + impulse + Vector3.up * verticalVelocity) * dt);
                if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
                UpdateWedge(dt, move, before, grounded);
            }
        }

        // ---------- wedged ----------
        // Squishy when wedged (2026-12-09 응태): a player who squeezed into a gap between furniture and got stuck
        // there - pinned off the floor, or overlapping what is around them - gets a softer, thinner body, can jump
        // even without a floor under them, and a jump (or staying stuck) slips them out to the nearest free spot
        // they can see. Owner-local; the stance capsule comes back as soon as they are free.
        public const float SqueezeShrink = 0.4f;     // the capsule's radius gives this much when fully squeezed
        public const float UnwedgeAfter = 1.2f;      // stuck this long and still overlapping: slip out on its own
        public const float UnwedgeReach = 0.6f;
        private float squeeze;
        private float wedgedFor;
        private float nextWedgeJumpAt;

        private float StanceRadius(bool crouched, bool flat) => flat ? FlatRadius : crouched ? CrouchRadius : standingRadius;

        private void UpdateWedge(float dt, Vector3 move, Vector3 before, bool grounded)
        {
            var wanted = new Vector3(move.x, 0f, move.z).magnitude * dt;
            var moved = transform.position - before;
            moved.y = 0f;
            var pinned = !grounded && wanted > 0.002f && moved.magnitude < wanted * 0.3f && Mathf.Abs(transform.position.y - before.y) < 0.002f;
            var overlapping = Wedged();
            wedgedFor = pinned || overlapping ? wedgedFor + dt : Mathf.Max(0f, wedgedFor - dt * 2f);
            var target = wedgedFor > 0.25f ? 1f : 0f;
            squeeze = Mathf.MoveTowards(squeeze, target, dt * (target > squeeze ? 3f : 1.5f));
            if (overlapping && wedgedFor > UnwedgeAfter) Unwedge();
        }

        // The stance body (not squeezed) overlaps something solid that is not this player.
        private bool Wedged()
        {
            var crouched = Crouched.Value;
            var flat = crouched && Flat.Value;
            return !FitsCapsule(transform.position, flat ? FlatCenterY : crouched ? CrouchCenterY : StandCenterY,
                flat ? FlatHeight : crouched ? CrouchHeight : StandHeight, StanceRadius(crouched, flat) * 0.85f);
        }

        // Slip out to the nearest spot where the body fits and that the middle of the body can see (never through
        // a wall), within UnwedgeReach: straight up first, then around.
        private void Unwedge()
        {
            var crouched = Crouched.Value;
            var flat = crouched && Flat.Value;
            var centerY = flat ? FlatCenterY : crouched ? CrouchCenterY : StandCenterY;
            var height = flat ? FlatHeight : crouched ? CrouchHeight : StandHeight;
            var radius = StanceRadius(crouched, flat);
            var here = transform.position;
            var middle = here + Vector3.up * centerY;
            var best = here;
            var bestDistance = float.MaxValue;
            for (var ring = 0; ring <= 4; ring++)
            {
                var r = ring * UnwedgeReach / 4f;
                var steps = ring == 0 ? 1 : 12;
                for (var s = 0; s < steps; s++)
                for (var lift = 0f; lift <= UnwedgeReach + 0.001f; lift += UnwedgeReach / 4f)
                {
                    if (ring == 0 && lift == 0f) continue;
                    var angle = s * Mathf.PI * 2f / steps;
                    var spot = here + new Vector3(Mathf.Cos(angle) * r, lift, Mathf.Sin(angle) * r);
                    var distance = (spot - here).magnitude;
                    if (distance >= bestDistance || distance > UnwedgeReach * 1.2f) continue;
                    if (!FitsCapsule(spot, centerY, height, radius)) continue;
                    if (SkinnedHitboxes.Linecast(middle, spot + Vector3.up * centerY, transform, null, out _)) continue;
                    best = spot;
                    bestDistance = distance;
                }
            }
            if (bestDistance == float.MaxValue) return;
            controller.enabled = false;
            transform.position = best;
            controller.enabled = true;
            wedgedFor = 0f;
            verticalVelocity = Mathf.Max(verticalVelocity, 0f);
        }

        private void ResetJumpGrace()
        {
            lastGroundedAt = jumpPressedAt = float.NegativeInfinity;
            jumpConsumed = true;
        }

        // ---------- crouch ----------

        // Every peer sizes the capsule from the replicated stance so host-side sight checks match.
        private void ApplyStance()
        {
            var crouched = Crouched.Value;
            var flat = crouched && Flat.Value;
            var height = flat ? FlatHeight : crouched ? CrouchHeight : StandHeight;
            controller.radius = StanceRadius(crouched, flat) * (1f - SqueezeShrink * squeeze);
            controller.stepOffset = flat ? 0.08f : crouched ? 0.12f : 0.3f;
            if (!Mathf.Approximately(controller.height, height))
            {
                controller.height = height;
                controller.center = new Vector3(0f, flat ? FlatCenterY : crouched ? CrouchCenterY : StandCenterY, 0f);
            }
            if (AimPivot != null)
            {
                var eye = new Vector3(0f, flat ? FlatEyeY : crouched ? CrouchEyeY : StandEyeY, 0f);
                AimPivot.localPosition = Vector3.MoveTowards(AimPivot.localPosition, eye, 4f * Time.deltaTime);
            }
        }

        private bool CanStandUp()
        {
            // Test the entire expanded capsule, including its sides. Ignore our own collider and
            // leave skin-width room at the feet so a floor never traps us crouched.
            var radius = standingRadius - controller.skinWidth;
            var bottom = transform.TransformPoint(Vector3.up * (StandCenterY - StandHeight / 2f + standingRadius));
            var top = transform.TransformPoint(Vector3.up * (StandCenterY + StandHeight / 2f - standingRadius));
            return !CapsuleBlocked(bottom, top, radius);
        }

        // Something solid in this capsule that is not this player. The body's own bone hulls (a few hundred: the
        // nose alone is dozens) sit inside it, so the buffer grows until the query is complete. A full buffer used to
        // read as "blocked": walking in the open counted as wedged and Unwedge pulled the player back every 1.2 s.
        private bool CapsuleBlocked(Vector3 bottom, Vector3 top, float radius)
        {
            while (true)
            {
                var count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, clearanceHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (count == clearanceHits.Length && clearanceHits.Length < 4096)
                {
                    clearanceHits = new Collider[clearanceHits.Length * 2];
                    continue;
                }
                for (var i = 0; i < count; i++)
                    if (!clearanceHits[i].transform.IsChildOf(transform)) return true;
                return count == clearanceHits.Length;
            }
        }

        // Owner, crouched: flatten out when the crouch would not fit - pushing into a gap too low for it (under
        // a bed), or already under one. Stand back up to the crouch as soon as it fits again.
        private bool WantsFlat(Vector2 input)
        {
            var crouchFitsHere = FitsCapsule(transform.position, CrouchCenterY, CrouchHeight, CrouchRadius);
            if (Flat.Value && !crouchFitsHere) return true;
            // a lid shut on a crouching player (a chest, a trunk): squashed flat inside
            if (!crouchFitsHere && FitsCapsule(transform.position, FlatCenterY, FlatHeight, FlatRadius)) return true;
            if (input == Vector2.zero) return false;
            var dir = (transform.right * input.x + transform.forward * input.y).normalized;
            var ahead = transform.position + dir * (CrouchRadius + 0.2f);
            // the crouch bumps into something there, but a flat body slips under it
            return !FitsCapsule(ahead, CrouchCenterY, CrouchHeight, CrouchRadius) && FitsCapsule(ahead, FlatCenterY, FlatHeight, FlatRadius)
                && LowOverhead(ahead);
        }

        private bool FitsCapsule(Vector3 root, float centerY, float height, float radius)
        {
            var r = radius - controller.skinWidth;
            var bottom = root + Vector3.up * (centerY - height / 2f + radius + 0.04f);  // (feet lifted off the floor)
            var top = root + Vector3.up * (centerY + height / 2f - radius);
            if (top.y < bottom.y) top = bottom;
            return !CapsuleBlocked(bottom, top, r);
        }

        // Something to crawl under (a roof over the flat body lower than the crouch), not a wall.
        private bool LowOverhead(Vector3 root)
        {
            var from = root + Vector3.up * (FlatCenterY + FlatHeight / 2f - 0.02f);
            return SkinnedHitboxes.Cast(from, Vector3.up, CrouchHeight - FlatHeight + 0.15f, transform, null, out var hit)
                && !hit.collider.transform.IsChildOf(transform);
        }

        // Host: crouched under furniture (something solid just overhead) — hidden from monsters at range.
        public bool IsTucked()
        {
            if (!Crouched.Value) return false;
            var head = transform.position + Vector3.up * (Flat.Value ? FlatCenterY + FlatHeight / 2f - 0.05f : CrouchCenterY + CrouchHeight / 2f - 0.05f);
            var hits = Physics.RaycastAll(head, Vector3.up, TuckedCheck, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var h in hits) if (!h.collider.transform.IsChildOf(transform)) return true;
            return false;
        }

        // ---------- ghost spectating ----------

        public static ulong? SpectatingClient { get; private set; }
        private bool spectating;
        private int spectateIndex;
        private Vector3 spectateVelocity;
        private static readonly List<PlayerHealth> Living = new();

        private void UpdateSpectator(float dt)
        {
            var cam = attachedCamera;
            if (cam == null) return;
            if (!spectating)
            {
                spectating = true;
                cam.transform.SetParent(null, true);
            }
            Living.Clear();
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && !p.IsDead.Value && p.gameObject != gameObject) Living.Add(p);
            Living.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            var m = Mouse.current;
            if (CursorCaptured && !ViewLocked && m != null && Living.Count > 0)
            {
                if (m.leftButton.wasPressedThisFrame) spectateIndex++;
                if (m.rightButton.wasPressedThisFrame) spectateIndex--;
            }

            Vector3 focus;
            Vector3 back;
            if (Living.Count > 0)
            {
                var target = Living[((spectateIndex % Living.Count) + Living.Count) % Living.Count];
                SpectatingClient = target.OwnerClientId;
                focus = target.transform.position + Vector3.up * 0.7f;
                back = -target.transform.forward;
            }
            else
            {
                // Nobody left: hover over our own body.
                SpectatingClient = null;
                var body = health != null ? health.Body : null;
                focus = (body != null ? body.transform.position : transform.position) + Vector3.up * 0.3f;
                back = Quaternion.Euler(0f, Time.time * 12f, 0f) * Vector3.back;
            }
            var desired = focus + back * 3.2f + Vector3.up * 1.3f;
            var toDesired = desired - focus;
            if (Physics.SphereCast(focus, 0.2f, toDesired.normalized, out var hit, toDesired.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                desired = focus + toDesired.normalized * Mathf.Max(0.4f, hit.distance - 0.1f);
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, desired, ref spectateVelocity, 0.15f, 50f, dt);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(focus - cam.transform.position), 1f - Mathf.Exp(-10f * dt));
        }

        private void StopSpectating()
        {
            spectating = false;
            SpectatingClient = null;
            if (attachedCamera == null || AimPivot == null) return;
            attachedCamera.transform.SetParent(AimPivot, false);
            attachedCamera.transform.localPosition = Vector3.zero;
            attachedCamera.transform.localRotation = Quaternion.identity;
            bobApplied = faceApplied = Vector3.zero;
            bobTiltApplied = Quaternion.identity;
        }

        // End-to-end tests (owner): face a direction.
        public void AutomationLook(float yaw, float lookPitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pitch = Mathf.Clamp(lookPitch, -MaxPitch, MaxPitch);
            if (AimPivot != null) AimPivot.localRotation = Quaternion.Euler(pitch, 0, 0);
            Pitch.Value = pitch;
        }

        // Called on the owner by the server through PlayerHealth.
        public void AddImpulse(Vector3 velocity)
        {
            impulse += new Vector3(velocity.x, 0f, velocity.z);
            if (velocity.y > 0f) verticalVelocity = Mathf.Max(verticalVelocity, velocity.y);
        }

        public void TeleportTo(Vector3 position, float yaw)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            var sync = GetComponent<NetworkTransform>();
            if (sync != null && sync.CanCommitToTransform) sync.Teleport(position, rotation, transform.localScale);
            controller.enabled = true;
            verticalVelocity = 0f;
            ResetJumpGrace();
            impulse = Vector3.zero;
        }

        // A full-screen view (CCTV) frees the cursor and takes it back when it closes.
        public static void SetCursorCaptured(bool captured) => SetCaptured(captured);

        private void UpdateCursor()
        {
            if (ViewLocked) return;
            var k = Keyboard.current;
            var m = Mouse.current;
            if (k != null && k.escapeKey.wasPressedThisFrame) { SetCaptured(false); return; }
            if (CursorCaptured || m == null || !m.leftButton.wasPressedThisFrame || IsTyping()) return;
            var overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (overUi) return;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            SetCaptured(true);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && IsOwner) SetCaptured(false);
        }

        private static void SetCaptured(bool captured)
        {
            if (captured && !CursorCaptured) { captureFrame = Time.frameCount; captureTime = Time.unscaledTime; }
            CursorCaptured = captured;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        public static bool IsTyping()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null) return false;
            var field = selected.GetComponent<UnityEngine.UI.InputField>();
            return field != null && field.isFocused;
        }

        private void AttachCamera()
        {
            var cam = Camera.main;
            if (cam == null || AimPivot == null) return;
            if (!cameraHomeSaved)
            {
                cameraHomeParent = cam.transform.parent;
                cameraHomePosition = cam.transform.position;
                cameraHomeRotation = cam.transform.rotation;
                cameraHomeSaved = true;
            }
            cam.transform.SetParent(AimPivot, false);
            cam.transform.localPosition = Vector3.zero;
            bobApplied = faceApplied = Vector3.zero;
            bobTiltApplied = Quaternion.identity;
            cam.transform.localRotation = Quaternion.identity;
            cam.nearClipPlane = 0.03f;
            cam.fieldOfView = 75f;
            attachedCamera = cam;
        }

        private void DetachCamera()
        {
            if (attachedCamera == null || !cameraHomeSaved) return;
            if (attachedCamera.transform.parent == AimPivot || spectating)
            {
                spectating = false;
                SpectatingClient = null;
                attachedCamera.transform.SetParent(cameraHomeParent, false);
                attachedCamera.transform.SetPositionAndRotation(cameraHomePosition, cameraHomeRotation);
            }
            attachedCamera = null;
        }
    }
}
