using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using CoOpHorror.Gameplay;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CoOpHorror.Editor
{
    // The shop between stages (2026-12-11 우성): a run-down store that belongs with the ruined houses and the ship.
    // Rebuilt 2026-12-30 ("우리 게임 분위기는 살리면 좋겠어", then "전이랑 똑같이 돌리면 어떡해 맵 퀄리티를 높이긴 해야지"): an old
    // electrical workshop, 12 x 11 m under a 4.2 m steel roof (girders on columns, high windows, a duct, pipes, tubes
    // hanging in two rows), worn tiles broken away to the concrete, deck plates before the ship's own door. The crescent
    // counter with the visit's goods stands in the middle; west the barred checkout before iron cabinets and racks; east
    // the fridges, the vending machine, the ATM and the repair bench; along the partition the rack of old sets and the
    // switchboard, the neon bolt over the doorway between them. The gambling corner behind it is low, red and warm:
    // the wheel west, the slots east, the pachinko opposite the door, capsules and pusher along the partition, a booth,
    // a card table, strings of bulbs. No polished wood, brass or velvet furniture.
    // It stands in the prototype scene far south of the stage map. Furniture: tools/blender/make_store.py; machines: make_machines.py, make_roulette.py.
    // HIGHEST RULE (AGENTS.md): every visible piece gets its own mesh as its collider (ElecMoleHitboxes.Fit).
    public static partial class ElecMolePrototypeSetup
    {
        public static readonly Vector3 ShopOrigin = new(0f, 0f, -400f);
        private const string ShopPrefix = Prefix + "Shop";
        private const string ShopModelDir = "Assets/_Game/Art/Props/Shop";
        private const string ShopSurfaceDir = MaterialDir + "/ShopSurfaces";
        private const float ShopHalfX = 6f, ShopHalfZ = 8f, ShopHeight = 3.0f, ShopWall = 0.2f;
        private const float StoreHeight = 4.2f;      // under the store's steel roof; the gambling corner keeps its low ceiling (ShopHeight)
        private const float CasinoZ = 3f;            // the partition between the store and the gambling corner
        private const float DoorHalf = 1.5f, DoorTop = 2.2f;
        private const float Wainscot = 1.05f;

        [MenuItem("CoOp/Setup/Build ElecMole shop")]
        public static void BuildShopInScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            PrepareItemIcons();
            ConfigurePlayerItems();
            ConfigureGadgets();
            BuildShop();
            SaveShopScene(scene);
            Debug.Log("[ElecMole] Shop built at " + ShopOrigin);
        }

        private static void SaveShopScene(UnityEngine.SceneManagement.Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            // In-scene NetworkObjects need their GlobalObjectIdHash from the saved scene; regenerate and save again.
            var validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.name.StartsWith(ShopPrefix, StringComparison.Ordinal)) continue;
                foreach (var no in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    validate?.Invoke(no, null);
                    EditorUtility.SetDirty(no);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        // batch: Unity -batchmode -projectPath . -executeMethod CoOpHorror.Editor.ElecMolePrototypeSetup.BuildShopBatch -quit
        public static void BuildShopBatch()
        {
            Materials.Clear();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopInScene();
            Debug.Log(ElecMoleHitboxAudit.Run());
        }

        // Every Proto_Shop* root in the open scene, rebuilt.
        public static void BuildShop()
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith(ShopPrefix, StringComparison.Ordinal)) Object.DestroyImmediate(root);
            PreparePropTextures();

            var shop = new GameObject(ShopPrefix);
            shop.transform.position = ShopOrigin;
            var area = shop.AddComponent<ShopArea>();
            var lamps = shop.AddComponent<ShopLamps>();
            var t = shop.transform;
            BuildShopShell(Group(t, "Shell", Vector3.zero, 0f));
            area.Arrivals = BuildArrivals(t);
            BuildShopStore(Group(t, "Store", Vector3.zero, 0f));
            BuildShopCasino(Group(t, "Casino", Vector3.zero, 0f));
            BuildShopLights(Group(t, "Lights", Vector3.zero, 0f), lamps);
            BuildShopSigns(Group(t, "Signs", Vector3.zero, 0f));
            BuildShopGrime(Group(t, "Grime", Vector3.zero, 0f));
            foreach (var r in shop.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = true;
            ElecMoleHitboxes.Fit(shop, false);

            var machines = new List<GameObject>
            {
                BuildDepartButton(new Vector3(4.25f, 0f, -6.5f), -90f),
            };
            foreach (var m in machines)
            {
                foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                ElecMoleHitboxes.Fit(m, false);
            }
            BuildShopItems(); // the display counter and every good that can stand on it (ElecMoleShopItems.cs)
            BuildShopV25();   // all the gambling machines (ElecMoleCasino.cs)
            BuildContracts(); // the job board by the exit (ElecMoleV27.Contracts.cs)
        }

        private static Vector3 ShopPoint(Vector3 local) => ShopOrigin + local;

        // ---------------- surfaces ----------------

        // A copy of a photo surface (Materials/Surfaces, tiled per metre) with its colour multiplied by `tint`.
        private static Material ShopSurface(string name, string surface, Color tint, float smoothness = -1f, bool absolute = false)
        {
            var key = "ShopSurf_" + name;
            if (Materials.TryGetValue(key, out var cached) && cached != null) return cached;
            var source = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Materials/Surfaces/{surface}.mat");
            if (source == null) throw new InvalidOperationException("Missing surface " + surface);
            System.IO.Directory.CreateDirectory(ShopSurfaceDir);
            var path = $"{ShopSurfaceDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }
            var c = source.GetColor("_BaseColor");
            material.SetColor("_BaseColor", absolute ? new Color(tint.r, tint.g, tint.b, 1f) : new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, 1f));
            if (smoothness >= 0f) material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            Materials[key] = material;
            return material;
        }

        private static Material ShopFloorMat() => ShopSurface("Floor", "Surface_FloorTile", new Color(0.86f, 0.9f, 0.82f));
        private static Material ShopCarpetMat() => ShopSurface("Carpet", "Surface_FloorCarpet", new Color(1.25f, 0.42f, 0.48f));
        private static Material ShopConcreteMat() => ShopSurface("Concrete", "Surface_FloorConcrete", new Color(0.72f, 0.7f, 0.66f));
        private static Material ShopBlockMat() => ShopSurface("Blockwork", "Surface_WallConcrete", new Color(0.92f, 0.95f, 0.88f));
        private static Material ShopRoofMat() => NoSky(ShopSurface("Roof", "Surface_FloorConcrete", new Color(0.62f, 0.62f, 0.6f)));
        private static Material ShopCasinoPaperMat() => ShopSurface("CasinoWallpaper", "Surface_WallWallpaper", new Color(0.62f, 0.28f, 0.34f));
        private static Material ShopWainscotMat() => ShopSurface("Wainscot", "Surface_FloorPainted", new Color(0.62f, 0.66f, 0.6f), 0.2f);   // chipped green, as in the houses
        private static Material ShopCasinoWainscotMat() => NoSky(ShopSurface("CasinoWainscot", "Surface_FurnitureCabinet", new Color(0.45f, 0.3f, 0.3f)));
        private static Material ShopTrimMat() => ShopSurface("Trim", "Surface_FurnitureWood", new Color(0.55f, 0.45f, 0.38f));
        private static Material ShopCeilingMat() => ShopSurface("Ceiling", "Surface_CeilingTiles", new Color(0.82f, 0.84f, 0.76f));

        // A box whose UVs are in metres on every face, so the per-metre photo surfaces keep their real scale
        // (a scaled Unity cube would stretch one texture over each face). Static, so the mesh lives in the scene.
        private static GameObject MBox(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.GetComponent<MeshFilter>().sharedMesh = MetreCube(size, parent.TransformPoint(center) - ShopOrigin);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static Mesh MetreCube(Vector3 size, Vector3 offset)
        {
            var faces = new (Vector3 n, Vector3 v)[]
            {
                (Vector3.right, Vector3.up), (Vector3.left, Vector3.up), (Vector3.forward, Vector3.up), (Vector3.back, Vector3.up),
                (Vector3.up, Vector3.forward), (Vector3.down, Vector3.back),
            };
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var half = size / 2f;
            foreach (var (n, v) in faces)
            {
                var u = Vector3.Cross(n, v);
                var start = verts.Count;
                foreach (var (su, sv) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    var p = Vector3.Scale(n + su * u + sv * v, half);
                    verts.Add(p);
                    normals.Add(n);
                    var w = p + offset;
                    uvs.Add(new Vector2(Vector3.Dot(w, u), Vector3.Dot(w, v)));
                }
                tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            var mesh = new Mesh { name = "ShopBox" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------- room ----------------

        private static void BuildShopShell(Transform shell)
        {
            float x = ShopHalfX, z = ShopHalfZ, h = ShopHeight, t = ShopWall, sh = StoreHeight;
            var storeLen = CasinoZ + z;
            var casinoLen = z - CasinoZ;
            var storeMid = -z + storeLen / 2f;
            var casinoMid = CasinoZ + casinoLen / 2f;
            // floors: concrete under what is left of the store's tiles, boards and a stained wine carpet in the gambling corner
            MBox(shell, "FloorStore", new Vector3(0f, -0.1f, storeMid), new Vector3(2 * x, 0.2f, storeLen), ShopConcreteMat());
            BuildShopTiles(shell);
            MBox(shell, "FloorCasino", new Vector3(0f, -0.1f, casinoMid), new Vector3(2 * x, 0.2f, casinoLen), ShopMat("Plank"));
            var rug = new Vector3(9.8f, TileTop, 3.0f);     // the carpet covers the middle, held down by worn steel strips
            MBox(shell, "Carpet", new Vector3(0f, TileTop / 2f, 5.45f), rug, ShopCarpetMat());
            foreach (var e in new[] { -1f, 1f })
            {
                MBox(shell, "CarpetStrip", new Vector3(0f, 0.0065f, 5.45f + e * rug.z / 2f), new Vector3(rug.x + 0.05f, 0.013f, 0.05f), ShopMat("Bare"));
                MBox(shell, "CarpetStrip", new Vector3(e * rug.x / 2f, 0.0065f, 5.45f), new Vector3(0.05f, 0.013f, rug.z - 0.05f), ShopMat("Bare"));
            }
            BuildCeiling(shell);
            // outer walls: bare blocks over chipped green paint in the store, red paper over wood in the gambling corner
            void Wall(string name, Vector3 c, Vector3 s, Vector3 inward, bool casino)
            {
                MBox(shell, name, c, s, casino ? ShopCasinoPaperMat() : ShopBlockMat());
                var along = s.x > s.z ? new Vector3(s.x, 0f, 0f) : new Vector3(0f, 0f, s.z);
                var face = c + inward * (Mathf.Min(s.x, s.z) / 2f);
                MBox(shell, name + "_Wainscot", new Vector3(face.x, Wainscot / 2f, face.z) + inward * 0.015f, along + new Vector3(0f, Wainscot, 0f) + Abs(inward) * 0.03f, casino ? ShopCasinoWainscotMat() : ShopWainscotMat());
                MBox(shell, name + "_Rail", new Vector3(face.x, Wainscot + 0.03f, face.z) + inward * 0.03f, along + new Vector3(0f, 0.06f, 0f) + Abs(inward) * 0.06f, ShopTrimMat());
                MBox(shell, name + "_Skirt", new Vector3(face.x, 0.06f, face.z) + inward * 0.035f, along + new Vector3(0f, 0.12f, 0f) + Abs(inward) * 0.04f, ShopTrimMat());
            }
            Wall("WallWestStore", new Vector3(-x - t / 2f, sh / 2f, storeMid), new Vector3(t, sh, storeLen), Vector3.right, false);
            Wall("WallEastStore", new Vector3(x + t / 2f, sh / 2f, storeMid), new Vector3(t, sh, storeLen), Vector3.left, false);
            Wall("WallWestCasino", new Vector3(-x - t / 2f, h / 2f, casinoMid), new Vector3(t, h, casinoLen), Vector3.right, true);
            Wall("WallEastCasino", new Vector3(x + t / 2f, h / 2f, casinoMid), new Vector3(t, h, casinoLen), Vector3.left, true);
            Wall("WallNorth", new Vector3(0f, h / 2f, z + t / 2f), new Vector3(2 * x, h, t), Vector3.back, true);
            // the south wall carries the ship's own door in its frame: wall pieces round a 3.0 x 3.2 opening
            foreach (var sx in new[] { -1f, 1f })
            {
                var cx = sx * (x + 1.5f) / 2f;
                MBox(shell, "WallSouth", new Vector3(cx, sh / 2f, -z - t / 2f), new Vector3(x - 1.5f, sh, t), ShopBlockMat());
                var edge = x - 2.1f;    // the frame's plates cover the first 0.6 m
                var ex = sx * (2.1f + edge / 2f);
                MBox(shell, "SouthWainscot", new Vector3(ex, Wainscot / 2f, -z + 0.015f), new Vector3(edge, Wainscot, 0.03f), ShopWainscotMat());
                MBox(shell, "SouthRail", new Vector3(ex, Wainscot + 0.03f, -z + 0.03f), new Vector3(edge, 0.06f, 0.06f), ShopTrimMat());
                MBox(shell, "SouthSkirt", new Vector3(ex, 0.06f, -z + 0.035f), new Vector3(edge, 0.12f, 0.04f), ShopTrimMat());
            }
            MBox(shell, "WallSouthTop", new Vector3(0f, (3.2f + sh) / 2f, -z - t / 2f), new Vector3(3f, sh - 3.2f, t), ShopBlockMat());
            ShopShipPiece(shell, "doorframe", new Vector3(0f, 0f, -z), 0f);
            ShopShipPiece(shell, "door", new Vector3(0f, 0f, -z - 0.17f), 0f);
            for (var i = 0; i < 3; i++)
                for (var k = 0; k < 2; k++) ShopShipPiece(shell, "deck", new Vector3((i - 1) * 1.6f, 0f, -z + 0.8f + k * 1.6f), 0f);
            BuildShopSteel(shell);
            // the partition with its doorway (the bulb frame and neon sign go over it)
            var side = x - DoorHalf;
            foreach (var sx in new[] { -1f, 1f })
            {
                var cx = sx * (DoorHalf + side / 2f);
                MBox(shell, "PartitionStore", new Vector3(cx, sh / 2f, CasinoZ - 0.06f), new Vector3(side, sh, 0.12f), ShopBlockMat());
                MBox(shell, "PartitionCasino", new Vector3(cx, h / 2f, CasinoZ + 0.06f), new Vector3(side, h, 0.12f), ShopCasinoPaperMat());
                MBox(shell, "PartitionWainscotS", new Vector3(cx, Wainscot / 2f, CasinoZ - 0.135f), new Vector3(side, Wainscot, 0.03f), ShopWainscotMat());
                MBox(shell, "PartitionWainscotC", new Vector3(cx, Wainscot / 2f, CasinoZ + 0.135f), new Vector3(side, Wainscot, 0.03f), ShopCasinoWainscotMat());
                MBox(shell, "PartitionRailS", new Vector3(cx, Wainscot + 0.03f, CasinoZ - 0.15f), new Vector3(side, 0.06f, 0.06f), ShopTrimMat());
                MBox(shell, "PartitionRailC", new Vector3(cx, Wainscot + 0.03f, CasinoZ + 0.15f), new Vector3(side, 0.06f, 0.06f), ShopTrimMat());
                MBox(shell, "DoorJamb", new Vector3(sx * (DoorHalf - 0.04f), DoorTop / 2f, CasinoZ), new Vector3(0.08f, DoorTop, 0.34f), ShopTrimMat());
            }
            MBox(shell, "LintelStore", new Vector3(0f, (DoorTop + sh) / 2f, CasinoZ - 0.06f), new Vector3(2 * DoorHalf, sh - DoorTop, 0.12f), ShopBlockMat());
            MBox(shell, "LintelCasino", new Vector3(0f, (DoorTop + h) / 2f, CasinoZ + 0.06f), new Vector3(2 * DoorHalf, h - DoorTop, 0.12f), ShopCasinoPaperMat());
            MBox(shell, "DoorHead", new Vector3(0f, DoorTop - 0.04f, CasinoZ), new Vector3(2 * DoorHalf, 0.08f, 0.34f), ShopTrimMat());
        }

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // The store's concrete roof, and the low tile ceiling of the gambling corner behind the partition.
        private static void BuildCeiling(Transform shell)
        {
            float x = ShopHalfX + ShopWall, z = ShopHalfZ + ShopWall;
            MBox(shell, "Roof", new Vector3(0f, StoreHeight + 0.05f, (CasinoZ - z) / 2f), new Vector3(2 * x, 0.1f, CasinoZ + z), ShopRoofMat());
            MBox(shell, "CeilingCasino", new Vector3(0f, ShopHeight + 0.05f, (CasinoZ + z) / 2f), new Vector3(2 * x, 0.1f, z - CasinoZ), ShopCeilingMat());
            foreach (var bx in new[] { -1.99f, 1.99f })     // old beams; the strings of bulbs are hooked to them
                MBox(shell, "CeilingBeam", new Vector3(bx, ShopHeight - 0.06f, (CasinoZ + 0.12f + ShopHalfZ) / 2f), new Vector3(0.16f, 0.12f, ShopHalfZ - CasinoZ - 0.12f), ShopTrimMat());
        }

        private const float Tile = 0.4f, TileTop = 0.01f;   // Surface_FloorTile's own squares
        private static readonly (Vector2 at, float r)[] BareFloor = { (new(4.7f, -3.6f), 1.15f), (new(-3.3f, 0.6f), 1.35f), (new(3.3f, 1.7f), 1.2f), (new(-2.9f, -6.6f), 1f), (new(1.4f, -3.9f), 0.5f), (new(-5.6f, 2.6f), 1.3f), (new(5.6f, -7.6f), 1.2f) };

        // What is left of the store's tiles: 1 cm of them on the concrete, square by square, broken away in patches.
        private static void BuildShopTiles(Transform shell)
        {
            var rng = new System.Random(30);
            var floor = ShopFloorMat();
            const float phase = 0.113f;     // where the photo's joints fall
            bool Laid(float cx, float cz)
            {
                if (Mathf.Abs(cx) < 2.41f && cz < -4.79f) return false;        // the deck plates
                foreach (var (at, r) in BareFloor)
                {
                    var d = Vector2.Distance(at, new Vector2(cx, cz)) / r;
                    if (d < 0.65f || d < 1.1f && rng.NextDouble() > (d - 0.6f) * 2f) return false;
                }
                return rng.NextDouble() > 0.012f;
            }
            for (var k = -20; ; k++)
            {
                var z0 = Mathf.Max(-ShopHalfZ, k * Tile + phase - Tile);
                var z1 = Mathf.Min(CasinoZ, k * Tile + phase);
                if (z1 <= -ShopHalfZ) continue;
                if (z0 >= CasinoZ - 0.01f) break;
                var from = float.NaN;
                for (var i = -15; i <= 15; i++)
                {
                    var laid = i < 15 && Laid((i + 0.5f) * Tile, (z0 + z1) / 2f);
                    if (laid && float.IsNaN(from)) from = i * Tile;
                    if (laid || float.IsNaN(from)) continue;
                    var to = i * Tile;
                    MBox(shell, "Tiles", new Vector3((from + to) / 2f, TileTop / 2f, (z0 + z1) / 2f), new Vector3(to - from, TileTop, z1 - z0), floor);
                    from = float.NaN;
                }
            }
            foreach (var (at, r) in BareFloor)      // a few broken loose
                for (var n = 0; n < 3; n++)
                {
                    var a = rng.NextDouble() * Mathf.PI * 2f;
                    var d = r * (0.2f + 0.5f * (float)rng.NextDouble());
                    var p = at + new Vector2(Mathf.Cos((float)a), Mathf.Sin((float)a)) * d;
                    if (Mathf.Abs(p.x) > 5.6f || p.y < -7.6f || p.y > 2.6f) continue;
                    var loose = MBox(shell, "LooseTile", Vector3.zero, new Vector3(Tile * (n == 0 ? 0.97f : 0.45f), TileTop, Tile * (n == 2 ? 0.5f : 0.95f)), floor);
                    loose.transform.localPosition = new Vector3(p.x, TileTop / 2f + 0.001f * n, p.y);
                    loose.transform.localRotation = Quaternion.Euler(0f, rng.Next(360), 0f);
                }
        }

        private static readonly float[] Girders = { -6.4f, -3.8f, -1.2f, 1.4f };

        // The roof's steel and what hangs under it.
        private static void BuildShopSteel(Transform shell)
        {
            float x = ShopHalfX;
            foreach (var gz in Girders)
            {
                ShopModel(shell, "ShopTruss", new Vector3(0f, StoreHeight, gz), 0f);
                foreach (var sx in new[] { -1f, 1f })   // a column where the wall is free, a short one over the furniture
                    ShopModel(shell, gz < -6f || sx < 0f && gz > -1.3f && gz < 0f ? "ShopColumn" : "ShopCorbel", new Vector3(sx * (x - 0.062f), 0f, gz), sx < 0f ? 90f : -90f);
            }
            foreach (var wz in new[] { -5.1f, -2.5f, 0.1f })
                foreach (var sx in new[] { -1f, 1f }) ShopModel(shell, "ShopWindow", new Vector3(sx * x, 3.2f, wz), sx < 0f ? 90f : -90f);
            for (var i = 0; i < 3; i++)
            {
                var pz = -6.2f + i * 3.6f;
                ShopModel(shell, "ShopDuct", new Vector3(-4.75f, StoreHeight - 0.785f, pz), 90f);
                ShopModel(shell, "ShopPipes", new Vector3(4.75f, StoreHeight - 0.69f, pz), 90f);
            }
        }

        // One of the ship's own pieces (fn_ship_*), duller: here it has no cabin to mirror.
        private static Transform ShopShipPiece(Transform parent, string name, Vector3 local, float yaw)
        {
            var piece = KitPiece(parent, name, local, yaw);
            foreach (var r in piece.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (var i = 0; i < mats.Length; i++)
                {
                    var key = "ShopShip_" + name + i;
                    if (!Materials.TryGetValue(key, out var m) || m == null)
                    {
                        System.IO.Directory.CreateDirectory(ShopSurfaceDir);
                        var path = $"{ShopSurfaceDir}/Ship_{name}{(i == 0 ? "" : i.ToString())}.mat";
                        m = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (m == null) { m = new Material(mats[i]); AssetDatabase.CreateAsset(m, path); }
                        else m.CopyPropertiesFromMaterial(mats[i]);
                        m.SetTexture("_MetallicGlossMap", null);
                        m.DisableKeyword("_METALLICSPECGLOSSMAP");
                        m.SetFloat("_Metallic", 0f);
                        m.SetFloat("_Smoothness", 0.3f);
                        NoSky(m);
                        Materials[key] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            foreach (var part in piece.GetComponentsInChildren<Component>()) PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            return piece;
        }

        private static Material ShopHazardMat() => Mat("ShopHazardTex", Color.white, tex: Texture("Hazard"), tiling: 2f);

        private static Transform[] BuildArrivals(Transform shop)
        {
            var spots = new Transform[6];
            for (var i = 0; i < spots.Length; i++)
            {
                var t = new GameObject("Arrival_" + i).transform;
                t.SetParent(shop, false);
                t.localPosition = new Vector3(-1.5f + (i % 3) * 1.5f, 1.05f, -ShopHalfZ + 0.9f + (i / 3) * 0.9f);
                t.localRotation = Quaternion.identity; // facing into the shop (+Z)
                spots[i] = t;
            }
            return spots;
        }

        // ---------------- props ----------------

        // A free-pack prop (ThirdParty path, e.g. PH("cardboard_box_01")) scaled to `height`, bottom centre at
        // `pos`, front turned to `yaw`. Returns the group; `size` is its footprint after scaling (world axes).
        private static Transform ShopProp(Transform parent, string model, Vector3 pos, float yaw, float height, out Vector3 size)
        {
            var group = Group(parent, "Prop_" + System.IO.Path.GetFileName(model), pos, yaw);
            size = Vector3.zero;
            var source = PropModel(model);
            if (source == null) return group;
            var probe = (GameObject)Object.Instantiate(source);
            var native = Bounds(probe).size;
            Object.DestroyImmediate(probe);
            var fitted = native * (height / Mathf.Max(native.y, 1e-5f));
            Dress(group, model, Vector3.zero, fitted, 0f, true);
            size = Bounds(group.gameObject).size;
            return group;
        }

        private static Transform ShopProp(Transform parent, string model, Vector3 pos, float yaw, float height) =>
            ShopProp(parent, model, pos, yaw, height, out _);

        // A prop pushed back against a wall: `pos` gives the spot along the wall, `wall` the wall plane's
        // coordinate on `axis` (0 = x, 2 = z) and `inward` the direction into the room.
        private static Transform ShopWallProp(Transform parent, string model, Vector3 pos, float yaw, float height, int axis, float wall, float inward, float gap = 0.02f)
        {
            var group = ShopProp(parent, model, pos, yaw, height);
            var b = Bounds(group.gameObject);
            var back = inward > 0f ? b.min[axis] : b.max[axis];
            var shift = (ShopOrigin[axis] + wall + inward * gap) - back;
            var p = group.position;
            p[axis] += shift;
            group.position = p;
            return group;
        }

        // Props in a row along the east wall (facing -X), each starting where the last one ended. Returns the end z.
        private static float WallRow(Transform parent, float x, float startZ, params (string model, float height, float gap)[] items)
        {
            var cursor = startZ;
            foreach (var (model, height, gap) in items)
            {
                var g = ShopWallProp(parent, model, new Vector3(x, 0f, cursor), -90f, height, 0, x, -1f, gap);
                var b = Bounds(g.gameObject);
                var shift = ShopOrigin.z + cursor - b.min.z;
                g.position += new Vector3(0f, 0f, shift);
                cursor = b.max.z + shift - ShopOrigin.z + 0.05f;
            }
            return cursor;
        }

        // A shelf model stretched to an exact box (Dress), then stocked: the shelf levels are found from the
        // model's own upward faces and filled with props from `stock`.
        private static Transform StockedShelf(Transform parent, string model, Vector3 pos, float yaw, Vector3 size, string[] stock, int seed, float fill = 0.85f)
        {
            var group = Group(parent, "Shelf_" + System.IO.Path.GetFileName(model), pos, yaw);
            var holder = Dress(group, model, Vector3.zero, size, 0f, false);
            if (holder == null) return group;
            var levels = ShelfLevels(group, size);
            var rng = new System.Random(seed);
            foreach (var level in levels)
            {
                var room = (levels.IndexOf(level) + 1 < levels.Count ? levels[levels.IndexOf(level) + 1] : ShopHeight - 0.3f) - level - 0.04f;
                if (room < 0.12f) continue;
                var xCur = -size.x / 2f + 0.06f;
                while (xCur < size.x / 2f - 0.12f)
                {
                    if (rng.NextDouble() > fill) { xCur += 0.18f; continue; }
                    var model2 = stock[rng.Next(stock.Length)];
                    var h = StockHeight(model2) * (0.9f + 0.2f * (float)rng.NextDouble());
                    if (h > room) h = room * 0.9f;
                    var item = ShopProp(group, model2, new Vector3(0f, level + 0.002f, 0f), (rng.Next(2) == 0 ? 0f : 180f) + rng.Next(-12, 13), h, out var s);
                    var w = Mathf.Max(s.x, s.z);
                    var d = Mathf.Min(s.x, s.z);
                    if (xCur + w > size.x / 2f - 0.04f || d > size.z - 0.04f) { Object.DestroyImmediate(item.gameObject); break; }
                    item.localPosition = new Vector3(xCur + w / 2f, level + 0.002f, (float)(rng.NextDouble() - 0.5) * Mathf.Max(0f, size.z - d - 0.06f) * 0.6f);
                    xCur += w + 0.02f + (float)rng.NextDouble() * 0.05f;
                }
            }
            return group;
        }

        private static float StockHeight(string model) => System.IO.Path.GetFileName(model) switch
        {
            "cardboard_box_01" => 0.3f,
            "oil_tin" => 0.26f,
            "metal_jerrycan" => 0.36f,
            "metal_jerrycan_green" => 0.36f,
            "plastic_bottle_gallon" => 0.27f,
            "can_rusted" => 0.13f,
            "russian_food_cans_01" => 0.1f,
            "long_life_food" => 0.16f,
            "plastic_crate_01" => 0.26f,
            "pg_carton" => 0.24f,
            "pg_tote_box" => 0.24f,
            "pg_wine_bottles" => 0.3f,
            "pg_gas_canister" => 0.3f,
            "binder_notebook" => 0.26f,
            "boombox" => 0.2f,
            "portable_cassette_player" => 0.08f,
            _ => 0.22f,
        };

        // Heights (in group space) of a shelf model's horizontal boards: upward faces covering a good part of the footprint.
        private static List<float> ShelfLevels(Transform group, Vector3 size)
        {
            var area = new SortedDictionary<int, float>();
            foreach (var mf in group.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                ElecMoleHitboxes.MakeReadable(mesh);
                var v = mesh.vertices;
                var tris = mesh.triangles;
                for (var i = 0; i < tris.Length; i += 3)
                {
                    var a = group.InverseTransformPoint(mf.transform.TransformPoint(v[tris[i]]));
                    var b = group.InverseTransformPoint(mf.transform.TransformPoint(v[tris[i + 1]]));
                    var c = group.InverseTransformPoint(mf.transform.TransformPoint(v[tris[i + 2]]));
                    var cross = Vector3.Cross(b - a, c - a);
                    if (cross.magnitude < 1e-8f) continue;
                    var n = cross.normalized;
                    if (n.y < 0.95f) continue;
                    var key = Mathf.RoundToInt((a.y + b.y + c.y) / 3f * 100f);
                    area.TryGetValue(key, out var sum);
                    area[key] = sum + cross.magnitude / 2f;
                }
            }
            var levels = new List<float>();
            var footprint = size.x * size.z;
            var keys = new List<int>(area.Keys);
            for (var i = 0; i < keys.Count; i++)
            {
                // merge neighbouring centimetres
                var total = area[keys[i]];
                var j = i;
                while (j + 1 < keys.Count && keys[j + 1] - keys[i] <= 2) total += area[keys[++j]];
                var y = keys[j] / 100f;
                if (total > footprint * 0.3f && y > 0.05f && (levels.Count == 0 || y - levels[levels.Count - 1] > 0.15f)) levels.Add(y);
                i = j;
            }
            return levels;
        }

        // ---------------- the store ----------------

        private static readonly string[] GarageStock = { PH("oil_tin"), PH("metal_jerrycan"), PH("metal_jerrycan_green"), PH("plastic_bottle_gallon"), PH("can_rusted"), PH("cardboard_box_01") };
        private static readonly string[] FoodStock = { PH("long_life_food"), PH("russian_food_cans_01"), PH("can_rusted"), PH("cardboard_box_01"), PG("carton"), PH("plastic_bottle_gallon") };
        private static readonly string[] BackroomStock = { PH("cardboard_box_01"), PG("carton"), PG("tote_box"), PH("binder_notebook"), PH("oil_tin"), PH("plastic_crate_01") };
        private static readonly float[] UnitLevels = { 0.84f, 1.16f, 1.47f, 1.78f };   // make_store.py, UNIT_LEVELS
        private const float WallGap = 0.06f;    // (the dado rail stands 0.06 m proud)

        // One wall cabinet with its goods: a name per run (make_store.py's ShopStock*), two to a shelf, from the counter up.
        private static void WallUnit(Transform parent, Vector3 pos, float yaw, params string[] stock)
        {
            var unit = Group(parent, "WallUnit", pos, yaw);
            ShopModel(unit, "ShopWallUnit", Vector3.zero, 0f);
            PointLight(unit, "ShelfLight", new Vector3(0f, 1.95f, 0.62f), new Color(1f, 0.88f, 0.7f), 0.8f, 1.8f);   // the strip under its cornice
            for (var i = 0; i < stock.Length; i++)
            {
                if (stock[i] == null) continue;
                var level = i / 2;
                ShopModel(unit, "ShopStock" + stock[i], new Vector3((i % 2 == 0 ? 1f : -1f) * 0.37f, UnitLevels[level] + 0.001f, level == 0 ? 0.2f : 0.15f), 0f);
            }
        }

        private static void BuildShopStore(Transform store)
        {
            float x = ShopHalfX, z = ShopHalfZ;
            // --- the west wall: iron cabinets of electrical goods behind the till, steel racks of junk to the north ---
            var west = new[]
            {
                new[] { "Parcels", "Reels", "Boxes", "Bulbs", "Jars", null, "Radios", null },
                new[] { null, "Radios", null, "Boxes", "Reels", "Bulbs", "Bottles", null },
                new[] { "Jars", null, "Tins", "Tins", null, "Bottles", "Parcels", null },
            };
            for (var i = 0; i < west.Length; i++) WallUnit(store, new Vector3(-x + WallGap, 0f, -5.4f + i * 1.65f), 90f, west[i]);
            foreach (var (sz, seed) in new[] { (-0.36f, 6), (1.0f, 7) })
                StockedShelf(store, PH("steel_frame_shelves_02"), new Vector3(-x + 0.3f, 0f, sz), 90f, new Vector3(1.3f, 1.85f, 0.46f), FoodStock, seed);
            ShopProp(store, PH("cardboard_box_01"), new Vector3(-5.55f, 0f, 2.05f), 12f, 0.42f);
            ShopProp(store, PH("cardboard_box_01"), new Vector3(-5.5f, 0.42f, 2.02f), -20f, 0.36f);

            // --- the checkout before it ---
            var till = Group(store, "Till", new Vector3(-4.25f, 0f, -4.6f), 90f); // its front faces +X (the room)
            ShopModel(till, "ShopTill", Vector3.zero, 0f);
            ShopProp(till, PH("CashRegister_01"), new Vector3(0.5f, 1.001f, 0f), 0f, 0.32f);
            ShopProp(till, PH("papers"), new Vector3(-0.4f, 1.001f, 0.02f), 17f, 0.02f);
            ShopProp(till, PH("clipboard"), new Vector3(-0.8f, 1.001f, 0.05f), -8f, 0.03f);
            ShopProp(till, PH("stationery_supplies"), new Vector3(-0.05f, 1.001f, -0.15f), 30f, 0.12f);
            ShopProp(till, PH("boombox"), new Vector3(-1.02f, 1.001f, -0.12f), 12f, 0.2f);
            ShopModel(till, "ShopCage", Vector3.zero, 0f);       // barred, with a hatch to pay through
            ShopProp(store, PH("metal_stool_01"), new Vector3(-5.0f, 0f, -4.9f), 20f, 0.68f);

            // --- by the hatch: a pallet of goods under the specials, alarm, extinguisher, camera ---
            ShopProp(store, PG("pallet_boxes"), new Vector3(-3.6f, 0f, -7.15f), 8f, 1.05f);
            ShopWallProp(store, PH("fire_alarm"), new Vector3(-x, 1.45f, -6.75f), 90f, 0.22f, 0, -x, 1f);
            ShopWallProp(store, PH("korean_fire_extinguisher_01"), new Vector3(-x, 0f, -7.0f), 90f, 0.55f, 0, -x, 1f, 0.06f);
            ShopWallProp(store, ShipProp("CctvCam"), new Vector3(-x, 2.6f, -7.3f), 90f + 35f, 0.22f, 0, -x, 1f, 0.01f);
            ShopWallProp(store, PH("wall_clock"), new Vector3(3f, 2.4f, -z), 0f, 0.36f, 2, -z, 1f);

            // --- the east wall: drinks fridges, a vending machine, the electric ATM, a water cooler, a rack of cans ---
            var end = WallRow(store, x, -5.3f, (PG("drinks_fridge"), 2.0f, WallGap), (PG("drinks_fridge"), 2.0f, WallGap), (IT("vend_jp"), 1.85f, WallGap),
                (IT("cc_atm"), 1.6f, WallGap), (PG("water_cooler"), 1.2f, WallGap), (PH("metal_trash_can"), 0.72f, WallGap));
            Debug.Log($"[ElecMole] shop east wall row ends at z {end:0.00}");
            ShopWallProp(store, FN("us_toolwall"), new Vector3(x, 0f, 1.5f), -90f, 1.86f, 0, x, -1f, WallGap);   // where things get mended
            ShopProp(store, PH("WetFloorSign_01"), new Vector3(4.2f, 0f, -3.1f), -70f, 0.62f);

            // --- the partition: the rack of old sets, some still on, and the shop's own switchboard ---
            ShopModel(store, "ShopTvWall", new Vector3(-3.75f, 0f, CasinoZ - 0.18f), 180f);
            ShopModel(store, "ShopSwitchboard", new Vector3(3.35f, 0f, CasinoZ - 0.18f), 180f);
            ShopProp(store, IT("cc_cabledrum"), new Vector3(4.85f, 0f, 2.5f), 25f, 0.5f);

            // --- the depart corner: the money screen behind the console, hazard paint on the floor ---
            ShopModel(store, "ShopMoneyScreen", new Vector3(5.45f, 0f, -6.5f), -90f);
            var hazard = ShopHazardMat();
            MBox(store, "HazardN", new Vector3(4.75f, 0.008f, -5.62f), new Vector3(2.3f, 0.016f, 0.12f), hazard);
            MBox(store, "HazardS", new Vector3(4.75f, 0.008f, -7.38f), new Vector3(2.3f, 0.016f, 0.12f), hazard);
            MBox(store, "HazardW", new Vector3(3.66f, 0.008f, -6.5f), new Vector3(0.12f, 0.016f, 1.64f), hazard);
        }

        // ---------------- the gambling corner ----------------

        private static void BuildShopCasino(Transform casino)
        {
            float x = ShopHalfX, z = ShopHalfZ;
            // the north wall: stools and work lamps for the pachinko row, jukebox on its left, arcade cabinets on its right
            for (var i = 0; i < 3; i++)
            {
                ShopProp(casino, PH("bar_chair_round_01"), new Vector3(-1.05f + i * 1.05f, 0f, z - 1.05f), 0f, 0.74f);
                ShopProp(casino, PH("hanging_industrial_lamp"), new Vector3(-1.05f + i * 1.05f, ShopHeight - 0.7f, z - 1.15f), 0f, 0.7f);
            }
            ShopProp(casino, PH("ceiling_fan"), new Vector3(0f, ShopHeight - 0.55f, 5.0f), 0f, 0.55f);
            ShopWallProp(casino, PG("jukebox"), new Vector3(-2.7f, 0f, z), 180f, 1.5f, 2, z, -1f, WallGap + 0.01f);
            ShopWallProp(casino, PG("arcade"), new Vector3(2.4f, 0f, z), 180f, 1.75f, 2, z, -1f, WallGap + 0.01f);
            ShopWallProp(casino, FN("us_pinball"), new Vector3(3.45f, 0f, z), 180f, 1.75f, 2, z, -1f, WallGap + 0.01f);
            ShopWallProp(casino, FN("us_claw"), new Vector3(4.55f, 0f, z), 180f, 1.85f, 2, z, -1f, WallGap + 0.01f);
            ShopProp(casino, PH("potted_plant_02"), new Vector3(5.5f, 0f, z - 0.5f), 0f, 1.1f);
            // the north-west corner: a booth to sit and watch from; a hand of cards left on the table; popcorn in the south-west one
            ShopWallProp(casino, FN("us_booth"), new Vector3(-4.75f, 0f, z), 180f, 1.07f, 2, z, -1f, WallGap + 0.01f);
            ShopModel(casino, "ShopCardTable", new Vector3(-1.95f, 0f, 5.45f), 0f);
            foreach (var a in new[] { 80f, 255f })
            {
                var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.82f;
                ShopProp(casino, PH("metal_stool_01"), new Vector3(-1.95f, 0f, 5.45f) + d, a, 0.6f);
            }
            ShopWallProp(casino, FN("us_popcorn"), new Vector3(-5.2f, 0f, CasinoZ + 0.12f), 0f, 1.5f, 2, CasinoZ + 0.12f, 1f, WallGap + 0.01f);
            // strings of bulbs from wall to wall, pictures on the bare walls
            foreach (var bz in new[] { 4.35f, 6.25f })
                for (var i = -1; i <= 1; i++) ShopModel(casino, "ShopBulbString", new Vector3(i * 3.98f, ShopHeight - 0.08f, bz), 0f);
            ShopWallProp(casino, PH("hanging_picture_frame_01"), new Vector3(-x, 1.7f, 7.25f), 90f, 0.55f, 0, -x, 1f);
            ShopWallProp(casino, PH("fancy_picture_frame_01"), new Vector3(-4.75f, 1.6f, z), 180f, 0.7f, 2, z, -1f);
            ShopWallProp(casino, PH("hanging_picture_frame_03"), new Vector3(2.15f, 1.75f, CasinoZ + 0.12f), 0f, 0.5f, 2, CasinoZ + 0.12f, 1f);
            ShopWallProp(casino, PH("dartboard"), new Vector3(5.3f, 1.75f, CasinoZ + 0.12f), 0f, 0.45f, 2, CasinoZ + 0.12f, 1f);
        }

        // A shop model (tools/blender/make_*.py) with its front (+Z) facing `yaw`, under `parent` in its local space.
        private static GameObject ShopModel(Transform parent, string name, Vector3 localPosition, float yaw)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ShopModelDir}/{name}.fbx");
            if (model == null) throw new InvalidOperationException($"Missing {ShopModelDir}/{name}.fbx (run tools/blender/make_shop.py)");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.localRotation; // keep the importer's axis fix
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (var i = 0; i < mats.Length; i++) mats[i] = ShopMat(mats[i] != null ? mats[i].name : "Dark");
                r.sharedMaterials = mats;
            }
            // a first Fit reimports the model to read its mesh, which drops overrides that are not recorded
            foreach (var part in go.GetComponentsInChildren<Component>()) PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            return go;
        }

        // Television snow, for the sets on the rack (ShopStatic makes it jump).
        private static Texture2D SnowTexture()
        {
            const string path = "Assets/_Game/Art/Props/Shop/ShopSnow.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null) return texture;
            texture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "ShopSnow", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var rng = new System.Random(7);
            for (var y = 0; y < 64; y++)
            {
                var line = 0.75f + 0.25f * (float)rng.NextDouble();
                for (var px = 0; px < 64; px++)
                {
                    var v = (0.25f + 0.75f * (float)rng.NextDouble()) * line;
                    texture.SetPixel(px, y, new Color(v, v, v, 1f));
                }
            }
            texture.Apply();
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        // Dark furniture indoors: without this the sky's reflection lies over it as a blue-grey film.
        private static Material NoSky(Material m)
        {
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material ShopMat(string slot)
        {
            var name = "Shop" + slot;
            if (Materials.TryGetValue(name, out var cached) && cached != null) return cached;
            Material m;
            switch (slot)
            {
                case "Glass": m = ShopGlass(); break;
                // worn painted metal on the cabinets (rusty_painted_metal is red paint, recoloured by the tint)
                case "Red": m = ShopSurface("ShopRed", "Surface_MetalPainted", new Color(1.25f, 0.95f, 0.9f)); break;
                case "White": m = ShopSurface("ShopWhite", "Surface_WallPlaster", new Color(1.05f, 1.05f, 1f)); break;
                case "Steel": m = ShopSurface("ShopSteel", "Surface_MetalShutter", new Color(0.6f, 0.62f, 0.64f), absolute: true); break;
                case "Dark": m = ShopSurface("ShopDark", "Surface_MetalDark", new Color(0.42f, 0.42f, 0.45f)); break;
                case "Blue": m = ShopSurface("ShopBlue", "Surface_MetalDark", new Color(1.1f, 1.15f, 1.3f)); break;
                case "Wood": m = ShopSurface("ShopWood", "Surface_FurnitureWood", Color.white); break;
                case "Mahogany": m = ShopSurface("Mahogany", "Surface_FurnitureWood", new Color(0.62f, 0.27f, 0.2f), 0.62f); break;
                case "Iron": m = NoSky(ShopSurface("Iron", "Surface_FloorMetal", new Color(0.62f, 0.62f, 0.6f), 0.25f)); break;
                case "ChipGreen": m = NoSky(ShopSurface("ChipGreen", "Surface_FloorPainted", new Color(0.78f, 0.8f, 0.74f), 0.2f)); break;
                case "Plank": m = NoSky(ShopSurface("Plank", "Surface_FurniturePlanks", new Color(0.72f, 0.66f, 0.6f), 0.15f)); break;
                case "CagePaint": m = NoSky(ShopSurface("CagePaint", "Surface_FloorPainted", new Color(0.6f, 0.66f, 0.62f), 0.25f)); break;
                case "Galv": m = NoSky(ShopSurface("Galv", "Surface_WallPlaster", new Color(0.52f, 0.56f, 0.58f), 0.35f)); break;
                case "NightGlass": m = Mat(name, new Color(0.085f, 0.13f, 0.16f), unlit: true); break;
                case "NeonYellow": m = Mat(name, new Color(1f, 0.86f, 0.4f), unlit: true); break;
                case "NeonRed": m = Mat(name, new Color(1f, 0.25f, 0.16f), unlit: true); break;
                case "Static": m = Mat(name, new Color(0.85f, 0.95f, 1f), unlit: true, tex: SnowTexture(), tiling: 2.5f); break;
                case "Opal": m = Mat(name, new Color(1f, 0.93f, 0.78f), unlit: true); break;
                case "LampA":
                case "LampB": m = Mat(name, new Color(1f, 0.82f, 0.38f), unlit: true); break;
                case "Screen": m = Mat(name, new Color(0.02f, 0.05f, 0.1f), unlit: true); break;
                case "Hazard": m = ShopHazardMat(); break;
                case "CaseGlass": m = ShopGlass("ShopCaseGlass", new Color(0.8f, 0.92f, 1f, 0.04f), false); break;   // clear: what is behind it is the show
                case "Onyx": m = Lacquer("Dark", 1f); break;
                default:
                    var color = slot switch
                    {
                        "Yellow" => new Color(0.95f, 0.76f, 0.15f),
                        "Chrome" => new Color(0.62f, 0.64f, 0.66f),
                        "Board" => new Color(0.15f, 0.3f, 0.8f),
                        "Green" => new Color(0.2f, 0.62f, 0.25f),
                        "Gold" => new Color(0.95f, 0.68f, 0.15f),
                        "Pink" => new Color(0.78f, 0.12f, 0.3f),
                        "Prize" => new Color(0.85f, 0.85f, 0.85f),
                        "Rubber" => new Color(0.04f, 0.04f, 0.04f),
                        "Fur" => new Color(0.58f, 0.33f, 0.13f),
                        "Skin" => new Color(0.8f, 0.42f, 0.4f),
                        "Bulb" => new Color(1f, 0.92f, 0.68f),
                        "Label" => new Color(0.88f, 0.85f, 0.74f),
                        "Brass" => new Color(0.95f, 0.66f, 0.27f),
                        "Velvet" => new Color(0.36f, 0.012f, 0.035f),
                        "Ivory" => new Color(0.93f, 0.88f, 0.74f),
                        "Ink" => new Color(0.16f, 0.01f, 0.01f),
                        "GemRed" => new Color(0.75f, 0.02f, 0.04f),
                        "GemGreen" => new Color(0.03f, 0.5f, 0.16f),
                        "GemBlue" => new Color(0.03f, 0.13f, 0.6f),
                        "GemPink" => new Color(0.8f, 0.08f, 0.35f),
                        "LacqBlue" => new Color(0.05f, 0.2f, 0.72f),
                        "LacqNavy" => new Color(0.02f, 0.07f, 0.32f),
                        "Pocket" => new Color(0.6f, 0.6f, 0.6f),
                        "Cream" => new Color(0.62f, 0.58f, 0.48f),
                        "Amber" => new Color(0.42f, 0.22f, 0.06f),
                        "Kraft" => new Color(0.42f, 0.32f, 0.22f),
                        "Bare" => new Color(0.36f, 0.35f, 0.33f),       // bare steel, dulled by hands
                        "DeadScreen" => new Color(0.03f, 0.04f, 0.04f),
                        "Copper" => new Color(0.5f, 0.27f, 0.14f),
                        "Baize" => new Color(0.05f, 0.2f, 0.11f),
                        "TinRed" => new Color(0.4f, 0.11f, 0.08f),
                        "TinTeal" => new Color(0.13f, 0.27f, 0.27f),
                        "TinMustard" => new Color(0.5f, 0.37f, 0.14f),
                        "TinNavy" => new Color(0.12f, 0.15f, 0.22f),
                        "GemAmber" => new Color(0.95f, 0.5f, 0.03f),
                        _ => new Color(0.08f, 0.08f, 0.09f),
                    };
                    m = Mat(name, color);
                    if (slot == "Pink")
                    {
                        m.SetFloat("_Smoothness", 0.45f);
                        EditorUtility.SetDirty(m);
                    }
                    if (slot is "Brass" or "Ivory" || slot.StartsWith("Gem", StringComparison.Ordinal))
                    {
                        m.SetFloat("_Metallic", slot == "Brass" ? 0.75f : 0f);
                        m.SetFloat("_Smoothness", slot == "Brass" ? 0.74f : slot == "Ivory" ? 0.4f : 0.9f);
                        EditorUtility.SetDirty(m);
                    }
                    if (slot == "Bare" || slot.StartsWith("Tin", StringComparison.Ordinal))
                    {
                        m.SetFloat("_Metallic", slot == "Bare" ? 0.4f : 0f);
                        m.SetFloat("_Smoothness", 0.35f);
                        NoSky(m);
                    }
                    if (slot is "Chrome" or "Gold")
                    {
                        m.SetFloat("_Metallic", 0.7f);
                        m.SetFloat("_Smoothness", 0.6f);
                        EditorUtility.SetDirty(m);
                    }
                    break;
            }
            Materials[name] = m;
            return m;
        }

        // See-through glass (the gacha globe, the pachinko front, the display counters' hood).
        private static Material ShopGlass() => ShopGlass("ShopGlass", new Color(0.75f, 0.9f, 1f, 0.16f));

        private static Material ShopGlass(string name, Color color, bool shiny = true)
        {
            var path = $"{MaterialDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0.92f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (!shiny)   // no lamp glare on the pane
            {
                m.SetFloat("_BlendModePreserveSpecular", 0f);   // else Unity adds the pane's own shade on top: fog
                m.SetFloat("_SpecularHighlights", 0f);
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------- lights ----------------

        private static void BuildShopLights(Transform lights, ShopLamps lamps)
        {
            // store: old greenish tubes in two straight rows from the hatch to the doorway, one kind of fitting only
            // (우성, 2026-12-30: scattered fittings looked messy); the one at the back right stutters
            var tube = Mat("ShopTube", new Color(0.95f, 1f, 0.9f), unlit: true);
            var flicker = new List<Light>();
            var flickerTubes = new List<Renderer>();
            foreach (var (fx, fz) in new[] { (-3f, -5.6f), (3f, -5.6f), (-3f, -2.4f), (3f, -2.4f), (-3f, 0.8f), (3f, 0.8f) })
            {
                var fitting = Group(lights, "Fluorescent", new Vector3(fx, StoreHeight, fz), 90f);
                ShopModel(fitting, "ShopTubeLamp", Vector3.zero, 0f);
                var stutters = fx > 0f && fz > 0f;
                foreach (var dz in new[] { -0.07f, 0.07f })
                {
                    var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    c.name = "Tube";
                    c.transform.SetParent(fitting, false);
                    c.transform.localPosition = new Vector3(0f, -1.135f, dz);
                    c.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    c.transform.localScale = new Vector3(0.035f, 0.58f, 0.035f);
                    c.GetComponent<Renderer>().sharedMaterial = tube;
                    if (stutters) flickerTubes.Add(c.GetComponent<Renderer>());
                }
                var light = PointLight(fitting, "Light", new Vector3(0f, -1.42f, 0f), new Color(0.9f, 1f, 0.84f), fz > 0f ? 3.6f : 3f, 8.5f);   // the back pair also lights the racks
                if (stutters) flicker.Add(light);
            }
            // the gambling corner: warm pools under the work lamps, a dull red fill, cold light from the fridges
            for (var i = 0; i < 3; i++)
                PointLight(lights, "LampPool", new Vector3(-1.05f + i * 1.05f, ShopHeight - 0.85f, ShopHalfZ - 1.15f), new Color(1f, 0.72f, 0.42f), 1.3f, 4f);
            PointLight(lights, "DoorwayGlow", new Vector3(0f, 2.3f, CasinoZ - 0.6f), new Color(1f, 0.66f, 0.42f), 0.9f, 4f);
            foreach (var px in new[] { -3.6f, 3.6f })
                PointLight(lights, "CasinoFill", new Vector3(px, 2.3f, 5.4f), new Color(1f, 0.6f, 0.48f), 2f, 6f);
            PointLight(lights, "FridgeGlow", new Vector3(ShopHalfX - 0.9f, 1.4f, -4.0f), new Color(0.75f, 0.9f, 1f), 0.7f, 2.6f);
            // the sets' cold flicker, the neon over the doorway, night at the high windows, the ship's red lamp over its door
            var snow = PointLight(lights, "SnowGlow", new Vector3(-3.75f, 1.3f, CasinoZ - 1.35f), new Color(0.62f, 0.8f, 1f), 1.7f, 3.6f);
            var rack = lights.parent.Find("Store/ShopTvWall").GetComponentInChildren<Renderer>();
            var screens = rack.gameObject.AddComponent<ShopStatic>();
            screens.Screens = rack;
            screens.Slot = Array.FindIndex(rack.sharedMaterials, m => m.name == "ShopStatic");
            screens.Glow = snow;
            PointLight(lights, "NeonGlow", new Vector3(0f, 2.75f, CasinoZ - 1.5f), new Color(1f, 0.42f, 0.25f), 2f, 3.8f);
            foreach (var px in new[] { -5.3f, 5.3f }) PointLight(lights, "NightGlow", new Vector3(px, 3.2f, -2.5f), new Color(0.45f, 0.65f, 0.8f), 0.9f, 4.5f);
            ShopShipPiece(lights, "beacon", new Vector3(2.6f, StoreHeight, -7.3f), 0f);
            PointLight(lights, "DockAlarm", new Vector3(2.6f, 3.45f, -7.2f), new Color(1f, 0.16f, 0.08f), 1.6f, 3.6f);
            PointLight(lights, "DockLight", new Vector3(0f, 3.3f, -7f), new Color(0.86f, 0.95f, 1f), 1.8f, 5f);
            PointLight(lights, "BenchLamp", new Vector3(5.0f, 1.9f, 1.5f), new Color(1f, 0.82f, 0.56f), 1.9f, 3.2f);
            PointLight(lights, "BoothLamp", new Vector3(-4.75f, 2.2f, 7f), new Color(1f, 0.7f, 0.42f), 1f, 3f);
            PointLight(lights, "DepartGlow", new Vector3(4.6f, 2.2f, -6.5f), new Color(1f, 0.8f, 0.35f), 0.7f, 3f);
            // what clears the dark for the players' eyes, as the houses' own lamps do
            lights.GetComponentInParent<ShopArea>().Lamps = lights.GetComponentsInChildren<Light>()
                .Where(l => l.transform.parent.name == "Fluorescent" || l.name is "LampPool" or "CasinoFill" or "NeonGlow" or "SnowGlow" or "BenchLamp" or "DockLight").Select(l => l.transform).ToArray();
            lamps.Flicker = flicker.ToArray();
            lamps.FlickerTubes = flickerTubes.ToArray();
        }

        // ---------------- signs and posters ----------------

        private static void BuildShopSigns(Transform signs)
        {
            float x = ShopHalfX, z = ShopHalfZ;
            // no area labels (counter, boosters, gambling corner...): the props and lights say what each place is
            // the money screen over the depart console
            var money = Board(signs, null, new Vector3(5.45f - 0.07f, 2.2f, -6.5f), -90f, new Vector2(1.15f, 0.38f), 120, new Color(1f, 0.85f, 0.25f));
            money.ShowMoney = true;
            money.MoneyKey = "store.moneyScreen";
            // the gambling corner: an arch of chasing bulbs round the doorway
            ShopModel(signs, "ShopBulbFrame", new Vector3(0f, 0f, CasinoZ - 0.16f), 180f);
            ShopModel(signs, "ShopBolt", new Vector3(0f, 3.32f, CasinoZ - 0.12f), 180f);     // a neon bolt over it: the only sign, and no words
            // posters: paper sheets with hand-written specials
            Poster(signs, "store.poster1", new Vector3(2.12f, 1.8f, CasinoZ - 0.135f), 180f, new Vector2(0.5f, 0.68f), new Color(0.95f, 0.85f, 0.35f), new Color(0.6f, 0.08f, 0.05f), 7f);
            Poster(signs, "store.poster2", new Vector3(-3.6f, 1.85f, -z + 0.015f), 0f, new Vector2(0.9f, 0.45f), new Color(0.92f, 0.9f, 0.84f), new Color(0.75f, 0.06f, 0.05f), -4f);
            Poster(signs, "store.poster3", new Vector3(x - 0.015f, 2.28f, 1.5f), -90f, new Vector2(0.6f, 0.6f), new Color(0.6f, 0.85f, 0.95f), new Color(0.05f, 0.15f, 0.4f), 3f);
        }

        private static void Poster(Transform parent, string key, Vector3 pos, float yaw, Vector2 size, Color paper, Color ink, float tilt)
        {
            var g = Group(parent, "Poster", pos, yaw);
            g.localRotation *= Quaternion.Euler(0f, 0f, tilt);
            MBox(g, "Paper", Vector3.zero, new Vector3(size.x, size.y, 0.006f), Mat("ShopPoster_" + ColorUtility.ToHtmlStringRGB(paper), paper));
            Board(g, key, new Vector3(0f, 0f, 0.005f), 0f, size * 0.9f, Mathf.RoundToInt(Mathf.Min(size.x * 85f, size.y * 110f)), ink);
        }

        // yaw: the way the text faces (0 = +Z, into the shop from the south wall).
        private static ShopBoard Board(Transform parent, string key, Vector3 localPosition, float yaw, Vector2 size, int fontSize, Color color)
        {
            var go = new GameObject("Board_" + (key ?? "Text"));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var board = go.AddComponent<ShopBoard>();
            board.TextKey = key;
            board.Size = size;
            board.FontSize = fontSize;
            board.Color = color;
            return board;
        }

        // ---------------- wear ----------------

        private static void BuildShopGrime(Transform grime)
        {
            float x = ShopHalfX, z = ShopHalfZ, h = ShopHeight;
            void D(string mat, Vector3 p, Vector3 n, float size, float spin)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/Decals/{mat}.mat");
                if (material == null) { Debug.LogWarning("[ElecMole] missing decal " + mat); return; }
                var go = new GameObject("Decal", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(grime, false);
                go.transform.localPosition = p + n * (n.y > 0.9f ? TileTop + 0.004f : 0.006f);
                go.transform.localRotation = Quaternion.AngleAxis(spin, n) * Quaternion.LookRotation(-n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up);
                go.transform.localScale = new Vector3(size, size, 1f);
                go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
            }
            var w = Vector3.right; var e = Vector3.left; var s = Vector3.forward; var nn = Vector3.back;
            // water running down from the ceiling
            D("leak_01_WallTop", new Vector3(-x + 0.03f, h - 0.35f, -5.2f), w, 1.5f, 0f);
            D("leak_03_WallTop", new Vector3(x - 0.03f, h - 0.3f, 0.1f), e, 1.4f, 0f);
            D("leak_05_WallTop", new Vector3(-4.6f, h - 0.7f, -z + 0.03f), s, 1.4f, 0f);
            D("leak_02_WallTop", new Vector3(4.2f, h - 0.8f, CasinoZ - 0.13f), nn, 1.6f, 0f);
            D("leak_04_WallTop", new Vector3(-x + 0.03f, h - 0.7f, 7.2f), w, 1.4f, 0f);
            // cracks and scratches in the plaster
            D("crack_03_Wall", new Vector3(-x + 0.03f, 2.0f, 1.0f), w, 1.2f, 20f);
            D("crack_07_Wall", new Vector3(x - 0.03f, 2.3f, -5.4f), e, 1.0f, -35f);
            D("crack_09_Wall", new Vector3(2.4f, 2.4f, -z + 0.03f), s, 1.1f, 70f);
            D("scratch_02_Wall", new Vector3(-2.7f, 1.35f, CasinoZ - 0.13f), nn, 0.9f, 10f);
            // mould and scorches at the foot of the walls
            D("mould_02_WallFoot", new Vector3(-x + 0.08f, 0.5f, 2.4f), w, 1.2f, 0f);
            D("mould_04_WallFoot", new Vector3(x - 0.08f, 0.5f, 2.6f), e, 1.1f, 0f);
            D("scorch_02_WallFoot", new Vector3(4.6f, 0.5f, z - 0.08f), nn, 1.0f, 0f);
            // the floor: stains, footprints from the hatch, oil, paper litter
            D("stain_02_Floor", new Vector3(-1.2f, 0f, -5.2f), Vector3.up, 1.6f, 40f);
            D("stain_05_Floor", new Vector3(2.4f, 0f, -0.8f), Vector3.up, 1.8f, 110f);
            D("stain_07_Floor", new Vector3(-3.2f, 0f, 1.6f), Vector3.up, 1.4f, 200f);
            D("stain_03_Floor", new Vector3(1.0f, 0f, 5.2f), Vector3.up, 1.5f, 15f);
            D("footprints_01_Floor", new Vector3(0.3f, 0f, -4.6f), Vector3.up, 2.2f, 0f);
            D("footprints_02_Floor", new Vector3(-0.2f, 0f, 1.2f), Vector3.up, 2.0f, 10f);
            D("splatter_02_FloorWork", new Vector3(4.8f, 0f, 1.1f), Vector3.up, 1.0f, 60f);
            D("paper_01_FloorWork", new Vector3(-2.9f, 0f, -0.6f), Vector3.up, 0.9f, 30f);
            D("paper_02_FloorWork", new Vector3(3.3f, 0f, -4.9f), Vector3.up, 0.8f, 160f);
            D("paper_03_FloorWork", new Vector3(-0.8f, 0f, 4.4f), Vector3.up, 0.9f, 250f);
            D("paper_01_FloorWork", new Vector3(2.0f, 0f, 6.3f), Vector3.up, 0.8f, 95f);
            // the low ceiling: mould
            D("mould_03_Ceiling", new Vector3(3.6f, h - 0.001f, 5.8f), Vector3.down, 1.4f, 120f);
        }

        // ---------------- networked pieces (scene roots) ----------------

        private static GameObject ShopNetRoot(string name, Vector3 local, float yaw)
        {
            var go = new GameObject(ShopPrefix + "_" + name);
            go.transform.SetPositionAndRotation(ShopPoint(local), Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<NetworkObject>();
            return go;
        }

        private static GameObject BuildDepartButton(Vector3 local, float yaw)
        {
            var root = ShopNetRoot("DepartButton", local, yaw);
            ShopModel(root.transform, "ShopDepartPodium", Vector3.zero, 0f);
            var dome = ShopModel(root.transform, "ShopDepartDome", new Vector3(0f, 0.95f, 0f), 0f);
            var lamp = dome.GetComponentInChildren<Renderer>();
            lamp.sharedMaterial = Mat("ShopDepartLamp", new Color(1f, 0.25f, 0.15f), unlit: true);
            var button = root.AddComponent<ShopDepartButton>();
            button.Lamp = lamp;
            return root;
        }

        private static GameObject BuildShelfItem(ShopGood good, Vector3 local, float yaw, string name)
        {
            var root = ShopNetRoot("Item" + name, local, yaw);
            GameObject model;
            if (good == ShopGood.HealthBooster)
            {
                // the health booster is a first-aid kit (itch.io CC0, animimostudios), like R.E.P.O.'s health packs
                // (a flat case: fitted by its width, not its height)
                var kit = Group(root.transform, "Prop_psx_firstaid", Vector3.zero, 0f);
                Dress(kit, IT("psx_firstaid"), Vector3.zero, new Vector3(0.42f, 0.3f, 0.3f), 0f, true);
                model = kit.gameObject;
            }
            else model = ShopModel(root.transform, ItemModel(good), Vector3.zero, 0f);
            var item = root.AddComponent<ShopShelfItem>();
            item.Good = good;
            item.Model = model;
            // its little stand and the price in front of it: they move along the counter with the good, and hide with it
            var holder = Group(root.transform, "Tag", Vector3.zero, 0f);
            item.Tag = holder.gameObject;
            ShopModel(holder, "ShopPad", Vector3.zero, 0f);
            ShopModel(holder, "ShopPriceTag", new Vector3(0f, -PadHeight, 0.23f), 0f);
            var tag = new GameObject("PriceTag");
            tag.transform.SetParent(holder, false);
            tag.transform.localPosition = new Vector3(0f, 0.036f - PadHeight, 0.2555f);
            var board = tag.AddComponent<ShopBoard>();
            board.PriceTag = true;
            board.TagGood = good;
            board.Size = new Vector2(0.12f, 0.045f);
            board.FontSize = 15;
            board.Color = new Color(0.45f, 1f, 0.5f);
            return root;
        }
    }
}
