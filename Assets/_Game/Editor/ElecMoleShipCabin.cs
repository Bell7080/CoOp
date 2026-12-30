using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Editor
{
    // (2026-12-30 우성) The whole inside of the ship as one kit: a burrowing machine in brushed steel and
    // gunmetal (tools/blender/furniture_ship.py, sizes there). The cabin is still 8 x 8 m and every place you use is
    // where it was; only what you see, and with it the hitboxes, is new. Works on the objects already in the scene
    // (they are network objects), so it can be run again after any model change.
    public static partial class ElecMolePrototypeSetup
    {
        private const string ShipKitDir = "Assets/_Game/Art/Props/Ship";
        private const float ShipInnerEast = -18.2f;  // the face of the door wall
        private const float ShipBay = 1.56f;         // five bays between the rear hull and the door wall (models: 1.6 m)
        private const float ShipCeiling = 3.9f;

        private static string ShipKit(string name) => $"{ShipKitDir}/fn_ship_{name}/fn_ship_{name}";

        // A kit model exactly as it was made (metres, front +Z, origin kept).
        private static Transform KitPiece(Transform parent, string name, Vector3 local, float yaw, float stretchX = 1f)
        {
            var source = PropModel(ShipKit(name));
            if (source == null) throw new System.InvalidOperationException("Missing ship model " + name);
            var holder = new GameObject("Model_Ship_" + name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = local;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = new Vector3(stretchX, 1f, 1f);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.transform.SetParent(holder, false);
            foreach (var r in instance.GetComponentsInChildren<Renderer>())
            {
                var materials = r.sharedMaterials;
                for (var i = 0; i < materials.Length; i++) materials[i] = ShipMetal(name, PropMaterial(ShipKit(name), materials[i]));
                r.sharedMaterials = materials;
            }
            foreach (var c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return holder;
        }

        // Brushed steel instead of matte paint: the kit's second texture says what is metal (red) and how smooth (alpha).
        private static Material ShipMetal(string name, Material material)
        {
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ShipKitDir}/fn_ship_{name}/fn_ship_{name}_metal.png");
            if (map == null) throw new System.InvalidOperationException("Missing metal map " + name);
            material.SetColor("_BaseColor", new Color(0.76f, 0.78f, 0.81f));
            material.SetTexture("_MetallicGlossMap", map);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Smoothness", 0.86f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // The cabin as its own walls mirror it, photographed once with the lamps on.
        private static void ShipMirror(Transform room)
        {
            var old = room.Find("ShipMirror");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("ShipMirror");
            go.transform.SetParent(room, false);
            var middle = new Vector3((Ship.Min.x + ShipInnerEast) / 2f, 0f, (Ship.Min.z + Ship.Max.z) / 2f);
            go.transform.position = middle + new Vector3(0.6f, 1.9f, 0f);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            probe.renderDynamicObjects = true;
            probe.boxProjection = true;
            probe.hdr = true;
            probe.resolution = 128;
            probe.nearClipPlane = 0.05f;
            probe.farClipPlane = 20f;
            probe.size = new Vector3(ShipInnerEast - Ship.Min.x + 0.1f, ShipCeiling + 0.1f, Ship.Max.z - Ship.Min.z + 0.1f);
            probe.center = middle + Vector3.up * (ShipCeiling / 2f) - go.transform.position;
            const string path = ShipKitDir + "/ShipMirror.exr";
            if (!Lightmapping.BakeReflectionProbe(probe, path)) throw new System.InvalidOperationException("The ship's reflection did not bake");
            AssetDatabase.ImportAsset(path);
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            if (probe.customBakedTexture == null) throw new System.InvalidOperationException("The ship's reflection is missing");
            var lighting = room.GetComponent<ShipLighting>();
            lighting.Mirror = probe;
            EditorUtility.SetDirty(lighting);
            Debug.Log("[ShipCabin] mirror " + probe.customBakedTexture.dimension + " " + probe.customBakedTexture.width);
        }

        // Full textures for the kit: its panels are metres wide and seen from a hand's breadth.
        private static void ImportShipKit()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ShipKitDir }))
            {
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is not TextureImporter importer) continue;
                if (importer.textureShape != TextureImporterShape.Texture2D) continue; // the mirror
                var data = importer.assetPath.EndsWith("_metal.png");
                if (importer.sRGBTexture == !data && importer.maxTextureSize == 1024 && importer.mipmapEnabled && importer.filterMode == FilterMode.Bilinear) continue;
                importer.sRGBTexture = !data; importer.alphaIsTransparency = false;
                importer.maxTextureSize = 1024; importer.mipmapEnabled = true; importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        // The cabin's lining and what stands about in it, under Room_Ship/ShipDetail (world coordinates).
        private static void ShipDetail(Transform room)
        {
            ImportShipKit();
            var old = room.Find("ShipDetail");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = Group(room, "ShipDetail", room.InverseTransformPoint(Vector3.zero), 0f);
            float w = Ship.Min.x, so = Ship.Min.z, n = Ship.Max.z, cz = (so + n) / 2f;
            float Bay(int i) => w + ShipBay * (i + 0.5f);
            const float squeeze = ShipBay / 1.6f;
            // "Shell_": lifted off for the radar, which looks in from above (RadarDisplay)
            void Shell(string name, Vector3 at, float yaw, float stretch = 1f)
            {
                foreach (var r in KitPiece(root, name, at, yaw, stretch).GetComponentsInChildren<Renderer>()) r.name = "Shell_" + name;
            }

            var north = new[] { "bay_plain", "bay_port", "bay_plain", "bay_port", "bay_pipe" };
            var south = new[] { "bay_plain", "bay_pad", "bay_plain", "bay_plain", "bay_port" };
            for (var i = 0; i < 5; i++)
            {
                Shell(north[i], new Vector3(Bay(i), 0f, n), 180f, squeeze);
                Shell(south[i], new Vector3(Bay(i), 0f, so), 0f, squeeze);
                Shell("ceiling", new Vector3(Bay(i), 0f, cz), 0f, squeeze);
                for (var k = 0; k < 5; k++) KitPiece(root, "deck", new Vector3(Bay(i), 0f, so + 0.8f + k * 1.6f), 0f, squeeze);
                if (i == 4) continue;
                var x = w + ShipBay * (i + 1);
                Shell("rib", new Vector3(x, 0f, n), 180f);
                Shell(Mathf.Abs(x - Ship.Panel.x) < 0.5f ? "rib_top" : "rib", new Vector3(x, 0f, so), 0f); // the screens hang under this one
                Shell("beam", new Vector3(x, 0f, cz), 0f);
            }
            var rear = new[] { "end_pad", "end_plain", "end_plain", "end_plain", "end_pad" };
            for (var k = 0; k < 5; k++)
            {
                Shell(rear[k], new Vector3(w, 0f, so + 0.8f + k * 1.6f), 90f);
                if (k < 4) Shell("post", new Vector3(w, 0f, so + (k + 1) * 1.6f), 90f);
            }
            Shell("side", new Vector3(ShipInnerEast, 0f, n - 0.95f), -90f);
            Shell("side", new Vector3(ShipInnerEast, 0f, so + 0.95f), -90f);
            Shell("doorframe", new Vector3(ShipInnerEast, 0f, Ship.Door.z), -90f);

            // four lamps, two to a bay; ShipLighting dims their tubes along with the light they stand for
            var tubes = new List<Renderer>();
            var glow = Mat("ShipTube", Color.white, unlit: true);
            foreach (var i in new[] { 1, 3 })
            foreach (var z in new[] { cz - 1.6f, cz + 1.6f })
            {
                Shell("lamp", new Vector3(Bay(i), ShipCeiling - 0.03f, z), 0f);
                var tube = Shape(root, "Shell_tube", PrimitiveType.Cylinder, new Vector3(Bay(i), ShipCeiling - 0.145f, z), new Vector3(0f, 0f, 90f), new Vector3(0.05f, 0.62f, 0.05f), glow);
                tubes.Add(tube.GetComponent<Renderer>());
            }
            Shell("beacon", new Vector3(Bay(4), ShipCeiling - 0.03f, n - 1.6f), 0f);

            KitPiece(root, "seat", new Vector3(Bay(1), 0f, so + 0.09f), 0f);
            KitPiece(root, "seat", new Vector3(ShipInnerEast - 0.09f, 0f, so + 0.95f), -90f);
            KitPiece(root, "locker", new Vector3(Bay(0) + 0.05f, 0f, so + 0.33f), 0f);
            KitPiece(root, "crate", new Vector3(Bay(4), 0f, n - 0.55f), 180f);

            if (room.TryGetComponent<ShipLighting>(out var lighting))
            {
                lighting.Tubes = tubes.ToArray();
                foreach (var light in lighting.Lights)
                {
                    if (light == null) continue;
                    if (light.name == "ShipLight") light.transform.position = new Vector3(Bay(3), 3.4f, cz - 1.6f);
                    else if (light.name == "ShipLight2") light.transform.position = new Vector3(Bay(3), 3.4f, cz + 1.6f);
                    else if (light.name == "ShipLight3") light.transform.position = new Vector3(Bay(1), 3.4f, cz);
                    else if (light.name == "ShipAlarm") light.transform.position = new Vector3(Bay(4), 3.55f, n - 1.6f);
                    // the lamps are real ones now: bright enough that home looks lit from the door
                    if (light.name != "ShipAlarm") { light.intensity = light.name == "ShipLight3" ? 16f : 15f; light.color = new Color(0.93f, 0.97f, 1f); }
                }
                EditorUtility.SetDirty(lighting);
            }
        }

        // Clears a facility's old looks (primitives and earlier models), keeping the parts the game drives.
        private static void Strip(Transform root, params string[] names)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && t != root && (t.name.StartsWith("Model_") || t.name.StartsWith("HubFurniture") || System.Array.IndexOf(names, t.name) >= 0)) Object.DestroyImmediate(t.gameObject);
        }

        private static void DressShipFacilities()
        {
            // the lookout's desk and the eight sets over it
            var panel = Object.FindFirstObjectByType<CctvPanel>().transform;
            Strip(panel, "Desk", "MonitorFrame", "Keyboard", "StatusBoard", "FurnitureCollision", "Collision");
            KitPiece(panel, "desk", Vector3.zero, 0f);
            KitPiece(panel, "screens", Vector3.zero, 0f);
            FitPreviewBoard(panel);
            var screen = panel.GetComponent<CctvPanel>().Screen.transform;
            screen.localPosition = new Vector3(0.185f, 1.335f, 0.141f);
            screen.localScale = new Vector3(0.6f, 0.445f, 1f);

            // the broadcast microphone: it speaks to whoever stands at the desk
            var mic = Object.FindFirstObjectByType<ShipMic>();
            Strip(mic.transform, "Base", "Stem", "Head");
            KitPiece(mic.transform, "mic", Vector3.zero, 180f);
            mic.Lamp.transform.localPosition = new Vector3(0.03f, 0.056f, -0.06f);
            mic.Lamp.transform.localScale = Vector3.one * 0.022f;

            // the launch stand; its mushroom is a piece of its own
            var launch = Object.FindFirstObjectByType<LaunchButton>();
            Strip(launch.transform, "Console", "Screen");
            var stand = KitPiece(launch.transform, "launch", Vector3.zero, 0f);
            launch.Cap = null;
            foreach (var t in stand.GetComponentsInChildren<Transform>()) if (t.name.EndsWith("Cap")) launch.Cap = t;
            if (launch.Cap == null) throw new System.InvalidOperationException("The launch stand has no Cap");
            if (launch.Lamp != null) launch.Lamp.enabled = false; // inside the mushroom
            EditorUtility.SetDirty(launch);

            // the supply terminal: its glass, touch surface and picture stay
            var kiosk = Object.FindFirstObjectByType<SupplyTerminal>().transform;
            Strip(kiosk, "Pedestal", "Head", "Bezel", "Stripe");
            KitPiece(kiosk, "kiosk", Vector3.zero, 0f);

            // the energy tank: core, lamps, socket glow and counter stay
            var tank = Object.FindFirstObjectByType<Transmitter>().transform;
            Strip(tank, "Cabinet", "Casing");
            KitPiece(tank, "tank", Vector3.zero, 0f);
            var hole = tank.Find("IntakeHole");
            if (hole != null) hole.localPosition = new Vector3(0f, 1.1f, 0.978f);

            // the door leaf and its two buttons
            var door = Object.FindFirstObjectByType<PoweredDoor>();
            var leaf = door.Panel;
            foreach (var c in leaf.GetComponents<Collider>()) Object.DestroyImmediate(c);
            if (leaf.TryGetComponent<MeshRenderer>(out var flat)) Object.DestroyImmediate(flat);
            if (leaf.TryGetComponent<MeshFilter>(out var cube)) Object.DestroyImmediate(cube);
            Strip(leaf, "Stripe");
            leaf.localScale = Vector3.one;
            var obstacle = leaf.GetComponent<NavMeshObstacle>();
            obstacle.size = new Vector3(0.3f, WallHeight, DoorWidth);
            KitPiece(leaf, "door", new Vector3(0f, -WallHeight / 2f, 0f), 90f);
            // aiming at any part of a button's housing or its lit cap is aiming at the button
            var buttons = new List<Collider>();
            foreach (var name in new[] { "ButtonInside", "ButtonOutside" })
            {
                var b = door.transform.Find(name);
                Strip(b, "ButtonHousing");
                KitPiece(b, "doorbutton", Vector3.zero, b.localPosition.x < 0f ? -90f : 90f);
                ElecMoleHitboxes.Fit(b.gameObject, false);
                buttons.AddRange(b.GetComponentsInChildren<Collider>());
            }
            door.Buttons = buttons.ToArray();
            ElecMoleHitboxes.Fit(leaf.gameObject, false);
            EditorUtility.SetDirty(door);
        }

        // Remakes the inside of the ship in the prototype scene (edit mode).
        [MenuItem("CoOp/Setup/Rebuild ship cabin")]
        public static void RebuildShipCabin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play Mode first.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var room = GameObject.Find("Room_Ship").transform;
            foreach (Transform child in new List<Transform>(System.Linq.Enumerable.Cast<Transform>(room)))
                if (child.name is "RibS" or "RibN" or "RibTop" or "Pipe" or "Crate" or "Clutter" or "Stripe" || child.name.StartsWith("Model_")) Object.DestroyImmediate(child.gameObject);
            ShipDetail(room);
            DressShipFacilities();
            SkinShip(room, GameObject.Find(Prefix + "Map")?.transform);
            ElecMoleHitboxes.FitShip();
            ShipMirror(room);
            Physics.SyncTransforms();
            foreach (Transform child in room) Debug.Log("[ShipCabin] keeps " + child.name);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ShipCabin] rebuilt");
        }
    }
}
