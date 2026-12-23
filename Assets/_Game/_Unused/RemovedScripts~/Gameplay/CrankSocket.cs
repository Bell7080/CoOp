using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The ship's generator. Its handle is lost somewhere on the map (MapItem); brought within FitReach it goes on.
    // Once the transmitter is full it has to be turned for TurnSeconds in all, in as many goes and by as many hands
    // as you like, before the launch button works (StageDirector.LaunchReady). Host writes.
    public sealed class CrankSocket : Interactable, IChargeGauge
    {
        public const float TurnSeconds = 8f;
        public const float FitReach = 1.3f;
        public const float TurnNoise = 10f;
        public const float DegreesPerSecond = 300f;

        public static CrankSocket Instance { get; private set; }
        // The E2E driver and the dev tools do not go looking for a handle: the host's generator runs by itself.
        public static bool Automatic;

        public Transform Wheel;            // the handle on its axle; turns about its own X
        public Renderer Indicator;

        public readonly NetworkVariable<bool> Fitted = new(false);
        public readonly NetworkVariable<float> Turned = new(0f);

        public bool Done => IsSpawned && Turned.Value >= TurnSeconds;
        public static bool Holds => Instance != null && Instance.IsSpawned && !Instance.Done;   // the launch waits for it
        public float GaugeFraction => IsSpawned ? Mathf.Clamp01(Turned.Value / TurnSeconds) : 0f;
        public bool GaugeCharging => speedNow > 0.2f;
        private static bool PowerIn => Transmitter.Instance != null && Transmitter.Instance.IsFull;

        private int turnedFrame = -1;
        private float nextNoise, shown, spin, speedNow;
        private AudioSource sound;
        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        protected override void Awake()
        {
            base.Awake();
            Instance = this;
            Wheel.gameObject.SetActive(false);
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) { Fitted.Value = false; Turned.Value = 0f; }
            shown = Turned.Value;
        }

        public override string HoverInfo(PlayerInteractor who)
        {
            if (!IsSpawned) return string.Empty;
            var line = Done ? GameText.Get("crank.done")
                : !Fitted.Value ? GameText.Get("crank.missing")
                : !PowerIn ? GameText.Get("crank.waiting")
                : GameText.Format("crank.turned", Mathf.Min(Turned.Value, TurnSeconds).ToString("0.0"), TurnSeconds.ToString("0"));
            return GameText.Get("crank.name") + "\n" + line;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (!IsSpawned || Done || !Fitted.Value || !PowerIn || who.HandsFull) return InteractKind.None;
            prompt = GameText.Get("crank.turn");
            return InteractKind.Hold;
        }

        public override bool ServerHold(PlayerInteractor who, float dt)
        {
            if (Done || !Fitted.Value || !PowerIn) return false;
            if (turnedFrame == Time.frameCount) return true;   // several hands do not make it faster
            turnedFrame = Time.frameCount;
            Turned.Value = Mathf.Min(TurnSeconds, Turned.Value + dt);
            if (Time.time >= nextNoise)
            {
                nextNoise = Time.time + 1f;
                Noise.Emit(transform.position, TurnNoise);
            }
            if (!Done) return true;
            StartedRpc();
            return false;
        }

        public void ServerFinish()
        {
            if (!IsServer || !IsSpawned || Done) return;
            Fitted.Value = true;
            Turned.Value = TurnSeconds;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void FittedRpc() => ProtoAudio.PlayPitched(ProtoSound.Clunk, Wheel.position, 0.9f, 1.15f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void StartedRpc()
        {
            ProtoAudio.PlayPitched(ProtoSound.VoltageRise, Wheel.position, 0.8f, 1f);
            ProtoAudio.PlayPitched(ProtoSound.Rumble, Wheel.position, 0.7f, 1.2f);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerLook();
            if (Wheel.gameObject.activeSelf != Fitted.Value) Wheel.gameObject.SetActive(Fitted.Value);

            var speed = 0f;
            if (shown < Turned.Value)
            {
                var before = shown;
                shown = Mathf.MoveTowards(shown, Turned.Value, Time.deltaTime * (Turned.Value - shown > 0.5f ? 8f : 1.15f));
                speed = (shown - before) / Mathf.Max(Time.deltaTime, 0.0001f);
            }
            spin = Mathf.Repeat(spin + speed * DegreesPerSecond * Time.deltaTime, 360f);
            Wheel.localRotation = Quaternion.Euler(spin, 0f, 0f);
            speedNow = speed;
            Sound(speed > 0.2f);

            if (Indicator == null) return;
            block ??= new MaterialPropertyBlock();
            var color = Done ? new Color(0.3f, 1f, 0.45f)
                : Fitted.Value && PowerIn ? Color.Lerp(new Color(0.3f, 0.18f, 0.04f), new Color(1f, 0.75f, 0.2f), Mathf.PingPong(Time.time * 2f, 1f))
                : new Color(0.7f, 0.12f, 0.08f);
            Indicator.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            Indicator.SetPropertyBlock(block);
        }

        private void ServerLook()
        {
            if (Automatic && PowerIn && !Done) { ServerFinish(); return; }
            var item = MapItem.Instance;
            if (Fitted.Value || item == null || !item.IsSpawned) return;
            if ((item.transform.position - Wheel.position).sqrMagnitude > FitReach * FitReach) return;
            Fitted.Value = true;
            item.ServerReleaseAll();
            item.NetworkObject.Despawn();
            FittedRpc();
        }

        private void Sound(bool on)
        {
            if (sound == null)
            {
                if (!on) return;
                sound = gameObject.AddComponent<AudioSource>();
                sound.clip = ProtoAudio.Clip(ProtoSound.CrankTurn);
                sound.loop = true;
                sound.playOnAwake = false;
                sound.spatialBlend = 1f;
                sound.minDistance = 1.5f;
                sound.maxDistance = 25f;
                sound.volume = 0f;
            }
            sound.volume = Mathf.MoveTowards(sound.volume, on ? 0.75f : 0f, Time.deltaTime * 5f);
            if (sound.volume > 0.01f && !sound.isPlaying) sound.Play();
            else if (sound.volume <= 0.01f && sound.isPlaying) sound.Stop();
        }
    }
}
