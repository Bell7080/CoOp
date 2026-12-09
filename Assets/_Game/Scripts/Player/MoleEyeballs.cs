using UnityEngine;

namespace CoOpHorror.Player
{
    // The mole's eyes look around: the iris rolls where the player looks (the replicated aim pitch, so other
    // players see it too), leads into turns, and glances about a little while the mole is calm.
    // Each eye is its own skinned mesh with its own texture (tools/blender/make_eyeballs.py,
    // ElecMolePrototypeSetup.AttachEyeballs); the eye outline never moves, so it always joins the face cleanly.
    // The iris rolls by sliding that texture inside it. Purely presentational; never writes gameplay state.
    public sealed class MoleEyeballs : MonoBehaviour
    {
        public Renderer[] Eyes;

        // How far the eyes may look (degrees) and how far that slides the iris (UV per degree): at the limit the
        // iris still stays inside the eye.
        public float MaxPitch = 9f;
        public float MaxYaw = 10f;
        public float UvPerDegree = 0.012f;
        // Share of the aim pitch the eyes show (the body never tilts its head, so the eyes carry it).
        public float PitchShare = 0.3f;
        // Degrees of eye roll per degree/second of body turn (the eyes look into the turn first).
        public float TurnLead = 0.04f;
        public float Smoothing = 0.06f;

        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");
        private FirstPersonController motor;
        private MaterialPropertyBlock block;
        private Vector2 look, lookVelocity, glance;
        private float lastYaw, nextGlance;

        private void Awake()
        {
            motor = GetComponent<FirstPersonController>();
            block = new MaterialPropertyBlock();
            lastYaw = transform.eulerAngles.y;
        }

        private void LateUpdate()
        {
            if (Eyes == null || Eyes.Length == 0) return;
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
                glance = Random.value < 0.35f ? Vector2.zero : new Vector2(Random.Range(-3f, 3f), Random.Range(-5f, 5f));
            }
            var calm = Mathf.Clamp01(1f - Mathf.Abs(turnRate) / 90f);

            var target = new Vector2(
                Mathf.Clamp(aimPitch * PitchShare + glance.x * calm, -MaxPitch, MaxPitch),
                Mathf.Clamp(turnRate * TurnLead + glance.y * calm, -MaxYaw, MaxYaw));
            look = Vector2.SmoothDamp(look, target, ref lookVelocity, Smoothing, 1000f, dt);

            // The eye UVs run across the eye to the mole's left (u) and up (v); sampling further along u moves
            // the iris to the mole's right, sampling further up v moves it down.
            block.SetVector(BaseMapSt, new Vector4(1f, 1f, look.y * UvPerDegree, look.x * UvPerDegree));
            foreach (var eye in Eyes)
                if (eye != null) eye.SetPropertyBlock(block);
        }
    }
}
