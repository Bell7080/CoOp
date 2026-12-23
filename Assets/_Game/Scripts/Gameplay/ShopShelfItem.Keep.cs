using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Gameplay
{
    // Putting a product by (v0.27): for $5 it is sure to stand on the counter of the next shop, at today's price.
    // One per team.
    public sealed partial class ShopShelfItem
    {
        public static bool AutomationKeep;

        private static StageDirector Stage => StageDirector.Instance;
        private static bool AnyKept => Stage != null && Stage.IsSpawned && Stage.Kept.Value.On;
        public bool IsKept => AnyKept && Stage.Kept.Value.Good == Good;
        public bool CanKeep => InStock && ShopFlow.InShop && !AnyKept;

        private void UpdateKeep()
        {
            var me = PlayerInteractor.Local;
            if (me == null || me.Target != this) return;
            var k = Keyboard.current;
            var press = AutomationKeep || (FirstPersonController.GameplayInputReady && k != null && k.eKey.wasPressedThisFrame);
            AutomationKeep = false;
            if (press && (CanKeep || AnyKept)) KeepRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void KeepRpc(RpcParams from = default)
        {
            var who = ShopFlow.ServerPlayer(from.Receive.SenderClientId);
            if (!ShopFlow.InShop || !InStock || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            if (AnyKept) { KeptRpc(who.OwnerClientId, "store.keepFull"); return; }
            if (!ShopFlow.ServerPay(StageDirector.KeepPrice)) { KeptRpc(who.OwnerClientId, "store.noMoney"); return; }
            Stage.Kept.Value = new ShopKeep { On = true, Good = Good, Percent = PricePercent.Value, Sale = SalePercent.Value, Stock = Stock.Value };
            KeptRpc(ulong.MaxValue, "store.kept");
        }

        // refused: only for the one who asked.
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void KeptRpc(ulong refused, string key)
        {
            var ok = refused == ulong.MaxValue;
            if (!ok && NetworkManager.LocalClientId != refused) return;
            var at = transform.position + Vector3.up * 0.35f;
            ProtoAudio.PlayPitched(ok ? ProtoSound.Paper : ProtoSound.Buzz, at, 0.6f, ok ? 1f : 0.8f);
            ShopPopup.Show(at, GameText.Get(key), ok ? new Color(0.6f, 0.85f, 1f) : new Color(1f, 0.4f, 0.35f), PopupSize);
        }

        private string KeepLine() => IsKept ? "\n" + GameText.Get("store.isKept") : CanKeep ? "\n" + GameText.Format("store.keep", StageDirector.KeepPrice) : string.Empty;
    }
}
