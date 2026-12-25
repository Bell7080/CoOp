using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CoOpHorror.Gameplay
{
    // A steel shutter in the only doorway of a room (MapGenerator.PowerRooms). The terminal beside it takes
    // OpenWatts; then the shutter runs up into the wall and stays there. Nothing a stage needs is behind one.
    public sealed class PowerGate : PowerIntake
    {
        public const int OpenWatts = 100;          // (less than the least thing behind it: MapBuilder.VaultWatts)
        public const float SlideSpeed = 1.1f;        // metres per second
        public const float OpenNoise = 14f;

        public Transform Panel;               // (the terminal is Intake)

        // Set by the host before it spawns: where on the wall the terminal hangs.
        public readonly NetworkVariable<Vector3> TerminalAt = new(new Vector3(1.42f, 1.3f, 0.2f));
        public readonly NetworkVariable<float> TerminalYaw = new(0f);

        public override int Need => OpenWatts;
        protected override string NameKey => "gate.name";
        public float Slide { get; private set; }     // 0 shut .. 1 up

        private Vector3 shut;
        private float height;
        private Collider[] panelColliders;
        private Renderer[] panelRenderers;
        private NavMeshObstacle obstacle;

        protected override void Awake()
        {
            base.Awake();
            shut = Panel.localPosition;
            panelColliders = Panel.GetComponentsInChildren<Collider>(true);
            panelRenderers = Panel.GetComponentsInChildren<Renderer>(true);
            obstacle = Panel.GetComponentInChildren<NavMeshObstacle>(true);
            height = CoOpHorror.Map.MapPlan.DoorHeight;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Intake.localPosition = TerminalAt.Value;
            Intake.localRotation = Quaternion.Euler(0f, TerminalYaw.Value, 0f);
            Slide = Filled ? 1f : 0f;     // (a late joiner finds it open)
            Place();
        }

        protected override void ServerFilled(PlayerInteractor by)
        {
            Noise.Emit(transform.position + Vector3.up, OpenNoise, NoiseKind.Door);
            OpenFxRpc();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void OpenFxRpc()
        {
            ProtoAudio.PlayPitched(ProtoSound.Clunk, Intake.position, 0.8f, 0.8f);
            ProtoAudio.PlayPitched(ProtoSound.GateMotor, transform.position + Vector3.up * 2f, 0.9f, 1f);
        }

        protected override void Update()
        {
            base.Update();
            var want = Filled ? 1f : 0f;
            if (Mathf.Approximately(Slide, want)) return;
            Slide = Mathf.MoveTowards(Slide, want, SlideSpeed / height * Time.deltaTime);
            Place();
        }

        private void Place()
        {
            Panel.localPosition = shut + Vector3.up * (height * Slide);
            var gone = Slide >= 1f;       // all the way up inside the wall: neither seen nor solid
            foreach (var c in panelColliders) c.enabled = !gone;
            foreach (var r in panelRenderers) r.enabled = !gone;
            if (obstacle != null) obstacle.enabled = Slide < 0.75f;
        }
    }
}
