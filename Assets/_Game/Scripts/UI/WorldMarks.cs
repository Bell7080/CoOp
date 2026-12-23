using System.Collections.Generic;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // Rings drawn over the world: where a teammate points (their colour, as long as they do), and what a ghost is about to
    // play a prank on. Out of view a mark sits on the edge of the screen on its side. Never says what is there.
    public sealed class WorldMarks : MonoBehaviour
    {
        private sealed class Mark { public Object Owner; public Vector3 At; public Color Color; public float Born; public Image Ring, Dot; }

        private static WorldMarks instance;
        private static Sprite ring, dot;
        private Canvas canvas;
        private readonly List<Mark> marks = new();
        private Mark ghost;

        public static int Count { get { return instance == null ? 0 : instance.marks.Count; } }

        private static WorldMarks Ensure()
        {
            if (instance != null) return instance;
            instance = new GameObject("WorldMarks").AddComponent<WorldMarks>();
            DontDestroyOnLoad(instance.gameObject);
            return instance;
        }

        // One ring per owner: it follows for as long as it is held (the colour is taken from the first call) and goes
        // the moment it is let go.
        public static void Hold(Object owner, Vector3 at, Color color)
        {
            var self = Ensure();
            var mark = self.marks.Find(m => ReferenceEquals(m.Owner, owner));
            if (mark == null) { mark = self.Make(at, color); mark.Owner = owner; self.marks.Add(mark); }
            mark.At = at;
        }

        public static void Release(Object owner)
        {
            if (instance == null) return;
            var i = instance.marks.FindIndex(m => ReferenceEquals(m.Owner, owner));
            if (i < 0) return;
            instance.Drop(instance.marks[i]);
            instance.marks.RemoveAt(i);
        }

        // The ghost's current target (null: none).
        public static void Ghost(Vector3? at)
        {
            if (at == null && instance == null) return;
            var self = Ensure();
            if (at == null)
            {
                if (self.ghost != null) { self.Drop(self.ghost); self.ghost = null; }
                return;
            }
            self.ghost ??= self.Make(at.Value, new Color(0.7f, 0.85f, 1f, 0.55f));
            self.ghost.At = at.Value;
        }

        private void Awake()
        {
            var go = new GameObject("WorldMarksCanvas", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -3;
            ring = MakeSprite(0.72f);
            dot = MakeSprite(0f);
        }

        private Mark Make(Vector3 at, Color color) => new()
        {
            At = at, Color = color, Born = Time.time, Ring = MakeImage("Ring", ring), Dot = MakeImage("Dot", dot),
        };

        private void Drop(Mark m) { Destroy(m.Ring.gameObject); Destroy(m.Dot.gameObject); }

        private Image MakeImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            return image;
        }

        private void LateUpdate()
        {
            HudCanvas.Follow(canvas);
            canvas.enabled = !FirstPersonController.ViewLocked;
            var cam = Camera.main;
            for (var i = marks.Count - 1; i >= 0; i--)
            {
                if (marks[i].Owner == null) { Drop(marks[i]); marks.RemoveAt(i); continue; } // (left the game)
                if (cam != null) Draw(marks[i], cam);
            }
            if (ghost != null && cam != null) Draw(ghost, cam);
        }

        private void Draw(Mark m, Camera cam)
        {
            var screen = ((RectTransform)canvas.transform).rect.size;
            var size = screen.y / 900f;
            var p = cam.WorldToViewportPoint(m.At);
            var q = new Vector2(p.x - 0.5f, p.y - 0.5f);
            if (p.z < 0f) { q = -q; if (q.sqrMagnitude < 0.25f) q = (q.sqrMagnitude < 1e-6f ? Vector2.down : q.normalized) * 0.5f; }
            var margin = 0.46f;
            var past = Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y)) / margin;
            var off = p.z < 0f || past > 1f;
            if (off && past > 0f) q /= Mathf.Max(past, 1f);
            var at = new Vector2((q.x + 0.5f) * screen.x, (q.y + 0.5f) * screen.y);
            var age = Time.time - m.Born;
            var pop = 1f + 1.2f * Mathf.Exp(-age * 9f);
            var color = m.Color;
            color.a *= (0.75f + 0.25f * Mathf.Sin(Time.time * 7f));
            m.Ring.color = m.Dot.color = color;
            m.Ring.rectTransform.sizeDelta = Vector2.one * (off ? 26f : 38f) * size * pop;
            m.Dot.rectTransform.sizeDelta = Vector2.one * (off ? 12f : 8f) * size;
            m.Ring.rectTransform.anchoredPosition = m.Dot.rectTransform.anchoredPosition = at;
        }

        private static Sprite MakeSprite(float hole)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var r = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f);
                var a = Mathf.Clamp01((0.96f - r) * n / 4f) * (hole > 0f ? Mathf.Clamp01((r - hole) * n / 4f) : 1f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * 0.5f);
        }
    }
}
