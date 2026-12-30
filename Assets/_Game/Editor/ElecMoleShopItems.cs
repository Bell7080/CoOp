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
    // The shop's goods (2026-12-20 우성; one counter with a random handful per visit since 2026-12-22): the display
    // counter and every good that can stand on it; the thrown decoys' prefabs; and the player's PlayerItems. Models: tools/blender/make_shop_items.py. Can run on its own on the built scene
    // (CoOp/Setup/Build ElecMole shop items), and BuildShop calls it, so a full shop rebuild has them too.
    public static partial class ElecMolePrototypeSetup
    {
        private const string ItemCounters = "ItemCounters";
        private const string DecoyBulbPath = "Assets/_Game/Prefabs/DecoyBulb.prefab";
        private const string DecoyCassettePath = "Assets/_Game/Prefabs/DecoyCassette.prefab";
        private const float ItemCounterZ = -0.9f;            // the middle good; the crescent's ends come 1.5 m nearer the hatch
        private const float CounterTop = 0.712f, PadHeight = 0.03f;   // make_store.py: ShopArcCase's planks, ShopPad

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

        // The one display counter and every good, rebuilt in the open scene. All goods wait at the counter's centre;
        // in play ShopShelfItem shows only the visit's random handful, spread along the counter, and hides the rest.
        // No signs on or over the counter (2026-12-22 우성: the HUD card says what a thing is), only prices.
        private static void BuildShopItems()
        {
            var shop = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(r => r.name == ShopPrefix);
            var old = shop.transform.Find(ItemCounters);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith(ShopPrefix + "_Item", StringComparison.Ordinal)) Object.DestroyImmediate(root);

            var counters = Group(shop.transform, ItemCounters, Vector3.zero, 0f);
            ShopModel(counters, "ShopArcCase", new Vector3(0f, 0f, ItemCounterZ), 180f);
            foreach (var k in new[] { -1.35f, 1.35f })   // two hanging lamps, the neon showing between them
            {
                var over = new Vector3(k, ShopHeight, ItemCounterZ - 0.5f);
                ShopModel(counters, "ShopPendant", over, 0f);
                MBox(counters, "PendantCord", over + Vector3.up * (StoreHeight - ShopHeight) / 2f, new Vector3(0.014f, StoreHeight - ShopHeight, 0.014f), Mat("ShopCable", new Color(0.05f, 0.05f, 0.05f)));
                PointLight(counters, "CounterLight", over + Vector3.down * 0.8f, new Color(1f, 0.9f, 0.72f), 3f, 4.4f);
            }
            foreach (var r in counters.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = true;
            ElecMoleHitboxes.Fit(counters.gameObject, false);

            foreach (ShopGood good in Enum.GetValues(typeof(ShopGood)))
            {
                if (ShopShelfItem.Retired(good)) continue;
                var item = BuildShelfItem(good, new Vector3(0f, CounterTop + PadHeight, ItemCounterZ), 180f, good.ToString());
                foreach (var r in item.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                ElecMoleHitboxes.Fit(item, false);
                AddLookBox(item);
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
