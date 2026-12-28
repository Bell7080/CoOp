using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // The local player's shop items on screen: the consumable slots in the bottom-right corner (as many boxes as
    // they own, the picked one lit, its name for a moment), a short notice when something cannot be used, a card
    // with the name, effect and price of the shop product you look at, and
    // the multimeter's readings: green LCD tags hanging on every charged appliance close by, through walls too (the
    // usual watts under the crosshair only show for the one thing you look at). Reads replicated state only.
    public sealed class ItemHud : MonoBehaviour
    {
        private const float SlotSize = 78f, SlotGap = 10f, Margin = 30f;
        private const float NameSeconds = 2.5f, NoticeSeconds = 1.8f;
        private const int MaxTags = 16;

        private static readonly Color Lit = new(1f, 0.82f, 0.16f);
        private static readonly Color Unlit = new(0.86f, 0.97f, 0.95f, 0.35f);
        private static readonly Color Lcd = new(0.45f, 1f, 0.5f);
        private static readonly Color LcdBack = new(0.02f, 0.09f, 0.04f, 0.92f);

        private static ItemHud instance;

        private sealed class SlotBox { public RectTransform Rect; public Image Icon; public Image[] Frame; public Text Key, Left; }
        private sealed class Tag { public RectTransform Rect; public CanvasGroup Group; public Text Text; }

        private Canvas canvas;
        private RectTransform root;
        private readonly SlotBox[] boxes = new SlotBox[PlayerItems.MaxSlots];
        private readonly Sprite[] icons = new Sprite[(int)ItemKind.Nozzle + 1];
        private Text nameText, noticeText, cardText;
        private RectTransform card;
        private float noticeUntil;
        private readonly List<Tag> tags = new();
        private readonly Dictionary<Component, Renderer[]> bodies = new();
        private readonly List<(float distance, Vector3 at, string text)> readings = new();

        public static void Ensure()
        {
            if (instance == null) instance = new GameObject("ItemHud").AddComponent<ItemHud>();
        }

        public static void Notice(string message, bool refused, float seconds = NoticeSeconds)
        {
            Ensure();
            instance.noticeText.text = message;
            instance.noticeText.color = refused ? new Color(1f, 0.5f, 0.4f) : Lcd;
            instance.noticeUntil = Time.time + seconds;
            var cam = Camera.main;
            if (refused && cam != null) ProtoAudio.PlayPitched(ProtoSound.Buzz, cam.transform.position, 0.3f, 1.2f);
        }

        private void Awake()
        {
            instance = this;
            var go = new GameObject("ItemHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -2; // with the other game HUD, under the room panel; no raycaster
            root = (RectTransform)go.transform;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.matchWidthOrHeight = 0.5f;

            for (var k = 1; k < icons.Length; k++) icons[k] = Icon(PlayerItems.IconName((ItemKind)k));
            var corner = new Vector2(1f, 0f);
            var middle = new Vector2(0.5f, 0.5f);
            for (var i = 0; i < boxes.Length; i++)
            {
                var back = MakeImage("Slot" + (i + 1), root, new Color(0f, 0f, 0f, 0.55f), corner, Vector2.zero, new Vector2(SlotSize, SlotSize), corner);
                var box = new SlotBox { Rect = back.rectTransform };
                box.Icon = MakeImage("Icon", box.Rect, Color.white, middle, Vector2.zero, new Vector2(SlotSize - 12f, SlotSize - 12f), middle);
                box.Frame = new[]
                {
                    Side(box.Rect, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 3)), Side(box.Rect, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 3)),
                    Side(box.Rect, new Vector2(0, 0), new Vector2(0, 1), new Vector2(3, 0)), Side(box.Rect, new Vector2(1, 0), new Vector2(1, 1), new Vector2(3, 0)),
                };
                box.Key = MakeText("Key", box.Rect, 24, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(7, -6), new Vector2(30, 20), new Vector2(0, 1));
                box.Key.text = (i + 1).ToString();
                box.Left = MakeText("Left", box.Rect, 24, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-6, 5), new Vector2(40, 22), new Vector2(1, 0));
                boxes[i] = box;
            }
            nameText = MakeText("ItemName", root, 24, TextAnchor.LowerRight, corner, new Vector2(-Margin, Margin + SlotSize + 14f), new Vector2(600, 30), corner);
            noticeText = MakeText("Notice", root, 24, TextAnchor.MiddleCenter, middle, new Vector2(0, -120), new Vector2(900, 40), middle);
            var back2 = MakeImage("ProductCard", root, new Color(0f, 0f, 0f, 0.62f), middle, new Vector2(0, -62), new Vector2(600, 90), new Vector2(0.5f, 1f));
            card = back2.rectTransform;
            cardText = MakeText("Product", card, 24, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(900, 90), middle);
            cardText.font = GameText.UiFont;
            cardText.fontSize = 28;
            cardText.lineSpacing = 1.1f;
            cardText.color = new Color(0.95f, 0.95f, 0.88f);
            canvas.enabled = false;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private static Sprite Icon(string name)
        {
            var texture = Resources.Load<Texture2D>("ItemIcons/" + name);
            return texture == null ? null : Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private void LateUpdate()
        {
            var me = PlayerItems.Local;
            var health = PlayerHealth.Local;
            HudCanvas.Follow(canvas);
            canvas.enabled = me != null && me.IsSpawned && health != null && !health.IsDead.Value && !CctvView.Viewing;
            if (!canvas.enabled) return;
            UpdateSlots(me);
            var beacon = me.BeaconLeft;
            if (beacon > 0f) { noticeText.text = GameText.Format("items.beaconCount", Mathf.CeilToInt(beacon)); noticeText.color = new Color(0.5f, 0.9f, 1f); noticeUntil = Time.time + 0.2f; }
            noticeText.enabled = Time.time < noticeUntil;
            UpdateTags(me);
            var looker = PlayerInteractor.Local;
            var product = looker != null && looker.Target is ShopShelfItem or ContractNote ? looker.Target : null;
            if (card.gameObject.activeSelf != (product != null)) card.gameObject.SetActive(product != null);
            // (a message steps aside for the card)
            noticeText.rectTransform.anchoredPosition = new Vector2(0f, product != null ? -80f - card.sizeDelta.y : -120f);
            if (product == null) return;
            var info = product.HoverInfo(looker);
            if (cardText.text == info) return;
            cardText.text = info;
            card.sizeDelta = new Vector2(cardText.preferredWidth + 36f, cardText.preferredHeight + 18f);
        }

        private void UpdateSlots(PlayerItems me)
        {
            var count = Mathf.Clamp(me.Slots.Value, 0, boxes.Length);
            for (var i = 0; i < boxes.Length; i++)
            {
                var box = boxes[i];
                var on = i < count;
                if (box.Rect.gameObject.activeSelf != on) box.Rect.gameObject.SetActive(on);
                if (!on) continue;
                var kind = (int)me.ItemAt(i);
                var picked = i == me.Selected;
                var sprite = kind < icons.Length ? icons[kind] : null;
                box.Rect.anchoredPosition = new Vector2(-Margin - (count - 1 - i) * (SlotSize + SlotGap), Margin + (picked ? 6f : 0f));
                box.Icon.enabled = sprite != null;
                box.Icon.sprite = sprite;
                box.Icon.color = new Color(1f, 1f, 1f, picked ? 1f : 0.75f);
                // (what can be used more than once: how often still)
                var left = me.UsesLeft(i);
                if (box.Left.enabled != left > 0) box.Left.enabled = left > 0;
                if (left > 0) box.Left.text = left.ToString();
                box.Left.color = left == 1 ? new Color(1f, 0.5f, 0.4f) : picked ? Lit : new Color(0.95f, 0.95f, 0.88f, 0.8f);
                foreach (var side in box.Frame) side.color = picked ? Lit : Unlit;
                box.Key.color = picked ? Lit : new Color(Unlit.r, Unlit.g, Unlit.b, 0.7f);
            }
            var held = me.ItemAt(me.Selected);
            var age = Time.time - me.SelectedAt;
            nameText.enabled = held != ItemKind.None && age < NameSeconds;
            if (!nameText.enabled) return;
            nameText.text = GameText.Get(PlayerItems.NameKey(held)) + "  [ R ]";
            nameText.color = new Color(Lit.r, Lit.g, Lit.b, Mathf.Clamp01((NameSeconds - age) / 0.5f));
        }

        // ---------- multimeter ----------

        private void UpdateTags(PlayerItems me)
        {
            readings.Clear();
            var cam = Camera.main;
            if (me.HasMeter.Value && cam != null)
            {
                var eye = cam.transform.position;
                var aimed = PlayerInteractor.Local != null ? PlayerInteractor.Local.Target : null;
                foreach (var a in Appliance.All)
                    if (a != null && a != aimed && a.IsSpawned && !a.IsEmpty) Read(a, eye, GameText.Format("meter.watts", a.Remaining));
                // the fan crawler posing as a desk fan: the needle will not settle on it
                foreach (var m in TempMonster.All)
                    if (m != null && m.IsSpawned && m.Mode.Value == CreatureMode.Disguised) Read(m, eye, GameText.Get("meter.unknown"));
            }
            readings.Sort((a, b) => a.distance.CompareTo(b.distance));
            var used = 0;
            var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            foreach (var (distance, at, text) in readings)
            {
                if (used >= MaxTags) break;
                var screen = cam.WorldToScreenPoint(at);
                if (screen.z <= 0.1f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out var local) || !root.rect.Contains(local)) continue;
                while (tags.Count <= used) tags.Add(MakeTag());
                var tag = tags[used++];
                tag.Rect.gameObject.SetActive(true);
                tag.Rect.anchoredPosition = local;
                tag.Rect.localScale = Vector3.one * Mathf.Lerp(1.15f, 0.85f, distance / PlayerItems.MeterRange);
                tag.Group.alpha = Mathf.Clamp01(PlayerItems.MeterRange - distance);
                tag.Text.text = text;
            }
            for (var i = used; i < tags.Count; i++) tags[i].Rect.gameObject.SetActive(false);
        }

        private void Read(Component thing, Vector3 eye, string text)
        {
            const float near = PlayerItems.MeterRange + 2f;
            if ((thing.transform.position - eye).sqrMagnitude > near * near) return;
            if (!bodies.TryGetValue(thing, out var renderers))
            {
                if (bodies.Count > 300) bodies.Clear(); // (old maps' appliances)
                var shown = new List<Renderer>();
                foreach (var r in thing.GetComponentsInChildren<Renderer>()) if (r.enabled) shown.Add(r);
                bodies[thing] = renderers = shown.ToArray();
            }
            var bounds = new Bounds(thing.transform.position, Vector3.zero);
            var first = true;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            var distance = Vector3.Distance(bounds.center, eye);
            if (distance <= PlayerItems.MeterRange) readings.Add((distance, bounds.center, text));
        }

        private Tag MakeTag()
        {
            var middle = new Vector2(0.5f, 0.5f);
            var back = MakeImage("MeterTag", root, LcdBack, middle, Vector2.zero, new Vector2(92, 34), middle);
            back.transform.SetAsFirstSibling(); // under the slots and the notice
            var tag = new Tag { Rect = back.rectTransform, Group = back.gameObject.AddComponent<CanvasGroup>() };
            MakeImage("Edge", tag.Rect, Lcd, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(92, 3), new Vector2(0.5f, 0f));
            tag.Text = MakeText("Watts", tag.Rect, 24, TextAnchor.MiddleCenter, middle, new Vector2(0, 2), new Vector2(92, 30), middle);
            tag.Text.color = Lcd;
            return tag;
        }

        // ---------- building blocks ----------

        private static Image Side(RectTransform parent, Vector2 min, Vector2 max, Vector2 size)
        {
            var pivot = (min + max) / 2f;
            var image = MakeImage("Frame", parent, Unlit, pivot, Vector2.zero, size, pivot);
            image.rectTransform.anchorMin = min;
            image.rectTransform.anchorMax = max;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        private static Image MakeImage(string name, Transform parent, Color color, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Place(image.rectTransform, parent, anchor, position, size, pivot);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text MakeText(string name, Transform parent, int size, TextAnchor alignment, Vector2 anchor, Vector2 position, Vector2 box, Vector2 pivot)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            Place(text.rectTransform, parent, anchor, position, box, pivot);
            text.font = GameText.UiFont;
            text.fontSize = GameText.PixelSize(size);
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.75f);
            return text;
        }

        private static void Place(RectTransform rect, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
