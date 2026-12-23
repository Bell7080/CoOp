using System;
using System.Linq;
using CoOpHorror.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoOpHorror.Editor
{
    // The job board in the shop (v0.27): cork in a wooden frame on the wall by the exit, three sheets with a job each
    // and a fourth for the cursed capsule. Pictures only, no writing.
    public static partial class ElecMolePrototypeSetup
    {
        private static readonly Vector3 BoardAt = new(2.75f, 1.58f, -ShopHalfZ + 0.02f);

        // batch: Unity -batchmode -projectPath . -executeMethod CoOpHorror.Editor.ElecMolePrototypeSetup.BuildContractsBatch
        [MenuItem("CoOp/Setup/Build ElecMole job board")]
        public static void BuildContractsBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildContracts();
            SaveShopScene(scene);
            Debug.Log("[ElecMole] Job board built");
        }

        private static void BuildContracts()
        {
            var roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var root in roots) if (root.name.StartsWith(ShopPrefix + "_Contract", StringComparison.Ordinal)) Object.DestroyImmediate(root);
            var shop = roots.First(r => r != null && r.name == ShopPrefix);
            var old = shop.transform.Find("JobBoard");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            const float w = 1.5f, h = 0.72f, rim = 0.05f;
            var board = Group(shop.transform, "JobBoard", BoardAt, 0f);
            var wood = AssetDatabase.LoadAssetAtPath<Material>(ShopSurfaceDir + "/Trim.mat");
            MBox(board, "Cork", Vector3.zero, new Vector3(w, h, 0.03f), Mat("JobBoardCork", new Color(0.55f, 0.38f, 0.22f), tex: Texture("Concrete"), tiling: 1.5f));
            foreach (var s in new[] { -1f, 1f })
            {
                MBox(board, "Rail", new Vector3(0f, s * (h + rim) / 2f, 0.008f), new Vector3(w + rim * 2f, rim, 0.046f), wood);
                MBox(board, "Stile", new Vector3(s * (w + rim) / 2f, 0f, 0.008f), new Vector3(rim, h, 0.046f), wood);
            }
            foreach (var r in board.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = true;
            ElecMoleHitboxes.Fit(board.gameObject, false);
            PointLight(shop.transform.Find("Lights"), "JobBoardGlow", BoardAt + new Vector3(0f, 0.55f, 0.9f), new Color(1f, 0.92f, 0.75f), 0.75f, 2.2f);

            var pictures = Enum.GetNames(typeof(ContractKind)).Skip(1).Append("Curse").Select(n => Picture("Contract" + n)).ToList();
            pictures.Insert(0, pictures[0]);    // (ContractKind.None)
            for (var i = 0; i < 4; i++)
            {
                var curse = i == ContractNote.CurseSheet;
                var root = ShopNetRoot("Contract" + i, BoardAt + new Vector3(0.54f - i * 0.36f, i % 2 == 0 ? 0.015f : -0.02f, 0.0195f), 0f);
                root.transform.localRotation *= Quaternion.Euler(0f, 0f, new[] { 2.5f, -3f, 1.5f, -6f }[i]);
                var model = new GameObject("Sheet");
                model.transform.SetParent(root.transform, false);
                var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(paper.GetComponent<Collider>());
                paper.name = "Paper";
                paper.transform.SetParent(model.transform, false);
                paper.transform.localRotation = Quaternion.Euler(0f, 180f, 180f);     // (a cube's back is drawn upside down)
                paper.transform.localScale = new Vector3(0.33f, 0.44f, 0.006f);
                paper.GetComponent<Renderer>().sharedMaterial = SheetMaterial("ContractSheet", pictures[1], false);
                var stamp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(stamp.GetComponent<Collider>());
                stamp.name = "Stamp";
                stamp.transform.SetParent(model.transform, false);
                stamp.transform.localPosition = new Vector3(0.03f, -0.05f, 0.0045f);
                stamp.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                stamp.transform.localScale = Vector3.one * 0.24f;
                stamp.GetComponent<Renderer>().sharedMaterial = SheetMaterial("ContractStamp", Picture("ContractStamp"), true);
                var note = root.AddComponent<ContractNote>();
                note.Index = i;
                note.Model = model;
                note.Picture = paper.GetComponent<Renderer>();
                note.Stamp = stamp;
                note.Pictures = pictures.ToArray();
                stamp.SetActive(false);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.gameObject.isStatic = false;
                ElecMoleHitboxes.Fit(root, false);
            }
        }

        private static Texture2D Picture(string name)
        {
            var path = $"{FxDir}/{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing " + path);
            if (importer.npotScale != TextureImporterNPOTScale.None || !importer.alphaIsTransparency)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material SheetMaterial(string name, Texture2D picture, bool transparent)
        {
            var path = $"{MaterialDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", picture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.05f);
            if (transparent) Transparent(material);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
