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
    public sealed partial class FirstPersonController : NetworkBehaviour
    {
        // Slower all round (2026-12-09 응태: players swept the map too fast): walk -30 %, a smaller sprint gain,
        // a clearly slow crouch, and stamina that runs out sooner and comes back much later.
        public const float WalkSpeed = 2.8f;
        public const float RunSpeed = 4.1f;
        public const float SprintLegsScale = 1.1f;   // sprint legs (shop): +10 % running speed
        public const float JumpHeight = 1.1f;
        public const float Gravity = -20f;
        public const float MaxPitch = 85f;
        public const float LookSensitivity = 0.08f;
        // Stamina in points (2026-12-10, 우성: start at a max of about 30). MaxStamina can grow later (upgrades).
        public const float StartMaxStamina = 30f;
        public const float StaminaDrain = 15f;      // points per second while running (about 2 s from a full 30)
        public const float StaminaRegen = 3f;       // points per second after the delay (about 10 s back to a full 30)
        public const float StaminaRegenDelay = 1.6f;
        public const float StaminaResume = 0.35f;   // after running dry, wait until this share of the max is back
        public const float CrouchSpeed = 1.0f;
        // How big the mole is next to its model as made (2026-12-24, 우성: too big for the map, it got stuck and
        // players kept bumping into each other). The body, its hulls, the capsule, the eyes and the leaning all
        // follow this one number (PlayerAvatarVisual scales the model); the root stays 1 m above the feet.
        public const float BodyScale = 0.75f;
        public const float StandHeight = 1.5f * BodyScale;      // CharacterController; the root sits 1 m above the feet
        public const float StandCenterY = -1f + StandHeight / 2f; // keep the feet at root Y - 1
        public const float StandRadius = 0.42f * BodyScale;
        public const float CrouchHeight = 0.54f * BodyScale;
        public const float CrouchCenterY = -1f + CrouchHeight / 2f;
        public const float StandEyeY = -1f + 1.25f * BodyScale;
        public const float CrouchEyeY = -1f + 0.43f * BodyScale;
        public const float CoyoteTime = 0.12f;
        public const float JumpBufferTime = 0.14f;
        public const float CrouchRadius = 0.24f * BodyScale;
        // Squashed flat (2026-12-06, 우성: crawl under beds and hide): crouched against a gap too low for the crouch
        // (a bed, a low cabinet), the squishy body flattens out and squeezes in; it stays flat while the gap is low.
        public const float FlatHeight = 0.26f * BodyScale;
        public const float FlatRadius = 0.13f * BodyScale;
        public const float FlatCenterY = -1f + FlatHeight / 2f + 0.01f;
        public const float FlatEyeY = -1f + 0.18f * BodyScale;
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

        // Owner-local stamina in points, 0..MaxStamina (presentation and movement only; not replicated).
        public float MaxStamina { get; private set; } = StartMaxStamina;
        public float Stamina { get; private set; } = StartMaxStamina;
        // Permanent max-stamina upgrades from the shop, in points (host-written, kept across stages). The owner
        // folds it into MaxStamina each frame (and gets the new points straight away).
        public readonly NetworkVariable<float> StaminaBonus = new(0f);
        public bool Boosted => Time.time < boostUntil;   // adrenaline: running costs no stamina
        private float boostUntil;

        // Server -> owner: an adrenaline shot from the supply station.
        [Rpc(SendTo.Owner)]
        public void BoostRpc(float seconds)
        {
            boostUntil = Time.time + seconds;
            Stamina = MaxStamina;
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
        // Holding their breath in a hiding place (Shift): a creature about to open it mostly turns away (TempMonster.Search).
        public readonly NetworkVariable<bool> HoldingBreath = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public const float BreathSeconds = 6f, BreathDrain = 5f;   // at most this long; stamina points a second
        private float breathHeld;
        private bool breathSpent, breathHinted;
        private float nextHeartBeat;

        // Owner, every frame: Shift while hidden.
        private bool UpdateBreath(bool hiding, bool shift, float dt)
        {
            if (!shift) { breathSpent = false; breathHeld = 0f; }
            if (breathHeld <= 0f) nextHeartBeat = Time.time + 0.7f; // (after the breath in)
            var hold = hiding && shift && !breathSpent && Stamina > 0f;
            if (hold)
            {
                breathHeld += dt;
                // the owner's own heart, faster as the air runs out
                if (Time.time >= nextHeartBeat)
                {
                    var spent = Mathf.Clamp01(breathHeld / BreathSeconds);
                    nextHeartBeat = Time.time + Mathf.Lerp(1.05f, 0.7f, spent);
                    ProtoAudio.PlayPitched(ProtoSound.HeartBeat, HeadPoint, Mathf.Lerp(0.16f, 0.3f, spent), 1f);
                }
                Stamina = Mathf.Max(0f, Stamina - BreathDrain * dt);
                staminaRestAt = Time.time + StaminaRegenDelay;
                if (breathHeld >= BreathSeconds || Stamina <= 0f) { breathSpent = true; hold = false; } // (gasps; let go of Shift first)
            }
            if (HoldingBreath.Value != hold) HoldingBreath.Value = hold;
            if (hiding && !breathHinted && !TempMonster.LocalWrapped && Time.timeSinceLevelLoad > 1f)
            {
                breathHinted = true;
                CoOpHorror.UI.ItemHud.Notice(CoOpHorror.Localization.GameText.Get("hide.breath"), false);
            }
            return hold;
        }

        private void OnBreath(bool was, bool now) =>
            ProtoAudio.PlayPitched(now ? ProtoSound.BreathIn : ProtoSound.BreathOut, transform.position + Vector3.up * 0.5f, IsOwner ? 0.4f : 0.22f, 1f);
        public bool IsFlat => IsSpawned && Crouched.Value && Flat.Value;

        public bool AutomationCrouch { get; set; }

        public static FirstPersonController Local { get; private set; }
        public static bool CursorCaptured { get; private set; }
        // A full-screen view (CCTV) owns the mouse and keys: no walking, looking or interacting.
        public static bool ViewLocked { get; set; }
        // True when gameplay mouse buttons belong to the game (not the frame that re-captured the cursor).
        public static bool GameplayInputReady => CursorCaptured && !ViewLocked && Time.frameCount != captureFrame && !IsTyping() && !CoOpHorror.UI.PlayerMapView.Pointing;
        // Keys that keep working with the pointer on the Tab map (talking).
        public static bool TalkInputReady => CursorCaptured && !ViewLocked && Time.frameCount != captureFrame && !IsTyping();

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
        private PlayerNose noseForShift;
        private Vector3 faceApplied;
        private PlayerAvatarVisual faceVisual;

        // Automation hook for CLI/Play Mode verification (clone editors drop synthetic keyboard input
        // while unfocused). Owner only; real input is unaffected.
        public Vector2 AutomationMove { get; set; }
        public bool AutomationRun { get; set; }
        private bool automationJump;
        public void RequestJump() => automationJump = true;

        // Owner: where the feet want to go (m/s), whatever stops them. Doors give way to it (SwingDoor.Bodies).
        public Vector3 Wish { get; private set; }
        private Vector3 doorSlide;
        public void SlideAlongDoor(Vector3 velocity) => doorSlide = velocity;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.radius = standingRadius = StandRadius;
            controller.height = StandHeight;
            controller.center = new Vector3(0f, StandCenterY, 0f);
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
            HoldingBreath.OnValueChanged += OnBreath;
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
            HoldingBreath.OnValueChanged -= OnBreath;
            EndPointing();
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

        // The owner's view moves with the body everyone else sees (the clips of tools/blender/make_mole_motion.py): it rocks
        // over the standing foot with the waddle, sinks as each foot takes the weight (both feet are heard, PlayerFoley),
        // dips on landing, dangles from a ledge, is thrown back by a hit, trembles in fear and rises out of the flat lump
        // on revival. Always a small share of what the body does, well short of queasy. Additive on the camera so it
        // combines with shakes; the aim (AimPivot) never moves.
        private const float LandViewSeconds = 0.4f;
        private MoleRig viewRig;
        private float viewAir, landAge = 1f, landHit, hangView, hangTime, hitView, flinchSide = 1f;

        private static float LandDip(float t) => // the Land clip: down in a tenth of a second, a little over, still
            t < 0.09f ? Mathf.SmoothStep(0f, 1f, t / 0.09f)
            : t < 0.24f ? Mathf.Lerp(1f, -0.2f, Mathf.SmoothStep(0f, 1f, (t - 0.09f) / 0.15f))
            : Mathf.Lerp(-0.2f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.24f) / 0.16f));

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
            // a new footfall (the left foot on the whole step, the right one half way): running, the knees take it - a short
            // smooth extra dip just after the sound
            if (Mathf.Floor(steps * 2f) != Mathf.Floor(lastStep * 2f) && grounded) stepKick = 0.0001f;
            lastStep = steps;
            var since = stepKick > 0f ? stepKick + Time.deltaTime : 0f;
            stepKick = since > 0.16f ? 0f : since;
            var run = Mathf.Clamp01((bobAmount - 0.45f) / 0.55f);           // 0 walking .. 1 running
            bobPhase = (steps - Mathf.Lerp(0.11f, 0.085f, run)) * 2f * Mathf.PI; // 0 = middle of the left foot's stand
            var side = Mathf.Cos(bobPhase);                                  // 1 over the left foot, -1 over the right
            var sink = Mathf.Cos(bobPhase * 2f);                             // 1 with the weight on a foot, -1 between
            var kick = stepKick > 0f ? Mathf.Sin(stepKick / 0.16f * Mathf.PI) * run : 0f; // only running thumps
            bobApplied = new Vector3(-side * Mathf.Lerp(0.04f, 0.022f, run), -sink * Mathf.Lerp(0.016f, 0.012f, run) - kick * 0.006f, 0f) * bobAmount;
            var nod = noseForShift != null ? noseForShift.RecoilNod * 2.6f : 0f; // the nose popping off something
            // out of breath the view heaves, barely; limping, it sinks onto the bad leg; leaning, it tips along
            pantSway = Mathf.MoveTowards(pantSway, Panting.Value ? 1f : 0f, Time.deltaTime * 1.5f);
            var heave = pantSway * Mathf.Sin(Time.time * 2f * Mathf.PI / PantEvery);
            var limp = Limping ? Mathf.Max(0f, -Mathf.Sin(steps * Mathf.PI)) * Mathf.Clamp01(bobAmount * 2f) : 0f;
            bobApplied += new Vector3(0f, heave * 0.003f - limp * 0.035f, 0f);
            var tilt = kick * 0.5f - nod + heave * 0.25f;
            var roll = side * Mathf.Lerp(1.1f, 0.9f, run) * bobAmount + pantSway * Mathf.Sin(Time.time * 1.9f) * 0.2f + limp * 1.6f - LeanAngle * 0.35f;

            // landing: the deeper the longer the fall
            var held = Hanging.Value || Climbing;
            if (grounded || held)
            {
                if (!held && viewAir > 0.18f) { landAge = 0f; landHit = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.18f, 0.9f, viewAir)); }
                viewAir = 0f;
            }
            else viewAir += Time.deltaTime;
            if (landAge < LandViewSeconds)
            {
                landAge += Time.deltaTime;
                var dip = LandDip(Mathf.Min(landAge, LandViewSeconds)) * landHit * (Crouched.Value ? 0.3f : 1f);
                bobApplied.y -= dip * 0.048f;
                tilt += dip * 2.2f;
            }
            // dangling from an edge, then scrambling over it
            hangView = Mathf.MoveTowards(hangView, Hanging.Value && !Climbing ? 1f : 0f, Time.deltaTime * 4f);
            hangTime = hangView > 0f ? hangTime + Time.deltaTime : 0f;
            roll += hangView * 1.2f * Mathf.Sin(hangTime * 2f * Mathf.PI / 1.2f);
            if (Climbing)
            {
                roll += 0.7f * Mathf.Sin(4f * Mathf.PI * climbT) * (1f - climbT);
                tilt += 1.8f * Mathf.Sin(Mathf.PI * climbT) * (climbT < 0.5f ? -1f : 1f) * Mathf.Abs(Mathf.Cos(Mathf.PI * climbT));
            }
            if (viewRig == null) viewRig = GetComponent<MoleRig>();
            if (viewRig != null)
            {
                // thrown back by a hit (which way it rolls changes), trembling with something close behind
                // (eased, and only turned round while it is still: blows in quick succession jerked the view 3 degrees in a frame)
                if (hitView <= 0f && viewRig.Thrown > 0f) flinchSide = Random.value < 0.5f ? -1f : 1f;
                var thrown = hitView = Mathf.MoveTowards(hitView, viewRig.Thrown, Time.deltaTime * 6f);
                tilt -= thrown * 2.5f;
                roll += thrown * 1.6f * flinchSide;
                bobApplied.z -= thrown * 0.03f;
                var fear = viewRig.Fear;
                if (fear > 0f)
                {
                    tilt += fear * 0.22f * (Mathf.PerlinNoise(Time.time * 11f, 3f) - 0.5f);
                    roll += fear * 0.3f * (Mathf.PerlinNoise(7f, Time.time * 11f) - 0.5f);
                }
            }
            // the nose shooting out pulls the head along a little; it nods as the nose lands on something
            if (noseForShift == null) noseForShift = GetComponent<PlayerNose>();
            if (noseForShift != null)
            {
                bobApplied.z += noseForShift.Shoot * 0.02f;
                tilt += noseForShift.Press * 0.6f;
            }
            if (faceVisual == null) faceVisual = GetComponent<PlayerAvatarVisual>();
            // revived: the eyes come up with the body (from a little over it: right in front of the flat face it filled the view)
            if (faceVisual != null && faceVisual.BodyRoot != null && faceVisual.Rising && !Crouched.Value)
                bobApplied.y += 0.8f * (StandEyeY + 1f) * Mathf.Min(0f, faceVisual.BodyRoot.localScale.y / BodyScale - 1f);
            if (ViewLocked) { bobApplied = new Vector3(0f, Mathf.Min(0f, bobApplied.y), 0f); tilt = roll = 0f; }
            bobTiltApplied = Quaternion.Euler(tilt, 0f, roll);
            // out in front of the face, level whatever the pitch (scaled with the crouch squash of the body)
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
                ShowPointing();
                return;
            }

            UpdateCursor();
            var alive = health == null || !health.IsDead.Value;
            var typing = IsTyping();
            var k = Keyboard.current;
            var dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);

            // Dead: an invisible ghost spectating the living.
            if (!alive)
            {
                if (HoldingBreath.Value) HoldingBreath.Value = false;
                if (Panting.Value) Panting.Value = false;
                if (Lean.Value != 0f) Lean.Value = 0f;
                if (Hanging.Value || Climbing) LetGo();
                splatUntil = 0f;
                ResetJumpGrace();
                StopPointing();
                ShowPointing();
                UpdateSpectator(dt);
                return;
            }
            if (spectating) StopSpectating();
            UpdatePointing(GameplayInputReady && !TempMonster.LocalPinned);
            ShowPointing();

            // Locking the cursor produces one large delta; ignore the first frames after capture.
            var turningHeld = interactor != null && interactor.RotatingHeld;
            if (CursorCaptured && !ViewLocked && !CoOpHorror.UI.PlayerMapView.Pointing && !turningHeld && Mouse.current != null && Time.frameCount > captureFrame + 2 && Time.unscaledTime > captureTime + 0.2f)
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
            var lean = AutomationLean;
            if (k != null && !typing && alive && !ViewLocked)
            {
                crouch |= k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
                input = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
                run = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                lean += (k.cKey.isPressed ? 1f : 0f) - (k.zKey.isPressed ? 1f : 0f);
                // Space is the skill-check key while holding the use button on something.
                jump = k.spaceKey.wasPressedThisFrame && (interactor == null || !interactor.HoldingUse);
                // E is reserved for the radio (planned); the dev sync signal is on G.
                if (k.gKey.wasPressedThisFrame && signal != null) signal.SendSignal();
            }

            if (alive && AutomationMove != Vector2.zero) { input = AutomationMove; run |= AutomationRun; }
            var shift = run || AutomationRun;
            jump |= alive && automationJump;
            automationJump = false;
            if (UpdateLedge(jump, dt)) return;
            crouch |= Splatted; // (squashed by the landing)

            // Stay squeezed while something is overhead.
            if (!crouch && Crouched.Value && !CanStandUp()) crouch = true;
            if (Crouched.Value != crouch) Crouched.Value = crouch;
            if (crouch) { run = false; jump = false; }
            if (noseForShift == null) noseForShift = GetComponent<PlayerNose>();
            if (noseForShift != null && noseForShift.MayOverload) run = false; // Shift overloads the drink instead
            var flat = crouch && (Splatted || WantsFlat(input));
            if (Flat.Value != flat) Flat.Value = flat;
            ApplyStance(); // resize before this frame's movement, not one frame later
            // hidden (under something, or in a shut wardrobe): Shift holds the breath
            var hiding = TempMonster.InHidingPlace(this);
            UpdateBreath(hiding, shift && !(noseForShift != null && noseForShift.MayOverload), dt);
            if (hiding) run = false;
            if (TempMonster.LocalWrapped) { input = Vector2.zero; run = false; jump = false; ResetJumpGrace(); } // (the blanket ghost has them)
            if (ViewLocked || PlayerItems.LocalRooted) { input = Vector2.zero; run = false; jump = false; ResetJumpGrace(); } // (outlet harpoon, overdrive nozzle)

            var cap = StartMaxStamina + Mathf.Max(0f, StaminaBonus.Value);
            if (!Mathf.Approximately(cap, MaxStamina))
            {
                if (cap > MaxStamina) Stamina += cap - MaxStamina;
                MaxStamina = cap;
                Stamina = Mathf.Min(Stamina, MaxStamina);
            }

            var running = run && !Exhausted && !Slowed && input != Vector2.zero;
            UpdateLean(Mathf.Clamp(lean, -1f, 1f), running, dt);
            var panting = Exhausted && !HoldingBreath.Value;
            if (Panting.Value != panting) Panting.Value = panting;
            if (running)
            {
                if (!Boosted) Stamina = Mathf.Max(0f, Stamina - StaminaDrain * dt);
                staminaRestAt = Time.time + StaminaRegenDelay;
                if (Stamina <= 0f) Exhausted = true;
            }
            else if (Time.time >= staminaRestAt)
            {
                // crouch charge (shop): stamina comes back twice as fast while crouched
                var regen = StaminaRegen * (crouch && PlayerItems.Level(this, Perk.CrouchCharge) > 0 ? 2f : 1f);
                Stamina = Mathf.Min(MaxStamina, Stamina + regen * dt);
                if (Exhausted && Stamina >= StaminaResume * MaxStamina) Exhausted = false;
            }

            var move = (transform.right * input.x + transform.forward * input.y);
            move = Vector3.ClampMagnitude(move, 1f) * (flat ? FlatSpeed : crouch ? CrouchSpeed : running ? RunSpeed * (PlayerItems.Level(this, Perk.SprintLegs) > 0 ? SprintLegsScale : 1f) : WalkSpeed) * (Slowed ? slowFactor : 1f) * (Limping ? LimpSpeed : 1f);
            Wish = move;
            move += doorSlide; // (round the end of a door leaf that is open as far as it goes)
            doorSlide = Vector3.zero;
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
                KeepInside(before); // (FirstPersonController.Contain)
                if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
                UpdateWedge(dt, move, before, grounded);
                WatchFall(controller.isGrounded);
            }
        }

        // Shouldering a parked car sets its alarm off in one country (StageMap.Bumped).
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (IsSpawned && IsOwner && Mathf.Abs(hit.normal.y) < 0.6f && CoOpHorror.Map.StageMap.Instance != null)
                CoOpHorror.Map.StageMap.Instance.Bumped(hit.collider, new Vector2(controller.velocity.x, controller.velocity.z).magnitude);
        }

        // ---------- wedged ----------
        // Squishy when wedged (2026-12-09 응태): a player who squeezed into a gap between furniture and got stuck
        // there - pinned off the floor, or overlapping what is around them - gets a softer, thinner body, can jump
        // even without a floor under them, so they climb or wriggle out themselves. Never moved for them: the old
        // automatic slip-out (teleport to a free spot) is gone (2026-12-09 응태: it caused glitches). Owner-local;
        // the stance capsule comes back as soon as they are free.
        public const float SqueezeShrink = 0.4f;     // the capsule's radius gives this much when fully squeezed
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
        }

        // The stance body (not squeezed) overlaps something solid that is not this player.
        private bool Wedged()
        {
            var crouched = Crouched.Value;
            var flat = crouched && Flat.Value;
            return !FitsCapsule(transform.position, flat ? FlatCenterY : crouched ? CrouchCenterY : StandCenterY,
                flat ? FlatHeight : crouched ? CrouchHeight : StandHeight, StanceRadius(crouched, flat) * 0.85f);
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
            var step = flat ? 0.08f : crouched ? 0.12f : 0.3f;
            controller.stepOffset = Mathf.Min(step, controller.stepOffset); // (never higher than the body it still has: flat straight to standing)
            if (!Mathf.Approximately(controller.height, height))
            {
                controller.height = height;
                controller.center = new Vector3(0f, flat ? FlatCenterY : crouched ? CrouchCenterY : StandCenterY, 0f);
            }
            controller.stepOffset = step;
            if (AimPivot != null)
            {
                var eye = new Vector3(LeanOffset, (flat ? FlatEyeY : crouched ? CrouchEyeY : StandEyeY) - Mathf.Abs(LeanOffset) * 0.08f, 0f);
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
        // read as "blocked": walking in the open counted as wedged (v0.20.2).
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
            if (Flat.Value && !CrouchClears(transform.position)) return true;
            // a lid shut on a crouching player (a chest, a trunk): squashed flat inside
            if (!crouchFitsHere && FitsCapsule(transform.position, FlatCenterY, FlatHeight, FlatRadius)) return true;
            if (input == Vector2.zero) return false;
            var dir = (transform.right * input.x + transform.forward * input.y).normalized;
            var ahead = transform.position + dir * (CrouchRadius + 0.2f);
            // the crouch bumps into something there, but a flat body slips under it
            if (!CrouchClears(ahead) && FitsCapsule(ahead, FlatCenterY, FlatHeight, FlatRadius) && LowOverhead(ahead)) return true;
            // something thin on the way there (the mid bar of a guard rail), which the look ahead reaches past
            for (var d = 0f; d < CrouchRadius + 0.2f; d += 0.11f)
            {
                var on = transform.position + dir * d;
                if (!FitsCapsule(on, FlatCenterY, FlatHeight, FlatRadius)) return false;
                if (!FitsCapsule(on, CrouchCenterY + 0.05f, CrouchHeight + 0.1f, FlatRadius)) return true;
            }
            return false;
        }

        // Room for the crouch to move through, with the skin the controller keeps over its feet and its head: a gap
        // of 0.52 m (under a guard rail's mid bar) looks high enough for the bare capsule and still stops it.
        private bool CrouchClears(Vector3 root) => FitsCapsule(root, CrouchCenterY + 0.05f, CrouchHeight + 0.1f, CrouchRadius);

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
            if (CoOpHorror.UI.KillScene.Playing) return;    // (it moves the camera itself)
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
                focus = target.transform.position + Vector3.up * 0.3f;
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
            UpdatePrank(cam);
        }

        private void StopSpectating()
        {
            spectating = false;
            SpectatingClient = null;
            CoOpHorror.UI.KillScene.Stop();
            EndPrank();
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
            impulse = Vector3.ClampMagnitude(impulse + new Vector3(velocity.x, 0f, velocity.z), MaxImpulse); // (hits do not pile up)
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
            LetGo();
            fallTop = position.y;
            hangSpent = false;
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
