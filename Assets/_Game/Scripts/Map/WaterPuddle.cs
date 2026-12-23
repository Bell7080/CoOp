using System.Collections.Generic;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Map
{
    // Water on the floor of a bathroom, a kitchen or a cellar. A flat sheet with no depth and no collider: nobody
    // bumps into it. Whoever stands in it with a tank at LiveShare or more leaks power into it and it stings
    // everybody within StingRadius (StageMap.Features, host). Every peer lays the same ones (MapBuilder).
    public sealed class WaterPuddle : MonoBehaviour
    {
        public const float LiveShare = 0.6f, LeakPerSecond = 15f, StingRadius = 3f;
        public const int StingPerSecond = 2;

        public float Radius { get; private set; }
        private float[] rim;
        private const int Steps = 28;

        public static WaterPuddle Lay(Transform parent, Material material, Vector3 at, float radius, float turn)
        {
            var go = new GameObject("Water", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at + Vector3.up * 0.012f, Quaternion.Euler(0f, turn, 0f));
            var water = go.AddComponent<WaterPuddle>();
            water.Radius = radius;
            water.rim = new float[Steps];
            for (var i = 0; i < Steps; i++)
            {
                var a = i * Mathf.PI * 2f / Steps;
                water.rim[i] = radius * (0.8f + 0.09f * Mathf.Sin(a * 2f + at.x) + 0.07f * Mathf.Sin(a * 3f + at.z) + 0.04f * Mathf.Sin(a * 5f + at.x * 2f));
            }
            go.GetComponent<MeshFilter>().sharedMesh = water.Sheet();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return water;
        }

        private Mesh Sheet()
        {
            var points = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { Vector2.one * 0.5f };
            var normals = new List<Vector3> { Vector3.up };
            var triangles = new List<int>();
            for (var i = 0; i < Steps; i++)
            {
                var a = i * Mathf.PI * 2f / Steps;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rim[i];
                points.Add(p);
                uv.Add(new Vector2(p.x, p.z) / (Radius * 2f) + Vector2.one * 0.5f);
                normals.Add(Vector3.up);
                triangles.AddRange(new[] { 0, (i + 1) % Steps + 1, i + 1 });
            }
            var mesh = new Mesh { name = "Water" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            return mesh;
        }

        private void OnDestroy()
        {
            if (TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null) DestroyImmediate(f.sharedMesh);
        }

        // Is this spot (feet at floor level) in the water, as it is drawn?
        public bool Holds(Vector3 feet)
        {
            var p = transform.InverseTransformPoint(feet);
            if (Mathf.Abs(p.y) > 0.25f) return false;
            var i = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(p.z, p.x), Mathf.PI * 2f) / (Mathf.PI * 2f) * Steps) % Steps;
            return new Vector2(p.x, p.z).magnitude <= rim[i];
        }

        public static Vector3 Feet(PlayerHealth who) =>
            who.TryGetComponent<CharacterController>(out var c) ? who.transform.TransformPoint(c.center) + Vector3.down * (c.height / 2f) : who.transform.position;
    }
}
