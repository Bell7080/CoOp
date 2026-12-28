using System;
using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Plays the Blender-made clips (Idle / Walk / Run or Chase / Crouch / Attack) on a rigged model from what
    // every peer can see: how fast the root actually moves, the replicated crouch flag (players) and the
    // replicated chase flag (monsters). Floppy chains (the mole's nose and arms) get spring lag on top of the
    // clip in LateUpdate. Purely presentational; never writes gameplay state.
    public sealed class RigAnimator : MonoBehaviour
    {
        [Serializable]
        public struct FloppyChain
        {
            public Transform[] Bones;   // root first; each bone's child is its tip
            public float Stiffness;     // spring strength (higher = follows the clip more tightly)
            public float Damping;
            public float Gravity;       // extra droop, metres/s²
        }

        public Animator Animator;
        public Transform MotionRoot;    // whose movement drives the clips (defaults to the parent object)
        public string IdleState = "Idle";
        public string MoveState = "Walk";
        public string FastState = "Run";
        public string CrouchState = "";
        public string AttackState = "";
        public float AttackLead;            // seconds into the attack clip that a burst (PlayOnce) starts: past its wind-up
        public float MoveSpeed = 0.25f;     // m/s above which the move clip plays
        public float FastSpeed = 4.5f;      // m/s above which the fast clip plays
        public float ClipSpeedPerMetre = 0.45f; // move clip playback speed per m/s (1 / stride length per cycle)
        public float FastClipSpeedPerMetre = -1f; // the fast clip's own stride; -1 = same as the move clip
        // Steps: a thump per footfall (contacts per clip cycle), e.g. the TV's hops. 0 = silent.
        public int StepsPerCycle;
        public float StepVolume = 0.35f;
        private float stepPhase;
        public float Fade = 0.15f;
        public FloppyChain[] Floppy;

        private FirstPersonController player;
        private TempMonster monster;
        private Vector3 last;
        private float speed;
        private string current;
        private string forced;
        private float forcedUntil;

        // Plays a state for a moment over the movement-driven choice (attack bursts).
        public void PlayOnce(string state, float seconds)
        {
            if (string.IsNullOrEmpty(state) || Animator == null) return;
            if (monster != null && monster.Kind == CreatureKind.TvWalker && monster.HeldClip != null) return; // (its attacks have clips of their own)
            forced = state;
            forcedUntil = Time.time + seconds;
            current = state;
            Animator.speed = 1f;
            Animator.CrossFadeInFixedTime(state, 0.05f, 0, state == AttackState ? AttackLead : 0f);
        }

        // How far the player mole's springs (Floppy) lag, 0..1. 0.1 since 2026-12-05 ("if it is 10 now, make it 1").
        // The clips themselves need no damping since 2026-12-28: they move the body as one firm piece and never bend it.
        public static float PlayerSoftness = 0.1f; // a field so a capture tool can film the old softness side by side

        // ---------- the player mole ----------
        // Its clips (tools/blender/make_mole_motion.py) are picked from what every peer sees of it: how it moves, whether
        // there is floor under it (PlayerFoley), hanging over a pit. Walking clips follow PlayerFoley's step count, so a
        // foot is on the floor exactly when it is heard, and it stays where it came down.
        private const float LandSeconds = 0.4f, FallAfter = 0.16f, RiseAfter = 0.06f;
        private PlayerFoley foley;
        private float rise, hangingSince;
        private bool climbing;

        private static float ClipSeconds(string clip) => clip == "CrouchWalk" ? 1.6f : 0.8f; // of the walking clips

        private void PlayerClip(float dt, float up)
        {
            if (foley == null) foley = player.GetComponent<PlayerFoley>();
            rise = Mathf.Lerp(rise, Mathf.Abs(up) > 30f ? 0f : up, 1f - Mathf.Exp(-12f * dt));
            var hanging = player.Hanging.Value;
            if (!hanging) { hangingSince = Time.time; climbing = false; }
            else if (player.Climbing || (rise > 1.2f && Time.time - hangingSince > 0.4f)) climbing = true;
            var air = foley != null ? foley.AirTime : 0f;
            var running = speed > PlayerFoley.RunFrom + (current == FastState ? -0.15f : 0.05f);
            var moving = speed > (current == IdleState || current == "Crouch" ? MoveSpeed * 1.5f : MoveSpeed);
            string next;
            if (hanging) next = climbing ? "Climb" : "Hang";
            else if (player.Crouched.Value) next = moving ? "CrouchWalk" : "Crouch";
            else if (rise > 0.6f && air > RiseAfter) next = "Jump";
            else if (air > FallAfter) next = "Fall";
            else if (!moving && foley != null && Time.time - foley.LandedAt < LandSeconds) next = "Land";
            else next = !moving ? IdleState : running ? FastState : MoveState;

            var walking = next == MoveState || next == FastState || next == "CrouchWalk";
            var phase = walking && foley != null ? Mathf.Repeat(foley.StepPhase, 1f) : 0f;
            if (next != current)
            {
                current = next;
                Animator.CrossFadeInFixedTime(next, next == "Land" ? 0.05f : next == "Jump" ? 0.08f : Fade, 0, phase * ClipSeconds(next));
            }
            if (!walking) { Animator.speed = 1f; return; }
            var stride = next == "CrouchWalk" ? PlayerFoley.CrawlStride : next == FastState ? PlayerFoley.RunStride : PlayerFoley.WalkStride;
            var state = Animator.IsInTransition(0) ? Animator.GetNextAnimatorStateInfo(0) : Animator.GetCurrentAnimatorStateInfo(0);
            var off = state.IsName(next) ? Mathf.Repeat(phase - state.normalizedTime + 0.5f, 1f) - 0.5f : 0f; // (cycles behind the steps)
            Animator.speed = Mathf.Clamp((speed / stride + off * 8f) * ClipSeconds(next), 0f, 4f);
        }

        private Vector3[][] tipPositions;
        private Vector3[][] tipVelocities;

        private void Awake()
        {
            if (MotionRoot == null) MotionRoot = transform.parent != null ? transform.root : transform;
            player = MotionRoot.GetComponent<FirstPersonController>();
            monster = MotionRoot.GetComponent<TempMonster>();
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            last = MotionRoot.position;
        }

        private void OnEnable()
        {
            current = null;
            tipPositions = null;
        }

        private void Update()
        {
            if (Animator == null || Animator.runtimeAnimatorController == null) return;
            var dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var moved = MotionRoot.position - last;
            last = MotionRoot.position;
            // Monsters count climbing too (the clock spider going up a wall); players only ground speed.
            var flat = (monster != null ? moved.magnitude : new Vector2(moved.x, moved.z).magnitude) / dt;
            if (flat > 30f) flat = 0f; // teleports
            speed = Mathf.Lerp(speed, flat, 1f - Mathf.Exp(-10f * dt));

            var crouched = player != null && player.IsSpawned && player.Crouched.Value;
            var chasing = monster != null && monster.IsSpawned && monster.Chasing.Value;
            string next;
            // Powered down (drained flat, or the fan lying still as a fake appliance): frozen like a prop.
            // (the TV has a clip of its own for dying)
            var tv = monster != null && monster.Kind == CreatureKind.TvWalker;
            if (monster != null && monster.PoweredDown && !tv) { Animator.speed = 0f; return; }
            if (monster != null && monster.Flinching) { Animator.speed = 0f; return; }   // (struck: it locks up for a moment)
            Limp();
            var held = monster != null ? monster.HeldClip : null;   // (plugged in, wrapped round somebody, whistling)
            if (held != null)
            {
                forcedUntil = 0f;
                Animator.speed = monster.HeldSpeed;
                if (monster.HeldSteps && current == held) Footfall(1.15f);
                if (current == held) return;
                current = held;
                Animator.CrossFadeInFixedTime(held, monster.HeldFade, 0, 0f);
                return;
            }
            if (player != null && speed > 0.8f) forcedUntil = 0f; // (a player who walks off does not finish it)
            if (Time.time < forcedUntil) { Animator.speed = 1f; return; }
            if (player != null && player.IsSpawned) { PlayerClip(dt, moved.y / dt); return; }
            if (crouched && !string.IsNullOrEmpty(CrouchState)) next = CrouchState;
            else if (chasing && !tv && speed < MoveSpeed && !string.IsNullOrEmpty(AttackState)) next = AttackState;
            // A little hysteresis round each threshold: a remote body's speed (from interpolated network positions)
            // wobbles, and without it the clips flicker between walk and run (or idle and walk) every few frames.
            else if (speed < (current == IdleState ? MoveSpeed * 1.5f : MoveSpeed)) next = IdleState;
            else if (chasing || speed > (current == FastState ? FastSpeed - 0.75f : FastSpeed)) next = FastState;
            else next = MoveState;

            if (next != current)
            {
                current = next;
                Animator.CrossFadeInFixedTime(next, Fade);
            }
            var moving = next == MoveState || next == FastState;
            // Playback follows the ground speed so hands and feet don't skate.
            var perMetre = next == FastState && FastClipSpeedPerMetre > 0f ? FastClipSpeedPerMetre : ClipSpeedPerMetre;
            Animator.speed = moving ? Mathf.Clamp(speed * perMetre, 0.4f, 2.6f) : crouched ? Mathf.Clamp(0.5f + speed * 0.6f, 0.5f, 2f) : 1f;
            if (moving && limp > 0f) Animator.speed *= 1f + 0.55f * limp * Mathf.Sin(limpPhase); // drags one leg
            if (StepsPerCycle > 0 && moving) Footfall(next == FastState ? 1.15f : 0.85f);
        }

        private void Footfall(float pitch)
        {
            if (StepsPerCycle <= 0) return;
            var cycles = Animator.GetCurrentAnimatorStateInfo(0).normalizedTime * StepsPerCycle;
            if (Mathf.Floor(cycles) != Mathf.Floor(stepPhase)) ProtoAudio.PlayPitched(monster != null ? monster.StepSound : ProtoSound.Clunk, MotionRoot.position, StepVolume, pitch);
            stepPhase = cycles;
        }

        // A creature running out of power (TempMonster.Weakness): every other step is a stumble, the body dipping to
        // one side. The clock spider's feet are planted on their own (SpiderLegs), so it only slows.
        private float limp, limpPhase;
        private Quaternion upright;
        private bool uprightKnown;

        private void Limp()
        {
            if (monster == null) return;
            limp = Mathf.MoveTowards(limp, monster.Weakness / 3f, Time.deltaTime);
            if (monster.Kind == CreatureKind.ClockSpider || (limp <= 0f && !uprightKnown)) return;
            if (!uprightKnown) { upright = Animator.transform.localRotation; uprightKnown = true; }
            limpPhase += Time.deltaTime * (speed > MoveSpeed ? 5.5f : 1.2f);
            var dip = Mathf.Max(0f, Mathf.Sin(limpPhase));
            Animator.transform.localRotation = Quaternion.Euler(4f * limp * dip, 0f, 9f * limp * dip) * upright;
        }

        // Spring lag: each bone's tip trails its animated position and the bone turns to follow it.
        private void LateUpdate()
        {
            if (Floppy == null || Floppy.Length == 0) return;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            var springShare = player != null ? PlayerSoftness : 1f;
            if (tipPositions == null || tipPositions.Length != Floppy.Length)
            {
                tipPositions = new Vector3[Floppy.Length][];
                tipVelocities = new Vector3[Floppy.Length][];
            }
            for (var c = 0; c < Floppy.Length; c++)
            {
                var chain = Floppy[c];
                if (chain.Bones == null) continue;
                if (tipPositions[c] == null || tipPositions[c].Length != chain.Bones.Length)
                {
                    tipPositions[c] = new Vector3[chain.Bones.Length];
                    tipVelocities[c] = new Vector3[chain.Bones.Length];
                    for (var i = 0; i < chain.Bones.Length; i++) tipPositions[c][i] = Tip(chain.Bones[i]);
                }
                for (var i = 0; i < chain.Bones.Length; i++)
                {
                    var bone = chain.Bones[i];
                    if (bone == null) continue;
                    var target = Tip(bone);
                    var p = tipPositions[c][i];
                    var v = tipVelocities[c][i];
                    v += ((target - p) * chain.Stiffness + Vector3.down * chain.Gravity) * dt;
                    v *= Mathf.Exp(-chain.Damping * dt);
                    p += v * dt;
                    // keep the bone's length
                    var length = Vector3.Distance(bone.position, target);
                    p = bone.position + (p - bone.position).normalized * length;
                    tipPositions[c][i] = p;
                    tipVelocities[c][i] = v;
                    var from = target - bone.position;
                    var to = p - bone.position;
                    if (from.sqrMagnitude > 1e-8f && to.sqrMagnitude > 1e-8f)
                        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), springShare) * bone.rotation;
                }
            }
        }

        private static Vector3 Tip(Transform bone)
        {
            if (bone.childCount > 0) return bone.GetChild(0).position;
            return bone.position + bone.up * 0.1f; // FBX bones point along local Y
        }
    }
}
