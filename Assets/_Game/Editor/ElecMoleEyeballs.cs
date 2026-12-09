using System.Collections.Generic;
using System.Linq;
using CoOpHorror.Player;
using UnityEditor;
using UnityEngine;

namespace CoOpHorror.Editor
{
    // Round, rolling eyes for the player mole. MoleEyeballs.fbx (tools/blender/make_eyeballs.py) holds, per eye:
    // - MoleSocketL/R: the model's painted eye patch with its rim exactly where it joins the face and its inside
    //   pressed back into the head, all on one skin texel. Here each socket takes the bone weights of the
    //   MoleEyes vertices it came from and becomes a skinned mesh of the model, drawn as skin (the player's
    //   colour), so the face has no hole and no seam from any side: the MoleEyes renderer now draws the left
    //   socket, a new MoleSocketR the right one.
    // - MoleEyeL/R: a white eyeball sphere with a black pupil, its origin at its centre. It goes under a pivot on
    //   the Spine bone (the eye patch is skinned to Spine) in the model's own frame, so MoleEyeballs.cs can roll
    //   and grow it. A sphere turning in place never changes where it meets the socket.
    // Socket meshes are saved as assets next to the model.
    public static partial class ElecMolePrototypeSetup
    {
        private const string EyeballsFbx = CharacterDir + "/MoleAlien/MoleEyeballs.fbx";
        private const string EyeTexture = CharacterDir + "/MoleAlien/MoleEyeWhite.png";

        private static void AttachEyeballs(GameObject root, GameObject model, List<Renderer> skin, List<Renderer> details)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(EyeballsFbx);
            SkinnedMeshRenderer painted = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name == "MoleEyes") painted = r;
            var spine = Bones(model, "Spine");
            if (source == null || painted == null || painted.sharedMesh == null || spine.Length == 0)
            {
                Debug.LogWarning("[ElecMole] MoleEyeballs.fbx, the MoleEyes mesh or the Spine bone is missing: the eyes stay painted on");
                return;
            }
            if (painted.sharedMesh.name.StartsWith("MoleSocket"))
            {
                Debug.LogWarning("[ElecMole] eyes: the model already has the separate eyes");
                return;
            }

            // the sockets: the body's skin, drawn from both sides (a steep pocket wall seen from above or below
            // shows its back), so the pocket never shows a hole
            var skinMaterial = Mat("Char_MoleSocket", Color.white, tex: AssetDatabase.LoadAssetAtPath<Texture2D>($"{CharacterDir}/MoleAlien/MoleAlien_Albedo.png"));
            skinMaterial.SetFloat("_Smoothness", 0.12f);
            skinMaterial.SetFloat("_Cull", 0f);
            skinMaterial.doubleSidedGI = true;
            EditorUtility.SetDirty(skinMaterial);
            var eyeMaterial = EyeMaterial();
            var paintedMesh = painted.sharedMesh;
            var instance = (GameObject)Object.Instantiate(source, model.transform, false);
            try
            {
                // sockets: skinned like the painted patch, drawn as skin
                foreach (var name in new[] { "MoleSocketL", "MoleSocketR" })
                {
                    var node = instance.transform.Find(name);
                    var filter = node != null ? node.GetComponent<MeshFilter>() : null;
                    if (filter == null || filter.sharedMesh == null) { Debug.LogWarning("[ElecMole] MoleEyeballs.fbx has no " + name); return; }
                    var mesh = SkinSocket(name, filter.sharedMesh, painted.transform.worldToLocalMatrix * node.localToWorldMatrix, paintedMesh);
                    if (mesh == null) return;
                    SkinnedMeshRenderer target;
                    if (name == "MoleSocketL") target = painted;   // the painted patch's renderer draws the left socket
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
                    }
                    target.sharedMesh = mesh;
                    target.localBounds = painted.localBounds;
                    target.sharedMaterial = skinMaterial;
                    details.Remove(target);
                    if (!skin.Contains(target)) skin.Add(target);   // the player's colour, like the face around it
                }

                FirmEyeSurroundings(model, painted);

                // eyeballs: on pivots at their centres, carried by the bones exactly as their sockets' rims are
                // skinned (the rim's mean bone weights), in the model's own frame
                var eyes = root.GetComponent<MoleEyeballs>();
                if (eyes == null) eyes = root.AddComponent<MoleEyeballs>();
                SkinnedMeshRenderer rightSocket = null;
                foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.name == "MoleSocketR") rightSocket = r;
                eyes.LeftSkin = RimSkin(painted);
                eyes.RightSkin = rightSocket != null ? RimSkin(rightSocket) : eyes.LeftSkin;
                var toMesh = painted.transform.worldToLocalMatrix;   // mesh space = the renderer's space at rest
                eyes.RestRotation = Quaternion.Inverse(painted.transform.rotation) * model.transform.rotation;
                foreach (var name in new[] { "MoleEyeL", "MoleEyeR" })
                {
                    var eye = instance.transform.Find(name);
                    if (eye == null) { Debug.LogWarning("[ElecMole] MoleEyeballs.fbx has no " + name); return; }
                    var pivot = new GameObject(name.Replace("MoleEye", "EyePivot")).transform;
                    pivot.SetPositionAndRotation(eye.position, model.transform.rotation);
                    pivot.SetParent(model.transform, true);
                    eye.SetParent(pivot, true);
                    if (name == "MoleEyeL") eyes.LeftCentre = toMesh.MultiplyPoint3x4(eye.position);
                    else eyes.RightCentre = toMesh.MultiplyPoint3x4(eye.position);
                    var renderer = eye.GetComponent<Renderer>();
                    renderer.sharedMaterial = eyeMaterial;
                    details.Add(renderer);
                    if (name == "MoleEyeL") eyes.LeftEye = pivot; else eyes.RightEye = pivot;
                }

                // lids: skin half shells just over each ball, pivoting at its centre in the model's frame
                var skinUv = painted.sharedMesh.uv.Length > 0 ? painted.sharedMesh.uv[0] : Vector2.zero;
                var radius = eyes.LeftEye.GetComponentInChildren<Renderer>().bounds.extents.x * LidOver;
                var upMesh = LidMesh("MoleLidUp", radius, 1f, skinUv);
                var downMesh = LidMesh("MoleLidDown", radius, -1f, skinUv);
                Transform Lid(string name, Transform eye, Mesh mesh)
                {
                    var lid = new GameObject(name).transform;
                    lid.SetPositionAndRotation(eye.position, model.transform.rotation);
                    lid.SetParent(model.transform, true);
                    lid.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = lid.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterial = skinMaterial;
                    r.receiveShadows = false;   // like the sockets: no black from the head's own shadow
                    if (!skin.Contains(r)) skin.Add(r);   // the player's colour
                    return lid;
                }
                eyes.LeftLidUp = Lid("EyeLidUpL", eyes.LeftEye, upMesh);
                eyes.LeftLidDown = Lid("EyeLidDownL", eyes.LeftEye, downMesh);
                eyes.RightLidUp = Lid("EyeLidUpR", eyes.RightEye, upMesh);
                eyes.RightLidDown = Lid("EyeLidDownR", eyes.RightEye, downMesh);
                eyes.Apply(Vector2.zero, 1f);   // lids folded open, as at rest
            }
            finally { Object.DestroyImmediate(instance); }
        }

        private const float LidOver = 1.035f;   // lid radius over the eyeball's: just clear of it, no flicker

        // Half a sphere shell (upper: y >= 0, lower: y <= 0) around the origin, in the model's frame, every UV on
        // one skin texel. Drawn from both sides, so its inside shows skin too. Saved next to the model.
        private static Mesh LidMesh(string name, float radius, float side, Vector2 uv)
        {
            const int around = 40, rings = 10;
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var tris = new List<int>();
            for (var j = 0; j <= rings; j++)
            {
                var lat = j / (float)rings * Mathf.PI * 0.5f;
                for (var i = 0; i <= around; i++)
                {
                    var lon = i / (float)around * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), side * Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    verts.Add(n * radius);
                    normals.Add(n);
                }
            }
            for (var j = 0; j < rings; j++)
                for (var i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    if (side > 0f) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                    else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                }
            var path = $"{CharacterDir}/MoleAlien/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var created = mesh == null;
            if (created) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, Enumerable.Repeat(uv, verts.Count).ToList());
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // The bones a socket's rim follows, with their mean weight over the rim (the rim vertices sit on the face;
        // the deep middle only rides along), so an eyeball moves with its socket's opening in every pose.
        private static MoleEyeballs.Skin RimSkin(SkinnedMeshRenderer socket)
        {
            var mesh = socket.sharedMesh;
            var sum = new float[socket.bones.Length];
            var w = mesh.boneWeights;
            var spine = System.Array.FindIndex(socket.bones, b => b != null && b.name == "Spine");
            var rim = 0;
            foreach (var x in w)
            {
                if (x.boneIndex0 == spine && x.weight0 >= 0.9999f && x.weight1 <= 0f) continue;   // the deep middle
                sum[x.boneIndex0] += x.weight0; sum[x.boneIndex1] += x.weight1;
                sum[x.boneIndex2] += x.weight2; sum[x.boneIndex3] += x.weight3;
                rim++;
            }
            if (rim == 0) sum[Mathf.Max(0, spine)] = 1f;
            var total = 0f;
            foreach (var s in sum) total += s;
            var bones = new List<Transform>();
            var binds = new List<Matrix4x4>();
            var weights = new List<float>();
            for (var i = 0; i < sum.Length; i++)
            {
                if (sum[i] / total < 0.01f) continue;
                bones.Add(socket.bones[i]);
                binds.Add(mesh.bindposes[i]);
                weights.Add(sum[i] / total);
            }
            var kept = 0f;
            foreach (var x in weights) kept += x;
            for (var i = 0; i < weights.Count; i++) weights[i] /= kept;
            Debug.Log($"[ElecMole] {socket.name} eye follows " + string.Join(", ", bones.Select((b, i) => $"{b.name} {weights[i]:F2}")));
            return new MoleEyeballs.Skin { Bones = bones.ToArray(), Bindposes = binds.ToArray(), Weights = weights.ToArray() };
        }

        // The socket's own vertices (in the painted patch's mesh space) and skin UVs, shaded like the face it fills.
        // Bone weights here are provisional: FirmEyeSurroundings gives the rim the face's own weights.
        private static Mesh SkinSocket(string name, Mesh socket, Matrix4x4 toPainted, Mesh painted)
        {
            var pv = painted.vertices;
            var pw = painted.boneWeights;
            var pn = painted.normals;
            var sv = socket.vertices;
            var sn = socket.normals;
            var verts = new Vector3[sv.Length];
            var normals = new Vector3[sv.Length];
            var weights = new BoneWeight[sv.Length];
            var rimMiss = 0f;
            for (var i = 0; i < sv.Length; i++)
            {
                var p = toPainted.MultiplyPoint3x4(sv[i]);
                var best = 0;
                var bestD = float.MaxValue;
                for (var j = 0; j < pv.Length; j++)
                {
                    var d = (pv[j] - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = j; }
                }
                verts[i] = p;
                // shaded like the face it was cut from (the nearest painted vertex's normal), so the skin pocket
                // reads as plain lit skin from every side, never as a dark hole
                normals[i] = pn.Length > 0 ? pn[best] : toPainted.MultiplyVector(sn[i]).normalized;
                weights[i] = pw[best];
                // a vertex within a millimetre of the patch is a rim vertex: snap it exactly onto the patch
                if (bestD < 1e-6f) verts[i] = pv[best];
                else rimMiss = Mathf.Max(rimMiss, Mathf.Sqrt(bestD));
            }
            Debug.Log($"[ElecMole] {name}: {sv.Length} vertices, up to {rimMiss:F3} m from the old painted eye");
            var mesh = new Mesh { name = name + "Skinned" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = socket.uv;
            mesh.triangles = socket.triangles;
            mesh.boneWeights = weights;
            mesh.bindposes = painted.bindposes;
            mesh.RecalculateBounds();

            var path = $"{CharacterDir}/MoleAlien/{name}Skinned.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            // keep the asset (and its GUID); cleared first, as copying over it kept its old, longer vertex list
            existing.Clear();
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.uv = mesh.uv;
            existing.triangles = mesh.triangles;
            existing.boneWeights = mesh.boneWeights;
            existing.bindposes = mesh.bindposes;
            existing.RecalculateBounds();
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        // The eyeballs ride rigidly on Spine, so their sockets and the face right around them must too: the painted
        // patch and the skin by it carried a little arm weight, and when the arms came up (crouching) the
        // sockets stretched upwards and showed above the balls. Body: arm weight turns into
        // Spine weight near the sockets (all of it on their rim, fading out over a few centimetres); the sockets
        // then take the face's weights.
        private static readonly string[] ArmBones = { "ArmL1", "ArmL2", "ArmR1", "ArmR2" };

        // The model's automatic weights hang the whole side of the body, from the hips to above the eyes, on the arm
        // bones, so every arm pose pulled the head's sides in or out and the head looked cinched at the eyes. Only
        // the arm itself follows the arm bones: a body vertex keeps arm weight only inside the arm's tube (within
        // ArmRadius of the line from the shoulder out through the arm) and past the shoulder; the rest goes to Spine.
        // A cap, not a scale, so building the prefabs again changes nothing more.
        private const float ArmRadius = 0.15f, ArmBlend = 0.06f, ShoulderIn = 0.03f, ShoulderOut = 0.05f;

        private static void KeepArmsOffTheBody(Mesh bodyMesh, Transform[] bones, bool[] arm, int spineIndex, BoneWeight[] weights)
        {
            var binds = bodyMesh.bindposes;
            Vector3 At(string name)
            {
                var i = System.Array.FindIndex(bones, b => b != null && b.name == name);
                return i < 0 ? Vector3.zero : binds[i].inverse.MultiplyPoint3x4(Vector3.zero);
            }
            var arms = new[] { (At("ArmL1"), At("ArmL2")), (At("ArmR1"), At("ArmR2")) };
            var verts = bodyMesh.vertices;
            var capped = 0;
            for (var i = 0; i < verts.Length; i++)
            {
                var keep = 0f;
                foreach (var (shoulder, elbow) in arms)
                {
                    var dir = (elbow - shoulder).normalized;
                    var rel = verts[i] - shoulder;
                    var along = Vector3.Dot(rel, dir);
                    var off = (rel - along * dir).magnitude;
                    // above the arm the shoulder starts further out: the skin over the joint would otherwise swing
                    // out into a point as the arm drops (it sits above the pivot)
                    var over = Mathf.Clamp01(Vector3.Dot(rel - along * dir, Vector3.forward) / ArmRadius);   // the model's up is +Z
                    var k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-ShoulderIn + over * 0.06f, ShoulderOut + over * 0.08f, along))
                            * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ArmRadius, ArmRadius + ArmBlend, off)));
                    keep = Mathf.Max(keep, k);
                }
                if (Cap(ref weights[i], arm, keep, spineIndex)) capped++;
            }
            Debug.Log($"[ElecMole] MoleAlien: {capped} body vertices taken off the arm bones");
        }

        // Caps the weight a vertex gives to the bones marked in `group` at `keep`, moving the rest to bone `to`.
        // False when the vertex already gives them no more than that.
        private static bool Cap(ref BoneWeight w, bool[] group, float keep, int to)
        {
            var groupTotal = (group[w.boneIndex0] ? w.weight0 : 0f) + (group[w.boneIndex1] ? w.weight1 : 0f)
                             + (group[w.boneIndex2] ? w.weight2 : 0f) + (group[w.boneIndex3] ? w.weight3 : 0f);
            if (groupTotal <= keep + 1e-4f) return false;
            var s = groupTotal > 0f ? keep / groupTotal : 0f;
            var pairs = new List<(int bone, float w)>();
            void Take(int b, float x) { if (x > 0f) pairs.Add((b, group[b] ? x * s : x)); }
            Take(w.boneIndex0, w.weight0); Take(w.boneIndex1, w.weight1); Take(w.boneIndex2, w.weight2); Take(w.boneIndex3, w.weight3);
            var moved = groupTotal - keep;
            var at = pairs.FindIndex(x => x.bone == to);
            if (at >= 0) pairs[at] = (to, pairs[at].w + moved); else pairs.Add((to, moved));
            pairs.RemoveAll(x => x.w <= 1e-4f);
            pairs.Sort((a, b) => b.w.CompareTo(a.w));
            var total = 0f;
            for (var k = 0; k < pairs.Count && k < 4; k++) total += pairs[k].w;
            var n = new BoneWeight();
            for (var k = 0; k < pairs.Count && k < 4; k++)
            {
                var x = pairs[k].w / total;
                switch (k)
                {
                    case 0: n.boneIndex0 = pairs[k].bone; n.weight0 = x; break;
                    case 1: n.boneIndex1 = pairs[k].bone; n.weight1 = x; break;
                    case 2: n.boneIndex2 = pairs[k].bone; n.weight2 = x; break;
                    default: n.boneIndex3 = pairs[k].bone; n.weight3 = x; break;
                }
            }
            w = n;
            return true;
        }

        // The automatic weights also hang the round bottom of the body, up to the back and the belly, on the leg
        // bones, so a running stride swung the bottom in and out and the back looked kicked in. The legs keep weight
        // only below their hip joints (fading in over LegBlend) and close round the leg itself (within LegRadius of
        // it, seen from above); everything else follows the Hips.
        private const float LegAbove = 0.0f, LegBlend = 0.07f, LegRadius = 0.1f, LegRadiusBlend = 0.05f;
        private static readonly string[] LegBones = { "LegL", "FootL", "LegR", "FootR" };

        private static void KeepLegsOffTheBody(Mesh bodyMesh, Transform[] bones, BoneWeight[] weights)
        {
            var hips = System.Array.FindIndex(bones, b => b != null && b.name == "Hips");
            var legL = System.Array.FindIndex(bones, b => b != null && b.name == "LegL");
            var legR = System.Array.FindIndex(bones, b => b != null && b.name == "LegR");
            if (hips < 0 || legL < 0 || legR < 0) return;
            var leg = new bool[bones.Length];
            for (var i = 0; i < bones.Length; i++) leg[i] = bones[i] != null && System.Array.IndexOf(LegBones, bones[i].name) >= 0;
            var binds = bodyMesh.bindposes;
            var hipL = binds[legL].inverse.MultiplyPoint3x4(Vector3.zero);
            var hipR = binds[legR].inverse.MultiplyPoint3x4(Vector3.zero);
            var hipZ = Mathf.Max(hipL.z, hipR.z);   // up is +Z
            var footL = System.Array.FindIndex(bones, b => b != null && b.name == "FootL");
            var ankleZ = footL >= 0 ? binds[footL].inverse.MultiplyPoint3x4(Vector3.zero).z : hipZ - 0.1f;
            var verts = bodyMesh.vertices;
            var capped = 0;
            for (var i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                var off = Mathf.Min(new Vector2(v.x - hipL.x, v.y - hipL.y).magnitude, new Vector2(v.x - hipR.x, v.y - hipR.y).magnitude);
                var keep = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hipZ - LegBlend, hipZ + LegAbove, v.z)))
                           * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LegRadius, LegRadius + LegRadiusBlend, off)));
                if (v.z < ankleZ + 0.02f) keep = 1f;   // the feet reach forward out of the leg's circle: leave them be
                if (Cap(ref weights[i], leg, keep, hips)) capped++;
            }
            Debug.Log($"[ElecMole] MoleAlien: {capped} body vertices taken off the leg bones");
        }

        private static void FirmEyeSurroundings(GameObject model, SkinnedMeshRenderer leftSocket)
        {
            SkinnedMeshRenderer body = null, rightSocket = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "MoleAlien") body = r;
                if (r.name == "MoleSocketR") rightSocket = r;
            }
            if (body == null || rightSocket == null) return;
            var rim = new List<Vector3>();   // in the body's space
            foreach (var socket in new[] { leftSocket, rightSocket })
            {
                var spine = System.Array.FindIndex(socket.bones, b => b != null && b.name == "Spine");
                var mesh = socket.sharedMesh;
                var w = mesh.boneWeights;
                for (var i = 0; i < w.Length; i++) w[i] = new BoneWeight { boneIndex0 = spine, weight0 = 1f };
                mesh.boneWeights = w;
                EditorUtility.SetDirty(mesh);
                var toBody = body.transform.worldToLocalMatrix * socket.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) rim.Add(toBody.MultiplyPoint3x4(v));
            }

            var bodyMesh = body.sharedMesh;
            var bodyNormals = bodyMesh.normals;
            var bones = body.bones;
            var spineIndex = System.Array.FindIndex(bones, b => b != null && b.name == "Spine");
            if (spineIndex < 0) return;
            var arm = new bool[bones.Length];
            for (var i = 0; i < bones.Length; i++) arm[i] = bones[i] != null && System.Array.IndexOf(ArmBones, bones[i].name) >= 0;
            var verts = bodyMesh.vertices;
            var weights = bodyMesh.boneWeights;
            KeepArmsOffTheBody(bodyMesh, bones, arm, spineIndex, weights);
            KeepLegsOffTheBody(bodyMesh, bones, weights);
            var changed = 0;
            for (var i = 0; i < verts.Length; i++)
            {
                var d = float.MaxValue;
                foreach (var p in rim) d = Mathf.Min(d, (p - verts[i]).sqrMagnitude);
                d = Mathf.Sqrt(d);
                var firm = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.01f, 0.07f, d));
                if (firm <= 0f) continue;
                var pairs = new List<(int bone, float w)>();
                var w = weights[i];
                void Take(int b, float x) { if (x > 0f) pairs.Add((b, x)); }
                Take(w.boneIndex0, w.weight0); Take(w.boneIndex1, w.weight1); Take(w.boneIndex2, w.weight2); Take(w.boneIndex3, w.weight3);
                var moved = 0f;
                for (var k = 0; k < pairs.Count; k++)
                    if (arm[pairs[k].bone]) { moved += pairs[k].w * firm; pairs[k] = (pairs[k].bone, pairs[k].w * (1f - firm)); }
                if (moved <= 0f) continue;
                var s = pairs.FindIndex(x => x.bone == spineIndex);
                if (s >= 0) pairs[s] = (spineIndex, pairs[s].w + moved); else pairs.Add((spineIndex, moved));
                pairs.RemoveAll(x => x.w <= 1e-4f);
                pairs.Sort((a, b) => b.w.CompareTo(a.w));
                var total = 0f;
                for (var k = 0; k < pairs.Count && k < 4; k++) total += pairs[k].w;
                var n = new BoneWeight();
                for (var k = 0; k < pairs.Count && k < 4; k++)
                {
                    var x = pairs[k].w / total;
                    switch (k)
                    {
                        case 0: n.boneIndex0 = pairs[k].bone; n.weight0 = x; break;
                        case 1: n.boneIndex1 = pairs[k].bone; n.weight1 = x; break;
                        case 2: n.boneIndex2 = pairs[k].bone; n.weight2 = x; break;
                        default: n.boneIndex3 = pairs[k].bone; n.weight3 = x; break;
                    }
                }
                weights[i] = n;
                changed++;
            }
            bodyMesh.boneWeights = weights;
            EditorUtility.SetDirty(bodyMesh);

            // Each socket rim vertex now takes the (firmed) weights of the face vertex it sits on, so the socket's rim
            // moves exactly with the face's edge around it in every pose and no crack opens between them.
            foreach (var socket in new[] { leftSocket, rightSocket })
            {
                var remap = new int[bones.Length];
                for (var b = 0; b < bones.Length; b++)
                    remap[b] = System.Array.FindIndex(socket.bones, x => x != null && bones[b] != null && x.name == bones[b].name);
                var mesh = socket.sharedMesh;
                var sv = mesh.vertices;
                var sw = new BoneWeight[sv.Length];
                var sn = mesh.normals;
                var toBody = body.transform.worldToLocalMatrix * socket.transform.localToWorldMatrix;
                var toBodyInv = toBody.inverse;
                for (var i = 0; i < sv.Length; i++)
                {
                    var p = toBody.MultiplyPoint3x4(sv[i]);
                    var best = 0;
                    var bestD = float.MaxValue;
                    for (var j = 0; j < verts.Length; j++)
                    {
                        var d = (verts[j] - p).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = j; }
                    }
                    // a rim vertex sits on a face vertex and takes its weights; the inside (deep in the head, nearer
                    // the nose or mouth than to anything it should follow) rides on Spine with the eyeball
                    if (bestD > 1e-6f) { sw[i] = new BoneWeight { boneIndex0 = System.Array.IndexOf(socket.bones, System.Array.Find(socket.bones, b => b != null && b.name == "Spine")), weight0 = 1f }; continue; }
                    var w = weights[best];
                    w.boneIndex0 = Mathf.Max(0, remap[w.boneIndex0]); w.boneIndex1 = Mathf.Max(0, remap[w.boneIndex1]);
                    w.boneIndex2 = Mathf.Max(0, remap[w.boneIndex2]); w.boneIndex3 = Mathf.Max(0, remap[w.boneIndex3]);
                    sw[i] = w;
                    // and the face's own normal there, so the face shades on into the socket without a line
                    sn[i] = (toBodyInv.MultiplyVector(bodyNormals[best])).normalized;
                }
                mesh.boneWeights = sw;
                mesh.normals = sn;
                EditorUtility.SetDirty(mesh);
                // the pocket sits inside the head: the head's own shadow would make it a black hole
                socket.receiveShadows = false;
            }
            Debug.Log($"[ElecMole] eyes: {changed} face vertices around the sockets no longer follow the arms");
        }

        private static Material EyeMaterial()
        {
            if (AssetImporter.GetAtPath(EyeTexture) is TextureImporter importer
                && (importer.wrapModeV != TextureWrapMode.Clamp || importer.maxTextureSize != 256))
            {
                importer.wrapModeU = TextureWrapMode.Repeat;   // around the sphere
                importer.wrapModeV = TextureWrapMode.Clamp;    // pole to pole
                importer.maxTextureSize = 256;
                importer.SaveAndReimport();
            }
            var material = Mat("MoleEyeWhite", Color.white, tex: AssetDatabase.LoadAssetAtPath<Texture2D>(EyeTexture));
            material.SetFloat("_Smoothness", 0.55f);   // a wet glint
            // lit up by MoleEyeballs (torch on, drinking power): the white glows, the pupil (dark in the map) stays dark
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(EyeTexture));
            material.SetColor("_EmissionColor", new Color(0.02f, 0.02f, 0.02f));   // not black: URP would switch emission off (as the lamp glow materials)
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
