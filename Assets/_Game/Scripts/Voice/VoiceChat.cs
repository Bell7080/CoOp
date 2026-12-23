using System.Collections.Generic;
using System.Threading.Tasks;
using CoOpHorror.Gameplay;
using CoOpHorror.Networking;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Voice
{
    // Runs the voice of the room we are in: joins and leaves with it, decides when our microphone may send, and plays
    // every other player's voice the way VoiceMix says. Rooms without a join code (local tests) have no voice.
    public sealed class VoiceChat : MonoBehaviour
    {
        public static VoiceChat Instance { get; private set; }
        public static IVoiceProvider Provider { get; private set; }

        private const float PlaceEvery = 0.3f, RetryAfter = 20f;
        private const int Tries = 3;

        // Saved per computer.
        public static bool Enabled { get => PlayerPrefs.GetInt("voice.on", 1) != 0; set => PlayerPrefs.SetInt("voice.on", value ? 1 : 0); }
        public static bool MicMuted { get => PlayerPrefs.GetInt("voice.muted", 0) != 0; set => PlayerPrefs.SetInt("voice.muted", value ? 1 : 0); }
        public static bool HoldToTalk { get => PlayerPrefs.GetInt("voice.hold", 0) != 0; set => PlayerPrefs.SetInt("voice.hold", value ? 1 : 0); }
        public static float Volume { get => PlayerPrefs.GetFloat("voice.volume", 1f); set => PlayerPrefs.SetFloat("voice.volume", Mathf.Clamp(value, 0f, 2f)); }
        public static string Microphone
        {
            get => PlayerPrefs.GetString("voice.mic", "");
            set { PlayerPrefs.SetString("voice.mic", value); Provider?.UseMicrophone(value); }
        }

        // This session only: one player louder, quieter or not at all.
        private static readonly Dictionary<ulong, float> volumes = new();
        private static readonly HashSet<ulong> muted = new();
        public static float VolumeOf(ulong client) => volumes.TryGetValue(client, out var v) ? v : 1f;
        public static void SetVolume(ulong client, float volume) => volumes[client] = Mathf.Clamp(volume, 0f, 2f);
        public static bool IsMuted(ulong client) => muted.Contains(client);
        public static void SetMuted(ulong client, bool on) { if (on) muted.Add(client); else muted.Remove(client); }

        // Players heard speaking right now (for the HUD).
        public static readonly List<ulong> Speaking = new();

        private readonly Dictionary<VoiceFeed, FeedSound> sounds = new();
        private readonly List<VoiceFeed> gone = new();
        private string room = "";
        private bool busy;
        private int failures;
        private float retryAt, nextPlace;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("VoiceChat");
            DontDestroyOnLoad(go);
            Provider = new VivoxVoiceProvider();
            Instance = go.AddComponent<VoiceChat>();
            go.AddComponent<UI.VoicePanel>();
        }

        // Tests: another provider in place of Vivox.
        public static void Use(IVoiceProvider provider) { Provider = provider; if (Instance != null) { Instance.sounds.Clear(); Instance.room = ""; Instance.failures = 0; } }

        private void Update()
        {
            var controller = RoomController.Instance;
            var want = Enabled && controller != null && controller.Connected ? controller.JoinCode : "";
            if (!busy && want != room && Time.unscaledTime >= retryAt) _ = Switch(want);

            var me = PlayerRadio.LocalRadio;
            if (me != null && me.IsSpawned) me.ShareVoiceId(Provider.SelfId);
            Send(me);
            Play(me);
        }

        private async Task Switch(string want)
        {
            busy = true;
            try
            {
                if (room.Length > 0) await Provider.LeaveAsync();
                room = "";
                if (want.Length == 0) { failures = 0; retryAt = 0f; if (Provider.State != VoiceState.Off) await Provider.LeaveAsync(); return; }
                await Provider.JoinAsync(want);
                // Not switched on for this project: no use asking again. A bad connection: a few more tries.
                if (Provider.State == VoiceState.On || Provider.Problem == "voice.notEnabled" || ++failures >= Tries) room = want;
                else retryAt = Time.unscaledTime + RetryAfter;
                if (Provider.State == VoiceState.On && Microphone.Length > 0) Provider.UseMicrophone(Microphone);
            }
            catch (System.Exception error) { Debug.LogWarning("Voice chat: " + error.Message); room = want; }
            finally { busy = false; }
        }

        private void Send(PlayerRadio me)
        {
            var k = Keyboard.current;
            if (k != null && FirstPersonController.TalkInputReady && k.mKey.wasPressedThisFrame) MicMuted = !MicMuted;
            var alive = me != null && me.IsSpawned && me.TryGetComponent<PlayerHealth>(out var health) && !health.IsDead.Value;
            var held = k != null && FirstPersonController.TalkInputReady && k.bKey.isPressed;
            var radio = alive && !MicMuted && me.Mode.Value != RadioMode.Off;
            // (the dead are cut off here, at their own microphone, not only at the listeners)
            Provider.Transmit(alive && !MicMuted && (!HoldToTalk || held || radio), radio);
            if (me == null || !me.IsSpawned || Time.unscaledTime < nextPlace) return;
            nextPlace = Time.unscaledTime + PlaceEvery;
            var ear = Ear(me);
            Provider.Place(Mouth(me), ear.position, ear.forward, ear.up);
        }

        // (a ghost listens from where it watches)
        private static Transform Ear(PlayerRadio me) => Camera.main != null ? Camera.main.transform : me.transform;
        public static Vector3 Mouth(PlayerRadio who) => who.transform.position + Vector3.up * 0.45f;

        private void Play(PlayerRadio me)
        {
            Speaking.Clear();
            foreach (var feed in Provider.Feeds)
            {
                if (feed.Source == null) continue;
                if (!sounds.TryGetValue(feed, out var sound)) sounds[feed] = sound = new FeedSound(feed);
                var speaker = Find(feed.PlayerId);
                if (me == null || !me.IsSpawned || speaker == null) { sound.Set(0f, VoiceMix.OpenCutoff, null, Vector3.zero); continue; }
                var ear = Ear(me).position;
                var mouth = Mouth(speaker);
                var mix = VoiceMix.Of(me, ear, speaker, mouth);
                var id = speaker.OwnerClientId;
                var level = (feed.Path == VoicePath.Near ? mix.Near : mix.Radio) * (IsMuted(id) ? 0f : Volume * VolumeOf(id));
                if (feed.Path == VoicePath.Near) sound.Set(level, mix.NearCutoff, mouth, ear);
                else sound.Set(level * (mix.RadioFrom.HasValue ? Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(3f, 12f, Vector3.Distance(mix.RadioFrom.Value, ear))) : 1f), VoiceMix.OpenCutoff, mix.RadioFrom, ear);
                if (level > 0.02f && feed.Speaking() && !Speaking.Contains(id)) Speaking.Add(id);
            }
            gone.Clear();
            foreach (var pair in sounds) if (pair.Key.Source == null) gone.Add(pair.Key);
            foreach (var feed in gone) sounds.Remove(feed);
        }

        private static PlayerRadio Find(string voiceId)
        {
            if (string.IsNullOrEmpty(voiceId)) return null;
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && p.TryGetComponent<PlayerRadio>(out var radio) && radio.VoiceId.Value.ToString() == voiceId) return radio;
            return null;
        }

        // One voice's own sound chain: distance and direction, the wall in the way, or a small bad radio speaker.
        private sealed class FeedSound
        {
            private readonly AudioSource source;
            private readonly AudioLowPassFilter low;
            private readonly bool radio;
            private float level, cutoff = VoiceMix.OpenCutoff;

            public FeedSound(VoiceFeed feed)
            {
                source = feed.Source;
                radio = feed.Path == VoicePath.Radio;
                source.dopplerLevel = 0f;
                // (VoiceMix already did the falloff: here distance only gives direction)
                source.rolloffMode = AudioRolloffMode.Custom;
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
                source.maxDistance = 100f;
                source.volume = 0f;
                low = source.gameObject.AddComponent<AudioLowPassFilter>();
                low.cutoffFrequency = radio ? 2800f : VoiceMix.OpenCutoff;
                if (!radio) return;
                source.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 450f;
                source.gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = 0.35f;
            }

            public void Set(float wanted, float openness, Vector3? from, Vector3 ear)
            {
                var k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f); // (a door swinging shut must not click)
                level = Mathf.Lerp(level, wanted, k);
                if (wanted <= 0f && level < 0.002f) level = 0f;
                source.volume = Mathf.Clamp01(level);
                if (!radio) low.cutoffFrequency = cutoff = Mathf.Lerp(cutoff, openness, k);
                source.spatialBlend = from.HasValue && Vector3.Distance(from.Value, ear) > 0.65f ? 1f : 0f;
                if (from.HasValue) source.transform.position = from.Value;
            }
        }
    }
}
