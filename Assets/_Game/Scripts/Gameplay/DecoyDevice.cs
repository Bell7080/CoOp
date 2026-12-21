using System.Collections.Generic;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum DecoyKind : byte { Bulb, Cassette }

    // A thrown consumable that calls a creature away (spawned by the host from PlayerItems).
    // Bulb: burns brightly for 30 s. It is a lamp like any other (it clears the dark and lights whoever stands by
    // it), and a TV walker that can see it walks over (TempMonster.ServerNoticeBulbs).
    // Cassette: plays a worn tape for 20 s. The host emits Noise (Radio) all the while: the fan crawler hunts by
    // ear and comes; the TV walker and the clock spider are deaf to it. A disguised fan stays a fan.
    // The host simulates the rigidbody and ends it; its colliders are hulls of its own model.
    [RequireComponent(typeof(Rigidbody))]
    public sealed class DecoyDevice : NetworkBehaviour
    {
        public const float BulbSeconds = 30f, CassetteSeconds = 20f, DeadSeconds = 3f;
        public const float BulbReach = 6.5f;         // metres of cleared dark around it (PowerLamp.VisionReach is 6)
        public const float CassetteRadius = 15f;     // how far the music carries for a creature that listens
        public const float CassetteEvery = 0.8f;

        public static readonly List<DecoyDevice> All = new();

        public DecoyKind Kind;
        public Light Glow;
        public Renderer[] GlowParts;      // the bulb's glass
        public Transform GlowPoint;

        public readonly NetworkVariable<double> EndsAt = new(0d);

        private Rigidbody body;
        private AudioSource music;
        private MaterialPropertyBlock block;
        private float fullIntensity, nextNoise, nextKnock, restoreAt;
        private bool wasOn;
        private readonly List<(Collider mine, Collider theirs)> ignored = new();
        private static AudioClip tape;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private double Now => NetworkManager != null ? NetworkManager.ServerTime.Time : 0d;
        public float Left => IsSpawned ? Mathf.Max(0f, (float)(EndsAt.Value - Now)) : 0f;
        public bool On => Left > 0f;
        public Vector3 LightPosition => GlowPoint != null ? GlowPoint.position : transform.position;

        // Brightness 0..1: steady, then a dying flutter in the last seconds.
        public float Level
        {
            get
            {
                if (Kind != DecoyKind.Bulb || !On) return 0f;
                var left = Left;
                return left > 4f ? 1f : Mathf.Lerp(0.25f, 1f, left / 4f) * (0.55f + 0.45f * Mathf.PerlinNoise(Time.time * 11f, 0.7f));
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            block = new MaterialPropertyBlock();
            if (Glow != null) fullIntensity = Glow.intensity;
            All.Add(this);
        }

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) EndsAt.Value = Now + (Kind == DecoyKind.Bulb ? BulbSeconds : CassetteSeconds);
        }

        // Host: out of the thrower's paw. It passes the thrower's own body for the first moment only.
        public void ServerThrow(PlayerItems who, Vector3 velocity)
        {
            body.linearVelocity = velocity;
            body.angularVelocity = who.transform.right * 5f;
            foreach (var mine in GetComponentsInChildren<Collider>())
            foreach (var theirs in who.GetComponentsInChildren<Collider>())
            {
                if (!theirs.enabled) continue;
                Physics.IgnoreCollision(mine, theirs, true);
                ignored.Add((mine, theirs));
            }
            restoreAt = Time.time + 0.7f;
        }

        // Host: every decoy lying around goes (a new stage, the trip to the shop).
        public static void ServerClear()
        {
            foreach (var d in new List<DecoyDevice>(All))
                if (d != null && d.IsSpawned && d.IsServer) d.NetworkObject.Despawn(true);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer && ServerTick()) return;
            var on = On;
            if (Kind == DecoyKind.Bulb) ShowBulb();
            else ShowCassette(on);
            if (wasOn && !on)
                ProtoAudio.PlayPitched(Kind == DecoyKind.Bulb ? ProtoSound.Pop : ProtoSound.Click, transform.position, 0.7f, 0.8f);
            wasOn = on;
        }

        // Returns true when it despawned itself.
        private bool ServerTick()
        {
            if (restoreAt > 0f && Time.time >= restoreAt)
            {
                restoreAt = 0f;
                foreach (var (mine, theirs) in ignored) if (mine != null && theirs != null) Physics.IgnoreCollision(mine, theirs, false);
                ignored.Clear();
            }
            if (Now > EndsAt.Value + DeadSeconds || transform.position.y < PlayerHealth.FallKillHeight)
            {
                NetworkObject.Despawn(true);
                return true;
            }
            if (Kind == DecoyKind.Cassette && On && Time.time >= nextNoise)
            {
                nextNoise = Time.time + CassetteEvery;
                Noise.Emit(transform.position, CassetteRadius, NoiseKind.Radio);
            }
            return false;
        }

        private void ShowBulb()
        {
            var level = Level;
            if (Glow != null)
            {
                Glow.enabled = level > 0.01f;
                Glow.intensity = fullIntensity * level;
            }
            if (GlowParts == null) return;
            foreach (var r in GlowParts)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColor, Color.Lerp(new Color(0.1f, 0.09f, 0.08f), new Color(1.5f, 1.35f, 1f), level));
                r.SetPropertyBlock(block);
            }
        }

        private void ShowCassette(bool on)
        {
            if (music == null)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.playOnAwake = false;
                music.clip = Tape();
                music.loop = true;
                music.spatialBlend = 1f;
                music.dopplerLevel = 0f;
                music.rolloffMode = AudioRolloffMode.Logarithmic;
                music.minDistance = 2.2f;
                music.maxDistance = 30f;
                music.volume = 0.6f;
            }
            if (on && !music.isPlaying) music.Play();
            if (!on && music.isPlaying) music.Stop();
            if (on) music.pitch = Left < 1.5f ? Mathf.Lerp(0.5f, 1f, Left / 1.5f) : 1f; // the batteries give out
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsServer || !IsSpawned || Time.time < nextKnock || collision.relativeVelocity.magnitude < 1.2f) return;
            nextKnock = Time.time + 0.15f;
            KnockRpc(Mathf.Clamp01(collision.relativeVelocity.magnitude / 8f));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void KnockRpc(float strength) =>
            ProtoAudio.PlayPitched(Kind == DecoyKind.Bulb ? ProtoSound.Click : ProtoSound.Clunk, transform.position, 0.25f + 0.45f * strength, 1.3f);

        // An original eight-second tape loop, worked out once on first use: a cheap two-voice synth tune through a
        // worn deck (wow, hiss, no top end).
        private static AudioClip Tape()
        {
            if (tape != null) return tape;
            const int rate = 22050;
            const float beat = 0.25f;
            int[] lead = { 76, 0, 79, 81, 0, 79, 76, 72, 74, 0, 76, 74, 72, 69, 0, 0, 72, 0, 74, 76, 0, 79, 76, 74, 71, 0, 74, 79, 78, 74, 71, 0 };
            int[] bass = { 45, 45, 52, 45, 41, 41, 48, 41, 48, 48, 55, 48, 43, 43, 50, 43 };
            static float Hz(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);
            var data = new float[Mathf.RoundToInt(rate * beat * lead.Length)];
            var noise = new System.Random(7);
            float leadPhase = 0f, bassPhase = 0f, low = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)rate;
                var wow = 1f + 0.006f * Mathf.Sin(t * Mathf.PI * 2f * 0.75f) + 0.002f * Mathf.Sin(t * Mathf.PI * 2f * 6f);
                var step = Mathf.Min(lead.Length - 1, (int)(t / beat));
                var inStep = t - step * beat;
                var bassStep = step / 2;
                leadPhase += lead[step] > 0 ? Hz(lead[step]) * wow / rate : 0f;
                bassPhase += Hz(bass[bassStep]) * wow / rate;
                var l = lead[step] > 0 ? (leadPhase % 1f < 0.3f ? 1f : -0.45f) * Mathf.Exp(-inStep * 5f) : 0f;
                var b = Mathf.Abs(bassPhase % 1f * 4f - 2f) - 1f;
                var hat = step % 2 == 1 ? (float)(noise.NextDouble() - 0.5) * Mathf.Exp(-inStep * 45f) : 0f;
                var raw = l * 0.34f + b * 0.36f + hat * 0.3f + (float)(noise.NextDouble() - 0.5) * 0.03f;
                low += (raw - low) * 0.42f;
                data[i] = Mathf.Clamp(low, -1f, 1f);
            }
            tape = AudioClip.Create("DecoyTape", data.Length, 1, rate, false);
            tape.SetData(data, 0);
            return tape;
        }
    }
}
