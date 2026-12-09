using UnityEngine;

namespace CoOpHorror.Player
{
    // The mole's round eyes roll where the player looks: up and down with the replicated aim pitch (so other
    // players see it too), into turns first, and in small glances while the mole is calm. They can also grow
    // (Size, e.g. for a scare or a surprised look). Each eyeball sits on a pivot at its centre, carried by the bones exactly as its socket's rim is skinned
    // (tools/blender/make_eyeballs.py, ElecMolePrototypeSetup.AttachEyeballs); a sphere turning or growing in
    // place never opens a gap with its socket. Purely presentational; never writes gameplay state.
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

        // How far the eyes may roll (degrees).
        public float MaxPitch = 30f;
        public float MaxYaw = 32f;
        // Share of the aim pitch the eyes show (the body never tilts its head, so the eyes carry it).
        public float PitchShare = 0.6f;
        // Degrees of eye roll per degree/second of body turn (the eyes look into the turn first).
        public float TurnLead = 0.12f;
        public float Smoothing = 0.05f;

        // Eye size: 1 = as modelled. Set it from gameplay or effects; the eyes ease towards it.
        [Range(0.5f, 2f)] public float Size = 1f;
        public float SizeSmoothing = 0.08f;

        private FirstPersonController motor;
        private Quaternion leftRest, rightRest;
        private Vector3 leftScale, rightScale;
        private Vector2 look, lookVelocity, glance;
        private float lastYaw, nextGlance, size = 1f, sizeVelocity;
        private bool ready;

        private void Awake()
        {
            motor = GetComponent<FirstPersonController>();
            if (LeftEye != null) { leftRest = LeftEye.localRotation; leftScale = LeftEye.localScale; }
            if (RightEye != null) { rightRest = RightEye.localRotation; rightScale = RightEye.localScale; }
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
            Apply(look, size);
        }

        // Puts the eyes in their sockets for the current pose, rolled by look (degrees: x down, y right) and
        // scaled by scale. Public so editor tools can pose them.
        public void Apply(Vector2 look, float scale)
        {
            if (!ready) Awake();
            var roll = Quaternion.Euler(look.x, look.y, 0f);
            if (LeftSkin.Valid && RightSkin.Valid)
            {
                // where the sockets' openings are this frame (as the skinning puts them)
                Place(LeftEye, LeftSkin.Pose(), LeftCentre, roll);
                Place(RightEye, RightSkin.Pose(), RightCentre, roll);
            }
            else
            {
                if (LeftEye != null) LeftEye.localRotation = leftRest * roll;
                if (RightEye != null) RightEye.localRotation = rightRest * roll;
            }
            if (LeftEye != null) LeftEye.localScale = leftScale * scale;
            if (RightEye != null) RightEye.localScale = rightScale * scale;
        }

        private void Place(Transform eye, Matrix4x4 m, Vector3 centre, Quaternion roll)
        {
            if (eye == null) return;
            var frame = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)) * RestRotation;
            eye.SetPositionAndRotation(m.MultiplyPoint3x4(centre), frame * roll);
        }
    }
}
