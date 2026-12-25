using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Runtime side of the textured walls, floors and ceilings (the editor builds the materials in
    // CoOpHorror.Editor.ElecMoleSurfaces and saves this library to Resources/SurfaceLibrary.asset).
    // Stage maps built while the game runs (StageMap / MapBuilder) call SurfaceLibrary.ApplyTo(root) after
    // building: every renderer still using an old blockout material (WallPlaster, WallConcrete, Ceiling, Floor*,
    // furniture wood and metal...) gets the PBR material, and plain cubes get world-size UVs in metres so a
    // texture repeats the same on a long wall as on a short one.
    [CreateAssetMenu(menuName = "CoOp/Surface Library", fileName = "SurfaceLibrary")]
    public sealed class SurfaceLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string OldMaterial;   // name of the blockout material it replaces
            public Material Box;         // for cubes carrying metre UVs
            public Material PerObject;   // for meshes with their own 0..1 UVs (cylinders, models)
        }

        public Entry[] Entries = Array.Empty<Entry>();
        // walls inside rooms whose root name is in homeRooms get this instead of the plaster
        public Material Wallpaper;
        public string PlasterName = "WallPlaster";

        private Dictionary<string, Entry> lookup;
        private static SurfaceLibrary loaded;
        private static readonly Dictionary<Vector3Int, Mesh> Cubes = new();
        private static Mesh unitCube;

        public static SurfaceLibrary Load() => loaded != null ? loaded : loaded = Resources.Load<SurfaceLibrary>("SurfaceLibrary");

        // Convenience for map builders: swap with the library from Resources. Returns how many renderers changed.
        public static int ApplyTo(Transform root, ICollection<string> homeRooms = null)
        {
            var library = Load();
            if (library == null) { Debug.LogWarning("[Surfaces] Resources/SurfaceLibrary.asset is missing"); return 0; }
            return library.Apply(root, homeRooms);
        }

        public int Apply(Transform root, ICollection<string> homeRooms = null)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, Entry>();
                foreach (var e in Entries) if (!string.IsNullOrEmpty(e.OldMaterial)) lookup[e.OldMaterial] = e;
            }
            var changed = 0;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material = renderer.sharedMaterial;
                if (material == null) continue;
                var name = material.name.Replace(" (Instance)", "");
                if (!lookup.TryGetValue(name, out var entry)) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                // (a broken stretch of wall is a box to the materials, but keeps its own mesh, with its UVs in metres)
                var broken = filter != null && filter.sharedMesh != null && filter.sharedMesh.name.StartsWith(Map.BrokenWall.MeshPrefix, StringComparison.Ordinal);
                var cube = broken || filter != null && IsCube(filter.sharedMesh);
                var target = cube ? entry.Box : entry.PerObject;
                if (cube && name == PlasterName && Wallpaper != null && homeRooms != null && InHome(renderer.transform, homeRooms)) target = Wallpaper;
                if (target == null) continue;
                renderer.sharedMaterial = target;
                if (broken) Map.BrokenWall.UseMetres(filter.sharedMesh);
                else if (cube) filter.sharedMesh = WorldCube(renderer.transform.lossyScale);
                changed++;
            }
            return changed;
        }

        private static bool InHome(Transform t, ICollection<string> homeRooms)
        {
            for (var p = t.parent; p != null; p = p.parent) if (homeRooms.Contains(p.name)) return true;
            return false;
        }

        private static bool IsCube(Mesh mesh) =>
            mesh != null && (mesh.name == "Cube" || mesh.name.StartsWith("Cube Instance") || mesh.name.StartsWith("SurfaceBox_"));

        // A unit cube whose UVs are in metres for a box of this size (sizes rounded to 1 cm, cached).
        public static Mesh WorldCube(Vector3 size)
        {
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            var key = new Vector3Int(Mathf.RoundToInt(size.x * 100f), Mathf.RoundToInt(size.y * 100f), Mathf.RoundToInt(size.z * 100f));
            if (Cubes.TryGetValue(key, out var cached) && cached != null) return cached;
            if (unitCube == null)
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                unitCube = probe.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Destroy(probe); else DestroyImmediate(probe);
            }
            var mesh = Instantiate(unitCube);
            mesh.name = $"SurfaceBox_{size.x:0.00}x{size.y:0.00}x{size.z:0.00}";
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var v = Vector3.Scale(vertices[i] + Vector3.one * 0.5f, size);
                var n = normals[i];
                if (Mathf.Abs(n.x) > 0.5f) uv[i] = new Vector2(n.x > 0f ? -v.z : v.z, v.y);
                else if (Mathf.Abs(n.y) > 0.5f) uv[i] = new Vector2(v.x, v.z);
                else uv[i] = new Vector2(n.z > 0f ? -v.x : v.x, v.y);
            }
            mesh.uv = uv;
            mesh.RecalculateTangents();
            Cubes[key] = mesh;
            return mesh;
        }
    }
}
