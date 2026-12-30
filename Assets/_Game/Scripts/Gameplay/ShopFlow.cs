using System.Collections;
using System.Collections.Generic;
using CoOpHorror.Map;
using CoOpHorror.Networking;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A gambling machine that takes the stake at once and pays when its show is over.
    public interface IShopPayout
    {
        void ServerSettle();   // host: pays what is still owed now; nothing when it is paid already
    }

    // The shop between stages (2026-12-11 우성): a small store the ship docks at after an escape, with a gambling
    // corner inside (gacha machines, pachinko). It stands in the same scene, far from the stage map (ShopArea).
    // Host only: a few seconds after the escape every player (the dead and the left-behind brought back) is moved
    // to the shop's arrival spots and the stage turns to StagePhase.Shop. The depart button starts the next stage:
    // the scene objects restart (the dev quick restart), the team's money is carried over and the stage number
    // goes up. Shop upgrades live on the player objects (PlayerHealth.HealthBonus, FirstPersonController.StaminaBonus,
    // PlayerNose.TankBonus / Fur, PlayerItems), which are not restarted, so they stay, and so do unused consumables.
    public static class ShopFlow
    {
        public static bool InShop => StageDirector.Instance != null && StageDirector.Instance.IsSpawned && StageDirector.Instance.Phase.Value == StagePhase.Shop;

        public static void ServerEnterShop()
        {
            var stage = StageDirector.Instance;
            var area = ShopArea.Instance;
            if (stage == null || !stage.IsServer || area == null) return;
            stage.Phase.Value = StagePhase.Shop;
            DecoyDevice.ServerClear();
            Gadget.ServerClear();
            PowerPuddle.ServerClear();
            foreach (var body in Corpse.Bodies) if (body != null && body.IsSpawned) body.ServerTakePower(); // (out there, it is lost)
            stage.ShopAt.Value = stage.NetTime; // when we docked (the HUD's welcome line)
            stage.ServerSettleRescue();         // the fee for everybody who had to be fetched
            stage.ServerPayBill();              // ... then the electricity
            // 5-8 random goods on the counter (3 for a team in debt), new prices, one on sale, small stocks
            ShopShelfItem.ServerNewVisit(stage.BillPaid ? ShopShelfItem.MaxOnShow : StageDirector.UnpaidShelf, stage.Kept.Value);
            stage.Kept.Value = default;         // (it is on the counter now; something else can be put by)
            ContractNote.ServerNewVisit(stage.Level.Value + 1);
            var i = 0;
            foreach (var p in new List<PlayerHealth>(PlayerHealth.All))
            {
                if (p == null || !p.IsSpawned) continue;
                var (position, yaw) = area.Arrival(i++);
                if (p.TryGetComponent<PlayerInteractor>(out var who)) who.ServerLetGoOfEverything();
                if (p.TryGetComponent<PlayerNose>(out var nose)) nose.ServerDetach();
                if (p.IsDead.Value) p.ServerRevive(position, p.Max, false);
                else p.ServerTeleport(position, yaw);
            }
            ProtoAudio.Play(ProtoSound.Delivery, area.transform.position + Vector3.up * 2f, 0.5f);
            Debug.Log($"[ElecMole] Docked at the shop with ${stage.Money.Value}");
        }

        // The depart button: next stage, money kept. Runs a frame later, outside the button's own RPC (the button
        // is one of the scene objects the restart respawns).
        public static void ServerDepart()
        {
            var stage = StageDirector.Instance;
            if (stage == null || !stage.IsServer || stage.Phase.Value != StagePhase.Shop || departing) return;
            departing = true;
            // a wheel still turning has already taken its stake: it pays before the money is counted
            foreach (var machine in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                if (machine.IsSpawned && machine is IShopPayout owes) owes.ServerSettle();
            StageDirector.CarryMoney = stage.Money.Value;
            StageDirector.CarryShip = stage.Ship.Value;
            stage.ServerHandOver();
            StageMap.NextLevel = stage.Level.Value + 1;
            StageMap.NextCountry = null;
            Runner.Instance.StartCoroutine(DepartNextFrame());
        }

        // A new room starts a new run: nothing of the one played before it in this program is handed over.
        public static void ForgetRun()
        {
            departing = false;
            StageDirector.CarryMoney = 0;
            StageDirector.CarryShip = 0;
            StageDirector.Carry = default;
            StageMap.NextLevel = 1;
            StageMap.NextCountry = null;
            StageMap.NextSpecial = null;
            StageMap.NextWanted = 0;
            StageMap.NextNeedsLamps = StageMap.NextExtra = false;
        }

        // After a defeat: a new run in the same room. Stage 1, no money, no ship upgrades, and every player loses
        // their permanent upgrades but the one they chose to keep (UpgradeKeep).
        public static void ServerNewRun()
        {
            var stage = StageDirector.Instance;
            if (stage == null || !stage.IsServer || departing) return;
            departing = true;
            StageDirector.CarryMoney = 0;
            StageDirector.CarryShip = 0;
            StageDirector.Carry = default;
            StageMap.NextWanted = 0;
            StageMap.NextNeedsLamps = StageMap.NextExtra = false;
            StageMap.NextLevel = 1;
            StageMap.NextCountry = null;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned) continue;
                p.HalfStart.Value = false;
                if (p.TryGetComponent<PlayerItems>(out var items)) UpgradeKeep.ServerStartOver(items);
            }
            Runner.Instance.StartCoroutine(DepartNextFrame());
        }

        private static bool departing;

        private static IEnumerator DepartNextFrame()
        {
            yield return null;
            departing = false;
            ServerRestart();
        }

        // The stage starts over in the same room, without reconnecting (also the dev tools' quick restart). Every
        // object placed in the scene is despawned and spawned again (each resets itself in OnNetworkSpawn; the
        // stage map draws a new random map from StageMap.NextLevel/NextCountry), bodies are removed, and every
        // player is put back at a spawn slot alive, full health (half for one the team could not pay the rescue fee
        // for), with an empty tank.
        public static void ServerRestart()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            foreach (var body in new List<Corpse>(Corpse.Bodies))
                if (body != null && body.IsSpawned) body.NetworkObject.Despawn(true);
            DecoyDevice.ServerClear();
            Gadget.ServerClear();
            var sceneObjects = new List<NetworkObject>();
            foreach (var obj in nm.SpawnManager.SpawnedObjectsList)
                if (obj != null && obj.InScenePlaced) sceneObjects.Add(obj);
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && p.TryGetComponent<PlayerInteractor>(out var who)) who.ServerLetGoOfEverything();
            foreach (var obj in sceneObjects) obj.Despawn(false);
            foreach (var obj in sceneObjects) obj.Spawn();
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned) p.ServerResetForRestart(RoomController.PickRespawnPosition(p.transform));
            Debug.Log($"[ElecMole] Restart: respawned {sceneObjects.Count} scene objects");
        }

        // Host-side helpers shared by the shop's machines.
        public static PlayerInteractor ServerPlayer(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.ConnectedClients.TryGetValue(clientId, out var client) && client.PlayerObject != null
                ? client.PlayerObject.GetComponent<PlayerInteractor>() : null;
        }

        public static bool ServerCanUse(PlayerInteractor who) =>
            who != null && who.TryGetComponent<PlayerHealth>(out var health) && !health.IsDead.Value;

        public static bool ServerPay(int dollars) => StageDirector.Instance != null && StageDirector.Instance.ServerSpend(dollars);

        public static void ServerGiveMoney(int dollars)
        {
            if (StageDirector.Instance != null) StageDirector.Instance.ServerAddMoney(dollars);
        }

        public static void ServerGiveHealth(PlayerInteractor who, int amount)
        {
            if (who != null && who.TryGetComponent<PlayerHealth>(out var health)) health.ServerAddMaxHealth(amount);
        }

        public static void ServerGiveStamina(PlayerInteractor who, float amount)
        {
            if (who != null && who.TryGetComponent<FirstPersonController>(out var motor) && amount > 0f) motor.StaminaBonus.Value += amount;
        }

        public static int Money => StageDirector.Instance != null && StageDirector.Instance.IsSpawned ? StageDirector.Instance.Money.Value : 0;

        // A hidden object to run the shop's coroutines on.
        private sealed class Runner : MonoBehaviour
        {
            private static Runner instance;
            public static Runner Instance
            {
                get
                {
                    if (instance != null) return instance;
                    var go = new GameObject("ShopFlowRunner") { hideFlags = HideFlags.HideAndDontSave };
                    Object.DontDestroyOnLoad(go);
                    instance = go.AddComponent<Runner>();
                    return instance;
                }
            }
        }
    }
}
