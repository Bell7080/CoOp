using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // The Tab map is a handheld pad the player lifts up in both paws (2026-12-24, 우성: "it pops onto the screen;
    // make it look like the player holds up a pad"). The pad and paws (modelled in tools/blender/make_map_pad.py) sit in a small space of
    // their own far below the level, drawn by their own camera into a texture with a clear background, and that
    // texture is laid over the screen. So walls never cut into it, it never touches the level, and the body's
    // size or eye height does not move it. Holding Tab swings it up from below; letting go lowers it again. It
    // bobs with walking, lags a little behind turning, and breathes when still.
    // Nothing here is solid: no colliders (only drawn, never part of the level).
    public sealed partial class PlayerMapView
    {
        private static readonly Vector3 PadOrigin = new(0f, -6000f, 0f);   // the pad's own space

        // the pad (metres, as tools/blender/make_map_pad.py models it): the 4:3 glass sits in a well a little above
        // the middle, behind the front of the case
        private const float GlassWidth = 0.216f, GlassHeight = 0.162f, GlassUp = 0.018f, GlassZ = -0.011f;
        private const float RaiseTime = 0.2f, LowerTime = 0.15f;

        // where it sits in front of the eye, held and lowered (the pad camera looks down +Z)
        private static readonly Vector3 HeldAt = new(0f, -0.05f, 0.3f);
        private static readonly Vector3 HeldTurn = new(16f, 0f, -1.5f);
        private static readonly Vector3 DownAt = new(0.03f, -0.4f, 0.25f);
        private static readonly Vector3 DownTurn = new(72f, -10f, 8f);

        private Camera padCamera;
        private RenderTexture padTexture;
        private RawImage padImage;
        private Transform pad;
        private Material ledMaterial;
        private readonly System.Collections.Generic.List<Material> pawMaterials = new();
        private readonly System.Collections.Generic.List<Material> glowMaterials = new();
        private Transform glass;

        private float raise;                 // 0 down (hidden) .. 1 held up
        private Vector2 sway, swayVelocity;  // lag behind turning
        private float bobPhase, bobAmount;
        private Vector3 lastFeet;
        private float lastYaw, lastPitch;
        private bool hasLast;

        private void BuildPad()
        {
            var shade = Resources.Load<Shader>("MapPadShade");

            var camGo = new GameObject("PlayerMapPadCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = PadOrigin;
            camGo.transform.rotation = Quaternion.identity;
            padCamera = camGo.AddComponent<Camera>();
            padCamera.clearFlags = CameraClearFlags.SolidColor;
            padCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            padCamera.cullingMask = 1 << MapLayer;
            padCamera.nearClipPlane = 0.02f;
            padCamera.farClipPlane = 2f;
            padCamera.fieldOfView = 75f;
            padCamera.depth = -49f;
            padCamera.allowHDR = false;
            var data = padCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresColorTexture = false;
            data.requiresDepthTexture = false;
            // the plain renderer (no PS1 screen pass, no SSAO), as the CCTV feeds use
            if (UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.rendererDataList.Length > CctvView.CctvRendererIndex)
                data.SetRenderer(CctvView.CctvRendererIndex);

            pad = new GameObject("Pad").transform;
            pad.SetParent(camGo.transform, false);
            pad.gameObject.layer = MapLayer;

            // the case, both paws (the left one the right one mirrored) and the lamp, from MapPad.bytes
            var meshes = LoadPadMeshes();
            Material Paint(Color color, float gloss, float emit = 0f)
            {
                var m = new Material(shade);
                m.SetColor("_Color", color);
                m.SetFloat("_Gloss", gloss);
                m.SetFloat("_Emit", emit);
                glowMaterials.Add(m);
                return m;
            }
            if (meshes.TryGetValue("Pad", out var caseMesh)) Part("Case", caseMesh, Paint(Color.white, 0.4f), Vector3.zero);
            if (meshes.TryGetValue("Paw", out var pawMesh))
                foreach (var side in new[] { 1f, -1f })
                {
                    var skin = Paint(Color.white, 0.12f);
                    skin.SetColor("_Tint", new Color(0.3f, 0.78f, 0.68f));
                    pawMaterials.Add(skin);
                    Part(side > 0f ? "PawRight" : "PawLeft", pawMesh, skin, Vector3.zero).localScale = new Vector3(side, 1f, 1f);
                }
            ledMaterial = Paint(Color.white, 0.8f, 1.5f);
            if (meshes.TryGetValue("Lamp", out var lampMesh)) Part("Lamp", lampMesh, ledMaterial, Vector3.zero);

            // the glass: the map texture through the camcorder screen shader
            var screenGo = new GameObject("Glass", typeof(MeshFilter), typeof(MeshRenderer));
            screenGo.layer = MapLayer;
            glass = screenGo.transform;
            glass.SetParent(pad, false);
            glass.localPosition = new Vector3(0f, GlassUp, GlassZ);
            glass.localScale = new Vector3(GlassWidth, GlassHeight, 1f);
            screenGo.GetComponent<MeshFilter>().sharedMesh = Quad();
            var screenRenderer = screenGo.GetComponent<MeshRenderer>();
            Quiet(screenRenderer);
            var camcorder = Resources.Load<Shader>("MapCamcorder");
            var screenMat = new Material(camcorder != null ? camcorder : Shader.Find("Unlit/Texture")) { mainTexture = texture };
            screenMat.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            screenMat.SetFloat("_Lines", 220f);
            screenMat.SetFloat("_Sheen", 1f);   // a glass reflection over the picture
            screenMat.SetFloat("_TexScale", Sharp);
            screenRenderer.sharedMaterial = screenMat;

            padTexture = null;
            ResizePad(Screen.width, Screen.height);

            // laid over the whole screen
            var go = new GameObject("PlayerMapMonitor", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var shown = new GameObject("Pad", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)shown.transform;
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            padImage = shown.GetComponent<RawImage>();
            padImage.texture = padTexture;
            padImage.raycastTarget = false;

            PosePad(0f, Vector2.zero, Vector2.zero);
        }

        private void ResizePad(int width, int height)
        {
            width = Mathf.Max(64, width);
            height = Mathf.Max(64, height);
            if (padTexture != null && padTexture.width == width && padTexture.height == height) return;
            if (padTexture != null) { padCamera.targetTexture = null; padTexture.Release(); Destroy(padTexture); }
            padTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "PlayerMapPad", antiAliasing = 4 };
            padCamera.targetTexture = padTexture;
            if (padImage != null) padImage.texture = padTexture;
        }

        // Moves the pad towards held (open) or down, and lays the motion of the body on top.
        private void UpdatePad(bool held, Vector3 feet, float yaw, float pitch, float fov)
        {
            var dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            raise = Mathf.MoveTowards(raise, held ? 1f : 0f, dt / (held ? RaiseTime : LowerTime));

            // turning: the pad lags behind, then springs back
            if (!hasLast) { lastYaw = yaw; lastPitch = pitch; lastFeet = feet; hasLast = true; }
            var turn = new Vector2(Mathf.DeltaAngle(lastYaw, yaw), Mathf.DeltaAngle(lastPitch, pitch));
            lastYaw = yaw;
            lastPitch = pitch;
            var push = Vector2.ClampMagnitude(-turn * 0.0018f, 0.03f);
            sway = Vector2.SmoothDamp(sway + push, Vector2.zero, ref swayVelocity, 0.12f, Mathf.Infinity, dt);

            // walking: a step bob that grows with speed
            var moved = feet - lastFeet;
            lastFeet = feet;
            moved.y = 0f;
            var speed = moved.magnitude / dt;
            if (speed > 20f) speed = 0f;   // a teleport, not a step
            bobAmount = Mathf.MoveTowards(bobAmount, Mathf.Clamp01(speed / 4f), dt * 3f);
            bobPhase += dt * Mathf.Lerp(1.4f, 9f, bobAmount);
            var bob = new Vector2(Mathf.Cos(bobPhase) * 0.007f, -Mathf.Abs(Mathf.Sin(bobPhase)) * 0.009f) * bobAmount
                + new Vector2(0f, Mathf.Sin(Time.unscaledTime * 1.3f) * 0.0018f);

            if (padCamera != null) padCamera.fieldOfView = fov;
            PosePad(raise, sway, bob);
        }

        private void PosePad(float t, Vector2 lag, Vector2 bob)
        {
            if (pad == null) return;
            var e = t * t * (3f - 2f * t);
            var overshoot = Mathf.Sin(t * Mathf.PI) * 0.01f;   // a small lift as it comes up
            pad.localPosition = Vector3.LerpUnclamped(DownAt, HeldAt, e) + new Vector3(lag.x + bob.x, lag.y + bob.y + overshoot, 0f);
            pad.localRotation = Quaternion.Euler(Vector3.LerpUnclamped(DownTurn, HeldTurn, e)
                + new Vector3(-lag.y * 260f + bob.y * 120f, lag.x * 180f, -lag.x * 120f + bob.x * 90f));
            if (glass != null)
                foreach (var m in glowMaterials) m.SetVector("_GlowPos", glass.position);
        }

        // The paws are the player's own colour (PlayerAvatarVisual's skin, the same as the nose).
        private void TintPaws()
        {
            var health = PlayerHealth.Local;
            var visual = health != null ? health.GetComponentInChildren<PlayerAvatarVisual>() : null;
            if (visual == null) return;
            var color = visual.NoseColor;
            color.a = 1f;
            foreach (var m in pawMaterials) m.SetColor("_Tint", color);
        }

        private void SetLed(Color color)
        {
            if (ledMaterial == null) return;
            ledMaterial.SetColor("_Color", color);
            ledMaterial.SetFloat("_Emit", color.a > 0.5f ? 1.6f : 0.15f);
        }

        // ---------- meshes (drawn only: no colliders) ----------

        private Transform Part(string name, Mesh mesh, Material material, Vector3 at)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = MapLayer;
            go.transform.SetParent(pad, false);
            go.transform.localPosition = at;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            Quiet(r);
            return go.transform;
        }

        private static void Quiet(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.allowOcclusionWhenDynamic = false;
        }

        private static Mesh Quad()
        {
            var mesh = new Mesh { name = "PadGlass" };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            return mesh;
        }

        // MapPad.bytes (tools/blender/make_map_pad.py): meshes by name, each its vertices (position, normal, colour)
        // and triangles, already in this space's axes.
        private static System.Collections.Generic.Dictionary<string, Mesh> LoadPadMeshes()
        {
            var found = new System.Collections.Generic.Dictionary<string, Mesh>();
            var asset = Resources.Load<TextAsset>("MapPad");
            if (asset == null) { Debug.LogWarning("[PlayerMapView] MapPad.bytes is missing"); return found; }
            using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(asset.bytes));
            var count = reader.ReadInt32();
            for (var m = 0; m < count; m++)
            {
                var name = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                var nv = reader.ReadInt32();
                var positions = new Vector3[nv];
                var normals = new Vector3[nv];
                var colors = new Color[nv];
                for (var v = 0; v < nv; v++)
                {
                    positions[v] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    normals[v] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    colors[v] = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                }
                var nt = reader.ReadInt32();
                var triangles = new int[nt * 3];
                for (var t = 0; t < triangles.Length; t++) triangles[t] = reader.ReadInt32();
                var mesh = new Mesh { name = "MapPad" + name, indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.vertices = positions;
                mesh.normals = normals;
                mesh.colors = colors;
                mesh.triangles = triangles;
                mesh.RecalculateBounds();
                found[name] = mesh;
            }
            return found;
        }
    }
}
