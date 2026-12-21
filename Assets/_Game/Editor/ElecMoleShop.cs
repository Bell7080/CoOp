using System;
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
    // The shop between stages (2026-12-11 우성). Second pass the same night ("너무 짜치게 만들었다 ... R.E.P.O. 상점
    // 참고해서 비슷한 느낌으로"): R.E.P.O.'s service station is a run-down roadside store, so this is one too.
    // A 12 x 16 m room under a 3 m suspended ceiling, every surface a worn photo texture (tiles, wallpaper over
    // wood wainscot, ceiling tiles with one missing), water stains, cracks and litter, shelves crammed with real
    // CC0 / CC BY props (Poly Haven, patch.gg, itch.io packs), drink fridges, a vending machine and an ATM, a
    // checkout counter with an old till and a camera watching it, and in the middle two R.E.P.O.-style glass
    // display counters with the boosters on LCD price tags. The ship docks at the south hatch; beside it the
    // depart console stands under the team-money screen. Through a doorway framed with chasing bulbs and the
    // neon sign is the gambling corner: dark wine wallpaper and carpet, pachinko machines on bar stools under
    // hanging lamps, capsule-toy machines, arcade cabinets and a jukebox.
    // It stands in the prototype scene far south of the stage map. Machines: tools/blender/make_shop.py.
    // HIGHEST RULE (AGENTS.md): every visible piece gets its own mesh as its collider (ElecMoleHitboxes.Fit).
    public static partial class ElecMolePrototypeSetup
    {
        public static readonly Vector3 ShopOrigin = new(0f, 0f, -400f);
        private const string ShopPrefix = Prefix + "Shop";
        private const string ShopModelDir = "Assets/_Game/Art/Props/Shop";
        private const string ShopSurfaceDir = MaterialDir + "/ShopSurfaces";
        private const float ShopHalfX = 6f, ShopHalfZ = 8f, ShopHeight = 3.0f, ShopWall = 0.2f;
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
                // the display counters: health boosters on the west one, stamina on the east one
                BuildShelfItem(ShopGood.HealthBooster, new Vector3(-2.05f, 0.92f, -2.9f), 180f, "Health1"),
                BuildShelfItem(ShopGood.HealthBooster, new Vector3(-1.15f, 0.92f, -2.9f), 180f, "Health2"),
                BuildShelfItem(ShopGood.StaminaBooster, new Vector3(1.15f, 0.92f, -2.9f), 180f, "Stamina1"),
                BuildShelfItem(ShopGood.StaminaBooster, new Vector3(2.05f, 0.92f, -2.9f), 180f, "Stamina2"),
                BuildGacha(new Vector3(-5.72f, 0f, 4.4f), 90f, "Gacha1"),
                BuildGacha(new Vector3(-5.72f, 0f, 5.4f), 90f, "Gacha2"),
                BuildGacha(new Vector3(5.72f, 0f, 4.9f), -90f, "Gacha3"),
            };
            for (var i = 0; i < 3; i++) machines.Add(BuildPachinko(new Vector3(-1.05f + i * 1.05f, 0f, ShopHalfZ - 0.27f), 180f, "Pachinko" + (i + 1)));
            foreach (var m in machines)
            {
                foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                ElecMoleHitboxes.Fit(m, false);
            }
            BuildShopItems(); // the counters behind these two (ElecMoleShopItems.cs)
            BuildShopV25();   // the v0.25 counters and gambling machines (ElecMoleCasino.cs)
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
        private static Material ShopPaperMat() => ShopSurface("Wallpaper", "Surface_WallWallpaper", new Color(0.82f, 0.92f, 0.8f));
        private static Material ShopCasinoPaperMat() => ShopSurface("CasinoWallpaper", "Surface_WallWallpaper", new Color(0.62f, 0.28f, 0.34f));
        private static Material ShopWainscotMat() => ShopSurface("Wainscot", "Surface_FurnitureCabinet", new Color(0.85f, 0.78f, 0.7f));
        private static Material ShopCasinoWainscotMat() => ShopSurface("CasinoWainscot", "Surface_FurnitureCabinet", new Color(0.45f, 0.3f, 0.3f));
        private static Material ShopTrimMat() => ShopSurface("Trim", "Surface_FurnitureWood", new Color(0.55f, 0.45f, 0.38f));
        private static Material ShopCeilingMat() => ShopSurface("Ceiling", "Surface_CeilingTiles", new Color(0.82f, 0.84f, 0.76f));
        private static Material ShopCounterMat() => ShopSurface("Counter", "Surface_FurnitureCabinet", new Color(0.9f, 0.8f, 0.72f));
        private static Material ShopCounterTopMat() => ShopSurface("CounterTop", "Surface_FurnitureWood", new Color(0.7f, 0.6f, 0.52f), 0.25f);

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
            float x = ShopHalfX, z = ShopHalfZ, h = ShopHeight, t = ShopWall;
            var storeLen = CasinoZ + z;
            var casinoLen = z - CasinoZ;
            var storeMid = -z + storeLen / 2f;
            var casinoMid = CasinoZ + casinoLen / 2f;
            // floors: worn tiles in the store, a stained wine carpet in the gambling corner
            MBox(shell, "FloorStore", new Vector3(0f, -0.1f, storeMid), new Vector3(2 * x, 0.2f, storeLen), ShopFloorMat());
            MBox(shell, "FloorCasino", new Vector3(0f, -0.1f, casinoMid), new Vector3(2 * x, 0.2f, casinoLen), ShopCarpetMat());
            BuildCeiling(shell);
            // outer walls: wallpaper over a wood wainscot with a dado rail and skirting
            void Wall(string name, Vector3 c, Vector3 s, Vector3 inward, bool casino)
            {
                MBox(shell, name, c, s, casino ? ShopCasinoPaperMat() : ShopPaperMat());
                var along = s.x > s.z ? new Vector3(s.x, 0f, 0f) : new Vector3(0f, 0f, s.z);
                var face = c + inward * (Mathf.Min(s.x, s.z) / 2f);
                MBox(shell, name + "_Wainscot", new Vector3(face.x, Wainscot / 2f, face.z) + inward * 0.015f, along + new Vector3(0f, Wainscot, 0f) + Abs(inward) * 0.03f, casino ? ShopCasinoWainscotMat() : ShopWainscotMat());
                MBox(shell, name + "_Rail", new Vector3(face.x, Wainscot + 0.03f, face.z) + inward * 0.03f, along + new Vector3(0f, 0.06f, 0f) + Abs(inward) * 0.06f, ShopTrimMat());
                MBox(shell, name + "_Skirt", new Vector3(face.x, 0.06f, face.z) + inward * 0.035f, along + new Vector3(0f, 0.12f, 0f) + Abs(inward) * 0.04f, ShopTrimMat());
            }
            Wall("WallWestStore", new Vector3(-x - t / 2f, h / 2f, storeMid), new Vector3(t, h, storeLen), Vector3.right, false);
            Wall("WallEastStore", new Vector3(x + t / 2f, h / 2f, storeMid), new Vector3(t, h, storeLen), Vector3.left, false);
            Wall("WallWestCasino", new Vector3(-x - t / 2f, h / 2f, casinoMid), new Vector3(t, h, casinoLen), Vector3.right, true);
            Wall("WallEastCasino", new Vector3(x + t / 2f, h / 2f, casinoMid), new Vector3(t, h, casinoLen), Vector3.left, true);
            Wall("WallNorth", new Vector3(0f, h / 2f, z + t / 2f), new Vector3(2 * x, h, t), Vector3.back, true);
            // the south wall carries the docking hatch: wall pieces round a 3.2 x 2.6 opening, the hatch inside
            MBox(shell, "WallSouthWest", new Vector3(-(x + 1.6f) / 2f, h / 2f, -z - t / 2f), new Vector3(x - 1.6f, h, t), ShopPaperMat());
            MBox(shell, "WallSouthEast", new Vector3((x + 1.6f) / 2f, h / 2f, -z - t / 2f), new Vector3(x - 1.6f, h, t), ShopPaperMat());
            MBox(shell, "WallSouthTop", new Vector3(0f, (2.6f + h) / 2f, -z - t / 2f), new Vector3(3.2f, h - 2.6f, t), ShopPaperMat());
            foreach (var sx in new[] { -1f, 1f })
            {
                var cx = sx * (x + 1.6f) / 2f;
                MBox(shell, "SouthWainscot", new Vector3(cx, Wainscot / 2f, -z + 0.015f), new Vector3(x - 1.6f, Wainscot, 0.03f), ShopWainscotMat());
                MBox(shell, "SouthRail", new Vector3(cx, Wainscot + 0.03f, -z + 0.03f), new Vector3(x - 1.6f, 0.06f, 0.06f), ShopTrimMat());
                MBox(shell, "SouthSkirt", new Vector3(cx, 0.06f, -z + 0.035f), new Vector3(x - 1.6f, 0.12f, 0.04f), ShopTrimMat());
            }
            var hatch = ShopSurface("Hatch", "Surface_MetalShutter", new Color(0.42f, 0.44f, 0.46f), absolute: true);
            MBox(shell, "DockHatch", new Vector3(0f, 1.3f, -z - 0.15f), new Vector3(3.2f, 2.6f, 0.1f), hatch);
            var frame = ShopSurface("HatchFrame", "Surface_MetalDark", new Color(0.7f, 0.7f, 0.7f));
            MBox(shell, "HatchFrameTop", new Vector3(0f, 2.66f, -z + 0.03f), new Vector3(3.5f, 0.12f, 0.08f), frame);
            foreach (var sx in new[] { -1f, 1f }) MBox(shell, "HatchFrameSide", new Vector3(sx * 1.69f, 1.3f, -z + 0.03f), new Vector3(0.12f, 2.6f, 0.08f), frame);
            MBox(shell, "HatchStripe", new Vector3(0f, 2.8f, -z + 0.02f), new Vector3(3.5f, 0.14f, 0.04f), ShopHazardMat());
            MBox(shell, "DockMat", new Vector3(0f, 0.006f, -z + 1.2f), new Vector3(3.4f, 0.012f, 2.0f), ShopSurface("DockMat", "Surface_FloorMetal", new Color(0.6f, 0.6f, 0.6f)));
            // the partition with its doorway (the bulb frame and neon sign go over it)
            var side = x - DoorHalf;
            foreach (var sx in new[] { -1f, 1f })
            {
                var cx = sx * (DoorHalf + side / 2f);
                MBox(shell, "PartitionStore", new Vector3(cx, h / 2f, CasinoZ - 0.06f), new Vector3(side, h, 0.12f), ShopPaperMat());
                MBox(shell, "PartitionCasino", new Vector3(cx, h / 2f, CasinoZ + 0.06f), new Vector3(side, h, 0.12f), ShopCasinoPaperMat());
                MBox(shell, "PartitionWainscotS", new Vector3(cx, Wainscot / 2f, CasinoZ - 0.135f), new Vector3(side, Wainscot, 0.03f), ShopWainscotMat());
                MBox(shell, "PartitionWainscotC", new Vector3(cx, Wainscot / 2f, CasinoZ + 0.135f), new Vector3(side, Wainscot, 0.03f), ShopCasinoWainscotMat());
                MBox(shell, "PartitionRailS", new Vector3(cx, Wainscot + 0.03f, CasinoZ - 0.15f), new Vector3(side, 0.06f, 0.06f), ShopTrimMat());
                MBox(shell, "PartitionRailC", new Vector3(cx, Wainscot + 0.03f, CasinoZ + 0.15f), new Vector3(side, 0.06f, 0.06f), ShopTrimMat());
                MBox(shell, "DoorJamb", new Vector3(sx * (DoorHalf - 0.04f), DoorTop / 2f, CasinoZ), new Vector3(0.08f, DoorTop, 0.34f), ShopTrimMat());
            }
            MBox(shell, "LintelStore", new Vector3(0f, (DoorTop + h) / 2f, CasinoZ - 0.06f), new Vector3(2 * DoorHalf, h - DoorTop, 0.12f), ShopPaperMat());
            MBox(shell, "LintelCasino", new Vector3(0f, (DoorTop + h) / 2f, CasinoZ + 0.06f), new Vector3(2 * DoorHalf, h - DoorTop, 0.12f), ShopCasinoPaperMat());
            MBox(shell, "DoorHead", new Vector3(0f, DoorTop - 0.04f, CasinoZ), new Vector3(2 * DoorHalf, 0.08f, 0.34f), ShopTrimMat());
        }

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // The suspended ceiling: tiles everywhere except one missing 0.6 m tile over the store (the void above it
        // dark, a ruined tile hanging from its corner and a couple of cables dangling out of it).
        private static readonly Vector2 HoleMin = new(-2.4f, -0.6f), HoleMax = new(-1.8f, 0f);

        private static void BuildCeiling(Transform shell)
        {
            float x = ShopHalfX + ShopWall, z = ShopHalfZ + ShopWall, y = ShopHeight + 0.05f;
            var m = ShopCeilingMat();
            MBox(shell, "CeilingSouth", new Vector3(0f, y, (-z + HoleMin.y) / 2f), new Vector3(2 * x, 0.1f, HoleMin.y + z), m);
            MBox(shell, "CeilingNorth", new Vector3(0f, y, (z + HoleMax.y) / 2f), new Vector3(2 * x, 0.1f, z - HoleMax.y), m);
            MBox(shell, "CeilingWest", new Vector3((-x + HoleMin.x) / 2f, y, (HoleMin.y + HoleMax.y) / 2f), new Vector3(HoleMin.x + x, 0.1f, HoleMax.y - HoleMin.y), m);
            MBox(shell, "CeilingEast", new Vector3((x + HoleMax.x) / 2f, y, (HoleMin.y + HoleMax.y) / 2f), new Vector3(x - HoleMax.x, 0.1f, HoleMax.y - HoleMin.y), m);
            var hole = (HoleMin + HoleMax) / 2f;
            MBox(shell, "CeilingVoid", new Vector3(hole.x, ShopHeight + 0.5f, hole.y), new Vector3(1.4f, 0.1f, 1.4f), Mat("ShopVoid", new Color(0.03f, 0.03f, 0.03f)));
            var tile = MBox(shell, "HangingTile", Vector3.zero, new Vector3(0.58f, 0.02f, 0.58f), m);
            tile.transform.localPosition = new Vector3(HoleMin.x + 0.06f, ShopHeight - 0.26f, hole.y - 0.05f);
            tile.transform.localRotation = Quaternion.Euler(8f, 20f, 62f);
            var cable = Mat("ShopCable", new Color(0.05f, 0.05f, 0.05f));
            foreach (var (cx, cz, len, lean) in new[] { (-1.95f, -0.2f, 0.75f, 9f), (-2.1f, -0.45f, 0.5f, -6f) })
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c.name = "Cable";
                c.transform.SetParent(shell, false);
                c.transform.localPosition = new Vector3(cx, ShopHeight + 0.1f - len / 2f, cz);
                c.transform.localRotation = Quaternion.Euler(lean, 0f, lean * 0.5f);
                c.transform.localScale = new Vector3(0.012f, len / 2f, 0.012f);
                c.GetComponent<Renderer>().sharedMaterial = cable;
            }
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

        private static void BuildShopStore(Transform store)
        {
            float x = ShopHalfX, z = ShopHalfZ;
            // --- the checkout counter on the west wall, the till on it, stock shelves behind it ---
            var counter = Group(store, "Counter", new Vector3(-4.55f, 0f, -4.3f), 90f); // its front faces +X (the room)
            MBox(counter, "Kick", new Vector3(0f, 0.05f, 0.03f), new Vector3(2.6f, 0.1f, 0.56f), Mat("ShopKick", new Color(0.07f, 0.06f, 0.06f)));
            MBox(counter, "Body", new Vector3(0f, 0.52f, 0f), new Vector3(2.6f, 0.84f, 0.62f), ShopCounterMat());
            MBox(counter, "Top", new Vector3(0f, 0.965f, -0.02f), new Vector3(2.72f, 0.05f, 0.74f), ShopCounterTopMat());
            MBox(counter, "Stripe", new Vector3(0f, 0.7f, 0.315f), new Vector3(2.5f, 0.06f, 0.012f), Mat("ShopCounterStripe", new Color(0.55f, 0.12f, 0.1f)));
            ShopProp(counter, PH("CashRegister_01"), new Vector3(0.55f, 0.99f, -0.02f), 0f, 0.32f);
            ShopProp(counter, PH("papers"), new Vector3(-0.4f, 0.99f, 0.05f), 17f, 0.02f);
            ShopProp(counter, PH("clipboard"), new Vector3(-0.85f, 0.99f, -0.12f), -8f, 0.03f);
            ShopProp(counter, PH("stationery_supplies"), new Vector3(-0.05f, 0.99f, -0.2f), 30f, 0.12f);
            ShopProp(counter, PH("boombox"), new Vector3(-1.05f, 0.99f, -0.16f), 12f, 0.2f);
            ShopProp(store, PH("metal_stool_01"), new Vector3(-5.2f, 0f, -4.55f), 20f, 0.68f);
            foreach (var (sz, seed) in new[] { (-5.3f, 3), (-4.0f, 4) })
                StockedShelf(store, PH("steel_frame_shelves_01"), new Vector3(-x + 0.26f, 0f, sz), 90f, new Vector3(1.2f, 1.9f, 0.46f), BackroomStock, seed);
            ShopWallProp(store, PH("fire_alarm"), new Vector3(-x, 1.45f, -6.7f), 90f, 0.22f, 0, -x, 1f);
            ShopWallProp(store, PH("korean_fire_extinguisher_01"), new Vector3(-x, 0f, -6.95f), 90f, 0.55f, 0, -x, 1f, 0.06f);
            ShopWallProp(store, PH("wall_clock"), new Vector3(-x, 2.35f, -2.6f), 90f, 0.36f, 0, -x, 1f);
            ShopWallProp(store, ShipProp("CctvCam"), new Vector3(-x, 2.55f, -6.0f), 90f + 35f, 0.22f, 0, -x, 1f, 0.01f);
            // pallet of goods by the hatch, a stack of boxes by the counter
            ShopProp(store, PG("pallet_boxes"), new Vector3(-3.4f, 0f, -7.15f), 8f, 1.05f);
            ShopProp(store, PH("cardboard_box_01"), new Vector3(-5.55f, 0f, -2.35f), 12f, 0.42f);
            ShopProp(store, PH("cardboard_box_01"), new Vector3(-5.5f, 0.42f, -2.38f), -20f, 0.36f);
            ShopProp(store, PH("plastic_crate_01"), new Vector3(-5.0f, 0f, -2.0f), 35f, 0.3f);

            // --- the west wall north of the counter: grocery shelves ---
            foreach (var (sz, seed) in new[] { (-1.35f, 5), (0.05f, 6), (1.45f, 7) })
                StockedShelf(store, PH("steel_frame_shelves_02"), new Vector3(-x + 0.26f, 0f, sz), 90f, new Vector3(1.3f, 1.85f, 0.46f), FoodStock, seed);

            // --- the east wall: drinks fridges, a vending machine, the electric ATM, a water cooler ---
            var end = WallRow(store, x, -5.4f, (PG("drinks_fridge"), 2.0f, 0.02f), (PG("drinks_fridge"), 2.0f, 0.02f), (IT("vend_jp"), 1.85f, 0.05f),
                (IT("cc_atm"), 1.6f, 0.03f), (PG("water_cooler"), 1.2f, 0.05f), (PH("metal_trash_can"), 0.72f, 0.06f));
            Debug.Log($"[ElecMole] shop east wall row ends at z {end:0.00}");
            StockedShelf(store, PH("worn_metal_rack"), new Vector3(x - 0.26f, 0f, 1.75f), -90f, new Vector3(1.5f, 1.8f, 0.46f), GarageStock, 8);
            ShopProp(store, PH("WetFloorSign_01"), new Vector3(4.6f, 0f, -2.9f), -70f, 0.62f);

            // --- the partition, store side: low shelves either side of the doorway ---
            StockedShelf(store, PH("steel_frame_shelves_03"), new Vector3(-3.4f, 0f, CasinoZ - 0.4f), 180f, new Vector3(1.6f, 1.6f, 0.46f), GarageStock, 9);
            StockedShelf(store, PH("steel_frame_shelves_03"), new Vector3(3.4f, 0f, CasinoZ - 0.4f), 180f, new Vector3(1.6f, 1.6f, 0.46f), FoodStock, 10);

            // --- the two display counters in the middle (the boosters stand on them) ---
            ShopModel(store, "ShopCase", new Vector3(-1.6f, 0f, -2.8f), 180f);
            ShopModel(store, "ShopCase", new Vector3(1.6f, 0f, -2.8f), 180f);
            foreach (var px in new[] { -2.05f, -1.15f, 1.15f, 2.05f })
                ShopModel(store, "ShopPriceTag", new Vector3(px, 0.92f, -3.13f), 180f);

            // --- the depart corner: the money screen behind the console, hazard paint on the floor ---
            ShopModel(store, "ShopMoneyScreen", new Vector3(5.45f, 0f, -6.5f), -90f);
            var hazard = ShopHazardMat();
            MBox(store, "HazardN", new Vector3(4.75f, 0.004f, -5.62f), new Vector3(2.3f, 0.008f, 0.12f), hazard);
            MBox(store, "HazardS", new Vector3(4.75f, 0.004f, -7.38f), new Vector3(2.3f, 0.008f, 0.12f), hazard);
            MBox(store, "HazardW", new Vector3(3.66f, 0.004f, -6.5f), new Vector3(0.12f, 0.008f, 1.64f), hazard);
        }

        // ---------------- the gambling corner ----------------

        private static void BuildShopCasino(Transform casino)
        {
            float x = ShopHalfX, z = ShopHalfZ;
            for (var i = 0; i < 3; i++) ShopProp(casino, PH("bar_chair_round_01"), new Vector3(-1.05f + i * 1.05f, 0f, z - 1.05f), 0f, 0.74f);
            ShopWallProp(casino, PG("arcade"), new Vector3(2.75f, 0f, z), 180f, 1.75f, 2, z, -1f, 0.05f);
            ShopWallProp(casino, PG("arcade"), new Vector3(3.85f, 0f, z), 180f, 1.75f, 2, z, -1f, 0.05f);
            ShopWallProp(casino, PG("jukebox"), new Vector3(-2.95f, 0f, z), 180f, 1.5f, 2, z, -1f, 0.05f);
            ShopProp(casino, PH("potted_plant_02"), new Vector3(-5.45f, 0f, z - 0.4f), 0f, 1.3f);
            ShopProp(casino, PH("potted_plant_02"), new Vector3(5.4f, 0f, CasinoZ + 0.5f), 90f, 1.1f);
            // (v0.25: the lounge corner moved off the east wall for the slot machines)
            ShopProp(casino, PH("mid_century_lounge_chair"), new Vector3(3.3f, 0f, 4.4f), 150f, 0.95f);
            ShopProp(casino, PH("side_table_01"), new Vector3(4.15f, 0f, 3.75f), 0f, 0.5f);
            ShopProp(casino, PH("metal_trash_can"), new Vector3(-4.6f, 0f, z - 0.4f), 0f, 0.62f);
            // (v0.25: the dartboard and the picture made room for the wheel and the slots)
            ShopWallProp(casino, PH("dartboard"), new Vector3(-4.75f, 1.75f, CasinoZ + 0.12f), 0f, 0.45f, 2, CasinoZ + 0.12f, 1f);
            ShopWallProp(casino, PH("hanging_picture_frame_02"), new Vector3(x, 1.7f, 3.75f), -90f, 0.7f, 0, x, -1f);
            // hanging lamps over the pachinko row and a fan in the middle of the room
            for (var i = 0; i < 3; i++) ShopProp(casino, PH("hanging_industrial_lamp"), new Vector3(-1.05f + i * 1.05f, ShopHeight - 0.7f, z - 1.15f), 0f, 0.7f);
            ShopProp(casino, PH("ceiling_fan"), new Vector3(0f, ShopHeight - 0.55f, 5.0f), 0f, 0.55f);
        }

        // A shop model (tools/blender/make_shop.py) with its front (+Z) facing `yaw`, under `parent` in its local space.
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
            return go;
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
                case "LampA":
                case "LampB": m = Mat(name, new Color(1f, 0.82f, 0.38f), unlit: true); break;
                case "Screen": m = Mat(name, new Color(0.02f, 0.05f, 0.1f), unlit: true); break;
                case "Hazard": m = ShopHazardMat(); break;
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
                        _ => new Color(0.08f, 0.08f, 0.09f),
                    };
                    m = Mat(name, color);
                    if (slot == "Pink")
                    {
                        m.SetFloat("_Smoothness", 0.45f);
                        EditorUtility.SetDirty(m);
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
        private static Material ShopGlass()
        {
            var path = $"{MaterialDir}/ShopGlass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.75f, 0.9f, 1f, 0.16f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0.92f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------- lights ----------------

        private static void BuildShopLights(Transform lights, ShopLamps lamps)
        {
            // store: fluorescent fittings in the ceiling grid, slightly green like old tubes; one stutters
            var housing = ShopSurface("LampHousing", "Surface_MetalShutter", new Color(0.7f, 0.72f, 0.72f), absolute: true);
            var tube = Mat("ShopTube", new Color(0.95f, 1f, 0.9f), unlit: true);
            var flicker = new List<Light>();
            var flickerTubes = new List<Renderer>();
            foreach (var (fx, fz) in new[] { (-2.7f, -5.7f), (2.7f, -5.7f), (-2.7f, -2.0f), (2.7f, -2.0f), (0f, 1.2f) })
            {
                var fitting = Group(lights, "Fluorescent", new Vector3(fx, ShopHeight, fz), 0f);
                MBox(fitting, "Housing", new Vector3(0f, -0.035f, 0f), new Vector3(1.25f, 0.07f, 0.34f), housing);
                var stutters = Mathf.Approximately(fx, 2.7f) && Mathf.Approximately(fz, -2.0f);
                foreach (var dz in new[] { -0.08f, 0.08f })
                {
                    var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    c.name = "Tube";
                    c.transform.SetParent(fitting, false);
                    c.transform.localPosition = new Vector3(0f, -0.085f, dz);
                    c.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    c.transform.localScale = new Vector3(0.035f, 0.58f, 0.035f);
                    c.GetComponent<Renderer>().sharedMaterial = tube;
                    if (stutters) flickerTubes.Add(c.GetComponent<Renderer>());
                }
                var light = PointLight(fitting, "Light", new Vector3(0f, -0.35f, 0f), new Color(0.9f, 1f, 0.84f), 1.7f, 7.5f);
                if (stutters) flicker.Add(light);
            }
            // casino: warm pools under the hanging lamps, pink spill from the neon, cold light from the fridges
            for (var i = 0; i < 3; i++)
                PointLight(lights, "LampPool", new Vector3(-1.05f + i * 1.05f, ShopHeight - 0.85f, ShopHalfZ - 1.15f), new Color(1f, 0.72f, 0.42f), 1.3f, 4f);
            PointLight(lights, "NeonSpill", new Vector3(0f, 2.3f, CasinoZ - 0.6f), new Color(1f, 0.45f, 0.75f), 1.1f, 4.5f);
            PointLight(lights, "CasinoFill", new Vector3(-3.8f, 2.4f, 5.2f), new Color(0.85f, 0.45f, 0.7f), 1.2f, 5.5f);
            PointLight(lights, "CasinoFill", new Vector3(3.8f, 2.4f, 5.2f), new Color(0.85f, 0.45f, 0.7f), 1.2f, 5.5f);
            PointLight(lights, "GachaLight", new Vector3(-4.9f, 2.3f, 4.9f), new Color(1f, 0.8f, 0.6f), 0.9f, 3.2f);
            PointLight(lights, "GachaLight", new Vector3(4.9f, 2.3f, 4.9f), new Color(1f, 0.8f, 0.6f), 0.7f, 3f);
            PointLight(lights, "FridgeGlow", new Vector3(ShopHalfX - 0.9f, 1.4f, -4.0f), new Color(0.75f, 0.9f, 1f), 0.7f, 2.6f);
            PointLight(lights, "DepartGlow", new Vector3(4.6f, 2.2f, -6.5f), new Color(1f, 0.8f, 0.35f), 0.7f, 3f);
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
            // posters: paper sheets with hand-written specials
            Poster(signs, "store.poster1", new Vector3(-x + 0.015f, 2.2f, -0.6f), 90f, new Vector2(0.55f, 0.75f), new Color(0.95f, 0.85f, 0.35f), new Color(0.6f, 0.08f, 0.05f), 7f);
            Poster(signs, "store.poster2", new Vector3(-3.9f, 1.95f, -z + 0.015f), 0f, new Vector2(0.6f, 0.3f), new Color(0.92f, 0.9f, 0.84f), new Color(0.75f, 0.06f, 0.05f), -4f);
            Poster(signs, "store.poster3", new Vector3(x - 0.015f, 2.3f, 1.75f), -90f, new Vector2(0.6f, 0.6f), new Color(0.6f, 0.85f, 0.95f), new Color(0.05f, 0.15f, 0.4f), 3f);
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

        // ---------------- wear: water stains, cracks, mould, litter ----------------

        private static void BuildShopGrime(Transform grime)
        {
            float x = ShopHalfX, z = ShopHalfZ, h = ShopHeight;
            void D(string mat, Vector3 p, Vector3 n, float size, float spin)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/Decals/{mat}.mat");
                if (material == null) { Debug.LogWarning("[ElecMole] missing decal " + mat); return; }
                var go = new GameObject("Decal", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(grime, false);
                go.transform.localPosition = p + n * 0.006f;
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
            D("leak_01_WallTop", new Vector3(-x + 0.03f, h - 0.75f, -6.3f), w, 1.5f, 0f);
            D("leak_03_WallTop", new Vector3(x - 0.03f, h - 0.7f, 0.9f), e, 1.4f, 0f);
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
            // the ceiling: brown tide marks round the missing tile
            D("stain_01_Ceiling", new Vector3(-1.4f, h - 0.001f, -0.8f), Vector3.down, 1.6f, 30f);
            D("mould_03_Ceiling", new Vector3(3.6f, h - 0.001f, 5.8f), Vector3.down, 1.4f, 120f);
            D("stain_02_Ceiling", new Vector3(3.4f, h - 0.001f, -4.0f), Vector3.down, 1.4f, 220f);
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
            // the LCD price tag in front of it (the tag model is part of the display counter's static dressing)
            var tag = new GameObject("PriceTag");
            tag.transform.SetParent(root.transform, false);
            tag.transform.localPosition = new Vector3(0f, 0.035f, 0.266f);
            var board = tag.AddComponent<ShopBoard>();
            board.PriceTag = true;
            board.TagGood = good;
            board.Size = new Vector2(0.12f, 0.045f);
            board.FontSize = 15;
            board.Color = new Color(0.45f, 1f, 0.5f);
            return root;
        }

        private static GameObject BuildGacha(Vector3 local, float yaw, string name)
        {
            var root = ShopNetRoot(name, local, yaw);
            ShopModel(root.transform, "ShopGacha", Vector3.zero, 0f);
            // the crank on the front boss (the pivot turns; the model keeps its import rotation under it)
            var crank = new GameObject("CrankPivot").transform;
            crank.SetParent(root.transform, false);
            crank.localPosition = new Vector3(0f, 0.56f, 0.285f);
            ShopModel(crank, "ShopGachaCrank", Vector3.zero, 0f);
            var capsule = new GameObject("CapsulePivot").transform;
            capsule.SetParent(root.transform, false);
            capsule.localPosition = new Vector3(0f, 0.26f, 0.3f);
            var capsuleModel = ShopModel(capsule, "ShopGachaCapsule", Vector3.zero, 0f);
            var machine = root.AddComponent<GachaMachine>();
            machine.Crank = crank;
            machine.Capsule = capsule;
            machine.CapsuleRenderer = capsuleModel.GetComponentInChildren<Renderer>();
            machine.CapsuleFrom = new Vector3(0f, 0.3f, 0.24f);
            machine.CapsuleTo = new Vector3(0f, 0.262f, 0.3f);
            // the price sticker
            var sticker = new GameObject("Sticker");
            sticker.transform.SetParent(root.transform, false);
            sticker.transform.localPosition = new Vector3(0f, 0.76f, 0.247f);
            var board = sticker.AddComponent<ShopBoard>();
            board.TextKey = "gacha.sticker";
            board.Arg = GachaMachine.Price;
            board.Size = new Vector2(0.32f, 0.075f);
            board.FontSize = 28;
            board.Color = new Color(0.55f, 0.05f, 0.03f);
            return root;
        }

        private static GameObject BuildPachinko(Vector3 local, float yaw, string name)
        {
            var root = ShopNetRoot(name, local, yaw);
            var model = ShopModel(root.transform, "ShopPachinko", Vector3.zero, 0f);
            var machine = root.AddComponent<PachinkoMachine>();
            machine.Mirror = RailSide(root.transform, model);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Ball";
            ball.transform.SetParent(root.transform, false);
            ball.transform.localPosition = new Vector3(0.245f * machine.Mirror, 0.95f, PachinkoMachine.BallZ);
            ball.transform.localScale = Vector3.one * 0.024f;
            ball.GetComponent<Renderer>().sharedMaterial = ShopMat("Chrome");
            machine.Ball = ball.transform;
            // the slot values on the coloured plates under the slots
            for (var k = 0; k < PachinkoMachine.Payout.Length; k++)
            {
                var label = new GameObject("SlotValue" + k);
                label.transform.SetParent(root.transform, false);
                label.transform.localPosition = new Vector3((k - 4) * PachinkoMachine.PinStep * machine.Mirror, 1.09f, 0.194f);
                var board = label.AddComponent<ShopBoard>();
                board.FixedText = PachinkoMachine.Payout[k].ToString();
                board.Size = new Vector2(0.056f, 0.05f);
                board.FontSize = 16;
                board.Color = PachinkoMachine.Payout[k] == 0 ? new Color(0.7f, 0.7f, 0.7f) : Color.white;
            }
            // the title on the marquee
            var title = new GameObject("Title");
            title.transform.SetParent(root.transform, false);
            title.transform.localPosition = new Vector3(0f, 2.06f, 0.258f);
            var t = title.AddComponent<ShopBoard>();
            t.TextKey = "pachinko.title";
            t.Size = new Vector2(0.6f, 0.15f);
            t.FontSize = 46;
            t.Color = new Color(1f, 0.9f, 0.35f);
            return root;
        }

        // The launch handle (the model's red knob, right of the centre in Blender) tells whether the import
        // mirrored X: +1 when it ends up on the machine's +X side.
        private static float RailSide(Transform root, GameObject model)
        {
            var sum = Vector3.zero;
            var n = 0;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                var mesh = mf.sharedMesh;
                if (r == null || mesh == null) continue;
                for (var s = 0; s < mesh.subMeshCount && s < r.sharedMaterials.Length; s++)
                {
                    if (r.sharedMaterials[s] == null || r.sharedMaterials[s].name != "ShopRed") continue;
                    var tris = mesh.GetTriangles(s);
                    var verts = mesh.vertices;
                    foreach (var i in tris)
                    {
                        var p = root.InverseTransformPoint(mf.transform.TransformPoint(verts[i]));
                        if (p.y > 1.4f || p.y < 0.6f) continue; // only the launch handle (not the windmills or the title plate)
                        sum += p;
                        n++;
                    }
                }
            }
            return n == 0 || sum.x >= 0f ? 1f : -1f;
        }
    }
}
