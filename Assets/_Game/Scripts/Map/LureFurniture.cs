using System.Collections.Generic;
using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Map
{
    public enum LureKind : byte { Karaoke, Toilet, Car, Washer }

    // Things a player can set off with E and walk away from: they make a racket for a while and creatures come to
    // look. Furniture is local (every peer has the same piece in the same place), so a message names the kind and
    // the spot; an appliance (karaoke machine, washer) simply runs by itself for as long (Appliance.Running).
    public sealed class LureFurniture : MonoBehaviour
    {
        public const float Rest = 45f;            // seconds from being set off until it can be again
        public const float Period = 1f;           // host: a noise this often while it lasts
        public static readonly List<LureFurniture> All = new();

        public LureKind Kind;
        public Appliance Machine { get; private set; }
        public float PlaysUntil { get; private set; } = -100f;
        public float ReadyAt { get; private set; } = -100f;
        public float NextNoise { get; set; }
        public bool Playing => Time.time < PlaysUntil;
        public bool Ready => Time.time >= ReadyAt && (Machine == null || (Machine.IsSpawned && !Machine.IsEmpty));

        private AudioSource sound;
        private Light[] lamps;
        private Vector3 home;
        private bool homeKnown, shaken;

        public static LureKind? KindOf(string furniture) => furniture switch
        {
            "toilet" => LureKind.Toilet,
            "washer" or "washer_stack" or "dryer" => LureKind.Washer,
            "car" => LureKind.Car,
            _ => null,
        };

        public static LureKind? KindOf(Appliance machine) => machine.NameKey switch
        {
            "appliance.karaoke" or "appliance.jukebox" => LureKind.Karaoke,
            "appliance.washer" or "appliance.dryer" => LureKind.Washer,
            _ => null,
        };

        public static float SecondsOf(LureKind kind) => kind switch { LureKind.Karaoke => 20f, LureKind.Car => 18f, LureKind.Washer => 16f, _ => 12f };
        public static float RadiusOf(LureKind kind) => kind switch { LureKind.Karaoke => 18f, LureKind.Car => 24f, LureKind.Washer => 14f, _ => 11f };

        public static LureFurniture Put(GameObject on, LureKind kind, Appliance machine = null)
        {
            var lure = on.AddComponent<LureFurniture>();
            lure.Kind = kind;
            lure.Machine = machine;
            return lure;
        }

        private void Awake() => All.Add(this);
        private void OnDestroy() => All.Remove(this);

        public static LureFurniture Find(LureKind kind, Vector3 at)
        {
            LureFurniture best = null;
            var near = 1f;
            foreach (var l in All)
            {
                if (l == null || l.Kind != kind) continue;
                var d = (l.transform.position - at).sqrMagnitude;
                if (d < near) { near = d; best = l; }
            }
            return best;
        }

        public Vector3 Middle
        {
            get
            {
                var b = new Bounds(transform.position, Vector3.zero);
                var first = true;
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                }
                return b.center;
            }
        }

        // Every peer.
        public void Begin()
        {
            PlaysUntil = Time.time + SecondsOf(Kind);
            ReadyAt = Time.time + Rest;
            NextNoise = 0f;
            if (Machine != null) return;   // the appliance shows and sounds it itself
            if (sound == null)
            {
                var go = new GameObject("LureSound");
                go.transform.position = Middle;
                go.transform.SetParent(transform, true);
                sound = go.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.spatialBlend = 1f;
                sound.rolloffMode = AudioRolloffMode.Logarithmic;
                sound.minDistance = 2f;
                sound.maxDistance = 40f;
                sound.dopplerLevel = 0f;
                sound.loop = true;
                sound.clip = ProtoAudio.Clip(Kind switch { LureKind.Toilet => ProtoSound.ToiletFlush, LureKind.Car => ProtoSound.CarAlarm, _ => ProtoSound.WasherRumble });
            }
            sound.volume = Kind == LureKind.Car ? 0.75f : 0.6f;
            sound.Play();
            if (Kind != LureKind.Car || lamps != null) return;
            // the corners of the car blink
            var b = new Bounds(transform.position, Vector3.zero);
            foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled) b.Encapsulate(r.bounds);
            lamps = new Light[4];
            for (var i = 0; i < 4; i++)
            {
                var light = new GameObject("Blinker").AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.transform.position = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, b.min.y + 0.7f, (i & 2) == 0 ? b.min.z : b.max.z);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.55f, 0.1f);
                light.range = 4f;
                light.intensity = 2.2f;
                light.shadows = LightShadows.None;
                lamps[i] = light;
            }
        }

        private void Update()
        {
            var on = Playing && Machine == null;
            if (sound != null)
            {
                if (!on && sound.isPlaying) { sound.volume -= Time.deltaTime; if (sound.volume <= 0.02f) sound.Stop(); }
            }
            if (lamps != null) foreach (var l in lamps) l.enabled = on && Mathf.Repeat(Time.time, 0.8f) < 0.4f;
            if (Machine != null || Kind != LureKind.Washer) return;
            // the drum walks the whole machine about (its hitbox goes with it)
            if (!homeKnown) { home = transform.localPosition; homeKnown = true; }
            if (on) transform.localPosition = home + new Vector3(Mathf.PerlinNoise(Time.time * 21f, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, Time.time * 21f) - 0.5f) * 0.014f;
            else if (shaken) transform.localPosition = home;
            shaken = on;
        }
    }
}
