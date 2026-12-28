using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Gameplay
{
    // What the shop's attack items look like in the air: drops of water, the harpoon's cord, the lightning. Local
    // presentation only, and nothing solid.
    public static class AttackFx
    {
        private static Material water, cord, bolt;

        private static Material Unlit(ref Material kept, string name, Color color)
        {
            if (kept != null) return kept;
            kept = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name + " (runtime)" };
            kept.SetColor("_BaseColor", color);
            return kept;
        }

        public static Material Water => Unlit(ref water, "AttackWater", new Color(0.42f, 0.7f, 0.86f));
        public static Material Cord => Unlit(ref cord, "AttackCord", new Color(0.12f, 0.12f, 0.13f));
        public static Material Bolt => Unlit(ref bolt, "AttackBolt", new Color(0.72f, 0.92f, 1f));

        public static LineRenderer Line(Transform parent, string name, Material material, float width, int points)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private static ParticleSystem Drops(string name, float life, float speed, float size)
        {
            var go = new GameObject(name);
            var drops = go.AddComponent<ParticleSystem>();
            drops.Stop();
            var main = drops.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.gravityModifier = 1f;
            main.maxParticles = 200;
            var emission = drops.emission;
            emission.rateOverTime = 0f;
            var look = go.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = Water;
            look.renderMode = ParticleSystemRenderMode.Stretch;
            look.lengthScale = 1.6f;
            look.velocityScale = 0.03f;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            return drops;
        }

        // Running off a wet creature (its emission is set by the creature).
        public static ParticleSystem Drips(Transform on)
        {
            var drops = Drops("Drips", 0.6f, 0.3f, 0.028f);
            drops.transform.SetParent(on, true);
            var shape = drops.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.38f;
            drops.Play();
            return drops;
        }

        // One squirt: a jet along the way, and a splash where it lands.
        public static void Squirt(Vector3 from, Vector3 to)
        {
            var way = to - from;
            var length = Mathf.Max(0.1f, way.magnitude);
            var jet = Drops("Squirt", 0.42f, 0f, 0.05f);
            jet.transform.position = from;
            var one = new ParticleSystem.EmitParams();
            const float flight = 0.28f;
            for (var i = 0; i < 46; i++)
            {
                one.position = from + way * (i / 46f * 0.35f) + Random.insideUnitSphere * 0.02f;
                // (up a little against the fall on the way)
                one.velocity = way / flight + Vector3.up * (9.81f * flight * 0.4f) + Random.insideUnitSphere * (0.05f * length / flight);
                one.startLifetime = Random.Range(flight * 0.6f, flight);
                jet.Emit(one, 1);
            }
            Object.Destroy(jet.gameObject, 1f);
            Splash(to, -way / length);
        }

        private static void Splash(Vector3 at, Vector3 back)
        {
            var drops = Drops("Splash", 0.55f, 2.4f, 0.045f);
            drops.transform.SetPositionAndRotation(at, Quaternion.LookRotation(back));
            var shape = drops.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 0.12f;
            var main = drops.main;
            main.startDelay = 0.16f;
            drops.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 34) });
            drops.Play();
            Object.Destroy(drops.gameObject, 1.2f);
        }

        // A burst going off: bolts all round and a flash.
        public static void Blast(Vector3 at, float reach, Color color, int bolts)
        {
            for (var i = 0; i < bolts; i++)
            {
                var way = Quaternion.Euler(Random.Range(-50f, 12f), i * 360f / bolts + Random.Range(-15f, 15f), 0f) * Vector3.forward;
                ElectricSpark.Bolt(at, at + way * (reach * Random.Range(0.45f, 0.95f)), 0.05f, Random.Range(0.18f, 0.4f));
            }
            for (var i = 0; i < 3; i++)
            {
                var way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y);
                ShockArc.Play(at, at + way * (reach * 0.6f), null, 0f);
            }
            var flash = new GameObject("BlastFlash").AddComponent<Light>();
            flash.transform.position = at + Vector3.up * 0.6f;
            flash.type = LightType.Point;
            flash.color = color;
            flash.range = reach * 2f;
            flash.intensity = 16f;
            flash.shadows = LightShadows.None;
            Object.Destroy(flash.gameObject, 0.22f);
        }

        // A sagging cord between two points.
        public static void Hang(LineRenderer line, Vector3 from, Vector3 to, float sag)
        {
            var n = line.positionCount;
            for (var i = 0; i < n; i++)
            {
                var t = i / (n - 1f);
                line.SetPosition(i, Vector3.Lerp(from, to, t) + Vector3.down * (sag * Mathf.Sin(t * Mathf.PI)));
            }
        }

        public static void Jag(LineRenderer line, Vector3 from, Vector3 to, float jag)
        {
            var n = line.positionCount;
            for (var i = 0; i < n; i++)
            {
                var t = i / (n - 1f);
                line.SetPosition(i, Vector3.Lerp(from, to, t) + (i == 0 || i == n - 1 ? Vector3.zero : Random.insideUnitSphere * (jag * Mathf.Sin(t * Mathf.PI))));
            }
        }
    }
}
