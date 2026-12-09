using CoOpHorror.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // Seven-segment odometer: each digit is a masked strip of 0..9,0 that scrolls, so a changing value rolls
    // through the digits like a mechanical counter (the ones digit turns continuously, a higher digit turns only
    // while every digit under it passes 9). Unlit "8" segments sit dim behind each digit. Presentation only.
    public sealed class RollingNumber
    {
        public readonly RectTransform Root;
        private readonly RectTransform[] strips;
        private readonly Text[][] faces;
        private readonly Text[] ghosts;
        private readonly float cellHeight;
        private Color color = Color.white;
        private float shown = -1f;

        public float Width { get; }
        public float Height => cellHeight;

        public RollingNumber(Transform parent, string name, int digits, int size, Vector2 anchor, Vector2 position, Vector2 pivot)
        {
            var font = GameText.NumberFont != null ? GameText.NumberFont : GameText.UiFont;
            var cellWidth = Mathf.Round(size * 0.86f);
            cellHeight = Mathf.Round(size * 1.18f);
            Width = cellWidth * digits;
            var root = new GameObject(name, typeof(RectTransform));
            Root = root.GetComponent<RectTransform>();
            Root.SetParent(parent, false);
            Root.anchorMin = Root.anchorMax = anchor;
            Root.pivot = pivot;
            Root.anchoredPosition = position;
            Root.sizeDelta = new Vector2(Width, cellHeight);

            strips = new RectTransform[digits];
            faces = new Text[digits][];
            ghosts = new Text[digits];
            for (var i = 0; i < digits; i++)
            {
                // i = 0 is the leftmost (highest) digit
                var cell = new GameObject("Digit" + i, typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
                cell.SetParent(Root, false);
                cell.anchorMin = cell.anchorMax = new Vector2(0f, 0.5f);
                cell.pivot = new Vector2(0f, 0.5f);
                cell.anchoredPosition = new Vector2(i * cellWidth, 0f);
                cell.sizeDelta = new Vector2(cellWidth, cellHeight);

                ghosts[i] = Face(cell, "Ghost", "8", font, size, cellWidth);
                ghosts[i].rectTransform.anchorMin = ghosts[i].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                ghosts[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
                ghosts[i].rectTransform.anchoredPosition = Vector2.zero;

                var strip = new GameObject("Strip", typeof(RectTransform)).GetComponent<RectTransform>();
                strip.SetParent(cell, false);
                strip.anchorMin = strip.anchorMax = new Vector2(0.5f, 1f);
                strip.pivot = new Vector2(0.5f, 1f);
                strip.sizeDelta = new Vector2(cellWidth, cellHeight * 11f);
                strips[i] = strip;
                faces[i] = new Text[11];
                for (var d = 0; d <= 10; d++)
                {
                    var face = Face(strip, "N" + d, (d % 10).ToString(), font, size, cellWidth);
                    // thicker strokes (2026-12-09 응태): the digit drawn again around itself in its own colour
                    var fat = face.gameObject.AddComponent<Outline>();
                    fat.effectDistance = new Vector2(1f, -1f) * Mathf.Max(1f, size * 0.035f);
                    fat.useGraphicAlpha = true;
                    face.rectTransform.anchorMin = face.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                    face.rectTransform.pivot = new Vector2(0.5f, 1f);
                    face.rectTransform.anchoredPosition = new Vector2(0f, -d * cellHeight);
                    faces[i][d] = face;
                }
            }
            Color = color;
        }

        private Text Face(Transform parent, string name, string value, Font font, int size, float width)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.rectTransform.sizeDelta = new Vector2(width, cellHeight);
            return text;
        }

        public Color Color
        {
            get => color;
            set
            {
                color = value;
                shown = -1f; // re-tint on the next Show
                foreach (var ghost in ghosts) ghost.color = new Color(value.r, value.g, value.b, value.a * 0.09f);
            }
        }

        // Shows `value` (may be fractional: the digits are caught mid-roll).
        public void Show(float value)
        {
            value = Mathf.Max(0f, value);
            if (Mathf.Abs(value - shown) < 0.0005f) return;
            shown = value;
            var digits = strips.Length;
            for (var i = 0; i < digits; i++)
            {
                var place = Mathf.Pow(10f, digits - 1 - i);
                var whole = Mathf.Floor(value / place);
                var digit = whole % 10f;
                var below = value - whole * place;                 // what the lower digits show
                var turn = place <= 1f ? below : Mathf.Clamp01(below - (place - 1f)); // only while they pass 9 -> 0
                strips[i].anchoredPosition = new Vector2(0f, (digit + turn) * cellHeight);
                // leading zeros stay dark: only the unlit "8" shows there
                var lit = place <= 1f || value >= place - 0.0001f ? 1f : 0f;
                var c = new Color(color.r, color.g, color.b, color.a * lit);
                foreach (var face in faces[i])
                {
                    face.color = c;
                    if (face.TryGetComponent<Outline>(out var fat)) fat.effectColor = new Color(c.r, c.g, c.b, 1f);
                }
            }
        }
    }
}
