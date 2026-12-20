using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A pachinko machine in the shop's gambling corner. Left-click pays Price from the team's money and shoots
    // one ball: it runs up the rail, drops through 8 rows of pins (left or right at each pin) and lands in one of
    // 9 slots. The middle pays a little back, the ends pay big (Payout). The host draws the path (8 coin flips),
    // pays when the ball lands; every peer animates the same path. One ball at a time per machine.
    // Board layout (machine-local metres, front +Z) matches tools/blender/make_shop.py.
    public sealed class PachinkoMachine : Interactable
    {
        public const int Price = 2;
        public static readonly int[] Payout = { 50, 6, 2, 0, 1, 0, 2, 6, 50 };
        public const int Rows = 8;
        public const float PinStep = 0.06f, TopPin = 1.6f, RowStep = 0.055f;
        public const float BallZ = 0.205f, SlotFloor = 1.055f;
        public const float LaunchSeconds = 0.7f, RowSeconds = 0.16f, SettleSeconds = 0.3f, LingerSeconds = 0.8f;
        public static float FlightSeconds => LaunchSeconds + Rows * RowSeconds + SettleSeconds;

        public Transform Ball;
        public float Mirror = 1f;       // -1 when the imported model is mirrored in X (the launch rail side)

        public readonly NetworkVariable<int> Shots = new(0);
        public readonly NetworkVariable<double> ShotAt = new(-100d);
        public readonly NetworkVariable<byte> Path = new(0);   // bit i set: right at row i
        public readonly NetworkVariable<ulong> Shooter = new(ulong.MaxValue);

        private int paidShot = -1, shownShot = -1, startedShot = -1;
        private int lastRowTick = -1;

        private float Age => IsSpawned ? (float)(NetTime - ShotAt.Value) : 100f;
        public bool Busy => Age < FlightSeconds + 0.1f;

        public static int Slot(byte path)
        {
            var k = 0;
            for (var i = 0; i < Rows; i++) if ((path & (1 << i)) != 0) k++;
            return k;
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
            Path.Value = (byte)Random.Range(0, 256);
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
                if (t < 0.5f) p = new Vector2(0.245f, Mathf.Lerp(0.95f, 1.62f, t / 0.5f));
                else if (t < 0.85f)
                {
                    var a = (t - 0.5f) / 0.35f * Mathf.PI * 0.5f;
                    p = new Vector2(0.08f + 0.165f * Mathf.Cos(a), 1.62f + 0.105f * Mathf.Sin(a));
                }
                else p = new Vector2(Mathf.Lerp(0.08f, 0f, (t - 0.85f) / 0.15f), 1.725f);
            }
            else
            {
                var fall = age - LaunchSeconds;
                var row = Mathf.Min(Rows, Mathf.FloorToInt(fall / RowSeconds));
                var x = 0f;
                for (var i = 0; i < row; i++) x += (path & (1 << i)) != 0 ? PinStep / 2f : -PinStep / 2f;
                if (row < Rows)
                {
                    // from above this row's pin onto it, then off to one side and down to the next row
                    var t = (fall - row * RowSeconds) / RowSeconds;
                    var side = (path & (1 << row)) != 0 ? 1f : -1f;
                    var pin = PinTop(row);
                    var above = row == 0 ? 1.725f : pin + RowStep * 0.4f;
                    p = t < 0.5f
                        ? new Vector2(x, Mathf.Lerp(above, pin, t * 2f))
                        : new Vector2(x + side * PinStep / 2f * Mathf.SmoothStep(0f, 1f, (t - 0.5f) * 2f), Mathf.Lerp(pin, pin - RowStep * 0.6f, (t - 0.5f) * 2f));
                }
                else
                {
                    var t = Mathf.Clamp01((fall - Rows * RowSeconds) / SettleSeconds);
                    var from = PinTop(Rows - 1) - RowStep * 0.6f;
                    p = new Vector2(x, Mathf.Lerp(from, SlotFloor + 0.012f, t * t));
                }
            }
            return new Vector3(p.x * Mirror, p.y, BallZ);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var age = Age;
            var path = Path.Value;
            if (IsServer && paidShot != Shots.Value && age >= FlightSeconds)
            {
                paidShot = Shots.Value;
                ShopFlow.ServerGiveMoney(Payout[Slot(path)]);
            }
            if (startedShot != Shots.Value && age >= 0f && age < LaunchSeconds)
            {
                startedShot = Shots.Value;
                lastRowTick = -1;
                ProtoAudio.PlayPitched(ProtoSound.Clunk, transform.TransformPoint(new Vector3(0.3f * Mirror, 0.72f, 0.35f)), 0.45f, 1.6f);
            }
            if (shownShot != Shots.Value && age >= FlightSeconds)
            {
                shownShot = Shots.Value;
                if (age < FlightSeconds + 1f) Reveal(path);
            }

            if (Ball == null) return;
            var visible = age >= 0f && age < FlightSeconds + LingerSeconds;
            if (Ball.gameObject.activeSelf != visible) Ball.gameObject.SetActive(visible);
            if (!visible) return;
            Ball.localPosition = BallAt(Mathf.Min(age, FlightSeconds), path);
            // a tick on every pin
            var rowTick = age < LaunchSeconds ? -1 : Mathf.FloorToInt((age - LaunchSeconds) / RowSeconds + 0.5f);
            if (rowTick != lastRowTick && rowTick >= 1 && rowTick <= Rows && age < FlightSeconds)
                ProtoAudio.PlayPitched(ProtoSound.Click, Ball.position, 0.18f, 1.6f + 0.05f * rowTick);
            lastRowTick = rowTick;
        }

        private void Reveal(byte path)
        {
            var pay = Payout[Slot(path)];
            var at = transform.TransformPoint(new Vector3(0f, 2.25f, 0.3f));
            if (pay > 0)
            {
                ProtoAudio.PlayPitched(pay >= Payout[0] ? ProtoSound.TransmitterFull : ProtoSound.Charge, at, 0.6f, pay >= Payout[0] ? 1.3f : 1.5f);
                ShopPopup.Show(at, GameText.Format(pay >= Payout[0] ? "pachinko.jackpot" : "pachinko.win", pay), pay >= Payout[0] ? new Color(1f, 0.7f, 0.1f) : new Color(0.5f, 1f, 0.6f));
            }
            else ShopPopup.Show(at, GameText.Get("gacha.nothing"), new Color(0.6f, 0.6f, 0.6f));
        }
    }
}
