#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace CoOpHorror.Testing
{
    // Development-only tuning of analog screen looks (VHS, CRT, film, pixel palette, camcorder), to pick one
    // to make permanent. Nothing is applied until something is switched on, and no renderer asset is changed:
    // the passes are injected from script into the game camera each frame, after the existing CoOp/PS1Screen pass.
    //   F3 / Shift+F3  presets: off, each look alone, VHS + CRT (keeps every slider value)
    //   F4             strength of the looks that are on: 100% -> 65% -> 35%
    //   F5             tuning panel: switch any looks on together, strength and detail sliders per look,
    //                  reset, and "copy values" (clipboard + console + a JSON file)
    // Values are kept between Play sessions (PlayerPrefs). In the Editor every change is also written to
    // Logs/analog-look-settings.json, so the chosen values can be read back and made permanent.
    public sealed class AnalogLookSampler : MonoBehaviour
    {
        private const string PrefsKey = "CoOp.AnalogLook.v2";

        [Serializable]
        private sealed class Param
        {
            public string Prop, Label;
            public float Min, Max, Default, Value;
            public bool Whole;
            public Param(string prop, string label, float min, float max, float value, bool whole = false)
            { Prop = prop; Label = label; Min = min; Max = max; Default = Value = value; Whole = whole; }
        }

        private sealed class Look
        {
            public string Id, Name;
            public int Pass;
            public bool On, Open;
            public float Strength = 1f;
            public Param[] Params;
            public Material Material;
        }

        // Chain order: picture treatments first, the screen (CRT) last.
        private readonly Look[] looks =
        {
            new Look { Id = "pixel", Name = "픽셀 팔레트", Pass = 3, Params = new[] {
                new Param("_PixRows", "세로 픽셀 수", 60, 480, 200, true),
                new Param("_PixLevels", "채널당 색 단계", 2, 32, 8, true),
                new Param("_PixDither", "디더", 0, 1.5f, 0.5f),
                new Param("_PixSat", "채도", 0, 2, 1.08f) } },
            new Look { Id = "camcorder", Name = "캠코더", Pass = 4, Params = new[] {
                new Param("_CamSharpen", "샤픈", 0, 4, 1.6f),
                new Param("_CamContrast", "대비", 0.5f, 2, 1.28f),
                new Param("_CamTint", "청록 그림자 색감", 0, 3, 1),
                new Param("_CamNoise", "어두운 곳 색 노이즈", 0, 0.4f, 0.09f),
                new Param("_CamAberration", "가장자리 색 갈라짐", 0, 6, 1),
                new Param("_CamInterlace", "인터레이스 줄", 0, 1, 0.25f) } },
            new Look { Id = "film", Name = "16mm 필름", Pass = 2, Params = new[] {
                new Param("_FilmGrain", "입자", 0, 4, 1),
                new Param("_FilmFade", "바랜 따뜻한 색", 0, 1.5f, 1),
                new Param("_FilmDust", "먼지·스크래치", 0, 10, 1),
                new Param("_FilmWeave", "화면 흔들림", 0, 5, 1),
                new Param("_FilmFlicker", "밝기 깜빡임", 0, 4, 1),
                new Param("_FilmVignette", "비네트", 0, 3, 1) } },
            new Look { Id = "vhs", Name = "VHS 테이프", Pass = 0, Params = new[] {
                new Param("_VhsWobble", "가로 출렁임", 0, 5, 1),
                new Param("_VhsTracking", "트래킹 띠·헤드 노이즈", 0, 3, 1),
                new Param("_VhsBleed", "색 번짐 폭", 0, 4, 1),
                new Param("_VhsNoise", "노이즈 줄·점", 0, 4, 1),
                new Param("_VhsTint", "테이프 색감", 0, 3, 1) } },
            new Look { Id = "crt", Name = "CRT 모니터", Pass = 1, Params = new[] {
                new Param("_CrtCurve", "화면 휨", 0, 3, 1),
                new Param("_CrtLines", "주사선 수", 60, 720, 240, true),
                new Param("_CrtScan", "주사선 진하기", 0, 1.4f, 1),
                new Param("_CrtMask", "RGB 격자", 0, 1.33f, 1),
                new Param("_CrtGlow", "번짐 빛", 0, 4, 1),
                new Param("_CrtFlicker", "깜빡임", 0, 5, 1) } },
        };

        // F3 presets by look id
        private static readonly string[][] Presets = { new string[0], new[] { "vhs" }, new[] { "crt" }, new[] { "film" }, new[] { "pixel" }, new[] { "camcorder" }, new[] { "vhs", "crt" } };
        private static readonly string[] PresetNames = { "끔 (지금 룩)", "1 VHS 테이프", "2 CRT 모니터", "3 16mm 필름", "4 픽셀 팔레트", "5 캠코더", "6 VHS + CRT" };
        private static readonly float[] Strengths = { 1f, 0.65f, 0.35f };

        public static AnalogLookSampler Instance { get; private set; }

        private int preset, strengthStep;
        private float labelUntil;
        private string label = "";
        private bool panel, viewLockedBefore, dirty;
        private float saveAt;
        private Vector2 scroll;
        private Rect window = new Rect(20, 20, 470, 680);
        private AnalogLookPass pass;
        private readonly List<Material> chain = new List<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("AnalogLookSampler (dev)");
            go.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<AnalogLookSampler>();
        }

        private void OnEnable()
        {
            var shader = Shader.Find("CoOp/AnalogLookSamples");
            if (shader == null) { enabled = false; return; }
            Instance = this;
            foreach (var look in looks) look.Material = new Material(shader) { hideFlags = HideFlags.DontSave };
            Load();
            pass = new AnalogLookPass();
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (panel) SetPanel(false);
            if (dirty) Save();
            foreach (var look in looks) if (look.Material != null) Destroy(look.Material);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.f3Key.wasPressedThisFrame)
            {
                preset = (preset + (k.shiftKey.isPressed ? -1 : 1) + Presets.Length) % Presets.Length;
                foreach (var look in looks) look.On = Array.IndexOf(Presets[preset], look.Id) >= 0;
                Flash($"아날로그 룩: {PresetNames[preset]}");
                MarkDirty();
            }
            if (k.f4Key.wasPressedThisFrame)
            {
                strengthStep = (strengthStep + 1) % Strengths.Length;
                foreach (var look in looks) if (look.On) look.Strength = Strengths[strengthStep];
                Flash($"켜진 룩 세기 {Mathf.RoundToInt(Strengths[strengthStep] * 100)}%");
                MarkDirty();
            }
            if (k.f5Key.wasPressedThisFrame) SetPanel(!panel);
            if (dirty && Time.unscaledTime >= saveAt) Save();
        }

        private void Flash(string text) { label = text; labelUntil = Time.unscaledTime + 3f; }
        private void MarkDirty() { if (!dirty) saveAt = Time.unscaledTime + 0.5f; dirty = true; }

        // While the panel is open the view and movement are held (like the CCTV screen), so clicks on the
        // sliders do not grab the mouse back into the game.
        private void SetPanel(bool open)
        {
            if (open == panel) return;
            panel = open;
            if (open) { viewLockedBefore = FirstPersonController.ViewLocked; FirstPersonController.ViewLocked = true; FirstPersonController.SetCursorCaptured(false); }
            else
            {
                FirstPersonController.ViewLocked = viewLockedBefore;
                if (PlayerInteractor.Local != null && !viewLockedBefore) FirstPersonController.SetCursorCaptured(true);
            }
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            chain.Clear();
            foreach (var look in looks)
            {
                if (!look.On || look.Strength <= 0.001f) continue;
                look.Material.SetFloat("_Strength", look.Strength);
                foreach (var p in look.Params) look.Material.SetFloat(p.Prop, p.Value);
                chain.Add(look.Material);
            }
            if (chain.Count == 0) return;
            if (camera.cameraType != CameraType.Game || camera.targetTexture != null) return; // not the CCTV feeds
            if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.renderType != CameraRenderType.Base) return;
            pass.Chain = chain;
            pass.Passes = PassIndices();
            data.scriptableRenderer.EnqueuePass(pass);
        }

        private int[] passIndices = new int[0];
        private int[] PassIndices()
        {
            var n = 0;
            foreach (var look in looks) if (look.On && look.Strength > 0.001f) n++;
            if (passIndices.Length != n) passIndices = new int[n];
            var i = 0;
            foreach (var look in looks) if (look.On && look.Strength > 0.001f) passIndices[i++] = look.Pass;
            return passIndices;
        }

        // ---- panel (development only, not player-facing, so not in GameText) ----

        private GUIStyle styleLabel, styleBold, styleButton, styleToggle, styleWindow, styleSmall;

        private void Styles()
        {
            if (styleLabel != null) return;
            styleLabel = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            styleSmall = new GUIStyle(styleLabel) { fontSize = 16 };
            styleBold = new GUIStyle(styleLabel) { fontSize = 20, fontStyle = FontStyle.Bold };
            styleButton = new GUIStyle(GUI.skin.button) { fontSize = 18 };
            styleToggle = new GUIStyle(GUI.skin.toggle) { fontSize = 20 };
            styleWindow = new GUIStyle(GUI.skin.window) { fontSize = 20 };
        }

        private void OnGUI()
        {
            Styles();
            if (Time.unscaledTime < labelUntil)
            {
                GUI.color = Color.black; GUI.Label(new Rect(13, Screen.height - 41, 900, 30), label, styleBold);
                GUI.color = Color.white; GUI.Label(new Rect(12, Screen.height - 42, 900, 30), label, styleBold);
            }
            if (!panel) return;
            GUI.backgroundColor = new Color(1f, 1f, 1f, 0.92f);
            window.height = Mathf.Min(window.height, Screen.height - 40);
            window = GUI.Window(0x41AA, window, DrawWindow, "아날로그 룩 조절 (F5 닫기)", styleWindow);
        }

        private void DrawWindow(int id)
        {
            GUI.changed = false;
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("켜진 것끼리 위에서부터 차례로 겹쳐 입혀져요.", styleSmall);
            foreach (var look in looks)
            {
                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                look.On = GUILayout.Toggle(look.On, " " + look.Name, styleToggle, GUILayout.Width(220));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(look.Open ? "세부 ▲" : "세부 ▼", styleButton, GUILayout.Width(90))) look.Open = !look.Open;
                if (GUILayout.Button("기본값", styleButton, GUILayout.Width(80))) { look.Strength = 1f; foreach (var p in look.Params) p.Value = p.Default; GUI.changed = true; }
                GUILayout.EndHorizontal();
                look.Strength = Slider("세기", look.Strength, 0f, 1f, false, "{0:0}%", 100f);
                if (!look.Open) continue;
                foreach (var p in look.Params) p.Value = Slider(p.Label, p.Value, p.Min, p.Max, p.Whole, p.Whole ? "{0:0}" : "{0:0.00}", 1f);
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("전부 끄기", styleButton)) { foreach (var look in looks) look.On = false; GUI.changed = true; }
            if (GUILayout.Button("전부 기본값", styleButton)) { foreach (var look in looks) { look.Strength = 1f; foreach (var p in look.Params) p.Value = p.Default; } GUI.changed = true; }
            if (GUILayout.Button("현재 값 복사", styleButton)) CopyValues();
            GUILayout.EndHorizontal();
            if (GUI.changed) MarkDirty();
            GUI.DragWindow(new Rect(0, 0, 10000, 28));
        }

        private float Slider(string name, float value, float min, float max, bool whole, string format, float shown)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("   " + name, styleSmall, GUILayout.Width(190));
            var v = GUILayout.HorizontalSlider(value, min, max, GUILayout.MinWidth(140));
            if (whole) v = Mathf.Round(v);
            GUILayout.Label(string.Format(format, v * shown), styleSmall, GUILayout.Width(60));
            GUILayout.EndHorizontal();
            return v;
        }

        // ---- values: save, load, export ----

        [Serializable] private sealed class SavedLook { public string id; public bool on; public float strength = 1f; public List<string> props = new List<string>(); public List<float> values = new List<float>(); }
        [Serializable] private sealed class Saved { public List<SavedLook> looks = new List<SavedLook>(); }

        private string ToJson()
        {
            var saved = new Saved();
            foreach (var look in looks)
            {
                var s = new SavedLook { id = look.Id, on = look.On, strength = look.Strength };
                foreach (var p in look.Params) { s.props.Add(p.Prop); s.values.Add(p.Value); }
                saved.looks.Add(s);
            }
            return JsonUtility.ToJson(saved, true);
        }

        private void Save()
        {
            dirty = false;
            var json = ToJson();
            PlayerPrefs.SetString(PrefsKey, json);
            PlayerPrefs.Save();
#if UNITY_EDITOR
            try { File.WriteAllText(Path.Combine(Application.dataPath, "../Logs/analog-look-settings.json"), json); } catch (Exception) { }
#endif
        }

        private void Load()
        {
            var json = PlayerPrefs.GetString(PrefsKey, "");
            if (string.IsNullOrEmpty(json)) return;
            Saved saved;
            try { saved = JsonUtility.FromJson<Saved>(json); } catch (Exception) { return; }
            if (saved?.looks == null) return;
            foreach (var s in saved.looks)
            {
                var look = Array.Find(looks, l => l.Id == s.id);
                if (look == null) continue;
                look.On = s.on;
                look.Strength = Mathf.Clamp01(s.strength);
                for (var i = 0; i < s.props.Count && i < s.values.Count; i++)
                {
                    var p = Array.Find(look.Params, x => x.Prop == s.props[i]);
                    if (p != null) p.Value = Mathf.Clamp(s.values[i], p.Min, p.Max);
                }
            }
        }

        private void CopyValues()
        {
            Save();
            var json = ToJson();
            GUIUtility.systemCopyBuffer = json;
            var file = Path.Combine(Application.persistentDataPath, "analog-look-settings.json");
            try { File.WriteAllText(file, json); } catch (Exception) { }
            Debug.Log("[AnalogLook] current values (also on the clipboard and in " + file + "):\n" + json);
            Flash("현재 값을 복사했어요 (클립보드·콘솔·파일)");
        }

        // Used by the editor capture tool, to apply a look to an already rendered frame.
        public static void SetSourceSize(Material material, int width, int height)
        {
            material.SetVector("_SrcSize", new Vector4(width, height, 1f / width, 1f / height));
        }

        private sealed class AnalogLookPass : ScriptableRenderPass
        {
            public List<Material> Chain;
            public int[] Passes = new int[0];

            public AnalogLookPass()
            {
                // right after the PS1Screen full-screen pass (BeforeRenderingPostProcessing), before tonemapping
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || Chain == null || Chain.Count == 0) return;
                var source = resources.activeColorTexture;
                var desc = renderGraph.GetTextureDesc(source);
                var target = frameData.Get<UniversalCameraData>().cameraTargetDescriptor; // already render-scaled
                desc.name = "AnalogLookSample";
                desc.clearBuffer = false;
                for (var i = 0; i < Chain.Count && i < Passes.Length; i++)
                {
                    SetSourceSize(Chain[i], Mathf.Max(1, target.width), Mathf.Max(1, target.height));
                    var destination = renderGraph.CreateTexture(desc);
                    renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, destination, Chain[i], Passes[i]), "AnalogLookSample");
                    source = destination;
                }
                resources.cameraColor = source;
            }
        }
    }
}
#endif
