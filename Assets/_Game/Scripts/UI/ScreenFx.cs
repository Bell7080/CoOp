using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // What happens to your own eyes, at the rim of the picture: sparks crawling in from the edges while you overload
    // a drink, reddening once it burns; the hem of the blanket ghost once it has you. The middle always stays clear.
    public sealed class ScreenFx : MonoBehaviour
    {
        private const int Bolts = 14;
        private static ScreenFx instance;
        public static ScreenFx Instance => instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => Ensure();

        public static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("ScreenFx");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ScreenFx>();
        }

        private Canvas canvas;
        private EdgeBolts sparks;
        private Hem hem;
        private Image wash;     // the snap camera's flash, the microwave's heat
        private float blindFrom, blindUntil;
        private float over;      // seconds of overload as this owner has felt it
        public float Shown { get; private set; }

        private void Awake()
        {
            var go = new GameObject("ScreenFxCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -5;   // under the HUD
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            sparks = new GameObject("Sparks", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<EdgeBolts>();
            var rect = sparks.rectTransform;
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            sparks.raycastTarget = false;
            hem = new GameObject("Hem", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Hem>();
            hem.rectTransform.SetParent(go.transform, false);
            hem.rectTransform.anchorMin = Vector2.zero;
            hem.rectTransform.anchorMax = Vector2.one;
            hem.rectTransform.offsetMin = hem.rectTransform.offsetMax = Vector2.zero;
            hem.rectTransform.SetAsFirstSibling();
            hem.raycastTarget = false;
            wash = new GameObject("Wash", typeof(RectTransform)).AddComponent<Image>();
            wash.rectTransform.SetParent(go.transform, false);
            wash.rectTransform.anchorMin = Vector2.zero;
            wash.rectTransform.anchorMax = Vector2.one;
            wash.rectTransform.offsetMin = wash.rectTransform.offsetMax = Vector2.zero;
            wash.raycastTarget = false;
            wash.enabled = false;
            canvas.enabled = false;
        }

        // White-out, clearing over the last two thirds of it (TempMonster.V36, the snap camera).
        public static void Blind(float seconds)
        {
            Ensure();
            instance.blindFrom = Time.time;
            instance.blindUntil = Mathf.Max(instance.blindUntil, Time.time + seconds);
        }

        // True while there is something to show.
        private bool Wash()
        {
            var white = 0f;
            if (Time.time < blindUntil) white = Mathf.Clamp01((blindUntil - Time.time) / Mathf.Max(0.05f, (blindUntil - blindFrom) * 0.66f));
            var heat = Gameplay.TempMonster.LocalHeat;
            wash.enabled = white > 0f || heat > 0.01f;
            if (!wash.enabled) return false;
            wash.color = white > 0f ? new Color(1f, 1f, 0.98f, white * 0.97f)
                : new Color(1f, 0.42f, 0.1f, heat * (0.2f + 0.1f * Mathf.Sin(Time.time * Mathf.Lerp(6f, 22f, heat))));
            return true;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Update()
        {
            var nose = PlayerNose.Local;
            var on = nose != null && nose.IsSpawned && nose.Overload.Value && nose.Flow.Value == PlayerNose.FlowIn;
            over = on ? over + Time.deltaTime : Mathf.Max(0f, over - Time.deltaTime);
            Shown = Mathf.MoveTowards(Shown, on ? 1f : 0f, Time.deltaTime * (on ? 5f : 6f));
            HudCanvas.Follow(canvas);
            var wrapper = Gameplay.TempMonster.LocalWrapper;
            if (wrapper != null) hem.Cloth = wrapper.ClothTexture;
            hem.Tick(wrapper != null);
            sparks.enabled = Shown > 0f;
            canvas.enabled = Wash() | (Shown > 0f || hem.Drawn > 0f);
            if (Shown <= 0f) return;
            var burn = Mathf.Clamp01((over - Gameplay.Suction.OverloadSafe + 1f) / 1.5f);   // (warns a second early)
            sparks.color = Color.Lerp(new Color(0.8f, 1f, 1f, 0.9f), new Color(1f, 0.45f, 0.25f, 0.95f), burn);
            sparks.Tick(Shown * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(over / Gameplay.Suction.OverloadSafe)));
        }

        // Cloth pulled over the head: plaid all round a ragged hole that breathes and sways.
        public sealed class Hem : MaskableGraphic
        {
            private const int Folds = 28;
            public Texture Cloth;
            public float Drawn { get; private set; }
            public override Texture mainTexture => Cloth != null ? Cloth : base.mainTexture;
            private float next;

            public void Tick(bool on)
            {
                Drawn = Mathf.MoveTowards(Drawn, on ? 1f : 0f, Time.deltaTime * (on ? 4f : 5f));
                if (enabled != Drawn > 0f) enabled = Drawn > 0f;
                if (Drawn <= 0f || Time.unscaledTime < next) return;
                next = Time.unscaledTime + 0.05f;
                SetAllDirty();
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var r = rectTransform.rect;
                var t = Time.unscaledTime;
                var sway = new Vector2(Mathf.Sin(t * 2.3f) * 0.03f * r.width, Mathf.Sin(t * 1.7f) * 0.03f * r.height);
                var breath = 1f + 0.04f * Mathf.Sin(t * 5f);
                var open = Mathf.Lerp(1.5f, 0.66f, Drawn) * breath;
                for (var i = 0; i <= Folds; i++)
                {
                    var a = i / (float)Folds * Mathf.PI * 2f;
                    var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var k = i % Folds;
                    var ragged = 1f + (k % 2 == 0 ? 0.07f : -0.05f) + 0.05f * Mathf.Sin(k * 2.7f + t * 2f);
                    var inner = r.center + sway + Vector2.Scale(way, r.size * 0.5f) * (open * ragged);
                    var outer = r.center + Vector2.Scale(way, r.size) * 1.1f;
                    var u = 0.02f + 0.46f * Mathf.PingPong(k / 4f, 1f);   // (the plain plaid of the sheet, clear of the face)
                    var fold = k % 2 == 0 ? 0.42f : 0.26f;                 // (it is dark under there)
                    vh.AddVert(inner, new Color(fold, fold, fold, 1f), new Vector2(u, 0.78f));
                    vh.AddVert(outer, new Color(0.08f, 0.08f, 0.08f, 1f), new Vector2(u, 0.98f));
                    if (i == 0) continue;
                    var v = i * 2;
                    vh.AddTriangle(v - 2, v - 1, v + 1);
                    vh.AddTriangle(v - 2, v + 1, v);
                }
            }
        }

        // Jagged strips growing inwards from the rim, redrawn about 20 times a second.
        public sealed class EdgeBolts : MaskableGraphic
        {
            private float next, level;
            private int seed;

            public void Tick(float strength)
            {
                level = strength;
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 0.05f;
                seed = Random.Range(0, 1 << 20);
                SetVerticesDirty();
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var r = rectTransform.rect;
                var random = new System.Random(seed);
                float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
                var count = Mathf.CeilToInt(Bolts * level);
                for (var i = 0; i < count; i++)
                {
                    var side = random.Next(4);
                    var along = R(0f, 1f);
                    Vector2 at = side switch
                    {
                        0 => new Vector2(r.xMin, Mathf.Lerp(r.yMin, r.yMax, along)),
                        1 => new Vector2(r.xMax, Mathf.Lerp(r.yMin, r.yMax, along)),
                        2 => new Vector2(Mathf.Lerp(r.xMin, r.xMax, along), r.yMin),
                        _ => new Vector2(Mathf.Lerp(r.xMin, r.xMax, along), r.yMax),
                    };
                    var way = (r.center - at).normalized;
                    var length = R(0.06f, 0.2f) * r.height * level;
                    var steps = 5;
                    var width = R(3f, 7f);
                    for (var s = 0; s < steps; s++)
                    {
                        var kink = new Vector2(-way.y, way.x) * R(-0.35f, 0.35f) * length;
                        var to = at + way * (length / steps) + kink / steps * 2.4f;
                        Strip(vh, at, to, width * (1f - s / (float)steps), width * (1f - (s + 1) / (float)steps));
                        if (s == 1 || s == 3) Strip(vh, to, to + (way + new Vector2(R(-1f, 1f), R(-1f, 1f))).normalized * length * 0.25f, width * 0.45f, 0.4f);
                        at = to;
                    }
                }
            }

            private void Strip(VertexHelper vh, Vector2 a, Vector2 b, float wa, float wb)
            {
                var d = (b - a).normalized;
                var n = new Vector2(-d.y, d.x);
                var i = vh.currentVertCount;
                vh.AddVert(a + n * wa * 0.5f, color, Vector2.zero);
                vh.AddVert(a - n * wa * 0.5f, color, Vector2.zero);
                vh.AddVert(b - n * wb * 0.5f, color, Vector2.zero);
                vh.AddVert(b + n * wb * 0.5f, color, Vector2.zero);
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i, i + 2, i + 3);
            }
        }
    }
}
