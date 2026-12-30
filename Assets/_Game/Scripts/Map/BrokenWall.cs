using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

namespace CoOpHorror.Map
{
    // Puts a BrokenWallShape into the map: the plaster in the wall's own material and the masonry behind it, each its
    // own mesh and its own (concave) collider, so the hole is exactly as open as it looks. Local on every peer.
    public static class BrokenWall
    {
        public const string MeshPrefix = "BrokenWall_";      // SurfaceLibrary gives these the materials of plain boxes
        public const string MasonryName = "Masonry";         // (not "Wall": MapDecor hangs nothing on bare bricks)

        private static Material masonry;
        private static Texture2D texture;

        // A stretch of wall from a to b, floor to `height`, `thickness` deep; `front` +1: the side to be seen is on
        // Cross(up, b - a), -1: on the other. `at`: metres from a to the middle of the damage.
        public static GameObject Build(MapLibrary library, Transform parent, string name, Vector3 a, Vector3 b, float height, float thickness, float front, Material material, PlanBreak hurt, float at, bool rough, int tone)
        {
            var length = Vector3.Distance(a, b);
            var shape = new BrokenWallShape(length, height, thickness, front, hurt, at, rough, tone);
            var middle = (a + b) / 2f + Vector3.up * (height / 2f);
            var wall = Piece(parent, name, MeshPrefix + hurt.Tile, shape.Plaster, material);
            wall.transform.localPosition = middle;
            wall.transform.localRotation = Quaternion.LookRotation((b - a).normalized, Vector3.up);
            Piece(wall.transform, MasonryName, "Masonry_" + hurt.Tile, shape.Masonry, Masonry(library));
            return wall;
        }

        // What fell out of it, along the foot of the wall. The bake leaves it out: it lies closer to the wall than a
        // creature's middle ever gets, and beside the way through a breach, not in it.
        public static GameObject Rubble(MapLibrary library, Transform parent, Vector3 foot, Vector3 normal, List<Vector4> spots, bool rough, int tone, int seed)
        {
            if (spots.Count == 0) return null;
            var go = Piece(parent, "Rubble", "Rubble", BrokenWallShape.Rubble(spots, rough, tone, seed), Masonry(library));
            go.transform.localPosition = foot;
            go.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(normal, Vector3.up), Vector3.up);   // local x: out of the wall
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            return go;
        }

        internal static GameObject Piece(Transform parent, string name, string meshName, MeshLists lists, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(BuiltMesh));
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(lists.Vertices);
            mesh.SetNormals(lists.Normals);
            mesh.SetUVs(0, lists.Uv);
            mesh.SetUVs(1, lists.Metres);
            mesh.SetTriangles(lists.Triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<BuiltMesh>().Mesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        // SurfaceLibrary's materials count in metres.
        public static void UseMetres(Mesh mesh)
        {
            var uv = new List<Vector2>();
            mesh.GetUVs(1, uv);
            mesh.SetUVs(0, uv);
            mesh.RecalculateTangents();
        }

        // One material for all bricks, blocks, mortar and plaster edges: an 8 x 8 atlas painted here, on a copy of the
        // kit's rubble material (so its shader is in every build).
        private static Material Masonry(MapLibrary library)
        {
            if (masonry != null) return masonry;
            masonry = library.Rubble != null ? new Material(library.Rubble) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            masonry.name = "MapMasonry";
            masonry.hideFlags = HideFlags.DontSave;
            masonry.SetColor("_BaseColor", Color.white);
            masonry.SetTexture("_BaseMap", Texture());
            masonry.SetTextureScale("_BaseMap", Vector2.one);
            masonry.SetTexture("_BumpMap", null);
            return masonry;
        }

        // Rows from the bottom: red brick (2), grey block (2), clay (2), mortar, plaster edge.
        private static readonly Color[] Rows =
        {
            new(0.47f, 0.25f, 0.20f), new(0.39f, 0.21f, 0.17f), new(0.47f, 0.47f, 0.45f), new(0.41f, 0.41f, 0.39f),
            new(0.47f, 0.37f, 0.27f), new(0.40f, 0.31f, 0.23f), new(0.42f, 0.40f, 0.37f), new(0.70f, 0.67f, 0.60f),
        };

        private static Texture2D Texture()
        {
            if (texture != null) return texture;
            const int cell = 32, size = cell * BrokenWallShape.Atlas;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "MapMasonry", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var random = new System.Random(27);
            var pixels = new Color[size * size];
            for (var row = 0; row < BrokenWallShape.Atlas; row++)
                for (var col = 0; col < BrokenWallShape.Atlas; col++)
                {
                    var tint = Rows[row] * (0.84f + 0.32f * (float)random.NextDouble());
                    var speck = new float[8, 8];
                    for (var x = 0; x < 8; x++) for (var y = 0; y < 8; y++) speck[x, y] = (float)random.NextDouble();
                    for (var x = 0; x < cell; x++)
                        for (var y = 0; y < cell; y++)
                        {
                            var k = 0.86f + 0.16f * speck[x / 4, y / 4] + 0.12f * (float)random.NextDouble();
                            if (random.Next(40) == 0) k *= 0.6f;                 // a pore
                            var c = tint * k;
                            c.a = 1f;
                            pixels[(row * cell + y) * size + col * cell + x] = c;
                        }
                }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
