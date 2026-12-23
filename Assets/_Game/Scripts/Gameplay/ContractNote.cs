using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Map;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A sheet on the board by the shop's exit (v0.27). Three of them offer jobs for the next stage: take one (it is
    // stamped), take another instead, or put it back; none at all is fine. The fourth only hangs there when somebody
    // drew the cursed capsule. Pictures only; the card under the crosshair says what it is.
    public sealed class ContractNote : Interactable
    {
        public const int CurseSheet = 3;

        public static readonly List<ContractNote> All = new();

        public int Index;
        public GameObject Model;        // the sheet
        public Renderer Picture;
        public GameObject Stamp;
        public Texture2D[] Pictures;    // by ContractKind; the last one is the curse

        public readonly NetworkVariable<Contract> Offer = new();

        private MaterialPropertyBlock block;
        private Texture2D shown;

        private static StageDirector Stage => StageDirector.Instance;
        private bool Curse => Index == CurseSheet;
        private bool Up => IsSpawned && Stage != null && Stage.IsSpawned && (Curse ? Stage.CurseNext.Value : Offer.Value.On);
        public bool Taken => Up && !Curse && Same(Stage.NextJob.Value);
        private bool Same(Contract job) => job.On && job.Kind == Offer.Value.Kind && job.Item == Offer.Value.Item;

        protected override void Awake() { base.Awake(); All.Add(this); }
        public override void OnDestroy() { All.Remove(this); base.OnDestroy(); }
        public override void OnNetworkSpawn() { if (IsServer) Offer.Value = default; }

        // Host, every visit: three different jobs.
        public static void ServerNewVisit(int nextStage)
        {
            var kinds = new List<ContractKind> { ContractKind.Drain, ContractKind.Alive, ContractKind.Kill, ContractKind.Early, ContractKind.Breakers };
            foreach (var note in All)
            {
                if (note == null || !note.IsSpawned || !note.IsServer || note.Curse) continue;
                var kind = kinds[Random.Range(0, kinds.Count)];
                kinds.Remove(kind);
                var item = kind == ContractKind.Drain ? DrawItem(nextStage) : -1;
                if (kind == ContractKind.Drain && item < 0) { kind = kinds[Random.Range(0, kinds.Count)]; kinds.Remove(kind); }
                note.Offer.Value = Contract.Make(kind, (byte)Mathf.Max(0, item));
            }
        }

        // Something small that every country has and that fits on a table: the map is made to hold three of them.
        private static int DrawItem(int stage)
        {
            var library = StageMap.Instance != null ? StageMap.Instance.Library : null;
            if (library == null) return -1;
            var fit = new List<int>();
            for (var i = 0; i < library.Items.Length && i < 255; i++)
            {
                var e = library.Items[i];
                if (e?.Prefab == null || e.MinLevel > stage || e.MaxPerMap < Contract.DrainGoal || !e.UsesZone(ZoneKind.Top) || e.Height > 0.45f || e.Footprint.x * e.Footprint.y > 0.12f) continue;
                if (!(e.In(MapCountry.Korea) && e.In(MapCountry.Japan) && e.In(MapCountry.China) && e.In(MapCountry.Usa))) continue;
                if (e.Prefab.GetComponent<Appliance>() != null) fit.Add(i);
            }
            return fit.Count > 0 ? fit[Random.Range(0, fit.Count)] : -1;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = Up && !Curse ? GameText.Get(Taken ? "contract.back" : "contract.take") : string.Empty;
            return Up && !Curse ? InteractKind.Press : InteractKind.None;
        }

        public override string HoverInfo(PlayerInteractor who)
        {
            if (!Up) return string.Empty;
            if (Curse) return GameText.Get("curse.sheet");
            var text = GameText.Get("contract.title") + "  +$" + Offer.Value.Reward + "\n" + Offer.Value.Text;
            return Taken ? text + "\n" + GameText.Get("contract.taken") : text;
        }

        public override void ServerUse(PlayerInteractor who)
        {
            if (!Up || Curse || !ShopFlow.InShop || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            Stage.NextJob.Value = Taken ? default : Offer.Value;
            StampRpc(Stage.NextJob.Value.On);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void StampRpc(bool taken)
        {
            ProtoAudio.PlayPitched(ProtoSound.Paper, transform.position, 0.8f, taken ? 1f : 0.85f);
            if (taken) ProtoAudio.PlayPitched(ProtoSound.Clunk, transform.position, 0.5f, 1.5f);
        }

        private void Update()
        {
            var up = Up;
            if (Model.activeSelf != up) Model.SetActive(up);
            if (!up) return;
            if (Stamp != null && Stamp.activeSelf != Taken) Stamp.SetActive(Taken);
            var want = Curse ? Pictures[^1] : Pictures[Mathf.Clamp((int)Offer.Value.Kind, 1, Pictures.Length - 1)];
            if (want == shown) return;
            shown = want;
            block ??= new MaterialPropertyBlock();
            Picture.GetPropertyBlock(block);
            block.SetTexture("_BaseMap", want);
            Picture.SetPropertyBlock(block);
        }
    }
}
