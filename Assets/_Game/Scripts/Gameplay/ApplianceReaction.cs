using System.Collections.Generic;
using CoOpHorror.Map;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // What an appliance does while power runs through it - a nose drinks from it, a nose pumps power in, or it was
    // left running as a lure (Appliance.Running): the kettle boils and whistles, the washer jumps about, the fan
    // turns. Every peer works it out from the replicated state; nothing here writes gameplay.
    // HIGHEST RULE (AGENTS.md): whatever moves is a transform with its own hulls under it (the whole appliance for a
    // shake, the blades for the fan), so the hitbox moves with the model. The lit screen lies on the glass.
    public sealed class ApplianceReaction : MonoBehaviour
    {
        public enum Act { None, Kettle, Microwave, Washer, Tv, Radio, Fan, HairDryer, Fridge, Vacuum, Music, Toy }

        public static Act ActOf(string nameKey)
        {
            var id = nameKey != null && nameKey.StartsWith("appliance.") ? nameKey.Substring(10) : nameKey;
            return id switch
            {
                "kettle" or "thermopot" => Act.Kettle,
                "microwave" => Act.Microwave,
                "washer" or "dryer" => Act.Washer,
                "tv" or "bigtv" or "crtmonitor" => Act.Tv,
                "radio" or "alarmradio" or "walkietalkie" => Act.Radio,
                "fan" => Act.Fan,
                "hairdryer" => Act.HairDryer,
                "fridge2door" or "kimchifridge" or "showcasefridge" or "icecreamfreezer" => Act.Fridge,
                "vacuum" => Act.Vacuum,
                "boombox" or "jukebox" or "karaoke" or "walkman" => Act.Music,
                "handheldgame" or "gameconsole" or "arcade" or "edictionary" => Act.Toy,
                _ => Act.None,
            };
        }

        public Act Kind { get; private set; }
        public bool Active { get; private set; }
        public float Level { get; private set; }          // 0..1, eases in and out
        public float ShakeNow { get; private set; }       // metres (development checks)
        public float BladeSpeed { get; private set; }     // degrees per second

        // Left running, it is a lure: the things that make a racket by themselves.
        public bool Plays => Kind is Act.Tv or Act.Radio or Act.Music or Act.Toy;

        private Appliance appliance;
        private AudioSource main, extra;
        private AudioLowPassFilter muffle;
        private float nextMuffle, ran, nextBit, nextSpark;
        private bool muffled;
        private Transform[] pieces;       // the appliance's direct children, for a shake
        private Vector3[] piecePosition;
        private Quaternion[] pieceRotation;
        private bool shaken;
        private Transform blades;
        private Quaternion bladesRest;
        private float bladeAngle;
        private Renderer screen;
        private Light glow;
        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");

        public void Bind(Appliance owner)
        {
            appliance = owner;
            Kind = ActOf(owner.NameKey);
            var list = new List<Transform>();
            foreach (Transform child in transform) list.Add(child);
            pieces = list.ToArray();
            piecePosition = new Vector3[pieces.Length];
            pieceRotation = new Quaternion[pieces.Length];
            for (var i = 0; i < pieces.Length; i++) { piecePosition[i] = pieces[i].localPosition; pieceRotation[i] = pieces[i].localRotation; }
            if (Kind == Act.Fan)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name == "KrFanBlades") { blades = t; bladesRest = t.localRotation; }
        }

        private Vector3 Middle
        {
            get
            {
                var b = Bounds();
                return b.center;
            }
        }

        private Bounds Bounds()
        {
            var bounds = new Bounds(transform.position, Vector3.zero);
            var first = true;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r == screen) continue;
                if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        private void Update()
        {
            if (appliance == null || !appliance.IsSpawned) { if (Level > 0f) { Level = 0f; Apply(); } return; }
            var over = appliance.Overcharged.Value && !appliance.IsEmpty;
            Active = !appliance.IsGone && (appliance.Draining.Value && !appliance.IsEmpty || appliance.Filling.Value || appliance.Running);
            var was = Level;
            Level = Mathf.MoveTowards(Level, Active && Kind != Act.None ? 1f : 0f, Time.deltaTime * (Active ? 2.2f : 1.4f));
            if (Level > 0f || was > 0f || over || shaken) Apply();
        }

        private void Apply()
        {
            ran = Level > 0f ? ran + Time.deltaTime : 0f;
            var spawned = appliance != null && appliance.IsSpawned;
            var over = spawned && appliance.Overcharged.Value && !appliance.IsEmpty;
            var shake = 0f;
            switch (Kind)
            {
                case Act.Kettle:
                    Sound(ref main, ProtoSound.KettleBoil, 0.5f * Level, 0.9f + 0.25f * Mathf.Clamp01(ran / 4f));
                    // on the boil after a few seconds: it whistles, thin at first
                    var whistle = Mathf.Clamp01((ran - 3f) / 1.5f) * Level;
                    Sound(ref extra, ProtoSound.KettleWhistle, 0.4f * whistle, 0.85f + 0.2f * whistle);
                    shake = 0.0022f * Mathf.Clamp01(ran / 3f) * Level;
                    break;
                case Act.Microwave:
                    Sound(ref main, ProtoSound.MicrowaveHum, 0.45f * Level, 1f);
                    Glow(new Color(1f, 0.82f, 0.45f), 1.5f * Level, 1.6f, 0.5f);
                    // "ding" every few seconds of running, and when it stops
                    if (ran > 5f || (!Active && ran > 0.8f && nextBit == 0f)) { ran = 0.001f; nextBit = Active ? 0f : 1f; Ding(); }
                    if (Active) nextBit = 0f;
                    break;
                case Act.Washer:
                    Sound(ref main, ProtoSound.WasherRumble, 0.6f * Level, 0.95f);
                    shake = 0.013f * Level * (0.55f + 0.45f * Mathf.PerlinNoise(Time.time * 1.3f, 3f));
                    break;
                case Act.Tv:
                    Sound(ref main, ProtoSound.TvProgram, 0.4f * Level, 1f);
                    Screen();
                    break;
                case Act.Radio:
                    Sound(ref main, ProtoSound.RadioSong, 0.5f * Level, 1f);
                    if (Active && Time.time >= nextBit) { nextBit = Time.time + Random.Range(1.2f, 3.5f); ProtoAudio.PlayPitched(ProtoSound.StingerStatic, transform.position, 0.12f, Random.Range(1.2f, 1.6f)); }
                    break;
                case Act.Fan:
                    BladeSpeed = 1080f * Level * Level;
                    Sound(ref main, ProtoSound.FanWhirr, 0.45f * Level, 0.7f + 0.35f * Level);
                    if (blades != null)
                    {
                        bladeAngle = Level > 0f ? Mathf.Repeat(bladeAngle + BladeSpeed * Time.deltaTime, 360f) : bladeAngle;
                        blades.localRotation = bladesRest * Quaternion.AngleAxis(bladeAngle, Vector3.up);
                    }
                    break;
                case Act.HairDryer:
                    Sound(ref main, ProtoSound.DryerBlow, 0.5f * Level, 1f);
                    shake = 0.002f * Level;
                    break;
                case Act.Fridge:
                    Sound(ref main, ProtoSound.FridgeHum, 0.55f * Level, 1f);
                    Glow(new Color(0.85f, 0.95f, 1f), 1.1f * Level * (Mathf.PerlinNoise(Time.time * 7f, 1f) > 0.25f ? 1f : 0.5f), 1.9f, 0.62f);
                    shake = 0.0012f * Level;
                    break;
                case Act.Vacuum:
                    Sound(ref main, ProtoSound.VacuumRoar, 0.55f * Level, 0.95f);
                    shake = 0.007f * Level;
                    break;
                case Act.Music:
                    Sound(ref main, ProtoSound.TapeSong, 0.5f * Level, 1f);
                    break;
                case Act.Toy:
                    if (Active && Time.time >= nextBit)
                    {
                        nextBit = Time.time + 0.16f;
                        ProtoAudio.PlayPitched(ProtoSound.ToyBeep, transform.position, 0.25f, ToyTune[Mathf.FloorToInt(Time.time / 0.16f) % ToyTune.Length]);
                    }
                    break;
            }
            if (over)
            {
                shake += Active || appliance.Draining.Value ? 0.009f : 0.0035f;
                if (Time.time >= nextSpark)
                {
                    nextSpark = Time.time + Random.Range(0.5f, 1.8f) * (appliance.Draining.Value ? 0.35f : 1f);
                    ElectricSpark.Burst(Bounds(), appliance.Draining.Value ? 3 : 1);
                    ProtoAudio.PlayPitched(ProtoSound.Spark, Middle, 0.35f, Random.Range(0.85f, 1.2f));
                }
            }
            Shake(shake);
        }

        private static readonly float[] ToyTune = { 1f, 1.26f, 1.5f, 1.26f, 1.12f, 1.42f, 1.68f, 1.42f, 0.94f, 1.12f, 1.42f, 1.12f, 1.5f, 1.33f, 1.12f, 0.84f };

        private void Ding() => ProtoAudio.PlayPitched(ProtoSound.MicrowaveDing, transform.position, 0.55f, 1f);

        // ---------- shaking: every piece with its hulls, about the appliance's foot ----------

        private void Shake(float metres)
        {
            ShakeNow = metres;
            if (metres <= 0.0002f)
            {
                if (!shaken) return;
                shaken = false;
                for (var i = 0; i < pieces.Length; i++) if (pieces[i] != null) pieces[i].SetLocalPositionAndRotation(piecePosition[i], pieceRotation[i]);
                return;
            }
            shaken = true;
            var t = Time.time * 27f;
            var seed = transform.position.x * 3.7f;
            float N(float k) => Mathf.PerlinNoise(t, seed + k) * 2f - 1f;
            var scale = Mathf.Max(0.01f, transform.localScale.x);
            var move = new Vector3(N(0f), Mathf.Abs(N(9f)) * 0.35f, N(20f)) * (metres / scale);   // (never down into what it stands on)
            var turn = Quaternion.Euler(0f, N(31f) * metres * 110f, 0f);
            for (var i = 0; i < pieces.Length; i++)
                if (pieces[i] != null) pieces[i].SetLocalPositionAndRotation(turn * piecePosition[i] + move, turn * pieceRotation[i]);
        }

        // ---------- sound: a loop that fades, muffled behind walls ----------

        private void Sound(ref AudioSource source, ProtoSound sound, float volume, float pitch)
        {
            if (source == null)
            {
                if (volume <= 0f) return;
                var go = new GameObject("Loop_" + sound);
                go.transform.SetParent(transform, false);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 1.6f;
                source.maxDistance = 26f;
                source.dopplerLevel = 0f;
                source.clip = ProtoAudio.Clip(sound);
                go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 22000f;
            }
            if (volume <= 0.001f) { if (source.isPlaying) source.Stop(); return; }
            if (Time.time >= nextMuffle)
            {
                nextMuffle = Time.time + 0.25f;
                var cam = Camera.main;
                muffled = cam != null && Physics.Linecast(Middle, cam.transform.position, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<Player.PlayerHealth>() == null;
            }
            source.volume = Mathf.MoveTowards(source.volume, volume * 0.68f * (muffled ? 0.5f : 1f), Time.deltaTime * 1.5f);
            source.pitch = pitch;
            source.GetComponent<AudioLowPassFilter>().cutoffFrequency = muffled ? 1800f : 22000f;
            if (!source.isPlaying && source.clip != null) source.Play();
        }

        // ---------- light ----------

        // In front of the door's gap (height: share of the appliance's).
        private void Glow(Color color, float intensity, float range, float height)
        {
            if (glow == null)
            {
                if (intensity <= 0f) return;
                glow = new GameObject("ReactionGlow").AddComponent<Light>();
                glow.transform.SetParent(transform, false);
                glow.type = LightType.Point;
                glow.shadows = LightShadows.None;
                var b = Bounds();
                var forward = transform.forward;
                var depth = Mathf.Abs(forward.x) * b.extents.x + Mathf.Abs(forward.z) * b.extents.z;
                glow.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * height, b.center.z) + forward * (depth + 0.07f);
            }
            glow.enabled = intensity > 0.01f;
            glow.color = color;
            glow.range = range;
            glow.intensity = intensity;
        }

        // The TV comes on: a picture lying on its glass, and the light it throws into the room.
        private void Screen()
        {
            if (screen == null) screen = TvScreen.Build(appliance.NameKey, transform);
            var on = Level > 0.05f;
            var flicker = 0.72f + 0.28f * Mathf.PerlinNoise(Time.time * 9f, transform.position.z);
            if (screen != null)
            {
                screen.enabled = on;
                if (on)
                {
                    block ??= new MaterialPropertyBlock();
                    var frame = ran < 0.5f || Mathf.PerlinNoise(Time.time * 0.7f, 5f) > 0.62f ? Mathf.FloorToInt(Time.time * 14f) % 2 : 2 + Mathf.FloorToInt(Time.time / 2.3f) % 2;
                    screen.GetPropertyBlock(block);
                    block.SetVector(BaseMapSt, new Vector4(0.25f, 1f, frame * 0.25f, 0f));
                    var c = flicker * 1.25f * Level;
                    block.SetColor(BaseColor, new Color(c, c, c, 1f));
                    screen.SetPropertyBlock(block);
                }
            }
            Glow(new Color(0.62f, 0.8f, 1f), 3.2f * Level * flicker, 6f, 0.6f);
        }
    }

    // The pictures of the TV sets: a sheet over each model's own glass (curved like it), 3 mm in front.
    public static class TvScreen
    {
        // In the model's own mesh space (x across, y depth, z up): left, right, bottom, top, the glass at its edge and
        // at its middle. The Korean set has no glass of its own: its dark core box (with its own collider) is the screen.
        private static readonly Dictionary<string, (string node, float x0, float x1, float z0, float z1, float edge, float mid)> Glass = new()
        {
            ["appliance.bigtv"] = ("Television_01", -0.119f, 0.249f, 0.114f, 0.4f, -0.1945f, -0.2165f),
            ["appliance.crtmonitor"] = ("television_02", -0.158f, 0.157f, 0.141f, 0.376f, -0.147f, -0.1765f),
        };

        public static Renderer Build(string nameKey, Transform root)
        {
            var library = StageMap.Instance != null ? StageMap.Instance.Library : null;
            if (library == null || library.ScreenOn == null) return null;
            Transform parent = null;
            Mesh mesh;
            if (Glass.TryGetValue(nameKey, out var g))
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == g.node && t.GetComponent<MeshFilter>() != null) parent = t;
                mesh = Sheet((u, v) =>
                {
                    float a = u * 2f - 1f, b = v * 2f - 1f;
                    return new Vector3(Mathf.Lerp(g.x1, g.x0, u), Mathf.Lerp(g.edge, g.mid, (1f - a * a) * (1f - b * b)) - 0.003f, Mathf.Lerp(g.z0, g.z1, v));
                });
            }
            else
            {
                parent = root.Find("Core");
                mesh = Sheet((u, v) => new Vector3(0.5f - u, v - 0.5f, 0.508f));
            }
            if (parent == null) return null;
            var go = new GameObject("ScreenOn", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = library.ScreenOn;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        private static Mesh Sheet(System.Func<float, float, Vector3> at)
        {
            const int n = 8;
            var points = new Vector3[(n + 1) * (n + 1)];
            var uv = new Vector2[points.Length];
            var tris = new int[n * n * 6];
            for (var j = 0; j <= n; j++)
                for (var i = 0; i <= n; i++)
                {
                    points[j * (n + 1) + i] = at(i / (float)n, j / (float)n);
                    uv[j * (n + 1) + i] = new Vector2(i / (float)n, j / (float)n);
                }
            var k = 0;
            for (var j = 0; j < n; j++)
                for (var i = 0; i < n; i++)
                {
                    var a = j * (n + 1) + i;
                    tris[k++] = a; tris[k++] = a + n + 1; tris[k++] = a + 1;
                    tris[k++] = a + 1; tris[k++] = a + n + 1; tris[k++] = a + n + 2;
                }
            var mesh = new Mesh { name = "ScreenSheet", vertices = points, uv = uv, triangles = tris };
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }
    }

    // A few jagged bolts for a fraction of a second (presentation only, every peer its own).
    public sealed class ElectricSpark : MonoBehaviour
    {
        private static Material material;
        private float until;
        private Light flash;
        private float power;

        // Jumping off the surface of something.
        public static void Burst(Bounds around, int bolts)
        {
            for (var i = 0; i < bolts; i++)
            {
                var way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y);
                var from = around.center + Vector3.Scale(way, around.extents);
                Bolt(from, from + (way + Random.insideUnitSphere * 0.6f).normalized * Random.Range(0.12f, 0.38f));
            }
        }

        public static void Bolt(Vector3 from, Vector3 to, float width = 0.014f, float seconds = 0.11f)
        {
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) return;
                material = new Material(shader) { name = "SparkBolt" };
                material.SetColor("_BaseColor", new Color(1f, 0.97f, 0.7f));
            }
            var go = new GameObject("Spark");
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.widthMultiplier = width;
            line.positionCount = 6;
            var length = Vector3.Distance(from, to);
            for (var i = 0; i < 6; i++)
                line.SetPosition(i, Vector3.Lerp(from, to, i / 5f) + (i is 0 or 5 ? Vector3.zero : Random.insideUnitSphere * length * 0.18f));
            var spark = go.AddComponent<ElectricSpark>();
            spark.until = Time.time + seconds;
            spark.flash = go.AddComponent<Light>();
            spark.flash.type = LightType.Point;
            spark.flash.shadows = LightShadows.None;
            spark.flash.range = 2.2f;
            spark.flash.color = new Color(1f, 0.95f, 0.6f);
            spark.flash.intensity = spark.power = 2.2f;
            go.transform.position = from;
        }

        private void Update()
        {
            flash.intensity = power * Mathf.Clamp01((until - Time.time) / 0.1f);
            if (Time.time >= until) Destroy(gameObject);
        }
    }
}
