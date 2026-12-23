using System.Collections.Generic;
using CoOpHorror.Map;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The fuse box of one part of the map. Fed LightWatts, it throws over with a clunk everybody hears and every
    // lamp in its part comes on at full, the dead ones too. Once: whatever is drunk out of them later is gone.
    public sealed class BreakerPanel : PowerIntake
    {
        public const int LightWatts = 150;
        public const float ClunkRadius = 18f;
        public static readonly List<BreakerPanel> All = new();

        public readonly NetworkVariable<int> Zone = new(0);
        public override int Need => LightWatts;
        protected override string NameKey => "breaker.name";
        public int LampsLit { get; private set; }   // host (development checks)

        public static int LitCount { get { var n = 0; foreach (var b in All) if (b != null && b.Filled) n++; return n; } }

        public override void OnNetworkSpawn() { base.OnNetworkSpawn(); All.Add(this); }
        public override void OnNetworkDespawn() { All.Remove(this); base.OnNetworkDespawn(); }
        public override void OnDestroy() { All.Remove(this); base.OnDestroy(); }

        protected override void ServerFilled(PlayerInteractor by)
        {
            var plan = StageMap.Instance != null ? StageMap.Instance.Plan : null;
            LampsLit = 0;
            foreach (var d in InstalledDevice.Devices)
            {
                if (d is not PowerLamp lamp || !lamp.IsSpawned || plan?.RoomAt(lamp.transform.position)?.Zone != Zone.Value) continue;
                lamp.Power.Value = lamp.Watts;
                lamp.DarkUntil.Value = 0d;
                LampsLit++;
            }
            Noise.Emit(transform.position, ClunkRadius);
            ThrownRpc(Zone.Value);
            if (StageDirector.Instance != null) StageDirector.Instance.ServerBreakerOn();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ThrownRpc(int zone)
        {
            ProtoAudio.PlayPitched(ProtoSound.BreakerThrow, transform.position, 1f, 1f);
            var plan = StageMap.Instance != null ? StageMap.Instance.Plan : null;
            foreach (var d in InstalledDevice.Devices)
                if (d is PowerLamp lamp && plan?.RoomAt(lamp.transform.position)?.Zone == zone) lamp.Flicker(1.1f);   // they stutter on
        }
    }
}
