using CoOpHorror.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.Gameplay
{
    // The shop's root in the scene (built by CoOp/Setup/Build ElecMole shop): where players arrive. Plain
    // MonoBehaviour; the machines inside are their own network objects.
    public sealed class ShopArea : MonoBehaviour
    {
        public static ShopArea Instance { get; private set; }

        public Transform[] Arrivals;   // one per player slot, facing into the shop
        public Transform[] Lamps;      // its ceiling lamps: they clear the dark like the houses' own (PowerLamp.Publish)

        public const float LampReach = 10f;   // metres of cleared dark round each

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public (Vector3 position, float yaw) Arrival(int index)
        {
            if (Arrivals == null || Arrivals.Length == 0) return (transform.position + Vector3.up * 1.05f, transform.eulerAngles.y);
            var t = Arrivals[Mathf.Abs(index) % Arrivals.Length];
            return (t.position, t.eulerAngles.y);
        }
    }
}
