using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Something on the wall that wants a certain amount of power once: hold the right button and the nose pumps the
    // tank into it. Several people may feed it, in as many goes as they like; it keeps what it got. Host writes.
    public abstract class PowerIntake : Interactable, IChargeGauge, INoseTarget
    {
        public static readonly System.Collections.Generic.List<PowerIntake> Everywhere = new(); // (the nose looks for one near the crosshair)

        public Transform Intake;             // only this part is aimed at; the rest is just solid
        public Renderer Indicator;

        public readonly NetworkVariable<float> Stored = new(0f);

        public abstract int Need { get; }
        protected abstract string NameKey { get; }
        protected abstract void ServerFilled(PlayerInteractor by);

        public bool Filled => IsSpawned && Stored.Value >= Need - 0.01f;
        public float GaugeFraction => IsSpawned ? Mathf.Clamp01(Stored.Value / Need) : 0f;
        public bool GaugeCharging => false;
        public override bool StickyHold => true;

        protected Collider[] Intakes { get; private set; }
        private MaterialPropertyBlock block;

        protected override void Awake()
        {
            base.Awake();
            Intakes = (Intake != null ? Intake : transform).GetComponentsInChildren<Collider>(true);
        }

        protected virtual void OnEnable() => Everywhere.Add(this);
        protected virtual void OnDisable() => Everywhere.Remove(this);

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public override bool TargetedBy(Collider c) => Intakes == null || Intakes.Length == 0 || System.Array.IndexOf(Intakes, c) >= 0;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) Stored.Value = 0f;
        }

        public override string HoverInfo(PlayerInteractor who) => !IsSpawned ? string.Empty
            : GameText.Get(NameKey) + "\n" + (Filled ? GameText.Get("intake.done") : GameText.Format("hover.watts", Mathf.FloorToInt(Stored.Value), Need));

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            return InteractKind.None;
        }

        public override InteractKind DescribeRight(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (!IsSpawned || Filled) return InteractKind.None;
            if (!who.TryGetComponent<PlayerNose>(out var nose) || nose.Energy.Value < 0.5f)
            {
                prompt = GameText.Get("interact.tankEmpty");
                return InteractKind.None;
            }
            prompt = GameText.Format("interact.giveBack", GameText.Get(NameKey), Mathf.FloorToInt(Stored.Value), Need);
            return InteractKind.Hold;
        }

        public override bool ServerHoldRight(PlayerInteractor who, float dt)
        {
            if (Filled || !who.TryGetComponent<PlayerNose>(out var nose)) return false;
            var given = nose.ServerTake(Mathf.Min(PlayerNose.SuckRate * dt, Need - Stored.Value));
            Stored.Value += given;
            nose.ServerSetFlow(given > 0f ? PlayerNose.FlowOut : PlayerNose.FlowNone);
            if (!Filled) return nose.Energy.Value > 0.01f;
            Stored.Value = Need;
            ServerFilled(who);
            return false;
        }

        public Vector3 NosePoint(Vector3 from)
        {
            var c = Intakes != null && Intakes.Length > 0 ? Intakes[0] : null;
            return c == null ? transform.position : Vector3.Lerp(SkinnedHitboxes.PointOn(c, from), c.bounds.center, 0.1f);
        }

        protected virtual void Update()
        {
            if (Indicator == null) return;
            block ??= new MaterialPropertyBlock();
            var color = Filled ? new Color(0.3f, 1f, 0.45f)
                : Stored.Value > 0.5f && IsSpawned ? Color.Lerp(new Color(0.35f, 0.18f, 0.05f), new Color(1f, 0.7f, 0.2f), Mathf.PingPong(Time.time * 1.5f, 1f))
                : new Color(0.9f, 0.2f, 0.12f);
            Indicator.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            Indicator.SetPropertyBlock(block);
        }
    }
}
