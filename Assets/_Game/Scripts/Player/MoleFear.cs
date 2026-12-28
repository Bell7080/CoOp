using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Player
{
    // A mole that can see a creature hunting close by is scared: big eyes, paws to its face, shivering (MoleRig,
    // MoleEyeballs). Only for a creature that is really chasing and in plain sight, so a frightened mole never gives away
    // one that is hidden behind a wall or still pretending to be an appliance. Worked out on every peer from replicated
    // positions. Purely presentational; never writes gameplay state.
    public sealed class MoleFear : MonoBehaviour
    {
        public const float Near = 3f, Far = 8f;     // metres: fully scared, not at all
        public const float EyeGrowth = 0.3f;
        private const float LookEvery = 0.2f;

        private FirstPersonController motor;
        private PlayerHealth health;
        private MoleRig rig;
        private MoleEyeballs eyes;
        private float wanted, fear, nextLook;

        private void Awake()
        {
            motor = GetComponent<FirstPersonController>();
            health = GetComponent<PlayerHealth>();
            rig = GetComponent<MoleRig>();
            eyes = GetComponent<MoleEyeballs>();
            nextLook = Time.time + Random.value * LookEvery;
        }

        private void Update()
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + LookEvery;
                wanted = motor != null && motor.IsSpawned && (health == null || !health.IsDead.Value) ? Look() : 0f;
            }
            // quickly scared, slowly calm again
            fear = Mathf.MoveTowards(fear, wanted, Time.deltaTime * (wanted > fear ? 4f : 0.7f));
            if (rig != null) rig.Fear = fear;
            if (eyes != null) eyes.Size = 1f + EyeGrowth * fear;
        }

        private float Look()
        {
            var most = 0f;
            var eye = motor.HeadPoint;
            foreach (var m in TempMonster.All)
            {
                if (m == null || !m.IsSpawned || m.PoweredDown || !m.Chasing.Value) continue;
                var way = m.transform.position + Vector3.up * 0.6f - eye;
                var far = way.magnitude;
                if (far > Far || far < 0.01f) continue;
                var scare = Mathf.InverseLerp(Far, Near, far);
                if (scare <= most) continue;
                if (Physics.Raycast(eye, way / far, out var hit, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(m.transform) && !SkinnedHitboxes.IsPlayerBody(hit.collider)) continue;
                most = scare;
            }
            return most;
        }
    }
}
