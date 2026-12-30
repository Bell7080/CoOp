using System;
using System.IO;
using CoOpHorror.Gameplay;
using CoOpHorror.Map;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CoOpHorror.Editor
{
    // The prefabs and materials v0.27 added, built on their own so the whole map kit does not have to be rebuilt.
    public static partial class ElecMolePrototypeSetup
    {
        private const string FxDir = "Assets/_Game/Art/Fx";
        private const string MapLibraryPath = "Assets/_Game/Map/MapLibrary.asset";

        [MenuItem("CoOp/Setup/Build v0.27 prefabs")]
        public static void BuildV27()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var library = AssetDatabase.LoadAssetAtPath<MapLibrary>(MapLibraryPath);
            if (library == null) throw new InvalidOperationException("Missing " + MapLibraryPath);
            library.ScreenOn = FxMaterial("TvScreenOn", "TvFrames", false, new Vector2(0.25f, 1f));
            library.PuddlePrefab = BuildPuddle();
            SplitFanPrefab();
            var prefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            library.PowerGatePrefab = NetPrefab(prefabs, "PowerGate", BuildPowerGate);
            library.BreakerPrefab = NetPrefab(prefabs, "BreakerPanel", BuildBreaker);
            library.Water = WaterMaterial();
            library.Scorch = FxMaterial("WallScorch", "WallScorch", true, Vector2.one);
            library.Creatures = WithNewCreatures(AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath), library.Creatures);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[ElecMole] v0.27 prefabs built");
        }

        // An unlit material on one of our own textures (tools/art/make_fx_v27.py).
        private static Material FxMaterial(string name, string texture, bool transparent, Vector2 tiling)
        {
            var texturePath = $"{FxDir}/{texture}.png";
            if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer
                && (importer.filterMode != FilterMode.Point || importer.mipmapEnabled || importer.alphaIsTransparency != transparent))
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = transparent;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            var path = $"{MaterialDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetTextureScale("_BaseMap", tiling);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Cull", 0f);
            if (transparent) Transparent(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Shallow water: dark, see-through and very shiny.
        private static Material WaterMaterial()
        {
            const string path = MaterialDir + "/FloorWater.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", new Color(0.03f, 0.07f, 0.09f, 0.74f));
            material.SetFloat("_Smoothness", 0.96f);
            material.SetFloat("_Metallic", 0.25f);
            Transparent(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Transparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        // ---------- the building's machines ----------

        private static Material LampMat => Mat("Indicator", Color.white, unlit: true);

        // The shutter fills the doorway (local X along the wall); the terminal is moved beside it per map.
        private static GameObject BuildPowerGate()
        {
            var root = NetRoot("PowerGate", Vector3.zero, 0f);
            var steel = Mat("DoorPanel", new Color(0.42f, 0.44f, 0.42f), tex: Texture("Metal"), tiling: 1f);
            var rib = Mat("RackMetal", new Color(0.3f, 0.45f, 0.6f), tex: Texture("Metal"), tiling: 1f);
            var hazard = Mat("Hazard", Color.white, tex: Texture("Hazard"), tiling: 4f, tilingY: 0.25f);
            const float w = MapPlan.DoorWidth, h = MapPlan.DoorHeight;
            var panel = new GameObject("Panel").transform;
            panel.SetParent(root.transform, false);
            Box(panel, "Sheet", new Vector3(0f, h / 2f, 0f), new Vector3(w, h, 0.1f), steel);
            for (var i = 0; i < 6; i++) Box(panel, "Rib" + i, new Vector3(0f, 0.3f + i * 0.36f, 0f), new Vector3(w, 0.07f, 0.15f), rib);
            Box(panel, "Stripe", new Vector3(0f, 0.08f, 0f), new Vector3(w, 0.16f, 0.16f), hazard);
            var obstacle = panel.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, h / 2f, 0f);
            obstacle.size = new Vector3(w, h, 0.4f);
            obstacle.carving = true;

            var terminal = new GameObject("Terminal").transform;
            terminal.SetParent(root.transform, false);
            terminal.localPosition = new Vector3(w / 2f + 0.42f, 1.3f, 0.2f);
            Dress(terminal, IT("cc_elecbox"), new Vector3(0f, -0.24f, 0.09f), new Vector3(0.42f, 0.48f, 0.18f));
            Shape(terminal, "Socket", PrimitiveType.Cylinder, new Vector3(0f, -0.05f, 0.2f), new Vector3(90f, 0f, 0f), new Vector3(0.14f, 0.025f, 0.14f), Mat("ApplianceDark", new Color(0.12f, 0.12f, 0.13f)));
            var lamp = Shape(terminal, "Lamp", PrimitiveType.Cube, new Vector3(0f, 0.27f, 0.08f), Vector3.zero, new Vector3(0.3f, 0.05f, 0.1f), LampMat);
            var gate = root.AddComponent<PowerGate>();
            gate.Panel = panel;
            gate.Intake = terminal;
            gate.Indicator = lamp.GetComponent<Renderer>();
            return root;
        }

        private static GameObject BuildBreaker()
        {
            var root = NetRoot("BreakerPanel", Vector3.zero, 0f);
            Dress(root.transform, IT("cc_elecbox"), new Vector3(0f, -0.42f, 0.12f), new Vector3(0.66f, 0.84f, 0.24f));
            Box(root.transform, "Lever", new Vector3(0.42f, 0f, 0.1f), new Vector3(0.07f, 0.34f, 0.07f), Mat("ApplianceRed", new Color(0.55f, 0.12f, 0.1f)));
            Box(root.transform, "Bracket", new Vector3(0.36f, -0.12f, 0.08f), new Vector3(0.09f, 0.09f, 0.09f), Mat("ApplianceDark", new Color(0.12f, 0.12f, 0.13f)));
            Box(root.transform, "Sign", new Vector3(0f, 0.53f, 0.01f), new Vector3(0.5f, 0.14f, 0.02f), Mat("Hazard", Color.white, tex: Texture("Hazard"), tiling: 4f, tilingY: 0.25f));
            var lamp = Shape(root.transform, "Lamp", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0.1f), Vector3.zero, new Vector3(0.34f, 0.05f, 0.1f), LampMat);
            var panel = root.AddComponent<BreakerPanel>();
            panel.Indicator = lamp.GetComponent<Renderer>();
            return root;
        }

        // Power spilled on the floor: a flat sheet, a light, and a trigger to aim at. Nothing solid.
        private static GameObject BuildPuddle()
        {
            var root = new GameObject("PowerPuddle");
            root.AddComponent<NetworkObject>();
            var puddle = root.AddComponent<PowerPuddle>();
            var look = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(look.GetComponent<Collider>());
            look.name = "Surface";
            var pivot = new GameObject("Look").transform;
            pivot.SetParent(root.transform, false);
            look.transform.SetParent(pivot, false);
            look.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            look.transform.localScale = Vector3.one * 1.5f;
            var renderer = look.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = FxMaterial("PowerPuddle", "PowerPuddle", true, Vector2.one);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var area = root.AddComponent<BoxCollider>();
            area.isTrigger = true;
            area.center = new Vector3(0f, 0.04f, 0f);
            area.size = new Vector3(1f, 0.1f, 1f);
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            light.type = LightType.Point;
            light.color = new Color(0.45f, 1f, 0.92f);
            light.range = 2.4f;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;
            puddle.Look = pivot;
            puddle.Surface = renderer;
            puddle.Glow = light;
            return SaveNet(root, "PowerPuddle");
        }

        // ---------- the later creatures (tools/blender/make_creatures_v27.py, make_creatures_v36.py) ----------

        private static readonly string[] NewCreatures = { "PowerStrip", "BlanketGhost", "KettleWalker", "SnapCamera", "MicrowaveWalker", "VacuumBeast", "ClockMan" };

        // Only the four of v0.36: their prefabs and their places in the map kit.
        [MenuItem("CoOp/Setup/Build v0.36 creatures")]
        public static void BuildV36()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var library = AssetDatabase.LoadAssetAtPath<MapLibrary>(MapLibraryPath);
            if (library == null) throw new InvalidOperationException("Missing " + MapLibraryPath);
            var prefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            var all = new System.Collections.Generic.List<CreatureEntry>(library.Creatures);
            foreach (var name in new[] { "SnapCamera", "MicrowaveWalker", "VacuumBeast", "ClockMan" })
            {
                all.RemoveAll(c => c != null && c.Id == name.ToLowerInvariant());
                all.Add(Entry(prefabs, name));
            }
            library.Creatures = all.ToArray();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[ElecMole] v0.36 creatures built");
        }

        private static CreatureEntry Entry(NetworkPrefabsList prefabs, string name) => new()
        {
            Id = name.ToLowerInvariant(), Prefab = NetPrefab(prefabs, "Creature_" + name, () => BuildNewCreature(name)),
        };

        // The map kit's creatures with the later ones added (or replaced).
        private static CreatureEntry[] WithNewCreatures(NetworkPrefabsList prefabs, CreatureEntry[] had)
        {
            var all = new System.Collections.Generic.List<CreatureEntry>();
            foreach (var c in had) if (c != null && Array.IndexOf(NewCreatures, IdName(c.Id)) < 0) all.Add(c);
            foreach (var name in NewCreatures)
                all.Add(Entry(prefabs, name));
            return all.ToArray();
        }

        private static string IdName(string id) => Array.Find(NewCreatures, n => n.ToLowerInvariant() == id);

        private static GameObject BuildNewCreature(string name)
        {
            PrepareCharacter(name);
            var (radius, height) = name switch { "PowerStrip" => (0.45f, 1.5f), "BlanketGhost" => (0.45f, 1.3f), "SnapCamera" => (0.4f, 1f), "MicrowaveWalker" => (0.42f, 1.45f), "VacuumBeast" => (0.45f, 1.5f), "ClockMan" => (0.4f, 1.95f), _ => (0.35f, 1.4f) };
            var (root, visual) = CreatureRoot("Creature_" + name, Vector3.zero, radius, height);
            var model = SpawnCharacter(visual, name, Color.white, root.transform, out var rig);
            if (model == null) throw new InvalidOperationException("Missing the model of " + name);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CharacterDir}/{name}/{name}_Albedo.png");
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                if (name == "BlanketGhost") { mats[0].SetFloat("_Cull", 0f); mats[0].doubleSidedGI = true; EditorUtility.SetDirty(mats[0]); } // cloth: seen from inside too
                // the second slot glows by itself: the strip's red switch, the blanket's heating wire
                if (mats.Length > 1) mats[1] = Mat("Char_" + name + "Glow", Color.white, unlit: true, tex: texture);
                r.sharedMaterials = mats;
            }
            rig.MoveState = "Walk";
            rig.FastState = "Chase";
            rig.AttackState = "Attack";
            rig.FastSpeed = 99f;
            TempMonster m;
            var here = new[] { Vector3.zero };
            switch (name)
            {
                case "PowerStrip":
                    rig.ClipSpeedPerMetre = 1.1f; rig.FastClipSpeedPerMetre = 0.8f; rig.StepsPerCycle = 4; rig.StepVolume = 0.28f;
                    m = Brain(root, name, here, 1.5f, 2.3f, 2.6f, 8f, 0.95f, TempMonster.ShoveDamage, null);
                    break;
                case "BlanketGhost":
                    rig.ClipSpeedPerMetre = 0.7f; rig.FastClipSpeedPerMetre = 0.6f; rig.StepsPerCycle = 0;   // it does not touch the floor
                    m = Brain(root, name, here, 1.2f, 2.2f, 3.2f, 8f, 1f, 4, null);
                    break;
                case "SnapCamera":
                    rig.ClipSpeedPerMetre = 1.1f; rig.FastClipSpeedPerMetre = 0.8f; rig.StepsPerCycle = 6; rig.StepVolume = 0.16f;
                    m = Brain(root, name, here, 1.5f, 2.4f, 4f, 15f, 0.72f, 0, null);
                    break;
                case "MicrowaveWalker":
                    rig.ClipSpeedPerMetre = 0.8f; rig.FastClipSpeedPerMetre = 0.6f; rig.StepsPerCycle = 2; rig.StepVolume = 0.3f;
                    m = Brain(root, name, here, 1.4f, 2.2f, 2.6f, 20f, 1.15f, 15, null);
                    break;
                case "VacuumBeast":
                    rig.ClipSpeedPerMetre = 0.9f; rig.FastClipSpeedPerMetre = 0.7f; rig.StepsPerCycle = 4; rig.StepVolume = 0.28f;
                    m = Brain(root, name, here, 1.5f, 2.6f, 2.8f, 8f, 1.2f, 12, null);
                    break;
                case "ClockMan":
                    rig.ClipSpeedPerMetre = 0.85f; rig.FastClipSpeedPerMetre = 0.42f; rig.StepsPerCycle = 2; rig.StepVolume = 0.3f;
                    m = Brain(root, name, here, 1.6f, 2.6f, 5f, 25f, 1.6f, 0, null);
                    break;
                default:
                    rig.ClipSpeedPerMetre = 1.3f; rig.FastClipSpeedPerMetre = 0.9f; rig.StepsPerCycle = 2; rig.StepVolume = 0.25f;
                    m = Brain(root, name, here, 1.4f, 2.2f, 2.5f, 8f, 1f, TempMonster.ScaldDamage, null);
                    break;
            }
            // the battery and the route are made per map by the stage map
            if (m.Battery != null) Object.DestroyImmediate(m.Battery.gameObject);
            m.Battery = null;
            m.Waypoints = Array.Empty<Transform>();
            var route = Find(name + "Route");
            if (route != null) Object.DestroyImmediate(route);
            return root;
        }

        // Saves a network prefab into the kit's folder and registers it.
        private static GameObject SaveNet(GameObject root, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{KitNetDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            var validate = typeof(NetworkObject).GetMethod("OnValidate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            validate?.Invoke(prefab.GetComponent<NetworkObject>(), null);
            EditorUtility.SetDirty(prefab);
            RegisterNetworkPrefab(prefab);
            return prefab;
        }

        // The desk fan's blades as their own piece, so they can turn (tools/blender/split_fan.py). Same look, same place.
        private static void SplitFanPrefab()
        {
            const string path = KitNetDir + "/Appliance_Fan.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform old = null;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "KrFan") old = t;
                if (old == null) { Debug.Log("[ElecMole] The fan is already split"); return; }
                var source = PropModel(ShipProp("KrFan") + "Split");
                if (source == null) throw new InvalidOperationException("Missing KrFanSplit.fbx");
                var material = old.GetComponent<MeshRenderer>().sharedMaterial;
                var before = old.GetComponent<MeshRenderer>().bounds;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
                instance.transform.SetParent(old.parent, false);
                instance.name = "KrFanSplit";
                foreach (var r in instance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
                foreach (var c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                Object.DestroyImmediate(old.gameObject);
                var after = Bounds(instance);
                if ((after.center - before.center).magnitude > 0.01f || (after.size - before.size).magnitude > 0.02f)
                    throw new InvalidOperationException($"The split fan does not sit where the fan did: {before} / {after}");
                var hulls = ElecMoleHitboxes.FitPrefabRoot(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[ElecMole] Fan split, {hulls} hulls");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
