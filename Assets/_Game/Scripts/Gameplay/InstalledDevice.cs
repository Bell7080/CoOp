using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A fixture mounted in the level (CCTV camera, ceiling lamp). Every one is on when the stage starts and
    // holds some power (Watts). Holding the left button on it latches the nose on and drinks that power into
    // the tank at the same flat rate as appliances: the fixture weakens as it drains (a lamp dims, a camera's
    // feed fills with static) and dies when it is empty. Holding the right button pumps power back in from the
    // tank and brings it back. The blackout empties everything still left.
    // Drinking from one is quieter than an appliance, but not silent (DrainNoise), and the lamps nearby stutter.
    public abstract class InstalledDevice : Interactable, IChargeGauge, INoseTarget
    {
        public static readonly List<InstalledDevice> Devices = new();

        public int Watts = 60;
        public bool StartsOn = true;      // off fixtures start empty (give them power with the right button)

        public const float DrainNoise = 4.5f;      // metres, every Appliance.NoisePeriod while a nose drinks
        public const float FlickerReach = 9f;      // the one or two lit lamps nearest stutter meanwhile
        public const int FlickerLamps = 2;

        public readonly NetworkVariable<float> Power = new(0f);
        public readonly NetworkVariable<bool> Draining = new(false);   // a nose is drinking from it right now
        private float lastDrain = -10f, nextNoise;

        public bool Online => IsSpawned && Power.Value > 0.5f;
        public float Fraction => IsSpawned && Watts > 0 ? Mathf.Clamp01(Power.Value / Watts) : 1f;
        public int Remaining => IsSpawned ? Mathf.CeilToInt(Power.Value - 0.01f) : Watts;
        public float GaugeFraction => Fraction;
        public bool GaugeCharging => false;
        public override bool StickyHold => true;   // the nose stays latched while you look around
        public abstract string DisplayName { get; }

        private Collider mainCollider;

        protected override void Awake()
        {
            base.Awake();
            Devices.Add(this);
            foreach (var c in GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) { mainCollider = c; break; }
        }

        public override void OnDestroy()
        {
            Devices.Remove(this);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            Power.Value = StartsOn ? Watts : 0f;
            Draining.Value = false;
            lastDrain = -10f;
            nextNoise = 0f;
        }

        public override string HoverInfo(PlayerInteractor who)
        {
            if (!IsSpawned) return string.Empty;
            return DisplayName + "\n" + (Online ? GameText.Format("hover.watts", Remaining, Watts) : GameText.Get("hover.drained"));
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            if (!Online)
            {
                prompt = GameText.Format("interact.drained", DisplayName);
                return InteractKind.None;
            }
            if (PlayerNose.TankFull(who))
            {
                prompt = PlayerNose.FullPrompt(who);
                return InteractKind.None;
            }
            prompt = GameText.Format("interact.suck", DisplayName, Remaining);
            return InteractKind.Hold;
        }

        // The nose drinks the fixture's power (until the tank is full).
        public override bool ServerHold(PlayerInteractor who, float dt)
        {
            if (!Online || PlayerNose.TankFull(who)) return false;
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null) return false;
            var taken = Suction.ServerDrink(who, nose, Power.Value, dt);
            Power.Value = Mathf.Max(0f, Power.Value - taken);
            if (taken > 0f) ServerDrainSignal();
            if (!Online) { Power.Value = 0f; return false; }
            return true;
        }

        private void ServerDrainSignal()
        {
            lastDrain = Time.time;
            if (!Draining.Value) Draining.Value = true;
            if (Time.time < nextNoise) return;
            nextNoise = Time.time + Appliance.NoisePeriod;
            Noise.Emit(transform.position, DrainNoise * Suction.NoiseFactor(this), NoiseKind.Drain);
        }

        protected virtual void LateUpdate()
        {
            if (!IsSpawned || !Draining.Value) return;
            if (IsServer && Time.time - lastDrain > 0.25f) { Draining.Value = false; return; }
            PowerLamp.FlickerNear(transform.position, FlickerReach, FlickerLamps, 0.15f, this);
        }

        // Right button: the nose pumps power back in from the tank (switches it on again).
        public override InteractKind DescribeRight(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (!IsSpawned || Power.Value >= Watts - 0.5f) return InteractKind.None;
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null || nose.Energy.Value < 0.5f) return InteractKind.None;
            prompt = GameText.Format("interact.giveBack", DisplayName, Remaining, Watts);
            return InteractKind.Hold;
        }

        public override bool ServerHoldRight(PlayerInteractor who, float dt)
        {
            var nose = who.GetComponent<PlayerNose>();
            if (nose == null || Power.Value >= Watts - 0.01f) return false;
            var given = nose.ServerTake(Mathf.Min(PlayerNose.SuckRate * dt, Watts - Power.Value));
            Power.Value = Mathf.Min(Watts, Power.Value + given);
            nose.ServerSetFlow(given > 0f ? PlayerNose.FlowOut : PlayerNose.FlowNone);
            return Power.Value < Watts - 0.01f && nose.Energy.Value > 0.01f;
        }

        // Blackout: everything still holding power loses it.
        public void ServerDischarge()
        {
            if (IsServer) Power.Value = 0f;
        }

        public Vector3 NosePoint(Vector3 from)
        {
            if (mainCollider == null || !mainCollider.enabled) return transform.position;
            return Vector3.Lerp(SkinnedHitboxes.PointOn(mainCollider, from), mainCollider.bounds.center, 0.1f);
        }
    }
}
