using System;
using System.Linq;
using CoOpHorror.Gameplay;
using CoOpHorror.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoOpHorror.Editor
{
    // The attack items (2026-12-28 우성): their thrown / set down prefabs, the tools a paw holds, and their places at
    // the shop's counter. Only adds these and leaves everything else in the scene and the prefabs alone.
    // Models: tools/blender/make_attack_items.py.
    public static partial class ElecMolePrototypeSetup
    {
        private static void ConfigureAttackItems()
        {
            GameObject Gadget(GadgetKind kind)
            {
                var (_, model, path) = Gadgets.First(g => g.Kind == kind);
                var prefab = BuildGadgetPrefab(kind, model, path);
                RegisterNetworkPrefab(prefab);
                return prefab;
            }

            var overload = Gadget(GadgetKind.Overload);
            var mine = Gadget(GadgetKind.Mine);
            var coil = Gadget(GadgetKind.Coil);
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var items = root.GetComponent<PlayerItems>();
                items.OverloadPrefab = overload;
                items.MinePrefab = mine;
                items.CoilPrefab = coil;
                items.SwatterModel = HeldPrefab("HeldSwatter");
                items.SquirtModel = HeldPrefab("HeldWaterGun");
                items.HarpoonModel = HeldPrefab("HeldHarpoon");
                items.PlugModel = HeldPrefab("HarpoonPlug");
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // The attack goods are thin and full of gaps (the swatter's mesh, the guns' stands): a trigger round the model
        // catches the look so that they can be bought without threading a needle. Never solid.
        private static void AddLookBox(GameObject item, ShopGood good)
        {
            if (!ShopShelfItem.IsAttack(good)) return;
            var box = item.GetComponent<ShopShelfItem>().Model.GetComponentInChildren<Renderer>().gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
        }

        // A tool in the paw, pointing along +Z, with hulls of its own exact shape like the paw itself.
        private static GameObject HeldPrefab(string model)
        {
            var root = new GameObject(model);
            try
            {
                var look = ShopModel(root.transform, model, Vector3.zero, 0f);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                var bounds = root.GetComponentInChildren<Renderer>().bounds;
                var backwards = model == "HarpoonPlug" ? bounds.max.z < -bounds.min.z : bounds.center.z < 0f;
                if (backwards) look.transform.RotateAround(Vector3.zero, Vector3.up, 180f);
                Debug.Log($"[ElecMole] {model}: {root.GetComponentInChildren<Renderer>().bounds}");
                ElecMoleHitboxes.Fit(root, true);
                return PrefabUtility.SaveAsPrefabAsset(root, GadgetPrefabDir + "/" + model + ".prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        // batch: Unity -batchmode -projectPath . -executeMethod CoOpHorror.Editor.ElecMolePrototypeSetup.BuildAttackItemsBatch -quit
        [MenuItem("CoOp/Setup/Build ElecMole attack items")]
        public static void BuildAttackItemsBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            Materials.Clear();
            PrepareItemIcons();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ConfigureAttackItems();
            foreach (var old in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ShopShelfItem>(true)).Where(i => ShopShelfItem.IsAttack(i.Good)).ToArray())
                Object.DestroyImmediate(old.gameObject);
            foreach (ShopGood good in Enum.GetValues(typeof(ShopGood)))
            {
                if (!ShopShelfItem.IsAttack(good)) continue;
                var item = BuildShelfItem(good, new Vector3(0f, 0.92f, ItemCounterZ - 0.1f), 180f, good.ToString());
                foreach (var r in item.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                ElecMoleHitboxes.Fit(item, false);
                AddLookBox(item, good);
            }
            SaveShopScene(scene);
            Debug.Log("[ElecMole] Attack items built");
            Debug.Log(ElecMoleHitboxAudit.Run());
        }
    }
}
