using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum SupplyPhase : byte { Idle, Incoming, Open }
    // Only append (sent over the network as bytes).
    public enum SupplyItem : byte
    {
        Medkit, Adrenaline,
        DecoyBulb, DecoyCassette, Emp, Mat, Breaker, Clamp, DoorLock, PortableBattery,   // v0.25: shop consumables, dearer
        Horn,                                                                            // v0.25: the ship's horn (no drop)
    }
    public enum SupplyCategory : byte { Medical, Tools, Defense, Ship }

    // Item support station: a drop box out in the facility. Someone in the ship buys an item on the ship's
    // supply terminal (paid with the team's money); a few seconds later the box's beacon spins, its hatch flips up
    // and a tray slides out with that item. Whoever is out there clicks to use it: a medkit heals, an
    // adrenaline shot gives a stretch of tireless running. Then the hatch closes and the next order can come.
    // Host writes the phase; every peer animates from it.
    public sealed class SupplyStation : Interactable
    {
        public const float IncomingSeconds = 5f;
        public const float FastIncomingSeconds = 2f;   // with fast delivery (ship upgrade)
        public const float TerminalMarkup = 1.2f;      // consumables cost a fifth more out here than in the shop
        public static float Incoming => StageDirector.Has(ShipUpgrade.FastDelivery) ? FastIncomingSeconds : IncomingSeconds;
        public const int MedkitHeal = 40;
        public const float AdrenalineSeconds = 20f;

        // What the ship's supply terminal sells, in list order, and the prices in dollars (the team's money,
        // exchanged from surplus power at the transmitter).
        public static readonly SupplyItem[] Catalog =
        {
            SupplyItem.Medkit, SupplyItem.Adrenaline,
            SupplyItem.DecoyBulb, SupplyItem.DecoyCassette, SupplyItem.Emp, SupplyItem.Breaker,
            SupplyItem.Mat, SupplyItem.Clamp, SupplyItem.DoorLock, SupplyItem.PortableBattery,
            SupplyItem.Horn,
        };

        // The shop good a consumable here is (its price, name, effect and slot item).
        public static ShopGood? Good(SupplyItem item) => item switch
        {
            SupplyItem.DecoyBulb => ShopGood.DecoyBulb,
            SupplyItem.DecoyCassette => ShopGood.DecoyCassette,
            SupplyItem.Emp => ShopGood.Emp,
            SupplyItem.Mat => ShopGood.Mat,
            SupplyItem.Breaker => ShopGood.Breaker,
            SupplyItem.Clamp => ShopGood.Clamp,
            SupplyItem.DoorLock => ShopGood.DoorLock,
            SupplyItem.PortableBattery => ShopGood.PortableBattery,
            _ => null,
        };

        public static int Price(SupplyItem item)
        {
            var good = Good(item);
            if (good.HasValue) return Mathf.RoundToInt(ShopShelfItem.Price(good.Value) * TerminalMarkup);
            return item switch
            {
                SupplyItem.Medkit => 40,
                SupplyItem.Horn => 0,
                _ => 25,
            };
        }

        public static string NameKey(SupplyItem item)
        {
            var good = Good(item);
            if (good.HasValue) return ShopShelfItem.NameKey(good.Value);
            return item switch
            {
                SupplyItem.Medkit => "supply.medkit",
                SupplyItem.Horn => "supply.horn",
                _ => "supply.adrenaline",
            };
        }

        // The terminal's footer line for an item.
        public static string Effect(SupplyItem item)
        {
            var good = Good(item);
            if (good.HasValue) return ShopShelfItem.Effect(good.Value, PlayerItems.Local);
            return item switch
            {
                SupplyItem.Medkit => GameText.Get("hover.medkitEffect"),
                SupplyItem.Horn => GameText.Get(StageDirector.Has(ShipUpgrade.Horn) ? "supply.hornEffect" : "supply.hornLocked"),
                _ => GameText.Get("hover.adrenalineEffect"),
            };
        }

        // The terminal's tabs, in order, and which tab each item is listed under.
        public static readonly SupplyCategory[] Categories = { SupplyCategory.Medical, SupplyCategory.Tools, SupplyCategory.Defense, SupplyCategory.Ship };
        public static SupplyCategory Category(SupplyItem item) => item switch
        {
            SupplyItem.Medkit or SupplyItem.Adrenaline => SupplyCategory.Medical,
            SupplyItem.DecoyBulb or SupplyItem.DecoyCassette or SupplyItem.Breaker or SupplyItem.PortableBattery => SupplyCategory.Tools,
            SupplyItem.Horn => SupplyCategory.Ship,
            _ => SupplyCategory.Defense,
        };
        public static string CategoryKey(SupplyCategory category) => category switch
        {
            SupplyCategory.Tools => "shop.tabTools",
            SupplyCategory.Defense => "shop.tabDefense",
            SupplyCategory.Ship => "shop.tabShip",
            _ => "shop.tabMedical",
        };

        // Not a drop: done at once from the terminal.
        public static bool Instant(SupplyItem item) => item == SupplyItem.Horn;

        // Can this be ordered now?
        public bool Available(SupplyItem item)
        {
            if (item != SupplyItem.Horn) return true;
            var stage = StageDirector.Instance;
            return stage != null && stage.HasUpgrade(ShipUpgrade.Horn) && stage.NetTime >= stage.HornReadyAt.Value;
        }

        public static SupplyStation Instance { get; private set; }

        public Transform Hatch;        // pivot on the top edge, opens about local X
        public Transform Tray;         // slides out along local Z
        public GameObject MedkitModel, AdrenalineModel;
        public GameObject[] ItemModels = System.Array.Empty<GameObject>();   // by SupplyItem (v0.25 consumables on the tray)
        public Renderer Lamp;
        public Light Beacon;

        public readonly NetworkVariable<SupplyPhase> Phase = new(SupplyPhase.Idle);
        public readonly NetworkVariable<double> PhaseStart = new(0d);
        public readonly NetworkVariable<SupplyItem> Item = new(SupplyItem.Medkit);

        private float open;
        private Vector3 trayHome;
        private float nextBeep;
        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public bool IsBusy => IsSpawned && Phase.Value != SupplyPhase.Idle;

        protected override void Awake()
        {
            base.Awake();
            Instance = this;
            block = new MaterialPropertyBlock();
            if (Tray != null) trayHome = Tray.localPosition;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            Phase.Value = SupplyPhase.Idle;
            Item.Value = SupplyItem.Medkit;
        }

        // Server: the console paid for a drop.
        public bool ServerRequest(SupplyItem item)
        {
            if (!IsServer || Phase.Value != SupplyPhase.Idle) return false;
            Item.Value = item;
            Phase.Value = SupplyPhase.Incoming;
            PhaseStart.Value = NetTime;
            return true;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (IsSpawned && Phase.Value == SupplyPhase.Open && open > 0.8f)
            {
                prompt = GameText.Get(NameKey(Item.Value));
                return InteractKind.Press;
            }
            prompt = string.Empty;
            return InteractKind.None;
        }

        public override string HoverInfo(PlayerInteractor who)
        {
            if (!IsSpawned) return string.Empty;
            return Phase.Value switch
            {
                SupplyPhase.Open => GameText.Get(NameKey(Item.Value)) + "\n" + Effect(Item.Value),
                SupplyPhase.Incoming => GameText.Get("supply.sending"),
                _ => GameText.Get("hover.supplyIdle"),
            };
        }

        public override void ServerUse(PlayerInteractor who)
        {
            if (Phase.Value != SupplyPhase.Open) return;
            var good = Good(Item.Value);
            if (good.HasValue)
            {
                // a consumable: into one of the slots, or it stays on the tray
                var items = who.GetComponent<PlayerItems>();
                if (items == null || !items.ServerGive(ShopShelfItem.Consumable(good.Value))) { FullRpc(who.OwnerClientId); return; }
            }
            else if (Item.Value == SupplyItem.Medkit)
            {
                var health = who.GetComponent<PlayerHealth>();
                if (health == null || health.IsDead.Value || health.Health.Value >= health.Max) return;
                health.Health.Value = Mathf.Min(health.Max, health.Health.Value + MedkitHeal);
            }
            else
            {
                var motor = who.GetComponent<FirstPersonController>();
                if (motor == null) return;
                motor.BoostRpc(AdrenalineSeconds);
            }
            Phase.Value = SupplyPhase.Idle;
            PhaseStart.Value = NetTime;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void FullRpc(ulong client)
        {
            if (NetworkManager.LocalClientId == client) CoOpHorror.UI.ItemHud.Notice(GameText.Get("store.slotsFull"), true);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var phase = Phase.Value;
            var elapsed = (float)(NetTime - PhaseStart.Value);
            if (IsServer && phase == SupplyPhase.Incoming && elapsed >= Incoming)
            {
                Phase.Value = SupplyPhase.Open;
                PhaseStart.Value = NetTime;
                ProtoAudio.Play(ProtoSound.Delivery, transform.position + Vector3.up, 0.8f);
            }

            open = Mathf.MoveTowards(open, phase == SupplyPhase.Open ? 1f : 0f, Time.deltaTime * 1.4f);
            var o = Mathf.SmoothStep(0f, 1f, open);
            if (Hatch != null) Hatch.localRotation = Quaternion.Euler(-100f * Mathf.Clamp01(o * 1.6f), 0f, 0f);
            if (Tray != null) Tray.localPosition = trayHome + Vector3.forward * (0.42f * Mathf.Clamp01(o * 1.6f - 0.6f));
            var showItem = phase == SupplyPhase.Open || open > 0.01f && phase != SupplyPhase.Idle;
            if (MedkitModel != null) MedkitModel.SetActive(showItem && Item.Value == SupplyItem.Medkit);
            if (AdrenalineModel != null) AdrenalineModel.SetActive(showItem && Item.Value == SupplyItem.Adrenaline);
            for (var i = 0; i < ItemModels.Length; i++)
                if (ItemModels[i] != null) ItemModels[i].SetActive(showItem && (int)Item.Value == i);

            // beeping and a spinning amber beacon while the drop is on its way
            if (phase == SupplyPhase.Incoming && Time.time >= nextBeep)
            {
                nextBeep = Time.time + 0.8f;
                ProtoAudio.PlayPitched(ProtoSound.Beep, transform.position + Vector3.up * 1.5f, 0.7f, 1.4f);
            }
            if (Beacon != null)
            {
                Beacon.enabled = phase != SupplyPhase.Idle;
                Beacon.transform.localRotation = Quaternion.Euler(0f, Time.time * 360f, 0f);
            }
            if (Lamp != null)
            {
                var color = phase switch
                {
                    SupplyPhase.Incoming => Mathf.PingPong(Time.time * 3f, 1f) > 0.5f ? new Color(1f, 0.65f, 0.1f) : new Color(0.3f, 0.15f, 0.02f),
                    SupplyPhase.Open => new Color(0.3f, 1f, 0.4f),
                    _ => new Color(0.12f, 0.2f, 0.12f),
                };
                Lamp.GetPropertyBlock(block);
                block.SetColor(BaseColor, color);
                Lamp.SetPropertyBlock(block);
            }
        }
    }
}
