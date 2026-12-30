using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The battery-cell pusher in the shop's gambling corner (v0.25), a coin pusher on the electric-mole theme:
    // the "coins" are button-cell batteries. Left-click pays Price and drops one cell onto the moving shelf; the
    // pusher shoves the pile and now and then some cells spill over the edge into the tray, each worth a dollar.
    // How many spill is drawn by the host (Table: mostly none, rarely a landslide of 15); expected back is about
    // 60 % of the price. Every peer animates the same drop and spill: the plate nudges the pile, the cell that is
    // dropped bounces on it, and the ones that spill tip over the edge and tumble. The cells further back are one model.
    public sealed class CoinPusher : Interactable, IShopPayout
    {
        public const int Price = 1, CellDollars = 1;
        public const float DropSeconds = 0.55f, SpillAt = 1.1f, RowDelay = 0.2f, FallSeconds = 0.55f, RefillSeconds = 0.5f;
        public static float PlaySeconds => SpillAt + RowDelay * 2f + FallSeconds + 0.1f;

        // How many cells spill, out of 1000.
        private static readonly (int cells, int weight)[] Table = { (0, 700), (1, 170), (2, 70), (3, 35), (5, 20), (15, 5) };

        public Transform Pusher;         // slides along local Z
        public Transform DropCell;       // the cell that falls in
        public Transform[] Cells;        // the rows at the edge, front row first, each spills in this order
        public int PerRow = 8;
        public Transform Pile;           // the cells behind them
        public Light Glow;
        public Renderer[] Bulbs;
        public float PusherBack = -0.26f, PusherReach = 0.07f;
        public float EdgeZ = 0.2f, TrayY = 0.5f, DropFromY = 1.55f, DropToY = 1.025f;

        public readonly NetworkVariable<int> Plays = new(0);
        public readonly NetworkVariable<double> PlayAt = new(-100d);
        public readonly NetworkVariable<byte> Spill = new(0);
        public readonly NetworkVariable<ulong> Player = new(ulong.MaxValue);

        private int paidPlay = -1, shownPlay = -1, startedPlay = -1;
        private int rattled;             // how many of the front row have been heard landing in the tray
        private Vector3[] home;
        private Vector3 dropHome, pileHome;
        private MaterialPropertyBlock block;

        private float Age => IsSpawned ? (float)(NetTime - PlayAt.Value) : 100f;
        public bool Busy => Age < PlaySeconds + RefillSeconds;

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            home = new Vector3[Cells != null ? Cells.Length : 0];
            for (var i = 0; i < home.Length; i++) if (Cells[i] != null) home[i] = Cells[i].localPosition;
            if (DropCell != null) dropHome = DropCell.localPosition;
            if (Pile != null) pileHome = Pile.localPosition;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) { PlayAt.Value = -100d; Plays.Value = 0; }
            paidPlay = shownPlay = startedPlay = Plays.Value;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (Busy) { prompt = GameText.Get("pusher.busy"); return InteractKind.None; }
            prompt = GameText.Format("pusher.drop", Price);
            return InteractKind.Press;
        }

        public override string HoverInfo(PlayerInteractor who) => GameText.Get("pusher.name") + "\n" + GameText.Format("pusher.hover", Price, Table[Table.Length - 1].cells * CellDollars);

        public override void ServerUse(PlayerInteractor who)
        {
            if (Busy || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            if (!ShopFlow.ServerPay(Price)) { NoMoneyRpc(who.OwnerClientId); return; }
            Spill.Value = (byte)Roll();
            Player.Value = who.OwnerClientId;
            PlayAt.Value = NetTime;
            Plays.Value++;
        }

        private static int Roll()
        {
            var r = Random.Range(0, 1000);
            foreach (var (cells, weight) in Table)
            {
                if (r < weight) return cells;
                r -= weight;
            }
            return 0;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NoMoneyRpc(ulong client)
        {
            if (NetworkManager.LocalClientId != client) return;
            ProtoAudio.PlayPitched(ProtoSound.Buzz, transform.position + Vector3.up, 0.5f, 0.8f);
            ShopPopup.Show(transform.position + Vector3.up * 2.2f + transform.forward * 0.3f, GameText.Get("store.noMoney"), new Color(1f, 0.4f, 0.35f));
        }

        public void ServerSettle()
        {
            if (paidPlay == Plays.Value) return;
            paidPlay = Plays.Value;
            ShopFlow.ServerGiveMoney(Spill.Value * CellDollars);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var age = Age;
            var spill = Mathf.Min(Spill.Value, home.Length);
            if (IsServer && age >= PlaySeconds) ServerSettle();
            if (startedPlay != Plays.Value && age >= 0f && age < PlaySeconds)
            {
                startedPlay = Plays.Value;
                rattled = 0;
                ProtoAudio.PlayPitched(ProtoSound.CoinDrop, transform.TransformPoint(new Vector3(0.3f, 1.4f, 0.35f)), 0.5f, 1f);
            }
            if (shownPlay != Plays.Value && age >= PlaySeconds)
            {
                shownPlay = Plays.Value;
                if (age < PlaySeconds + 1f) Reveal(Spill.Value);
            }

            // the pusher never stops; at the end of its stroke the pile gives a little
            var stroke = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
            var nudge = Vector3.forward * (0.009f * Mathf.Clamp01((stroke - 0.7f) / 0.3f));
            if (Pusher != null)
            {
                var p = Pusher.localPosition;
                p.z = PusherBack + PusherReach * stroke;
                Pusher.localPosition = p;
            }
            if (Pile != null) Pile.localPosition = pileHome + nudge;

            // the new cell drops in at the back
            if (DropCell != null)
            {
                var dropping = age >= 0f && age < PlaySeconds;
                DropCell.gameObject.SetActive(dropping);
                if (dropping)
                {
                    var t = Mathf.Clamp01(age / DropSeconds);
                    var landed = Mathf.Max(0f, age - DropSeconds);
                    var y = Mathf.Lerp(DropFromY, DropToY, t * t) + 0.05f * Mathf.Abs(Mathf.Sin(landed * 11f)) * Mathf.Exp(-6f * landed);
                    var tip = age < DropSeconds ? 1f - t * 0.4f : 0.6f * Mathf.Exp(-6f * landed);
                    DropCell.localPosition = new Vector3(dropHome.x, y, dropHome.z);
                    DropCell.localRotation = Quaternion.Euler(80f * tip * Mathf.Cos(age * 12f), age * 400f * tip, 0f);
                    if (age >= DropSeconds && age - Time.deltaTime < DropSeconds) ProtoAudio.PlayPitched(ProtoSound.CoinDrop, DropCell.position, 0.4f, 0.85f);
                }
            }

            // the spill: front row first, over the edge and down into the tray; then the pile shuffles up again
            for (var i = 0; i < home.Length; i++)
            {
                var cell = Cells[i];
                if (cell == null) continue;
                var row = i / PerRow;
                if (i >= spill || age < 0f || age >= PlaySeconds + RefillSeconds)
                {
                    cell.localPosition = home[i] + nudge;
                    cell.localRotation = Quaternion.identity;
                    cell.localScale = Vector3.one;
                    if (!cell.gameObject.activeSelf) cell.gameObject.SetActive(true);
                    continue;
                }
                var start = SpillAt + row * RowDelay;
                var t = age - start;
                if (t < 0f) { cell.localPosition = home[i] + nudge; cell.localScale = Vector3.one; continue; }
                if (t < FallSeconds)
                {
                    var f = t / FallSeconds;
                    var slide = Mathf.Clamp01(f * 2.5f);
                    var drop = Mathf.Clamp01((f - 0.35f) / 0.65f);
                    var pos = home[i];
                    pos.z = Mathf.Lerp(home[i].z, EdgeZ + 0.06f, slide);
                    pos.y = Mathf.Lerp(home[i].y, TrayY, drop * drop);
                    cell.localPosition = pos;
                    // tips over the edge, then turns over as it falls
                    cell.localRotation = Quaternion.Euler(Mathf.Clamp01((f - 0.25f) / 0.75f) * (180f + 60f * (i % 3)), 0f, drop * 40f * (i % 2 == 0 ? 1f : -1f));
                    if (!cell.gameObject.activeSelf) cell.gameObject.SetActive(true);
                    continue;
                }
                if (t < FallSeconds + 0.3f && i < PerRow && i >= rattled)
                {
                    rattled = i + 1;
                    ProtoAudio.PlayPitched(ProtoSound.CoinDrop, cell.position, 0.4f, 0.95f);
                }
                // gone into the tray; the gap fills again once the play is over
                var refill = Mathf.Clamp01((age - PlaySeconds) / RefillSeconds);
                cell.localPosition = home[i];
                cell.localRotation = Quaternion.identity;
                cell.localScale = Vector3.one * refill;
                cell.gameObject.SetActive(refill > 0.01f);
            }
            LightBulbs(age, spill);
        }

        private void LightBulbs(float age, int spill)
        {
            var after = age - SpillAt;
            var big = spill >= Table[Table.Length - 1].cells;
            var won = spill > 0 && after >= 0f && age < PlaySeconds + (big ? 5f : 1.5f);
            var mood = won ? big ? CasinoShow.Mood.Jackpot : CasinoShow.Mood.Win : age >= 0f && age < PlaySeconds ? CasinoShow.Mood.Play : CasinoShow.Mood.Idle;
            CasinoShow.Bulbs(Bulbs, mood, Time.time * 1.2f, after, block);
            CasinoShow.Glow(Glow, mood, after, 0.55f);
        }

        private void Reveal(int cells)
        {
            var pay = cells * CellDollars;
            var at = transform.TransformPoint(new Vector3(0f, 1.25f, 0.4f));
            if (pay > 0)
            {
                var big = cells >= Table[Table.Length - 1].cells;
                if (!big) ProtoAudio.Play(ProtoSound.WinSmall, at, 0.6f);
                ShopPopup.Show(at, GameText.Format(big ? "pusher.jackpot" : "pusher.win", pay, cells), big ? new Color(1f, 0.75f, 0.1f) : new Color(0.5f, 1f, 0.6f));
                StartCoroutine(big ? CasinoShow.Fanfare(at) : CasinoShow.Coins(transform.TransformPoint(new Vector3(0f, 0.6f, 0.36f)), cells));
            }
            else
            {
                ProtoAudio.Play(ProtoSound.LoseBet, at, 0.45f);
                ShopPopup.Show(at, GameText.Get("pusher.none"), new Color(0.6f, 0.6f, 0.6f));
            }
        }
    }
}
