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
    // 93 % of the price. Every peer animates the same drop and spill. The cells behind the glass are the model's.
    public sealed class CoinPusher : Interactable
    {
        public const int Price = 1, CellDollars = 1;
        public const float DropSeconds = 0.55f, SpillAt = 1.1f, RowDelay = 0.2f, FallSeconds = 0.55f, RefillSeconds = 0.5f;
        public static float PlaySeconds => SpillAt + RowDelay * 2f + FallSeconds + 0.1f;

        // How many cells spill, out of 1000.
        private static readonly (int cells, int weight)[] Table = { (0, 550), (1, 250), (2, 100), (3, 60), (5, 30), (15, 10) };

        public Transform Pusher;         // slides along local Z
        public Transform DropCell;       // the cell that falls in
        public Transform[] Cells;        // the pile, front row first (6 a row), each spills in this order
        public Renderer[] Bulbs;
        public float PusherBack = -0.26f, PusherReach = 0.07f;
        public float EdgeZ = 0.2f, TrayY = 0.5f, DropFromY = 1.55f, ShelfY = 1.0f;

        public readonly NetworkVariable<int> Plays = new(0);
        public readonly NetworkVariable<double> PlayAt = new(-100d);
        public readonly NetworkVariable<byte> Spill = new(0);
        public readonly NetworkVariable<ulong> Player = new(ulong.MaxValue);

        private int paidPlay = -1, shownPlay = -1, startedPlay = -1;
        private Vector3[] home;
        private Vector3 dropHome;
        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private float Age => IsSpawned ? (float)(NetTime - PlayAt.Value) : 100f;
        public bool Busy => Age < PlaySeconds + RefillSeconds;

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            home = new Vector3[Cells != null ? Cells.Length : 0];
            for (var i = 0; i < home.Length; i++) if (Cells[i] != null) home[i] = Cells[i].localPosition;
            if (DropCell != null) dropHome = DropCell.localPosition;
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

        private void Update()
        {
            if (!IsSpawned) return;
            var age = Age;
            var spill = Mathf.Min(Spill.Value, home.Length);
            if (IsServer && paidPlay != Plays.Value && age >= PlaySeconds)
            {
                paidPlay = Plays.Value;
                ShopFlow.ServerGiveMoney(Spill.Value * CellDollars);
            }
            if (startedPlay != Plays.Value && age >= 0f && age < PlaySeconds)
            {
                startedPlay = Plays.Value;
                ProtoAudio.PlayPitched(ProtoSound.Click, transform.TransformPoint(new Vector3(0.3f, 1.4f, 0.35f)), 0.4f, 1.8f);
            }
            if (shownPlay != Plays.Value && age >= PlaySeconds)
            {
                shownPlay = Plays.Value;
                if (age < PlaySeconds + 1f) Reveal(Spill.Value);
            }

            // the pusher never stops
            if (Pusher != null)
            {
                var p = Pusher.localPosition;
                p.z = PusherBack + PusherReach * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f));
                Pusher.localPosition = p;
            }

            // the new cell drops in at the back
            if (DropCell != null)
            {
                var dropping = age >= 0f && age < PlaySeconds;
                DropCell.gameObject.SetActive(dropping);
                if (dropping)
                {
                    var t = Mathf.Clamp01(age / DropSeconds);
                    var y = Mathf.Lerp(DropFromY, ShelfY, t * t);
                    var z = Mathf.Lerp(PusherBack + PusherReach + 0.05f, PusherBack + PusherReach + 0.12f, Mathf.Clamp01((age - DropSeconds) / 0.8f));
                    DropCell.localPosition = new Vector3(dropHome.x, y, z);
                    if (age >= DropSeconds && age - Time.deltaTime < DropSeconds) ProtoAudio.PlayPitched(ProtoSound.Click, DropCell.position, 0.3f, 2.1f);
                }
            }

            // the spill: front row first, over the edge and down into the tray; then the pile shuffles up again
            for (var i = 0; i < home.Length; i++)
            {
                var cell = Cells[i];
                if (cell == null) continue;
                var row = i / 6;
                if (i >= spill || age < 0f || age >= PlaySeconds + RefillSeconds)
                {
                    cell.localPosition = home[i];
                    cell.localScale = Vector3.one;
                    if (!cell.gameObject.activeSelf) cell.gameObject.SetActive(true);
                    continue;
                }
                var start = SpillAt + row * RowDelay;
                var t = age - start;
                if (t < 0f) { cell.localPosition = home[i]; cell.localScale = Vector3.one; continue; }
                if (t < FallSeconds)
                {
                    var f = t / FallSeconds;
                    var slide = Mathf.Clamp01(f * 2.5f);
                    var drop = Mathf.Clamp01((f - 0.35f) / 0.65f);
                    var pos = home[i];
                    pos.z = Mathf.Lerp(home[i].z, EdgeZ + 0.06f, slide);
                    pos.y = Mathf.Lerp(home[i].y, TrayY, drop * drop);
                    cell.localPosition = pos;
                    if (!cell.gameObject.activeSelf) cell.gameObject.SetActive(true);
                    continue;
                }
                if (t < FallSeconds + 0.05f && i < 6) ProtoAudio.PlayPitched(ProtoSound.Click, cell.position, 0.25f, 1.5f + 0.1f * i);
                // gone into the tray; the gap fills again once the play is over
                var refill = Mathf.Clamp01((age - PlaySeconds) / RefillSeconds);
                cell.localPosition = home[i];
                cell.localScale = Vector3.one * refill;
                cell.gameObject.SetActive(refill > 0.01f);
            }
            LightBulbs(age, spill);
        }

        private void LightBulbs(float age, int spill)
        {
            if (Bulbs == null) return;
            var winning = spill > 0 && age >= SpillAt && age < PlaySeconds + 1.5f;
            for (var i = 0; i < Bulbs.Length; i++)
            {
                var r = Bulbs[i];
                if (r == null) continue;
                var on = winning ? Mathf.FloorToInt(Time.time * 9f) % 2 == i % 2 : (i + Mathf.FloorToInt(Time.time * 2.5f)) % Bulbs.Length < 2;
                LampTint.Set(r, on ? new Color(0.5f, 1.5f, 1.2f) : new Color(0.06f, 0.18f, 0.15f), block);
            }
        }

        private void Reveal(int cells)
        {
            var pay = cells * CellDollars;
            var at = transform.TransformPoint(new Vector3(0f, 2.1f, 0.3f));
            if (pay > 0)
            {
                var big = cells >= Table[Table.Length - 1].cells;
                ProtoAudio.PlayPitched(big ? ProtoSound.TransmitterFull : ProtoSound.Charge, at, 0.6f, big ? 1.2f : 1.6f);
                ShopPopup.Show(at, GameText.Format(big ? "pusher.jackpot" : "pusher.win", pay, cells), big ? new Color(1f, 0.75f, 0.1f) : new Color(0.5f, 1f, 0.6f));
            }
            else ShopPopup.Show(at, GameText.Get("pusher.none"), new Color(0.6f, 0.6f, 0.6f));
        }
    }
}
