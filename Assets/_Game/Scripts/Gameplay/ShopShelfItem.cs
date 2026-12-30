using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Serialized in the scene and sent over the network: only append.
    public enum ShopGood : byte
    {
        HealthBooster, StaminaBooster,
        BigTank, InsulatingFur, DischargeNose, Multimeter, SlotPouch,   // permanent, the buyer's only
        DecoyBulb, DecoyCassette, Defib,                                // consumables, into a slot
        // v0.25 character upgrades (permanent, the buyer's only)
        Turbo, LongNose, MoleEyes, Flashlight, CrouchCharge, SprintLegs, RubberSoles, Antenna, StaticFur, NoseToNose,
        // v0.25 monster counters (consumables; the transformer is permanent)
        Mat, Emp, Clamp, DoorLock, Breaker, PortableBattery, Transformer, FakeAppliance, Beacon,
        // v0.25 ship upgrades (the whole team's)
        ShipTeleporter, ShipHorn, ShipDelivery, ShipExchanger,   // (horn and delivery: not sold any more, see Retired)
        // v0.30 attack items (consumables; the high-voltage nose and the lightning receiver are permanent)
        Swatter, OverloadGrenade, HighVoltageNose, WaterGun, Harpoon, TeslaCoil, LightningReceiver, Mine, Nozzle,
    }

    // What came of pressing buy.
    public enum ShopAnswer : byte { Bought, NoMoney, SlotsFull, Owned, Maxed, SoldOut, NeedsShocker }

    // A product on a shop shelf, with its price tag under it. Look at it to read the name, effect and price
    // (ItemHud's card); left-click buys it with the team's money. A permanent upgrade works on the buyer at once and only on them; a
    // consumable goes into one of their slots (PlayerItems), and is refused when they are full. A ship upgrade is
    // the whole team's. The shelf spot restocks a few seconds later. Host validates and pays; everyone sees the
    // spot empty while it restocks.
    // There is one display counter: every visit (v0.26) the host draws MinOnShow-MaxOnShow of all the goods for it,
    // spread evenly round its crescent; the rest are hidden and cannot be bought until a later visit draws them.
    // Every visit too (v0.25): prices move a little (90-115 %), one good on show is on sale (30-50 % off), the
    // strongest consumables come in a stock of 1-2, and buying a stackable upgrade again costs a quarter more each
    // time.
    public sealed partial class ShopShelfItem : Interactable
    {
        public const float RestockSeconds = 4f;
        public const int HealthAmount = 20;
        public const float StaminaAmount = 10f;
        public const float SlotMarkup = 1.25f;   // every further slot pouch costs a quarter more
        public const float RebuyMarkup = 1.25f;  // ... and so does any stackable upgrade bought again
        public const int MaxTurbo = 4, MaxTorch = 3;
        public const int MinOnShow = 5, MaxOnShow = 8;
        public const int MaxAttacks = 2;         // attack items on the counter at once, at most
        // The counter is a crescent open to the player (tools/blender/make_store.py, GOODS_R): the goods stand on a
        // circle about a point this far in front of the middle one, at most WidestStep degrees apart.
        public const float ShowRadius = 2.87f, ShowArc = 104f, WidestStep = 17f;

        private const float PopupSize = 0.35f;   // read from arm's length over the counter

        public static readonly List<ShopShelfItem> All = new();

        public ShopGood Good;
        public GameObject Model;       // hidden while the spot restocks
        public GameObject Tag;         // its price tag, hidden with it when it is not on show

        public readonly NetworkVariable<double> RestockAt = new(0d);
        public readonly NetworkVariable<byte> PricePercent = new(100);
        public readonly NetworkVariable<byte> SalePercent = new(0);
        public readonly NetworkVariable<sbyte> Stock = new(-1);      // -1: as many as you like
        // Its place on the counter this visit: 0 = not on show, else how many are on show * 16 + 1 + its number
        // from the player's left. One value, so a peer never sees half a change.
        public readonly NetworkVariable<byte> Spot = new(0);

        private Vector3 counterCentre;  // where the scene has it, and the way it faces there
        private Quaternion counterFacing;
        private byte placed;

        public bool OnShow => IsSpawned && Spot.Value != 0;

        public static ShopShelfItem Of(ShopGood good)
        {
            foreach (var item in All) if (item != null && item.Good == good) return item;
            return null;
        }

        public static int Price(ShopGood good) => good switch
        {
            ShopGood.HealthBooster => 40,
            ShopGood.StaminaBooster => 30,
            ShopGood.BigTank => 50,
            ShopGood.InsulatingFur => 45,
            ShopGood.DischargeNose => 90,
            ShopGood.Multimeter => 40,
            ShopGood.SlotPouch => 80,
            ShopGood.DecoyBulb => 15,
            ShopGood.DecoyCassette => 15,
            ShopGood.Defib => 60,
            ShopGood.Turbo => 45,
            ShopGood.LongNose => 35,
            ShopGood.MoleEyes => 40,
            ShopGood.Flashlight => 25,
            ShopGood.CrouchCharge => 30,
            ShopGood.SprintLegs => 40,
            ShopGood.RubberSoles => 40,
            ShopGood.Antenna => 50,
            ShopGood.StaticFur => 120,
            ShopGood.NoseToNose => 20,
            ShopGood.Mat => 25,
            ShopGood.Emp => 30,
            ShopGood.Clamp => 20,
            ShopGood.DoorLock => 20,
            ShopGood.Breaker => 25,
            ShopGood.PortableBattery => 35,
            ShopGood.Transformer => 100,
            ShopGood.FakeAppliance => 10,
            ShopGood.Beacon => 80,
            ShopGood.ShipTeleporter => 300,
            ShopGood.ShipExchanger => 400,
            ShopGood.Swatter => 40,
            ShopGood.OverloadGrenade => 40,
            ShopGood.HighVoltageNose => 130,
            ShopGood.WaterGun => 20,
            ShopGood.Harpoon => 45,
            ShopGood.TeslaCoil => 50,
            ShopGood.LightningReceiver => 160,
            ShopGood.Mine => 35,
            ShopGood.Nozzle => 30,
            _ => 30,
        };

        private static readonly int[] TorchPrices = { 25, 60, 120 };

        public static bool IsShip(ShopGood good) => good is >= ShopGood.ShipTeleporter and <= ShopGood.ShipExchanger;
        // Worked through the ship's supply terminal, which went with the supply station (v0.32). Their numbers stay taken.
        public static bool Retired(ShopGood good) => good is ShopGood.ShipHorn or ShopGood.ShipDelivery;
        public static bool IsAttack(ShopGood good) => good >= ShopGood.Swatter;

        public static ShipUpgrade Upgrade(ShopGood good) => good switch
        {
            ShopGood.ShipTeleporter => ShipUpgrade.Teleporter,
            ShopGood.ShipExchanger => ShipUpgrade.Exchanger,
            _ => ShipUpgrade.None,
        };

        public static Perk? PerkOf(ShopGood good) => good switch
        {
            ShopGood.Turbo => Perk.Turbo,
            ShopGood.LongNose => Perk.LongNose,
            ShopGood.MoleEyes => Perk.MoleEyes,
            ShopGood.Flashlight => Perk.Torch,
            ShopGood.CrouchCharge => Perk.CrouchCharge,
            ShopGood.SprintLegs => Perk.SprintLegs,
            ShopGood.RubberSoles => Perk.RubberSoles,
            ShopGood.Antenna => Perk.Antenna,
            ShopGood.StaticFur => Perk.StaticFur,
            ShopGood.NoseToNose => Perk.NoseToNose,
            ShopGood.Transformer => Perk.Transformer,
            ShopGood.HighVoltageNose => Perk.HighVoltage,
            ShopGood.LightningReceiver => Perk.Lightning,
            _ => null,
        };

        // How many of a stackable good this player has bought already (each one again costs a quarter more).
        private static int Bought(ShopGood good, PlayerItems who)
        {
            if (who == null || !who.IsSpawned) return 0;
            switch (good)
            {
                case ShopGood.HealthBooster: return who.PerkLevel(Perk.HealthBuys);
                case ShopGood.StaminaBooster: return who.PerkLevel(Perk.StaminaBuys);
                case ShopGood.BigTank: return who.TryGetComponent<PlayerNose>(out var n) && n.IsSpawned ? Mathf.RoundToInt(n.TankBonus.Value / PlayerNose.BigTankWatts) : 0;
                case ShopGood.InsulatingFur: return who.TryGetComponent<PlayerNose>(out var f) && f.IsSpawned ? Mathf.Min(f.Fur.Value, PlayerNose.MaxFur - 1) : 0;
                case ShopGood.SlotPouch: return Mathf.Min(who.SlotsBought, PlayerItems.MaxSlots - PlayerItems.BaseSlots - 1); // (all bought: the last price stays up)
                case ShopGood.Turbo: return Mathf.Min(who.PerkLevel(Perk.Turbo), MaxTurbo - 1);
                default: return 0;
            }
        }

        // What it costs this player before the visit's price changes (null: somebody who owns nothing yet).
        public static int PriceFor(ShopGood good, PlayerItems who)
        {
            if (good == ShopGood.Flashlight)
            {
                var tier = who != null && who.IsSpawned ? Mathf.Min(who.PerkLevel(Perk.Torch), MaxTorch - 1) : 0;
                return TorchPrices[tier];
            }
            var price = Price(good);
            var bought = Bought(good, who);
            return bought == 0 ? price : Mathf.RoundToInt(price * Mathf.Pow(good == ShopGood.SlotPouch ? SlotMarkup : RebuyMarkup, bought));
        }

        // ... and on this shelf, this visit.
        public int PriceFor(PlayerItems who)
        {
            var price = (float)PriceFor(Good, who);
            if (!IsSpawned) return Mathf.RoundToInt(price);
            price *= PricePercent.Value / 100f;
            price *= 1f - SalePercent.Value / 100f;
            return Mathf.Max(1, Mathf.RoundToInt(price));
        }

        public bool SoldOut => IsSpawned && Stock.Value == 0;

        public static string NameKey(ShopGood good) => good switch
        {
            ShopGood.HealthBooster => "store.healthBooster",
            ShopGood.StaminaBooster => "store.staminaBooster",
            ShopGood.BigTank => "store.bigTank",
            ShopGood.InsulatingFur => "store.fur",
            ShopGood.DischargeNose => "store.shocker",
            ShopGood.Multimeter => "store.meter",
            ShopGood.SlotPouch => "store.slot",
            ShopGood.DecoyBulb => "store.decoyBulb",
            ShopGood.DecoyCassette => "store.decoyCassette",
            ShopGood.Defib => "store.defib",
            ShopGood.Turbo => "store.turbo",
            ShopGood.LongNose => "store.longNose",
            ShopGood.MoleEyes => "store.moleEyes",
            ShopGood.Flashlight => "store.torch",
            ShopGood.CrouchCharge => "store.crouchCharge",
            ShopGood.SprintLegs => "store.sprintLegs",
            ShopGood.RubberSoles => "store.rubberSoles",
            ShopGood.Antenna => "store.antenna",
            ShopGood.StaticFur => "store.staticFur",
            ShopGood.NoseToNose => "store.noseToNose",
            ShopGood.Mat => "store.mat",
            ShopGood.Emp => "store.emp",
            ShopGood.Clamp => "store.clamp",
            ShopGood.DoorLock => "store.doorLock",
            ShopGood.Breaker => "store.breaker",
            ShopGood.PortableBattery => "store.battery",
            ShopGood.Transformer => "store.transformer",
            ShopGood.FakeAppliance => "store.fakeKettle",
            ShopGood.Beacon => "store.beacon",
            ShopGood.ShipTeleporter => "store.shipTeleporter",
            ShopGood.Swatter => "store.swatter",
            ShopGood.OverloadGrenade => "store.overload",
            ShopGood.HighVoltageNose => "store.highVoltage",
            ShopGood.WaterGun => "store.waterGun",
            ShopGood.Harpoon => "store.harpoon",
            ShopGood.TeslaCoil => "store.coil",
            ShopGood.LightningReceiver => "store.lightning",
            ShopGood.Mine => "store.mine",
            ShopGood.Nozzle => "store.nozzle",
            _ => "store.shipExchanger",
        };

        // What buying it now does for this player.
        public static string Effect(ShopGood good, Component who)
        {
            var items = who != null ? who.GetComponent<PlayerItems>() : null;
            int Level(Perk perk) => items != null ? items.PerkLevel(perk) : 0;
            switch (good)
            {
                case ShopGood.HealthBooster: return GameText.Format("store.healthEffect", HealthAmount);
                case ShopGood.StaminaBooster: return GameText.Format("store.staminaEffect", Mathf.RoundToInt(StaminaAmount));
                case ShopGood.BigTank: return GameText.Format("store.bigTankEffect", Mathf.RoundToInt(PlayerNose.BigTankWatts)) + "\n" + GameText.Format("store.bigTankCost", Percent(PlayerFoley.BigTankSloshFrom));
                case ShopGood.InsulatingFur:
                {
                    var nose = who != null ? who.GetComponent<PlayerNose>() : null;
                    var leak = nose != null ? nose.LeakShare : PlayerNose.LeakOnHit;
                    var maxed = nose != null && nose.IsSpawned && nose.Fur.Value >= PlayerNose.MaxFur;
                    return maxed ? GameText.Format("store.furMax", Percent(leak)) : GameText.Format("store.furEffect", Percent(leak), Percent(leak - PlayerNose.FurStep));
                }
                case ShopGood.DischargeNose: return GameText.Format("store.shockerEffect", Mathf.RoundToInt(PlayerItems.ShockCost), Mathf.RoundToInt(PlayerItems.ShockSeconds));
                case ShopGood.Multimeter: return GameText.Format("store.meterEffect", Mathf.RoundToInt(PlayerItems.MeterRange));
                case ShopGood.SlotPouch:
                {
                    var slots = items != null && items.IsSpawned ? items.Slots.Value : PlayerItems.BaseSlots;
                    return slots >= PlayerItems.MaxSlots ? GameText.Format("store.slotMax", slots) : GameText.Format("store.slotEffect", slots, slots + 1);
                }
                case ShopGood.DecoyBulb: return GameText.Format("store.decoyBulbEffect", Mathf.RoundToInt(DecoyDevice.BulbSeconds));
                case ShopGood.DecoyCassette: return GameText.Format("store.decoyCassetteEffect", Mathf.RoundToInt(DecoyDevice.CassetteSeconds));
                case ShopGood.Defib: return GameText.Format("store.defibEffect", PlayerItems.DefibHealth);
                case ShopGood.Turbo:
                {
                    var t = Level(Perk.Turbo);
                    return (t >= MaxTurbo ? GameText.Format("store.turboMax", Percent(PlayerNose.TurboStep * t))
                        : GameText.Format("store.turboEffect", Percent(PlayerNose.TurboStep * t), Percent(PlayerNose.TurboStep * (t + 1))))
                        + "\n" + GameText.Format("store.turboCost", Percent(Suction.TurboNoise - 1f));
                }
                case ShopGood.LongNose: return GameText.Format("store.longNoseEffect", PlayerInteractor.NoseAssistRange, PlayerInteractor.NoseAssistRange + PlayerNose.LongNoseExtra);
                case ShopGood.MoleEyes: return GameText.Format("store.moleEyesEffect", Percent(PlayerFlashlight.MoleEyesBoost));
                case ShopGood.Flashlight:
                {
                    var t = Level(Perk.Torch);
                    return t >= MaxTorch ? GameText.Format("store.torchMax", MaxTorch)
                        : GameText.Format("store.torchEffect", t + 1, Percent(PlayerFlashlight.TierBrightness * (t + 1)), Mathf.RoundToInt(PlayerFlashlight.TierNotice * (t + 1)));
                }
                case ShopGood.CrouchCharge: return GameText.Get("store.crouchChargeEffect");
                case ShopGood.SprintLegs: return GameText.Format("store.sprintLegsEffect", Percent(FirstPersonController.SprintLegsScale - 1f));
                case ShopGood.RubberSoles: return GameText.Format("store.rubberSolesEffect", Percent(1f - PlayerFoley.RubberSoles));
                case ShopGood.Antenna: return GameText.Get("store.antennaEffect");
                case ShopGood.StaticFur: return GameText.Format("store.staticFurEffect", Mathf.RoundToInt(PlayerItems.StaticFurStun), Mathf.RoundToInt(PlayerItems.StaticFurCooldown));
                case ShopGood.NoseToNose: return GameText.Get("store.noseToNoseEffect");
                case ShopGood.Mat: return GameText.Format("store.matEffect", Mathf.RoundToInt(Gadget.MatStun), Mathf.RoundToInt(Gadget.MatWatts));
                case ShopGood.Emp: return GameText.Format("store.empEffect", Mathf.RoundToInt(Gadget.EmpRadius), Mathf.RoundToInt(Gadget.EmpStun));
                case ShopGood.Clamp: return GameText.Get("store.clampEffect");
                case ShopGood.DoorLock: return GameText.Format("store.doorLockEffect", Mathf.RoundToInt(SwingDoor.LockSeconds));
                case ShopGood.Breaker: return GameText.Format("store.breakerEffect", Mathf.RoundToInt(PlayerItems.BreakerRadius), Mathf.RoundToInt(PlayerItems.BreakerSeconds));
                case ShopGood.PortableBattery: return GameText.Format("store.batteryEffect", Mathf.RoundToInt(Gadget.BatteryWatts));
                case ShopGood.Transformer: return GameText.Format("store.transformerEffect", Percent(TempMonster.TankShare), Percent(TempMonster.TransformerShare));
                case ShopGood.FakeAppliance: return GameText.Format("store.fakeKettleEffect", Gadget.KettleWatts, Gadget.KettleDamage);
                case ShopGood.Beacon: return GameText.Format("store.beaconEffect", Mathf.RoundToInt(PlayerItems.BeaconSeconds));
                case ShopGood.ShipTeleporter: return GameText.Get("store.shipTeleporterEffect");
                case ShopGood.Swatter: return GameText.Format("store.swatterEffect", Mathf.RoundToInt(PlayerItems.SwatWatts), PlayerItems.SwatUses);
                case ShopGood.OverloadGrenade: return GameText.Format("store.overloadEffect", Mathf.RoundToInt(Gadget.OverloadRadius), Mathf.RoundToInt(Gadget.OverloadWatts), Mathf.RoundToInt(Gadget.OverloadNear), Gadget.OverloadHurt);
                case ShopGood.HighVoltageNose: return GameText.Format("store.highVoltageEffect", Mathf.RoundToInt(PlayerItems.HighVoltageWatts), Mathf.RoundToInt(PlayerItems.HighVoltageCost));
                case ShopGood.WaterGun: return GameText.Format("store.waterGunEffect", PlayerItems.SquirtUses, Mathf.RoundToInt(TempMonster.WetSeconds), Percent(TempMonster.WetBonus - 1f));
                case ShopGood.Harpoon: return GameText.Format("store.harpoonEffect", PlayerItems.HarpoonUses, Mathf.RoundToInt(PlayerItems.HarpoonReach), Mathf.RoundToInt(PlayerItems.HarpoonSeconds), PlayerItems.HarpoonRate);
                case ShopGood.TeslaCoil: return GameText.Format("store.coilEffect", Mathf.RoundToInt(Gadget.CoilCharge), Mathf.RoundToInt(Gadget.CoilRadius), Mathf.RoundToInt(Gadget.CoilWatts));
                case ShopGood.LightningReceiver: return GameText.Format("store.lightningEffect", Mathf.RoundToInt(PlayerItems.SparkReach), Mathf.RoundToInt(PlayerItems.SparkWatts), Mathf.RoundToInt(PlayerItems.SparkCost), Mathf.RoundToInt(PlayerItems.SparkSeconds));
                case ShopGood.Mine: return GameText.Format("store.mineEffect", Mathf.RoundToInt(Gadget.MineWatts), Gadget.MineHurt);
                case ShopGood.Nozzle: return GameText.Format("store.nozzleEffect", Mathf.RoundToInt(PlayerItems.NozzleRate), Mathf.RoundToInt(PlayerItems.NozzleSeconds));
                default: return GameText.Format("store.shipExchangerEffect", StageDirector.WattsPerDollar, StageDirector.ExchangerWattsPerDollar);
            }
        }

        private static int Percent(float share) => Mathf.RoundToInt(share * 100f);

        public static ItemKind Consumable(ShopGood good) => good switch
        {
            ShopGood.DecoyBulb => ItemKind.DecoyBulb,
            ShopGood.DecoyCassette => ItemKind.DecoyCassette,
            ShopGood.Defib => ItemKind.Defib,
            ShopGood.Mat => ItemKind.Mat,
            ShopGood.Emp => ItemKind.Emp,
            ShopGood.Clamp => ItemKind.Clamp,
            ShopGood.DoorLock => ItemKind.DoorLock,
            ShopGood.Breaker => ItemKind.Breaker,
            ShopGood.PortableBattery => ItemKind.Battery,
            ShopGood.FakeAppliance => ItemKind.FakeKettle,
            ShopGood.Beacon => ItemKind.Beacon,
            ShopGood.Swatter => ItemKind.Swatter,
            ShopGood.OverloadGrenade => ItemKind.Overload,
            ShopGood.WaterGun => ItemKind.WaterGun,
            ShopGood.Harpoon => ItemKind.Harpoon,
            ShopGood.TeslaCoil => ItemKind.Coil,
            ShopGood.Mine => ItemKind.Mine,
            ShopGood.Nozzle => ItemKind.Nozzle,
            _ => ItemKind.None,
        };

        // The strong consumables come in a small stock each visit.
        private static bool Limited(ShopGood good) => good is ShopGood.Emp or ShopGood.Beacon or ShopGood.OverloadGrenade or ShopGood.Mine;

        // The high-voltage nose sits on a discharge nose: it is only brought in for a team in which somebody has one.
        private static bool Fits(ShopGood good)
        {
            if (good != ShopGood.HighVoltageNose) return true;
            foreach (var p in PlayerHealth.All) if (p != null && p.IsSpawned && p.TryGetComponent<PlayerItems>(out var items) && items.HasShocker.Value) return true;
            return false;
        }

        // Any peer: would this player get anything for their money? (the price is checked on its own)
        private ShopAnswer Check(Component who)
        {
            if (SoldOut) return ShopAnswer.SoldOut;
            var good = Good;
            if (good < ShopGood.BigTank) return ShopAnswer.Bought;
            if (IsShip(good)) return StageDirector.Has(Upgrade(good)) ? ShopAnswer.Owned : ShopAnswer.Bought;
            var items = who.GetComponent<PlayerItems>();
            var nose = who.GetComponent<PlayerNose>();
            if (Consumable(good) != ItemKind.None) return items.FreeSlot < 0 ? ShopAnswer.SlotsFull : ShopAnswer.Bought;
            if (good == ShopGood.HighVoltageNose && !items.HasShocker.Value) return ShopAnswer.NeedsShocker;
            var perk = PerkOf(good);
            if (perk.HasValue)
            {
                var max = good == ShopGood.Turbo ? MaxTurbo : good == ShopGood.Flashlight ? MaxTorch : 1;
                var level = items.PerkLevel(perk.Value);
                return level < max ? ShopAnswer.Bought : max == 1 ? ShopAnswer.Owned : ShopAnswer.Maxed;
            }
            return good switch
            {
                ShopGood.InsulatingFur when nose.Fur.Value >= PlayerNose.MaxFur => ShopAnswer.Maxed,
                ShopGood.DischargeNose when items.HasShocker.Value => ShopAnswer.Owned,
                ShopGood.Multimeter when items.HasMeter.Value => ShopAnswer.Owned,
                ShopGood.SlotPouch when items.Slots.Value >= PlayerItems.MaxSlots => ShopAnswer.Maxed,
                _ => ShopAnswer.Bought,
            };
        }

        private static string AnswerKey(ShopAnswer answer) => answer switch
        {
            ShopAnswer.SlotsFull => "store.slotsFull",
            ShopAnswer.Owned => "store.owned",
            ShopAnswer.Maxed => "store.maxed",
            ShopAnswer.SoldOut => "store.soldOut",
            ShopAnswer.NeedsShocker => "store.needsShocker",
            _ => "store.noMoney",
        };

        public bool InStock => OnShow && NetTime >= RestockAt.Value && !SoldOut;

        protected override void Awake()
        {
            base.Awake();
            counterCentre = transform.position;
            counterFacing = transform.rotation;
            All.Add(this);
        }

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            RestockAt.Value = 0d;
            Spot.Value = 0;
            ServerReroll();
        }

        // Host, every visit: prices move a little; the limited consumables get their small stock.
        private void ServerReroll()
        {
            PricePercent.Value = (byte)Random.Range(90, 116);
            SalePercent.Value = 0;
            Stock.Value = (sbyte)(Limited(Good) ? Random.Range(1, 3) : -1);
        }

        // Host, on arrival in the shop: a new random handful of goods on the counter, new prices, one of them on sale.
        // What was put by last time (kept) is one of them, at its old price. most: a team in debt sees fewer.
        public static void ServerNewVisit(int most = MaxOnShow, ShopKeep kept = default)
        {
            var shelves = new List<ShopShelfItem>();
            foreach (var item in All)
            {
                if (item == null || !item.IsSpawned || !item.IsServer) continue;
                item.ServerReroll();
                item.RestockAt.Value = 0d;
                item.Spot.Value = 0;
                if (Fits(item.Good) || (kept.On && item.Good == kept.Good)) shelves.Add(item);
            }
            if (shelves.Count == 0) return;
            var count = Mathf.Min(Random.Range(MinOnShow, MaxOnShow + 1), shelves.Count, most);
            var held = kept.On ? shelves.FindIndex(s => s.Good == kept.Good) : -1;
            if (held >= 0) (shelves[0], shelves[held]) = (shelves[held], shelves[0]);
            var attacks = 0;
            for (var i = 0; i < count; i++)
            {
                var pick = i == 0 && held >= 0 ? 0 : Random.Range(i, shelves.Count);
                (shelves[i], shelves[pick]) = (shelves[pick], shelves[i]);
                if (!IsAttack(shelves[i].Good) || ++attacks < MaxAttacks) continue;
                // enough of those: the others stay in the back
                for (var k = shelves.Count - 1; k > i; k--) if (IsAttack(shelves[k].Good)) shelves.RemoveAt(k);
                count = Mathf.Min(count, shelves.Count);
            }
            // (where it stands is drawn too)
            var spots = new List<int>();
            for (var i = 0; i < count; i++) spots.Insert(Random.Range(0, spots.Count + 1), i);
            for (var i = 0; i < count; i++) shelves[i].Spot.Value = (byte)(count * 16 + 1 + spots[i]);
            var sale = shelves[Random.Range(held >= 0 && count > 1 ? 1 : 0, count)];
            sale.SalePercent.Value = (byte)(Random.Range(6, 11) * 5);   // 30-50 % off
            if (held < 0) return;
            shelves[0].PricePercent.Value = kept.Percent;
            shelves[0].SalePercent.Value = kept.Sale;
            shelves[0].Stock.Value = kept.Stock;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (!InStock) { prompt = string.Empty; return InteractKind.None; }
            prompt = GameText.Format("store.buy", PriceFor(who.GetComponent<PlayerItems>()));
            return InteractKind.Press;
        }

        public override string HoverInfo(PlayerInteractor who)
        {
            var name = GameText.Get(NameKey(Good));
            if (IsShip(Good)) name = GameText.Format("store.shipTag", name);
            var line = name + "  $" + PriceFor(who.GetComponent<PlayerItems>());
            if (IsSpawned && SalePercent.Value > 0) line += "  " + GameText.Format("store.sale", SalePercent.Value);
            line += "\n" + Effect(Good, who);
            if (IsSpawned && Stock.Value > 0) line += "\n" + GameText.Format("store.stock", Stock.Value);
            if (SoldOut) return line + "\n" + GameText.Get("store.soldOut");
            if (!InStock) return line + "\n" + GameText.Get("store.restocking");
            var answer = Check(who);
            return (answer == ShopAnswer.Bought ? line : line + "\n" + GameText.Get(AnswerKey(answer))) + KeepLine();
        }

        public override void ServerUse(PlayerInteractor who)
        {
            if (!InStock || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            var answer = Check(who);
            if (answer == ShopAnswer.Bought && !ShopFlow.ServerPay(PriceFor(who.GetComponent<PlayerItems>()))) answer = ShopAnswer.NoMoney;
            if (answer == ShopAnswer.Bought)
            {
                ServerGive(who);
                if (Stock.Value > 0) Stock.Value--;
                RestockAt.Value = NetTime + RestockSeconds;
            }
            ResultRpc(who.OwnerClientId, answer);
        }

        // Host: checked and paid for.
        private void ServerGive(PlayerInteractor who)
        {
            var items = who.GetComponent<PlayerItems>();
            var nose = who.GetComponent<PlayerNose>();
            if (IsShip(Good)) { StageDirector.Instance.ServerAddUpgrade(Upgrade(Good)); return; }
            var perk = PerkOf(Good);
            if (perk.HasValue) { items.ServerAddPerk(perk.Value); return; }
            switch (Good)
            {
                case ShopGood.HealthBooster: ShopFlow.ServerGiveHealth(who, HealthAmount); items.ServerAddPerk(Perk.HealthBuys); break;
                case ShopGood.StaminaBooster: ShopFlow.ServerGiveStamina(who, StaminaAmount); items.ServerAddPerk(Perk.StaminaBuys); break;
                case ShopGood.BigTank: nose.TankBonus.Value += PlayerNose.BigTankWatts; break;
                case ShopGood.InsulatingFur: nose.Fur.Value++; break;
                case ShopGood.DischargeNose: items.HasShocker.Value = true; break;
                case ShopGood.Multimeter: items.HasMeter.Value = true; break;
                case ShopGood.SlotPouch: items.Slots.Value++; break;
                default: items.ServerGive(Consumable(Good)); break;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ResultRpc(ulong buyer, ShopAnswer answer)
        {
            var at = transform.position + Vector3.up * 0.35f;
            if (answer == ShopAnswer.Bought)
            {
                ProtoAudio.PlayPitched(ProtoSound.Charge, at, 0.6f, 1.3f);
                ShopPopup.Show(at, GameText.Get(NameKey(Good)), new Color(0.5f, 1f, 0.6f), PopupSize);
            }
            else if (NetworkManager.LocalClientId == buyer)
            {
                ProtoAudio.PlayPitched(ProtoSound.Buzz, at, 0.5f, 0.8f);
                ShopPopup.Show(at, GameText.Get(AnswerKey(answer)), new Color(1f, 0.4f, 0.35f), PopupSize);
            }
        }

        private void Update()
        {
            var spot = IsSpawned ? Spot.Value : (byte)0;
            if (spot != placed)
            {
                placed = spot;
                if (spot != 0) Place((spot - 1) % 16, (spot - 1) / 16);
            }
            UpdateKeep();
            if (Tag != null && Tag.activeSelf != OnShow) Tag.SetActive(OnShow);
            if (Model != null && Model.activeSelf != InStock) Model.SetActive(InStock);
        }

        // Every peer: shared out evenly round the crescent, each good facing its middle.
        private void Place(int index, int count)
        {
            var turn = Quaternion.AngleAxis((index - (count - 1) / 2f) * Mathf.Min(ShowArc / count, WidestStep), Vector3.up);
            var reach = counterFacing * Vector3.forward * ShowRadius;
            transform.SetPositionAndRotation(counterCentre + reach - turn * reach, turn * counterFacing);
        }
    }
}
