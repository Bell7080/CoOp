using CoOpHorror.Localization;
using CoOpHorror.Player;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Looking through the drawers and cupboards: the first time one is pulled open there may be something in it. The
    // host rolls once per drawer and once per cupboard (all its doors together); coins go to the team at once, a
    // consumable into the opener's slot, a note is read out to whoever opened it.
    public partial class DragOpenable
    {
        public const float ItemShare = 0.05f, NoteShare = 0.08f, CoinShare = 0.25f;
        public const int CoinMost = 5, Notes = 20;
        public const float NoteSeconds = 6f;
        private static readonly ItemKind[] Findable =
        {
            ItemKind.DecoyBulb, ItemKind.DecoyCassette, ItemKind.Mat, ItemKind.Emp, ItemKind.Clamp,
            ItemKind.DoorLock, ItemKind.Battery, ItemKind.FakeKettle, ItemKind.Beacon,
        };

        public enum FindKind : byte { Nothing, Coins, Item, Note }
        public static float? AutomationRoll;         // development checks: the next roll (0..1)

        private ulong searched;                      // host: which parts have been looked into (bit per part)
        private bool Searchable => GetType() == typeof(DragOpenable) && NameKey is "openable.cupboard" or "openable.cabinet" or "openable.drawer";

        private void ServerSearch(int part, PlayerInteractor who)
        {
            if (who == null || part >= 64 || (searched & (1ul << part)) != 0 || !Searchable) return;
            if (StageDirector.Instance == null || StageDirector.Instance.Phase.Value is not (StagePhase.Exploring or StagePhase.Launching)) return;
            var slide = Parts[part].Kind == DragPartKind.Slide;
            if (Mathf.Abs(Positions[part]) < (slide ? 0.1f : 25f)) return;
            // a drawer is its own; the doors of a cupboard open onto the same shelves
            if (slide) searched |= 1ul << part;
            else for (var i = 0; i < Parts.Length && i < 64; i++) if (Parts[i].Kind == DragPartKind.Hinge) searched |= 1ul << i;

            var roll = AutomationRoll ?? Random.value;
            AutomationRoll = null;
            var kind = roll < ItemShare ? FindKind.Item : roll < ItemShare + NoteShare ? FindKind.Note
                : roll < ItemShare + NoteShare + CoinShare ? FindKind.Coins : FindKind.Nothing;
            var what = 0;
            if (kind == FindKind.Item)
            {
                what = (int)Findable[Random.Range(0, Findable.Length)];
                if (!who.TryGetComponent<PlayerItems>(out var items) || !items.ServerGive((ItemKind)what)) kind = FindKind.Coins;   // no room for it
            }
            if (kind == FindKind.Note) what = Random.Range(0, Notes);
            if (kind == FindKind.Coins) StageDirector.Instance.ServerAddMoney(what = Random.Range(1, CoinMost + 1));
            if (kind != FindKind.Nothing) FoundRpc(kind, (byte)what, who.OwnerClientId, Parts[part].Pivot.position);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void FoundRpc(FindKind kind, byte what, ulong finder, Vector3 at)
        {
            ProtoAudio.PlayPitched(kind == FindKind.Coins ? ProtoSound.Coins : kind == FindKind.Note ? ProtoSound.Paper : ProtoSound.Pop, at, 0.55f, 1f);
            if (NetworkManager == null || finder != NetworkManager.LocalClientId) return;
            switch (kind)
            {
                case FindKind.Coins: ItemHud.Notice(GameText.Format("find.coins", what), false); break;
                case FindKind.Item: ItemHud.Notice(GameText.Format("find.item", GameText.Get(PlayerItems.NameKey((ItemKind)what))), false); break;
                default: ItemHud.Notice(GameText.Get("find.note" + what), false, NoteSeconds); break;
            }
        }
    }
}
