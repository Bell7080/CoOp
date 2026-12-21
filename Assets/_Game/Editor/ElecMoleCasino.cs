using System;
using System.Collections.Generic;
using System.Linq;
using CoOpHorror.Gameplay;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoOpHorror.Editor
{
    // The v0.25 shop (2026-12-21 plan): four more display counters in front of the partition (monster counters,
    // character upgrades and the ship's upgrades), the three new gambling machines (the spinning wheel on the west
    // wall, a row of 777 slots on the east wall, the battery-cell pusher by the door), the thrown/laid gadgets'
    // prefabs, the teammate tank tap on the player and the consumables' models on the supply station's tray.
    // Models: tools/blender/make_casino.py. BuildShop calls BuildShopV25, so a full shop rebuild has all of it;
    // CoOp/Setup/Build ElecMole shop v0.25 rebuilds only this on the built scene.
    // HIGHEST RULE (AGENTS.md): every visible piece gets its own mesh as its collider (ElecMoleHitboxes.Fit).
    public static partial class ElecMolePrototypeSetup
    {
        private const string V25Group = "V25";
        private const float V25CounterZ = 1.0f;
        private const string GadgetPrefabDir = "Assets/_Game/Prefabs";

        // Counter x, its sign, and the six goods on it (left to right as the player sees them; null leaves a gap).
        private static readonly (float X, string Sign, ShopGood?[] Goods)[] V25Counters =
        {
            (-3.9f, "store.shipShelf", new ShopGood?[] { ShopGood.ShipTeleporter, ShopGood.ShipHorn, ShopGood.ShipDelivery, ShopGood.ShipExchanger, ShopGood.Transformer, ShopGood.Beacon }),
            (-1.9f, "store.counterShelf", new ShopGood?[] { ShopGood.Mat, ShopGood.Emp, ShopGood.Clamp, ShopGood.DoorLock, ShopGood.Breaker, ShopGood.PortableBattery }),
            (1.9f, "store.perkShelf", new ShopGood?[] { ShopGood.Turbo, ShopGood.LongNose, ShopGood.MoleEyes, ShopGood.Flashlight, ShopGood.CrouchCharge, ShopGood.SprintLegs }),
            (3.9f, "store.perkShelf", new ShopGood?[] { ShopGood.RubberSoles, ShopGood.Antenna, ShopGood.StaticFur, ShopGood.NoseToNose, ShopGood.FakeAppliance, null }),
        };
        private static readonly float[] V25SpotOffsets = { -0.65f, -0.39f, -0.13f, 0.13f, 0.39f, 0.65f }; // world x: the player faces +Z, so -X is their left

        private static string V25Model(ShopGood good) => good switch
        {
            ShopGood.Turbo => "ItemTurbo",
            ShopGood.LongNose => "ItemLongNose",
            ShopGood.MoleEyes => "ItemMoleEyes",
            ShopGood.Flashlight => "ItemTorch",
            ShopGood.CrouchCharge => "ItemCrouchCharge",
            ShopGood.SprintLegs => "ItemSprintLegs",
            ShopGood.RubberSoles => "ItemRubberSoles",
            ShopGood.Antenna => "ItemAntenna",
            ShopGood.StaticFur => "ItemStaticFur",
            ShopGood.NoseToNose => "ItemNoseToNose",
            ShopGood.Mat => "ItemMat",
            ShopGood.Emp => "ItemEmp",
            ShopGood.Clamp => "ItemClamp",
            ShopGood.DoorLock => "ItemDoorLock",
            ShopGood.Breaker => "ItemBreaker",
            ShopGood.PortableBattery => "ItemPortableBattery",
            ShopGood.Transformer => "ItemTransformer",
            ShopGood.FakeAppliance => "ItemFakeKettle",
            ShopGood.Beacon => "ItemBeacon",
            ShopGood.ShipTeleporter => "ItemShipTeleporter",
            ShopGood.ShipHorn => "ItemShipHorn",
            ShopGood.ShipDelivery => "ItemShipDelivery",
            ShopGood.ShipExchanger => "ItemShipExchanger",
            _ => null,
        };

        [MenuItem("CoOp/Setup/Build ElecMole shop v0.25")]
        public static void BuildShopV25InScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            PrepareItemIcons();
            ConfigurePlayerItems();
            ConfigureGadgets();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopV25();
            RefreshSupplyItemModels();
            SaveShopScene(scene);
            Debug.Log("[ElecMole] Shop v0.25 built");
        }

        // batch: Unity -batchmode -projectPath . -executeMethod CoOpHorror.Editor.ElecMolePrototypeSetup.BuildShopV25Batch -quit
        public static void BuildShopV25Batch()
        {
            Materials.Clear();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopV25InScene();
            Debug.Log(ElecMoleHitboxAudit.Run());
        }

        // Rebuilds the counters and the machines in the open scene (the shell, lights and dressing stay).
        private static void BuildShopV25()
        {
            var shop = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(r => r.name == ShopPrefix);
            var old = shop.transform.Find(V25Group);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var goods = V25Counters.SelectMany(c => c.Goods).Where(g => g.HasValue).Select(g => ShopPrefix + "_Item" + g.Value).ToHashSet();
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (goods.Contains(root.name) || root.name.StartsWith(ShopPrefix + "_Roulette", StringComparison.Ordinal) ||
                    root.name.StartsWith(ShopPrefix + "_Slot", StringComparison.Ordinal) || root.name.StartsWith(ShopPrefix + "_Pusher", StringComparison.Ordinal))
                    Object.DestroyImmediate(root);

            var group = Group(shop.transform, V25Group, Vector3.zero, 0f);
            // --- the counters, their price tags and signs ---
            var counters = Group(group, "Counters", Vector3.zero, 0f);
            foreach (var (x, sign, row) in V25Counters)
            {
                ShopModel(counters, "ShopCase", new Vector3(x, 0f, V25CounterZ), 180f);
                for (var i = 0; i < row.Length; i++)
                    if (row[i].HasValue) ShopModel(counters, "ShopPriceTag", new Vector3(x + V25SpotOffsets[i], 0.92f, V25CounterZ - 0.33f), 180f);
                var holder = Group(counters, "Sign_" + sign, new Vector3(x, 1.12f, V25CounterZ + 0.33f), 180f);
                var board = holder.gameObject.AddComponent<ShopBoard>();
                board.TextKey = sign;
                board.Size = new Vector2(1.2f, 0.18f);
                board.FontSize = 40;
                board.Color = sign == "store.shipShelf" ? new Color(0.55f, 0.85f, 1f) : sign == "store.counterShelf" ? new Color(1f, 0.6f, 0.4f) : new Color(1f, 0.92f, 0.5f);
            }
            foreach (var r in counters.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = true;
            ElecMoleHitboxes.Fit(counters.gameObject, false);

            foreach (var (x, _, row) in V25Counters)
                for (var i = 0; i < row.Length; i++)
                {
                    if (!row[i].HasValue) continue;
                    var item = BuildShelfItem(row[i].Value, new Vector3(x + V25SpotOffsets[i], 0.92f, V25CounterZ - 0.1f), 180f, row[i].Value.ToString());
                    foreach (var r in item.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                    ElecMoleHitboxes.Fit(item, false);
                }

            // --- the gambling machines ---
            var machines = new List<GameObject>
            {
                BuildRoulette(new Vector3(-5.78f, 0f, 6.5f), 90f, "Roulette"),
                BuildPusher(new Vector3(-3.4f, 0f, CasinoZ + 0.55f), 0f, "Pusher"),
            };
            for (var i = 0; i < 3; i++) machines.Add(BuildSlot(new Vector3(5.65f, 0f, 5.75f + i * 0.85f), -90f, "Slot" + (i + 1)));
            foreach (var m in machines)
            {
                foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                ElecMoleHitboxes.Fit(m, false);
            }
            // the roulette's bet buttons are what it answers to: their colliders, in bet order
            var wheel = machines[0].GetComponent<RouletteWheel>();
            wheel.BetButtons = wheel.ButtonCaps.Select(c => c.GetComponentInChildren<Collider>()).ToArray();

            // lights over the new machines
            var lights = Group(group, "Lights", Vector3.zero, 0f);
            PointLight(lights, "RouletteLight", new Vector3(-4.7f, 2.6f, 6.5f), new Color(1f, 0.7f, 0.45f), 1.4f, 4f);
            PointLight(lights, "SlotLight", new Vector3(4.7f, 2.6f, 6.6f), new Color(1f, 0.55f, 0.8f), 1.3f, 4.5f);
            PointLight(lights, "PusherLight", new Vector3(-3.4f, 2.5f, 4.3f), new Color(0.6f, 0.9f, 1f), 1f, 3.5f);
            PointLight(lights, "CounterLight", new Vector3(-2.9f, 2.5f, 0.4f), new Color(0.9f, 1f, 0.84f), 0.8f, 4f);
            PointLight(lights, "CounterLight", new Vector3(2.9f, 2.5f, 0.4f), new Color(0.9f, 1f, 0.84f), 0.8f, 4f);
        }

        // ---------------- machines ----------------

        // A lamp the machine's own script drives (not ShopLamps' chase): the bulb's glass in its own material.
        private static Renderer CasinoBulb(Transform parent, Vector3 local)
        {
            var bulb = ShopModel(parent, "CasinoBulb", local, 0f).GetComponentInChildren<Renderer>();
            bulb.sharedMaterial = Mat("ShopLampC", new Color(0.3f, 0.22f, 0.1f), unlit: true);
            return bulb;
        }

        private static Transform Pivot(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        private static ShopBoard Label(Transform parent, string name, Vector3 local, Vector2 size, int font, Color color, string key = null, string text = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var board = go.AddComponent<ShopBoard>();
            board.TextKey = key;
            board.FixedText = text;
            board.Size = size;
            board.FontSize = font;
            board.Color = color;
            return board;
        }

        // Which side of the machine (+1 = its local +X) the import put the vertices of `slot` between y0 and y1.
        private static float SideOf(Transform root, GameObject model, string slot, float y0, float y1)
        {
            var sum = 0f;
            var n = 0;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                var mesh = mf.sharedMesh;
                if (r == null || mesh == null) continue;
                var verts = mesh.vertices;
                for (var s = 0; s < mesh.subMeshCount && s < r.sharedMaterials.Length; s++)
                {
                    if (r.sharedMaterials[s] == null || r.sharedMaterials[s].name != slot) continue;
                    foreach (var i in mesh.GetTriangles(s))
                    {
                        var p = root.InverseTransformPoint(mf.transform.TransformPoint(verts[i]));
                        if (p.y < y0 || p.y > y1) continue;
                        sum += p.x;
                        n++;
                    }
                }
            }
            return n == 0 || sum >= 0f ? 1f : -1f;
        }

        // The spinning wheel: the stand against the wall, the wheel (a face built here from the script's own slice
        // angles, the pegs and hub from Blender) turning about its centre, the flap at the top, three bet buttons.
        private static GameObject BuildRoulette(Vector3 local, float yaw, string name)
        {
            const float centreY = 1.7f;
            var root = ShopNetRoot(name, local, yaw);
            var t = root.transform;
            ShopModel(t, "CasinoRouletteStand", Vector3.zero, 0f);
            var wheel = Pivot(t, "Wheel", new Vector3(0f, centreY, 0f));
            ShopModel(wheel, "CasinoRoulettePegs", Vector3.zero, 0f);
            var face = new GameObject("Face");
            face.transform.SetParent(wheel, false);
            face.AddComponent<MeshFilter>().sharedMesh = WheelFaceMesh(out var faceMats);
            face.AddComponent<MeshRenderer>().sharedMaterials = faceMats;
            var flap = Pivot(t, "Flap", new Vector3(0f, centreY + 0.71f, 0f));
            ShopModel(flap, "CasinoRouletteFlap", Vector3.zero, 0f);

            var caps = new Transform[RouletteWheel.Bets.Length];
            var colors = new[] { new Color(0.55f, 1f, 0.55f), new Color(1f, 0.92f, 0.45f), new Color(1f, 0.5f, 0.45f) };
            for (var i = 0; i < caps.Length; i++)
            {
                var x = 0.3f - 0.3f * i;   // $5 on the player's left
                caps[i] = Pivot(t, "Button" + i, new Vector3(x, 1.03f, 0.075f));
                ShopModel(caps[i], "CasinoBetButton" + (char)('A' + i), new Vector3(0f, 0.02f, 0f), 0f);
                Label(t, "BetLabel" + i, new Vector3(x, 0.93f, 0.142f), new Vector2(0.22f, 0.08f), 34, colors[i], text: "$" + RouletteWheel.Bets[i]);
            }
            var bulbs = new List<Renderer>();
            for (var k = 0; k < 28; k++)
            {
                var a = (k + 0.5f) / 28f * Mathf.PI * 2f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 0f)) < 16f) continue; // the pointer housing
                bulbs.Add(CasinoBulb(t, new Vector3(Mathf.Sin(a) * 0.72f, centreY + Mathf.Cos(a) * 0.72f, -0.075f)));
            }
            Label(t, "Title", new Vector3(0f, 0.86f, 0.145f), new Vector2(0.78f, 0.12f), 40, new Color(1f, 0.88f, 0.35f), key: "roulette.title");

            var machine = root.AddComponent<RouletteWheel>();
            machine.Wheel = wheel;
            machine.Flap = flap;
            machine.ButtonCaps = caps;
            machine.Bulbs = bulbs.ToArray();
            return root;
        }

        // The wheel's face: 24 wedges in RouletteWheel's angles (slice i centred at i * 15 degrees from +Y towards
        // +X), coloured by what they pay, facing +Z just in front of the backing disc.
        private static Mesh WheelFaceMesh(out Material[] materials)
        {
            const int steps = 4;
            const float r = 0.59f, z = 0.018f;
            var slots = new[] { "Red", "Dark", "Blue", "Green", "Gold" };
            var verts = new List<Vector3>();
            var tris = new List<int>[slots.Length];
            for (var s = 0; s < slots.Length; s++) tris[s] = new List<int>();
            var losers = 0;
            for (var i = 0; i < RouletteWheel.Slices; i++)
            {
                var m = RouletteWheel.Multiplier[i];
                var slot = m >= 10 ? 4 : m >= 5 ? 3 : m >= 2 ? 2 : losers++ % 2;
                var centre = verts.Count;
                verts.Add(new Vector3(0f, 0f, z));
                for (var k = 0; k <= steps; k++)
                {
                    var a = (RouletteWheel.SliceCentre(i) - RouletteWheel.SliceAngle / 2f + RouletteWheel.SliceAngle * k / steps) * Mathf.Deg2Rad;
                    verts.Add(new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, z));
                }
                // seen from +Z (in front), the angle runs clockwise on screen: keep Unity's clockwise front faces
                for (var k = 0; k < steps; k++) tris[slot].AddRange(new[] { centre, centre + 2 + k, centre + 1 + k });
            }
            var mesh = new Mesh { name = "CasinoWheelFace" };
            mesh.SetVertices(verts);
            mesh.subMeshCount = slots.Length;
            for (var s = 0; s < slots.Length; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (Vector3.Dot(mesh.normals[1], Vector3.forward) < 0f) // wrong way round: flip every triangle
            {
                for (var s = 0; s < slots.Length; s++)
                {
                    var list = tris[s];
                    for (var k = 0; k < list.Count; k += 3) (list[k + 1], list[k + 2]) = (list[k + 2], list[k + 1]);
                    mesh.SetTriangles(list, s);
                }
                mesh.RecalculateNormals();
            }
            var path = ShopModelDir + "/CasinoWheelFace.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, path);
            materials = new[]
            {
                Mat("CasinoWedgeRed", new Color(0.75f, 0.1f, 0.08f)), Mat("CasinoWedgeDark", new Color(0.07f, 0.07f, 0.08f)),
                Mat("CasinoWedgeBlue", new Color(0.15f, 0.4f, 0.95f)), Mat("CasinoWedgeGreen", new Color(0.15f, 0.7f, 0.25f)),
                Mat("CasinoWedgeGold", new Color(1f, 0.78f, 0.15f)),
            };
            return mesh;
        }

        // A 777 machine: three reels behind glass, the lever on its side, bulbs round the marquee.
        private static GameObject BuildSlot(Vector3 local, float yaw, string name)
        {
            var root = ShopNetRoot(name, local, yaw);
            var t = root.transform;
            var body = ShopModel(t, "CasinoSlotBody", Vector3.zero, 0f);
            var reels = new Transform[3];
            for (var r = 0; r < 3; r++)
            {
                reels[r] = Pivot(t, "Reel" + r, new Vector3(0.14f - 0.14f * r, 1.17f, -0.02f)); // reel 0 on the player's left
                ShopModel(reels[r], "CasinoSlotReel", Vector3.zero, 0f);
            }
            var side = SideOf(t, body, "ShopChrome", 0.9f, 1.1f);
            var lever = Pivot(t, "Lever", new Vector3(0.36f * side, 1.0f, -0.05f));
            ShopModel(lever, "CasinoSlotLever", Vector3.zero, 0f);
            var bulbs = new List<Renderer>();
            for (var k = 0; k < 5; k++) bulbs.Add(CasinoBulb(t, new Vector3(-0.24f + k * 0.12f, 1.94f, 0.215f)));
            for (var k = 0; k < 4; k++) bulbs.Add(CasinoBulb(t, new Vector3(-0.315f, 1.865f - k * 0.1f, 0.215f)));
            for (var k = 0; k < 5; k++) bulbs.Add(CasinoBulb(t, new Vector3(0.24f - k * 0.12f, 1.56f, 0.215f)));
            for (var k = 0; k < 4; k++) bulbs.Add(CasinoBulb(t, new Vector3(0.315f, 1.565f + k * 0.1f, 0.215f)));
            Label(t, "Title", new Vector3(0f, 1.75f, 0.222f), new Vector2(0.5f, 0.24f), 70, new Color(1f, 0.85f, 0.25f), key: "slot.title");
            Label(t, "Price", new Vector3(0f, 0.52f, 0.235f), new Vector2(0.38f, 0.07f), 26, new Color(1f, 0.95f, 0.8f), text: "$" + SlotMachine.Price);

            var machine = root.AddComponent<SlotMachine>();
            machine.Reels = reels;
            machine.Lever = lever;
            machine.Bulbs = bulbs.ToArray();
            return root;
        }

        // The battery-cell pusher: a plate sliding to and fro on a glass-fronted shelf of button cells; the front row
        // falls down the chute into the tray.
        private static GameObject BuildPusher(Vector3 local, float yaw, string name)
        {
            var root = ShopNetRoot(name, local, yaw);
            var t = root.transform;
            ShopModel(t, "CasinoPusherBody", Vector3.zero, 0f);
            var machine = root.AddComponent<CoinPusher>();
            machine.PusherBack = -0.24f;
            machine.PusherReach = 0.07f;
            machine.EdgeZ = 0.2f;
            machine.TrayY = 0.6f;
            machine.ShelfY = 1.0f;
            machine.DropFromY = 1.55f;
            var plate = Pivot(t, "Plate", new Vector3(0f, 1.0f, machine.PusherBack));
            ShopModel(plate, "CasinoPusherPlate", Vector3.zero, 0f);
            var cells = new List<Transform>();
            for (var row = 0; row < 3; row++)
                for (var j = 0; j < 6; j++)
                {
                    var cell = Pivot(t, $"Cell{row}_{j}", new Vector3(-0.225f + 0.09f * j + (row % 2) * 0.02f, 1.0f, 0.155f - 0.07f * row));
                    ShopModel(cell, "CasinoCell", Vector3.zero, 0f);
                    cells.Add(cell);
                }
            var drop = Pivot(t, "DropCell", new Vector3(0.12f, machine.DropFromY, -0.1f));
            ShopModel(drop, "CasinoCell", Vector3.zero, 0f);
            var bulbs = new List<Renderer>();
            for (var k = 0; k < 9; k++) bulbs.Add(CasinoBulb(t, new Vector3(-0.4f + k * 0.1f, 2.12f, 0.215f)));
            for (var k = 0; k < 9; k++) bulbs.Add(CasinoBulb(t, new Vector3(0.4f - k * 0.1f, 1.88f, 0.215f)));
            Label(t, "Title", new Vector3(0f, 2.0f, 0.222f), new Vector2(0.72f, 0.17f), 46, new Color(0.6f, 1f, 0.9f), key: "pusher.title");
            Label(t, "Price", new Vector3(-0.1f, 1.66f, 0.3f), new Vector2(0.4f, 0.08f), 28, new Color(1f, 0.95f, 0.8f), text: "$" + CoinPusher.Price);

            machine.Pusher = plate;
            machine.DropCell = drop;
            machine.Cells = cells.ToArray();
            machine.Bulbs = bulbs.ToArray();
            return root;
        }

        // ---------------- gadgets, the tank tap, the supply tray ----------------

        private static readonly (GadgetKind Kind, string Model, string Path)[] Gadgets =
        {
            (GadgetKind.Mat, "GadgetMat", GadgetPrefabDir + "/GadgetMat.prefab"),
            (GadgetKind.Emp, "ItemEmp", GadgetPrefabDir + "/GadgetEmp.prefab"),
            (GadgetKind.Battery, "ItemPortableBattery", GadgetPrefabDir + "/GadgetBattery.prefab"),
            (GadgetKind.Kettle, "ItemFakeKettle", GadgetPrefabDir + "/GadgetKettle.prefab"),
        };

        // The gadget prefabs (registered for spawning), PlayerItems' references to them and the PlayerTankTap on the
        // player. Touches only these components of the player prefab.
        private static void ConfigureGadgets()
        {
            var prefabs = new Dictionary<GadgetKind, GameObject>();
            foreach (var (kind, model, path) in Gadgets)
            {
                var prefab = BuildGadgetPrefab(kind, model, path);
                RegisterNetworkPrefab(prefab);
                prefabs[kind] = prefab;
            }
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                if (!root.TryGetComponent<PlayerItems>(out var items)) items = root.AddComponent<PlayerItems>();
                items.MatPrefab = prefabs[GadgetKind.Mat];
                items.EmpPrefab = prefabs[GadgetKind.Emp];
                items.BatteryPrefab = prefabs[GadgetKind.Battery];
                items.KettlePrefab = prefabs[GadgetKind.Kettle];
                if (!root.TryGetComponent<PlayerTankTap>(out _)) root.AddComponent<PlayerTankTap>();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static GameObject BuildGadgetPrefab(GadgetKind kind, string model, string path)
        {
            var root = new GameObject("Gadget" + kind);
            try
            {
                root.AddComponent<NetworkObject>();
                var body = root.AddComponent<Rigidbody>();
                body.mass = kind == GadgetKind.Mat ? 3f : 0.9f;
                body.linearDamping = kind == GadgetKind.Mat ? 1.5f : 0.15f;
                body.angularDamping = kind == GadgetKind.Mat ? 4f : 1.2f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                AddPhysicsSync(root);
                var gadget = root.AddComponent<Gadget>();
                gadget.Kind = kind;
                var renderer = ShopModel(root.transform, model, Vector3.zero, 0f).GetComponentInChildren<Renderer>();
                gadget.Indicator = renderer;
                if (kind != GadgetKind.Kettle)
                {
                    var top = renderer.bounds.max.y - root.transform.position.y;
                    gadget.Glow = PointLight(root.transform, "Glow", new Vector3(0f, top + 0.05f, 0f), new Color(1f, 0.8f, 0.3f), 0.8f, 2f);
                }
                ElecMoleHitboxes.Fit(root, true);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // The consumables the ship's terminal sells, lying on the supply station's tray (index = SupplyItem).
        private static GameObject[] SupplyItemModels(Transform tray)
        {
            var models = new GameObject[(int)SupplyItem.Horn + 1];
            foreach (SupplyItem item in Enum.GetValues(typeof(SupplyItem)))
            {
                var name = item switch
                {
                    SupplyItem.DecoyBulb => "ItemBulb",
                    SupplyItem.DecoyCassette => "ItemCassette",
                    SupplyItem.Emp => "ItemEmp",
                    SupplyItem.Mat => "ItemMat",
                    SupplyItem.Breaker => "ItemBreaker",
                    SupplyItem.Clamp => "ItemClamp",
                    SupplyItem.DoorLock => "ItemDoorLock",
                    SupplyItem.PortableBattery => "ItemPortableBattery",
                    _ => null,
                };
                if (name == null) continue;
                var go = ShopModel(tray, name, new Vector3(0f, 0.02f, 0.05f), 0f);
                go.name = "Supply" + item;
                // like the medkit: a picture on the tray inside the hatch, taken with E on the station
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                go.SetActive(false);
                models[(int)item] = go;
            }
            return models;
        }

        // The map kit's supply station prefab (the ship's drop point): the tray's models made again.
        private static void RefreshSupplyItemModels()
        {
            var path = $"{KitNetDir}/SupplyStation.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var station = root.GetComponentInChildren<SupplyStation>(true);
                if (station == null || station.Tray == null) { Debug.LogWarning("[ElecMole] no supply station in " + path); return; }
                foreach (var child in station.Tray.Cast<Transform>().ToArray())
                    if (child.name.StartsWith("Supply", StringComparison.Ordinal)) Object.DestroyImmediate(child.gameObject);
                station.ItemModels = SupplyItemModels(station.Tray);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
