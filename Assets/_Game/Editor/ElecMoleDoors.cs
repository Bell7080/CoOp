using CoOpHorror.Gameplay;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // Hinged wooden doors in some of the generated map's doorways (MapPlan.DoorWidth, 2 m since 2026-12-10): double
    // doors, or a single leaf next to a short wall.
    // They are NetworkObjects at the scene root (built after the NavMesh bake, so paths go straight through
    // and monsters shove them open).
    public static partial class ElecMolePrototypeSetup
    {
        private readonly struct SwingDef
        {
            public readonly Vector3 Position;
            public readonly bool AlongZ;   // the wall runs along Z (walking through goes along X)
            public readonly bool Double;
            public readonly bool OneWay;
            public SwingDef(Vector3 position, bool alongZ, bool isDouble, bool oneWay = false) { Position = position; AlongZ = alongZ; Double = isDouble; OneWay = oneWay; }
        }

        private static readonly SwingDef[] SwingDoors =
        {
            new(new Vector3(-18f, 0f, 0f), true, true),    // dorm <-> office A
            new(new Vector3(0f, 0f, 0f), true, false),     // office A <-> break room
            new(new Vector3(0f, 0f, 19f), true, true),     // north corridor <-> server room
            new(new Vector3(-9f, 0f, -10f), false, false), // south hall <-> office A
            new(new Vector3(9f, 0f, 10f), false, true),    // break room <-> server room
            new(new Vector3(-27f, 0f, 10f), false, false, true), // dorm -> office B (opens into office B only)
            new(new Vector3(27f, 0f, -10f), false, true),  // boiler room <-> east warehouse
        };

        private static void BuildSwingDoors()
        {
            for (var i = 0; i < SwingDoors.Length; i++) BuildSwingDoor(i, SwingDoors[i]);
            // Wardrobes (jangnong): step in, drag the door shut with your nose, and nothing outside can see you.
            BuildWardrobe(0, new Vector3(-24.6f, 0f, 9.06f), 180f);
            BuildWardrobe(1, new Vector3(-21.2f, 0f, 9.06f), 180f);
            BuildWardrobe(2, new Vector3(-20.2f, 0f, 27.06f), 180f);
            BuildWardrobe(3, new Vector3(18.94f, 0f, 25f), 90f); // transmitter room, west wall
            // Lockers, cupboards and drawers the map queued while furnishing (ElecMoleOpenables).
            BuildQueuedOpenables();
        }

        private const string WardrobeModelDir = "Assets/_Game/Art/Props/Wardrobes";

        // A walk-in wardrobe: three walls and a roof (carved out of monster paths) and two leaves that move as one.
        // The colliders are the same everywhere; the look is the map's country's (tools/blender/make_wardrobes.py,
        // same sizes), all of them are in the prefab and SwingDoor shows one.
        private static void BuildWardrobe(int index, Vector3 position, float yaw)
        {
            var root = NetRoot($"Wardrobe_{index:00}", position, yaw);
            const float w = SwingDoor.WardrobeWidth, d = SwingDoor.WardrobeDepth, h = SwingDoor.WardrobeHeight, t = 0.04f;
            const float board = 0.035f; // carcass boards and leaves
            // local +Z is the front (door side); the back sits against the wall
            Transform Wall(Transform parent, string name, Vector3 center, Vector3 size)
            {
                var wall = new GameObject(name).transform;
                wall.SetParent(parent, false);
                wall.localPosition = center;
                wall.gameObject.AddComponent<BoxCollider>().size = size;
                return wall;
            }
            Wall(root.transform, "Back", new Vector3(0f, h / 2f, -d / 2f + t / 2f), new Vector3(w, h, t));
            Wall(root.transform, "SideL", new Vector3(-w / 2f + t / 2f, h / 2f, -board / 2f), new Vector3(t, h, d - board));
            Wall(root.transform, "SideR", new Vector3(w / 2f - t / 2f, h / 2f, -board / 2f), new Vector3(t, h, d - board));
            Wall(root.transform, "Top", new Vector3(0f, h - 0.055f, 0f), new Vector3(w + 0.08f, 0.11f, d + 0.04f));
            var carve = new GameObject("PathBlock").AddComponent<UnityEngine.AI.NavMeshObstacle>();
            carve.transform.SetParent(root.transform, false);
            carve.transform.localPosition = new Vector3(0f, h / 2f, 0f);
            carve.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            carve.size = new Vector3(w, h, d);
            carve.carving = true;

            const float hinge = w / 2f - board;
            Transform Leaf(string name, float side)
            {
                var pivot = new GameObject(name).transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = new Vector3(side * hinge, 0f, d / 2f - board);
                Wall(pivot, "Panel", new Vector3(-side * hinge / 2f, 1f, board / 2f), new Vector3(hinge - 0.004f, 1.97f, 0.045f));
                return pivot;
            }
            var door = root.AddComponent<SwingDoor>();
            door.LeafA = Leaf("LeafA", 1f);
            door.LeafB = Leaf("LeafB", -1f);
            door.SideA = 1f;
            door.SideB = -1f;
            door.LeafWidth = hinge;
            door.OneWay = true; // opens outwards
            door.LeavesTogether = true;
            FitLooks(root.transform, door);
        }

        // Every look of a wardrobe into it (again, when there is a new one): the countries' own, then the steel locker.
        private static readonly string[] WardrobeStyles = { "KR", "JP", "CN", "US", "KS" };

        // The wardrobe prefab keeps its network id: only its looks are made again.
        [MenuItem("CoOp/Maps/Refit wardrobe looks")]
        public static void RefitWardrobe()
        {
            AssetDatabase.Refresh();
            PreparePropTextures();
            var path = AssetDatabase.GetAssetPath(AssetDatabase.LoadAssetAtPath<CoOpHorror.Map.MapLibrary>(LibraryPath).WardrobePrefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            FitLooks(root.transform, root.GetComponent<SwingDoor>());
            ElecMoleHitboxes.FitPrefabRoot(root); // HIGHEST RULE (AGENTS.md): the colliders are the looks' own meshes
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void FitLooks(Transform root, SwingDoor door)
        {
            foreach (var look in door.Looks) if (look.Parts != null) foreach (var part in look.Parts) if (part != null) Object.DestroyImmediate(part);
            door.Looks = new SwingDoor.Look[WardrobeStyles.Length];
            for (var i = 0; i < WardrobeStyles.Length; i++)
            {
                var path = $"{WardrobeModelDir}/Wardrobe_{WardrobeStyles[i]}";
                var source = PropModel(path);
                if (source == null) continue;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.transform.SetParent(root, false);
                var parts = new System.Collections.Generic.List<GameObject>();
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (var m = 0; m < materials.Length; m++) materials[m] = PropMaterial(path, materials[m]);
                    renderer.sharedMaterials = materials;
                    parts.Add(renderer.gameObject);
                }
                foreach (var part in parts)
                {
                    var parent = part.name == "LeafA" ? door.LeafA : part.name == "LeafB" ? door.LeafB : root;
                    part.transform.SetParent(parent, true);
                    part.name = $"Model_{WardrobeStyles[i]}_{part.name}";
                    part.SetActive(i == 0);
                }
                Object.DestroyImmediate(model);
                door.Looks[i] = new SwingDoor.Look { Parts = parts.ToArray() };
            }
        }

        // Tripo door leaves per country (MapCountry order: Korea, Japan, China, USA); missing ones stay null and
        // that country keeps the box door.
        private const string DoorModelDir = "Assets/_Game/Art/Props/Doors";
        private static readonly string[] DoorStyles = { "KR", "JP", "CN", "US" };
        // Handle side per model in Unity local X (Blender front-view left = Unity +X after the FBX import's X flip).
        // KR and CN have the handle on the left in Blender, JP and US on the right. Check in the Editor if a door
        // opens from its handle side.
        private static readonly float[] DoorHandleX = { 1f, -1f, 1f, -1f };

        private static GameObject[] DoorStyleModels()
        {
            var models = new GameObject[DoorStyles.Length];
            for (var i = 0; i < DoorStyles.Length; i++)
                models[i] = AssetDatabase.LoadAssetAtPath<GameObject>($"{DoorModelDir}/Door_{DoorStyles[i]}.fbx");
            return models;
        }

        // The whole doors of each country (tools/blender/korean_doors.py, country_doors.py and make_doors.py): four a country, MapCountry
        // order, each in SwingDoor.DoorKind order.
        private const string KoreanDoorDir = "Assets/_Game/Art/Props/KoreanDoors";
        private const string CountryDoorDir = "Assets/_Game/Art/Props/CountryDoors";
        private static readonly string[] DoorKinds =
        {
            "home", "steel", "shop", "work", "jp_home", "jp_steel", "jp_shop", "jp_work",
            "cn_home", "cn_steel", "cn_shop", "cn_work", "us_home", "us_steel", "us_shop", "us_work",
        };

        // Puts new door models into the prefabs in place, as RefitWardrobe does.
        [MenuItem("CoOp/Horror/Refit door looks")]
        public static void RefitDoors()
        {
            PreparePropTextures();
            var library = AssetDatabase.LoadAssetAtPath<CoOpHorror.Map.MapLibrary>(LibraryPath);
            foreach (var prefab in new[] { library.SwingDoorDouble, library.SwingDoorSingle })
            {
                var path = AssetDatabase.GetAssetPath(prefab);
                var root = PrefabUtility.LoadPrefabContents(path);
                FitDoorLooks(root.transform, root.GetComponent<SwingDoor>());
                ElecMoleHitboxes.FitPrefabRoot(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void FitDoorLooks(Transform root, SwingDoor door)
        {
            foreach (var look in door.Looks) if (look.Parts != null) foreach (var part in look.Parts) if (part != null) Object.DestroyImmediate(part);
            door.Looks = new SwingDoor.Look[DoorKinds.Length];
            var isDouble = door.LeafB != null;
            for (var i = 0; i < DoorKinds.Length; i++)
            {
                var path = $"{(DoorKinds[i].Contains('_') ? CountryDoorDir : KoreanDoorDir)}/Door_{DoorKinds[i]}";
                var source = PropModel(path);
                if (source == null) continue;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var parts = new System.Collections.Generic.List<GameObject>();
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    var parent = renderer.name switch
                    {
                        "DoubleA" when isDouble => door.LeafA,
                        "DoubleB" when isDouble => door.LeafB,
                        "Single" when !isDouble => door.LeafA,
                        "FrameDouble" when isDouble => root,
                        "FrameSingle" when !isDouble => root,
                        _ => null,
                    };
                    if (parent == null) continue;
                    var materials = renderer.sharedMaterials;
                    for (var m = 0; m < materials.Length; m++) materials[m] = PropMaterial(path, materials[m]);
                    renderer.sharedMaterials = materials;
                    // (every object's origin is the hinge, or the middle of the doorway)
                    var turn = renderer.transform.rotation; var size = renderer.transform.lossyScale;
                    renderer.transform.SetParent(parent, false);
                    renderer.transform.SetLocalPositionAndRotation(Vector3.zero, turn);
                    renderer.transform.localScale = size;
                    renderer.name = $"Model_{DoorKinds[i]}_{renderer.name}";
                    renderer.gameObject.SetActive(false);
                    parts.Add(renderer.gameObject);
                }
                Object.DestroyImmediate(model);
                door.Looks[i] = new SwingDoor.Look { Parts = parts.ToArray() };
            }
        }

        private static void BuildSwingDoor(int index, SwingDef def)
        {
            // Door space: X across the opening, Z = walking direction.
            var root = NetRoot($"SwingDoor_{index:00}", def.Position, def.AlongZ ? 90f : 0f);
            var wood = Mat("DoorWood", new Color(0.55f, 0.4f, 0.27f), tex: Texture("Wood"), tiling: 1f);
            var frame = Mat("DoorFrame", new Color(0.82f, 0.78f, 0.7f), tex: Texture("Wood"), tiling: 1f);
            var metal = Mat("ApplianceMetal", new Color(0.6f, 0.62f, 0.66f));
            const float height = CoOpHorror.Map.MapPlan.DoorHeight - 0.05f; // (2.35 m: doorways are 2.4 m since the 3 m homes)
            const float doorWidth = CoOpHorror.Map.MapPlan.DoorWidth; // the generated map's doorways (not the ship's 3 m one)
            var half = doorWidth / 2f;
            // frame posts (visual)
            foreach (var x in new[] { -half, half })
                Shape(root.transform, "Jamb", PrimitiveType.Cube, new Vector3(x, height / 2f, 0f), Vector3.zero, new Vector3(0.1f, height, WallThickness + 0.06f), frame);

            Transform Leaf(string name, float hingeX, float side, float width)
            {
                var pivot = new GameObject(name).transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = new Vector3(hingeX, 0f, 0f);
                var panel = Box(pivot, "Panel", new Vector3(-side * width / 2f, height / 2f, 0f), new Vector3(width - 0.04f, height - 0.05f, 0.07f), wood);
                Shape(pivot, "Inset", PrimitiveType.Cube, new Vector3(-side * width / 2f, height * 0.62f, 0f), Vector3.zero, new Vector3(width * 0.6f, height * 0.3f, 0.085f), frame);
                foreach (var z in new[] { -0.06f, 0.06f })
                    Shape(pivot, "Handle", PrimitiveType.Cube, new Vector3(-side * (width - 0.14f), 1.05f, z), Vector3.zero, new Vector3(0.12f, 0.03f, 0.03f), metal);
                return pivot;
            }

            var door = root.AddComponent<SwingDoor>();
            door.OneWay = def.OneWay;
            door.StyleModels = DoorStyleModels();
            door.StyleHandleX = (float[])DoorHandleX.Clone();
            if (def.Double)
            {
                door.LeafWidth = half;
                door.SideA = 1f;
                door.SideB = -1f;
                door.LeafA = Leaf("LeafA", half, 1f, half);
                door.LeafB = Leaf("LeafB", -half, -1f, half);
            }
            else
            {
                // a short wall piece on one side, one wide leaf on the other
                const float filler = doorWidth * 0.43f; // (1.3 m of the old 3 m doorways)
                var wall = Box(root.transform, "Filler", new Vector3(half - filler / 2f, height / 2f, 0f), new Vector3(filler, height, WallThickness), Mat("WallPlaster", new Color(0.62f, 0.6f, 0.55f), tex: Texture("Wallpaper"), tiling: 6f, tilingY: 1.5f));
                var obstacle = wall.AddComponent<UnityEngine.AI.NavMeshObstacle>(); // paths keep to the open half
                obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                // 0.2 m short of the opening: a full-width block left a 0.1 m lane (1.1 m opening, 0.5 m body
                // radius on both sides), which shut about a quarter of the doorways to every creature
                const float lane = 0.2f / filler;
                obstacle.center = new Vector3(lane / 2f, 0f, 0f);
                obstacle.size = new Vector3(1f - lane, 1f, 1f);
                obstacle.carving = true;
                door.LeafWidth = doorWidth - filler;
                door.SideA = 1f;
                door.LeafA = Leaf("LeafA", half - filler, 1f, doorWidth - filler);
            }
            FitDoorLooks(root.transform, door);
        }
    }
}
