using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Player
{
    // Nobody leaves the map through a wall (2026-12-24, 우성). When something solid ends up inside the movement capsule
    // (a creature running into a player who has their back to a wall), PhysX frees the capsule by moving it the
    // shortest way out, up to 2 m in one frame and straight through whatever is there. Walking never carries the middle
    // of the body across a wall, a floor or a ceiling, so a frame that does is taken back.
    public sealed partial class FirstPersonController
    {
        public const float MaxImpulse = 16f;
        private static RaycastHit[] insideHits = new RaycastHit[64];

        // (development checks) how often it has been needed
        public int KeptInside { get; private set; }

        // Owner, right after the move of this frame.
        private void KeepInside(Vector3 before)
        {
            var middle = transform.TransformVector(controller.center);
            var from = before + middle;
            var way = transform.position + middle - from;
            var length = way.magnitude;
            if (length < 0.02f) return;
            var count = Physics.RaycastNonAlloc(from, way / length, insideHits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!Structure(insideHits[i].collider)) continue;
                controller.enabled = false;
                transform.position = before;
                controller.enabled = true;
                impulse = Vector3.zero;
                KeptInside++;
                return;
            }
        }

        // Part of the building or its furniture: not somebody, not something that moves about (doors swing over people).
        private static bool Structure(Collider c) =>
            c != null && c is not CharacterController && c.attachedRigidbody == null
            && c.GetComponentInParent<PlayerHealth>() == null && c.GetComponentInParent<TempMonster>() == null
            && c.GetComponentInParent<SwingDoor>() == null && c.GetComponentInParent<PoweredDoor>() == null && c.GetComponentInParent<DragOpenable>() == null;
    }
}
