using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A body bleeding (presentation only, on every peer; Corpse adds and starts it). Once it has come to rest
    // after falling, it spills a pool (BloodPool, its own object: it stays where the body bled, whatever happens
    // to the body). Blood oozes off its sides into the pool for a while; carried or swung, it drips steadily from
    // its underside, leaving a trail of splats wherever it goes, a little less as it empties.
    public sealed class CorpseBleed : MonoBehaviour
    {
        public const float PoolLitres = 3f;
        public const float PoolSeconds = 9f;

        public Renderer Body;      // where the drops leave from (its bounds)
        public bool Held;          // set by Corpse (or a capture tool)

        private bool started, spilled;
        private float since, drip, bleedTime;
        private Vector3 last, velocity;

        public void Begin()
        {
            started = true;
            since = 0f;
            last = transform.position;
        }

        private void Update()
        {
            if (!started) return;
            var dt = Time.deltaTime;
            if (dt <= 0f) return;
            since += dt;
            var v = (transform.position - last) / dt;
            last = transform.position;
            if (v.sqrMagnitude > 400f) v = Vector3.zero; // teleports
            velocity = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-10f * dt));

            // the pool: as soon as it lies still (or after a moment, if it keeps sliding)
            if (!spilled && !Held && (since > 1.5f || (since > 0.3f && velocity.magnitude < 0.15f)) && Ground(out var floor))
            {
                spilled = true;
                BloodPool.Spill(floor, PoolLitres, PoolSeconds, transform, Mathf.Abs((int)(floor.x * 1000f) ^ (int)(floor.z * 7919f)));
            }

            // drips: lifted or moving, from the underside; lying, oozing off the sides for a while
            var moving = Held || velocity.magnitude > 0.4f;
            bleedTime += moving ? dt : 0f;
            float rate;
            if (moving) rate = Mathf.Lerp(9f, 2.5f, Mathf.Clamp01(bleedTime / 40f));
            else rate = spilled ? Mathf.Lerp(2.5f, 0f, Mathf.Clamp01((since - 1f) / 10f)) : 0f;
            drip += rate * dt;
            while (drip >= 1f)
            {
                drip -= 1f;
                EmitDrop(moving);
            }
        }

        private void EmitDrop(bool moving)
        {
            var b = Body != null ? Body.bounds : new Bounds(transform.position + Vector3.up * 0.15f, new Vector3(0.9f, 0.3f, 0.9f));
            Vector3 from;
            if (moving)
            {
                // the lowest part of the hanging body
                from = new Vector3(
                    b.center.x + Random.Range(-0.3f, 0.3f) * b.extents.x,
                    b.min.y + 0.02f,
                    b.center.z + Random.Range(-0.3f, 0.3f) * b.extents.z);
            }
            else
            {
                // oozing off its underside, a few centimetres up: it lands in its own pool
                var angle = Random.value * Mathf.PI * 2f;
                var reach = Random.Range(0.2f, 0.45f);
                from = new Vector3(
                    b.center.x + Mathf.Cos(angle) * b.extents.x * reach,
                    b.min.y + Random.Range(0.03f, 0.06f),
                    b.center.z + Mathf.Sin(angle) * b.extents.z * reach);
            }
            var litres = moving ? Random.Range(0.004f, 0.012f) : Random.Range(0.002f, 0.005f);
            var push = moving ? velocity * 0.6f + Random.insideUnitSphere * 0.15f : Vector3.zero;
            BloodDrips.Emit(from, push, litres, transform);
        }

        // The floor under the body (not the body itself).
        private bool Ground(out Vector3 point)
        {
            point = transform.position;
            var hits = Physics.RaycastAll(transform.position + Vector3.up * 0.4f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            var found = false;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || SkinnedHitboxes.IsPlayerBody(h.collider)) continue;
                var body = h.collider.attachedRigidbody;
                if (body != null && !body.isKinematic) continue;
                if (h.distance < best) { best = h.distance; point = h.point; found = true; }
            }
            return found;
        }
    }
}
