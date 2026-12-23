using CoOpHorror.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.Gameplay
{
    // A result floating up from a machine (everyone sees it): "꽝...", "$50 잭팟!". Local presentation only.
    public sealed class ShopPopup : MonoBehaviour
    {
        public const float Seconds = 2.6f;
        private Text text;
        private Color color;
        private float start, size;
        private Vector3 origin;

        public static void Show(Vector3 position, string message, Color color, float size = 1f)
        {
            var go = new GameObject("ShopPopup");
            go.transform.position = position;
            var popup = go.AddComponent<ShopPopup>();
            popup.origin = position;
            popup.color = color;
            popup.start = Time.time;
            popup.size = size;
            popup.text = ShopBoard.Make(go.transform, Vector3.zero, new Vector2(1.6f, 0.4f), 38, color);
            popup.text.text = message;
            popup.Face();
        }

        private void Face()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var away = transform.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(-away.normalized); // +Z towards the viewer
        }

        private void Update()
        {
            var age = Time.time - start;
            if (age >= Seconds) { Destroy(gameObject); return; }
            transform.position = origin + Vector3.up * (0.25f * age);
            Face();
            var a = Mathf.Clamp01((Seconds - age) / 0.6f);
            text.color = new Color(color.r, color.g, color.b, a);
            var pop = 1f + 0.25f * Mathf.Exp(-age * 8f);
            transform.localScale = Vector3.one * (pop * size);
        }
    }
}
