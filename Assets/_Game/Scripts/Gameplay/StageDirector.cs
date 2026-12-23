using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum StagePhase : byte { Exploring, Blackout, Launching, Escaped, Defeat, Shop }

    // Ship upgrades from the shop (v0.25): the whole team's, kept from stage to stage. Bit flags: only append.
    [System.Flags]
    public enum ShipUpgrade : byte { None = 0, Teleporter = 1, Horn = 2, FastDelivery = 4, Exchanger = 8 }

    // Host-owned stage flow: exploration (fill the transmitter; once it is full the launch button works and the
    // surplus can be exchanged for money) -> launch pressed: the transmitter fires, the facility blacks out and
    // the countdown runs -> escape. (StagePhase.Blackout is no longer entered; kept for the enum's order.)
    // Everyone dead at any point is a defeat. Players left outside when the ship leaves lose their link to the
    // ship's power and slowly die. Every peer applies the matching lighting from the replicated phase.
    // Everyone left behind costs the team a rescue fee at the shop (RescueFee); nobody's fee is forgiven: a player
    // the team cannot pay for starts the next stage at half health.
    // A defeat plays out for DefeatScene seconds, then the results are shown (StageScreens) until the host starts
    // over or RestartAfter runs out: a new run in the same room, from stage 1 (ShopFlow.ServerNewRun).
    // A few seconds after the escape the ship docks at the shop (ShopFlow, StagePhase.Shop): everyone, the dead
    // and the left-behind too, is brought there; the depart button starts the next stage with the money kept.
    public sealed partial class StageDirector : NetworkBehaviour
    {
        public const float LaunchWait = 10f;           // countdown when pressed before everyone is aboard
        public const float LaunchWhenAllAboard = 3f;   // shortened to this once every living player is aboard
        public const int LaunchReviveHealth = 50;      // bodies aboard revive in the ship's surge
        public const int LeftBehindDrainPerTick = 2;   // health lost every DrainInterval outside the departed ship
        public const float DrainInterval = 0.5f;

        public static StageDirector Instance { get; private set; }

        public Light[] RoomLights;
        public Light[] EmergencyLights;
        public Light Sun;
        public Vector3 ShipMin;
        public Vector3 ShipMax;
        public PoweredDoor ShipDoor;

        public readonly NetworkVariable<StagePhase> Phase = new(StagePhase.Exploring);
        public readonly NetworkVariable<double> LaunchAt = new(0d);
        public readonly NetworkVariable<double> IntroStart = new(0d);   // crash-landing opening (CrashIntro)
        public readonly NetworkVariable<int> Earned = new(0);          // watts sent by the transmitter this stage
        // Stage number of the run (1 = first). Later stages drain faster (PlayerNose.SuckRate). There is no
        // stage-to-stage flow yet: a new room starts at 1 and the dev tools can raise it for testing.
        public readonly NetworkVariable<int> Level = new(1);
        // The team's money: power pumped into the transmitter beyond its cap, and whatever is left in the tanks
        // of the players aboard when the ship leaves, exchanged at WattsPerDollar. Spent at the supply terminal.
        public const int WattsPerDollar = 10;
        public readonly NetworkVariable<int> Money = new(0);

        public void ServerAddMoney(int dollars)
        {
            if (IsServer && dollars > 0) Money.Value += dollars;
        }

        public bool ServerSpend(int dollars)
        {
            if (!IsServer || dollars < 0 || Money.Value < dollars) return false;
            Money.Value -= dollars;
            return true;
        }
        public NetworkList<ulong> Aboard; // OwnerClientIds inside the ship when it left

        // Seconds from the escape to the trip to the shop.
        public const float ShopDelay = 8f;
        public readonly NetworkVariable<double> ShopAt = new(0d);
        public float ShopRemaining => Mathf.Max(0f, (float)(ShopAt.Value - NetTime));
        // Host: the team's money handed over to the next stage (the shop's depart button restarts the scene
        // objects, this one included). Read once in OnNetworkSpawn.
        public static int CarryMoney;
        public static byte CarryShip;   // the ship upgrades, handed over the same way

        // Ship upgrades bought for the team, and their cooldowns.
        public const int ExchangerWattsPerDollar = 8;
        public const float RescueCooldown = 45f, HornCooldown = 30f;
        public const float HornRadius = 80f;    // as good as the whole map
        public readonly NetworkVariable<byte> Ship = new(0);
        public readonly NetworkVariable<double> RescueReadyAt = new(0d);
        public readonly NetworkVariable<double> HornReadyAt = new(0d);
        public bool HasUpgrade(ShipUpgrade upgrade) => IsSpawned && (Ship.Value & (byte)upgrade) != 0;
        public static bool Has(ShipUpgrade upgrade) => Instance != null && Instance.HasUpgrade(upgrade);
        // Watts per dollar at the transmitter and at take-off (the efficient exchanger: 8 instead of 10).
        // On a cursed stage (the shop's capsule) half as many buy the same dollar.
        public static int Rate => (Has(ShipUpgrade.Exchanger) ? ExchangerWattsPerDollar : WattsPerDollar) / (Instance != null && Instance.IsSpawned && Instance.Cursed.Value ? 2 : 1);

        public void ServerAddUpgrade(ShipUpgrade upgrade)
        {
            if (IsServer) Ship.Value |= (byte)upgrade;
        }

        // Host: the ship's horn (ship upgrade): every creature on the map hears it (the fan crawler comes), and
        // everyone sees where it is.
        public bool ServerHorn()
        {
            if (!IsServer || !HasUpgrade(ShipUpgrade.Horn) || NetTime < HornReadyAt.Value) return false;
            HornReadyAt.Value = NetTime + HornCooldown;
            var at = (ShipMin + ShipMax) * 0.5f;
            Noise.Emit(at, HornRadius, NoiseKind.Radio);
            HornFxRpc(at);
            return true;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void HornFxRpc(Vector3 at)
        {
            ProtoAudio.PlayPitched(ProtoSound.Alarm, at, 1f, 0.45f);
            ProtoAudio.PlayPitched(ProtoSound.Rumble, at, 1f, 0.6f);
            var me = Camera.main != null ? Camera.main.transform.position : at;
            ProtoAudio.PlayPitched(ProtoSound.Alarm, me + (at - me).normalized * 6f, 0.35f, 0.45f); // heard far away too
            CoOpHorror.UI.ItemHud.Notice(GameText.Get("ship.hornHeard"), false);
        }

        // ---------- left behind (D6) ----------

        public const int RescueFeePerStage = 15;
        public int RescueFee => RescueFeePerStage * Mathf.Max(1, Level.Value);
        public readonly NetworkVariable<byte> RescueCount = new(0);    // the shop's receipt: how many were fetched
        public readonly NetworkVariable<byte> RescueUnpaid = new(0);   // ... and for how many the money ran out
        private readonly System.Collections.Generic.List<ulong> leftBehind = new(); // host: who was outside at take-off

        // Host, on arrival in the shop.
        public void ServerSettleRescue()
        {
            if (!IsServer) return;
            byte count = 0, unpaid = 0;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || !leftBehind.Contains(p.OwnerClientId)) continue;
                count++;
                if (ServerSpend(RescueFee)) continue;
                unpaid++;
                p.HalfStart.Value = true;
            }
            ServerMakeTitles();
            leftBehind.Clear();
            RescueCount.Value = count;
            RescueUnpaid.Value = unpaid;
            if (count > 0) Debug.Log($"[ElecMole] Rescue: {count} left behind at ${RescueFee} each, {unpaid} unpaid, ${Money.Value} left");
        }

        // ---------- defeat (D7) ----------

        public const float DefeatScene = 6f;     // seconds before the results come up
        public const float RestartAfter = 20f;   // ... and from then until the run starts over by itself
        public readonly NetworkVariable<double> DefeatAt = new(0d);
        public float DefeatElapsed => IsSpawned && Phase.Value == StagePhase.Defeat ? (float)(NetTime - DefeatAt.Value) : 0f;
        public bool DefeatResults => IsSpawned && Phase.Value == StagePhase.Defeat && DefeatElapsed >= DefeatScene;

        private void ServerDefeat(string why)
        {
            DefeatAt.Value = NetTime;
            ServerMakeTitles();
            Phase.Value = StagePhase.Defeat;
            ServerDischargeAll(); // the building dies with them
            Debug.Log("[ElecMole] Defeat: " + why);
        }

        // Host only: the results' "start over" button.
        public bool ServerStartOver()
        {
            if (!IsServer || !DefeatResults) return false;
            ShopFlow.ServerNewRun();
            return true;
        }

        private float[] roomIntensity;
        private float sunIntensity;
        private Color ambient;
        private bool initialized;
        private bool? appliedDark, emergencyOn;
        private float nextDrain;

        public double NetTime => NetworkManager != null ? NetworkManager.ServerTime.Time : 0d;
        public float LaunchRemaining => Mathf.Max(0f, (float)(LaunchAt.Value - NetTime));

        private void Awake()
        {
            Instance = this;
            Aboard = new NetworkList<ulong>();
            Titles = new NetworkList<StageTitle>();
            roomIntensity = new float[RoomLights != null ? RoomLights.Length : 0];
            for (var i = 0; i < roomIntensity.Length; i++) roomIntensity[i] = RoomLights[i] != null ? RoomLights[i].intensity : 0f;
            sunIntensity = Sun != null ? Sun.intensity : 0f;
            ambient = RenderSettings.ambientLight;
            initialized = true;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Noise.Server -= OnServerNoise;
            ApplyLighting(false);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            Job.OnValueChanged += OnJobChanged;
            if (!IsServer) return;
            Phase.Value = StagePhase.Exploring;
            IntroStart.Value = NetworkManager.ServerTime.Time + 0.5d;
            LaunchAt.Value = 0d;
            Earned.Value = 0;
            Level.Value = Mathf.Max(1, CoOpHorror.Map.StageMap.NextLevel); // the dev tools' "next level" survives the restart
            Money.Value = Mathf.Max(0, CarryMoney);
            CarryMoney = 0;
            Ship.Value = CarryShip;
            CarryShip = 0;
            ServerReadCarry();
            RescueReadyAt.Value = 0d;
            HornReadyAt.Value = 0d;
            ShopAt.Value = 0d;
            DefeatAt.Value = 0d;
            RescueCount.Value = RescueUnpaid.Value = 0;
            leftBehind.Clear();
            Aboard.Clear();
            launchedBy = ulong.MaxValue;
            ServerResetVoltage();
        }

        public override void OnNetworkDespawn()
        {
            Noise.Server -= OnServerNoise;
            Job.OnValueChanged -= OnJobChanged;
            appliedDark = null;
            ApplyLighting(false);
        }

        // The stage map's red emergency lights (one per room), handed over each time a new map is built.
        public void SetEmergencyLights(Light[] lights)
        {
            if (EmergencyLights != null)
                foreach (var light in EmergencyLights) if (light != null) light.enabled = false;
            EmergencyLights = lights;
            appliedDark = null; // re-apply the current phase to the new lights
        }

        public bool InShip(Vector3 position) =>
            position.x >= ShipMin.x && position.x <= ShipMax.x && position.z >= ShipMin.z && position.z <= ShipMax.z;

        public bool IsAboard(ulong clientId)
        {
            foreach (var id in Aboard) if (id == clientId) return true;
            return false;
        }

        // A player outside the ship after it left.
        public bool IsLeftBehind(PlayerHealth player) =>
            IsSpawned && Phase.Value == StagePhase.Escaped && player != null && !IsAboard(player.OwnerClientId);

        // The transmitter fired: every appliance and fixture (CCTV, lamps) loses its power and the map goes dark.
        private void ServerDischargeAll()
        {
            foreach (var appliance in Appliance.All) if (appliance.IsSpawned) appliance.ServerDischarge();
            foreach (var device in InstalledDevice.Devices) if (device.IsSpawned) device.ServerDischarge();
        }

        // The launch button works once the transmitter holds its required power.
        public bool LaunchReady => IsSpawned && Phase.Value == StagePhase.Exploring && Transmitter.Instance != null && Transmitter.Instance.IsFull;

        // Launch pressed: the transmitter fires, the facility blacks out, the countdown starts.
        public bool ServerArmLaunch(PlayerInteractor by = null)
        {
            if (!IsServer || !LaunchReady) return false;
            launchedBy = by != null ? by.OwnerClientId : ulong.MaxValue;
            Transmitter.Instance.ServerFire();
            ServerDischargeAll();
            LaunchAt.Value = NetTime + LaunchWait;
            Phase.Value = StagePhase.Launching;
            return true;
        }

        private void Update()
        {
            if (IsSpawned && IsServer) ServerTick();
            var phase = IsSpawned ? Phase.Value : StagePhase.Exploring;
            var dark = phase is StagePhase.Blackout or StagePhase.Launching or StagePhase.Escaped or StagePhase.Defeat;
            if (appliedDark != dark) ApplyLighting(dark);
            UpdateGrid();
            // the surge (voltage tier 4) lights the emergency lamps before any blackout does
            var emergency = dark || CurrentTier >= 4;
            if (EmergencyLights != null && emergencyOn != emergency)
            {
                emergencyOn = emergency;
                foreach (var light in EmergencyLights) if (light != null) light.enabled = emergency;
            }
            if (emergency && EmergencyLights != null)
                foreach (var light in EmergencyLights)
                    if (light != null) light.intensity = 0.35f + Mathf.PingPong(Time.time * 0.8f + light.transform.position.x, 0.25f);
        }

        // Whoever joins the room while the others are shopping spawns at the old ship: brought over like the rest were.
        private float nextFetch;
        private void ServerFetchToShop()
        {
            var area = ShopArea.Instance;
            if (area == null || Time.time < nextFetch) return;
            nextFetch = Time.time + 1f;
            for (var i = 0; i < PlayerHealth.All.Count; i++)
            {
                var p = PlayerHealth.All[i];
                if (p == null || !p.IsSpawned || p.IsDead.Value || !InShip(p.transform.position)) continue;
                var (position, yaw) = area.Arrival(i);
                p.ServerTeleport(position, yaw);
            }
        }

        private void ServerTick()
        {
            var phase = Phase.Value;
            if (phase == StagePhase.Shop) { ServerFetchToShop(); return; }
            if (phase == StagePhase.Defeat)
            {
                if (NetTime >= DefeatAt.Value + DefeatScene + RestartAfter) ShopFlow.ServerNewRun();
                return;
            }

            var anyPlayer = false;
            var anyAlive = false;
            var allAliveAboard = true;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned) continue;
                anyPlayer = true;
                if (p.IsDead.Value) continue;
                anyAlive = true;
                if (!InShip(p.transform.position)) allAliveAboard = false;
            }

            if (phase == StagePhase.Escaped)
            {
                if (ShopArea.Instance != null && ShopAt.Value > 0d && NetTime >= ShopAt.Value)
                {
                    ShopFlow.ServerEnterShop();
                    return;
                }
                if (Time.time < nextDrain) return;
                nextDrain = Time.time + DrainInterval;
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value || !IsLeftBehind(p)) continue;
                    if (leftBehind.Contains(p.OwnerClientId)) p.ServerDrain(LeftBehindDrainPerTick);
                    else Aboard.Add(p.OwnerClientId); // joined the room after the ship had left: along for the ride
                }
                return;
            }

            if (anyPlayer && !anyAlive)
            {
                ServerDefeat("everyone is discharged");
                return;
            }

            if (phase == StagePhase.Exploring) { ServerTickVoltage(); ServerTickJob(); }
            if (phase != StagePhase.Launching) return;
            if (allAliveAboard && LaunchAt.Value > NetTime + LaunchWhenAllAboard) LaunchAt.Value = NetTime + LaunchWhenAllAboard;
            if (NetTime < LaunchAt.Value) return;

            Aboard.Clear();
            var aliveAboard = 0;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value || !InShip(p.transform.position)) continue;
                Aboard.Add(p.OwnerClientId);
                aliveAboard++;
            }
            var bodies = 0;
            // Bodies carried aboard come back in the ship's surge right before launch.
            foreach (var body in Corpse.Bodies)
            {
                if (body == null || !body.IsSpawned || !InShip(body.transform.position)) continue;
                var player = body.Player;
                if (player == null || !player.IsDead.Value || IsAboard(player.OwnerClientId)) continue;
                // the power still in the body is cashed in like the tanks below
                var held = Mathf.FloorToInt(body.ServerTakePower());
                bodies += held;
                ServerAddMoney(held / Rate);
                player.ServerRevive(body.transform.position + Vector3.up * 1.05f, LaunchReviveHealth, true);
                Aboard.Add(player.OwnerClientId);
                aliveAboard++;
            }
            leftBehind.Clear();
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && !IsAboard(p.OwnerClientId)) leftBehind.Add(p.OwnerClientId);
            if (ShipDoor != null) ShipDoor.ServerClose();
            // Settlement: what the transmitter sent plus the power the survivors carry in their tanks; the
            // tanks are also exchanged for money.
            var earned = bodies + (Transmitter.Instance != null ? Transmitter.Instance.StoredWatts : 0);
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && IsAboard(p.OwnerClientId) && p.TryGetComponent<PlayerNose>(out var tank))
                {
                    earned += Mathf.FloorToInt(tank.Energy.Value);
                    ServerAddMoney(Mathf.FloorToInt(tank.Energy.Value / Rate));
                    tank.ServerTake(tank.Energy.Value);
                }
            Earned.Value = earned;
            if (Transmitter.Instance != null) Transmitter.Instance.ServerFinish();
            Debug.Log($"[ElecMole] Ship left with {aliveAboard} living player(s) aboard");
            if (aliveAboard == 0) { ServerDefeat("the ship left empty"); return; }
            ServerSettleJob();
            Phase.Value = StagePhase.Escaped;
            ShopAt.Value = NetTime + ShopDelay;
        }

        private void ApplyLighting(bool dark)
        {
            if (!initialized) return;
            appliedDark = dark;
            if (RoomLights != null)
                for (var i = 0; i < RoomLights.Length && i < roomIntensity.Length; i++)
                    if (RoomLights[i] != null) RoomLights[i].enabled = !dark;
            emergencyOn = null;   // (Update puts them right)
            if (EmergencyLights != null)
                foreach (var light in EmergencyLights) if (light != null) light.enabled = dark;
            if (Sun != null) Sun.intensity = dark ? sunIntensity * 0.15f : sunIntensity;
            RenderSettings.ambientLight = dark ? ambient * 0.3f : ambient;
        }
    }
}
