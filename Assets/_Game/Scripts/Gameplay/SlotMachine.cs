using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum SlotSymbol : byte { Cherry, Bar, Bell, Battery, Seven, Bolt }

    // A 777 slot machine in the shop's gambling corner (v0.25). Left-click pays Price and pulls the lever: three
    // reels spin and stop one after another, left to right. Three of a kind pays (7-7-7 the most, then the
    // lightning bolt, bell, battery, bar, cherry); two cherries anywhere pay double, one cherry gives the coin back.
    // Expected back is about 61 % of the price (WinKept). The host draws the three stops and pays when the
    // last reel stops; every peer spins the same reels.
    // The show: the lever is hauled down and springs back, each reel lands with a bounce, two alike make the bulbs hold
    // their breath for the third, a win blinks the pay line's arrows and lights the reels, 7-7-7 sets off the big show.
    // Reel strips (ReelStrip) match tools/blender/make_machines.py: stop k faces the window when the reel is turned
    // k * 18 degrees about its local X (+ turns the next symbol down into the window).
    public sealed class SlotMachine : Interactable, IShopPayout
    {
        public const int Price = 3;
        public const int Stops = 20;
        private const float WinKept = 0.65f;   // this share of the paying draws stands, the rest are drawn again as a loss
        public const float StopAngle = 360f / Stops;
        public const float LeverSeconds = 0.5f;
        public const float FirstStop = 1.4f, StopGap = 0.55f, LingerSeconds = 2.2f, JackpotSeconds = 7f;
        public static float SpinSeconds => FirstStop + StopGap * 2f;

        // The 20 symbols round each reel (all three reels alike): 5 cherries, 5 bars, 3 bells, 4 batteries,
        // 2 bolts, one 7.
        public static readonly SlotSymbol[] ReelStrip =
        {
            SlotSymbol.Cherry, SlotSymbol.Bar, SlotSymbol.Bell, SlotSymbol.Battery, SlotSymbol.Seven,
            SlotSymbol.Cherry, SlotSymbol.Bolt, SlotSymbol.Battery, SlotSymbol.Bar, SlotSymbol.Cherry,
            SlotSymbol.Bell, SlotSymbol.Battery, SlotSymbol.Bar, SlotSymbol.Cherry, SlotSymbol.Bolt,
            SlotSymbol.Battery, SlotSymbol.Bell, SlotSymbol.Bar, SlotSymbol.Cherry, SlotSymbol.Bar,
        };

        public Transform[] Reels;      // left to right, turning about their local X
        public Transform Lever;        // pivot: pulled down about local X
        public Renderer[] Bulbs;       // the marquee lamps
        public Renderer[] Arrows;      // at the two ends of the pay line
        public Light Glow;

        public readonly NetworkVariable<int> Pulls = new(0);
        public readonly NetworkVariable<double> PullAt = new(-100d);
        public readonly NetworkVariable<int> Result = new(0);       // three stops, 5 bits each
        public readonly NetworkVariable<int> Previous = new(0);     // where the reels stood before this pull
        public readonly NetworkVariable<ulong> Puller = new(ulong.MaxValue);

        private int paidPull = -1, shownPull = -1, startedPull = -1, clunks;
        private MaterialPropertyBlock block;
        private Renderer[] drums;
        private int drumSlot = -1;
        private Color drumColor;

        private float Age => IsSpawned ? (float)(NetTime - PullAt.Value) : 100f;
        public bool Busy => Age < SpinSeconds + 0.2f;

        public static int StopOf(int packed, int reel) => (packed >> (reel * 5)) & 31;

        // What a line of three pays (in dollars, for one Price).
        public static int Payout(SlotSymbol a, SlotSymbol b, SlotSymbol c)
        {
            if (a == b && b == c)
                return a switch
                {
                    SlotSymbol.Seven => Price * 100,
                    SlotSymbol.Bolt => Price * 25,
                    SlotSymbol.Bell => Price * 10,
                    SlotSymbol.Battery => Price * 6,
                    SlotSymbol.Cherry => Price * 4,
                    _ => Price * 3,   // bar
                };
            var cherries = (a == SlotSymbol.Cherry ? 1 : 0) + (b == SlotSymbol.Cherry ? 1 : 0) + (c == SlotSymbol.Cherry ? 1 : 0);
            return cherries == 2 ? Price * 2 : cherries == 1 ? Price : 0;
        }

        public static int Payout(int packed) => Payout(ReelStrip[StopOf(packed, 0)], ReelStrip[StopOf(packed, 1)], ReelStrip[StopOf(packed, 2)]);

        private static int Draw() => Random.Range(0, Stops) | (Random.Range(0, Stops) << 5) | (Random.Range(0, Stops) << 10);

        private static int Roll()
        {
            var packed = Draw();
            if (Payout(packed) == 0 || Random.value < WinKept) return packed;
            while (Payout(packed) > 0) packed = Draw();
            return packed;
        }

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            drums = System.Array.ConvertAll(Reels, r => r.GetComponentInChildren<Renderer>());
            drumSlot = CasinoShow.SlotOf(drums[0], "ShopIvory");
            if (drumSlot >= 0) drumColor = CasinoShow.BaseOf(drums[0].sharedMaterials[drumSlot]);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) { PullAt.Value = -100d; Pulls.Value = 0; }
            paidPull = shownPull = startedPull = Pulls.Value;
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (Busy) { prompt = GameText.Get("slot.busy"); return InteractKind.None; }
            prompt = GameText.Format("slot.pull", Price);
            return InteractKind.Press;
        }

        public override string HoverInfo(PlayerInteractor who) => GameText.Get("slot.name") + "\n" + GameText.Format("slot.hover", Price * 100);

        public override void ServerUse(PlayerInteractor who)
        {
            if (Busy || !ShopFlow.ServerCanUse(who) || !ServerInRange(who)) return;
            if (!ShopFlow.ServerPay(Price)) { NoMoneyRpc(who.OwnerClientId); return; }
            Previous.Value = Result.Value;
            Result.Value = Roll();
            Puller.Value = who.OwnerClientId;
            PullAt.Value = NetTime;
            Pulls.Value++;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NoMoneyRpc(ulong client)
        {
            if (NetworkManager.LocalClientId != client) return;
            ProtoAudio.PlayPitched(ProtoSound.Buzz, transform.position + Vector3.up, 0.5f, 0.8f);
            ShopPopup.Show(transform.position + Vector3.up * 2.2f + transform.forward * 0.3f, GameText.Get("store.noMoney"), new Color(1f, 0.4f, 0.35f));
        }

        // Reel `reel`'s angle `age` seconds after the pull: fast, then settling onto its stop.
        private float ReelAngle(int reel, float age)
        {
            var from = StopOf(Previous.Value, reel) * StopAngle;
            var to = StopOf(Result.Value, reel) * StopAngle;
            var end = from + 360f * (3 + reel) + Mathf.Repeat(to - from, 360f);
            var stopAt = FirstStop + StopGap * reel;
            var start = LeverSeconds * 0.6f;
            if (age <= start) return from;
            var t = Mathf.Clamp01((age - start) / (stopAt - start));
            // flung round at once, still rolling when it is caught: it bounces on its stop
            if (t < 1f) return Mathf.Lerp(from, end, 1f - Mathf.Pow(1f - t, 1.6f));
            var after = age - stopAt;
            return end + 7f * Mathf.Exp(-9f * after) * Mathf.Sin(after * 30f);
        }

        public void ServerSettle()
        {
            if (paidPull == Pulls.Value) return;
            paidPull = Pulls.Value;
            ShopFlow.ServerGiveMoney(Payout(Result.Value));
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var age = Age;
            var result = Result.Value;
            if (IsServer && age >= SpinSeconds) ServerSettle();
            if (startedPull != Pulls.Value && age >= 0f && age < SpinSeconds)
            {
                startedPull = Pulls.Value;
                clunks = 0;
                ProtoAudio.PlayPitched(ProtoSound.Clunk, transform.position + Vector3.up * 1.2f, 0.5f, 0.9f);
                ProtoAudio.PlayPitched(ProtoSound.Rumble, transform.position + Vector3.up * 1.2f, 0.3f, 2f);
            }
            // a clunk as each reel stops
            for (var r = clunks; r < 3 && age < SpinSeconds + 0.5f; r++)
            {
                if (age < FirstStop + StopGap * r) break;
                clunks = r + 1;
                ProtoAudio.PlayPitched(ProtoSound.DoorThud, Reels != null && r < Reels.Length && Reels[r] != null ? Reels[r].position : transform.position, 0.4f, 1.6f);
            }
            if (shownPull != Pulls.Value && age >= SpinSeconds)
            {
                shownPull = Pulls.Value;
                if (age < SpinSeconds + 1f) Reveal(result);
            }

            var settled = age >= 100f;
            if (Reels != null)
                for (var r = 0; r < Reels.Length && r < 3; r++)
                    if (Reels[r] != null) Reels[r].localRotation = Quaternion.Euler(settled ? StopOf(result, r) * StopAngle : ReelAngle(r, age), 0f, 0f);
            if (Lever != null)
            {
                // hauled down against its spring, let go, a quiver at the top
                var down = LeverSeconds * 0.6f;
                var pull = age < 0f || age > 2f ? 0f
                    : age < down ? Mathf.SmoothStep(0f, 1f, age / down)
                    : Mathf.Exp(-9f * (age - down)) * Mathf.Cos((age - down) * 16f);
                Lever.localRotation = Quaternion.Euler(70f * pull, 0f, 0f);
            }
            LightBulbs(age, Payout(result));
        }

        private void LightBulbs(float age, int pay)
        {
            var after = age - SpinSeconds;
            var a = ReelStrip[StopOf(Result.Value, 0)];
            var tense = age >= FirstStop + StopGap && after < 0f && a == ReelStrip[StopOf(Result.Value, 1)];
            var sevens = pay >= Price * 100;
            var won = pay > 0 && after >= 0f && after < (sevens ? JackpotSeconds : LingerSeconds);
            var mood = won ? sevens ? CasinoShow.Mood.Jackpot : CasinoShow.Mood.Win
                : tense ? CasinoShow.Mood.Tense : age >= 0f && after < 0f ? CasinoShow.Mood.Play : CasinoShow.Mood.Idle;
            CasinoShow.Bulbs(Bulbs, mood, Time.time * 1.8f, after, block);
            CasinoShow.Glow(Glow, mood, after, 0.5f);
            var blink = won && Mathf.Repeat(after * 5f, 1f) < 0.5f;
            if (Arrows != null)
                foreach (var arrow in Arrows)
                    CasinoShow.Tint(arrow, 0, blink ? new Color(2.4f, 0.5f, 0.3f) : new Color(0.62f, 0.05f, 0.05f), block);
            if (drumSlot < 0) return;
            foreach (var drum in drums) CasinoShow.Tint(drum, drumSlot, blink ? new Color(1.5f, 1.25f, 0.7f) : drumColor, block);
        }

        private void Reveal(int result)
        {
            var pay = Payout(result);
            var at = transform.TransformPoint(new Vector3(0f, 1.45f, 0.36f));
            var sevens = ReelStrip[StopOf(result, 0)] == SlotSymbol.Seven && pay >= Price * 100;
            if (pay > 0)
            {
                ProtoAudio.PlayPitched(pay >= Price * 10 ? ProtoSound.TransmitterFull : ProtoSound.Charge, at, 0.7f, sevens ? 1.1f : 1.5f);
                if (pay >= Price * 10) ProtoAudio.PlayPitched(ProtoSound.Alarm, at, 0.35f, 1.6f);
                StartCoroutine(sevens ? CasinoShow.Fanfare(at) : CasinoShow.Coins(transform.TransformPoint(new Vector3(0f, 0.25f, 0.35f)), Mathf.Min(16, 2 + pay / Price)));
                ShopPopup.Show(at, GameText.Format(sevens ? "slot.jackpot" : "slot.win", pay), sevens ? new Color(1f, 0.75f, 0.1f) : new Color(0.5f, 1f, 0.6f));
            }
            else
            {
                ProtoAudio.PlayPitched(ProtoSound.Buzz, at, 0.35f, 0.9f);
                ShopPopup.Show(at, GameText.Get("gacha.nothing"), new Color(0.6f, 0.6f, 0.6f));
            }
        }
    }
}
