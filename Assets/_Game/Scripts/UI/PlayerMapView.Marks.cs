using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.Map;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // Marks put on the Tab map with a click (v0.27): danger, an appliance, a meeting point. Standing still with the
    // map up, the mouse moves a pointer over the monitor instead of the view; the three buttons along the bottom (or
    // the wheel) pick the kind; a click puts one there for the whole team, a click on your own takes it away. While
    // walking, or with a button already held (sucking something), the mouse keeps doing what it always does.
    public sealed partial class PlayerMapView
    {
        private const float PointerSpeed = 0.55f;       // screen pixels per mouse count
        private const float StripY = -208f, StripStep = 118f, StripWidth = 108f, StripHeight = 30f;
        private const float MarkReach = 16f;            // pixels: a click this near your own mark removes it

        // The mouse belongs to the map now (FirstPersonController.GameplayInputReady is false meanwhile).
        public static bool Pointing { get; private set; }
        public static bool AutomationOpen;              // development checks: as if Tab were held
        public static PlayerMapView Instance => instance;
        public bool IsOpen => open;
        public MarkKind Picked { get; private set; } = MarkKind.Danger;

        private Vector2 pointer;
        private Image pointerDot;
        private bool mouseBusy;
        private bool automationClick;
        private readonly Image[] strip = new Image[3];
        private readonly List<(Image back, Text sign)> teamMarks = new();

        private static readonly Color[] MarkColors = { new(1f, 0.32f, 0.25f), new(1f, 0.88f, 0.3f), new(0.4f, 1f, 0.55f) };
        private static readonly string[] MarkSigns = { "!", "W", "+" };
        private static readonly string[] MarkNames = { "map.markDanger", "map.markAppliance", "map.markMeet" };
        private static Sprite MarkSprite(int i) => i == 0 ? arrow : i == 1 ? diamond : circle;

        private void BuildPointer(RectTransform screen)
        {
            for (var i = 0; i < strip.Length; i++)
            {
                var at = new Vector2((i - 1) * StripStep, StripY);
                strip[i] = MakeImage("Pick" + i, screen, white);
                strip[i].rectTransform.anchoredPosition = at;
                strip[i].rectTransform.sizeDelta = new Vector2(StripWidth, StripHeight);
                var icon = MakeImage("Icon", strip[i].rectTransform, MarkSprite(i));
                icon.color = MarkColors[i];
                icon.rectTransform.sizeDelta = new Vector2(16f, 16f);
                icon.rectTransform.anchoredPosition = new Vector2(-34f, 0f);
                var label = MakeText("Name", strip[i].rectTransform, 18, TextAnchor.MiddleLeft);
                label.rectTransform.sizeDelta = new Vector2(70f, StripHeight);
                label.rectTransform.anchoredPosition = new Vector2(14f, 0f);
                label.text = GameText.Get(MarkNames[i]);
                label.color = MarkColors[i];
            }
            pointerDot = MakeImage("Pointer", screen, null);
            pointerDot.color = Color.clear;
            foreach (var size in new[] { new Vector2(18f, 2f), new Vector2(2f, 18f) })
            {
                var bar = MakeImage("Bar", pointerDot.rectTransform, white);
                bar.rectTransform.sizeDelta = size;
                bar.color = new Color(1f, 1f, 1f, 0.95f);
            }
        }

        private void UpdatePointer()
        {
            var m = Mouse.current;
            var k = Keyboard.current;
            var down = m != null && (m.leftButton.isPressed || m.rightButton.isPressed);
            if (!open) { Pointing = false; mouseBusy = down; pointer = Vector2.zero; return; }
            if (mouseBusy && !down) mouseBusy = false;
            var walking = k != null && !AutomationOpen && (k.wKey.isPressed || k.aKey.isPressed || k.sKey.isPressed || k.dKey.isPressed);
            var was = Pointing;
            Pointing = !mouseBusy && !walking;
            // a click that began while walking belongs to the world until it is let go
            if (Pointing && !was && down) { mouseBusy = true; Pointing = false; }
            if (Pointing && m != null && !AutomationOpen)
            {
                pointer += m.delta.ReadValue() * PointerSpeed;
                var wheel = m.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) Picked = (MarkKind)(1 + ((int)Picked - 1 + (wheel < 0f ? 1 : 2)) % 3);
            }
            pointer = new Vector2(Mathf.Clamp(pointer.x, -ScreenWidth / 2f + 12f, ScreenWidth / 2f - 12f), Mathf.Clamp(pointer.y, -ScreenHeight / 2f + 12f, ScreenHeight / 2f - 12f));
            var click = automationClick || (Pointing && m != null && m.leftButton.wasPressedThisFrame);
            automationClick = false;
            if (click) Click();
        }

        private void Click()
        {
            for (var i = 0; i < strip.Length; i++)
            {
                var away = pointer - new Vector2((i - 1) * StripStep, StripY);
                if (Mathf.Abs(away.x) > StripWidth / 2f || Mathf.Abs(away.y) > StripHeight / 2f) continue;
                Picked = (MarkKind)(i + 1);
                return;
            }
            if (StageMap.Instance == null || !StageMap.Instance.IsSpawned) return;
            StageMap.Instance.RequestMark(Picked, ToWorld(pointer), MarkReach / PixelsPerMeter);
        }

        // Screen pixels (from the middle) to the spot in the building, on the floor shown.
        private Vector3 ToWorld(Vector2 at)
        {
            var on = (Vector2)(Quaternion.Inverse(turn.localRotation) * at) - map.anchoredPosition;
            return new Vector3(on.x / PixelsPerMeter, shownFloor == 1 ? UpperFloorFeet + 1f : 0f, on.y / PixelsPerMeter);
        }

        // Development checks: the pointer over this spot, and a click with this kind.
        public void AutomationClickAt(MarkKind kind, Vector3 world)
        {
            Picked = kind;
            pointer = turn.localRotation * (ToUi(world.x, world.z) + map.anchoredPosition);
            automationClick = true;
        }

        private void DrawTeamMarks(Quaternion upright, float pulse)
        {
            pointerDot.gameObject.SetActive(Pointing);
            pointerDot.rectTransform.anchoredPosition = pointer;
            for (var i = 0; i < strip.Length; i++) strip[i].color = (int)Picked - 1 == i ? new Color(MarkColors[i].r * 0.32f, MarkColors[i].g * 0.32f, MarkColors[i].b * 0.32f, 0.97f) : new Color(0f, 0.08f, 0.04f, 0.8f);

            var drawn = 0;
            var stage = StageMap.Instance;
            if (stage != null && stage.IsSpawned)
                foreach (var mark in stage.TeamMarks)
                {
                    var kind = Mathf.Clamp((int)mark.Kind - 1, 0, 2);
                    var floor = OnUpper(mark.Position + Vector3.up * 0.6f) ? 1 : 0;
                    while (teamMarks.Count <= drawn)
                    {
                        var made = MakeImage("TeamMark", floors[0], circle);
                        var sign = MakeText("Sign", made.rectTransform, 14, TextAnchor.MiddleCenter);
                        sign.rectTransform.sizeDelta = new Vector2(20f, 20f);
                        sign.color = new Color(0.02f, 0.05f, 0.03f, 1f);
                        teamMarks.Add((made, sign));
                    }
                    var (back, text) = teamMarks[drawn++];
                    if (back.rectTransform.parent != floors[floor]) back.rectTransform.SetParent(floors[floor], false);
                    back.gameObject.SetActive(true);
                    back.rectTransform.SetAsLastSibling();
                    back.sprite = MarkSprite(kind);
                    back.rectTransform.sizeDelta = Vector2.one * (kind == 0 ? 25f : 23f);
                    back.rectTransform.localRotation = upright;
                    back.rectTransform.anchoredPosition = ToUi(mark.Position.x, mark.Position.z);
                    back.color = MarkColors[kind] * new Color(1f, 1f, 1f, 0.75f + 0.25f * pulse);
                    text.text = MarkSigns[kind];
                    text.rectTransform.anchoredPosition = new Vector2(0f, kind == 0 ? -2.5f : 0f);
                }
            for (var i = drawn; i < teamMarks.Count; i++) if (teamMarks[i].back != null) teamMarks[i].back.gameObject.SetActive(false);
        }
    }
}
