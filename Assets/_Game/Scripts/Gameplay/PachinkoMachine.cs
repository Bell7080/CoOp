using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A pachinko machine in the shop's gambling corner. Left-click pays Price from the team's money and shoots
    // one ball: it runs up the rail, drops through 8 rows of pins (left or right at each pin) and lands in one of
    // 9 slots. The middle pays a little back, the ends pay big (Payout). The host draws the slot (SlotWeight) and a path to it,
    // pays when the ball lands; every peer animates the same path. One ball at a time per machine.
    // Board layout (machine-local metres, front +Z) matches tools/blender/make_machines.py.
    // The ball hops from pin to pin and bounces in its pocket; the windmills whirl while it falls, the pocket it lands in
    // lights up, and the two ends set off the big show.
    public sealed class PachinkoMachine : Interactable, IShopPayout
    {
        public const int Price = 2;
        public static readonly int[] Payout = { 50, 6, 2, 0, 1, 0, 2, 6, 50 };
        // How likely each slot is, out of 1000. Expected back is about 52 % of the price.
        private static readonly int[] SlotWeight = { 2, 20, 90, 268, 240, 268, 90, 20, 2 };
        public const int Rows = 8;
        public const float PinStep = 0.06f, TopPin = 1.6f, RowStep = 0.055f;
        public const float BallZ = 0.205f, SlotFloor = 1.055f;
        public const float LaunchSeconds = 0.7f, RowSeconds = 0.16f, SettleSeconds = 0.3f, LingerSeconds = 1.6f;
        public static float FlightSeconds => LaunchSeconds + Rows * RowSeconds + SettleSeconds;

        public Transform Ball;
        public Transform[] Mills;       // the two windmills, turning about local Z
        public Transform Handle;        // the launcher's knob, about local Z
        public Renderer[] Pockets;      // the plate behind each pocket, by slot
        public Renderer[] Bulbs;
        public Light Glow;
        public float Mirror = 1f;       // -1 when the imported model is mirrored in X (the launch rail side)

        public readonly NetworkVariable<int> Shots = new(0);
        public readonly NetworkVariable<double> ShotAt = new(-100d);
        public readonly NetworkVariable<byte> Path = new(0);   // bit i set: right at row i
        public readonly NetworkVariable<ulong> Shooter = new(ulong.MaxValue);

        private int paidShot = -1, shownShot = -1, startedShot = -1;
        private int lastRowTick = -1, litPocket = -1;
        private float millSpeed, millTurn;
        private MaterialPropertyBlock block;
        private Color[] pocketColors;

        private float Age => IsSpawned ? (float)(NetTime - ShotAt.Value) : 100f;
        public bool Busy => Age < FlightSeconds + 0.1f;

        public static int Slot(byte path)
        {
            var k = 0;
            for (var i = 0; i < Rows; i++) if ((path & (1 << i)) != 0) k++;
            return k;
        }

        // A slot by weight, then the rows where the ball goes right (as many as the slot's number) at random.
        private static byte RollPath()
        {
            var r = Random.Range(0, 1000);
            var slot = 0;
            while (slot < Rows && r >= SlotWeight[slot]) r -= SlotWeight[slot++];
            var path = 0;
            for (int row = 0, rights = slot; row < Rows; row++)
            {
                if (Random.Range(0, Rows - row) >= rights) continue;
                path |= 1 << row;
                rights--;
            }
            return (byte)path;
        }

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            pocketColors = System.Array.ConvertAll(Pockets, p => CasinoShow.BaseOf(p.sharedMaterial));
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) { ShotAt.Value = -100d; Shots.Value = 0; }
            paidShot = shownShot = startedShot = Shots.Value;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (Busy) { prompt = GameText.Get("pachinko.busy"); return InteractKind.None; }
            prompt = GameText.Format("pachinko.shoot", Price);
            return InteractKind.Press;
        }

        public override string HoverInfo(PlayerInteractor who) => GameText.Get("pachinko.name") + "\n" + GameText.Format("pachinko.hover", Price, Payout[0]);

        public override void ServerUse(PlayerInteractor who)
        {
            if (Busy || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            if (!ShopFlow.ServerPay(Price)) { NoMoneyRpc(who.OwnerClientId); return; }
            Path.Value = RollPath();
            Shooter.Value = who.OwnerClientId;
            ShotAt.Value = NetTime;
            Shots.Value++;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NoMoneyRpc(ulong client)
        {
            if (NetworkManager.LocalClientId != client) return;
            ProtoAudio.PlayPitched(ProtoSound.Buzz, transform.position + Vector3.up, 0.5f, 0.8f);
            ShopPopup.Show(transform.position + Vector3.up * 2.3f, GameText.Get("store.noMoney"), new Color(1f, 0.4f, 0.35f));
        }

        // Height of the ball's centre resting on top of row's pin.
        private static float PinTop(int row) => TopPin - row * RowStep + 0.02f;

        // Where the ball is `age` seconds after the shot, machine-local.
        private Vector3 BallAt(float age, byte path)
        {
            Vector2 p;
            if (age < LaunchSeconds)
            {
                // up the right-hand rail, over the top, into the middle
                var t = age / LaunchSeconds;
                if (t < 0.5f) p = new Vector2(0.245f, Mathf.Lerp(1.2f, 1.62f, t / 0.5f));
                else if (t < 0.85f)
                {
                    var a = (t - 0.5f) / 0.35f * Mathf.PI * 0.5f;
                    p = new Vector2(0.08f + 0.165f * Mathf.Cos(a), 1.62f + 0.105f * Mathf.Sin(a));
                }
                else p = new Vector2(Mathf.Lerp(0.08f, 0f, (t - 0.85f) / 0.15f), 1.725f);
            }
            else
            {
                // it meets pin i at (i + 0.5) * RowSeconds
                var fall = age - LaunchSeconds;
                var hop = fall / RowSeconds - 0.5f;
                if (hop < 0f) p = new Vector2(0f, Mathf.Lerp(1.725f, PinTop(0), (hop + 0.5f) * (hop + 0.5f) * 4f));
                else
                {
                    var row = Mathf.Min(Rows - 1, Mathf.FloorToInt(hop));
                    var x = 0f;
                    for (var i = 0; i < row; i++) x += (path & (1 << i)) != 0 ? PinStep / 2f : -PinStep / 2f;
                    var side = ((path & (1 << row)) != 0 ? 1f : -1f) * PinStep / 2f;
                    if (row < Rows - 1)
                    {
                        var t = hop - row;
                        p = new Vector2(x + side * t, Mathf.Lerp(PinTop(row), PinTop(row + 1), t) + 0.075f * t * (1f - t));
                    }
                    else
                    {
                        // off the last pin into the pocket: down, two small bounces
                        var t = (fall - (Rows - 0.5f) * RowSeconds) / (RowSeconds * 0.5f + SettleSeconds);
                        var floor = SlotFloor + 0.012f;
                        var down = Mathf.Clamp01(t / 0.45f);
                        var y = t < 0.45f ? Mathf.Lerp(PinTop(row), floor, down * down)
                            : floor + 0.022f * Mathf.Abs(Mathf.Sin((t - 0.45f) / 0.275f * Mathf.PI)) * Mathf.Clamp01(1f - t) * 1.8f;
                        p = new Vector2(x + side * Mathf.Clamp01(t / 0.35f), y);
                    }
                }
            }
            return new Vector3(p.x * Mirror, p.y, BallZ);
        }

        public void ServerSettle()
        {
            if (paidShot == Shots.Value) return;
            paidShot = Shots.Value;
            ShopFlow.ServerGiveMoney(Payout[Slot(Path.Value)]);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var age = Age;
            var path = Path.Value;
            if (IsServer && age >= FlightSeconds) ServerSettle();
            if (startedShot != Shots.Value && age >= 0f && age < LaunchSeconds)
            {
                startedShot = Shots.Value;
                lastRowTick = -1;
                ProtoAudio.PlayPitched(ProtoSound.LeverPull, transform.TransformPoint(new Vector3(0.3f * Mirror, 0.72f, 0.35f)), 0.45f, 1.25f);
            }
            if (shownShot != Shots.Value && age >= FlightSeconds)
            {
                shownShot = Shots.Value;
                if (age < FlightSeconds + 1f) Reveal(path);
            }

            Show(age, path);
            if (Ball == null) return;
            var visible = age >= 0f && age < FlightSeconds + LingerSeconds;
            if (Ball.gameObject.activeSelf != visible) Ball.gameObject.SetActive(visible);
            if (!visible) return;
            Ball.localPosition = BallAt(Mathf.Min(age, FlightSeconds), path);
            // a tick on every pin
            var rowTick = age < LaunchSeconds ? -1 : Mathf.FloorToInt((age - LaunchSeconds) / RowSeconds + 0.5f);
            if (rowTick != lastRowTick && rowTick >= 1 && rowTick <= Rows && age < FlightSeconds)
                ProtoAudio.PlayPitched(ProtoSound.PinTick, Ball.position, 0.4f, 1f);
            lastRowTick = rowTick;
        }

        private void Show(float age, byte path)
        {
            var slot = Slot(path);
            var pay = Payout[slot];
            var after = age - FlightSeconds;
            var big = pay >= Payout[0];
            var won = pay > 0 && after >= 0f && after < (big ? 6f : 2.2f);
            var mood = won ? big ? CasinoShow.Mood.Jackpot : CasinoShow.Mood.Win : age >= 0f && after < 0f ? CasinoShow.Mood.Play : CasinoShow.Mood.Idle;
            CasinoShow.Bulbs(Bulbs, mood, Time.time * 1.4f, after, block);
            CasinoShow.Glow(Glow, mood, after, 0.55f);

            // the windmills are caught by the ball's rush and run down slowly
            millSpeed = age >= LaunchSeconds * 0.6f && after < 0f ? 900f : Mathf.Lerp(millSpeed, 25f, 1f - Mathf.Exp(-1.4f * Time.deltaTime));
            millTurn = Mathf.Repeat(millTurn + millSpeed * Time.deltaTime, 360f);
            for (var i = 0; i < Mills.Length; i++) Mills[i].localRotation = Quaternion.Euler(0f, 0f, i == 0 ? millTurn : -millTurn);
            // the knob is twisted and springs back
            var twist = age < 0f || age > 1.5f ? 0f : age < 0.12f ? age / 0.12f : Mathf.Exp(-7f * (age - 0.12f)) * Mathf.Cos((age - 0.12f) * 18f);
            Handle.localRotation = Quaternion.Euler(0f, 0f, -55f * twist);

            var lit = after >= 0f && after < (big ? 6f : won ? 2.2f : 0.7f) ? slot : -1;
            if (litPocket >= 0 && litPocket != lit) CasinoShow.Tint(Pockets[litPocket], 0, pocketColors[litPocket], block);
            litPocket = lit;
            if (lit < 0) return;
            var blink = 0.5f + 0.5f * Mathf.Cos(after * (big ? 26f : 16f));
            CasinoShow.Tint(Pockets[lit], 0, pocketColors[lit] * (1f + 2f * blink) + new Color(0.2f, 0.16f, 0.08f) * (won ? blink : 0.4f * blink), block);
        }

        private void Reveal(byte path)
        {
            var pay = Payout[Slot(path)];
            var at = transform.TransformPoint(new Vector3(0f, 1.4f, 0.36f));
            if (pay > 0)
            {
                if (pay < Payout[0]) ProtoAudio.Play(ProtoSound.WinSmall, at, 0.6f);
                StartCoroutine(pay >= Payout[0] ? CasinoShow.Fanfare(at) : CasinoShow.Coins(at, pay * 2));
                ShopPopup.Show(at, GameText.Format(pay >= Payout[0] ? "pachinko.jackpot" : "pachinko.win", pay), pay >= Payout[0] ? new Color(1f, 0.7f, 0.1f) : new Color(0.5f, 1f, 0.6f));
            }
            else
            {
                ProtoAudio.Play(ProtoSound.LoseBet, at, 0.4f);
                ShopPopup.Show(at, GameText.Get("gacha.nothing"), new Color(0.6f, 0.6f, 0.6f));
            }
        }
    }
}
