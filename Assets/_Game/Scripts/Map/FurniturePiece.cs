using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Map
{
    // A piece of furniture (or a big prop) the map generator can put in a room. The prefab's pivot is on the
    // floor at the middle of its footprint, local +Z is its front. Built by the editor kit (ElecMoleMapKit) from
    // a CC0 model with a fitted collider and its item spawn zones as children.
    public sealed class FurniturePiece : MonoBehaviour
    {
        public string Id;
        public Vector2 Footprint = new(1f, 0.6f);   // x wide, z deep (metres)
        public float Height = 1f;
        public FurniturePlacement Placement = FurniturePlacement.Wall;
        public MapArea Areas = MapArea.Any;          // rooms it belongs in
        public float FrontClearance = 0.9f;          // kept free in front of it (to reach the zones / sit down)
        public bool Openable;                        // has doors that open (Inside zones are only used then)

        private ItemSpawnZone[] zones;

        public IReadOnlyList<ItemSpawnZone> Zones
        {
            get
            {
                if (zones == null) zones = GetComponentsInChildren<ItemSpawnZone>(true);
                return zones;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
            Gizmos.DrawWireCube(new Vector3(0f, Height / 2f, 0f), new Vector3(Footprint.x, Height, Footprint.y));
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.4f);
            Gizmos.DrawWireCube(new Vector3(0f, 0.01f, Footprint.y / 2f + FrontClearance / 2f), new Vector3(Footprint.x, 0.02f, FrontClearance));
        }
    }
}
