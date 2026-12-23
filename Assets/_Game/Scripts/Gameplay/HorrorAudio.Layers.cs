using CoOpHorror.Map;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // v0.27: the background is built up in layers as the building's voltage rises, sinks when something that is not
    // hunting is close (the quiet is the warning), and every room has its own echo. Creatures also disturb what is
    // electric around them: lit lamps stutter, radios crackle.
    public sealed partial class HorrorAudio
    {
        public const float HushRange = 15f, HushLevel = 0.4f;
        public const float DisturbRange = 8f;
        public enum RoomSound { Open, Tile, Corridor, Hall, Small, Metal }

        private readonly AudioSource[] layers = new AudioSource[3];
        private static readonly ProtoSound[] LayerClips = { ProtoSound.LayerPulse, ProtoSound.LayerDread, ProtoSound.LayerSurge };
        private static readonly float[] LayerLevels = { 0.09f, 0.075f, 0.13f };
        private AudioReverbZone echo;
        private float nextDisturb;

        // (development checks)
        public static HorrorAudio Current => instance;
        public static System.Collections.Generic.List<ProtoSound> Heard; // everything played, when somebody listens
        public float LayerVolume(int i) => layers[i].volume;
        public float BackgroundVolume => loops[0].volume;
        public bool Hushed { get; private set; }
        public RoomSound Room { get; private set; }
        public float EchoSeconds => echo != null ? echo.decayTime : 0f;
        public static int Disturbed { get; private set; }

        // Heard by everyone wherever they are.
        private static bool Everywhere(ProtoSound sound) => sound is ProtoSound.TransmitterFull or ProtoSound.TransmitterBoom;

        private void BuildLayers()
        {
            for (var i = 0; i < layers.Length; i++)
            {
                layers[i] = Source(LayerClips[i].ToString());
                layers[i].clip = ProtoAudio.Clip(LayerClips[i]);
                layers[i].loop = true;
                layers[i].volume = 0f;
                layers[i].spatialBlend = 0f;
                layers[i].reverbZoneMix = 0f;
            }
            var go = new GameObject("RoomEcho");
            go.transform.SetParent(transform, false);
            echo = go.AddComponent<AudioReverbZone>();
            echo.minDistance = 60f;
            echo.maxDistance = 80f;
            echo.reverbPreset = AudioReverbPreset.User;
            Echo(RoomSound.Open, 1f);
        }

        private void StopLayers()
        {
            foreach (var l in layers) { l.volume = 0f; if (l.isPlaying) l.Stop(); }
        }

        // 0.4 while a creature that is not after anybody is close: the ears notice before the eyes do.
        private float Hush(Vector3 at)
        {
            Hushed = false;
            foreach (var m in TempMonster.All)
            {
                if (m == null || !m.IsSpawned || !m.Alive || m.Mode.Value == CreatureMode.Disguised || m.Chasing.Value) continue;
                if ((m.transform.position - at).sqrMagnitude < HushRange * HushRange) { Hushed = true; return HushLevel; }
            }
            return 1f;
        }

        private void UpdateLayers(Vector3 at, int tier, bool cabin, bool alive, float duck)
        {
            for (var i = 0; i < layers.Length; i++)
            {
                var l = layers[i];
                var level = tier >= i + 2 ? LayerLevels[i] * (cabin ? 0.35f : 1f) * (alive ? 1f : 0.4f) * duck : 0f;
                l.volume = Mathf.MoveTowards(l.volume, level, Time.unscaledDeltaTime * 0.06f);
                if (l.clip == null) continue;
                if (l.volume > 0.001f && !l.isPlaying) l.Play();
                if (l.volume <= 0.001f && l.isPlaying) l.Stop();
            }
            Room = cabin ? RoomSound.Metal : RoomAt(at);
            echo.transform.position = at;
            Echo(Room, Mathf.Clamp01(Time.unscaledDeltaTime * 3f));
            if (Time.time < nextDisturb) return;
            nextDisturb = Time.time + Random.Range(0.6f, 1.3f);
            Disturb();
        }

        private static RoomSound RoomAt(Vector3 at)
        {
            var map = StageMap.Instance;
            var room = map != null && map.Plan != null ? map.Plan.RoomAt(at) : null;
            if (room == null) return RoomSound.Open;
            if (room.Corridor) return RoomSound.Corridor;
            if (room.Height >= MapPlan.TallHeight - 0.5f) return RoomSound.Hall;
            if ((room.Area & MapArea.Bath) != 0 || OnTiles(at)) return RoomSound.Tile;
            return room.Rect.width * room.Rect.height <= 40f ? RoomSound.Small : RoomSound.Open;
        }

        private static float nextFeel;
        private static bool tiles;
        private static bool OnTiles(Vector3 at)
        {
            if (Time.time < nextFeel && Time.time > nextFeel - 1f) return tiles;
            nextFeel = Time.time + 0.4f;
            return tiles = Physics.Raycast(at, Vector3.down, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && FloorSurface.Of(hit.collider) == FloorKind.Tile;
        }

        // seconds of decay, how loud the tail is (mB), how bright it stays (mB), first reflections (mB) and their delay
        private static (float decay, float level, float bright, float first, float delay) Shape(RoomSound r) => r switch
        {
            RoomSound.Tile => (1.5f, -400f, -100f, 200f, 0.008f),
            RoomSound.Corridor => (2.4f, -700f, -900f, -200f, 0.02f),
            RoomSound.Hall => (4.2f, -600f, -1200f, -900f, 0.06f),
            RoomSound.Small => (0.45f, -1300f, -1800f, -300f, 0.004f),
            RoomSound.Metal => (0.9f, -900f, -200f, 0f, 0.006f),
            _ => (0.9f, -1300f, -1200f, -800f, 0.012f),
        };

        private void Echo(RoomSound r, float t)
        {
            var s = Shape(r);
            echo.decayTime = Mathf.Lerp(echo.decayTime, s.decay, t);
            echo.room = Mathf.RoundToInt(Mathf.Lerp(echo.room, s.level, t));
            echo.roomHF = Mathf.RoundToInt(Mathf.Lerp(echo.roomHF, s.bright, t));
            echo.reflections = Mathf.RoundToInt(Mathf.Lerp(echo.reflections, s.first, t));
            echo.reflectionsDelay = Mathf.Lerp(echo.reflectionsDelay, s.delay, t);
            echo.reverb = 0;
        }

        // Every peer for itself: what is electric near a creature gives it away. Not for a disguised one.
        private static void Disturb()
        {
            Disturbed = 0;
            foreach (var m in TempMonster.All)
            {
                if (m == null || !m.IsSpawned || !m.Alive || m.Mode.Value == CreatureMode.Disguised) continue;
                var at = m.transform.position + Vector3.up;
                foreach (var d in InstalledDevice.Devices)
                {
                    if (d is not PowerLamp lamp || !lamp.IsSpawned || !lamp.Online || lamp.Dark || (lamp.BulbPosition - at).sqrMagnitude > DisturbRange * DisturbRange) continue;
                    lamp.Flicker(Random.Range(0.12f, 0.4f));
                    Disturbed++;
                }
                foreach (var a in Appliance.All)
                {
                    if (a == null || !a.IsSpawned || a.IsEmpty || (a.transform.position - at).sqrMagnitude > DisturbRange * DisturbRange) continue;
                    if (ApplianceReaction.ActOf(a.NameKey) != ApplianceReaction.Act.Radio) continue;
                    ProtoAudio.PlayPitched(ProtoSound.StingerStatic, a.transform.position, Random.Range(0.12f, 0.25f), Random.Range(1.1f, 1.6f));
                    Disturbed++;
                }
            }
        }
    }
}
