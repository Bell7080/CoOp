using System;
using System.Collections.Generic;
using System.Linq;
using CoOpHorror.Localization;
using CoOpHorror.Networking;
using CoOpHorror.Player;
using CoOpHorror.Voice;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // Voice settings beside the room panel (Esc), and who is speaking at the bottom of the screen while playing.
    public sealed class VoicePanel : MonoBehaviour
    {
        private const float Width = 380f, Line = 34f;
        private static readonly Color Panel = new(0.05f, 0.07f, 0.07f, 0.92f), Key = new(0.16f, 0.24f, 0.22f, 1f), Ink = new(0.85f, 0.95f, 0.9f), Bar = new(0.45f, 0.85f, 0.65f);

        private sealed class Row { public ulong Client; public GameObject Root; public Text Name; public Slider Volume; public Text Mute; }

        private Canvas canvas;
        private RectTransform panel;
        private Text status, power, mic, talk, device, speaking;
        private Slider volume;
        private readonly List<Row> rows = new();
        private float nextRefresh;

        // Tests: show it without letting go of the cursor.
        public static bool ForceOpen { get; set; }

        private void Awake()
        {
            var go = new GameObject("VoiceCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 1f;

            panel = Box("Panel", (RectTransform)go.transform, Panel).rectTransform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 1f);
            panel.anchoredPosition = new Vector2(-24f, -24f);
            Label(panel, 0, 0f, Width, GameText.Get("voice.title"), 20);
            status = Label(panel, 1, 0f, Width, "", 14);
            power = Press(panel, 2, 0f, 1f, () => VoiceChat.Enabled = !VoiceChat.Enabled);
            mic = Press(panel, 3, 0f, 0.5f, () => VoiceChat.MicMuted = !VoiceChat.MicMuted);
            talk = Press(panel, 3, 0.5f, 0.5f, () => VoiceChat.HoldToTalk = !VoiceChat.HoldToTalk);
            device = Press(panel, 4, 0f, 1f, NextMicrophone);
            Label(panel, 5, 0f, 130f, GameText.Get("voice.volume"), 15);
            volume = Slide(panel, 5, 140f, Width - 160f, v => VoiceChat.Volume = v);
            speaking = Label((RectTransform)go.transform, 0, 0f, 600f, "", 16);
            speaking.rectTransform.anchorMin = speaking.rectTransform.anchorMax = speaking.rectTransform.pivot = new Vector2(0.5f, 0f);
            speaking.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            speaking.alignment = TextAnchor.MiddleCenter;
        }

        private static void NextMicrophone()
        {
            var all = VoiceChat.Provider.Microphones;
            if (all.Count == 0) return;
            var at = all.ToList().IndexOf(VoiceChat.Provider.Microphone);
            VoiceChat.Microphone = all[(at + 1) % all.Count];
        }

        private void Update()
        {
            var room = RoomController.Instance;
            var connected = room != null && room.Connected;
            var open = connected && (ForceOpen || !(FirstPersonController.CursorCaptured || FirstPersonController.ViewLocked));
            if (panel.gameObject.activeSelf != open) { panel.gameObject.SetActive(open); nextRefresh = 0f; }
            var on = VoiceChat.Provider.State == VoiceState.On;
            speaking.enabled = connected && on && !open && !FirstPersonController.ViewLocked;
            if (speaking.enabled)
            {
                var line = VoiceChat.MicMuted ? GameText.Get("voice.hudMuted") : VoiceChat.Provider.SelfSpeaking ? GameText.Get("voice.hudSelf") : "";
                foreach (var id in VoiceChat.Speaking) line += (line.Length > 0 ? "   " : "") + GameText.Format("voice.player", id);
                if (speaking.text != line) speaking.text = line;
            }
            if (!open || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.2f;
            Refresh();
        }

        private void Refresh()
        {
            var p = VoiceChat.Provider;
            status.text = !VoiceChat.Enabled ? GameText.Get("voice.off") : p.State switch
            {
                VoiceState.On => GameText.Get("voice.on"),
                VoiceState.Connecting => GameText.Get("voice.connecting"),
                VoiceState.Unavailable => GameText.Get(p.Problem),
                _ => GameText.Get("voice.noRoom"),
            };
            power.text = GameText.Get(VoiceChat.Enabled ? "voice.turnOff" : "voice.turnOn");
            mic.text = GameText.Get(VoiceChat.MicMuted ? "voice.micOff" : "voice.micOn");
            talk.text = GameText.Get(VoiceChat.HoldToTalk ? "voice.hold" : "voice.always");
            device.text = string.IsNullOrEmpty(p.Microphone) ? GameText.Get("voice.noMic") : GameText.Format("voice.mic", p.Microphone);
            volume.SetValueWithoutNotify(VoiceChat.Volume);

            var others = PlayerHealth.All.Where(x => x != null && x.IsSpawned && !x.IsOwner).OrderBy(x => x.OwnerClientId).Select(x => x.OwnerClientId).ToList();
            for (var i = rows.Count - 1; i >= 0; i--)
                if (!others.Contains(rows[i].Client)) { Destroy(rows[i].Root); rows.RemoveAt(i); }
            foreach (var id in others) if (rows.All(r => r.Client != id)) rows.Add(MakeRow(id));
            rows.Sort((a, b) => a.Client.CompareTo(b.Client));
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                ((RectTransform)r.Root.transform).anchoredPosition = new Vector2(0f, -(6 + i) * Line - 16f);
                r.Name.color = VoiceChat.Speaking.Contains(r.Client) ? Bar : Ink;
                r.Volume.SetValueWithoutNotify(VoiceChat.VolumeOf(r.Client));
                r.Mute.text = GameText.Get(VoiceChat.IsMuted(r.Client) ? "voice.unmute" : "voice.mute");
            }
            panel.sizeDelta = new Vector2(Width + 24f, (6 + rows.Count) * Line + 28f);
        }

        private Row MakeRow(ulong id)
        {
            var root = new GameObject("Player " + id, typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.SetParent(panel, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(Width + 24f, Line);
            var row = new Row { Client = id, Root = root };
            row.Name = Label(rect, 0, 0f, 130f, GameText.Format("voice.player", id), 15, 0f);
            row.Volume = Slide(rect, 0, 140f, Width - 250f, v => VoiceChat.SetVolume(id, v), 0f);
            row.Mute = Press(rect, 0, 0.76f, 0.24f, () => VoiceChat.SetMuted(id, !VoiceChat.IsMuted(id)), 0f);
            return row;
        }

        // ---------- building blocks ----------

        private static Image Box(string name, RectTransform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            return image;
        }

        private static void At(RectTransform rect, int line, float x, float width, float top)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(12f + x, -line * Line - top - 2f);
            rect.sizeDelta = new Vector2(width, Line - 4f);
        }

        private static Text Label(RectTransform parent, int line, float x, float width, string words, int size, float top = 12f)
        {
            var text = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = GameText.UiFont;
            text.fontSize = size;
            text.color = Ink;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.text = words;
            At(text.rectTransform, line, x, width, top);
            return text;
        }

        private Text Press(RectTransform parent, int line, float from, float share, Action act, float top = 12f)
        {
            var box = Box("Button", parent, Key);
            At(box.rectTransform, line, from * Width, share * Width - 4f, top);
            box.gameObject.AddComponent<Button>().onClick.AddListener(() => { act(); nextRefresh = 0f; });
            var text = Label(box.rectTransform, 0, 0f, 0f, "", 15);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(6f, 0f);
            text.rectTransform.offsetMax = new Vector2(-6f, 0f);
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = 15;
            return text;
        }

        private static Slider Slide(RectTransform parent, int line, float x, float width, Action<float> act, float top = 12f)
        {
            var back = Box("Slider", parent, Key);
            At(back.rectTransform, line, x, width, top + 9f);
            back.rectTransform.sizeDelta = new Vector2(width, 12f);
            var fill = Box("Fill", back.rectTransform, Bar);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var slider = back.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.targetGraphic = back;
            slider.minValue = 0f;
            slider.maxValue = 2f;
            slider.onValueChanged.AddListener(v => act(v));
            return slider;
        }
    }
}
