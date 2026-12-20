using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum ShopGood : byte { HealthBooster, StaminaBooster }

    // A product on a shop shelf, with its price tag under it. Look at it to read the name, effect and price;
    // left-click buys it with the team's money and it works on the buyer at once (a permanent upgrade). The shelf
    // spot restocks a few seconds later. Host validates and pays; everyone sees the spot empty while it restocks.
    public sealed class ShopShelfItem : Interactable
    {
        public const float RestockSeconds = 4f;
        public const int HealthAmount = 20;
        public const float StaminaAmount = 10f;

        public ShopGood Good;
        public GameObject Model;       // hidden while the spot restocks

        public readonly NetworkVariable<double> RestockAt = new(0d);

        public static int Price(ShopGood good) => good switch
        {
            ShopGood.HealthBooster => 40,
            _ => 30,
        };

        public static string NameKey(ShopGood good) => good == ShopGood.HealthBooster ? "store.healthBooster" : "store.staminaBooster";

        public static string Effect(ShopGood good) => good == ShopGood.HealthBooster
            ? GameText.Format("store.healthEffect", HealthAmount)
            : GameText.Format("store.staminaEffect", Mathf.RoundToInt(StaminaAmount));

        public bool InStock => !IsSpawned || NetTime >= RestockAt.Value;

        public override void OnNetworkSpawn()
        {
            if (IsServer) RestockAt.Value = 0d;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (!InStock) { prompt = string.Empty; return InteractKind.None; }
            prompt = GameText.Format("store.buy", Price(Good));
            return InteractKind.Press;
        }

        public override string HoverInfo(PlayerInteractor who)
        {
            var line = GameText.Get(NameKey(Good)) + "  $" + Price(Good) + "\n" + Effect(Good);
            return InStock ? line : line + "\n" + GameText.Get("store.restocking");
        }

        public override void ServerUse(PlayerInteractor who)
        {
            if (!InStock || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            if (!ShopFlow.ServerPay(Price(Good)))
            {
                ResultRpc(who.OwnerClientId, false);
                return;
            }
            if (Good == ShopGood.HealthBooster) ShopFlow.ServerGiveHealth(who, HealthAmount);
            else ShopFlow.ServerGiveStamina(who, StaminaAmount);
            RestockAt.Value = NetTime + RestockSeconds;
            ResultRpc(who.OwnerClientId, true);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ResultRpc(ulong buyer, bool bought)
        {
            var at = transform.position + Vector3.up * 0.35f;
            if (bought)
            {
                ProtoAudio.PlayPitched(ProtoSound.Charge, at, 0.6f, 1.3f);
                ShopPopup.Show(at, GameText.Get(NameKey(Good)) + "\n" + Effect(Good), new Color(0.5f, 1f, 0.6f));
            }
            else if (NetworkManager.LocalClientId == buyer)
            {
                ProtoAudio.PlayPitched(ProtoSound.Buzz, at, 0.5f, 0.8f);
                ShopPopup.Show(at, GameText.Get("store.noMoney"), new Color(1f, 0.4f, 0.35f));
            }
        }

        private void Update()
        {
            if (Model != null && Model.activeSelf != InStock) Model.SetActive(InStock);
        }
    }
}
