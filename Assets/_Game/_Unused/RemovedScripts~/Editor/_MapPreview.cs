// TEMPORARY: map preview capture for batch-mode checks. Not part of the game; delete when done.
using System;
using System.IO;
using System.Linq;
using System.Text;
using CoOpHorror.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CoOpHorror.Editor
{
    public static class MapPreview
    {
        private const int W = 1600, H = 1000, Seed = 12345;

        public static void Capture()
        {
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "map-preview"));
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            try
            {
                EditorSceneManager.OpenScene(ElecMolePrototypeSetup.ScenePath, OpenSceneMode.Single);
                var library = AssetDatabase.LoadAssetAtPath<MapLibrary>("Assets/_Game/Map/MapLibrary.asset");
                if (library == null) throw new Exception("MapLibrary.asset not found");

                ZoneAudit(log);
                PrefabDims(log);

                var cases = new (MapCountry c, int l)[] { (MapCountry.Korea, 1), (MapCountry.Japan, 3), (MapCountry.China, 5), (MapCountry.Usa, 4) };
                foreach (var (country, level) in cases)
                {
                    var tag = $"{country}_L{level}";
                    var parent = new GameObject("PreviewMap").transform;
                    var ceilings = new GameObject("PreviewCeilings").transform;
                    try
                    {
                        MapPlan plan;
                        try { plan = MapGenerator.Plan(library, Seed, country, level); }
                        catch (Exception e) { log.AppendLine($"[{tag}] Plan EXCEPTION: {e}"); continue; }
                        MapBuild build;
                        try { build = MapBuilder.Build(library, plan, parent, ceilings); }
                        catch (Exception e) { log.AppendLine($"[{tag}] Build EXCEPTION: {e}"); continue; }

                        ceilings.gameObject.SetActive(false);
                        var b = plan.Bounds;
                        var furniture = build.Root.GetComponentsInChildren<FurniturePiece>(true).Length;
                        var items = build.Spawns.Count(s => s.Kind == SpawnKind.Item);
                        var kinds = string.Join(", ", build.Spawns.GroupBy(s => s.Kind).Select(g => $"{g.Key}={g.Count()}"));
                        var areas = string.Join(", ", plan.Rooms.GroupBy(r => r.Corridor ? "Corridor" : r.Area.ToString()).Select(g => $"{g.Key}x{g.Count()}"));
                        log.AppendLine($"[{tag}] seed={Seed} grid={plan.Columns}x{plan.Rows} rooms={plan.Rooms.Count} area={b.width * b.height:0}m2 ({b.width:0}x{b.height:0}) furniture={furniture} itemSpawns={items} TotalWatts={build.TotalWatts} RequiredWatts={build.RequiredWatts}");
                        log.AppendLine($"    spawns: {kinds}");
                        log.AppendLine($"    rooms: {areas}");
                        SizeCheck(build.Root, log);

                        // (1) top-down orthographic
                        var sunGo = new GameObject("PreviewSun");
                        var sun = sunGo.AddComponent<Light>();
                        sun.type = LightType.Directional; sun.intensity = 1.6f; sun.color = Color.white;
                        sunGo.transform.rotation = Quaternion.Euler(70f, 30f, 0f);
                        var top = MakeCamera("TopCam");
                        top.orthographic = true;
                        var aspect = (float)W / H;
                        top.orthographicSize = Mathf.Max(b.height / 2f, b.width / 2f / aspect) * 1.05f;
                        top.transform.position = new Vector3(b.center.x, 60f, b.center.y);
                        top.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        top.nearClipPlane = 0.3f; top.farClipPlane = 200f;
                        top.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
                        Render(top, Path.Combine(outDir, $"{tag}_top.png"));
                        UnityEngine.Object.DestroyImmediate(top.gameObject);

                        // (2) perspective from 1.7 m inside the lobby (entrance room) looking east; sun kept dim
                        sun.intensity = 0.15f;
                        var lobby = plan.Rooms[plan.EntranceRoom].Rect;
                        var eye = MakeCamera("EyeCam");
                        eye.fieldOfView = 70f;
                        eye.transform.position = new Vector3(lobby.xMin + 1.2f, 1.7f, lobby.center.y);
                        eye.transform.rotation = Quaternion.LookRotation(Vector3.right);
                        eye.nearClipPlane = 0.05f; eye.farClipPlane = 150f;
                        eye.backgroundColor = Color.black;
                        var ambient = RenderSettings.ambientLight;
                        RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.38f);
                        Render(eye, Path.Combine(outDir, $"{tag}_lobby.png"));
                        RenderSettings.ambientLight = ambient;
                        UnityEngine.Object.DestroyImmediate(eye.gameObject);
                        UnityEngine.Object.DestroyImmediate(sunGo);
                    }
                    catch (Exception e) { log.AppendLine($"[{tag}] EXCEPTION: {e}"); }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(parent.gameObject);
                        UnityEngine.Object.DestroyImmediate(ceilings.gameObject);
                    }
                }
            }
            catch (Exception e) { log.AppendLine("FATAL: " + e); }
            File.WriteAllText(Path.Combine(outDir, "stats.txt"), log.ToString());
            Debug.Log("[MapPreview]\n" + log);
        }

        private static void ZoneAudit(StringBuilder log)
        {
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Map/Furniture" });
            int with = 0, total = 0;
            var none = new StringBuilder();
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var piece = go != null ? go.GetComponent<FurniturePiece>() : null;
                if (piece == null) continue;
                total++;
                var zones = go.GetComponentsInChildren<ItemSpawnZone>(true);
                if (zones.Length > 0) with++;
                else none.AppendLine($"    {piece.Id} ({Path.GetFileNameWithoutExtension(path)}) h={piece.Height:0.00} areas={piece.Areas} placement={piece.Placement}");
            }
            log.AppendLine($"Zone audit: {with}/{total} furniture prefabs have at least one ItemSpawnZone. Without zones:");
            log.Append(none);
        }

        private static void SizeCheck(Transform root, StringBuilder log)
        {
            var list = root.GetComponentsInChildren<FurniturePiece>(true).Select(p =>
            {
                var rs = p.GetComponentsInChildren<Renderer>(true);
                var bb = rs.Length > 0 ? rs[0].bounds : new Bounds(p.transform.position, Vector3.zero);
                foreach (var r in rs) bb.Encapsulate(r.bounds);
                return (p, size: bb.size);
            }).ToList();
            log.AppendLine("    largest5: " + string.Join("; ", list.OrderByDescending(t => t.size.x * t.size.y * t.size.z).Take(5)
                .Select(t => $"{t.p.Id} {t.size.x:0.00}x{t.size.y:0.00}x{t.size.z:0.00}")));
            var over = list.Where(t => t.size.x > 4f || t.size.y > 4f || t.size.z > 4f).ToList();
            log.AppendLine(over.Count == 0 ? "    over4m: none" : "    over4m: " + string.Join("; ", over.Select(t => $"{t.p.Id} {t.size.x:0.00}x{t.size.y:0.00}x{t.size.z:0.00}")));
        }

        private static void PrefabDims(StringBuilder log)
        {
            log.AppendLine("Prefab dims (Footprint x,z / Height / model):");
            foreach (var (id, model) in new[] { ("steel_shelf", "steel_frame_shelves_01"), ("steel_shelf_narrow", "steel_frame_shelves_02"), ("steel_shelf_wide", "steel_frame_shelves_03"),
                         ("konbini_shelf", "steel_frame_shelves_03"), ("tool_cart", "tool_cart"), ("worn_rack", "worn_metal_rack"), ("bookshelf_worn", "wooden_bookshelf_worn"),
                         ("painted_cabinet", "painted_wooden_cabinet"), ("jangnong", "painted_wooden_cabinet_02"), ("filing", "drawer_cabinet") })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Map/Furniture/{id}.prefab");
                var p = go != null ? go.GetComponent<FurniturePiece>() : null;
                log.AppendLine(p == null ? $"    {id} ({model}): MISSING" : $"    {id} ({model}): footprint={p.Footprint.x:0.00}x{p.Footprint.y:0.00} height={p.Height:0.00}");
            }
        }

        private static Camera MakeCamera(string name)
        {
            var cam = new GameObject(name).AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.enabled = false;
            return cam;
        }

        private static void Render(Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
