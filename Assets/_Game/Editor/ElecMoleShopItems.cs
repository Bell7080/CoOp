using System;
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
    // The shop's item counters (2026-12-20 우성): two more display counters behind the booster ones, consumables and
    // the slot pouch on the west one, permanent upgrades on the east one; the thrown decoys' prefabs; and the
    // player's PlayerItems. Models: tools/blender/make_shop_items.py. Can run on its own on the built scene
    // (CoOp/Setup/Build ElecMole shop items), and BuildShop calls it, so a full shop rebuild has them too.
    public static partial class ElecMolePrototypeSetup
    {
        private const string ItemCounters = "ItemCounters";
        private const string DecoyBulbPath = "Assets/_Game/Prefabs/DecoyBulb.prefab";
        private const string DecoyCassettePath = "Assets/_Game/Prefabs/DecoyCassette.prefab";
        private const float ItemCounterZ = -0.7f;

        private static readonly (ShopGood Good, float X)[] ItemSpots =
        {
            (ShopGood.DecoyBulb, -2.47f), (ShopGood.DecoyCassette, -2.09f), (ShopGood.Defib, -1.71f), (ShopGood.SlotPouch, -1.33f),
            (ShopGood.BigTank, 1.33f), (ShopGood.InsulatingFur, 1.71f), (ShopGood.DischargeNose, 2.09f), (ShopGood.Multimeter, 2.47f),
        };

        private static string ItemModel(ShopGood good) => good switch
        {
            ShopGood.BigTank => "ItemBigTank",
            ShopGood.InsulatingFur => "ItemFur",
            ShopGood.DischargeNose => "ItemShocker",
            ShopGood.Multimeter => "ItemMultimeter",
            ShopGood.SlotPouch => "ItemPouch",
            ShopGood.DecoyBulb => "ItemBulb",
            ShopGood.DecoyCassette => "ItemCassette",
            ShopGood.Defib => "ItemDefib",
            _ => V25Model(good) ?? "ShopBattery",
        };

        [MenuItem("CoOp/Setup/Build ElecMole shop items")]
        public static void BuildShopItemsInScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            PrepareItemIcons();
            ConfigurePlayerItems();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopItems();
            SaveShopScene(scene);
            Debug.Log("[ElecMole] Shop items built");
        }

        // batch: Unity -batchmode -projectPath . -executeMethod CoOpHorror.Editor.ElecMolePrototypeSetup.BuildShopItemsBatch -quit
        public static void BuildShopItemsBatch()
        {
            Materials.Clear();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildShopItemsInScene();
            Debug.Log(ElecMoleHitboxAudit.Run());
        }

        // The two counters and what stands on them, rebuilt in the open scene.
        private static void BuildShopItems()
        {
            var shop = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(r => r.name == ShopPrefix);
            var old = shop.transform.Find(ItemCounters);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (ItemSpots.Any(s => root.name == ShopPrefix + "_Item" + s.Good)) Object.DestroyImmediate(root);

            var counters = Group(shop.transform, ItemCounters, Vector3.zero, 0f);
            foreach (var x in new[] { -1.9f, 1.9f }) ShopModel(counters, "ShopCase", new Vector3(x, 0f, ItemCounterZ), 180f);
            foreach (var (_, x) in ItemSpots) ShopModel(counters, "ShopPriceTag", new Vector3(x, 0.92f, ItemCounterZ - 0.33f), 180f);
            foreach (var r in counters.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = true;
            ElecMoleHitboxes.Fit(counters.gameObject, false);

            foreach (var (good, x) in ItemSpots)
            {
                var item = BuildShelfItem(good, new Vector3(x, 0.92f, ItemCounterZ - 0.1f), 180f, good.ToString());
                foreach (var r in item.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                ElecMoleHitboxes.Fit(item, false);
            }
        }

        // The HUD pictures of the consumables: plain textures with alpha, no scaling to a power of two.
        private static void PrepareItemIcons()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Game/Resources/ItemIcons" }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if (importer.npotScale == TextureImporterNPOTScale.None && !importer.mipmapEnabled) continue;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        // The decoys' prefabs (registered for spawning) and the player's PlayerItems that throws them. Touches only
        // this component of the player prefab.
        private static void ConfigurePlayerItems()
        {
            var bulb = BuildDecoyPrefab(DecoyKind.Bulb, DecoyBulbPath);
            var cassette = BuildDecoyPrefab(DecoyKind.Cassette, DecoyCassettePath);
            RegisterNetworkPrefab(bulb);
            RegisterNetworkPrefab(cassette);
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                if (!root.TryGetComponent<PlayerItems>(out var items)) items = root.AddComponent<PlayerItems>();
                items.BulbPrefab = bulb;
                items.CassettePrefab = cassette;
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static GameObject BuildDecoyPrefab(DecoyKind kind, string path)
        {
            var root = new GameObject(kind == DecoyKind.Bulb ? "DecoyBulb" : "DecoyCassette");
            try
            {
                root.AddComponent<NetworkObject>();
                var body = root.AddComponent<Rigidbody>();
                body.mass = 0.8f;
                body.linearDamping = 0.15f;
                body.angularDamping = 1.2f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                AddPhysicsSync(root);
                var decoy = root.AddComponent<DecoyDevice>();
                decoy.Kind = kind;
                if (kind == DecoyKind.Bulb)
                {
                    ShopModel(root.transform, "ItemBulbFoot", Vector3.zero, 0f);
                    var glass = ShopModel(root.transform, "ItemBulbGlass", Vector3.zero, 0f).GetComponentInChildren<Renderer>();
                    glass.sharedMaterial = Mat("DecoyBulbGlass", Color.white, unlit: true);
                    glass.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // the light sits inside it
                    decoy.GlowParts = new[] { glass };
                    decoy.Glow = PointLight(root.transform, "Light", new Vector3(0f, 0.162f, 0f), new Color(1f, 0.88f, 0.62f), 14f, 13f);
                    decoy.GlowPoint = decoy.Glow.transform;
                }
                else ShopModel(root.transform, "ItemCassette", Vector3.zero, 0f);
                ElecMoleHitboxes.Fit(root, true);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
