using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // Walls, floors and ceilings with real (CC0 Poly Haven) PBR textures instead of the generated 32 px ones:
    // a 512 px albedo and normal map per surface, laid out in metres (a world-size UV box per wall, so a long
    // wall does not stretch its texture and a short one does not squash it).
    //
    // Reusable by any level builder: GetMaterial(SurfaceKind) gives the shared material, ApplyTo(root) swaps every
    // box under root that uses one of the old blockout materials (WallPlaster, WallConcrete, Ceiling, Floor*)
    // and gives it world-size UVs, Box(...) builds a new surface box directly.
    // Textures: Assets/_Game/Art/Surfaces/<name>/<name>_albedo.png / _normal.png (Poly Haven, CC0).
    public static class ElecMoleSurfaces
    {
        public enum SurfaceKind
        {
            WallPlaster,    // painted plaster, scuffed: every inner wall
            WallWallpaper,  // old wallpaper: walls inside homes (dorm, office, break room)
            WallConcrete,   // panelled concrete: outer walls, corridors, plant rooms
            FloorLinoleum,  // yellow patterned vinyl (jangpan): homes
            FloorWood,      // worn planks
            FloorCarpet,    // office carpet
            FloorTile,      // chequered kitchen tiles
            FloorPainted,   // green painted concrete (old public building corridor)
            FloorConcrete,  // worn concrete
            FloorMetal,     // riveted plate: ship, server and transmitter rooms
            Ceiling,        // textured plaster ceiling
            // furniture (the blockout boxes of desks, beds, racks, crates, wardrobes...)
            FurnitureWood,     // worn table wood: desk and table tops, benches
            FurnitureCabinet,  // worn cabinet wood: wardrobes, cupboards
            FurniturePlanks,   // rough planks: crates, pallets
            FurnitureFabric,   // linen: mattresses
            MetalPainted,      // chipped painted metal: bed frames, desk legs, lockers
            MetalRack,         // painted steel rack posts and shelves (yellow beams)
            MetalRusty,        // rusty steel: barrels, boilers, pipes
            MetalDark,         // dark blue-grey plate: server cabinets
            MetalShutter,      // painted ribbed metal: vending machine
            // architectural trim and ceilings (ElecMoleTrim)
            WallPanel,         // wooden wainscot panels: the lower metre of the walls in homes
            TrimWood,          // dark stained wood: skirting, door casings, dado rail, cornice in homes
            TrimPaint,         // painted (off-white) trim: skirting and casings in offices and corridors
            CeilingTiles,      // suspended mineral-fibre tiles in a T-bar grid: offices, corridors
            // country looks of the random stage maps (ElecMoleMapKit material names)
            FloorTatami, WallShoji, WallLacquer, WallStripe, FloorWoodDark, FloorWoodJp, FloorWoodUs, FloorRedTile,
            FloorTerrazzo, FloorBeigeCarpet, FloorLinoleumBrown, FloorSmallTile, WallPlasterCream, WallPlasterGreen,
            WallPlasterWhite, WallTile, CeilingWood,
        }

        private readonly struct SurfaceDef
        {
            public readonly string Texture;
            public readonly float Metres;    // one texture repeat, in metres
            public readonly Color Tint;
            public readonly float Smoothness;
            public SurfaceDef(string texture, float metres, Color tint, float smoothness = 0.12f) { Texture = texture; Metres = metres; Tint = tint; Smoothness = smoothness; }
        }

        private static readonly Dictionary<SurfaceKind, SurfaceDef> Defs = new()
        {
            [SurfaceKind.WallPlaster] = new SurfaceDef("plastered_wall_03", 3f, new Color(0.88f, 0.86f, 0.8f)),
            [SurfaceKind.WallWallpaper] = new SurfaceDef("decrepit_wallpaper", 2.5f, new Color(0.9f, 0.85f, 0.75f)),
            [SurfaceKind.WallConcrete] = new SurfaceDef("concrete_wall_004", 3f, new Color(0.8f, 0.8f, 0.78f)),
            [SurfaceKind.FloorLinoleum] = new SurfaceDef("old_linoleum_flooring_01", 1.6f, new Color(0.95f, 0.9f, 0.8f), 0.25f),
            [SurfaceKind.FloorWood] = new SurfaceDef("wood_floor_worn", 2f, new Color(0.85f, 0.82f, 0.78f), 0.2f),
            [SurfaceKind.FloorCarpet] = new SurfaceDef("dirty_carpet", 2f, new Color(0.75f, 0.75f, 0.78f), 0.02f),
            [SurfaceKind.FloorTile] = new SurfaceDef("floor_tiles_06", 1.6f, new Color(0.9f, 0.88f, 0.84f), 0.3f),
            [SurfaceKind.FloorPainted] = new SurfaceDef("painted_concrete", 3f, new Color(0.8f, 0.85f, 0.8f), 0.18f),
            [SurfaceKind.FloorConcrete] = new SurfaceDef("concrete_floor_worn_001", 3f, new Color(0.78f, 0.77f, 0.75f)),
            [SurfaceKind.FloorMetal] = new SurfaceDef("metal_plate_02", 2f, new Color(0.75f, 0.77f, 0.8f), 0.3f),
            [SurfaceKind.Ceiling] = new SurfaceDef("ceiling_interior", 3f, new Color(0.7f, 0.7f, 0.68f), 0.04f),
            [SurfaceKind.FurnitureWood] = new SurfaceDef("wood_table_worn", 1.2f, new Color(0.85f, 0.8f, 0.75f), 0.25f),
            [SurfaceKind.FurnitureCabinet] = new SurfaceDef("wood_cabinet_worn_long", 1.5f, new Color(0.8f, 0.72f, 0.65f), 0.2f),
            [SurfaceKind.FurniturePlanks] = new SurfaceDef("wood_planks", 1.2f, new Color(0.85f, 0.8f, 0.72f)),
            [SurfaceKind.FurnitureFabric] = new SurfaceDef("rough_linen", 0.8f, new Color(0.78f, 0.76f, 0.72f), 0.02f),
            [SurfaceKind.MetalPainted] = new SurfaceDef("rusty_painted_metal", 1f, new Color(0.7f, 0.72f, 0.72f), 0.3f),
            [SurfaceKind.MetalRack] = new SurfaceDef("rusty_painted_metal", 1f, new Color(1f, 0.78f, 0.25f), 0.3f),
            [SurfaceKind.MetalRusty] = new SurfaceDef("rusty_metal_04", 1.5f, new Color(0.85f, 0.8f, 0.75f), 0.35f),
            [SurfaceKind.MetalDark] = new SurfaceDef("blue_metal_plate", 1.2f, new Color(0.35f, 0.37f, 0.42f), 0.35f),
            [SurfaceKind.MetalShutter] = new SurfaceDef("painted_metal_shutter", 1.2f, new Color(0.75f, 0.3f, 0.25f), 0.3f),
            [SurfaceKind.WallPanel] = new SurfaceDef("wooden_panels", 1.6f, new Color(0.62f, 0.5f, 0.42f), 0.35f),
            [SurfaceKind.TrimWood] = new SurfaceDef("dark_wooden_planks", 1.2f, new Color(0.6f, 0.48f, 0.4f), 0.4f),
            [SurfaceKind.TrimPaint] = new SurfaceDef("plastered_wall_03", 1f, new Color(0.95f, 0.94f, 0.9f), 0.35f),
            [SurfaceKind.CeilingTiles] = new SurfaceDef("ceiling_tiles", 1.2f, new Color(0.92f, 0.92f, 0.9f), 0.4f),
            [SurfaceKind.FloorTatami] = new SurfaceDef("tatami_mat", 1.8f, new Color(0.92f, 0.9f, 0.78f), 0.15f),
            [SurfaceKind.WallShoji] = new SurfaceDef("shoji", 0.9f, new Color(0.95f, 0.93f, 0.88f), 0.12f),
            [SurfaceKind.WallLacquer] = new SurfaceDef("plastered_wall_04", 2.5f, new Color(0.88f, 0.8f, 0.7f), 0.3f),
            [SurfaceKind.WallStripe] = new SurfaceDef("stripe_wallpaper", 1.6f, new Color(0.95f, 0.92f, 0.88f), 0.12f),
            [SurfaceKind.FloorWoodDark] = new SurfaceDef("old_wooden_floor_02", 2f, new Color(0.8f, 0.75f, 0.7f), 0.25f),
            [SurfaceKind.FloorWoodJp] = new SurfaceDef("laminate_floor_02", 2f, new Color(0.95f, 0.92f, 0.86f), 0.3f),
            [SurfaceKind.FloorWoodUs] = new SurfaceDef("herringbone_parquet", 1.6f, new Color(0.9f, 0.85f, 0.8f), 0.3f),
            [SurfaceKind.FloorRedTile] = new SurfaceDef("terracotta_floor_tiles", 1.6f, new Color(0.9f, 0.82f, 0.78f), 0.25f),
            [SurfaceKind.FloorTerrazzo] = new SurfaceDef("terrazzo_tiles", 2f, new Color(0.88f, 0.88f, 0.85f), 0.35f),
            [SurfaceKind.FloorBeigeCarpet] = new SurfaceDef("dirty_carpet", 2f, new Color(0.95f, 0.85f, 0.68f), 0.02f),
            [SurfaceKind.FloorLinoleumBrown] = new SurfaceDef("linoleum_brown", 2f, new Color(0.9f, 0.85f, 0.8f), 0.3f),
            [SurfaceKind.FloorSmallTile] = new SurfaceDef("square_tiles_02", 1.2f, new Color(0.92f, 0.9f, 0.86f), 0.35f),
            [SurfaceKind.WallPlasterCream] = new SurfaceDef("plastered_wall_03", 3f, new Color(0.95f, 0.88f, 0.74f)),
            [SurfaceKind.WallPlasterGreen] = new SurfaceDef("plastered_wall_03", 3f, new Color(0.7f, 0.82f, 0.72f)),
            [SurfaceKind.WallPlasterWhite] = new SurfaceDef("plastered_wall_03", 3f, new Color(0.95f, 0.95f, 0.93f)),
            [SurfaceKind.WallTile] = new SurfaceDef("long_white_tiles", 1.5f, new Color(0.9f, 0.92f, 0.9f), 0.45f),
            [SurfaceKind.CeilingWood] = new SurfaceDef("japanese_cedar_planks", 2f, new Color(0.85f, 0.78f, 0.7f), 0.15f),
        };

        // The old blockout materials (ElecMolePrototypeSetup.Mat names) and what replaces them.
        private static readonly Dictionary<string, SurfaceKind> ByOldMaterial = new()
        {
            ["WallPlaster"] = SurfaceKind.WallPlaster,
            ["WallConcrete"] = SurfaceKind.WallConcrete,
            ["Ceiling"] = SurfaceKind.Ceiling,
            ["FloorJangpan"] = SurfaceKind.FloorLinoleum,
            ["FloorCarpet"] = SurfaceKind.FloorCarpet,
            ["FloorTile"] = SurfaceKind.FloorTile,
            ["FloorEpoxy"] = SurfaceKind.FloorPainted,
            ["FloorConcrete"] = SurfaceKind.FloorConcrete,
            ["FloorMetal"] = SurfaceKind.FloorMetal,
            ["OpenFurnitureTop"] = SurfaceKind.FurnitureWood,
            ["Wood"] = SurfaceKind.FurnitureWood,
            ["TableTop"] = SurfaceKind.FurnitureWood,
            ["OpenFurnitureFrame"] = SurfaceKind.MetalPainted,
            ["BedFrame"] = SurfaceKind.MetalPainted,
            ["Locker"] = SurfaceKind.MetalPainted,
            ["Mattress"] = SurfaceKind.FurnitureFabric,
            ["WardrobeWood"] = SurfaceKind.FurnitureCabinet,
            ["CupboardWood"] = SurfaceKind.FurnitureCabinet,
            ["Crate"] = SurfaceKind.FurniturePlanks,
            ["RackMetal"] = SurfaceKind.MetalPainted,
            ["RackBeam"] = SurfaceKind.MetalRack,
            ["Barrel"] = SurfaceKind.MetalRusty,
            ["Boiler"] = SurfaceKind.MetalRusty,
            ["PipeMetal"] = SurfaceKind.MetalRusty,
            ["ServerBody"] = SurfaceKind.MetalDark,
            ["Vending"] = SurfaceKind.MetalShutter,
            // random stage map looks (ElecMoleMapKit)
            ["FloorTatami"] = SurfaceKind.FloorTatami,
            ["WallShoji"] = SurfaceKind.WallShoji,
            ["WallLacquer"] = SurfaceKind.WallLacquer,
            ["WallStripe"] = SurfaceKind.WallStripe,
            ["WallWoodPanel"] = SurfaceKind.WallPanel,
            ["FloorWoodDark"] = SurfaceKind.FloorWoodDark,
            ["FloorWoodJp"] = SurfaceKind.FloorWoodJp,
            ["FloorWoodUs"] = SurfaceKind.FloorWoodUs,
            ["FloorRedTile"] = SurfaceKind.FloorRedTile,
            ["FloorTerrazzo"] = SurfaceKind.FloorTerrazzo,
            ["FloorBeigeCarpet"] = SurfaceKind.FloorBeigeCarpet,
            ["FloorChecker"] = SurfaceKind.FloorTile,
            ["FloorLinoleum"] = SurfaceKind.FloorLinoleumBrown,
            ["FloorSmallTile"] = SurfaceKind.FloorSmallTile,
            ["WallPlasterCream"] = SurfaceKind.WallPlasterCream,
            ["WallPlasterGreen"] = SurfaceKind.WallPlasterGreen,
            ["WallPlasterWhite"] = SurfaceKind.WallPlasterWhite,
            ["WallTile"] = SurfaceKind.WallTile,
            ["CeilingWood"] = SurfaceKind.CeilingWood,
        };

        private const string TextureRoot = "Assets/_Game/Art/Surfaces";
        private const string MaterialRoot = "Assets/_Game/Materials/Surfaces";
        private const string MeshRoot = "Assets/_Game/Materials/Surfaces/Meshes";
        private static readonly Dictionary<string, Material> MaterialCache = new();
        private static readonly Dictionary<string, Mesh> MeshCache = new();

        public static Material GetMaterial(SurfaceKind kind) => GetMaterial(kind, false);

        // perObject: for meshes with their own 0..1 UVs (cylinders, models) instead of the metre-UV boxes
        public static Material GetMaterial(SurfaceKind kind, bool perObject)
        {
            var cacheKey = perObject ? $"{kind}_Obj" : kind.ToString();
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null) return cached;
            var def = Defs[kind];
            Directory.CreateDirectory(MaterialRoot);
            var path = $"{MaterialRoot}/Surface_{cacheKey}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            var albedo = LoadTexture($"{TextureRoot}/{def.Texture}/{def.Texture}_albedo.png", false);
            var normal = LoadTexture($"{TextureRoot}/{def.Texture}/{def.Texture}_normal.png", true);
            material.SetColor("_BaseColor", def.Tint);
            material.SetTexture("_BaseMap", albedo);
            // the meshes carry UVs in metres: one repeat every def.Metres
            var scale = perObject ? Vector2.one : Vector2.one / def.Metres;
            material.SetTextureScale("_BaseMap", scale);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetTextureScale("_BumpMap", scale);
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");
            }
            // roughness (as URP's smoothness in the mask's alpha) and ambient occlusion, when the texture has them
            var mask = LoadTexture($"{TextureRoot}/{def.Texture}/{def.Texture}_mask.png", false, true);
            var ao = LoadTexture($"{TextureRoot}/{def.Texture}/{def.Texture}_ao.png", false, true);
            if (mask != null)
            {
                material.SetTexture("_MetallicGlossMap", mask);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                // the map's smoothness is scaled by this: surfaces stay mostly matte, worn spots catch a little light
                material.SetFloat("_Smoothness", Mathf.Clamp01(def.Smoothness * 2.5f));
            }
            else
            {
                material.SetTexture("_MetallicGlossMap", null);
                material.DisableKeyword("_METALLICSPECGLOSSMAP");
                material.SetFloat("_Smoothness", def.Smoothness);
            }
            if (ao != null)
            {
                material.SetTexture("_OcclusionMap", ao);
                material.SetFloat("_OcclusionStrength", 1f);
                material.EnableKeyword("_OCCLUSIONMAP");
            }
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            MaterialCache[cacheKey] = material;
            return material;
        }

        private static Texture2D LoadTexture(string path, bool normal, bool linear = false)
        {
            if (!File.Exists(path)) { if (!linear) Debug.LogWarning("[ElecMole] Missing surface texture " + path); return null; }
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                // data maps (mask, ambient occlusion) are linear, colour maps sRGB
                if (importer.textureType != type || importer.maxTextureSize != 1024 || !importer.mipmapEnabled || importer.filterMode != FilterMode.Trilinear || importer.sRGBTexture == linear)
                {
                    importer.textureType = type;
                    importer.sRGBTexture = !linear;
                    importer.maxTextureSize = 1024;
                    importer.mipmapEnabled = true;
                    importer.filterMode = FilterMode.Trilinear;
                    importer.anisoLevel = 8;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.SaveAndReimport();
                }
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) Debug.LogWarning("[ElecMole] Missing surface texture " + path);
            return texture;
        }

        // Saves every surface material into Resources/SurfaceLibrary.asset, so maps built while the game runs
        // (StageMap / MapBuilder) can swap their blockout materials with CoOpHorror.Gameplay.SurfaceLibrary.ApplyTo.
        [MenuItem("CoOp/Setup/Save runtime surface library")]
        public static CoOpHorror.Gameplay.SurfaceLibrary SaveRuntimeLibrary()
        {
            const string path = "Assets/_Game/Resources/SurfaceLibrary.asset";
            var library = AssetDatabase.LoadAssetAtPath<CoOpHorror.Gameplay.SurfaceLibrary>(path);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<CoOpHorror.Gameplay.SurfaceLibrary>();
                AssetDatabase.CreateAsset(library, path);
            }
            var entries = new List<CoOpHorror.Gameplay.SurfaceLibrary.Entry>();
            foreach (var pair in ByOldMaterial)
                entries.Add(new CoOpHorror.Gameplay.SurfaceLibrary.Entry { OldMaterial = pair.Key, Box = GetMaterial(pair.Value, false), PerObject = GetMaterial(pair.Value, true) });
            library.Entries = entries.ToArray();
            library.Wallpaper = GetMaterial(SurfaceKind.WallWallpaper, false);
            library.PlasterName = "WallPlaster";
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        // Swaps the blockout materials under root for the textured ones and gives each of those boxes world-size
        // UVs. Boxes inside the rooms named in homeRooms (by their "Room_<kind>" parent) get wallpaper on their
        // plaster walls. Returns how many renderers changed.
        public static int ApplyTo(Transform root, ICollection<string> homeRooms = null)
        {
            MaterialCache.Clear();
            var changed = 0;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material = renderer.sharedMaterial;
                if (material == null || !ByOldMaterial.TryGetValue(material.name, out var kind)) continue;
                if (kind == SurfaceKind.WallPlaster && homeRooms != null && InHome(renderer.transform, homeRooms)) kind = SurfaceKind.WallWallpaper;
                var filter = renderer.GetComponent<MeshFilter>();
                var cube = filter != null && IsUnitCube(filter.sharedMesh);
                renderer.sharedMaterial = GetMaterial(kind, !cube);
                if (cube) filter.sharedMesh = WorldCube(renderer.transform.lossyScale);
                changed++;
            }
            AssetDatabase.SaveAssets();
            return changed;
        }

        private static bool InHome(Transform t, ICollection<string> homeRooms)
        {
            for (var p = t.parent; p != null; p = p.parent) if (homeRooms.Contains(p.name)) return true;
            return false;
        }

        // A new box (centred at center) with a surface material and world-size UVs.
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, SurfaceKind kind)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(kind);
            go.GetComponent<MeshFilter>().sharedMesh = WorldCube(go.transform.lossyScale);
            return go;
        }

        private static bool IsUnitCube(Mesh mesh) => mesh != null && (mesh.name == "Cube" || mesh.name.StartsWith("SurfaceBox_"));

        // A unit cube (same vertices as Unity's) whose UVs are in metres for a box of this size: each face is
        // mapped by the two axes that lie in it. Saved as an asset, one per size (sizes rounded to 1 cm).
        public static Mesh WorldCube(Vector3 size)
        {
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            var key = $"SurfaceBox_{size.x:0.00}x{size.y:0.00}x{size.z:0.00}".Replace(',', '.');
            if (MeshCache.TryGetValue(key, out var cached) && cached != null) return cached;
            Directory.CreateDirectory(MeshRoot);
            var path = $"{MeshRoot}/{key}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var source = probe.GetComponent<MeshFilter>().sharedMesh;
                mesh = Object.Instantiate(source);
                Object.DestroyImmediate(probe);
                mesh.name = key;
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
                AssetDatabase.CreateAsset(mesh, path);
            }
            MeshCache[key] = mesh;
            return mesh;
        }
    }
}
