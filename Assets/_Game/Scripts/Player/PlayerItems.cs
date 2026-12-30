using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.Networking;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Player
{
    // What a consumable slot can hold. Stored as one byte per slot: only append.
    public enum ItemKind : byte
    {
        None, DecoyBulb, DecoyCassette, Defib,
        Mat, Emp, Clamp, DoorLock, Breaker, Battery, FakeKettle, Beacon,   // v0.25 monster counters
        Swatter, Overload, WaterGun, Harpoon, Coil, Mine, Nozzle,         // v0.30 attack items (PlayerItems.Attack, Gadget.Attack)
    }

    // Permanent character upgrades (v0.25), four bits each in PlayerItems.Perks: only append (16 at most).
    // The last two only count how often a stackable good was bought (the price rises a quarter each time).
    public enum Perk : byte
    {
        Turbo, LongNose, MoleEyes, Torch, CrouchCharge, SprintLegs, RubberSoles, Antenna, StaticFur, NoseToNose, Transformer,
        HealthBuys, StaminaBuys,
        HighVoltage, Lightning,   // v0.30: the stronger discharge, the lightning receiver
    }

    // Things bought in the shop that belong to one player (2026-12-20 우성: permanent upgrades work on the buyer
    // only). Permanent: the discharge nose, the multimeter, extra consumable slots and the v0.25 perks live here;
    // the bigger tank and the insulating fur live on PlayerNose, the boosters on PlayerHealth /
    // FirstPersonController. They sit on the player object, which a stage restart does not respawn, so they stay
    // from stage to stage.
    // Consumables: 2 slots to start with, up to 4. 1-4 pick a slot, R uses what is in it. Dying empties them.
    // The owner only asks; the host checks and writes every value.
    public sealed partial class PlayerItems : NetworkBehaviour
    {
        public const int BaseSlots = 2, MaxSlots = 4;
        public const float ShockCost = 50f;       // W of your own tank per discharge
        public const float ShockSeconds = 2f;     // how long the creature stands there
        public const float ShockCooldown = 3f;
        public const float ShockReach = 2.6f;     // the nose's own catching range and a little
        public const int DefibHealth = 30;
        public const float MeterRange = 8f;
        public const float BulbThrow = 7.5f, CassetteThrow = 4.5f; // m/s
        public const float GadgetThrow = 6.5f;
        public const float StaticFurStun = 1f, StaticFurCooldown = 10f;
        public const float BreakerRadius = 10f, BreakerSeconds = 30f;
        public const float BeaconSeconds = 5f;
        public const float LockReach = 3f;        // how close the door has to be for the lock
        public const float RescueRange = 25f;     // how far from the CCTV camera the rescue teleporter reaches

        public static PlayerItems Local { get; private set; }

        public GameObject BulbPrefab;       // the thrown decoys (registered network prefabs)
        public GameObject CassettePrefab;
        public GameObject MatPrefab, EmpPrefab, BatteryPrefab, KettlePrefab; // v0.25 gadgets (Gadget)

        public readonly NetworkVariable<byte> Slots = new(BaseSlots);
        public readonly NetworkVariable<uint> Packed = new(0u);        // one ItemKind byte per slot
        public readonly NetworkVariable<bool> HasShocker = new(false);
        public readonly NetworkVariable<bool> HasMeter = new(false);
        public readonly NetworkVariable<double> ShockReadyAt = new(0d);
        public readonly NetworkVariable<ulong> Perks = new(0ul);       // four bits per Perk
        public readonly NetworkVariable<double> StaticFurReadyAt = new(0d);
        public readonly NetworkVariable<double> BeaconAt = new(0d);    // a return beacon counting down (0: none)

        // After a defeat: the permanent upgrade this player keeps for the next run (a ShopGood, KeepNone: not chosen).
        public const byte KeepNone = byte.MaxValue;
        public readonly NetworkVariable<byte> Keep = new(KeepNone);

        // Owner: this one.
        public void ChooseKeep(ShopGood good) { if (IsOwner) ChooseKeepRpc(good); }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ChooseKeepRpc(ShopGood good)
        {
            var stage = StageDirector.Instance;
            if (stage != null && stage.IsSpawned && stage.Phase.Value == StagePhase.Defeat && UpgradeKeep.Owned(this).Contains(good)) Keep.Value = (byte)good;
        }

        public int Selected { get; private set; }                       // owner only
        public float SelectedAt { get; private set; } = -10f;
        public int SlotsBought => Mathf.Max(0, Slots.Value - BaseSlots);

        private PlayerInteractor interactor;
        private PlayerHealth health;
        private PlayerNose nose;
        private int automationSelect = -1;
        private bool automationUse, automationShock;
        private float nextBeaconBeep;

        // Development captures: the same as pressing the key.
        public void AutomationSelect(int slot) => automationSelect = slot;
        public void AutomationUse() => automationUse = true;
        public void AutomationShock() => automationShock = true;

        private void Awake()
        {
            interactor = GetComponent<PlayerInteractor>();
            health = GetComponent<PlayerHealth>();
            nose = GetComponent<PlayerNose>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer && health != null) health.IsDead.OnValueChanged += OnServerDeadChanged;
            if (!IsOwner) return;
            Local = this;
            Packed.OnValueChanged += OnPackedChanged;
            ItemHud.Ensure();
            StageScreens.Ensure();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && health != null) health.IsDead.OnValueChanged -= OnServerDeadChanged;
            Packed.OnValueChanged -= OnPackedChanged;
            ClearAttackLooks();
            if (Local == this) Local = null;
        }

        private bool Alive => health == null || !health.IsDead.Value;
        private double Now => NetworkManager != null ? NetworkManager.ServerTime.Time : 0d;
        public bool ShockReady => IsSpawned && HasShocker.Value && Now >= ShockReadyAt.Value;
        public float ShockWait => IsSpawned ? Mathf.Max(0f, (float)(ShockReadyAt.Value - Now)) : 0f;
        public float BeaconLeft => IsSpawned && BeaconAt.Value > 0d ? Mathf.Max(0f, (float)(BeaconAt.Value - Now)) : 0f;

        // ---------- perks ----------

        public int PerkLevel(Perk perk) => IsSpawned ? (int)((Perks.Value >> ((int)perk * 4)) & 0xful) : 0;

        // Any peer: how far `who` (anything on a player) has this perk. 0 for nothing.
        public static int Level(Component who, Perk perk) =>
            who != null && who.TryGetComponent<PlayerItems>(out var items) ? items.PerkLevel(perk) : 0;

        public void ServerAddPerk(Perk perk)
        {
            if (!IsServer) return;
            var level = Mathf.Min(15, PerkLevel(perk) + 1);
            var shift = (int)perk * 4;
            Perks.Value = (Perks.Value & ~(0xful << shift)) | ((ulong)level << shift);
        }

        // Host, a new run: every permanent upgrade kept here, and whatever is in the slots, is gone (UpgradeKeep).
        public void ServerClearUpgrades()
        {
            if (!IsServer) return;
            Perks.Value = 0ul;
            HasShocker.Value = HasMeter.Value = false;
            Slots.Value = BaseSlots;
            Packed.Value = Uses.Value = 0u;
            ServerEndAttacks();
            ShockReadyAt.Value = StaticFurReadyAt.Value = BeaconAt.Value = 0d;
            Keep.Value = KeepNone;
        }

        // Host: a creature hit this player. With static fur (and off cooldown) it is zapped back: stunned for a
        // second (a spider lets go). True when it was.
        public static bool ServerStaticFur(PlayerHealth p, TempMonster monster)
        {
            if (p == null || monster == null || !p.TryGetComponent<PlayerItems>(out var items) || !items.IsServer) return false;
            if (items.PerkLevel(Perk.StaticFur) == 0 || items.Now < items.StaticFurReadyAt.Value) return false;
            items.StaticFurReadyAt.Value = items.Now + StaticFurCooldown;
            if (!monster.ServerZap(StaticFurStun)) return false;
            items.StaticFurFxRpc(monster.NetworkObject);
            return true;
        }

        // ---------- slots ----------

        public ItemKind ItemAt(int slot) => slot < 0 || slot >= MaxSlots ? ItemKind.None : (ItemKind)((Packed.Value >> (slot * 8)) & 0xffu);

        public int FreeSlot
        {
            get
            {
                for (var i = 0; i < Slots.Value && i < MaxSlots; i++) if (ItemAt(i) == ItemKind.None) return i;
                return -1;
            }
        }

        public static string NameKey(ItemKind kind) => kind switch
        {
            ItemKind.DecoyBulb => "store.decoyBulb",
            ItemKind.DecoyCassette => "store.decoyCassette",
            ItemKind.Mat => "store.mat",
            ItemKind.Emp => "store.emp",
            ItemKind.Clamp => "store.clamp",
            ItemKind.DoorLock => "store.doorLock",
            ItemKind.Breaker => "store.breaker",
            ItemKind.Battery => "store.battery",
            ItemKind.FakeKettle => "store.fakeKettle",
            ItemKind.Beacon => "store.beacon",
            ItemKind.Swatter => "store.swatter",
            ItemKind.Overload => "store.overload",
            ItemKind.WaterGun => "store.waterGun",
            ItemKind.Harpoon => "store.harpoon",
            ItemKind.Coil => "store.coil",
            ItemKind.Mine => "store.mine",
            ItemKind.Nozzle => "store.nozzle",
            _ => "store.defib",
        };

        // The HUD icon's file in Resources/ItemIcons.
        public static string IconName(ItemKind kind) => kind switch
        {
            ItemKind.FakeKettle => "FakeKettle",
            _ => kind.ToString(),
        };

        private void ServerSet(int slot, ItemKind kind)
        {
            var mask = 0xffu << (slot * 8);
            Packed.Value = (Packed.Value & ~mask) | ((uint)kind << (slot * 8));
            ServerSetUses(slot, UsesOf(kind));
        }

        public bool ServerGive(ItemKind kind)
        {
            var slot = FreeSlot;
            if (!IsServer || kind == ItemKind.None || slot < 0) return false;
            ServerSet(slot, kind);
            return true;
        }

        private void OnServerDeadChanged(bool previous, bool dead)
        {
            if (!dead) return;
            Packed.Value = Uses.Value = 0u;
            ServerEndAttacks();
            BeaconAt.Value = 0d;
        }

        // Owner: never left pointing at an empty slot while another one holds something.
        private void OnPackedChanged(uint previous, uint current)
        {
            if (ItemAt(Selected) != ItemKind.None) { SelectedAt = Time.time; return; }
            for (var i = 0; i < MaxSlots; i++)
                if (ItemAt(i) != ItemKind.None) { Select(i); return; }
        }

        private void Select(int slot)
        {
            if (slot < 0 || slot >= Slots.Value) return;
            Selected = slot;
            SelectedAt = Time.time;
        }

        // ---------- owner input ----------

        private void Update()
        {
            if (IsServer && IsSpawned) { ServerTickBeacon(); ServerTickAttacks(); }
            if (!IsSpawned || !IsOwner) return;
            var k = Keyboard.current;
            var m = Mouse.current;
            var pinned = TempMonster.LocalPinned;
            var free = Alive && !pinned;
            // A clock spider on your head: only the wind-up clamp can still be picked and used.
            var ready = Alive && FirstPersonController.GameplayInputReady;
            if (ready && k != null)
                for (var i = 0; i < MaxSlots; i++) if (k[Key.Digit1 + i].wasPressedThisFrame) Select(i);
            if (automationSelect >= 0) Select(automationSelect);
            var use = automationUse || (ready && k != null && k.rKey.wasPressedThisFrame);
            var shock = automationShock || (ready && free && m != null && m.rightButton.wasPressedThisFrame);
            var told = automationShock;
            automationSelect = -1;
            automationUse = automationShock = false;
            OwnerTickPaw(free);
            if (PerkLevel(Perk.Lightning) > 0) { OwnerSpark(free && (AutomationSpark || (ready && m != null && m.rightButton.isPressed))); shock = told; } // (a tap close by still discharges)
            if (use && pinned && Alive && ItemAt(Selected) == ItemKind.Clamp) { ClampRpc((byte)Selected); return; }
            if (!free) return;
            if (use) OwnerUse();
            if (shock) OwnerShock();
        }

        private void OwnerUse()
        {
            var kind = ItemAt(Selected);
            if (OwnerAttackUse(kind)) return;
            switch (kind)
            {
                case ItemKind.None: return;
                case ItemKind.DecoyBulb:
                case ItemKind.DecoyCassette:
                case ItemKind.Emp:
                case ItemKind.Battery:
                    if (kind == ItemKind.Battery && (nose == null || nose.Energy.Value < 1f)) { ItemHud.Notice(GameText.Get("items.batteryEmpty"), true); return; }
                    ThrowRpc((byte)Selected, (byte)kind);
                    return;
                case ItemKind.Mat:
                case ItemKind.FakeKettle:
                    PlaceRpc((byte)Selected, (byte)kind);
                    return;
                case ItemKind.Clamp:
                    ItemHud.Notice(GameText.Get("items.clampIdle"), true);
                    return;
                case ItemKind.Breaker:
                    BreakerRpc((byte)Selected);
                    return;
                case ItemKind.Beacon:
                    if (BeaconLeft > 0f) return;
                    BeaconRpc((byte)Selected);
                    return;
                case ItemKind.DoorLock:
                {
                    var door = interactor != null && interactor.Target != null ? interactor.Target.GetComponent<SwingDoor>() : null;
                    if (door == null || door.IsWardrobe) { ItemHud.Notice(GameText.Get("items.needDoor"), true); return; }
                    if (door.Locked) { ItemHud.Notice(GameText.Format("door.locked", Mathf.CeilToInt(door.LockLeft)), true); return; }
                    LockRpc((byte)Selected, door.NetworkObject);
                    return;
                }
            }
            var body = interactor != null ? interactor.Target as Corpse : null;
            if (body == null || body.Player == null || !body.Player.IsDead.Value)
            {
                ItemHud.Notice(GameText.Get("items.needBody"), true);
                return;
            }
            DefibRpc((byte)Selected, body.NetworkObject);
        }

        private void OwnerShock()
        {
            if (!HasShocker.Value || interactor == null || interactor.Target is not TempMonster monster || !monster.Alive) return;
            if ((monster.NosePoint(interactor.EyePosition) - interactor.EyePosition).magnitude > ShockReach) return;
            if (!ShockReady) { ItemHud.Notice(GameText.Get("items.shockWait"), true); return; }
            if (nose == null || nose.Energy.Value < ShockCost)
            {
                ItemHud.Notice(GameText.Format("items.shockWeak", Mathf.RoundToInt(ShockCost)), true);
                return;
            }
            ShockRpc(monster.NetworkObject);
        }

        // Owner, from the CCTV view in the ship (rescue teleporter, a ship upgrade): pull this teammate or body home.
        public void RequestRescue(CctvCamera camera, NetworkObject target)
        {
            if (camera == null || target == null) return;
            RescueRpc(camera.NetworkObject, target);
        }

        // ---------- host ----------

        private bool ServerMayUse(byte slot, ItemKind kind) =>
            Alive && slot < Slots.Value && kind != ItemKind.None && ItemAt(slot) == kind && !TempMonster.Pinned(NetworkObjectId);

        // Out of the right paw, a little under the eye, but never through a wall you stand against.
        private Vector3 ServerHandPoint(out Vector3 forward)
        {
            var eye = interactor.EyePosition;
            forward = interactor.AimForward;
            var hand = forward * 0.7f + transform.right * 0.25f + Vector3.down * 0.25f;
            var reach = hand.magnitude;
            if (SkinnedHitboxes.Cast(eye, hand / reach, reach + 0.15f, transform, null, out var hit)) reach = Mathf.Max(0f, hit.distance - 0.15f);
            return eye + hand.normalized * reach;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ThrowRpc(byte slot, byte kindByte)
        {
            var kind = (ItemKind)kindByte;
            if (!ServerMayUse(slot, kind) || interactor == null) return;
            var prefab = kind switch
            {
                ItemKind.DecoyBulb => BulbPrefab,
                ItemKind.DecoyCassette => CassettePrefab,
                ItemKind.Emp => EmpPrefab,
                ItemKind.Battery => BatteryPrefab,
                ItemKind.Overload => OverloadPrefab,
                _ => null,
            };
            if (prefab == null) return;
            if (kind == ItemKind.Battery && (nose == null || nose.Energy.Value < 1f)) return;
            ServerSet(slot, ItemKind.None);
            var at = ServerHandPoint(out var forward);
            var go = Instantiate(prefab, at, Quaternion.Euler(0f, transform.eulerAngles.y + 180f, 0f));
            if (go.TryGetComponent<Gadget>(out var gadget))
            {
                if (kind == ItemKind.Battery) gadget.ServerPreset(nose.ServerTake(Mathf.Min(Gadget.BatteryWatts, nose.Energy.Value)));
                go.GetComponent<NetworkObject>().Spawn(true);
                gadget.ServerThrow(this, forward * GadgetThrow + Vector3.up * 1.2f);
                return;
            }
            go.GetComponent<NetworkObject>().Spawn(true);
            go.GetComponent<DecoyDevice>().ServerThrow(this, forward * (kind == ItemKind.DecoyBulb ? BulbThrow : CassetteThrow) + Vector3.up * 1.2f);
        }

        // Mat and fake kettle: set down on the floor a step in front of you.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PlaceRpc(byte slot, byte kindByte)
        {
            var kind = (ItemKind)kindByte;
            if (!ServerMayUse(slot, kind) || interactor == null) return;
            var prefab = kind == ItemKind.Mat ? MatPrefab : kind == ItemKind.FakeKettle ? KettlePrefab : kind == ItemKind.Mine ? MinePrefab : kind == ItemKind.Coil ? CoilPrefab : null;
            if (prefab == null) return;
            var flat = Vector3.ProjectOnPlane(interactor.AimForward, Vector3.up);
            flat = flat.sqrMagnitude > 0.001f ? flat.normalized : transform.forward;
            var eye = interactor.EyePosition;
            var ahead = 0.9f;
            if (SkinnedHitboxes.Cast(eye, flat, ahead + 0.3f, transform, null, out var wall)) ahead = Mathf.Max(0.2f, wall.distance - 0.35f);
            var over = eye + flat * ahead;
            var spot = Physics.Raycast(over, Vector3.down, out var floor, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? floor.point + Vector3.up * 0.04f : transform.position + flat * 0.8f;
            ServerSet(slot, ItemKind.None);
            var go = Instantiate(prefab, spot, Quaternion.LookRotation(-flat, Vector3.up));
            go.GetComponent<NetworkObject>().Spawn(true);
            PlaceFxRpc(spot);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ClampRpc(byte slot)
        {
            if (!Alive || slot >= Slots.Value || ItemAt(slot) != ItemKind.Clamp) return;
            if (!TempMonster.ServerClampOff(health)) return;
            ServerSet(slot, ItemKind.None);
            ClampFxRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void LockRpc(byte slot, NetworkObjectReference doorRef)
        {
            if (!ServerMayUse(slot, ItemKind.DoorLock) || interactor == null) return;
            if (!doorRef.TryGet(out var obj) || !obj.TryGetComponent<SwingDoor>(out var door) || door.Locked) return;
            if (Vector3.Distance(interactor.EyePosition, door.transform.position + Vector3.up) > LockReach + Interactable.ServerRangeSlack + 0.8f) return;
            if (!door.ServerLock()) return;
            ServerSet(slot, ItemKind.None);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void BreakerRpc(byte slot)
        {
            if (!ServerMayUse(slot, ItemKind.Breaker)) return;
            ServerSet(slot, ItemKind.None);
            var count = PowerLamp.ServerDarken(transform.position, BreakerRadius, BreakerSeconds);
            BreakerFxRpc(count);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void BeaconRpc(byte slot)
        {
            if (!ServerMayUse(slot, ItemKind.Beacon) || BeaconAt.Value > 0d) return;
            ServerSet(slot, ItemKind.None);
            BeaconAt.Value = Now + BeaconSeconds;
        }

        // Host: the beacon's countdown ends: home to the ship, with the body you carry.
        private void ServerTickBeacon()
        {
            if (BeaconAt.Value <= 0d) return;
            if (!Alive) { BeaconAt.Value = 0d; return; }
            if (Time.time >= nextBeaconBeep)
            {
                nextBeaconBeep = Time.time + 0.5f;
                BeaconBeepRpc();
            }
            if (Now < BeaconAt.Value) return;
            BeaconAt.Value = 0d;
            var stage = StageDirector.Instance;
            if (stage == null || stage.Phase.Value == StagePhase.Shop) return;
            var carried = interactor != null ? interactor.HeldGrabbable as Corpse : null;
            var home = RoomController.PickRespawnPosition(transform);
            var from = transform.position;
            ServerSendHome(health, null, home);
            if (carried != null) carried.ServerTeleport(home + transform.forward * 0.9f + Vector3.up * 0.6f);
            TeleportFxRpc(from, home);
        }

        // Host: a living player or a body to the ship.
        private static void ServerSendHome(PlayerHealth player, Corpse body, Vector3 home)
        {
            if (body != null) { body.ServerTeleport(home + Vector3.up * 0.6f); return; }
            if (player == null) return;
            if (player.TryGetComponent<PlayerInteractor>(out var hands)) hands.ServerLetGoOfEverything();
            player.ServerTeleport(home, player.transform.eulerAngles.y);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RescueRpc(NetworkObjectReference cameraRef, NetworkObjectReference targetRef)
        {
            var stage = StageDirector.Instance;
            if (!Alive || stage == null || !stage.HasUpgrade(ShipUpgrade.Teleporter) || !stage.InShip(transform.position)) return;
            if (Now < stage.RescueReadyAt.Value) { RescueAnswerRpc(false, true); return; }
            if (!cameraRef.TryGet(out var camObj) || !camObj.TryGetComponent<CctvCamera>(out var cam) || !cam.Online) return;
            if (!targetRef.TryGet(out var targetObj)) return;
            var player = targetObj.GetComponent<PlayerHealth>();
            var body = targetObj.GetComponent<Corpse>();
            if (player != null && (player == health || player.IsDead.Value)) player = null;
            if (player == null && body == null) return;
            var at = body != null ? body.transform.position : player.transform.position + Vector3.up * 0.7f;
            if (stage.InShip(at)) return;
            var lens = cam.Lens != null ? cam.Lens.position : cam.transform.position;
            if (Vector3.Distance(lens, at) > RescueRange) { RescueAnswerRpc(false, false); return; }
            var home = RoomController.PickRespawnPosition(player != null ? player.transform : transform);
            ServerSendHome(player, body, home);
            stage.RescueReadyAt.Value = Now + StageDirector.RescueCooldown;
            TeleportFxRpc(at, home);
            RescueAnswerRpc(true, false);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void RescueAnswerRpc(bool done, bool cooling) =>
            ItemHud.Notice(GameText.Get(done ? "ship.rescued" : cooling ? "ship.rescueWait" : "ship.rescueFar"), !done);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DefibRpc(byte slot, NetworkObjectReference bodyRef)
        {
            if (!ServerMayUse(slot, ItemKind.Defib)) return;
            if (!bodyRef.TryGet(out var obj) || !obj.TryGetComponent<Corpse>(out var body) || !body.ServerInRange(interactor)) return;
            var dead = body.Player;
            if (dead == null || !dead.IsDead.Value) return;
            if (StageDirector.Instance != null && StageDirector.Instance.IsLeftBehind(dead)) return;
            var at = body.transform.position;
            body.ServerReviveFx();
            if (!dead.ServerRevive(dead.transform.position, DefibHealth, true)) return; // (already coming back)
            StageTally.Of(OwnerClientId).Revives++;
            ServerSet(slot, ItemKind.None);
            DefibFxRpc(at);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ShockRpc(NetworkObjectReference monsterRef)
        {
            if (!Alive || !HasShocker.Value || Now < ShockReadyAt.Value - 0.1d || nose == null || nose.Energy.Value < ShockCost) return;
            if (TempMonster.Pinned(NetworkObjectId)) return;
            if (!monsterRef.TryGet(out var obj) || !obj.TryGetComponent<TempMonster>(out var monster)) return;
            var eye = interactor.EyePosition;
            var point = monster.NosePoint(eye);
            if ((point - eye).magnitude > ShockReach + 0.9f) return; // (a moving creature, a little lag)
            if (SkinnedHitboxes.Linecast(eye, point, transform, monster.transform, out var hit) && !hit.collider.transform.IsChildOf(monster.transform)) return;
            if (!monster.ServerShock(interactor, ShockSeconds)) return;
            // the high-voltage nose: with enough in the tank it hurts as well
            var high = PerkLevel(Perk.HighVoltage) > 0 && nose.Energy.Value >= HighVoltageCost;
            nose.ServerTake(high ? HighVoltageCost : ShockCost);
            if (high) monster.ServerHurt(HighVoltageWatts, eye);
            ShockReadyAt.Value = Now + ShockCooldown;
            ShockFxRpc(monster.NetworkObject, point);
        }

        // ---------- every peer ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShockFxRpc(NetworkObjectReference monsterRef, Vector3 point)
        {
            monsterRef.TryGet(out var obj);
            ShockArc.Play(nose != null ? nose.TipPosition : transform.position, point, obj != null ? obj.GetComponent<TempMonster>() : null, ShockSeconds);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void StaticFurFxRpc(NetworkObjectReference monsterRef)
        {
            monsterRef.TryGet(out var obj);
            var monster = obj != null ? obj.GetComponent<TempMonster>() : null;
            var from = transform.position + Vector3.up * 0.8f;
            ProtoAudio.PlayPitched(ProtoSound.Zap, from, 0.8f, 1.3f);
            if (monster == null) return;
            foreach (var side in new[] { -0.25f, 0f, 0.25f })
                ShockArc.Play(from + transform.right * side, monster.transform.position + Vector3.up * 0.6f, monster, StaticFurStun);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void DefibFxRpc(Vector3 at)
        {
            ProtoAudio.Play(ProtoSound.BreakerThrow, at, 0.8f);
            ProtoAudio.PlayPitched(ProtoSound.DoorThud, at, 0.7f, 0.8f);   // the body jumps
            var eye = interactor != null ? interactor.EyePosition + interactor.AimForward * 0.4f : transform.position;
            foreach (var side in new[] { -0.18f, 0.18f })
                ShockArc.Play(eye + transform.right * side + Vector3.down * 0.25f, at + transform.right * side + Vector3.up * 0.2f, null, 0f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void PlaceFxRpc(Vector3 at) => ProtoAudio.PlayPitched(ProtoSound.Clunk, at, 0.5f, 1.2f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ClampFxRpc()
        {
            var at = transform.position + Vector3.up * 1.1f;
            ProtoAudio.PlayPitched(ProtoSound.Clunk, at, 0.9f, 0.8f);
            ProtoAudio.PlayPitched(ProtoSound.DoorLatch, at, 0.7f, 1.1f);
            if (IsOwner) ItemHud.Notice(GameText.Get("items.clampDone"), false);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BreakerFxRpc(int lamps)
        {
            ProtoAudio.PlayPitched(ProtoSound.BreakerThrow, transform.position + Vector3.up, 0.6f, 1.1f);
            if (IsOwner) ItemHud.Notice(GameText.Format("items.breakerDone", lamps), lamps == 0);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BeaconBeepRpc() => ProtoAudio.PlayPitched(ProtoSound.Beep, transform.position + Vector3.up, 0.6f, 1f + 0.05f * (BeaconSeconds - BeaconLeft));

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void TeleportFxRpc(Vector3 from, Vector3 to)
        {
            ProtoAudio.PlayPitched(ProtoSound.BreakerThrow, from + Vector3.up, 0.8f, 0.85f);
            ProtoAudio.PlayPitched(ProtoSound.Zap, to + Vector3.up, 0.8f, 1.2f);
            ShockArc.Play(from, from + Vector3.up * 2.2f, null, 0f);
            ShockArc.Play(to + Vector3.up * 2.2f, to, null, 0f);
        }
    }
}
