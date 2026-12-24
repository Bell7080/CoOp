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

        // How soft the player mole is, on a 0..1 scale: 1 = the clips and springs as authored (up to v0.17,
        // "water jelly"), 0 = a rigid statue. 0.1 (2026-12-05: "if it is 10 now, make it 1"): every bone keeps
        // only a tenth of its clip motion around the bind pose (a little more for the legs, so the feet still
        // step, and the arms), the springs lag a tenth as much, and the body leans a tenth as much.
        // Crouching keeps its full pose (it squeezes the mole flat to crawl under furniture).
        public static float PlayerSoftness = 0.1f; // a field so a capture tool can film the old softness side by side

        // Share of each bone's clip motion kept at softness 1 (v0.17's firm core: hips, spine, head).
        private static float AuthoredMotion(string bone) => bone switch
        {
            "Hips" => 0.15f,
            "Spine" => 0.1f,
            "Head" => 0.07f,
            _ => 1f,
        };

        // Bones that must keep moving to read as walking at all, as a share of the clip.
        private static float FloorMotion(string bone) => bone switch
        {
            "LegL" or "LegR" or "FootL" or "FootR" => 0.45f,
            "ArmL1" or "ArmR1" or "ArmL2" or "ArmR2" => 0.2f,
            _ => 0f,
        };

        private struct FirmBone
        {
            public Transform Bone;
            public Vector3 Position, Scale;
            public Quaternion Rotation;
            public float Motion;
        }
        private FirmBone[] firmBody;
        private float crouchSoftness;

        private void CacheFirmBody()
        {
            if (player == null || Animator == null) return;
            var bones = new System.Collections.Generic.List<FirmBone>();
            foreach (var bone in Animator.GetComponentsInChildren<Transform>())
            {
                if (bone == Animator.transform || bone.GetComponent<Renderer>() != null) continue;
                // the nose segments are laid out by MoleRig from their own bind offsets every frame
                if (bone.name.StartsWith("NoseSeg")) continue;
                var motion = Mathf.Max(AuthoredMotion(bone.name) * PlayerSoftness, FloorMotion(bone.name));
                bones.Add(new FirmBone { Bone = bone, Position = bone.localPosition,
                    Rotation = bone.localRotation, Scale = bone.localScale, Motion = motion });
            }
            firmBody = bones.ToArray();
        }

        private void StabilizeBody()
        {
            if (firmBody == null || player == null) return;
            var crouched = player.IsSpawned && player.Crouched.Value;
            crouchSoftness = Mathf.MoveTowards(crouchSoftness, crouched ? 1f : 0f, Time.deltaTime * 8f);
            foreach (var rest in firmBody)
            {
                if (rest.Bone == null) continue;
                var amount = Mathf.Lerp(rest.Motion, 1f, crouchSoftness);
                rest.Bone.localPosition = Vector3.Lerp(rest.Position, rest.Bone.localPosition, amount);
                rest.Bone.localRotation = Quaternion.Slerp(rest.Rotation, rest.Bone.localRotation, amount);
                rest.Bone.localScale = Vector3.Lerp(rest.Scale, rest.Bone.localScale, amount);
            }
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
            CacheFirmBody();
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
            if (Time.time < forcedUntil) { Animator.speed = 1f; return; }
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
            StabilizeBody();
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
