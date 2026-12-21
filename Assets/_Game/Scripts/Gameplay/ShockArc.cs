using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A burst of electricity from one point to another (the discharge nose, the defibrillator pads): jagged
    // arcs and a flash of light, then sparks crawling over the stunned creature. Local presentation only.
    public sealed class ShockArc : MonoBehaviour
    {
        private const float BoltSeconds = 0.4f;
        private const int Points = 12, Lines = 4;
        private static Material material;

        private readonly LineRenderer[] lines = new LineRenderer[Lines];
        private Light flash;
        private Vector3 from, to;
        private TempMonster victim;
        private float start, crawl, nextShape;

        public static void Play(Vector3 from, Vector3 to, TempMonster victim, float crawlSeconds)
        {
            var arc = new GameObject("ShockArc").AddComponent<ShockArc>();
            arc.from = from;
            arc.to = to;
            arc.victim = victim;
            arc.crawl = victim != null ? crawlSeconds : 0f;
            ProtoAudio.Play(ProtoSound.Zap, to, 1f);
        }

        private void Awake()
        {
            start = Time.time;
            if (material == null)
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "ShockArc (runtime)" };
            material.SetColor("_BaseColor", new Color(0.7f, 0.95f, 1f));
            for (var i = 0; i < Lines; i++)
            {
                var go = new GameObject("Bolt");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.useWorldSpace = true;
                line.positionCount = Points;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.numCapVertices = 0;
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.6f, 1f), new Keyframe(1f, 0.6f)); // thin at the nose: it starts right at the eye
                lines[i] = line;
            }
            flash = new GameObject("Flash").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point;
            flash.color = new Color(0.55f, 0.85f, 1f);
            flash.range = 6f;
            flash.shadows = LightShadows.None;
        }

        private void Update()
        {
            var age = Time.time - start;
            var bolt = age < BoltSeconds;
            if (age >= BoltSeconds + crawl || (!bolt && (victim == null || !victim.IsSpawned || victim.Mode.Value != CreatureMode.Stunned)))
            {
                Destroy(gameObject);
                return;
            }
            if (Time.time < nextShape) return;
            nextShape = Time.time + 0.035f;
            if (bolt)
            {
                var fade = 1f - age / BoltSeconds;
                for (var i = 0; i < Lines; i++) Shape(lines[i], from, to, 0.16f, Mathf.Lerp(0.008f, i == 0 ? 0.035f : 0.016f, fade));
                flash.transform.position = Vector3.Lerp(from, to, 0.7f);
                flash.intensity = 9f * fade * Random.Range(0.6f, 1f);
                return;
            }
            // short sparks hopping over the creature's real surface
            var centre = victim.transform.position + victim.transform.up * (victim.EyeHeight * 0.6f);
            for (var i = 0; i < Lines; i++)
            {
                var a = victim.NosePoint(centre + Random.onUnitSphere * 1.6f);
                var b = victim.NosePoint(a + Random.insideUnitSphere * 0.5f);
                Shape(lines[i], a, b, 0.09f, 0.014f);
            }
            flash.transform.position = centre;
            flash.intensity = Random.Range(0.3f, 1.8f);
        }

        private static void Shape(LineRenderer line, Vector3 a, Vector3 b, float jag, float width)
        {
            line.widthMultiplier = width;
            for (var i = 0; i < Points; i++)
            {
                var t = i / (Points - 1f);
                var p = Vector3.Lerp(a, b, t);
                if (i > 0 && i < Points - 1) p += Random.insideUnitSphere * (jag * Mathf.Sin(t * Mathf.PI));
                line.SetPosition(i, p);
            }
        }
    }
}
