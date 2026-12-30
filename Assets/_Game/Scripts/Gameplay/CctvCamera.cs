using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A wall-mounted CCTV camera, linked to the ship's CCTV panel from the start. The viewer inside the ship
    // can pan, tilt and zoom it; the host keeps the shared aim so everyone sees the camera head turn. Noses
    // can drink its power (InstalledDevice): the more is gone, the more static on its feed; empty, it is dead.
    // The blackout cuts it off.
    public sealed class CctvCamera : InstalledDevice
    {
        public const float YawLimit = 80f;
        public const float PitchMin = -20f; // looking up (Euler X is positive downward)
        public const float PitchMax = 65f;  // looking down
        public const float AimSendInterval = 0.1f;
        public const int LiveAtStart = 2;   // cameras picked at random to be powered when the stage starts

        public static readonly List<CctvCamera> All = new();

        public string NameKey = "cctv.cam1";
        public int Order;
        public float DefaultYaw;
        public float DefaultPitch = 25f;
        public Transform Head;
        public GameObject Mount;   // the camera model fixed on the wall bracket (gone with the head when ripped off)
        public Transform Lens;
        public Renderer Led;
        public Light Spot;    // the camera's own lamp; lit only while the CCTV view renders through it
        public Light Fill;    // soft night-vision fill around the camera, also only for the CCTV render
        public Vector3 RoomMin, RoomMax; // floor area of the room it watches (CCTV minimap)

        public readonly NetworkVariable<float> Yaw = new(0f);
        public readonly NetworkVariable<float> Pitch = new(0f);

        public override string DisplayName => !string.IsNullOrEmpty(DisplayOverride) ? DisplayOverride : GameText.Get(NameKey);

        // Set by the stage map for a camera it spawned (CoOpHorror.Map.StageMap.Configure): "CAM 03 · 부엌".
        [System.NonSerialized] public string DisplayOverride;

        // A camera the stage map placed: its number, its label, its resting angle and the room it watches.
        public void Configure(int order, string displayName, float defaultYaw, Vector3 roomMin, Vector3 roomMax)
        {
            Order = order;
            DisplayOverride = displayName;
            DefaultYaw = defaultYaw;
            RoomMin = roomMin;
            RoomMax = roomMax;
            All.Sort((a, b) => a.Order.CompareTo(b.Order));
            if (IsServer && IsSpawned)
            {
                Yaw.Value = DefaultYaw;
                Pitch.Value = DefaultPitch;
            }
        }

        // Static on its feed: none at full power, heavy just before it dies, full when it is dead.
        // A TV walker nearby jams it (the ship's watcher can tell where it is from the static).
        public float FeedStatic => Online ? Mathf.Clamp01((1f - Fraction) * 0.85f + TempMonster.JamAt(Head != null ? Head.position : transform.position)) : 1f;

        // Local viewer override so the view turns without waiting for the host.
        private bool localAim;
        private float localYaw, localPitch;
        private float nextSend;
        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public static int OnlineCount
        {
            get
            {
                var count = 0;
                foreach (var c in All) if (c.Online) count++;
                return count;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            All.Add(this);
            All.Sort((a, b) => a.Order.CompareTo(b.Order));
            block = new MaterialPropertyBlock();
        }

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            localAim = false;
            if (!IsServer) return;
            // Only LiveAtStart random cameras start powered; the rest start dead until a nose pumps power in. On a map
            // the host draws them before they spawn (StageMap.ServerSpawnAll, StartsOn): they spawn one by one, so a
            // draw at the first one only knew that one and the last map's cameras, and often nothing was live.
            if (!TryGetComponent<CoOpHorror.Map.MapPlaced>(out _)) Power.Value = PickedLive(this) ? Watts : 0f;
            Yaw.Value = DefaultYaw;
            Pitch.Value = DefaultPitch;
            SpeakerReadyAt.Value = 0d;
        }

        // Host: the random pick of live cameras, redrawn once per spawn wave (scene objects spawn together in
        // one frame, also on the dev quick restart).
        private static readonly HashSet<CctvCamera> livePick = new();
        private static int pickFrame = -1;

        private static bool PickedLive(CctvCamera camera)
        {
            if (pickFrame != Time.frameCount)
            {
                pickFrame = Time.frameCount;
                livePick.Clear();
                var pool = new List<CctvCamera>();
                foreach (var c in All) if (c != null) pool.Add(c);
                for (var n = 0; n < LiveAtStart && pool.Count > 0; n++)
                {
                    var i = Random.Range(0, pool.Count);
                    livePick.Add(pool[i]);
                    pool.RemoveAt(i);
                }
                var names = new System.Text.StringBuilder();
                foreach (var c in livePick) names.Append(c.name).Append(' ');
                Debug.Log("[ElecMole] CCTV live at start: " + names);
            }
            return livePick.Contains(camera);
        }

        public float CurrentYaw => localAim ? localYaw : Yaw.Value;
        public float CurrentPitch => localAim ? localPitch : Pitch.Value;

        // Viewer (any client): turn the camera now and tell the host at a limited rate.
        public void LocalAim(float yaw, float pitch)
        {
            localAim = true;
            localYaw = Mathf.Clamp(yaw, DefaultYaw - YawLimit, DefaultYaw + YawLimit);
            localPitch = Mathf.Clamp(pitch, PitchMin, PitchMax);
            if (!IsSpawned || Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + AimSendInterval;
            AimRpc(localYaw, localPitch);
        }

        public void ReleaseLocalAim()
        {
            if (!localAim) return;
            localAim = false;
            if (IsSpawned) AimRpc(localYaw, localPitch);
        }

        public float ClampYaw(float yaw) => Mathf.Clamp(yaw, DefaultYaw - YawLimit, DefaultYaw + YawLimit);
        public float ClampPitch(float pitch) => Mathf.Clamp(pitch, PitchMin, PitchMax);

        // Only a living player inside the ship (at the panel) may turn a powered camera.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void AimRpc(float yaw, float pitch, RpcParams rpcParams = default)
        {
            if (float.IsNaN(yaw) || float.IsNaN(pitch) || !ServerOperates(rpcParams.Receive.SenderClientId)) return;
            Yaw.Value = ClampYaw(yaw);
            Pitch.Value = ClampPitch(pitch);
        }

        private bool ServerOperates(ulong sender)
        {
            if (!Online || !NetworkManager.ConnectedClients.TryGetValue(sender, out var client) || client.PlayerObject == null) return false;
            var health = client.PlayerObject.GetComponent<PlayerHealth>();
            if (health == null || health.IsDead.Value) return false;
            var stage = StageDirector.Instance;
            return stage == null || stage.InShip(client.PlayerObject.transform.position);
        }

        // ---------- who is watching (host) ----------
        // The viewer says a few times a second which camera is on their screen and how wide it is zoomed: the clock man
        // does not move while it is looked at, and a camera counts (TempMonster.V36).
        public const float WatchEvery = 0.25f, WatchLasts = 0.8f;
        private static readonly Dictionary<ulong, (CctvCamera camera, float until)> Watching = new();
        private float nextWatch;
        public float ServerTanH { get; private set; } = 1f;

        public static CctvCamera ServerWatching(ulong client) =>
            Watching.TryGetValue(client, out var w) && Time.time < w.until && w.camera != null && w.camera.IsSpawned ? w.camera : null;

        public void LocalWatch(float tanH)
        {
            if (!IsSpawned || Time.unscaledTime < nextWatch) return;
            nextWatch = Time.unscaledTime + WatchEvery;
            WatchRpc(tanH);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void WatchRpc(float tanH, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            if (float.IsNaN(tanH) || !ServerOperates(sender)) return;
            ServerTanH = Mathf.Clamp(tanH, 0.1f, 2.5f);
            Watching[sender] = (this, Time.time + WatchLasts);
        }

        // ---------- the watcher's part (v0.27) ----------
        // A spot clicked on the picture goes on everyone's Tab map for a while; the camera's little speaker can be
        // sounded to draw creatures over, for some of the camera's own power.
        public const float MarkRange = 40f, MarkEvery = 0.4f;
        public const float SpeakerRadius = 12f, SpeakerCooldown = 25f, SpeakerWatts = 10f;
        public readonly NetworkVariable<double> SpeakerReadyAt = new(0d);
        public float SpeakerWait => IsSpawned && NetworkManager != null ? Mathf.Max(0f, (float)(SpeakerReadyAt.Value - NetworkManager.ServerTime.Time)) : 0f;
        private float nextMark;
        private Vector3 MouthPoint => Head != null ? Head.position : transform.position;

        public void RequestMark(Vector3 point) { if (IsSpawned) MarkRpc(point); }
        public void RequestSpeaker() { if (IsSpawned && SpeakerWait <= 0f) SpeakerRpc(); }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void MarkRpc(Vector3 point, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            if (Time.time < nextMark || !((point - MouthPoint).sqrMagnitude < MarkRange * MarkRange) || !ServerOperates(sender)) return;
            nextMark = Time.time + MarkEvery;
            MarkedRpc(point, sender);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void MarkedRpc(Vector3 point, ulong by)
        {
            MapMarks.AddWatcher(point, by);
            var cam = Camera.main;
            if (cam != null) ProtoAudio.PlayPitched(ProtoSound.Beep, cam.transform.position, 0.16f, 0.85f);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SpeakerRpc(RpcParams rpcParams = default)
        {
            if (SpeakerWait > 0f || !ServerOperates(rpcParams.Receive.SenderClientId)) return;
            SpeakerReadyAt.Value = NetworkManager.ServerTime.Time + SpeakerCooldown;
            Power.Value = Mathf.Max(0f, Power.Value - SpeakerWatts);
            Noise.Emit(MouthPoint, SpeakerRadius, NoiseKind.Lure);
            SpokeRpc();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SpokeRpc() => ProtoAudio.PlayPitched(ProtoSound.CctvSpeaker, MouthPoint, 0.9f, Random.Range(0.95f, 1.05f));

        private void Update()
        {
            if (Head != null)
            {
                var target = Quaternion.Euler(IsSpawned ? CurrentPitch : DefaultPitch, IsSpawned ? CurrentYaw : DefaultYaw, 0f);
                Head.localRotation = localAim ? target : Quaternion.Slerp(Head.localRotation, target, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
            if (Led == null) return;
            var color = Online ? (Mathf.PingPong(Time.time, 1f) > 0.5f ? new Color(1f, 0.1f, 0.05f) : new Color(0.3f, 0.02f, 0.02f)) : new Color(0.05f, 0.05f, 0.05f);
            Led.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            Led.SetPropertyBlock(block);
        }
    }
}
