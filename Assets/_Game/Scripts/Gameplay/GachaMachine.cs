using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Only append. v0.25: consumables, a very rare permanent upgrade, and the cash they turn into when they cannot be given.
    public enum GachaPrize : byte { Nothing, Refund, Coins, Stamina, Health, Jackpot, Mega, Bulb, FakeKettle, Transformer, SlotsFullCash, OwnedCash, Curse }

    // The shop's capsule-toy machine (gambling corner). Left-click pays Price from the team's money: the crank
    // turns, a capsule rolls out into the tray and pops open with the prize: nothing, some money back, a
    // permanent health or stamina upgrade for the one who pulled, or a jackpot. One pull at a time per machine.
    // Host rolls and pays out; every peer animates from the replicated pull (time, prize).
    public sealed class GachaMachine : Interactable, IShopPayout
    {
        public const int Price = 5;
        public const float CrankSeconds = 1.1f;   // the crank turns
        public const float RollSeconds = 0.6f;    // the capsule drops into the tray
        public const float RevealSeconds = 1.9f;  // ... and pops: the prize is paid here
        public const float ShowSeconds = 3f;      // the open capsule stays in the tray
        private const int Ratchets = 4;           // the crank goes round in this many heavy clicks

        // Prize table, out of 1000 (cash pays to the team, upgrades go to the one who pulled). Permanent upgrades and
        // items are kept rare (about 2 % each): cheap pulls must not replace buying them in the shop.
        private static readonly (GachaPrize prize, int weight)[] Table =
        {
            (GachaPrize.Nothing, 528), (GachaPrize.Curse, 100), (GachaPrize.Refund, 230), (GachaPrize.Coins, 90), (GachaPrize.Stamina, 10),
            (GachaPrize.Health, 8), (GachaPrize.Jackpot, 12), (GachaPrize.Mega, 1),
            (GachaPrize.Bulb, 10), (GachaPrize.FakeKettle, 10), (GachaPrize.Transformer, 1),
        };
        public const int RefundDollars = 3, CoinsDollars = 10, JackpotDollars = 50;
        public const int SlotsFullDollars = 8, OwnedDollars = 50;   // a prize that cannot be given turns into cash
        public const int HealthPrize = 10, MegaHealth = 20;
        public const float StaminaPrize = 5f, MegaStamina = 10f;

        public Transform Crank;        // turns about its local Z (the axis points out of the front)
        public Transform Capsule;      // the capsule model, hidden between pulls
        public Renderer CapsuleRenderer;   // its lower half, tinted
        public Transform CapsuleLid;   // hinged at the back of the seam
        public Transform PrizeGem;     // rises out of the open capsule in the prize's colour
        public Transform Heap;         // the capsules in the globe: churned by the crank
        public Renderer[] Bulbs;
        public Light Glow;
        public Vector3 CapsuleFrom, CapsuleTo; // local: the chute mouth and the tray

        public readonly NetworkVariable<int> Pulls = new(0);
        public readonly NetworkVariable<double> PullAt = new(-100d);
        public readonly NetworkVariable<GachaPrize> Prize = new(GachaPrize.Nothing);
        public readonly NetworkVariable<ulong> Puller = new(ulong.MaxValue);

        private int paidPull = -1, shownPull = -1, startedPull = -1;
        private MaterialPropertyBlock block;
        private Renderer gemFace;
        private int capsuleSlot, notch;
        private float heapTurn;

        private float Age => IsSpawned ? (float)(NetTime - PullAt.Value) : 100f;
        public bool Busy => Age < RevealSeconds + 0.4f;

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            gemFace = PrizeGem.GetComponentInChildren<Renderer>(true);
            capsuleSlot = Mathf.Max(0, CasinoShow.SlotOf(CapsuleRenderer, "ShopPrize"));
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) { PullAt.Value = -100d; Pulls.Value = 0; }
            paidPull = shownPull = startedPull = Pulls.Value;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (Busy) { prompt = GameText.Get("gacha.busy"); return InteractKind.None; }
            prompt = GameText.Format("gacha.pull", Price);
            return InteractKind.Press;
        }

        public override string HoverInfo(PlayerInteractor who) => GameText.Get("gacha.name") + "\n" + GameText.Format("gacha.hover", Price, JackpotDollars);

        public override void ServerUse(PlayerInteractor who)
        {
            if (Busy || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            if (!ShopFlow.ServerPay(Price)) { NoMoneyRpc(who.OwnerClientId); return; }
            Prize.Value = Settle(Roll(), who);
            Puller.Value = who.OwnerClientId;
            PullAt.Value = NetTime;
            Pulls.Value++;
        }

        // Host: an item prize for somebody with full slots, or the transformer for somebody who has it, is cash.
        private static GachaPrize Settle(GachaPrize prize, Component who)
        {
            // one curse at a time
            if (prize == GachaPrize.Curse && StageDirector.Instance != null && StageDirector.Instance.CurseNext.Value) return GachaPrize.Nothing;
            var items = who != null ? who.GetComponent<PlayerItems>() : null;
            if (items == null) return prize;
            if ((prize == GachaPrize.Bulb || prize == GachaPrize.FakeKettle) && items.FreeSlot < 0) return GachaPrize.SlotsFullCash;
            if (prize == GachaPrize.Transformer && items.PerkLevel(Perk.Transformer) > 0) return GachaPrize.OwnedCash;
            return prize;
        }

        private static GachaPrize Roll()
        {
            var r = Random.Range(0, 1000);
            foreach (var (prize, weight) in Table)
            {
                if (r < weight) return prize;
                r -= weight;
            }
            return GachaPrize.Nothing;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NoMoneyRpc(ulong client)
        {
            if (NetworkManager.LocalClientId != client) return;
            ProtoAudio.PlayPitched(ProtoSound.Buzz, transform.position + Vector3.up, 0.5f, 0.8f);
            ShopPopup.Show(transform.position + Vector3.up * 1.6f, GameText.Get("store.noMoney"), new Color(1f, 0.4f, 0.35f));
        }

        private void ServerPayOut()
        {
            var who = ShopFlow.ServerPlayer(Puller.Value);
            switch (Prize.Value)
            {
                case GachaPrize.Refund: ShopFlow.ServerGiveMoney(RefundDollars); break;
                case GachaPrize.Coins: ShopFlow.ServerGiveMoney(CoinsDollars); break;
                case GachaPrize.Jackpot: ShopFlow.ServerGiveMoney(JackpotDollars); break;
                case GachaPrize.Health: ShopFlow.ServerGiveHealth(who, HealthPrize); break;
                case GachaPrize.Stamina: ShopFlow.ServerGiveStamina(who, StaminaPrize); break;
                case GachaPrize.Mega:
                    ShopFlow.ServerGiveHealth(who, MegaHealth);
                    ShopFlow.ServerGiveStamina(who, MegaStamina);
                    break;
                case GachaPrize.Curse: if (StageDirector.Instance != null) StageDirector.Instance.ServerCurse(); break;
                case GachaPrize.SlotsFullCash: ShopFlow.ServerGiveMoney(SlotsFullDollars); break;
                case GachaPrize.OwnedCash: ShopFlow.ServerGiveMoney(OwnedDollars); break;
                case GachaPrize.Bulb:
                case GachaPrize.FakeKettle:
                case GachaPrize.Transformer:
                {
                    var items = who != null ? who.GetComponent<PlayerItems>() : null;
                    if (items == null) break;
                    if (Prize.Value == GachaPrize.Transformer) items.ServerAddPerk(Perk.Transformer);
                    else if (!items.ServerGive(Prize.Value == GachaPrize.Bulb ? ItemKind.DecoyBulb : ItemKind.FakeKettle)) ShopFlow.ServerGiveMoney(SlotsFullDollars);
                    break;
                }
            }
        }

        public static string PrizeText(GachaPrize prize) => prize switch
        {
            GachaPrize.Refund => GameText.Format("gacha.coins", RefundDollars),
            GachaPrize.Coins => GameText.Format("gacha.coins", CoinsDollars),
            GachaPrize.Stamina => GameText.Format("gacha.stamina", Mathf.RoundToInt(StaminaPrize)),
            GachaPrize.Health => GameText.Format("gacha.health", HealthPrize),
            GachaPrize.Jackpot => GameText.Format("gacha.jackpot", JackpotDollars),
            GachaPrize.Mega => GameText.Format("gacha.mega", MegaHealth, Mathf.RoundToInt(MegaStamina)),
            GachaPrize.Bulb => GameText.Format("gacha.item", GameText.Get("store.decoyBulb")),
            GachaPrize.FakeKettle => GameText.Format("gacha.item", GameText.Get("store.fakeKettle")),
            GachaPrize.Transformer => GameText.Format("gacha.rare", GameText.Get("store.transformer")),
            GachaPrize.SlotsFullCash => GameText.Format("gacha.slotsFullCash", SlotsFullDollars),
            GachaPrize.OwnedCash => GameText.Format("gacha.ownedCash", OwnedDollars),
            GachaPrize.Curse => GameText.Get("gacha.curse"),
            _ => GameText.Get("gacha.nothing"),
        };

        public static Color PrizeColor(GachaPrize prize) => prize switch
        {
            GachaPrize.Refund => new Color(0.3f, 0.5f, 1f),
            GachaPrize.Coins => new Color(0.3f, 0.85f, 0.35f),
            GachaPrize.Stamina => new Color(0.95f, 0.85f, 0.2f),
            GachaPrize.Health => new Color(1f, 0.25f, 0.2f),
            GachaPrize.Jackpot => new Color(1f, 0.7f, 0.1f),
            GachaPrize.Mega => new Color(1f, 0.4f, 0.85f),
            GachaPrize.Bulb or GachaPrize.FakeKettle => new Color(0.4f, 0.9f, 1f),
            GachaPrize.Transformer => new Color(1f, 0.85f, 0.2f),
            GachaPrize.SlotsFullCash or GachaPrize.OwnedCash => new Color(0.3f, 0.85f, 0.35f),
            GachaPrize.Curse => new Color(0.55f, 0.1f, 0.95f),
            _ => new Color(0.45f, 0.45f, 0.45f),
        };

        public void ServerSettle()
        {
            if (paidPull == Pulls.Value) return;
            paidPull = Pulls.Value;
            ServerPayOut();
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var age = Age;
            if (IsServer && age >= RevealSeconds) ServerSettle();
            if (startedPull != Pulls.Value && age >= 0f && age < CrankSeconds)
            {
                startedPull = Pulls.Value; // the crank starts turning
                ProtoAudio.PlayPitched(ProtoSound.Clunk, transform.position + Vector3.up * 0.6f, 0.5f, 1.3f);
                notch = 0;
            }
            if (shownPull != Pulls.Value && age >= RevealSeconds)
            {
                shownPull = Pulls.Value;
                if (age < RevealSeconds + 1f) Reveal();
            }

            // round in heavy clicks: each notch resists, gives way and falls in with a clack
            var turned = Mathf.Clamp01(age / CrankSeconds) * Ratchets;
            var click = Mathf.Min(Mathf.FloorToInt(turned), Ratchets);
            var into = turned - click;
            if (Crank != null) Crank.localRotation = Quaternion.Euler(0f, 0f, -360f / Ratchets * (click + into * into * into));
            if (age >= 0f && age < CrankSeconds + 0.1f && click > notch)
            {
                notch = click;
                ProtoAudio.PlayPitched(ProtoSound.DoorLatch, transform.position + Vector3.up * 0.6f, 0.4f, 1.2f + 0.12f * click);
            }
            if (Heap != null && age >= 0f && age < CrankSeconds)
            {
                heapTurn += Time.deltaTime * 300f * into;
                Heap.localRotation = Quaternion.Euler(0f, heapTurn, 0f);
            }
            Lights(age);

            if (Capsule == null) return;
            var visible = age >= CrankSeconds && age < RevealSeconds + ShowSeconds;
            if (Capsule.gameObject.activeSelf != visible) Capsule.gameObject.SetActive(visible);
            if (!visible) return;
            var t = Mathf.Clamp01((age - CrankSeconds) / RollSeconds);
            var bounce = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2.5f)) * (1f - t) * 0.04f;
            Capsule.localPosition = Vector3.Lerp(CapsuleFrom, CapsuleTo, t) + Vector3.up * bounce;
            // it rolls out, trembles, and the lid flies open
            var open = age - RevealSeconds;
            var tremble = t >= 1f && open < 0f ? Mathf.Sin(age * 70f) * 7f : 0f;
            Capsule.localRotation = Quaternion.Euler((1f - t) * -360f, 0f, tremble);
            var lid = open < 0f ? 0f : 1f - Mathf.Exp(-14f * open) * Mathf.Cos(open * 22f);
            if (CapsuleLid != null) CapsuleLid.localRotation = Quaternion.Euler(-115f * lid, 0f, 0f);
            CasinoShow.Tint(CapsuleRenderer, capsuleSlot, open >= 0f ? PrizeColor(Prize.Value) : new Color(0.75f, 0.03f, 0.05f), block);
            var gem = open >= 0f && Prize.Value != GachaPrize.Nothing;
            if (PrizeGem.gameObject.activeSelf != gem) PrizeGem.gameObject.SetActive(gem);
            if (!gem) return;
            var rise = 1f - Mathf.Exp(-4f * open);
            PrizeGem.localPosition = Vector3.up * (0.11f * rise + 0.006f * Mathf.Sin(open * 4f));
            PrizeGem.localRotation = Quaternion.Euler(0f, open * 200f, 0f);
            CasinoShow.Tint(gemFace, 0, PrizeColor(Prize.Value) * (1.6f + 0.6f * Mathf.Sin(open * 9f)), block);
        }

        private static bool Rare(GachaPrize prize) => prize is GachaPrize.Jackpot or GachaPrize.Mega or GachaPrize.Transformer or GachaPrize.OwnedCash;

        private void Lights(float age)
        {
            var after = age - RevealSeconds;
            var won = Prize.Value is not (GachaPrize.Nothing or GachaPrize.Curse) && after >= 0f && after < ShowSeconds;
            var mood = won ? Rare(Prize.Value) ? CasinoShow.Mood.Jackpot : CasinoShow.Mood.Win
                : age >= CrankSeconds + RollSeconds && after < 0f ? CasinoShow.Mood.Tense
                : age >= 0f && after < 0f ? CasinoShow.Mood.Play : CasinoShow.Mood.Idle;
            CasinoShow.Bulbs(Bulbs, mood, Time.time * 1.5f, after, block);
            CasinoShow.Glow(Glow, mood, after, 0.45f);
        }

        private void Reveal()
        {
            var prize = Prize.Value;
            var at = transform.TransformPoint(CapsuleTo + new Vector3(0f, 0.4f, 0.2f));
            var good = prize != GachaPrize.Nothing;
            if (prize == GachaPrize.Curse)
            {
                // nobody in the shop misses it
                ProtoAudio.PlayPitched(ProtoSound.StingerStatic, at, 0.9f, 0.6f);
                ShopPopup.Show(at, PrizeText(prize), PrizeColor(prize));
                CoOpHorror.UI.ItemHud.Notice(GameText.Get("curse.drawn"), false, 5f);
                return;
            }
            ProtoAudio.PlayPitched(good ? ProtoSound.TransmitterFull : ProtoSound.Buzz, at, good ? 0.7f : 0.4f, prize is GachaPrize.Jackpot or GachaPrize.Mega or GachaPrize.Transformer ? 1.4f : 1f);
            if (Rare(prize)) StartCoroutine(CasinoShow.Fanfare(at));
            else if (prize is GachaPrize.Refund or GachaPrize.Coins or GachaPrize.SlotsFullCash) StartCoroutine(CasinoShow.Coins(at, 6));
            var line = PrizeText(prize);
            var me = NetworkManager.LocalClientId == Puller.Value;
            if (!me && (prize is GachaPrize.Health or GachaPrize.Stamina or GachaPrize.Mega or GachaPrize.Bulb or GachaPrize.FakeKettle or GachaPrize.Transformer))
                line = GameText.Format("gacha.forOther", line);
            ShopPopup.Show(at, line, PrizeColor(prize));
        }
    }
}
