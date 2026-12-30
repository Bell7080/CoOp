using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Player
{
    // Placeholder ElecMole: a firm mole alien (round body, snout, little ears, glowing antenna)
    // with two paws under the aim pivot for first person. It squashes and stretches with movement, jumps and
    // crouching (squeezed flat to crawl under furniture). A dead player is an invisible ghost (their body is
    // a separate Corpse object). Purely presentational; never writes gameplay state.
    public sealed class PlayerAvatarVisual : MonoBehaviour
    {
        public Transform BodyRoot;      // squash pivot at the feet
        public Renderer[] Skin;         // tinted with the player's colour
        public Renderer[] Details;      // eyes, blush: own colours
        public Renderer[] Nose;         // the player's colour, muted
        public Renderer FirstPersonArms; // the body's own arms cut out of its mesh, shown to the owner only
        public Transform AimPivot;
        public Transform LeftFist;      // paws
        public Transform RightFist;
        // Legacy (v0.2 capsule avatar); unused when BodyRoot is set.
        public Renderer Body;
        public Renderer Head;

        // Hidden under furniture the body is pressed flatter, but it keeps its shape.
        private static readonly Vector3 Crouched = new(1.12f, 0.64f, 1.1f);
        private static readonly Vector3 Boxed = new(0.44f, 0.62f, 0.3f);         // locked up in the clock man's case
        private static readonly Vector3 Flattened = new(1.3f, 0.34f, 1.25f);   // squeezed under a bed (FirstPersonController.Flat)

        // Player colours, like the concept art: teal, purple, magenta, orange, sky, lime, yellow, coral.
        private static readonly Color[] Palette =
        {
            new(0.3f, 0.78f, 0.68f), new(0.6f, 0.45f, 0.92f), new(0.92f, 0.4f, 0.66f), new(0.98f, 0.62f, 0.3f),
            new(0.42f, 0.68f, 0.98f), new(0.62f, 0.86f, 0.36f), new(0.98f, 0.86f, 0.36f), new(0.98f, 0.48f, 0.45f),
        };

        private float flashUntil;
        private Color bodyColor = Color.white, handColor = Color.white, noseColor = Color.white;
        private MaterialPropertyBlock block;
        private bool isOwnerView;
        private FirstPersonController motor;
        private PlayerFoley foley;
        private float limp;
        private Vector3 lastPosition;
        private Vector3 squash = Vector3.one;
        private Vector3 squashVelocity;
        private Vector3 lastVelocity, smoothedAccel;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            motor = GetComponent<FirstPersonController>();
            if (BodyRoot != null) BodyRoot.localScale = squash * FirstPersonController.BodyScale;
            lastPosition = transform.position;
            var outline = GetComponent<CharacterOutline>();
            if (outline == null) outline = gameObject.AddComponent<CharacterOutline>(); // optional look, F2
            outline.Skip = FirstPersonArms;
            outline.Apply();
            if (GetComponent<MoleFear>() == null) gameObject.AddComponent<MoleFear>();
        }

        public void Configure(bool ownerView, ulong ownerId)
        {
            isOwnerView = ownerView;
            bodyColor = Palette[(int)(ownerId % (ulong)Palette.Length)];
            handColor = bodyColor; // the first-person hands are the body's own arms
            var grey = bodyColor.grayscale;
            noseColor = bodyColor; // one nose, the same skin as the head it grows from (no colour break)
            noseColor.a = 1f;
            // The rigged mole is drawn whole for its owner too: the first-person camera sits just in front of
            // the face (FirstPersonController.FaceOffset), so looking down you see your own body as everyone
            // else does - no cut-out arms or nose ends. Only the primitive fallback body (no rig) keeps the old
            // view from inside the head, where it may only cast its shadow.
            var mode = ownerView && BodyRoot == null ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            if (Skin != null) foreach (var r in Skin) if (r != null) r.shadowCastingMode = mode;
            // eyes and cheeks stay drawn for the owner too: hidden, their sockets in the body showed as black holes
            if (Details != null) foreach (var r in Details) if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
            if (Nose != null) foreach (var r in Nose) if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
            if (FirstPersonArms != null) FirstPersonArms.enabled = false; // legacy cut-out arms: not needed any more
            ownBodyHidden = false; // (drawn again above; HideOwnBodyWhileCrouched re-applies)
            if (BodyRoot == null)
            {
                if (Body != null) Body.shadowCastingMode = mode;
                if (Head != null) Head.shadowCastingMode = mode;
            }
            ShowPaws(true);
            ApplyColors(false);
        }

        public void SetDead(bool dead)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = !dead;
            if (FirstPersonArms != null) FirstPersonArms.enabled = false;
            if (!dead) ShowPaws(true);
        }

        // The old stand-in first-person paws: only for the primitive fallback body (the rigged model shows its
        // own arms in first person too).
        private void ShowPaws(bool alive)
        {
            foreach (var paw in new[] { LeftFist, RightFist })
                if (paw != null)
                    foreach (var r in paw.GetComponentsInChildren<Renderer>(true)) r.enabled = alive && BodyRoot == null;
        }

        public void Flash() => flashUntil = Time.time + 0.18f;

        // Hit: knocked back a little, arms up, eyes shut (and the red flash).
        public void Hurt()
        {
            Flash();
            if (TryGetComponent<MoleRig>(out var body)) body.Flinch();
            if (TryGetComponent<MoleEyeballs>(out var eyes)) eyes.Squeeze(0.25f);
        }

        // Back in the body: it rises from the flat lump it was, hops up and shakes itself.
        public const float ReviveSeconds = 1.2f;
        private float risingUntil;
        public bool Rising => Time.time < risingUntil + 0.4f;
        public void Revived()
        {
            if (BodyRoot == null) return;
            squash = Flattened;
            squashVelocity = Vector3.zero;
            risingUntil = Time.time + 0.6f;
            var rig = GetComponentInChildren<CoOpHorror.Gameplay.RigAnimator>();
            if (rig != null) rig.PlayOnce("Revive", ReviveSeconds);
        }

        public Color NoseColor => noseColor;

        // This mole is the local player's own (seen from its first-person camera).
        public bool IsOwnerView => isOwnerView;

        // Crouched, the owner sees only the shadow of their own body and head (HideOwnBodyWhileCrouched).
        public bool OwnBodyHidden => ownBodyHidden;

        // While power flows through the nose (PlayerNose) it glows in this colour, pulsing.
        public Color? NoseFlowTint { get; set; }

        // 0..1: how blissed out on power the mole is (MoleEyeballs, while the nose drinks in). The skin keeps the
        // player's own colour; MoleRig raises the arms with it, and the power shows as yellow gulps up the nose.
        public float Bliss { get; set; }

        // Crouched, the camera sits low (FirstPersonController.CrouchEyeY) inside the squashed body and under the
        // snout, which then filled the owner's whole view. While crouched (and until the eye is back up) the owner
        // sees only the body's shadow; the nose is drawn while it reaches out (2026-12-06, MoleOwnNose).
        private bool ownBodyHidden;
        private MoleRig moleRig;

        private void HideOwnBodyWhileCrouched()
        {
            if (!isOwnerView || BodyRoot == null || motor == null) return;
            var low = (motor.IsSpawned && motor.Crouched.Value)
                || (AimPivot != null && AimPivot.localPosition.y < FirstPersonController.StandEyeY - 0.05f);
            // (hanging by the nose the snout is drawn out right through the eye: you looked into your own head, 2026-12-28)
            if (moleRig == null) moleRig = GetComponent<MoleRig>();
            low |= moleRig != null && moleRig.HeldByNose;
            if (low != ownBodyHidden)
            {
                ownBodyHidden = low;
                var mode = low ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                if (Skin != null) foreach (var r in Skin) if (r != null) r.shadowCastingMode = mode;
                if (Details != null) foreach (var r in Details) if (r != null) r.shadowCastingMode = mode;
            }
        }

        private void Update()
        {
            ApplyColors(Time.time < flashUntil);
            if (BodyRoot == null) return;
            HideOwnBodyWhileCrouched();

            // Firm jelly: the body barely wobbles by itself, but leans and squashes against sudden changes of
            // movement (inertia), then settles quickly without losing the face silhouette. Works for remote players too (from the replicated motion).
            var dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var velocity = (transform.position - lastPosition) / dt;
            lastPosition = transform.position;
            if (velocity.sqrMagnitude > 900f) velocity = lastVelocity; // teleports
            var accel = (velocity - lastVelocity) / dt;
            lastVelocity = velocity;
            smoothedAccel = Vector3.Lerp(smoothedAccel, Vector3.ClampMagnitude(accel, 40f), 1f - Mathf.Exp(-12f * dt));
            var flat = new Vector2(velocity.x, velocity.z).magnitude;
            Vector3 target;
            if (motor != null && motor.IsSpawned && CoOpHorror.Gameplay.TempMonster.JailerOf(motor.NetworkObjectId) != null) target = Boxed;
            else if (motor != null && motor.IsSpawned && motor.Crouched.Value) target = motor.Flat.Value ? Flattened : Crouched;
            else
            {
                // firm jelly: it keeps its shape, only a hint of give
                // firm, viscous jelly: the body keeps its shape while moving (only crouching squeezes it)
                var stretch = 0f;
                var wobble = 0f;
                var jolt = 0f;
                target = new Vector3(1f - stretch * 0.5f - wobble + jolt, 1f + stretch + wobble - jolt, 1f - stretch * 0.5f - wobble + jolt);
            }
            squash = Vector3.SmoothDamp(squash, target, ref squashVelocity, Time.time < risingUntil ? 0.11f : 0.05f, 40f, dt);
            BodyRoot.localScale = squash * FirstPersonController.BodyScale;

            // No lean from moving (2026-12-09): the model stays upright as modelled; only crouching squeezes it.
            // (v0.27: it tips over its feet to lean round a corner, and sinks onto the bad leg when badly hurt)
            var roll = motor != null ? -motor.LeanAngle : 0f;
            if (motor != null && motor.Limping && !motor.Crouched.Value)
            {
                if (foley == null) foley = GetComponent<PlayerFoley>();
                limp = Mathf.MoveTowards(limp, flat > 0.3f ? 1f : 0.35f, dt * 4f);
                var step = foley != null ? foley.StepPhase * Mathf.PI : 0f;
                roll -= limp * (flat > 0.3f ? 7f * Mathf.Max(0f, -Mathf.Sin(step)) + 2f : 4f);
            }
            else limp = 0f;
            BodyRoot.localRotation = Quaternion.Euler(0f, 0f, roll);
        }

        private void ApplyColors(bool flashing)
        {
            if (block == null) block = new MaterialPropertyBlock();
            var red = new Color(1f, 0.15f, 0.1f);
            var skin = flashing ? red : bodyColor;
            if (Skin != null) foreach (var r in Skin) Tint(r, skin);
            Tint(FirstPersonArms, skin);
            var nose = noseColor;
            if (NoseFlowTint.HasValue) nose = Color.Lerp(noseColor, NoseFlowTint.Value, 0.35f + 0.25f * Mathf.Sin(Time.time * 18f));
            if (Nose != null) foreach (var r in Nose) Tint(r, flashing ? red : nose);
            if (BodyRoot == null)
            {
                Tint(Body, skin);
                Tint(Head, skin);
            }
            var paw = flashing && !isOwnerView ? red : handColor;
            Tint(LeftFist != null ? LeftFist.GetComponentInChildren<Renderer>() : null, paw);
            Tint(RightFist != null ? RightFist.GetComponentInChildren<Renderer>() : null, paw);
        }

        private void Tint(Renderer r, Color c)
        {
            if (r == null) return;
            block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(block);
        }
    }
}
