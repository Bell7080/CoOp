using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CoOpHorror.UI
{
    // Runtime-built HUD for the ElecMole stage prototype. Reads replicated state only.
    // Only numbers and colour (2026-12-09 응태): top-right health (red) and stamina (green) as seven-segment
    // odometers, left the nose's energy tank as a yellow battery with a thermometer scale beside it, bottom-left
    // the power this stage still needs (it ticks up, digit by digit, whenever anyone feeds the transmitter).
    // No explanations on screen: the controls list lives behind Esc (CombatHud). Centre: key prompt, skill-check
    // ring, stage banners. Getting hit makes the health readout jump, shake and roll down.
    public sealed class PrototypeHud : MonoBehaviour
    {
        private const float MapBannerTime = 7f;
        private const float RingSize = 150f;
        private const float BatteryHeight = 270f, BatteryWidth = 40f, BatteryPad = 4f;
        private const int Cells = 10;

        public static bool Visible { get; private set; }

        private Canvas canvas;
        private Text promptText, warningText, bannerText, reviveText, radioText;
        private GameObject ring;
        private Image ringBack, zone, great, needle;
        private Text skillText;
        private RectTransform promptRect;
        private CanvasGroup promptGroup;
        private string shownPrompt = string.Empty;
        private Sprite ringSprite;

        // health / stamina (top-right)
        private RectTransform healthGroup, staminaGroup;
        private RollingNumber healthNumber, staminaNumber;
        private Text healthMax, staminaMax;
        private Image[] healthIcon, staminaIcon, healthCells, staminaCells;
        private float healthShown = -1f, hurt, hurtAge, lastHp = -1f;
        private Vector2 healthHome;

        // energy tank (left)
        private Image batteryFill, batteryCap, markerLine;
        private Image[] batteryFrame;
        private RectTransform markerRect;
        private Text markerNumber;
        private float tankShown;

        // stage power (bottom-left)
        private RectTransform stageGroup;
        private RollingNumber stageNumber;
        private Text stageGoal;
        private int stageTicked = -1;
        private float stageRolled, stagePop, nextStageTick;
        private bool stageTickHigh;

        private static readonly Vector2 Center = new(0.5f, 0.5f);
        private static readonly Vector2 Top = new(0.5f, 1f);
        private static readonly Vector2 TopRight = new(1f, 1f);
        private static readonly Vector2 Left = new(0f, 0.5f);
        private static readonly Vector2 BottomLeft = new(0f, 0f);
        private static readonly Color TextColor = new(0.86f, 0.97f, 0.95f);
        private static readonly Color Electric = new(0.35f, 0.95f, 1f);
        public static readonly Color HealthRed = new(1f, 0.24f, 0.2f);
        public static readonly Color StaminaGreen = new(0.42f, 1f, 0.38f);
        public static readonly Color TankYellow = new(1f, 0.82f, 0.16f);
        private static readonly Color StageColor = new(0.62f, 0.95f, 1f);
        private static readonly Color CellOff = new(1f, 1f, 1f, 0.08f);

        private void Awake()
        {
            var go = new GameObject("PrototypeHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -2; // under the room panel; no raycaster so it never blocks clicks
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.matchWidthOrHeight = 0.5f;
            ringSprite = MakeRingSprite(128, 0.74f, 0.98f);

            BuildVitals();
            BuildBattery();
            BuildStagePower();

            radioText = MakeText("RadioText", 12, TextAnchor.UpperCenter, Top, new Vector2(0, -22), new Vector2(1000, 50), new Vector2(0.5f, 1));
            radioText.color = new Color(1f, 0.82f, 0.4f, 0.85f);

            // Centre.
            promptText = MakeText("Prompt", 21, TextAnchor.UpperCenter, Center, new Vector2(0, -44), new Vector2(1000, 70), Center);
            promptRect = promptText.rectTransform;
            // Bare, chunky key prompt: [ LEFT MOUSE ] (no plate, no description). Fades in and out.
            promptText.fontSize = 24;
            promptText.fontStyle = FontStyle.Bold;
            promptGroup = promptText.gameObject.AddComponent<CanvasGroup>();
            promptGroup.alpha = 0f;
            warningText = MakeText("MonsterWarning", 24, TextAnchor.MiddleCenter, Center, new Vector2(0, 160), new Vector2(900, 40), Center);
            warningText.color = new Color(1f, 0.3f, 0.25f);
            warningText.text = GameText.Get("proto.monsterNear");
            bannerText = MakeText("Banner", 34, TextAnchor.MiddleCenter, Center, new Vector2(0, 110), new Vector2(1300, 60), Center);
            reviveText = MakeText("Revive", 20, TextAnchor.UpperCenter, Center, new Vector2(0, -175), new Vector2(900, 60), Center);
            reviveText.color = Electric;

            // Skill check ring.
            ring = new GameObject("SkillCheck", typeof(RectTransform));
            var ringRect = Place(ring, canvas.transform, Center, Vector2.zero, new Vector2(RingSize, RingSize));
            ringRect.pivot = Center;
            ringBack = MakeRingImage("Back", ring.transform, new Color(1f, 1f, 1f, 0.28f), false);
            zone = MakeRingImage("Zone", ring.transform, new Color(0.92f, 0.98f, 1f, 0.95f), true);
            great = MakeRingImage("Great", ring.transform, new Color(1f, 0.85f, 0.2f, 1f), true);
            var needleGo = new GameObject("Needle", typeof(RectTransform), typeof(Image));
            var needleRect = Place(needleGo, ring.transform, Center, Vector2.zero, new Vector2(4, RingSize / 2f + 4));
            needleRect.pivot = new Vector2(0.5f, 0f);
            needle = needleGo.GetComponent<Image>();
            needle.color = new Color(1f, 0.25f, 0.2f);
            needle.raycastTarget = false;
            skillText = MakeText("SkillResult", 22, TextAnchor.MiddleCenter, Center, new Vector2(0, RingSize / 2f + 22), new Vector2(400, 30), Center);
            ring.SetActive(false);

            canvas.enabled = false;
        }

        // ---------- layout ----------

        // [+] 087 /100 over a row of cells; [bolt] 100 /100 under it. Anchored top-right.
        private void BuildVitals()
        {
            healthHome = new Vector2(-30f, -24f);
            healthGroup = Group("Health", TopRight, healthHome, new Vector2(250, 74), TopRight);
            healthIcon = CrossIcon(healthGroup, new Vector2(4, -6), 30f);
            healthNumber = new RollingNumber(healthGroup, "HealthNumber", 3, 44, new Vector2(0, 1), new Vector2(48, 0), new Vector2(0, 1));
            healthMax = MakeText("HealthMax", 24, TextAnchor.LowerLeft, new Vector2(0, 1), new Vector2(54 + healthNumber.Width, -healthNumber.Height + 4), new Vector2(80, 24), new Vector2(0, 0), healthGroup);
            healthMax.text = "/" + PlayerHealth.MaxHealth;
            healthCells = CellRow(healthGroup, new Vector2(4, -healthNumber.Height - 6), 232f, 8f);

            staminaGroup = Group("Stamina", TopRight, new Vector2(-30f, -24f - 82f), new Vector2(250, 56), TopRight);
            staminaIcon = BoltIcon(staminaGroup, new Vector2(8, -4), 24f);
            staminaNumber = new RollingNumber(staminaGroup, "StaminaNumber", 3, 32, new Vector2(0, 1), new Vector2(48, 0), new Vector2(0, 1));
            staminaMax = MakeText("StaminaMax", 24, TextAnchor.LowerLeft, new Vector2(0, 1), new Vector2(54 + staminaNumber.Width, -staminaNumber.Height + 3), new Vector2(80, 24), new Vector2(0, 0), staminaGroup);
            staminaMax.text = "/100";
            staminaCells = CellRow(staminaGroup, new Vector2(4, -staminaNumber.Height - 5), 232f, 5f);
            healthNumber.Color = HealthRed;
            staminaNumber.Color = StaminaGreen;
            healthMax.color = Dim(HealthRed, 0.7f);
            staminaMax.color = Dim(StaminaGreen, 0.7f);
        }

        // A battery standing on the left edge, its fill rising with the tank, a thermometer scale beside it and
        // a marker with the current watts that climbs with the fill.
        private void BuildBattery()
        {
            var body = Group("Battery", Left, new Vector2(34, 30), new Vector2(BatteryWidth, BatteryHeight), new Vector2(0, 0.5f));
            MakeImage("Back", body, new Color(0f, 0f, 0f, 0.55f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, stretch: true);
            batteryFill = MakeImage("Fill", body, TankYellow, new Vector2(0.5f, 0f), new Vector2(0, BatteryPad), new Vector2(BatteryWidth - BatteryPad * 2, 0), new Vector2(0.5f, 0f));
            // the cells inside the battery: a dark line every 50 W
            for (var i = 1; i < Cells; i++)
                MakeImage("Seam" + i, body, new Color(0f, 0f, 0f, 0.55f), new Vector2(0.5f, 0f),
                    new Vector2(0, BatteryPad + (BatteryHeight - BatteryPad * 2) * i / Cells), new Vector2(BatteryWidth - BatteryPad * 2, 2), new Vector2(0.5f, 0.5f));
            batteryFrame = Frame(body, Dim(TankYellow, 0.75f), 2f);
            batteryCap = MakeImage("Cap", body, Dim(TankYellow, 0.75f), new Vector2(0.5f, 1f), new Vector2(0, 2), new Vector2(BatteryWidth * 0.45f, 8), new Vector2(0.5f, 0f));

            // thermometer scale: a tick every 50 W, longer every 100 W; only the ends are labelled
            var scaleX = BatteryWidth + 6f;
            var inner = BatteryHeight - BatteryPad * 2;
            for (var i = 0; i <= Cells; i++)
            {
                var major = i % 2 == 0;
                MakeImage("Tick" + i, body, Dim(TankYellow, major ? 0.6f : 0.35f), new Vector2(0f, 0f),
                    new Vector2(scaleX, BatteryPad + inner * i / Cells), new Vector2(major ? 12 : 6, 2), new Vector2(0f, 0.5f));
            }
            foreach (var end in new[] { Cells }) // the top (the cap); the marker shows the rest
            {
                var label = MakeNumberText("Scale" + end, 12, new Vector2(0f, 0f), new Vector2(scaleX + 16, BatteryPad + inner * end / Cells), new Vector2(0f, 0.5f), body);
                label.text = Mathf.RoundToInt(PlayerNose.TankCapacity * end / Cells).ToString();
                label.color = Dim(TankYellow, 0.4f);
            }

            var marker = new GameObject("Marker", typeof(RectTransform));
            markerRect = Place(marker, body, new Vector2(0f, 0f), new Vector2(BatteryWidth + 2, BatteryPad), new Vector2(120, 30));
            markerRect.pivot = new Vector2(0f, 0.5f);
            markerLine = MakeImage("Line", markerRect, TankYellow, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(20, 4), new Vector2(0f, 0.5f));
            markerNumber = MakeNumberText("Watts", 22, new Vector2(0f, 0.5f), new Vector2(24, 0), new Vector2(0f, 0.5f), markerRect);
            markerNumber.color = TankYellow;
        }

        // Bottom-left: what the transmitter holds / what this stage needs.
        private void BuildStagePower()
        {
            stageGroup = Group("StagePower", BottomLeft, new Vector2(30, 30), new Vector2(300, 48), BottomLeft);
            stageNumber = new RollingNumber(stageGroup, "Stored", 4, 34, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0));
            stageNumber.Color = StageColor;
            stageGoal = MakeText("Goal", 24, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(stageNumber.Width + 8, 2), new Vector2(160, 30), new Vector2(0, 0), stageGroup);
            stageGoal.color = Dim(StageColor, 0.6f);
        }

        private void OnDestroy() => Visible = false;

        private void Update()
        {
            var me = PlayerInteractor.Local;
            HudCanvas.Follow(canvas);
            canvas.enabled = me != null && me.IsSpawned;
            Visible = canvas.enabled;
            if (!canvas.enabled) return;

            var health = PlayerHealth.Local;
            UpdateVitals(health, FirstPersonController.Local);
            UpdateBattery(me.GetComponent<PlayerNose>());
            UpdateStagePower();
            UpdateObjective(health);
            UpdateSkillCheck(me.Check);
            UpdateRadio(me);

            var wanted = FirstPersonController.CursorCaptured && !FirstPersonController.ViewLocked ? KeyPrompt(me) : string.Empty;
            if (!string.IsNullOrEmpty(wanted)) shownPrompt = wanted;    // keep the last text while fading out
            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, string.IsNullOrEmpty(wanted) ? 0f : 1f, Time.deltaTime * (string.IsNullOrEmpty(wanted) ? 6f : 10f));
            promptText.text = promptGroup.alpha > 0f ? shownPrompt : string.Empty;
            promptText.color = me.HoldingUse ? new Color(1f, 0.85f, 0.35f) : TextColor;
            promptRect.anchoredPosition = new Vector2(0, ring.activeSelf ? -RingSize / 2f - 30f : -44f);

            var dead = health != null && health.IsDead.Value;
            reviveText.enabled = dead;
            if (dead)
            {
                var watching = FirstPersonController.SpectatingClient;
                var spectate = watching.HasValue ? GameText.Format("proto.spectating", watching.Value) : GameText.Get("proto.spectatingNobody");
                reviveText.text = spectate + "\n" + GameText.Format("proto.reviveProgress", health.RevivePercent);
            }
            warningText.enabled = false; // no "monster near" text: you hear it
        }

        // Health rolls toward its value; a hit makes the whole readout jump, flash and shake (hurt decays).
        private void UpdateVitals(PlayerHealth health, FirstPersonController motor)
        {
            var hp = health != null && health.IsSpawned ? health.Health.Value : 0;
            if (lastHp >= 0f && hp < lastHp)
            {
                hurt = Mathf.Clamp01(Mathf.Max(hurt, 0.55f + (lastHp - hp) / 40f));
                hurtAge = 0f;
            }
            lastHp = hp;
            if (healthShown < 0f) healthShown = hp;
            healthShown = Mathf.MoveTowards(healthShown, hp, Time.deltaTime * (hp < healthShown ? 38f : 60f));
            healthNumber.Show(healthShown);

            hurtAge += Time.deltaTime;
            hurt = Mathf.MoveTowards(hurt, 0f, Time.deltaTime * 1.1f);
            var low = hp > 0 && hp <= 30;
            var beat = low ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 7.5f)), 8f) : 0f; // low health: a heartbeat
            var throb = hurt * (0.55f + 0.45f * Mathf.Sin(hurtAge * 26f));
            healthGroup.localScale = Vector3.one * (1f + 0.42f * throb + 0.06f * beat);
            healthGroup.anchoredPosition = healthHome + Random.insideUnitCircle * (18f * hurt * hurt);
            healthGroup.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(hurtAge * 31f) * 6f * hurt);
            var flash = hurt > 0.05f && Mathf.Repeat(hurtAge * 12f, 1f) < 0.5f ? hurt : 0f;
            var red = Color.Lerp(HealthRed, Color.white, flash * 0.8f);
            healthNumber.Color = red;
            healthMax.color = Dim(red, 0.7f);
            foreach (var part in healthIcon) part.color = red;
            Fill(healthCells, healthShown / PlayerHealth.MaxHealth, red);

            var stamina = motor != null ? motor.Stamina : 1f;
            var tired = motor != null && motor.Exhausted;
            var green = tired ? Color.Lerp(StaminaGreen, new Color(1f, 0.5f, 0.2f), 0.6f + 0.4f * Mathf.PingPong(Time.time * 3f, 1f)) : StaminaGreen;
            staminaNumber.Color = green;
            staminaNumber.Show(stamina * 100f);
            staminaMax.color = Dim(green, 0.7f);
            foreach (var part in staminaIcon) part.color = green;
            Fill(staminaCells, stamina, green);
        }

        private void UpdateBattery(PlayerNose tank)
        {
            var energy = tank != null && tank.IsSpawned ? tank.Energy.Value : 0f;
            tankShown = Mathf.Lerp(tankShown, energy, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            if (Mathf.Abs(tankShown - energy) < 0.5f) tankShown = energy;
            var fraction = Mathf.Clamp01(tankShown / PlayerNose.TankCapacity);
            var inner = BatteryHeight - BatteryPad * 2;
            batteryFill.rectTransform.sizeDelta = new Vector2(BatteryWidth - BatteryPad * 2, inner * fraction);
            var flow = tank != null && tank.IsSpawned ? tank.Flow.Value : PlayerNose.FlowNone;
            var full = tank != null && tank.IsFull;
            var color = full ? Color.Lerp(TankYellow, Color.white, 0.25f + 0.25f * Mathf.PingPong(Time.time * 3f, 1f))
                : flow != PlayerNose.FlowNone ? Color.Lerp(TankYellow, Color.white, Mathf.PingPong(Time.time * 4f, 0.45f))
                : TankYellow;
            batteryFill.color = color;
            markerRect.anchoredPosition = new Vector2(BatteryWidth + 2, BatteryPad + inner * fraction);
            markerLine.color = color;
            markerNumber.color = color;
            markerNumber.text = Mathf.RoundToInt(tankShown).ToString();
            var frame = full ? color : Dim(TankYellow, 0.75f);
            foreach (var side in batteryFrame) side.color = frame;
            batteryCap.color = frame;
        }

        // The transmitter's stored power. Rises in small digital ticks (a blip and a pop each), rolling the digits;
        // falls by rolling straight down.
        private void UpdateStagePower()
        {
            var tx = Transmitter.Instance;
            var on = tx != null && tx.IsSpawned;
            stageGroup.gameObject.SetActive(on);
            if (!on) { stageTicked = -1; return; }
            var target = tx.StoredWatts;
            if (stageTicked < 0) { stageTicked = target; stageRolled = target; }
            if (target < stageTicked) stageTicked = target;
            else if (target > stageTicked && Time.time >= nextStageTick)
            {
                stageTicked += Mathf.Clamp(Mathf.CeilToInt((target - stageTicked) * 0.25f), 1, 250);
                nextStageTick = Time.time + 0.08f;
                stagePop = 1f;
                stageTickHigh = !stageTickHigh;
                var cam = Camera.main;
                if (cam != null) ProtoAudio.PlayPitched(ProtoSound.Pop, cam.transform.position, 0.14f, stageTickHigh ? 1.55f : 1.3f);
            }
            stageRolled = Mathf.Lerp(stageRolled, stageTicked, 1f - Mathf.Exp(-Time.deltaTime * 16f));
            if (Mathf.Abs(stageRolled - stageTicked) < 0.02f) stageRolled = stageTicked;
            stagePop = Mathf.MoveTowards(stagePop, 0f, Time.deltaTime * 7f);
            stageGroup.localScale = Vector3.one * (1f + 0.12f * stagePop);
            var done = tx.IsFull;
            var baseColor = done ? new Color(0.45f, 1f, 0.6f) : StageColor;
            stageNumber.Color = Color.Lerp(baseColor, Color.white, stagePop * 0.7f);
            stageNumber.Show(stageRolled);
            stageGoal.text = "/" + tx.RequiredWatts + "W";
            stageGoal.color = Dim(baseColor, 0.6f);
        }

        private void UpdateObjective(PlayerHealth health)
        {
            var stage = StageDirector.Instance;
            var transmitter = Transmitter.Instance;
            var phase = stage != null && stage.IsSpawned ? stage.Phase.Value : StagePhase.Exploring;
            var banner = string.Empty;
            var bannerColor = new Color(0.45f, 1f, 0.6f);

            switch (phase)
            {
                case StagePhase.Exploring:
                    if (transmitter != null && transmitter.IsSpawned && transmitter.Phase.Value != TransmitterPhase.Charging)
                    {
                        banner = GameText.Get("proto.settlingBanner");
                        bannerColor = Electric;
                    }
                    break;
                case StagePhase.Blackout:
                    banner = Mathf.PingPong(Time.unscaledTime, 1f) > 0.3f ? GameText.Get("proto.blackout") : string.Empty;
                    bannerColor = new Color(1f, 0.35f, 0.25f);
                    break;
                case StagePhase.Launching:
                    // the facility went dark with the transmitter: run back
                    if (!stage.InShip(PlayerInteractor.Local.transform.position))
                    {
                        banner = Mathf.PingPong(Time.unscaledTime, 1f) > 0.3f ? GameText.Format("proto.blackoutRun", Mathf.CeilToInt(stage.LaunchRemaining)) : string.Empty;
                        bannerColor = new Color(1f, 0.35f, 0.25f);
                    }
                    break;
                case StagePhase.Escaped:
                    var aboard = health != null && stage.IsAboard(health.OwnerClientId);
                    banner = aboard ? GameText.Format("proto.escaped", stage.Earned.Value) : GameText.Get("proto.leftBehind");
                    bannerColor = aboard ? new Color(0.45f, 1f, 0.6f) : new Color(1f, 0.35f, 0.25f);
                    break;
                case StagePhase.Defeat:
                    banner = GameText.Get("proto.defeat");
                    bannerColor = new Color(1f, 0.3f, 0.25f);
                    break;
            }
            // the new map's country and level, for a few seconds after it is built
            var map = CoOpHorror.Map.StageMap.Instance;
            if (string.IsNullOrEmpty(banner) && phase == StagePhase.Exploring && map != null && map.IsSpawned && map.Built != null)
            {
                var age = Time.time - map.BuiltAt;
                if (age < MapBannerTime)
                {
                    banner = map.DisplayName;
                    bannerColor = new Color(0.85f, 0.92f, 0.88f, Mathf.Clamp01((MapBannerTime - age) / 1.5f));
                }
            }
            bannerText.text = banner;
            bannerText.color = bannerColor;
        }

        private void UpdateSkillCheck(SkillCheck check)
        {
            var showResult = Time.time - check.LastResultTime < SkillCheck.ResultShowTime;
            ring.SetActive(check.Visible || showResult);
            skillText.enabled = ring.activeSelf;
            if (!ring.activeSelf) return;

            var running = check.Current == SkillCheck.State.Running;
            zone.enabled = great.enabled = check.Visible;
            zone.fillAmount = SkillCheck.ZoneWidth / 360f;
            great.fillAmount = SkillCheck.GreatWidth / 360f;
            zone.rectTransform.localEulerAngles = great.rectTransform.localEulerAngles = new Vector3(0f, 0f, -check.ZoneStart);
            needle.enabled = check.Visible;
            needle.rectTransform.localEulerAngles = new Vector3(0f, 0f, -(running ? check.NeedleAngle : 0f));
            ringBack.color = check.Current == SkillCheck.State.Warning && Mathf.PingPong(Time.time * 8f, 1f) > 0.5f
                ? new Color(1f, 0.9f, 0.3f, 0.6f) : new Color(1f, 1f, 1f, 0.28f);

            if (check.Visible) { skillText.text = GameText.Get("proto.skillPress"); skillText.color = TextColor; return; }
            switch (check.LastResult)
            {
                case SkillCheckResult.Great: skillText.text = GameText.Get("proto.skillGreat"); skillText.color = new Color(1f, 0.85f, 0.2f); break;
                case SkillCheckResult.Good: skillText.text = GameText.Get("proto.skillGood"); skillText.color = TextColor; break;
                default: skillText.text = GameText.Get("proto.skillMiss"); skillText.color = new Color(1f, 0.3f, 0.25f); break;
            }
        }


        // Who is on the radio: what I send, and what I would hear over the radio.
        private void UpdateRadio(PlayerInteractor me)
        {
            var mine = me.GetComponent<PlayerRadio>();
            var lines = new System.Text.StringBuilder();
            if (mine != null && mine.IsSpawned && mine.Mode.Value != RadioMode.Off)
                lines.AppendLine(GameText.Get(mine.Mode.Value == RadioMode.ShipMic ? "proto.radioMic" : "proto.radioWalkie"));
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.TryGetComponent<PlayerRadio>(out var radio) || radio == mine || !radio.IsSpawned) continue;
                if (radio.Mode.Value != RadioMode.Off && VoiceRouting.HearsOverRadio(mine, radio, radio.Mode.Value))
                    lines.AppendLine(GameText.Format(radio.Mode.Value == RadioMode.ShipMic ? "proto.radioHearMic" : "proto.radioHearWalkie", p.OwnerClientId));
            }
            radioText.text = lines.ToString();
        }

        // ---------- building blocks ----------

        private static Color Dim(Color c, float alpha) => new(c.r, c.g, c.b, c.a * alpha);

        // Lights the first fraction of the cells (the last one partly).
        private static void Fill(Image[] cells, float fraction, Color color)
        {
            var lit = Mathf.Clamp01(fraction) * cells.Length;
            for (var i = 0; i < cells.Length; i++)
            {
                var amount = Mathf.Clamp01(lit - i);
                cells[i].color = amount <= 0f ? CellOff : Color.Lerp(CellOff, color, 0.25f + 0.75f * amount);
            }
        }

        private Image[] CellRow(RectTransform parent, Vector2 position, float width, float height)
        {
            var cells = new Image[Cells];
            var step = width / Cells;
            for (var i = 0; i < Cells; i++)
                cells[i] = MakeImage("Cell" + i, parent, CellOff, new Vector2(0, 1), position + new Vector2(i * step, 0), new Vector2(step - 3f, height), new Vector2(0, 1));
            return cells;
        }

        // A medical plus made of two bars.
        private Image[] CrossIcon(RectTransform parent, Vector2 position, float size)
        {
            var bar = size * 0.32f;
            return new[]
            {
                MakeImage("CrossH", parent, HealthRed, new Vector2(0, 1), position + new Vector2(0, -(size - bar) / 2f), new Vector2(size, bar), new Vector2(0, 1)),
                MakeImage("CrossV", parent, HealthRed, new Vector2(0, 1), position + new Vector2((size - bar) / 2f, 0), new Vector2(bar, size), new Vector2(0, 1)),
            };
        }

        // A lightning bolt made of three slanted bars.
        private Image[] BoltIcon(RectTransform parent, Vector2 position, float size)
        {
            var w = size * 0.26f;
            var a = MakeImage("BoltA", parent, StaminaGreen, new Vector2(0, 1), position + new Vector2(size * 0.42f, -size * 0.25f), new Vector2(w, size * 0.6f), new Vector2(0.5f, 0.5f));
            a.rectTransform.localEulerAngles = new Vector3(0, 0, -25f);
            var b = MakeImage("BoltB", parent, StaminaGreen, new Vector2(0, 1), position + new Vector2(size * 0.4f, -size * 0.5f), new Vector2(size * 0.62f, w), new Vector2(0.5f, 0.5f));
            var c = MakeImage("BoltC", parent, StaminaGreen, new Vector2(0, 1), position + new Vector2(size * 0.38f, -size * 0.75f), new Vector2(w, size * 0.6f), new Vector2(0.5f, 0.5f));
            c.rectTransform.localEulerAngles = new Vector3(0, 0, -25f);
            return new[] { a, b, c };
        }

        // Four thin sides around `parent`.
        private Image[] Frame(RectTransform parent, Color color, float thickness)
        {
            Image Side(string name, Vector2 min, Vector2 max, Vector2 size)
            {
                var image = MakeImage(name, parent, color, Vector2.zero, Vector2.zero, size, new Vector2(0.5f, 0.5f));
                var rect = image.rectTransform;
                rect.anchorMin = min; rect.anchorMax = max;
                rect.pivot = new Vector2((min.x + max.x) / 2f, (min.y + max.y) / 2f);
                rect.anchoredPosition = Vector2.zero;
                return image;
            }
            return new[]
            {
                Side("FrameTop", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, thickness)),
                Side("FrameBottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, thickness)),
                Side("FrameLeft", new Vector2(0, 0), new Vector2(0, 1), new Vector2(thickness, 0)),
                Side("FrameRight", new Vector2(1, 0), new Vector2(1, 1), new Vector2(thickness, 0)),
            };
        }

        private RectTransform Group(string name, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var rect = Place(new GameObject(name, typeof(RectTransform)), canvas.transform, anchor, position, size);
            rect.pivot = pivot;
            return rect;
        }

        private Image MakeRingImage(string name, Transform parent, Color color, bool filled)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = Place(go, parent, Center, Vector2.zero, new Vector2(RingSize, RingSize));
            rect.pivot = Center;
            var image = go.GetComponent<Image>();
            image.sprite = ringSprite;
            image.color = color;
            image.raycastTarget = false;
            if (filled)
            {
                image.type = Image.Type.Filled;
                image.fillMethod = Image.FillMethod.Radial360;
                image.fillOrigin = (int)Image.Origin360.Top;
                image.fillClockwise = true;
            }
            return image;
        }

        private static Image MakeImage(string name, Transform parent, Color color, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot, bool stretch = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = Place(go, parent, anchor, position, size);
            rect.pivot = pivot;
            if (stretch) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text MakeText(string name, int size, TextAnchor alignment, Vector2 anchor, Vector2 position, Vector2 box, Vector2 pivot, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var rect = Place(go, parent != null ? parent : canvas.transform, anchor, position, box);
            rect.pivot = pivot;
            var text = go.GetComponent<Text>();
            text.font = GameText.UiFont;
            text.fontSize = GameText.PixelSize(size);
            text.alignment = alignment;
            text.color = TextColor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.75f);
            return text;
        }

        // Seven-segment digits (DSEG7) for plain numbers.
        private Text MakeNumberText(string name, int size, Vector2 anchor, Vector2 position, Vector2 pivot, Transform parent)
        {
            var text = MakeText(name, size, TextAnchor.MiddleLeft, anchor, position, new Vector2(120, size + 8), pivot, parent);
            if (GameText.NumberFont != null) text.font = GameText.NumberFont;
            text.fontSize = size;
            return text;
        }

        // Only the key, no explanation: [ LEFT MOUSE ], [ HOLD LEFT MOUSE ], [ HOLD E ].
        private static string KeyPrompt(PlayerInteractor me)
        {
            var keys = new System.Collections.Generic.List<string>();
            if (TempMonster.LocalPinned) return "[ A ]  [ D ]"; // shake the clock spider off your back
            if (PlayerReviver.LocalLookingAtBody) keys.Add("[ HOLD E ]");
            if (me.Target is ShipMic) keys.Add("[ HOLD V ]");
            // anything the nose drinks from (or the fan crawler posing as one) only gets the yellow outline
            if (me.Target is IChargeGauge || me.Target is Transmitter)
                return string.Join("   ", keys);
            switch (me.TargetKind)
            {
                case InteractKind.Press:
                case InteractKind.PressOrHold: keys.Add("[ LEFT MOUSE ]"); break;
                case InteractKind.Hold: keys.Add("[ HOLD LEFT MOUSE ]"); break;
            }
            if (me.TargetKindRight == InteractKind.Hold) keys.Add("[ HOLD RIGHT MOUSE ]");
            if (keys.Count == 0 && me.HoldingUse) keys.Add("[ HOLD MOUSE ]");
            return string.Join("   ", keys);
        }

        private static RectTransform Place(GameObject go, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        // Anti-aliased ring texture generated at runtime (no art assets yet).
        private static Sprite MakeRingSprite(int size, float inner, float outer)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            var c = (size - 1) / 2f;
            var edge = 1.5f / c;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                var a = Mathf.Clamp01((d - inner) / edge) * Mathf.Clamp01((outer - d) / edge);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
