using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Map
{
    // A place on a piece of furniture or a structure where the map generator may put things: a counter top, one
    // shelf of a bookcase, the inside of a cupboard, the deck of a catwalk. The zone is a box whose bottom face is
    // the surface: its transform sits on the surface (local +Y up, local +Z towards the front of the furniture),
    // Size.x / Size.z is the usable area and Size.y the free height above it (the shelf above, the ceiling).
    // The editor kit finds most zones by casting rays down through the model (ElecMoleMapKit), so every shelf
    // of a bookcase is its own zone with its own clearance.
    // Areas narrows which things belong here (a kitchen counter only gets kitchen things even when the counter
    // stands in a shop); None = whatever the room it ends up in allows.
    public sealed class ItemSpawnZone : MonoBehaviour
    {
        public ZoneKind Kind = ZoneKind.Top;
        public MapArea Areas = MapArea.None;
        public Vector3 Size = new(0.6f, 0.6f, 0.4f);
        public int Capacity = 1;                 // most items this zone takes
        public float Margin = 0.04f;             // kept clear along the zone's edges
        public bool AgainstWall;                 // floor spot by a wall: the thing stands square, back to the wall

        // Items already put here this generation (zone-local XZ rectangles: centre and half size).
        private readonly List<Rect> used = new();

        public void Clear() => used.Clear();
        public int Count => used.Count;
        public bool Full => used.Count >= Capacity;

        // the zone's own rooms narrowed to the room it stands in when they share it (a TV cabinet in a living room
        // takes living-room things, not bedroom ones); else its own (a kitchen counter in a shop: kitchen things)
        public MapArea AllowedIn(MapArea room) => Areas == MapArea.None ? room : (Areas & room) != 0 ? Areas & room : Areas;

        // Can an item of this footprint (x wide, z deep) and height stand here?
        public bool Fits(Vector2 footprint, float height) =>
            !Full && height <= Size.y + 0.01f
            && Mathf.Min(footprint.x, footprint.y) <= Mathf.Min(Size.x, Size.z) - 2f * Margin + 0.01f
            && Mathf.Max(footprint.x, footprint.y) <= Mathf.Max(Size.x, Size.z) - 2f * Margin + 0.01f;

        // Pick a free spot for the footprint. The item faces the zone's front (+Z), turned a quarter if it only
        // fits sideways. Returns the world pose of the item's bottom centre.
        public bool TryPlace(Vector2 footprint, float height, System.Random random, out Vector3 position, out Quaternion rotation)
        {
            position = transform.position;
            rotation = transform.rotation;
            if (!Fits(footprint, height)) return false;
            var turned = footprint.x > Size.x - 2f * Margin + 0.01f || footprint.y > Size.z - 2f * Margin + 0.01f;
            var w = turned ? footprint.y : footprint.x;
            var d = turned ? footprint.x : footprint.y;
            var freeX = Mathf.Max(0f, Size.x - 2f * Margin - w);
            var freeZ = Mathf.Max(0f, Size.z - 2f * Margin - d);
            for (var attempt = 0; attempt < 10; attempt++)
            {
                // the first try sits at the front-centre (things are put where you can see them), then random
                var x = attempt == 0 ? 0f : ((float)random.NextDouble() - 0.5f) * freeX;
                var z = AgainstWall ? -freeZ * 0.5f : attempt == 0 ? freeZ * 0.5f : ((float)random.NextDouble() - 0.5f) * freeZ;
                var rect = new Rect(x - w / 2f, z - d / 2f, w, d);
                var clear = true;
                foreach (var r in used) if (r.Overlaps(rect)) { clear = false; break; }
                if (!clear) continue;
                used.Add(rect);
                position = transform.TransformPoint(new Vector3(x, 0f, z));
                var jitter = AgainstWall ? 0f : Kind == ZoneKind.Floor ? (float)random.NextDouble() * 30f - 15f : (float)random.NextDouble() * 10f - 5f;
                rotation = transform.rotation * Quaternion.Euler(0f, (turned ? 90f : 0f) + jitter, 0f);
                return true;
            }
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Kind switch
            {
                ZoneKind.Top => new Color(0.2f, 1f, 0.4f, 0.8f),
                ZoneKind.Shelf => new Color(0.2f, 0.7f, 1f, 0.8f),
                ZoneKind.Inside => new Color(1f, 0.7f, 0.2f, 0.8f),
                _ => new Color(1f, 1f, 1f, 0.5f),
            };
            Gizmos.DrawWireCube(new Vector3(0f, Size.y / 2f, 0f), Size);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * Size.z * 0.6f);
        }
    }
}
