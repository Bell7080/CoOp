using UnityEngine;

namespace CoOpHorror.Map
{
    // A mesh made for this one object while the game runs: it goes when the object goes (a new stage, a new map).
    public sealed class BuiltMesh : MonoBehaviour
    {
        public Mesh Mesh;

        private void OnDestroy()
        {
            if (Mesh == null) return;
            if (Application.isPlaying) Destroy(Mesh); else DestroyImmediate(Mesh);
        }
    }
}
