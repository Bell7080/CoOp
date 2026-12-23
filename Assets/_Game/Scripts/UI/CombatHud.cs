using System.Linq;
using System.Text;
using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // Runtime-built HUD: crosshair, own health (when no stage HUD shows it), a soft vignette in the corners and
    // the hit reaction (the screen flushes red at the edges and the camera shakes). The controls list, the team's
    // money and the player list only show while the cursor is free (Esc).
    public sealed class CombatHud : MonoBehaviour
    {
        private Canvas canvas, screenCanvas;
        private Image flash, vignette, hurtVignette;
        private Text healthText;
        private Text hintText;
        private Text centerText;
        private Text scoreText;
        private PlayerHealth bound;
        private float hurt;
        private float nextScore;
        private Transform shaken;
        private Vector3 shakeOffset;

        public const float VignetteStrength = 0.75f; // 2026-12-09 응태: stronger

        private void Awake()
        {
            // Screen treatment under every HUD canvas, so the corner numbers stay bright.
            screenCanvas = MakeCanvas("ScreenFxCanvas", -5);
            var soft = MakeVignetteSprite(256);
            vignette = MakeImage(screenCanvas, "Vignette", new Color(0f, 0f, 0f, VignetteStrength), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vignette.sprite = soft;
            hurtVignette = MakeImage(screenCanvas, "HurtVignette", new Color(0.75f, 0f, 0f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            hurtVignette.sprite = soft;
            flash = MakeImage(screenCanvas, "DamageFlash", new Color(0.8f, 0f, 0f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            canvas = MakeCanvas("CombatHudCanvas", -1); // under the room panel; no raycaster so it never blocks clicks
            MakeImage(canvas, "CrosshairH", new Color(1, 1, 1, 0.85f), Center, Center, Vector2.zero, new Vector2(18, 2));
            MakeImage(canvas, "CrosshairV", new Color(1, 1, 1, 0.85f), Center, Center, Vector2.zero, new Vector2(2, 18));
            healthText = MakeText("Health", "", 30, TextAnchor.LowerLeft, Vector2.zero, Vector2.zero, new Vector2(28, 64), new Vector2(500, 50));
            // Esc page on the right, between the health readout and the bottom corner: the room, then the keys.
            var right = new Vector2(1f, 0.5f);
            var top = new Vector2(0.5f, 1f);   // (the voice panel is in the right corner, the room panel in the left)
            scoreText = MakeText("Scoreboard", "", 24, TextAnchor.UpperCenter, top, top, new Vector2(0, -24), new Vector2(520, 120));
            hintText = MakeText("Controls", GameText.Get("hud.controls").Replace(" · ", "\n"), 24, TextAnchor.UpperRight, right, right, new Vector2(-30, -55), new Vector2(720, 480));
            hintText.color = new Color(0.85f, 0.92f, 0.95f, 0.85f);
            centerText = MakeText("CenterMessage", "", 26, TextAnchor.MiddleCenter, Center, Center, new Vector2(0, -330), new Vector2(1000, 60));
            canvas.enabled = screenCanvas.enabled = false;
        }

        private static readonly Vector2 Center = new(0.5f, 0.5f);

        private Canvas MakeCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var made = go.GetComponent<Canvas>();
            made.renderMode = RenderMode.ScreenSpaceOverlay;
            made.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.matchWidthOrHeight = 0.5f;
            return made;
        }

        private void OnDestroy()
        {
            Bind(null);
            Unshake();
        }

        // A hit: the bigger it is, the harder the screen reacts.
        private void OnHealthChanged(int previous, int current)
        {
            if (current < previous) hurt = Mathf.Clamp01(Mathf.Max(hurt, 0.55f + (previous - current) / 40f));
        }

        private void Bind(PlayerHealth health)
        {
            if (bound == health) return;
            if (bound != null) bound.HealthChanged -= OnHealthChanged;
            bound = health;
            if (bound != null) bound.HealthChanged += OnHealthChanged;
        }

        private void Update()
        {
            Bind(PlayerHealth.Local);
            HudCanvas.Follow(canvas);
            canvas.enabled = bound != null && !FirstPersonController.ViewLocked;
            screenCanvas.enabled = canvas.enabled;
            if (bound == null) return;

            healthText.enabled = !PrototypeHud.Visible;
            healthText.text = GameText.Format("hud.health", bound.Health.Value, bound.Max);
            healthText.color = bound.Health.Value > 30 ? new Color(0.9f, 0.96f, 0.95f) : new Color(1f, 0.4f, 0.35f);
            var paused = !FirstPersonController.CursorCaptured;
            centerText.text = KillScene.Playing ? "" : bound.IsDead.Value ? GameText.Get("hud.discharged") : paused ? GameText.Get("hud.cursorFree") : "";

            hurt = Mathf.MoveTowards(hurt, 0f, Time.deltaTime * 1.1f);
            flash.color = new Color(0.8f, 0f, 0f, 0.12f * hurt * hurt);
            hurtVignette.color = new Color(0.75f, 0f, 0f, 0.7f * hurt);

            // Esc: the controls, the team's money and who is in the room.
            hintText.enabled = paused;
            scoreText.enabled = paused;
            if (!paused || Time.unscaledTime < nextScore) return;
            nextScore = Time.unscaledTime + 0.2f;
            var lines = new StringBuilder();
            var stage = StageDirector.Instance;
            if (stage != null && stage.IsSpawned) lines.AppendLine(GameText.Format("hud.money", stage.Money.Value));
            foreach (var p in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None).OrderBy(x => x.OwnerClientId))
                lines.AppendLine(GameText.Format("hud.scoreLine", p.OwnerClientId, p == bound ? GameText.Get("hud.you") : "", p.Health.Value));
            scoreText.text = lines.ToString();
        }

        // Camera shake on a hit, on top of the first-person camera (removed again before the next frame's movement).
        private void LateUpdate()
        {
            Unshake();
            var cam = Camera.main;
            if (cam == null || hurt <= 0.01f || FirstPersonController.ViewLocked) return;
            shaken = cam.transform;
            shakeOffset = Random.insideUnitSphere * (0.07f * hurt * hurt);
            shaken.localPosition += shakeOffset;
        }

        private void Unshake()
        {
            if (shaken != null) shaken.localPosition -= shakeOffset;
            shaken = null;
            shakeOffset = Vector3.zero;
        }

        // Transparent in the middle, darker toward the corners.
        private static Sprite MakeVignetteSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            var c = (size - 1) / 2f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = (x - c) / c; var v = (y - c) / c;
                var d = Mathf.Sqrt(u * u + v * v) / Mathf.Sqrt(2f); // 0 centre .. 1 corner
                var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private Image MakeImage(Canvas on, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = Place(on, go, anchorMin, anchorMax, position, size);
            if (anchorMin == Vector2.zero && anchorMax == Vector2.one) { rect.offsetMin = rect.offsetMax = Vector2.zero; }
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text MakeText(string name, string value, int size, TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var rect = Place(canvas, go, anchorMin, anchorMax, position, box);
            rect.pivot = anchorMin;
            var text = go.GetComponent<Text>();
            text.font = GameText.UiFont;
            text.text = value;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = new Color(0.9f, 0.96f, 0.95f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            return text;
        }

        private static RectTransform Place(Canvas on, GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            go.transform.SetParent(on.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
