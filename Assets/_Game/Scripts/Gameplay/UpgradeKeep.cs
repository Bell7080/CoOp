using System.Collections.Generic;
using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A new run after a defeat takes every permanent upgrade away but one, which each player picks for themselves
    // (one purchase of it: one level of the turbo motor, one big tank). Whoever does not pick keeps the dearest.
    public static class UpgradeKeep
    {
        private static readonly ShopGood[] Permanent =
        {
            ShopGood.HealthBooster, ShopGood.StaminaBooster, ShopGood.BigTank, ShopGood.InsulatingFur, ShopGood.DischargeNose,
            ShopGood.Multimeter, ShopGood.SlotPouch, ShopGood.Turbo, ShopGood.LongNose, ShopGood.MoleEyes, ShopGood.Flashlight,
            ShopGood.CrouchCharge, ShopGood.SprintLegs, ShopGood.RubberSoles, ShopGood.Antenna, ShopGood.StaticFur,
            ShopGood.NoseToNose, ShopGood.Transformer, ShopGood.HighVoltageNose, ShopGood.LightningReceiver,
        };

        // Any peer: what this player has, the dearest first.
        public static List<ShopGood> Owned(PlayerItems who)
        {
            var list = new List<ShopGood>();
            if (who == null || !who.IsSpawned) return list;
            foreach (var good in Permanent) if (Has(who, good)) list.Add(good);
            list.Sort((a, b) => ShopShelfItem.Price(b).CompareTo(ShopShelfItem.Price(a)));
            return list;
        }

        // Any peer: what it will be if nothing (more) is chosen. Null: nothing to keep.
        public static ShopGood? Choice(PlayerItems who)
        {
            var owned = Owned(who);
            if (owned.Count == 0) return null;
            var chosen = (ShopGood)who.Keep.Value;
            return who.Keep.Value != PlayerItems.KeepNone && owned.Contains(chosen) ? chosen : owned[0];
        }

        private static bool Has(PlayerItems who, ShopGood good)
        {
            var perk = ShopShelfItem.PerkOf(good);
            if (perk.HasValue) return who.PerkLevel(perk.Value) > 0;
            switch (good)
            {
                case ShopGood.HealthBooster: return who.TryGetComponent<PlayerHealth>(out var health) && health.HealthBonus.Value > 0;
                case ShopGood.StaminaBooster: return who.TryGetComponent<FirstPersonController>(out var motor) && motor.StaminaBonus.Value > 0f;
                case ShopGood.BigTank: return who.TryGetComponent<PlayerNose>(out var tank) && tank.TankBonus.Value > 0f;
                case ShopGood.InsulatingFur: return who.TryGetComponent<PlayerNose>(out var fur) && fur.Fur.Value > 0;
                case ShopGood.DischargeNose: return who.HasShocker.Value;
                case ShopGood.Multimeter: return who.HasMeter.Value;
                case ShopGood.SlotPouch: return who.SlotsBought > 0;
                default: return false;
            }
        }

        // Host: everything goes but the choice.
        public static void ServerStartOver(PlayerItems who)
        {
            if (who == null || !who.IsServer) return;
            var keep = Choice(who);
            var health = who.GetComponent<PlayerHealth>();
            var motor = who.GetComponent<FirstPersonController>();
            var nose = who.GetComponent<PlayerNose>();
            // (a small prize from the capsule machine is not worth a whole booster)
            var healthKept = Mathf.Min(health.HealthBonus.Value, ShopShelfItem.HealthAmount);
            var staminaKept = Mathf.Min(motor.StaminaBonus.Value, ShopShelfItem.StaminaAmount);
            health.HealthBonus.Value = 0;
            motor.StaminaBonus.Value = 0f;
            nose.TankBonus.Value = 0f;
            nose.Fur.Value = 0;
            who.ServerClearUpgrades();
            if (!keep.HasValue) return;
            var perk = ShopShelfItem.PerkOf(keep.Value);
            if (perk.HasValue)
            {
                who.ServerAddPerk(perk.Value);
                if (keep.Value == ShopGood.HighVoltageNose) who.HasShocker.Value = true; // (it is nothing without the nose it sits on)
                return;
            }
            switch (keep.Value)
            {
                case ShopGood.HealthBooster: health.HealthBonus.Value = healthKept; who.ServerAddPerk(Perk.HealthBuys); break;
                case ShopGood.StaminaBooster: motor.StaminaBonus.Value = staminaKept; who.ServerAddPerk(Perk.StaminaBuys); break;
                case ShopGood.BigTank: nose.TankBonus.Value = PlayerNose.BigTankWatts; break;
                case ShopGood.InsulatingFur: nose.Fur.Value = 1; break;
                case ShopGood.DischargeNose: who.HasShocker.Value = true; break;
                case ShopGood.Multimeter: who.HasMeter.Value = true; break;
                case ShopGood.SlotPouch: who.Slots.Value = PlayerItems.BaseSlots + 1; break;
            }
        }
    }
}
