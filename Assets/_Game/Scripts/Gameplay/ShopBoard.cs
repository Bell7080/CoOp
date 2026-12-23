using CoOpHorror.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.Gameplay
{
    // World-space text for the shop: posters, price tags, the money board, the pachinko slot values. Built at
    // runtime on every peer (localised). Faces this transform's +Z.
    public sealed class ShopBoard : MonoBehaviour
    {
        public const float PixelsPerMetre = 400f;

        public string TextKey;          // a GameText key, or empty
        public bool ShowMoney;          // appends the team's money (store.moneyBoard)
        public Vector2 Size = new(1f, 0.3f);
        public int FontSize = 40;
        public Color Color = Color.white;
        public bool Blink;              // neon flicker
        public string FixedText;        // shown as is (numbers), when there is no key
        public bool PriceTag;           // a shelf price tag: the product's price
        public ShopGood TagGood;
        public int Arg = int.MinValue;  // formats TextKey with this number when set
        public string MoneyKey = "store.moneyBoard";
        public TextAnchor Align = TextAnchor.MiddleCenter;

        private Text text;
        private int shownMoney = int.MinValue;

        private void Start()
        {
            text = Make(transform, Vector3.zero, Size, FontSize, Color);
            text.alignment = Align;
            // sign sizes were picked for a narrower face: worded signs come down to fit their paper, numbers stay full size
            if (!string.IsNullOrEmpty(TextKey)) text.fontSize = Mathf.RoundToInt(FontSize * 0.85f);
            if (!string.IsNullOrEmpty(TextKey)) text.text = Arg != int.MinValue ? GameText.Format(TextKey, Arg) : GameText.Get(TextKey);
            else if (PriceTag) // the LCD tag in front of a product (its name is on hover)
            {
                // a sale's two lines shrink to stay on the little screen
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 5;
                text.resizeTextMaxSize = FontSize;
                ShowPrice();
            }
            else if (!string.IsNullOrEmpty(FixedText)) text.text = FixedText;
        }

        private void Update()
        {
            if (text == null) return;
            if (PriceTag) ShowPrice();
            if (ShowMoney && shownMoney != ShopFlow.Money)
            {
                shownMoney = ShopFlow.Money;
                text.text = GameText.Format(MoneyKey, shownMoney);
            }
            if (Blink)
            {
                var flicker = Mathf.PerlinNoise(Time.time * 3f, transform.position.x) > 0.25f ? 1f : 0.35f;
                text.color = new Color(Color.r * flicker, Color.g * flicker, Color.b * flicker, Color.a);
            }
        }

        // What it costs the player looking at this screen (the slot pouch gets dearer with every one you own).
        // On sale it turns red with the discount; out of stock it says so.
        private string shownTag;
        private void ShowPrice()
        {
            var item = ShopShelfItem.Of(TagGood);
            var price = item != null ? item.PriceFor(CoOpHorror.Player.PlayerItems.Local) : ShopShelfItem.PriceFor(TagGood, CoOpHorror.Player.PlayerItems.Local);
            var sale = item != null && item.IsSpawned ? item.SalePercent.Value : 0;
            var tag = item != null && item.SoldOut ? GameText.Get("store.soldOut") : sale > 0 ? GameText.Format("store.saleTag", sale, price) : "$" + price;
            if (shownTag == tag) return;
            shownTag = tag;
            text.text = tag;
            text.color = item != null && item.SoldOut ? new Color(0.5f, 0.5f, 0.5f) : sale > 0 ? new Color(1f, 0.3f, 0.25f) : Color;
        }

        // A text box of `size` metres centred on localPosition, facing the parent's +Z.
        public static Text Make(Transform parent, Vector3 localPosition, Vector2 size, int fontSize, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // UI faces its -Z: turn it to +Z
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f; // outline glyphs stay sharp up close
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size * PixelsPerMetre;
            rect.localScale = Vector3.one / PixelsPerMetre;
            var label = new GameObject("Label", typeof(RectTransform));
            var lr = (RectTransform)label.transform;
            lr.SetParent(rect, false);
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = lr.offsetMax = Vector2.zero;
            var t = label.AddComponent<Text>();
            t.font = GameText.UiFont;
            t.fontSize = fontSize;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            label.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }
    }
}
