using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // While a creature paces outside the shut ship door (TempMonster.AtShipDoor), its face fills the portholes either side
    // of the door and the CCTV desk's monitor: a small camera in front of the creature, a few pictures a second, shown on
    // discs lying on the glass. Every peer; only looks. The discs lie flat on what is already solid.
    public sealed class ShipFaces : MonoBehaviour
    {
        public const int Size = 128;
        public const float PicturesPerSecond = 8f;

        // On the cabin's side of the glass, facing in (ElecMoleMap: the portholes nearest the door).
        private static readonly (Vector3 at, Vector3 inward)[] Windows =
        {
            (new Vector3(-20.54f, 2.05f, -15f), Vector3.back),
            (new Vector3(-18.98f, 2.05f, -23f), Vector3.forward),
        };

        public static ShipFaces Instance { get; private set; }
        public TempMonster Shown { get; private set; }

        private Camera eye;
        private Light lamp;
        private RenderTexture picture;
        private Material glass;
        private readonly List<GameObject> discs = new();
        private float nextPicture;
        private SkinnedMeshRenderer body;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("ShipFaces").AddComponent<ShipFaces>();
            DontDestroyOnLoad(Instance.gameObject);
        }

        private void LateUpdate()
        {
            TempMonster at = null;
            foreach (var m in TempMonster.All)
                if (m != null && m.IsSpawned && m.AtShipDoor.Value && (at == null || m == Shown)) at = m;
            if (at != Shown)
            {
                Shown = at;
                if (at != null) Build();
                foreach (var d in discs) if (d != null) d.SetActive(at != null);
                if (lamp != null) lamp.enabled = at != null;
            }
            if (at == null || Time.time < nextPicture) return;
            nextPicture = Time.time + 1f / PicturesPerSecond;
            if (body == null || !body.transform.IsChildOf(at.transform)) body = at.GetComponentInChildren<SkinnedMeshRenderer>();
            var face = at.transform.position + Vector3.up * at.EyeHeight;
            if (body != null) face.y = body.bounds.min.y + body.bounds.size.y * 0.6f;
            var ahead = Vector3.Scale(at.transform.forward, new Vector3(1f, 0f, 1f)).normalized;
            // straight on, from beyond whatever it is pressed up against
            const float back = 1.7f;
            var room = SkinnedHitboxes.Cast(face, ahead, back, at.transform, null, out var wall) ? wall.distance : back;
            eye.transform.SetPositionAndRotation(face + ahead * back, Quaternion.LookRotation(-ahead));
            eye.nearClipPlane = Mathf.Max(0.05f, back - room + 0.03f);   // (what it is pressed against is cut away)
            eye.fieldOfView = 46f;
            lamp.transform.position = face + ahead * Mathf.Min(1.1f, room * 0.85f) + Vector3.up * 0.25f;
            lamp.enabled = true;
            eye.Render();
        }

        private void Build()
        {
            if (picture == null)
            {
                picture = new RenderTexture(Size, Size, 16) { name = "ShipFace", filterMode = FilterMode.Point };
                eye = new GameObject("FaceCamera").AddComponent<Camera>();
                eye.transform.SetParent(transform, false);
                eye.enabled = false;
                eye.targetTexture = picture;
                eye.nearClipPlane = 0.05f;
                eye.farClipPlane = 8f;
                eye.clearFlags = CameraClearFlags.SolidColor;
                eye.backgroundColor = Color.black;
                lamp = new GameObject("FaceLamp").AddComponent<Light>();
                lamp.transform.SetParent(transform, false);
                lamp.type = LightType.Point;
                lamp.range = 2.2f;
                lamp.intensity = 1.6f;
                lamp.color = new Color(1f, 0.86f, 0.7f);
                lamp.shadows = LightShadows.None;
                glass = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "ShipFace (runtime)" };
                glass.SetTexture("_BaseMap", picture);
            }
            discs.RemoveAll(d => d == null);
            if (discs.Count > 0) return;
            foreach (var (at, inward) in Windows)
            {
                // where the glass really is
                var from = at + inward * 0.6f;
                var spot = Physics.Raycast(from, -inward, out var hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : at;
                discs.Add(Disc(spot + inward * 0.006f, Quaternion.LookRotation(-inward), new Vector2(0.29f, 0.29f), 20, null));
            }
            var panel = CctvPanel.Instance;
            if (panel != null && panel.Screen != null)
            {
                var b = panel.Screen.bounds;
                var facing = panel.transform.forward;
                // its thin side is the glass: the side the desk faces
                var thin = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
                if (Vector3.Dot(thin, facing) < 0f) thin = -thin;
                var half = new Vector2(b.size.x < b.size.z ? b.extents.z : b.extents.x, b.extents.y);
                discs.Add(Disc(b.center + thin * (Vector3.Scale(b.extents, new Vector3(Mathf.Abs(thin.x), 0f, Mathf.Abs(thin.z))).magnitude + 0.004f),
                    Quaternion.LookRotation(-thin), half * 1.4142f, 4, panel.transform));
            }
        }

        // A flat polygon seen from -Z (4 sides: an upright square).
        private GameObject Disc(Vector3 at, Quaternion facing, Vector2 radius, int sides, Transform parent)
        {
            var verts = new Vector3[sides];
            var uvs = new Vector2[sides];
            var tris = new int[(sides - 2) * 3];
            for (var i = 0; i < sides; i++)
            {
                var a = (i + 0.5f) / sides * 2f * Mathf.PI;
                var p = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                verts[i] = p * radius;
                uvs[i] = new Vector2(0.5f, 0.5f) + p * radius / Mathf.Max(radius.x, radius.y) * (sides == 4 ? 0.7071f : 0.5f);
                if (i >= 2) { tris[(i - 2) * 3] = 0; tris[(i - 2) * 3 + 1] = i - 1; tris[(i - 2) * 3 + 2] = i; }
            }
            var mesh = new Mesh { name = "FaceDisc", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("ShipFace");
            go.transform.SetParent(parent != null ? parent : transform, true);
            go.transform.SetPositionAndRotation(at, facing);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = glass;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (picture != null) picture.Release();
        }
    }
}
