using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Baked convex hulls of one source mesh (ElecMoleHitboxes, CoOp/Hitboxes/Bake). A rigid mesh keeps its pieces
    // (Bone empty, in the mesh's own space); a skinned mesh keeps one hull per bone, in that bone's space.
    // Source* lets the audit and the runtime tell a hull set made for an older version of the mesh.
    public sealed class HullSet : ScriptableObject
    {
        [System.Serializable]
        public struct Entry
        {
            public string Bone;
            public Mesh Hull;
        }

        public string Source;
        public int SourceVertexCount;
        public Vector3 SourceBoundsSize;
        public Entry[] Hulls = System.Array.Empty<Entry>();

        public bool Matches(Mesh mesh) =>
            mesh != null && mesh.vertexCount == SourceVertexCount && (mesh.bounds.size - SourceBoundsSize).sqrMagnitude < 1e-8f;

        public static string ResourceKey(Mesh mesh) => "Hitboxes/" + Sanitize(mesh.name);

        public static string Sanitize(string name)
        {
            var chars = name.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '_' && chars[i] != '-') chars[i] = '_';
            return new string(chars);
        }
    }
}
