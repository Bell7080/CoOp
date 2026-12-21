using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.Gameplay
{
    // The spinning wheel in the shop's gambling corner (v0.25). Three bet buttons under it ($5, $10, $25): press
    // one and the wheel spins, slows down and stops with a slice under the pointer at the top. A slice pays the
    // bet times its number (lose, ×2, ×5, ×10 jackpot); expected back is a little under the bet (23/24).
    // The host draws the slice and pays when the wheel stops; every peer turns the same wheel from the replicated
    // start angle and result. One spin at a time.
    // Wheel face: 24 wedges built in the editor (ElecMoleCasino) in this script's own angles (slice i centred at
    // i * 15 degrees about the wheel's local Z, from +Y towards +X), so the picture and the payout always agree.
    public sealed class RouletteWheel : Interactable
    {
        public const int Slices = 24;
        public const float SliceAngle = 360f / Slices;
        public const float SpinSeconds = 5.5f, LingerSeconds = 2f;
        public const float FaceRadius = 0.55f;    // the wheel face (metres), labels sit on it
        public static readonly int[] Bets = { 5, 10, 25 };
        // What each slice multiplies the bet by (0 loses). 18 lose, 4 double, 1 five times, 1 jackpot.
        public static readonly int[] Multiplier = { 10, 0, 0, 2, 0, 0, 0, 0, 0, 2, 0, 0, 5, 0, 0, 2, 0, 0, 0, 0, 0, 2, 0, 0 };

        public Transform Wheel;            // turns about its local Z
        public Transform Flap;             // the pointer's flap: kicks at every peg
        public Collider[] BetButtons;      // in Bets order
        public Transform[] ButtonCaps;     // pressed in a little
        public Renderer[] Bulbs;           // the ring of lamps: chase while spinning, flash on a win

        public readonly NetworkVariable<int> Spins = new(0);
        public readonly NetworkVariable<double> SpinAt = new(-100d);
        public readonly NetworkVariable<byte> Result = new(0);
        public readonly NetworkVariable<byte> Bet = new(0);
        public readonly NetworkVariable<float> StartAngle = new(0f);
        public readonly NetworkVariable<ulong> Spinner = new(ulong.MaxValue);

        private int paidSpin = -1, shownSpin = -1;
        private int aimedBet = -1, lastPeg;
        private float flapKick;
        private MaterialPropertyBlock block;
        private Vector3[] capHome;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private float Age => IsSpawned ? (float)(NetTime - SpinAt.Value) : 100f;
        public bool Busy => Age < SpinSeconds + 0.1f;

        public static float SliceCentre(int slice) => slice * SliceAngle;

        // Where the wheel ends for a spin starting at `start` that lands on `slice` (five turns and the rest).
        public static float EndAngle(float start, int slice) => start + 360f * 5f + Mathf.Repeat(SliceCentre(slice) - start, 360f);

        public static float AngleAt(float start, int slice, float age)
        {
            var t = Mathf.Clamp01(age / SpinSeconds);
            var ease = 1f - Mathf.Pow(1f - t, 3f);
            return Mathf.Lerp(start, EndAngle(start, slice), ease);
        }

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            capHome = new Vector3[ButtonCaps != null ? ButtonCaps.Length : 0];
            for (var i = 0; i < capHome.Length; i++) if (ButtonCaps[i] != null) capHome[i] = ButtonCaps[i].localPosition;
            Labels();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) { SpinAt.Value = -100d; Spins.Value = 0; }
            paidSpin = shownSpin = Spins.Value;
        }

        // Only the bet buttons are things to press; the wheel and the stand just block the view.
        public override bool TargetedBy(Collider c)
        {
            var index = BetButtons != null ? System.Array.IndexOf(BetButtons, c) : -1;
            if (index >= 0) aimedBet = index;
            return index >= 0;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (Busy) { prompt = GameText.Get("roulette.busy"); return InteractKind.None; }
            prompt = GameText.Format("roulette.spin", Bets[Mathf.Clamp(aimedBet, 0, Bets.Length - 1)]);
            return InteractKind.Press;
        }

        public override string HoverInfo(PlayerInteractor who) => GameText.Get("roulette.name") + "\n" + GameText.Get("roulette.hover");

        // Owner: which button was pressed goes with the request (the shared UseRpc only names the machine).
        public override bool OwnerUse(PlayerInteractor who)
        {
            if (!Busy && aimedBet >= 0) SpinRpc((byte)aimedBet);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SpinRpc(byte bet, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            var who = ShopFlow.ServerPlayer(sender);
            if (bet >= Bets.Length || Busy || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            if (!ShopFlow.ServerPay(Bets[bet])) { NoMoneyRpc(sender); return; }
            StartAngle.Value = Mathf.Repeat(AngleAt(StartAngle.Value, Result.Value, SpinSeconds), 360f);
            Result.Value = (byte)Random.Range(0, Slices);
            Bet.Value = bet;
            Spinner.Value = sender;
            SpinAt.Value = NetTime;
            Spins.Value++;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NoMoneyRpc(ulong client)
        {
            if (NetworkManager.LocalClientId != client) return;
            ProtoAudio.PlayPitched(ProtoSound.Buzz, transform.position + Vector3.up, 0.5f, 0.8f);
            ShopPopup.Show(transform.position + Vector3.up * 2.3f + transform.forward * 0.3f, GameText.Get("store.noMoney"), new Color(1f, 0.4f, 0.35f));
        }

        public static int Payout(int bet, int slice) => Bets[Mathf.Clamp(bet, 0, Bets.Length - 1)] * Multiplier[slice];

        private void Update()
        {
            if (!IsSpawned) return;
            var age = Age;
            var slice = Result.Value;
            if (IsServer && paidSpin != Spins.Value && age >= SpinSeconds)
            {
                paidSpin = Spins.Value;
                ShopFlow.ServerGiveMoney(Payout(Bet.Value, slice));
            }
            if (shownSpin != Spins.Value && age >= SpinSeconds)
            {
                shownSpin = Spins.Value;
                if (age < SpinSeconds + 1f) Reveal(slice);
            }

            var spinning = age >= 0f && age < SpinSeconds;
            var angle = spinning || age < 100f ? AngleAt(StartAngle.Value, slice, age) : StartAngle.Value;
            if (Wheel != null) Wheel.localRotation = Quaternion.Euler(0f, 0f, angle);
            // a tick and a kick of the flap at every peg it passes
            var peg = Mathf.FloorToInt((angle + SliceAngle / 2f) / SliceAngle);
            if (peg != lastPeg && spinning)
            {
                flapKick = 1f;
                var speed = 1f - Mathf.Clamp01(age / SpinSeconds);
                ProtoAudio.PlayPitched(ProtoSound.Click, Flap != null ? Flap.position : transform.position, 0.12f + 0.2f * speed, 1.4f + 0.4f * speed);
            }
            lastPeg = peg;
            flapKick = Mathf.MoveTowards(flapKick, 0f, Time.deltaTime * 9f);
            if (Flap != null) Flap.localRotation = Quaternion.Euler(0f, 0f, -25f * flapKick);

            // the pressed button stays in while it spins
            for (var i = 0; i < capHome.Length; i++)
                if (ButtonCaps[i] != null) ButtonCaps[i].localPosition = capHome[i] + (spinning && Bet.Value == i ? Vector3.back * 0.012f : Vector3.zero);

            LightBulbs(age, spinning, Multiplier[slice] > 0);
        }

        private void LightBulbs(float age, bool spinning, bool won)
        {
            if (Bulbs == null) return;
            for (var i = 0; i < Bulbs.Length; i++)
            {
                var r = Bulbs[i];
                if (r == null) continue;
                bool on;
                if (spinning) on = (i + Mathf.FloorToInt(Time.time * 14f)) % 4 == 0;                  // chase
                else if (won && age < SpinSeconds + LingerSeconds) on = Mathf.FloorToInt(Time.time * 8f) % 2 == i % 2; // flash
                else on = (i + Mathf.FloorToInt(Time.time * 2f)) % 3 == 0;                          // idle
                LampTint.Set(r, on ? new Color(1.6f, 1.25f, 0.5f) : new Color(0.25f, 0.18f, 0.08f), block);
            }
        }

        private void Reveal(int slice)
        {
            var pay = Payout(Bet.Value, slice);
            var at = transform.TransformPoint(new Vector3(0f, 2.35f, 0.25f));
            if (pay > 0)
            {
                var jackpot = Multiplier[slice] >= 10;
                ProtoAudio.PlayPitched(jackpot ? ProtoSound.TransmitterFull : ProtoSound.Charge, at, 0.7f, jackpot ? 1.2f : 1.5f);
                ShopPopup.Show(at, GameText.Format(jackpot ? "roulette.jackpot" : "roulette.win", pay, Multiplier[slice]), jackpot ? new Color(1f, 0.75f, 0.1f) : new Color(0.5f, 1f, 0.6f));
            }
            else
            {
                ProtoAudio.PlayPitched(ProtoSound.Buzz, at, 0.4f, 0.9f);
                ShopPopup.Show(at, GameText.Get("gacha.nothing"), new Color(0.6f, 0.6f, 0.6f));
            }
        }

        // Every peer: the numbers on the paying slices (world-space text riding on the wheel face).
        private void Labels()
        {
            if (Wheel == null) return;
            for (var i = 0; i < Slices; i++)
            {
                var m = Multiplier[i];
                if (m == 0) continue;
                var holder = new GameObject("Label" + i).transform;
                holder.SetParent(Wheel, false);
                // slice i's centre direction on the face: (sin, cos) of its angle, so it reads from the rim inwards
                var a = SliceCentre(i) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                holder.localPosition = dir * (FaceRadius * 0.68f) + Vector3.forward * 0.032f;
                holder.localRotation = Quaternion.Euler(0f, 0f, -SliceCentre(i));
                var text = ShopBoard.Make(holder, Vector3.zero, new Vector2(0.24f, 0.1f), 30, m >= 10 ? new Color(1f, 0.95f, 0.6f) : Color.white);
                text.font = GameText.ShopFont;
                text.alignment = TextAnchor.MiddleCenter;
                text.text = m >= 10 ? GameText.Get("roulette.jackpotLabel") : "×" + m;
            }
        }
    }
}
