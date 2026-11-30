using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // Wear and tear on walls, floors and ceilings, after R.E.P.O.'s torn wallpaper and cracked plaster and Lethal
    // Company's stained concrete: flat quads just off the surface with RGBA textures from
    // Assets/_Game/Art/Decals (tools/textures/make_decals.py: ambientCG leak stains, Poly Haven plaster and brick
    // behind torn wallpaper, procedural cracks, stains, mould and paper litter; all CC0).
    //
    // Reusable by any level builder: Scatter(parent, area, seed, ...) finds walls, floors and ceilings with
    // raycasts against their colliders (by name: Wall*, Partition*, CorridorWall*, Floor*, Ceiling*), picks a
    // fitting decal for the surface material (torn wallpaper only on papered and plastered walls, cracks and
    // leaks anywhere, paper litter on floors, mould on ceilings) and keeps them apart. Place(...) puts one by hand.
    public static class ElecMoleDecals
    {
        public enum DecalKind { Torn, Crack, Leak, Stain, Mould, Paper, Scorch, Scratch, Splatter, Footprints }

        private const string TextureRoot = "Assets/_Game/Art/Decals";
        private const string MaterialRoot = "Assets/_Game/Materials/Decals";
        private const float Lift = 0.006f; // off the surface, against z-fighting

        private static readonly Dictionary<DecalKind, (string prefix, int count, bool cutout)> Kinds = new()
        {
            [DecalKind.Torn] = ("torn", 12, true),        // round holes, long strips, lopsided peels
            [DecalKind.Crack] = ("crack", 10, false),     // branching, spider-web impacts, hairlines
            [DecalKind.Leak] = ("leak", 6, false),
            [DecalKind.Stain] = ("stain", 8, false),
            [DecalKind.Mould] = ("mould", 5, false),
            [DecalKind.Paper] = ("paper", 3, true),
            [DecalKind.Scorch] = ("scorch", 4, false),    // soot above a burnt socket
            [DecalKind.Scratch] = ("scratch", 4, false),  // claw marks
            [DecalKind.Splatter] = ("splatter", 4, false),// something thrown at the wall, running down
            [DecalKind.Footprints] = ("footprints", 2, false),
        };

        private static readonly Dictionary<string, Material> Cache = new();

        // How dark each kind is against the surface under it: the decal takes the surface's own average colour
        // times this, so a crack on cream plaster is a darker cream-brown, not a black line stuck on top.
        private static readonly Dictionary<DecalKind, (float shade, float opacity)> Blend = new()
        {
            [DecalKind.Crack] = (0.42f, 0.75f),
            [DecalKind.Leak] = (0.62f, 0.55f),
            [DecalKind.Stain] = (0.6f, 0.55f),
            [DecalKind.Mould] = (0.55f, 0.5f),
            [DecalKind.Torn] = (0.85f, 1f),
            [DecalKind.Paper] = (1f, 1f),
            [DecalKind.Scorch] = (0.35f, 0.6f),
            [DecalKind.Scratch] = (0.4f, 0.7f),
            [DecalKind.Splatter] = (0.5f, 0.6f),
            [DecalKind.Footprints] = (0.55f, 0.55f),
        };

        // Most decals are faint and take the surface's colour; about a third are bold ("Bold"): much darker and
        // fully opaque, and a bold splatter keeps its own colour (dried blood), so a few marks catch the eye.
        public const float BoldChance = 0.3f;

        public static Material GetMaterial(DecalKind kind, int variant) => GetMaterial(kind, variant, null);

        public static Material GetMaterial(DecalKind kind, int variant, Material surface) => GetMaterial(kind, variant, surface, false);

        // surface: the material of the wall, floor or ceiling the decal lies on (null = untinted)
        public static Material GetMaterial(DecalKind kind, int variant, Material surface, bool bold)
        {
            var (prefix, count, cutout) = Kinds[kind];
            var name = $"{prefix}_{variant % count + 1:00}";
            var key = (surface != null && kind != DecalKind.Paper ? $"{name}_on_{surface.name}" : name) + (bold ? "_bold" : "");
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            Directory.CreateDirectory(MaterialRoot);
            var path = $"{MaterialRoot}/Decal_{key}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            var texturePath = $"{TextureRoot}/{name}.png";
            if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer &&
                (!importer.alphaIsTransparency || importer.maxTextureSize != 512 || importer.wrapMode != TextureWrapMode.Clamp))
            {
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 512;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null) Debug.LogWarning("[ElecMole] Missing decal texture " + texturePath);
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Tint(kind, name, surface, bold));
            // matte, no own reflections: a stain must not shine as a square where it is see-through
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_SpecularHighlights", 0f);
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            if (cutout) MakeCutout(material); else MakeTransparent(material);
            EditorUtility.SetDirty(material);
            Cache[key] = material;
            return material;
        }

        private static readonly Dictionary<string, Color> MeanColours = new();

        // Average colour of a texture file (read from disk, so the asset need not be readable).
        private static Color MeanColour(Texture texture)
        {
            if (texture == null) return Color.white;
            var path = AssetDatabase.GetAssetPath(texture);
            if (MeanColours.TryGetValue(path, out var cached)) return cached;
            var probe = new Texture2D(2, 2);
            var mean = Color.white;
            if (File.Exists(path) && probe.LoadImage(File.ReadAllBytes(path)))
            {
                var pixels = probe.GetPixels32();
                double r = 0, g = 0, b = 0, w = 0;
                for (var i = 0; i < pixels.Length; i += 7)
                {
                    var a = pixels[i].a / 255.0;
                    r += pixels[i].r * a; g += pixels[i].g * a; b += pixels[i].b * a; w += a;
                }
                if (w > 0) mean = new Color((float)(r / w / 255), (float)(g / w / 255), (float)(b / w / 255), 1f);
            }
            Object.DestroyImmediate(probe);
            MeanColours[path] = mean;
            return mean;
        }

        // Base colour that turns the decal's own colours into "the surface, but darker" (for torn wallpaper it
        // pulls the plaster behind towards the wall's tone), with the kind's opacity in alpha.
        private static Color Tint(DecalKind kind, string name, Material surface, bool bold)
        {
            var (shade, opacity) = Blend[kind];
            if (bold) { shade *= 0.5f; opacity = Mathf.Min(1f, opacity + 0.4f); }
            if (surface == null || kind == DecalKind.Paper || (bold && kind == DecalKind.Splatter)) return new Color(1f, 1f, 1f, opacity);
            var surfaceColour = surface.GetColor("_BaseColor") * MeanColour(surface.GetTexture("_BaseMap"));
            var decalColour = MeanColour(AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureRoot}/{name}.png"));
            var target = surfaceColour * shade;
            if (kind == DecalKind.Mould) target = Color.Lerp(target, new Color(0.16f, 0.19f, 0.12f), 0.35f);
            if (kind == DecalKind.Leak || kind == DecalKind.Stain) target = Color.Lerp(target, new Color(0.3f, 0.24f, 0.16f) * surfaceColour.grayscale * 2f, 0.25f);
            var ratio = new Color(target.r / Mathf.Max(decalColour.r, 0.03f), target.g / Mathf.Max(decalColour.g, 0.03f), target.b / Mathf.Max(decalColour.b, 0.03f));
            var c = kind == DecalKind.Torn ? Color.Lerp(Color.white, ratio, 0.5f) : ratio;
            // the base colour multiplies the texture, so it may go above 1 (dark decal texture, light wall); capped so a
            // coloured light does not make a decal glow
            return new Color(Mathf.Min(c.r, 2.5f), Mathf.Min(c.g, 2.5f), Mathf.Min(c.b, 2.5f), opacity);
        }

        private static void MakeCutout(Material m)
        {
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 0f); m.SetFloat("_ZWrite", 1f);
            m.renderQueue = 2450;
            BaseShaderGUI.SetupMaterialBlendMode(m); // URP's own render state setup for the chosen surface
        }

        private static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = 3000;
            BaseShaderGUI.SetupMaterialBlendMode(m);
        }

        // One decal: centred at point, lying on the surface whose normal (into the room) is normal, rotated by
        // spin degrees about it, size x size metres (height scaled by aspect).
        public static GameObject Place(Transform parent, DecalKind kind, int variant, Vector3 point, Vector3 normal, float size, float spin = 0f, float aspect = 1f, Material surface = null, bool bold = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Decal_" + kind;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, true);
            var up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            // a quad faces its local -Z
            go.transform.SetPositionAndRotation(point + normal * Lift, Quaternion.AngleAxis(spin, normal) * Quaternion.LookRotation(-normal, up));
            go.transform.localScale = new Vector3(size, size * aspect, 1f);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = GetMaterial(kind, variant, surface, bold);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static bool IsWall(Collider c) => c != null && (c.name.StartsWith("Wall") || c.name.StartsWith("Partition") || c.name.StartsWith("CorridorWall"));
        private static bool IsFloor(Collider c) => c != null && c.name.StartsWith("Floor");
        private static bool IsCeiling(Collider c) => c != null && c.name.StartsWith("Ceiling");

        private static Material SurfaceMaterial(Collider c)
        {
            var r = c.GetComponent<Renderer>();
            return r != null ? r.sharedMaterial : null;
        }

        private static string SurfaceOf(Collider c)
        {
            var r = c.GetComponent<Renderer>();
            return r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "";
        }

        // Is the whole square (centre p, half extent h, on the plane with this normal) on the same collider?
        private static bool Covered(Collider surface, Vector3 p, Vector3 normal, float h)
        {
            var up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            var right = Vector3.Cross(normal, up).normalized;
            up = Vector3.Cross(right, normal).normalized;
            foreach (var (a, b) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1), (0, 0) })
            {
                var o = p + (right * a + up * b) * h + normal * 0.25f;
                if (!Physics.Raycast(o, -normal, out var hit, 0.4f, ~0, QueryTriggerInteraction.Ignore) || hit.collider != surface) return false;
            }
            return true;
        }

        // Scatters decals over every wall, floor and ceiling inside area (an axis-aligned box in world space).
        // Counts are per square metre of floor area; exclude keeps decals out of boxes (e.g. a clean ship).
        public static int Scatter(Transform parent, Bounds area, int seed, float wallPerM2 = 0.04f, float floorPerM2 = 0.026f, float ceilingPerM2 = 0.009f, IList<Bounds> exclude = null)
        {
            Physics.SyncTransforms();
            Cache.Clear();
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var placed = new List<Vector3>();
            var made = 0;
            var floorArea = area.size.x * area.size.z;

            bool Excluded(Vector3 p)
            {
                if (exclude != null) foreach (var b in exclude) if (b.Contains(p)) return true;
                return false;
            }
            bool Crowded(Vector3 p, float d)
            {
                foreach (var q in placed) if ((q - p).sqrMagnitude < d * d) return true;
                return false;
            }
            Vector3 RandomInside(float y) => new(R(area.min.x, area.max.x), y, R(area.min.z, area.max.z));

            // walls
            var target = Mathf.RoundToInt(floorArea * wallPerM2);
            for (int tries = 0, n = 0; n < target && tries < target * 30; tries++)
            {
                var o = RandomInside(1.4f);
                if (Excluded(o) || Physics.CheckSphere(o, 0.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var a = R(0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (!Physics.Raycast(o, dir, out var hit, 9f, ~0, QueryTriggerInteraction.Ignore) || !IsWall(hit.collider)) continue;
                var normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                if (normal == Vector3.zero) continue;
                var surface = SurfaceOf(hit.collider);
                var papered = surface.Contains("Wallpaper") || surface.Contains("Plaster");
                var roll = rng.NextDouble();
                DecalKind kind; float size, y; var spin = R(-25f, 25f);
                if (papered && roll < 0.3) { kind = DecalKind.Torn; size = R(0.5f, 1.5f); y = R(0.5f, 2.4f); }
                else if (roll < 0.55) { kind = DecalKind.Crack; size = R(0.7f, 2.2f); y = R(0.8f, 3.1f); spin = R(-180f, 180f); }
                else if (roll < 0.67) { kind = DecalKind.Leak; size = R(1.0f, 2.0f); y = 3.95f - size / 2f; spin = 0f; }
                else if (roll < 0.75) { kind = DecalKind.Scorch; size = R(0.6f, 1.4f); y = size / 2f + R(0.1f, 0.8f); spin = R(-8f, 8f); }
                else if (roll < 0.83) { kind = DecalKind.Scratch; size = R(0.6f, 1.2f); y = R(0.6f, 2.0f); spin = R(-40f, 40f); }
                else if (roll < 0.9) { kind = DecalKind.Splatter; size = R(0.6f, 1.3f); y = R(0.8f, 2.2f); spin = R(-6f, 6f); }
                else { kind = DecalKind.Mould; size = R(0.7f, 1.6f); y = rng.NextDouble() < 0.5 ? size / 2f + 0.02f : 3.95f - size / 2f; }
                var bold = rng.NextDouble() < BoldChance;
                var p = new Vector3(hit.point.x, y, hit.point.z);
                if (Crowded(p, 1.2f) || !Covered(hit.collider, p, normal, size * 0.42f)) continue;
                Place(parent, kind, rng.Next(100), p, normal, size, spin, surface: SurfaceMaterial(hit.collider), bold: bold);
                placed.Add(p); n++; made++;
            }

            // floors: stains and paper litter
            target = Mathf.RoundToInt(floorArea * floorPerM2);
            for (int tries = 0, n = 0; n < target && tries < target * 30; tries++)
            {
                var o = RandomInside(0.6f);
                if (Excluded(o) || Physics.CheckSphere(o, 0.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(o, Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore) || !IsFloor(hit.collider)) continue;
                var roll = rng.NextDouble();
                var kind = roll < 0.45 ? DecalKind.Stain : roll < 0.7 ? DecalKind.Paper : roll < 0.85 ? DecalKind.Footprints : DecalKind.Splatter;
                var size = kind == DecalKind.Paper ? R(0.8f, 1.3f) : kind == DecalKind.Footprints ? R(1.6f, 2.4f) : R(0.8f, 2.0f);
                if (Crowded(hit.point, 1.5f) || !Covered(hit.collider, hit.point, Vector3.up, size * 0.4f)) continue;
                Place(parent, kind, rng.Next(100), hit.point, Vector3.up, size, R(0f, 360f), surface: SurfaceMaterial(hit.collider), bold: rng.NextDouble() < BoldChance);
                placed.Add(hit.point); n++; made++;
            }

            // ceilings: damp patches and leak marks
            target = Mathf.RoundToInt(floorArea * ceilingPerM2);
            for (int tries = 0, n = 0; n < target && tries < target * 30; tries++)
            {
                var o = RandomInside(2.8f);
                if (Excluded(o) || Physics.CheckSphere(o, 0.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(o, Vector3.up, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore) || !IsCeiling(hit.collider)) continue;
                var size = R(1.0f, 2.2f);
                if (Crowded(hit.point, 2f) || !Covered(hit.collider, hit.point, Vector3.down, size * 0.4f)) continue;
                var roll = rng.NextDouble();
                var kind = roll < 0.45 ? DecalKind.Mould : roll < 0.75 ? DecalKind.Stain : DecalKind.Crack;
                Place(parent, kind, rng.Next(100), hit.point, Vector3.down, size, R(0f, 360f), surface: SurfaceMaterial(hit.collider), bold: rng.NextDouble() < BoldChance);
                placed.Add(hit.point); n++; made++;
            }
            AssetDatabase.SaveAssets();
            return made;
        }
    }
}
