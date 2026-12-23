using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // Full-screen moments between stages, built at runtime on every peer from replicated state:
    // - a defeat: the picture dies out over StageDirector.DefeatScene seconds, then the results, where everyone
    //   picks the one permanent upgrade they keep and the host may start over at once;
    // - the shop's receipt: what the trip cost the team, beside the crosshair for a while after docking.
    public sealed class StageScreens : MonoBehaviour
    {
        public const float ReceiptSeconds = 14f;

        private static StageScreens instance;
        public static StageScreens Instance => instance;

        public static void Ensure()
        {
            if (instance == null) instance = new GameObject("StageScreens").AddComponent<StageScreens>();
        }

        private static readonly Vector2 Center = new(0.5f, 0.5f);
        private static readonly Color Ink = new(0.92f, 0.95f, 0.92f);
        private static readonly Color Red = new(1f, 0.3f, 0.25f);
        private static readonly Color Gold = new(1f, 0.85f, 0.35f);
        private static readonly Color Panel = new(0.05f, 0.06f, 0.07f, 0.92f);
        private static readonly Color ButtonBack = new(0.13f, 0.16f, 0.17f, 1f);
        private static readonly Color ButtonOver = new(0.22f, 0.3f, 0.31f, 1f);
        private static readonly Color ButtonPicked = new(0.16f, 0.42f, 0.33f, 1f);

        private Canvas canvas;
        private RectTransform root;
        private Image black;
        private CanvasGroup results;
        private Text title, reached, keepTitle, footer, restartLabel;
        private Image restart;
        private RectTransform choices;
        private readonly List<(Image back, Text label, ShopGood good)> rows = new();
        private string shownRows;
        private CanvasGroup receipt;
        private Text receiptText;
        private RectTransform receiptPaper, titlesPaper;
        private CanvasGroup titlesGroup;
        private Text titleKinds, defeatTitles;
        public const float TitleSeconds = 8f;
        private bool scene, locked;
        private int beat;

        private void Awake()
        {
            var go = new GameObject("StageScreensCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40; // over every HUD, under the dev tools
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)go.transform;

            black = Box("Black", root, new Color(0f, 0f, 0f, 0f), Vector2.zero, Vector2.zero);
            black.rectTransform.anchorMin = Vector2.zero;
            black.rectTransform.anchorMax = Vector2.one;
            black.rectTransform.offsetMin = black.rectTransform.offsetMax = Vector2.zero;
            title = Label("Title", root, 64, new Vector2(0, 40), new Vector2(1200, 100), Red);

            results = Group("Results");
            reached = Label("Reached", results.transform, 28, new Vector2(0, 230), new Vector2(1000, 40), Ink);
            keepTitle = Label("KeepTitle", results.transform, 24, new Vector2(0, 160), new Vector2(1000, 36), Gold);
            choices = new GameObject("Choices", typeof(RectTransform)).GetComponent<RectTransform>();
            choices.SetParent(results.transform, false);
            restart = Box("Restart", results.transform, ButtonBack, new Vector2(0, -300), new Vector2(300, 64));
            restartLabel = Label("Label", restart.transform, 28, Vector2.zero, new Vector2(300, 64), Ink);
            footer = Label("Footer", results.transform, 22, new Vector2(0, -365), new Vector2(1000, 36), new Color(0.7f, 0.76f, 0.74f));

            defeatTitles = Label("Titles", results.transform, 22, new Vector2(-370, -40), new Vector2(560, 380), Ink);
            defeatTitles.alignment = TextAnchor.UpperLeft;
            defeatTitles.lineSpacing = 1.25f;

            titlesGroup = Group("StageTitles");
            var board = Box("Board", titlesGroup.transform, Panel, Vector2.zero, new Vector2(360, 190));
            titlesPaper = board.rectTransform;   // (under the receipt, away from the goods)
            titlesPaper.anchorMin = titlesPaper.anchorMax = titlesPaper.pivot = Vector2.one;
            var head = Label("Head", titlesPaper, 24, new Vector2(0, -12), new Vector2(328, 32), Gold);
            head.rectTransform.anchorMin = head.rectTransform.anchorMax = head.rectTransform.pivot = new Vector2(0.5f, 1f);
            head.text = GameText.Get("titles.head");
            titleKinds = Label("Lines", titlesPaper, 20, new Vector2(0, -50), new Vector2(328, 290), Ink);
            titleKinds.rectTransform.anchorMin = titleKinds.rectTransform.anchorMax = titleKinds.rectTransform.pivot = new Vector2(0.5f, 1f);
            titleKinds.alignment = TextAnchor.UpperLeft;
            titleKinds.horizontalOverflow = HorizontalWrapMode.Wrap;

            receipt = Group("Receipt");
            var paper = Box("Paper", receipt.transform, Panel, Vector2.zero, new Vector2(360, 190));
            var pr = receiptPaper = paper.rectTransform;   // (in the corner: the counter and the job board are in the middle)
            pr.anchorMin = pr.anchorMax = pr.pivot = Vector2.one;
            pr.anchoredPosition = new Vector2(-24, -24);
            receiptText = Label("Lines", pr, 20, Vector2.zero, new Vector2(328, 162), Ink);
            receiptText.alignment = TextAnchor.UpperLeft;
            receiptText.horizontalOverflow = HorizontalWrapMode.Wrap;
            canvas.enabled = false;
        }

        private void OnDestroy()
        {
            Unlock();
            if (instance == this) instance = null;
        }

        private void Update()
        {
            var stage = StageDirector.Instance;
            var on = stage != null && stage.IsSpawned && PlayerHealth.Local != null;
            HudCanvas.Follow(canvas);
            UpdateDefeat(on && stage.Phase.Value == StagePhase.Defeat ? stage : null);
            UpdateReceipt(on && stage.Phase.Value == StagePhase.Shop ? stage : null);
            UpdateTitles(on && stage.Phase.Value == StagePhase.Shop ? stage : null);
            canvas.enabled = scene || receipt.alpha > 0f || titlesGroup.alpha > 0f;
        }

        // ---------- defeat ----------

        private void UpdateDefeat(StageDirector stage)
        {
            if (stage == null)
            {
                if (!scene) return;
                scene = false;
                black.color = Color.clear;
                title.text = string.Empty;
                results.alpha = 0f;
                results.gameObject.SetActive(false);
                Unlock();
                return;
            }
            var t = stage.DefeatElapsed;
            if (!scene) { scene = true; beat = 0; shownRows = null; }
            // the scene: a red jolt, the hum dying, something close by, then black
            var ear = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            if (beat == 0) { beat = 1; if (t < 1f) { ProtoAudio.PlayPitched(ProtoSound.Rumble, ear, 1f, 0.6f); ProtoAudio.PlayPitched(ProtoSound.Shatter, ear, 0.6f, 0.6f); } }
            if (beat == 1 && t > 2f) { beat = 2; if (t < 3f) ProtoAudio.PlayPitched(ProtoSound.StingerBreath, ear, 0.9f, 0.7f); }
            if (beat == 2 && t > 4.2f) { beat = 3; if (t < 5f) ProtoAudio.PlayPitched(ProtoSound.Clunk, ear, 0.9f, 0.6f); }
            var dark = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, StageDirector.DefeatScene - 1f, t));
            var red = Mathf.Clamp01(1f - t / 1.4f) * 0.45f;
            var stutter = t < 3.5f && Mathf.PerlinNoise(t * 13f, 0.4f) > 0.62f ? 0.3f : 0f;
            black.color = new Color(red, 0f, 0f, Mathf.Clamp01(Mathf.Max(dark, red) + stutter * (1f - dark)));
            var over = t >= StageDirector.DefeatScene;
            title.text = t > 1.6f ? GameText.Get("defeat.title") : string.Empty;
            title.color = new Color(Red.r, Red.g, Red.b, Mathf.Clamp01((t - 1.6f) / 1.2f));
            title.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(20f, 320f, Mathf.SmoothStep(0f, 1f, (t - StageDirector.DefeatScene + 0.4f) / 0.6f)));
            if (results.gameObject.activeSelf != over) results.gameObject.SetActive(over);
            if (!over) return;
            Lock();
            results.alpha = Mathf.Clamp01((t - StageDirector.DefeatScene) / 0.4f);
            var left = Mathf.Max(0, Mathf.CeilToInt(StageDirector.DefeatScene + StageDirector.RestartAfter - t));
            reached.text = GameText.Format("defeat.reached", stage.Level.Value);
            restart.gameObject.SetActive(stage.IsServer);
            restartLabel.text = GameText.Get("defeat.restart");
            footer.text = (stage.IsServer ? string.Empty : GameText.Get("defeat.waitHost") + "   ") + GameText.Format("defeat.auto", left);
            defeatTitles.text = TitleLines(stage);
            BuildRows();

            var over1 = Over(restart);
            restart.color = over1 && stage.IsServer ? ButtonOver : ButtonBack;
            foreach (var (back, _, good) in rows)
                back.color = UpgradeKeep.Choice(PlayerItems.Local) == good ? ButtonPicked : Over(back) ? ButtonOver : ButtonBack;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            if (stage.IsServer && over1) { stage.ServerStartOver(); return; }
            foreach (var (back, _, good) in rows)
                if (Over(back)) { PlayerItems.Local.ChooseKeep(good); ProtoAudio.Play(ProtoSound.Click, ear, 0.5f); }
        }

        private void BuildRows()
        {
            var owned = UpgradeKeep.Owned(PlayerItems.Local);
            var key = string.Join(",", owned);
            if (shownRows == key) return;
            shownRows = key;
            foreach (var (back, _, _) in rows) Destroy(back.gameObject);
            rows.Clear();
            keepTitle.text = GameText.Get(owned.Count == 0 ? "defeat.keepNone" : "defeat.keep");
            const float w = 300f, h = 52f, gap = 12f;
            const int columns = 2;   // (the titles have the left half)
            for (var i = 0; i < owned.Count; i++)
            {
                var row = i / columns;
                var inRow = Mathf.Min(columns, owned.Count - row * columns);
                var x = 330f + (i % columns - (inRow - 1) / 2f) * (w + gap);
                var back = Box("Keep_" + owned[i], choices, ButtonBack, new Vector2(x, 100f - row * (h + gap)), new Vector2(w, h));
                var label = Label("Label", back.transform, 22, Vector2.zero, new Vector2(w, h), Ink);
                label.text = GameText.Get(ShopShelfItem.NameKey(owned[i])) + "  $" + ShopShelfItem.Price(owned[i]);
                rows.Add((back, label, owned[i]));
            }
        }

        private static bool Over(Image image)
        {
            var mouse = Mouse.current;
            return mouse != null && image.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(image.rectTransform, mouse.position.ReadValue(),
                image.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : image.canvas.worldCamera);
        }

        private void Lock()
        {
            FirstPersonController.ViewLocked = true;
            if (FirstPersonController.CursorCaptured || !locked) FirstPersonController.SetCursorCaptured(false);
            locked = true;
        }

        private void Unlock()
        {
            if (!locked) return;
            locked = false;
            FirstPersonController.ViewLocked = false;
            if (PlayerInteractor.Local != null) FirstPersonController.SetCursorCaptured(true);
        }

        // ---------- the stage's titles ----------

        private void UpdateTitles(StageDirector stage)
        {
            var age = stage != null ? (float)(stage.NetTime - stage.ShopAt.Value) : 0f;
            var lines = stage != null && age < TitleSeconds ? TitleLines(stage) : string.Empty;
            var show = !string.IsNullOrEmpty(lines);
            titlesGroup.alpha = show ? Mathf.Clamp01(Mathf.Min(age / 0.4f, (TitleSeconds - age) / 0.8f)) : 0f;
            if (titlesGroup.gameObject.activeSelf != show) titlesGroup.gameObject.SetActive(show);
            if (!show) return;
            titleKinds.text = lines;
            var h = titleKinds.preferredHeight;
            titleKinds.rectTransform.sizeDelta = new Vector2(328, h);
            titlesPaper.sizeDelta = new Vector2(360, h + 66f);
            titlesPaper.anchoredPosition = new Vector2(-24f, receipt.gameObject.activeSelf ? -36f - receiptPaper.sizeDelta.y : -24f);
        }

        public static string TitleLines(StageDirector stage)
        {
            var lines = new System.Text.StringBuilder();
            foreach (var t in stage.Titles)
            {
                var unit = t.Kind switch
                {
                    TitleKind.MostSucked or TitleKind.MostSent or TitleKind.Thief => "titles.watts",
                    TitleKind.Abandoner => "titles.people",
                    TitleKind.Loudest => "titles.metres",
                    TitleKind.Coward => "titles.aboard",
                    _ => "titles.times",
                };
                if (lines.Length > 0) lines.Append('\n');
                lines.Append(GameText.Format("titles.line", GameText.Get("titles." + t.Kind), t.Player, GameText.Format(unit, t.Value)));
            }
            return lines.ToString();
        }

        // ---------- receipt ----------

        private void UpdateReceipt(StageDirector stage)
        {
            var age = stage != null ? (float)(stage.NetTime - stage.ShopAt.Value) : 0f;
            var lines = stage != null && age < ReceiptSeconds ? ReceiptLines(stage) : string.Empty;
            var show = !string.IsNullOrEmpty(lines);
            receipt.alpha = show ? Mathf.Clamp01(Mathf.Min(age / 0.5f, (ReceiptSeconds - age) / 1.5f)) : 0f;
            if (receipt.gameObject.activeSelf != show) receipt.gameObject.SetActive(show);
            if (!show) return;
            receiptText.text = lines;
            var h = receiptText.preferredHeight;
            receiptText.rectTransform.sizeDelta = new Vector2(328, h);
            receiptPaper.sizeDelta = new Vector2(360, h + 28f);
        }

        // What the trip paid and cost: the job, the rescues, the electricity.
        public static string ReceiptLines(StageDirector stage)
        {
            var text = GameText.Get("receipt.title") + "\n";
            var job = stage.Job.Value;
            if (job.On) text += "\n" + (job.State == ContractState.Done ? GameText.Format("receipt.job", job.Text, job.Reward) : GameText.Format("contract.failed", job.Text));
            var count = stage.RescueCount.Value;
            var unpaid = stage.RescueUnpaid.Value;
            if (count > 0) text += "\n" + GameText.Format("receipt.rescue", count, stage.RescueFee, (count - unpaid) * stage.RescueFee);
            if (unpaid > 0) text += "\n" + GameText.Format("receipt.rescueUnpaid", unpaid);
            text += "\n" + GameText.Format(stage.BillPaid ? "receipt.bill" : "receipt.billUnpaid", stage.Bill.Value);
            text += "\n\n" + GameText.Format("receipt.left", stage.Money.Value);
            var next = StageDirector.BillFor(stage.Level.Value + 1);
            return text + "\n" + (stage.Owed.Value > 0 ? GameText.Format("receipt.nextOwed", next + stage.Owed.Value, stage.Owed.Value) : GameText.Format("receipt.next", next));
        }

        // ---------- building ----------

        private CanvasGroup Group(string label)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)go.transform;
            rect.SetParent(root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            go.SetActive(false);
            return group;
        }

        private static Image Box(string label, Transform parent, Color color, Vector2 at, Vector2 size)
        {
            var image = new GameObject(label, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Put(image.rectTransform, parent, at, size);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(string label, Transform parent, int size, Vector2 at, Vector2 box, Color color)
        {
            var text = new GameObject(label, typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            Put(text.rectTransform, parent, at, box);
            text.font = GameText.UiFont;
            text.fontSize = GameText.PixelSize(size);
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.75f);
            return text;
        }

        private static void Put(RectTransform rect, Transform parent, Vector2 at, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Center;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
        }
    }
}
