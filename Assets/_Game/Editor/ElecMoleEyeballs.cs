using System.Collections.Generic;
using CoOpHorror.Player;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // Eyes that look around for the player mole. MoleEyeballs.fbx (tools/blender/make_eyeballs.py) holds each eye
    // as its own mesh: exactly the vertices of the model's MoleEyes patch, with a flat front UV over the eye and
    // its own texture (MoleEye.png: eyeball, iris, pupil, catchlights). Here each eye mesh takes the bone weights
    // of the MoleEyes vertices it sits on and becomes a skinned mesh of the model, so the eye outline and its join
    // to the face stay exactly as before from every side and in every pose: the MoleEyes renderer now draws the
    // left eye, a new MoleEyeR draws the right. MoleEyeballs.cs rolls the iris by sliding each eye's texture.
    // Saved as mesh assets next to the model.
    public static partial class ElecMolePrototypeSetup
    {
        private const string EyeballsFbx = CharacterDir + "/MoleAlien/MoleEyeballs.fbx";
        private const string EyeTexture = CharacterDir + "/MoleAlien/MoleEye.png";

        private static void AttachEyeballs(GameObject root, GameObject model, List<Renderer> details)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(EyeballsFbx);
            SkinnedMeshRenderer painted = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name == "MoleEyes") painted = r;
            if (source == null || painted == null || painted.sharedMesh == null)
            {
                Debug.LogWarning("[ElecMole] MoleEyeballs.fbx or the MoleEyes mesh is missing: the eyes stay painted on");
                return;
            }
            var paintedMesh = painted.sharedMesh;
            if (paintedMesh.name.StartsWith("MoleEye") && paintedMesh.name.EndsWith("Skinned"))
            {
                Debug.LogWarning("[ElecMole] eyes: the model already has the separate eyes");
                return;
            }

            var material = EyeMaterial();
            var instance = (GameObject)Object.Instantiate(source, model.transform, false);
            try
            {
                var eyes = root.GetComponent<MoleEyeballs>();
                if (eyes == null) eyes = root.AddComponent<MoleEyeballs>();
                var renderers = new List<Renderer>();
                foreach (var name in new[] { "MoleEyeL", "MoleEyeR" })
                {
                    var node = instance.transform.Find(name);
                    var filter = node != null ? node.GetComponent<MeshFilter>() : null;
                    if (filter == null || filter.sharedMesh == null) { Debug.LogWarning("[ElecMole] MoleEyeballs.fbx has no " + name); return; }
                    var toPainted = painted.transform.worldToLocalMatrix * node.localToWorldMatrix;
                    var mesh = SkinEye(name, filter.sharedMesh, toPainted, paintedMesh);
                    if (mesh == null) return;

                    SkinnedMeshRenderer target;
                    if (name == "MoleEyeL") target = painted;   // the painted patch's renderer draws the left eye
                    else
                    {
                        target = new GameObject(name).AddComponent<SkinnedMeshRenderer>();
                        target.transform.SetParent(painted.transform.parent, false);
                        target.transform.localPosition = painted.transform.localPosition;
                        target.transform.localRotation = painted.transform.localRotation;
                        target.transform.localScale = painted.transform.localScale;
                        target.bones = painted.bones;
                        target.rootBone = painted.rootBone;
                        target.updateWhenOffscreen = painted.updateWhenOffscreen;
                        target.shadowCastingMode = painted.shadowCastingMode;
                        details.Add(target);
                    }
                    target.sharedMesh = mesh;
                    target.localBounds = painted.localBounds;
                    target.sharedMaterial = material;
                    renderers.Add(target);
                }
                eyes.Eyes = renderers.ToArray();
            }
            finally { Object.DestroyImmediate(instance); }
        }

        // The eye's own triangles and UVs, on the painted patch's vertices (positions, normals, bone weights).
        private static Mesh SkinEye(string name, Mesh eye, Matrix4x4 toPainted, Mesh painted)
        {
            var pv = painted.vertices;
            var pn = painted.normals;
            var pw = painted.boneWeights;
            var ev = eye.vertices;
            var verts = new Vector3[ev.Length];
            var normals = new Vector3[ev.Length];
            var weights = new BoneWeight[ev.Length];
            var worst = 0f;
            for (var i = 0; i < ev.Length; i++)
            {
                var p = toPainted.MultiplyPoint3x4(ev[i]);
                var best = -1;
                var bestD = float.MaxValue;
                for (var j = 0; j < pv.Length; j++)
                {
                    var d = (pv[j] - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = j; }
                }
                worst = Mathf.Max(worst, Mathf.Sqrt(bestD));
                verts[i] = pv[best];
                normals[i] = pn.Length > 0 ? pn[best] : Vector3.forward;
                weights[i] = pw[best];
            }
            // the two meshes are one surface: anything further than a millimetre means they no longer match
            if (worst > 0.001f * Mathf.Max(1f, painted.bounds.size.magnitude))
            {
                Debug.LogError($"[ElecMole] {name}: MoleEyeballs.fbx does not match MoleAlien.fbx (off by {worst:F4}); re-run tools/blender/make_eyeballs.py");
                return null;
            }
            var mesh = new Mesh { name = name + "Skinned" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = eye.uv;
            mesh.triangles = eye.triangles;
            mesh.boneWeights = weights;
            mesh.bindposes = painted.bindposes;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();

            var path = $"{CharacterDir}/MoleAlien/{name}Skinned.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);   // keep the asset (and its GUID)
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static Material EyeMaterial()
        {
            if (AssetImporter.GetAtPath(EyeTexture) is TextureImporter importer
                && (importer.wrapMode != TextureWrapMode.Clamp || importer.maxTextureSize != 256))
            {
                importer.wrapMode = TextureWrapMode.Clamp;   // the iris slides; the edges are plain eyeball
                importer.maxTextureSize = 256;
                importer.SaveAndReimport();
            }
            var material = Mat("MoleEye", Color.white, tex: AssetDatabase.LoadAssetAtPath<Texture2D>(EyeTexture));
            material.SetFloat("_Smoothness", 0.75f);   // a wet glint on the eyeball
            return material;
        }
    }
}
