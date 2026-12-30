using CoOpHorror.Gameplay;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // The last thing a player sees, by what got them (v0.27, 1.5-2.5 s, no gore). Local to the victim: the camera
    // has already been let go of (FirstPersonController.UpdateSpectator waits). Space skips it; the ones that move
    // the view a lot stop at once. Then the ordinary spectating begins.
    [DefaultExecutionOrder(20000)]
    public sealed class KillScene : MonoBehaviour
    {
        private static KillScene instance;
        public static bool Playing => instance != null && instance.running;
        public static CreatureKind LastKind { get; private set; }
        public static bool AutomationSkip;

        private const float FadeSeconds = 0.35f;
        private bool running;
        private CreatureKind kind;
        private TempMonster killer;
        private Vector3 at, from, velocity;
        private Quaternion start;
        private float clock, length, roll, fov, nextTick;
        private float heardVolume = 1f;
        private bool muted, cut;
        private Camera cam;

        private Canvas canvas;
        private Image tint, vignette, line;
        private RawImage snow, face;
        private Text skip;
        private Texture2D snowTexture, faceTexture;
        private Color32[] flakes;
        private float nextSnow;

        public static float SecondsOf(CreatureKind kind) => kind switch
        {
            CreatureKind.TvWalker => 2.15f,
            CreatureKind.FanCrawler => 2f,
            CreatureKind.ClockSpider => 2.15f,
            CreatureKind.PowerStrip => 1.8f,
            CreatureKind.BlanketGhost => 2.15f,
            CreatureKind.KettleWalker => 2.1f,
            CreatureKind.MicrowaveWalker => 2.2f,
            CreatureKind.VacuumBeast => 1.9f,
            CreatureKind.ClockMan => 2.3f,
            _ => 1.5f,
        };

        public static void Play(CreatureKind kind, TempMonster killer, Vector3 at)
        {
            if (Camera.main == null) return;
            if (instance == null)
            {
                instance = new GameObject("KillScene").AddComponent<KillScene>();
                instance.Build();
            }
            instance.Begin(kind, killer, at);
        }

        public static void Stop() { if (instance != null && instance.running) instance.End(); }

        private void Begin(CreatureKind what, TempMonster by, Vector3 where)
        {
            if (running) End();
            LastKind = kind = what;
            killer = by;
            at = where;
            cam = Camera.main;
            from = cam.transform.position;
            start = cam.transform.rotation;
            fov = cam.fieldOfView;
            clock = roll = nextTick = 0f;
            length = SecondsOf(what);
            cut = false;
            var away = from - where;
            away.y = 0f;
            velocity = (away.sqrMagnitude > 0.01f ? away.normalized : -cam.transform.forward) * 11f + Vector3.up * 4.5f;
            running = true;
            AutomationSkip = false;
            canvas.enabled = true;
            vignette.rectTransform.sizeDelta = Full * 1.25f;
            foreach (var g in new Graphic[] { tint, vignette, line, snow, face }) g.color = Color.clear;
            if (what == CreatureKind.FanCrawler) ProtoAudio.Play(ProtoSound.FanWhirr, from, 0.9f);
            else if (what == CreatureKind.PowerStrip) ProtoAudio.Play(ProtoSound.StripDrain, from, 0.9f);
            else if (what == CreatureKind.KettleWalker) ProtoAudio.Play(ProtoSound.KettleWhistle, from, 0.9f);
            else if (what == CreatureKind.BlanketGhost) ProtoAudio.Play(ProtoSound.BlanketHum, from, 0.9f);
            else if (what == CreatureKind.MicrowaveWalker) ProtoAudio.Play(ProtoSound.MicrowaveHum, from, 0.9f);
            else if (what == CreatureKind.VacuumBeast) ProtoAudio.Play(ProtoSound.VacuumRoar, from, 0.9f);
            else if (what == CreatureKind.TvWalker) ProtoAudio.Play(ProtoSound.StingerStatic, from, 0.8f);
        }

        private void End()
        {
            running = false;
            canvas.enabled = false;
            if (muted) { AudioListener.volume = heardVolume; muted = false; }
            if (cam != null) cam.fieldOfView = fov;
            killer = null;
        }

        private void OnDestroy()
        {
            if (running) End();
            if (instance == this) instance = null;
            if (snowTexture != null) Destroy(snowTexture);
            if (faceTexture != null) Destroy(faceTexture);
        }

        private void LateUpdate()
        {
            if (!running) return;
            var me = PlayerHealth.Local;
            var k = Keyboard.current;
            clock += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            var skipped = AutomationSkip || (clock > 0.15f && k != null && Application.isFocused && k.spaceKey.wasPressedThisFrame && !FirstPersonController.IsTyping());
            if (me == null || !me.IsDead.Value || cam == null || skipped || clock >= length + FadeSeconds) { End(); return; }
            var t = Mathf.Clamp01(clock / length);
            var gone = Mathf.Clamp01((clock - length) / FadeSeconds);      // the picture gives way to the spectator's view
            skip.color = new Color(1f, 1f, 1f, 0.55f * Mathf.Clamp01((clock - 0.3f) * 4f) * (1f - gone));
            snow.enabled = face.enabled = kind == CreatureKind.TvWalker;
            line.enabled = kind is CreatureKind.TvWalker or CreatureKind.PowerStrip;
            switch (kind)
            {
                case CreatureKind.TvWalker: Tv(t); break;
                case CreatureKind.FanCrawler: Fan(t); break;
                case CreatureKind.ClockSpider: Spider(t); break;
                case CreatureKind.PowerStrip: Strip(t); break;
                case CreatureKind.BlanketGhost: Blanket(t); break;
                case CreatureKind.KettleWalker: Kettle(t); break;
                case CreatureKind.MicrowaveWalker: Microwave(t); break;
                case CreatureKind.VacuumBeast: Vacuum(t); break;
                case CreatureKind.ClockMan: ClockCase(t); break;
                default: tint.color = new Color(0f, 0f, 0f, t); break;
            }
            if (gone <= 0f) return;
            foreach (var g in new Graphic[] { tint, vignette, line, snow, face }) { var c = g.color; c.a *= 1f - gone; g.color = c; }
        }

        // Pulled up to the screen; the snow fills everything and there is a face in it: your own. Then it switches off.
        private void Tv(float t)
        {
            var screen = killer != null ? killer.GlowPosition : at + Vector3.up * 1.4f;
            var near = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.45f));
            var to = Quaternion.LookRotation(screen - from + Vector3.up * 0.001f);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(from, Vector3.MoveTowards(screen, from, 0.45f), near * 0.85f), Quaternion.Slerp(start, to, Mathf.Clamp01(t * 6f)));
            cam.fieldOfView = Mathf.Lerp(fov, 38f, near);
            var off = Mathf.InverseLerp(0.8f, 0.9f, t);
            Snow();
            var full = Full;
            var fill = Mathf.Clamp01((t - 0.12f) / 0.33f) * (1f - Mathf.Clamp01(off * 1.5f - 0.5f));
            snow.color = new Color(0.8f, 0.9f, 1f, fill);
            snow.rectTransform.sizeDelta = new Vector2(full.x, full.y * Mathf.Max(0.006f, 1f - off));
            var seen = Mathf.Clamp01((t - 0.35f) / 0.2f) * (off > 0f ? 0f : 1f);
            face.color = new Color(1f, 1f, 1f, seen * (Mathf.PerlinNoise(clock * 14f, 3f) > 0.3f ? 0.75f : 0.25f));
            face.rectTransform.anchoredPosition = new Vector2(Mathf.PerlinNoise(clock * 9f, 0f) * 30f - 15f, Mathf.Sin(clock * 40f) * 3f);
            face.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(460f, 620f, t);
            tint.color = new Color(0f, 0f, 0f, off > 0f ? 1f : 0f);
            // the tube's last line, shrinking to a dot
            var dot = Mathf.InverseLerp(0.86f, 0.98f, t);
            line.color = new Color(1f, 1f, 1f, off > 0f && dot < 1f ? 1f : 0f);
            line.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(1300f, 6f, dot), Mathf.Lerp(6f, 8f, dot));
            if (off > 0f && !cut) { cut = true; ProtoAudio.Play(ProtoSound.Click, cam.transform.position, 1f); }
        }

        // Thrown across the room, end over end.
        private void Fan(float t)
        {
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            velocity += Vector3.down * (9.8f * dt);
            var step = velocity * dt;
            if (step.sqrMagnitude > 1e-6f && Physics.SphereCast(cam.transform.position, 0.22f, step.normalized, out var hit, step.magnitude + 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (velocity.magnitude > 3f) ProtoAudio.PlayPitched(ProtoSound.Bang, hit.point, 0.6f, 1.3f);
                velocity = Vector3.Reflect(velocity, hit.normal) * 0.35f;
                step = Vector3.zero;
            }
            cam.transform.position += step;
            roll += Mathf.Lerp(620f, 60f, t) * dt;
            cam.transform.rotation = start * Quaternion.Euler(-roll * 0.35f, 0f, roll);
            vignette.color = new Color(0f, 0f, 0f, t);
            tint.color = new Color(0f, 0f, 0f, Mathf.InverseLerp(0.7f, 1f, t));
        }

        // The alarm on your back rings faster and faster - and stops. So does everything else.
        private void Spider(float t)
        {
            const float Stop = 0.68f;
            var down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.5f));
            cam.transform.SetPositionAndRotation(from + Vector3.down * (0.55f * down) + Random.insideUnitSphere * (0.012f * (1f - down)), start * Quaternion.Euler(18f * down, 0f, 22f * down));
            if (t < Stop)
            {
                if (clock >= nextTick)
                {
                    nextTick = clock + Mathf.Lerp(0.34f, 0.07f, t / Stop);
                    ProtoAudio.PlayPitched(ProtoSound.BellHit, cam.transform.position, 1f, Mathf.Lerp(0.95f, 1.12f, t / Stop));
                }
                var pulse = Mathf.Clamp01((nextTick - clock) / Mathf.Lerp(0.34f, 0.07f, t / Stop));
                tint.color = new Color(0.8f, 0.05f, 0.02f, 0.3f * pulse);
                vignette.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.3f, 1f, t / Stop));
                return;
            }
            if (!cut)
            {
                cut = muted = true;
                heardVolume = AudioListener.volume;
                AudioListener.volume = 0f;
            }
            tint.color = Color.black;
        }

        // Sucked into the socket, and switched off.
        private void Strip(float t)
        {
            var into = killer != null ? killer.transform.position + Vector3.up * 0.15f : at;
            var pull = t * t * t;
            var look = Quaternion.LookRotation(into - from + Vector3.forward * 0.001f);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(from, into + (from - into).normalized * 0.25f, pull) + Random.insideUnitSphere * (0.03f * t), Quaternion.Slerp(start, look, Mathf.Clamp01(t * 5f)) * Quaternion.Euler(0f, 0f, pull * 200f));
            cam.fieldOfView = Mathf.Lerp(fov, 125f, pull);
            var off = t > 0.86f;
            tint.color = off ? Color.black : new Color(0.6f, 0.85f, 1f, Mathf.PerlinNoise(clock * 22f, 1f) > 0.6f ? 0.3f * t : 0f);
            vignette.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t * 1.3f));
            var shut = Mathf.InverseLerp(0.86f, 0.97f, t);
            line.color = new Color(0.8f, 0.95f, 1f, off && shut < 1f ? 1f : 0f);
            line.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(60f, 2f, shut);
            if (off && !cut) { cut = true; ProtoAudio.Play(ProtoSound.Clunk, cam.transform.position, 1f); }
        }

        // Warm, dark, and quite comfortable.
        private void Blanket(float t)
        {
            var breathe = Mathf.Sin(clock * 3.2f);
            cam.transform.SetPositionAndRotation(from + Vector3.down * (0.45f * Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * (0.012f * breathe), start * Quaternion.Euler(12f * t, 0f, 5f * breathe * (1f - t)));
            var closed = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.25f));
            tint.color = Color.Lerp(new Color(0.55f, 0.26f, 0.1f, 0f), new Color(0.09f, 0.035f, 0.015f, 1f), closed);
            vignette.color = new Color(0.2f, 0.07f, 0.02f, Mathf.Clamp01(t * 3f));
            vignette.rectTransform.sizeDelta = Full * Mathf.Lerp(2.2f, 1.02f, closed);
        }

        // Steam: nothing but white, then nothing.
        private void Kettle(float t)
        {
            cam.transform.SetPositionAndRotation(from + Vector3.down * (0.5f * t * t) + Random.insideUnitSphere * (0.02f * (1f - t)), start * Quaternion.Euler(-14f * t, 0f, 8f * t));
            var white = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.6f));
            var dark = Mathf.InverseLerp(0.72f, 1f, t);
            tint.color = Color.Lerp(new Color(0.93f, 0.95f, 0.96f, white), Color.black, dark);
            vignette.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 3f) * (1f - dark));
        }

        // On the turntable: round and round in the yellow light, until it says ding.
        private void Microwave(float t)
        {
            const float Ding = 0.84f;
            roll += Mathf.Lerp(60f, 210f, t) * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            cam.transform.SetPositionAndRotation(from + Random.insideUnitSphere * (0.012f * t), Quaternion.Euler(8f * Mathf.Sin(clock * 2f), start.eulerAngles.y + roll, 0f));
            if (t >= Ding)
            {
                if (!cut) { cut = true; ProtoAudio.Play(ProtoSound.MicrowaveDing, cam.transform.position, 1f); }
                tint.color = Color.black;
                return;
            }
            var heat = t / Ding;
            tint.color = new Color(1f, Mathf.Lerp(0.75f, 0.35f, heat), 0.12f, Mathf.Lerp(0.15f, 0.8f, heat * heat));
            vignette.color = new Color(0.25f, 0.08f, 0f, Mathf.Clamp01(t * 2f));
        }

        // Up the hose: the walls rush past and it gets narrower.
        private void Vacuum(float t)
        {
            var into = killer != null ? killer.transform.position + killer.transform.up * killer.EyeHeight : at + Vector3.up;
            var pull = t * t;
            var look = Quaternion.LookRotation(into - from + Vector3.forward * 0.001f);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(from, into, pull * 0.9f) + Random.insideUnitSphere * (0.04f * t), Quaternion.Slerp(start, look, Mathf.Clamp01(t * 6f)) * Quaternion.Euler(0f, 0f, Mathf.Sin(clock * 9f) * 14f * t));
            cam.fieldOfView = Mathf.Lerp(fov, 140f, pull);
            vignette.color = new Color(0.03f, 0.02f, 0.02f, Mathf.Clamp01(t * 2.5f));
            vignette.rectTransform.sizeDelta = Full * Mathf.Lerp(2f, 0.6f, t);
            tint.color = new Color(0.03f, 0.02f, 0.02f, Mathf.InverseLerp(0.6f, 0.95f, t));
        }

        // Behind the glass: it ticks slower and slower, and the hour strikes.
        private void ClockCase(float t)
        {
            cam.transform.SetPositionAndRotation(from + Vector3.down * (0.12f * t), start * Quaternion.Euler(10f * t, 0f, 7f * Mathf.Sin(clock * 3.2f) * (1f - t)));
            if (clock >= nextTick && t < 0.7f)
            {
                nextTick = clock + Mathf.Lerp(0.22f, 0.7f, t / 0.7f);
                cut = !cut;
                ProtoAudio.PlayPitched(ProtoSound.ClockManTick, cam.transform.position, 1f, (cut ? 1f : 0.84f) * Mathf.Lerp(1f, 0.6f, t));
            }
            if (t >= 0.7f && !muted && roll <= 0f) { roll = 1f; ProtoAudio.PlayPitched(ProtoSound.ClockChime, cam.transform.position, 1f, 0.8f); }
            vignette.color = new Color(0.05f, 0.025f, 0.01f, Mathf.Clamp01(t * 2f));
            tint.color = new Color(0.03f, 0.015f, 0.005f, Mathf.SmoothStep(0f, 1f, t / 0.8f));
        }

        // The whole screen, in the canvas' own units.
        private Vector2 Full
        {
            get
            {
                var r = ((RectTransform)canvas.transform).rect.size;
                return new Vector2(Mathf.Max(1640f, r.x), Mathf.Max(940f, r.y));
            }
        }

        private void Snow()
        {
            if (clock < nextSnow) return;
            nextSnow = clock + 0.035f;
            for (var i = 0; i < flakes.Length; i++) { var v = (byte)Random.Range(0, 230); flakes[i] = new Color32(v, v, v, 255); }
            snowTexture.SetPixels32(flakes);
            snowTexture.Apply(false);
        }

        // ---------------- the canvas ----------------

        private void Build()
        {
            var go = new GameObject("KillSceneCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35;       // over the HUD, under the stage screens (40)
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            vignette = Put<Image>("Edges");
            vignette.sprite = Edges();
            tint = Put<Image>("Tint");
            tint.rectTransform.sizeDelta = new Vector2(6000f, 6000f);
            snowTexture = new Texture2D(160, 100, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "KillSnow" };
            flakes = new Color32[160 * 100];
            snow = Put<RawImage>("Snow");
            snow.texture = snowTexture;
            faceTexture = Face();
            face = Put<RawImage>("Face");
            face.texture = faceTexture;
            line = Put<Image>("Line");
            skip = Put<Text>("Skip");
            skip.font = CoOpHorror.Localization.GameText.UiFont;
            skip.fontSize = 22;
            skip.alignment = TextAnchor.LowerCenter;
            skip.text = "[ SPACE ]";
            skip.rectTransform.anchorMin = skip.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            skip.rectTransform.anchoredPosition = new Vector2(0f, 46f);
            skip.rectTransform.sizeDelta = new Vector2(300f, 40f);
            canvas.enabled = false;
        }

        private T Put<T>(string name) where T : Graphic
        {
            var g = new GameObject(name, typeof(RectTransform)).AddComponent<T>();
            g.transform.SetParent(canvas.transform, false);
            g.raycastTarget = false;
            return g;
        }

        private static Sprite Edges()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "KillEdges" };
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var r = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, r))));
                }
            t.Apply(false);
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // A mole looking back at you: grey as the screen, wide eyes, the long nose hanging.
        private static Texture2D Face()
        {
            const int n = 96;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "KillFace" };
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                    var c = Color.clear;
                    bool In(float cx, float cy, float rx, float ry) => (p.x - cx) * (p.x - cx) / (rx * rx) + (p.y - cy) * (p.y - cy) / (ry * ry) <= 1f;
                    if (In(0f, 0f, 0.72f, 0.9f)) c = Color.Lerp(new Color(0.2f, 0.4f, 0.36f), new Color(0.5f, 0.75f, 0.68f), Mathf.InverseLerp(-0.9f, 0.9f, p.y));
                    foreach (var s in new[] { -1f, 1f })
                    {
                        if (In(0.3f * s, 0.25f, 0.21f, 0.25f)) c = Color.white;
                        if (In(0.3f * s, 0.22f, 0.07f, 0.09f)) c = Color.black;
                        if (In(0.46f * s, -0.12f, 0.12f, 0.06f)) c = new Color(0.75f, 0.45f, 0.45f);
                    }
                    if (In(0f, -0.35f, 0.13f, 0.42f)) c = new Color(0.27f, 0.5f, 0.45f);
                    if (In(0f, -0.7f, 0.1f, 0.06f)) c = new Color(0.1f, 0.12f, 0.12f);
                    t.SetPixel(x, y, c);
                }
            t.Apply(false);
            return t;
        }
    }
}
