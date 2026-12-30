using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The spinning wheel in the shop's gambling corner (v0.25). Three bet buttons under it ($5, $10, $25): press
    // one and the wheel spins, slows down and stops with a slice under the pointer at the top. A slice pays the
    // bet times its number (lose, ×2, ×5, ×10 jackpot); the slices are not equally likely
    // (SliceWeight), expected back is about 61 % of the bet.
    // The host draws the slice and pays when the wheel stops; every peer turns the same wheel from the replicated
    // start angle and result. One spin at a time.
    // Wheel face: 24 slices built in the editor (ElecMoleCasino) from this script's own angles and multipliers (slice i
    // centred at i * 15 degrees about the wheel's local Z, from +Y towards +X), the raised letters too, so the
    // picture and the payout always agree. The show (2026-12-22 우성: "퀄리티 높여봐"): the wheel slows down until a
    // pin leans on the pointer and is pushed back into its slice, that slice lights up, the bulbs run round with the
    // wheel, and a jackpot sets off a light show with a fanfare.
    public sealed class RouletteWheel : Interactable, IShopPayout
    {
        public const int Slices = 24;
        public const float SliceAngle = 360f / Slices;
        public const float SpinSeconds = 6.6f, LingerSeconds = 2.5f, JackpotSeconds = 6f;
        private const float SettleSeconds = 0.9f;   // the end of the spin: a pin leans on the pointer, the wheel rocks back
        private const float LeanAngle = 5.6f;       // how far past the slice's centre it leans (its pin is at 7.5)
        private const float BendFrom = 0.72f;       // from this share of the way to the next pin the pointer bends
        public static readonly int[] Bets = { 5, 10, 25 };
        // What each slice multiplies the bet by (0 loses). 18 lose, 4 double, 1 five times, 1 jackpot.
        public static readonly int[] Multiplier = { 10, 0, 0, 2, 0, 0, 0, 0, 0, 2, 0, 0, 5, 0, 0, 2, 0, 0, 0, 0, 0, 2, 0, 0 };

        // How likely one slice is, out of 1000 for the whole wheel: 18 x 45 lose, 4 x 36 double, 28 five times, 18 jackpot.
        private static int SliceWeight(int slice) => Multiplier[slice] switch { 0 => 45, 2 => 36, 5 => 28, _ => 18 };

        private static int Roll()
        {
            var r = Random.Range(0, 1000);
            for (var i = 0; i < Slices; i++)
            {
                if (r < SliceWeight(i)) return i;
                r -= SliceWeight(i);
            }
            return 1;   // a losing slice
        }

        public Transform Wheel;            // turns about its local Z
        public Transform Flap;             // the pointer's flap: kicks at every peg
        public Collider[] BetButtons;      // in Bets order
        public Transform[] ButtonCaps;     // pressed in a little, along their own axis
        public Renderer[] SliceFaces;      // by slice: the one it stops on lights up
        public Light Glow;                 // the bulbs' light on the machine
        public Renderer[] Bulbs;           // the ring of lamps: chase while spinning, flash on a win

        public readonly NetworkVariable<int> Spins = new(0);
        public readonly NetworkVariable<double> SpinAt = new(-100d);
        public readonly NetworkVariable<byte> Result = new(0);
        public readonly NetworkVariable<byte> Bet = new(0);
        public readonly NetworkVariable<float> StartAngle = new(0f);
        public readonly NetworkVariable<ulong> Spinner = new(ulong.MaxValue);

        private int paidSpin = -1, shownSpin = -1;
        private int aimedBet = -1, lastPeg;
        private float flapAngle, flapSpeed;
        private MaterialPropertyBlock block;
        private Vector3[] capHome;
        private Renderer[] capFaces;
        private Color[] capColors;
        private Color[][] sliceColors;
        private int litSlice = -1;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private float Age => IsSpawned ? (float)(NetTime - SpinAt.Value) : 100f;
        public bool Busy => Age < SpinSeconds + 0.1f;

        public static float SliceCentre(int slice) => slice * SliceAngle;

        // Where the wheel ends for a spin starting at `start` that lands on `slice` (five turns and the rest).
        public static float EndAngle(float start, int slice) => start + 360f * 5f + Mathf.Repeat(SliceCentre(slice) - start, 360f);

        public static float AngleAt(float start, int slice, float age)
        {
            var end = EndAngle(start, slice);
            if (age >= SpinSeconds) return end;
            var run = SpinSeconds - SettleSeconds;
            if (age <= run) return Mathf.Lerp(start, end + LeanAngle, 1f - Mathf.Pow(1f - Mathf.Clamp01(age / run), 2.8f));
            // pushed back by the pointer: rocks to rest in the middle of the slice
            var u = (age - run) / SettleSeconds;
            return end + LeanAngle * Mathf.Cos(u * Mathf.PI * 2.5f) * Mathf.Exp(-2.2f * u) * (1f - u);
        }

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            capHome = new Vector3[ButtonCaps != null ? ButtonCaps.Length : 0];
            capFaces = new Renderer[capHome.Length];
            capColors = new Color[capHome.Length];
            for (var i = 0; i < capHome.Length; i++)
            {
                if (ButtonCaps[i] == null) continue;
                capHome[i] = ButtonCaps[i].localPosition;
                capFaces[i] = ButtonCaps[i].GetComponentInChildren<Renderer>();
                capColors[i] = capFaces[i].sharedMaterial.GetColor(BaseColor);
            }
            sliceColors = new Color[SliceFaces != null ? SliceFaces.Length : 0][];
            for (var i = 0; i < sliceColors.Length; i++)
                sliceColors[i] = System.Array.ConvertAll(SliceFaces[i].sharedMaterials, m => m.GetColor(BaseColor));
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
            Result.Value = (byte)Roll();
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

        public void ServerSettle()
        {
            if (paidSpin == Spins.Value) return;
            paidSpin = Spins.Value;
            ShopFlow.ServerGiveMoney(Payout(Bet.Value, Result.Value));
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var age = Age;
            var slice = Result.Value;
            if (IsServer && age >= SpinSeconds) ServerSettle();
            if (shownSpin != Spins.Value && age >= SpinSeconds)
            {
                shownSpin = Spins.Value;
                if (age < SpinSeconds + 1f) Reveal(slice);
            }

            var spinning = age >= 0f && age < SpinSeconds;
            var angle = AngleAt(StartAngle.Value, slice, age);   // (it stays on the slice it stopped at, however long ago)
            if (Wheel != null) Wheel.localRotation = Quaternion.Euler(0f, 0f, angle);
            // a tick of the pointer at every pin it passes
            var peg = Mathf.FloorToInt((angle + SliceAngle / 2f) / SliceAngle);
            if (peg != lastPeg && spinning)
            {
                var speed = 1f - Mathf.Clamp01(age / SpinSeconds);
                ProtoAudio.PlayPitched(ProtoSound.Click, Flap != null ? Flap.position : transform.position, 0.12f + 0.2f * speed, 1.4f + 0.4f * speed);
            }
            lastPeg = peg;
            BendFlap(angle);
            Buttons(spinning);
            Lights(age, spinning, slice, angle);
        }

        // The pin coming up pushes the pointer aside; once it slips past, the pointer springs back and quivers.
        private void BendFlap(float angle)
        {
            if (Flap == null) return;
            var along = Mathf.Repeat(angle + SliceAngle / 2f, SliceAngle) / SliceAngle;   // 0 just past a pin, 1 at the next
            var push = Mathf.Clamp01((along - BendFrom) / (1f - BendFrom)) * 34f;
            var dt = Mathf.Min(Time.deltaTime, 0.034f);
            for (var i = 0; i < 4; i++)
            {
                flapSpeed += (-900f * flapAngle - 14f * flapSpeed) * dt / 4f;
                flapAngle += flapSpeed * dt / 4f;
            }
            if (push > flapAngle) { flapAngle = push; flapSpeed = 0f; }
            Flap.localRotation = Quaternion.Euler(0f, 0f, -flapAngle);
        }

        // The gems breathe while they wait for a bet; the pressed one stays down and bright while it spins.
        private void Buttons(bool spinning)
        {
            for (var i = 0; i < capHome.Length; i++)
            {
                if (ButtonCaps[i] == null) continue;
                var pressed = spinning && Bet.Value == i;
                var down = ButtonCaps[i].localRotation * Vector3.down * (pressed ? 0.014f : 0f);
                ButtonCaps[i].localPosition = Vector3.MoveTowards(ButtonCaps[i].localPosition, capHome[i] + down, Time.deltaTime * 0.2f);
                var light = pressed ? 3f : spinning ? 0.45f : 1.3f + 0.6f * Mathf.Sin(Time.time * 2.4f - i * 0.9f);
                CasinoShow.Tint(capFaces[i], 0, capColors[i] * light, block);
            }
        }

        private void Lights(float age, bool spinning, int slice, float angle)
        {
            var after = age - SpinSeconds;
            var pays = Multiplier[slice];
            var jackpot = pays >= 10 && after >= 0f && after < JackpotSeconds;
            var won = pays > 0 && after >= 0f && after < LingerSeconds;
            var mood = jackpot ? CasinoShow.Mood.Jackpot : won ? CasinoShow.Mood.Win : spinning ? CasinoShow.Mood.Play : CasinoShow.Mood.Idle;
            CasinoShow.Bulbs(Bulbs, mood, angle / 120f, after, block);
            CasinoShow.Glow(Glow, mood, after);
            // the slice under the pointer: pulses when it pays, a short dull blink when it does not
            var lit = pays > 0 ? after >= 0f && after < (jackpot ? JackpotSeconds : LingerSeconds) : after >= 0f && after < 0.9f;
            if (litSlice >= 0 && (!lit || litSlice != slice)) { LightSlice(litSlice, 0f); litSlice = -1; }
            if (!lit) return;
            litSlice = slice;
            LightSlice(slice, (pays > 0 ? 1f : 0.35f) * (0.5f + 0.5f * Mathf.Cos(after * (jackpot ? 26f : 16f))));
        }

        private void LightSlice(int slice, float glow)
        {
            if (slice >= sliceColors.Length) return;
            for (var s = 0; s < sliceColors[slice].Length; s++)
            {
                var c = sliceColors[slice][s];
                CasinoShow.Tint(SliceFaces[slice], s, glow <= 0f ? c : c * (1f + 1.7f * glow) + new Color(0.09f, 0.08f, 0.04f, 0f) * glow, block);
            }
        }

        private void Reveal(int slice)
        {
            var pay = Payout(Bet.Value, slice);
            var at = transform.TransformPoint(new Vector3(0f, 1.25f, 0.4f));   // rises over the hub, clear of the winning slice
            if (pay > 0)
            {
                var jackpot = Multiplier[slice] >= 10;
                ProtoAudio.PlayPitched(jackpot ? ProtoSound.TransmitterFull : ProtoSound.Charge, at, 0.7f, jackpot ? 1.2f : 1.5f);
                if (jackpot) StartCoroutine(CasinoShow.Fanfare(at));
                ShopPopup.Show(at, GameText.Format(jackpot ? "roulette.jackpot" : "roulette.win", pay, Multiplier[slice]), jackpot ? new Color(1f, 0.75f, 0.1f) : new Color(0.5f, 1f, 0.6f));
            }
            else
            {
                ProtoAudio.PlayPitched(ProtoSound.Buzz, at, 0.4f, 0.9f);
                ShopPopup.Show(at, GameText.Get("gacha.nothing"), new Color(0.6f, 0.6f, 0.6f));
            }
        }
    }
}
