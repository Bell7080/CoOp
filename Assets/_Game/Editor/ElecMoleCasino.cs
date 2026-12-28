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
    // The v0.25 shop (2026-12-21 plan): the three new gambling machines (the spinning wheel on the west wall, a row
    // of 777 slots on the east wall, the battery-cell pusher by the door), the thrown/laid gadgets' prefabs, the teammate tank tap on the player and the consumables' models on the supply station's tray.
    // Models: tools/blender/make_casino.py. BuildShop calls BuildShopV25, so a full shop rebuild has all of it;
    // CoOp/Setup/Build ElecMole shop v0.25 rebuilds only this on the built scene.
    // HIGHEST RULE (AGENTS.md): every visible piece gets its own mesh as its collider (ElecMoleHitboxes.Fit).
    public static partial class ElecMolePrototypeSetup
    {
        private const string V25Group = "V25";
        private const string GadgetPrefabDir = "Assets/_Game/Prefabs";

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
            ShopGood.Swatter => "ItemSwatter",
            ShopGood.OverloadGrenade => "ItemOverload",
            ShopGood.HighVoltageNose => "ItemHighVoltage",
            ShopGood.WaterGun => "ItemWaterGun",
            ShopGood.Harpoon => "ItemHarpoon",
            ShopGood.TeslaCoil => "ItemCoil",
            ShopGood.LightningReceiver => "ItemLightning",
            ShopGood.Mine => "ItemMine",
            ShopGood.Nozzle => "ItemNozzle",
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

        // batch: the gambling machines of BuildShopV25 only, without touching prefabs
        public static void BuildCasinoMachinesBatch()
        {
            Materials.Clear();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopV25();
            SaveShopScene(scene);
            Debug.Log(ElecMoleHitboxAudit.Run());
        }

        // Rebuilds the machines in the open scene (the shell, the goods and dressing stay).
        private static void BuildShopV25()
        {
            var shop = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(r => r.name == ShopPrefix);
            var old = shop.transform.Find(V25Group);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith(ShopPrefix + "_Roulette", StringComparison.Ordinal) ||
                    root.name.StartsWith(ShopPrefix + "_Slot", StringComparison.Ordinal) || root.name.StartsWith(ShopPrefix + "_Pusher", StringComparison.Ordinal) ||
                    root.name.StartsWith(ShopPrefix + "_Gacha", StringComparison.Ordinal) || root.name.StartsWith(ShopPrefix + "_Pachinko", StringComparison.Ordinal))
                    Object.DestroyImmediate(root);

            var group = Group(shop.transform, V25Group, Vector3.zero, 0f);
            // --- the gambling machines ---
            var machines = new List<GameObject>
            {
                BuildRoulette(new Vector3(-5.78f, 0f, 6.5f), 90f, "Roulette"),
                BuildPusher(new Vector3(-3.4f, 0f, CasinoZ + 0.55f), 0f, "Pusher"),
                BuildGacha(new Vector3(-5.72f, 0f, 4.4f), 90f, "Gacha1"),
                BuildGacha(new Vector3(-5.72f, 0f, 5.4f), 90f, "Gacha2"),
                BuildGacha(new Vector3(5.72f, 0f, 4.9f), -90f, "Gacha3"),
            };
            for (var i = 0; i < 3; i++) machines.Add(BuildPachinko(new Vector3(-1.05f + i * 1.05f, 0f, ShopHalfZ - 0.27f), 180f, "Pachinko" + (i + 1)));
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

        // The bulbs round a machine's rounded top, in the seats make_machines.py's arch() modelled, left to right.
        private static Renderer[] ArchBulbs(Transform parent, float centreY, float ring, float z)
        {
            var bulbs = new Renderer[11];
            for (var k = 0; k < bulbs.Length; k++)
            {
                var a = (10f + 16f * k) * Mathf.Deg2Rad;
                bulbs[k] = CasinoBulb(parent, new Vector3(Mathf.Cos(a) * ring, centreY + Mathf.Sin(a) * ring, z));
                bulbs[k].transform.localScale *= 0.72f;
            }
            return bulbs;
        }

        // No writing on the gambling machines (2026-12-22 우성: their shapes say what they are, the HUD says the price).
        // Only the payout marks the games need stay: the pachinko's pocket numbers and the wheel's marks.
        // Models: tools/blender/make_machines.py; its (x, y, z) arrives here as (-x, z, -y).
        private static GameObject BuildGacha(Vector3 local, float yaw, string name)
        {
            var root = ShopNetRoot(name, local, yaw);
            var t = root.transform;
            ShopModel(t, "ShopGacha", Vector3.zero, 0f);
            var crank = Pivot(t, "CrankPivot", new Vector3(0f, 0.56f, 0.285f));
            ShopModel(crank, "ShopGachaCrank", Vector3.zero, 0f);
            var heap = Pivot(t, "Heap", new Vector3(0f, 1.18f, 0f));
            ShopModel(heap, "ShopGachaHeap", Vector3.zero, 0f);
            var capsule = Pivot(t, "CapsulePivot", new Vector3(0f, 0.262f, 0.3f));
            var bottom = ShopModel(capsule, "ShopGachaCapsuleBottom", Vector3.zero, 0f);
            var lid = Pivot(capsule, "Lid", new Vector3(0f, 0f, -0.045f));
            ShopModel(lid, "ShopGachaCapsuleTop", new Vector3(0f, 0f, 0.045f), 0f);
            var gem = Pivot(capsule, "Prize", Vector3.zero);
            ShopModel(gem, "ShopGachaPrize", Vector3.zero, 0f);
            var bulbs = new Renderer[12];
            for (var k = 0; k < bulbs.Length; k++)
            {
                var a = (k + 0.5f) / bulbs.Length * Mathf.PI * 2f;
                bulbs[k] = CasinoBulb(t, new Vector3(Mathf.Sin(a) * 0.272f, 0.928f, Mathf.Cos(a) * 0.272f));
                bulbs[k].transform.localScale *= 0.6f;
            }
            var machine = root.AddComponent<GachaMachine>();
            machine.Crank = crank;
            machine.Heap = heap;
            machine.Capsule = capsule;
            machine.CapsuleRenderer = bottom.GetComponentInChildren<Renderer>();
            machine.CapsuleLid = lid;
            machine.PrizeGem = gem;
            machine.CapsuleFrom = new Vector3(0f, 0.3f, 0.24f);
            machine.CapsuleTo = new Vector3(0f, 0.264f, 0.3f);
            machine.Bulbs = bulbs;
            machine.Glow = PointLight(t, "Glow", new Vector3(0f, 1.15f, 0.55f), CasinoShow.Warm, 0.45f, 1.7f);
            return root;
        }

        private static GameObject BuildPachinko(Vector3 local, float yaw, string name)
        {
            var root = ShopNetRoot(name, local, yaw);
            var t = root.transform;
            ShopModel(t, "ShopPachinko", Vector3.zero, 0f);
            var machine = root.AddComponent<PachinkoMachine>();
            machine.Mirror = -1f;   // the launch rail is on the player's right
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Ball";
            ball.transform.SetParent(t, false);
            ball.transform.localPosition = new Vector3(0.245f * machine.Mirror, 1.2f, PachinkoMachine.BallZ);
            ball.transform.localScale = Vector3.one * 0.024f;
            ball.GetComponent<Renderer>().sharedMaterial = ShopMat("Chrome");
            machine.Ball = ball.transform;
            var pockets = new Renderer[PachinkoMachine.Payout.Length];
            for (var k = 0; k < pockets.Length; k++)
            {
                var pay = PachinkoMachine.Payout[k];
                var at = new Vector3((k - 4) * PachinkoMachine.PinStep * machine.Mirror, 1.1f, 0.18f);
                pockets[k] = ShopModel(t, "PachinkoPocket", at, 0f).GetComponentInChildren<Renderer>();
                pockets[k].sharedMaterial = Lacquer(pay >= 50 ? "Gold" : pay >= 6 ? "Green" : pay >= 2 ? "Red" : "Dark", 1f);
                var number = ShopModel(t, "PachinkoNumber" + pay, at, 0f);
                if (pay >= 50) number.GetComponentInChildren<Renderer>().sharedMaterial = ShopMat("Ink");
            }
            machine.Pockets = pockets;
            machine.Mills = new[] { Pivot(t, "MillL", new Vector3(0.21f, 1.52f, 0.184f)), Pivot(t, "MillR", new Vector3(-0.21f, 1.52f, 0.184f)) };
            foreach (var mill in machine.Mills) ShopModel(mill, "PachinkoMill", Vector3.zero, 0f);
            machine.Handle = Pivot(t, "Handle", new Vector3(-0.3f, 0.72f, 0.335f));
            ShopModel(machine.Handle, "PachinkoHandle", Vector3.zero, 0f);
            machine.Bulbs = ArchBulbs(t, 1.92f, 0.33f, 0.262f);
            machine.Glow = PointLight(t, "Glow", new Vector3(0f, 1.6f, 0.8f), CasinoShow.Warm, 0.55f, 2f);
            return root;
        }

        // The prize wheel (tools/blender/make_roulette.py): the case and cabinet against the wall, the wheel turning
        // about its centre with one lacquered slice per RouletteWheel.Multiplier entry and raised letters on the paying
        // ones, the pointer at the top, three gem buttons on the sloped console (each presses down along its own axis).
        private static GameObject BuildRoulette(Vector3 local, float yaw, string name)
        {
            const float centreY = 1.7f;
            var root = ShopNetRoot(name, local, yaw);
            var t = root.transform;
            ShopModel(t, "CasinoRouletteStand", Vector3.zero, 0f);
            var wheel = Pivot(t, "Wheel", new Vector3(0f, centreY, 0f));
            ShopModel(wheel, "CasinoRoulettePegs", Vector3.zero, 0f);
            var win = WheelSliceMesh("CasinoWheelSlice", false);
            var lose = WheelSliceMesh("CasinoWheelSliceLose", true);
            var slices = new Renderer[RouletteWheel.Slices];
            var losers = 0;
            for (var i = 0; i < slices.Length; i++)
            {
                var m = RouletteWheel.Multiplier[i];
                var holder = Pivot(wheel, "Slice" + i, Vector3.zero);
                holder.localRotation = Quaternion.Euler(0f, 0f, -RouletteWheel.SliceCentre(i));
                var face = new GameObject("Face", typeof(MeshFilter), typeof(MeshRenderer));
                face.transform.SetParent(holder, false);
                face.GetComponent<MeshFilter>().sharedMesh = m == 0 ? lose : win;
                var color = m >= 10 ? "Gold" : m >= 5 ? "Green" : m >= 2 ? "Blue" : losers++ % 2 == 0 ? "Red" : "Dark";
                slices[i] = face.GetComponent<MeshRenderer>();
                slices[i].sharedMaterials = m == 0 ? new[] { Lacquer(color, 1f), Lacquer(color, 0.5f), ShopMat("Brass") } : new[] { Lacquer(color, 1f), Lacquer(color, 0.5f) };
                if (m > 0) ShopModel(holder, m >= 10 ? "CasinoLabelJackpot" : "CasinoLabelX" + m, Vector3.zero, 0f);
            }
            var flap = Pivot(t, "Flap", new Vector3(0f, centreY + 0.71f, 0f));
            ShopModel(flap, "CasinoRouletteFlap", Vector3.zero, 0f);

            var caps = new Transform[RouletteWheel.Bets.Length];
            for (var i = 0; i < caps.Length; i++)
            {
                caps[i] = Pivot(t, "Button" + i, new Vector3(0.3f - 0.3f * i, 1.0f, 0.227f));   // $5 on the player's left
                caps[i].localRotation = Quaternion.Euler(24f, 0f, 0f);                          // the console's slope
                ShopModel(caps[i], "CasinoBetButton" + (char)('A' + i), new Vector3(0f, 0.006f, 0f), 0f);
            }
            var bulbs = new List<Renderer>();
            for (var k = 0; k < 28; k++)
            {
                var a = (k + 0.5f) / 28f * Mathf.PI * 2f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 0f)) < 16f) continue; // the pointer housing
                bulbs.Add(CasinoBulb(t, new Vector3(Mathf.Sin(a) * 0.72f, centreY + Mathf.Cos(a) * 0.72f, -0.068f)));
            }

            var machine = root.AddComponent<RouletteWheel>();
            machine.Wheel = wheel;
            machine.Flap = flap;
            machine.ButtonCaps = caps;
            machine.Bulbs = bulbs.ToArray();
            machine.SliceFaces = slices;
            machine.Glow = PointLight(t, "Glow", new Vector3(0f, 1.75f, 0.75f), new Color(1f, 0.78f, 0.45f), 0.6f, 2.6f);
            return root;
        }

        private static Material Lacquer(string color, float shade)
        {
            var c = color switch
            {
                "Red" => new Color(0.62f, 0.03f, 0.05f), "Dark" => new Color(0.045f, 0.035f, 0.045f), "Blue" => new Color(0.04f, 0.16f, 0.62f),
                "Green" => new Color(0.02f, 0.42f, 0.16f), _ => new Color(1f, 0.7f, 0.16f),
            };
            var m = Mat("CasinoLacquer" + color + (shade < 1f ? "Deep" : ""), new Color(c.r * shade, c.g * shade, c.b * shade));
            m.SetFloat("_Smoothness", 0.78f);
            m.SetFloat("_Metallic", color == "Gold" ? 0.45f : 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // One slice, centred on +Y, facing +Z just in front of the wheel's disc: the bright middle (submesh 0), darker
        // bands at the hub and the rim (1) and, on a losing one, a small brass diamond (2).
        private static Mesh WheelSliceMesh(string name, bool diamond)
        {
            const int steps = 4;
            const float z = 0.0255f;
            var verts = new List<Vector3>();
            var tris = new[] { new List<int>(), new List<int>(), new List<int>() };
            void Quad(List<int> list, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var n = verts.Count;
                verts.AddRange(new[] { a, b, c, d });
                if (Vector3.Cross(b - a, c - a).z > 0f) list.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                else list.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
            void Band(List<int> list, float r0, float r1)
            {
                Vector3 At(float r, int k)
                {
                    var a = (-0.5f + (float)k / steps) * RouletteWheel.SliceAngle * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, z);
                }
                for (var k = 0; k < steps; k++) Quad(list, At(r0, k), At(r1, k), At(r1, k + 1), At(r0, k + 1));
            }
            Band(tris[1], 0.19f, 0.285f);
            Band(tris[0], 0.285f, 0.572f);
            Band(tris[1], 0.572f, 0.592f);
            if (diamond)
            {
                const float y = 0.47f, dz = z + 0.003f;
                Quad(tris[2], new Vector3(-0.017f, y, dz), new Vector3(0f, y + 0.038f, dz), new Vector3(0.017f, y, dz), new Vector3(0f, y - 0.038f, dz));
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.subMeshCount = diamond ? 3 : 2;
            for (var s = 0; s < mesh.subMeshCount; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (mesh.normals[0].z < 0f) throw new InvalidOperationException(name + " faces the wall");
            var path = $"{ShopModelDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            return existing;
        }

        // A 777 machine: three rows of three reels show in the window, arrows at the ends of the middle one, the pay line.
        private static GameObject BuildSlot(Vector3 local, float yaw, string name)
        {
            var root = ShopNetRoot(name, local, yaw);
            var t = root.transform;
            ShopModel(t, "CasinoSlotBody", Vector3.zero, 0f);
            var reels = new Transform[3];
            for (var r = 0; r < 3; r++)
            {
                reels[r] = Pivot(t, "Reel" + r, new Vector3(0.14f - 0.14f * r, 1.17f, -0.035f)); // reel 0 on the player's left
                ShopModel(reels[r], "CasinoSlotReel", Vector3.zero, 0f);
            }
            var lever = Pivot(t, "Lever", new Vector3(-0.37f, 1.0f, -0.05f));
            ShopModel(lever, "CasinoSlotLever", Vector3.zero, 0f);
            var arrows = new Renderer[2];
            for (var s = 0; s < 2; s++)
            {
                var arrow = Pivot(t, "Arrow" + s, new Vector3(s == 0 ? -0.246f : 0.246f, 1.17f, 0.272f));
                if (s == 1) arrow.localRotation = Quaternion.Euler(0f, 0f, 180f);
                arrows[s] = ShopModel(arrow, "CasinoSlotArrow", Vector3.zero, 0f).GetComponentInChildren<Renderer>();
                arrows[s].sharedMaterial = ShopMat("GemRed");
            }

            var machine = root.AddComponent<SlotMachine>();
            machine.Reels = reels;
            machine.Lever = lever;
            machine.Arrows = arrows;
            machine.Bulbs = ArchBulbs(t, 1.59f, 0.262f, 0.252f);
            machine.Glow = PointLight(t, "Glow", new Vector3(0f, 1.35f, 0.7f), CasinoShow.Warm, 0.5f, 1.8f);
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
            machine.TrayY = 0.606f;
            machine.DropFromY = 1.48f;
            machine.DropToY = 1.026f;
            var plate = Pivot(t, "Plate", new Vector3(0f, 1.0f, machine.PusherBack));
            ShopModel(plate, "CasinoPusherPlate", Vector3.zero, 0f);
            var cells = new List<Transform>();
            for (var row = 0; row < 2; row++)
                for (var j = 0; j < machine.PerRow; j++)
                {
                    var cell = Pivot(t, $"Cell{row}_{j}", new Vector3(-0.31f + 0.0885f * j - (row % 2) * 0.012f, 1.0f, 0.158f - 0.0705f * row));
                    ShopModel(cell, "CasinoCell", Vector3.zero, 0f);
                    cells.Add(cell);
                }
            machine.Pile = Pivot(t, "Pile", new Vector3(0f, 1.0f, 0f));
            ShopModel(machine.Pile, "CasinoCellPile", Vector3.zero, 0f);
            var drop = Pivot(t, "DropCell", new Vector3(-0.22f, machine.DropFromY, -0.02f));
            ShopModel(drop, "CasinoCell", Vector3.zero, 0f);
            machine.Glow = PointLight(t, "Glow", new Vector3(0f, 1.55f, 0.75f), CasinoShow.Warm, 0.55f, 2f);

            machine.Pusher = plate;
            machine.DropCell = drop;
            machine.Cells = cells.ToArray();
            machine.Bulbs = ArchBulbs(t, 1.905f, 0.345f, 0.297f);
            return root;
        }

        // ---------------- gadgets, the tank tap, the supply tray ----------------

        private static readonly (GadgetKind Kind, string Model, string Path)[] Gadgets =
        {
            (GadgetKind.Mat, "GadgetMat", GadgetPrefabDir + "/GadgetMat.prefab"),
            (GadgetKind.Emp, "ItemEmp", GadgetPrefabDir + "/GadgetEmp.prefab"),
            (GadgetKind.Battery, "ItemPortableBattery", GadgetPrefabDir + "/GadgetBattery.prefab"),
            (GadgetKind.Kettle, "ItemFakeKettle", GadgetPrefabDir + "/GadgetKettle.prefab"),
            (GadgetKind.Overload, "ItemOverload", GadgetPrefabDir + "/GadgetOverload.prefab"),
            (GadgetKind.Mine, "ItemMine", GadgetPrefabDir + "/GadgetMine.prefab"),
            (GadgetKind.Coil, "ItemCoil", GadgetPrefabDir + "/GadgetCoil.prefab"),
        };

        // The gadget prefabs (registered for spawning), PlayerItems' references to them and the PlayerTankTap on the
        // player. Touches only these components of the player prefab.
        private static void ConfigureGadgets()
        {
            var prefabs = new Dictionary<GadgetKind, GameObject>();
            foreach (var (kind, model, path) in Gadgets)
            {
                if (kind >= GadgetKind.Overload) continue;   // (ConfigureAttackItems)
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
            ConfigureAttackItems();
        }

        private static GameObject BuildGadgetPrefab(GadgetKind kind, string model, string path)
        {
            var root = new GameObject("Gadget" + kind);
            try
            {
                root.AddComponent<NetworkObject>();
                var body = root.AddComponent<Rigidbody>();
                body.mass = kind is GadgetKind.Mat or GadgetKind.Mine ? 3f : kind == GadgetKind.Coil ? 6f : 0.9f;
                body.linearDamping = kind is GadgetKind.Mat or GadgetKind.Mine or GadgetKind.Coil ? 1.5f : 0.15f;
                body.angularDamping = kind is GadgetKind.Mat or GadgetKind.Mine or GadgetKind.Coil ? 4f : 1.2f;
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
