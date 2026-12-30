using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Player
{
    // Something the nose can latch onto (an appliance or fixture it drinks from, the transmitter it feeds).
    public interface INoseTarget
    {
        // Where the nose tip sticks, seen from the nose root.
        Vector3 NosePoint(Vector3 from);
    }

    // The mole's long nose and the energy tank behind it.
    // Left mouse: the nose shoots out (even at nothing); on an appliance or fixture it latches on and drinks
    // its power into the tank. Right mouse on the ship's transmitter: it latches on and pumps the tank in.
    // The host owns the tank (Energy) and what the nose is latched onto (Attached, Flow); the owner only says
    // whether the nose is stretched out (Extended, purely visual). The stretching itself happens on the real
    // model: MoleRig bends the deep-rigged nose bones to the goal worked out here, on every peer.
    public sealed class PlayerNose : NetworkBehaviour
    {
        // The tank holds TankCapacity (2026-12-06 우성: "500 is the limit, a full tank must not drink more"). Full,
        // the nose cannot drink from appliances, fixtures, batteries or the transmitter until it is emptied into
        // something (troll play stays allowed: anyone may still steal the transmitter down to a full tank).
        // Draining a creature still hurts it (it is the only weapon); a full tank just takes nothing from it.
        public const float TankCapacity = 500f;
        public const float BigTankWatts = 100f;       // each big tank from the shop adds this much room
        public const float BaseSuckRate = 40f;      // W per second a nose drinks or gives back on stage 1 (flat, no minigame)
        public const float SuckRatePerStage = 0.25f; // +25 % per later stage...
        public const int MaxSuckStage = 5;           // ...up to this one: past it only the requirement grows (StageCurve)
        public const float Reach = 1.7f;            // how far the nose stretches into empty air
        public const float LeakOnHit = 0.25f;       // share of the tank spilled when a monster hits you
        public const int MaxFur = 2;                // coats of insulating fur (shop): 25 % -> 15 % -> 5 %
        public const float FurStep = 0.1f;
        public const ulong NoTarget = ulong.MaxValue;
        public const byte FlowNone = 0, FlowIn = 1, FlowOut = 2;

        public static PlayerNose Local { get; private set; }

        public readonly NetworkVariable<float> Energy = new(0f);
        public readonly NetworkVariable<bool> Extended = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<ulong> Attached = new(NoTarget);
        public readonly NetworkVariable<byte> Flow = new(FlowNone);
        // The owner holds Shift while drinking (Suction): twice as fast, twice as loud, and it burns after a while.
        // Never on a living creature or the ship's transmitter.
        public readonly NetworkVariable<bool> Overload = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public bool AutomationOverload { get; set; }   // development checks: Shift held

        // Permanent upgrades from the shop, this player's only. Kept across stages (ShopFlow).
        public readonly NetworkVariable<float> TankBonus = new(0f);
        public readonly NetworkVariable<byte> Fur = new(0);

        // How much this player's tank holds: TankCapacity plus the big tanks bought.
        public float Capacity => TankCapacity + (IsSpawned ? TankBonus.Value : 0f);
        public float LeakShare => LeakOnHit - FurStep * Mathf.Min(MaxFur, IsSpawned ? Fur.Value : 0);

        // Each player's own tank: one NetworkVariable per player object, written only by the host.
        public float Fraction => IsSpawned ? Mathf.Clamp01(Energy.Value / Capacity) : 0f;

        // Room left in the tank, and whether it is (as good as) full. Every peer can read it (prompts).
        public float Room => IsSpawned ? Mathf.Max(0f, Capacity - Energy.Value) : TankCapacity;
        public bool IsFull => IsSpawned && Energy.Value >= Capacity - 0.5f;

        // Is `who`'s tank full? (prompts and host checks of everything the nose drinks from)
        public static bool TankFull(Component who) => who != null && who.TryGetComponent<PlayerNose>(out var nose) && nose.IsFull;
        public static string FullPrompt(Component who) => GameText.Format("interact.tankFull",
            Mathf.RoundToInt(who != null && who.TryGetComponent<PlayerNose>(out var nose) ? nose.Capacity : TankCapacity));

        // The tip of the nose as drawn here (the discharge leaves from it).
        public Vector3 TipPosition => rig == null ? transform.position : extension > 0.15f && tipValid ? Vector3.Lerp(rig.NoseRoot, tipPoint, shot) : rig.NoseRoot;

        // How fast every nose drinks right now (grows with the stage number).
        public static float SuckRate
        {
            get
            {
                var stage = StageDirector.Instance;
                var level = stage != null && stage.IsSpawned ? Mathf.Clamp(stage.Level.Value, 1, MaxSuckStage) : 1;
                return BaseSuckRate * (1f + SuckRatePerStage * (level - 1));
            }
        }

        // How fast this player's nose drinks: the turbo suction motor (shop) adds TurboStep for each one bought.
        public const float TurboStep = 0.15f;
        public static float SuckRateFor(Component who) => SuckRate * (1f + TurboStep * PlayerItems.Level(who, Perk.Turbo));

        // How far this player's nose stretches into empty air (the stretchy nose adds LongNoseExtra).
        public const float LongNoseExtra = 0.5f;
        public static float ReachFor(Component who) => Reach + (PlayerItems.Level(who, Perk.LongNose) > 0 ? LongNoseExtra : 0f);

        private PlayerInteractor interactor;
        private PlayerHealth health;
        private PlayerAvatarVisual avatar;
        private MoleRig rig;
        private FirstPersonController motor;
        private float heat, burn;         // host: seconds of overload, and how far into the next burn
        private int heatedFrame;
        private bool wasAttached, offAppliance; // (what it was on: only an appliance lets go with a pop)
        private float recoil, gulp = 1f;  // 0..1 through the little nod as the nose lets go / the gulp
        private static readonly Vector3 TuckedTip = new(0.05f, -0.42f, 0.1f); // from the nose's root, in the body's frame
        private float tuck, nextTuckLook;
        private bool shutIn;              // in a shut wardrobe
        private float extension;          // 0 = in, 1 = fully out (or on its target)
        // What is seen of it: the tip shoots out on a stiff spring, a touch too far into empty air, stops dead on a target
        // (the bulb spreads: press) and is drawn back in slowly at first, then quickly.
        private const float ShootSpring = 30f, ShootDamping = 0.72f, DrawSpring = 17f;
        private float shot, shotSpeed, press, shoot;
        private bool landed;
        public float Shoot => shoot;              // the view goes along with it (FirstPersonController)
        public float Press => press <= 0f ? 0f : Mathf.Sin((1f - press) * Mathf.PI);
        private float pulse;
        private float nextGulp;
        private Vector3 tipVelocity, tipPoint;
        private bool tipValid;

        private void Awake()
        {
            interactor = GetComponent<PlayerInteractor>();
            health = GetComponent<PlayerHealth>();
            avatar = GetComponent<PlayerAvatarVisual>();
            rig = GetComponent<MoleRig>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner) Local = this;
            if (!IsServer) return;
            Energy.Value = 0f;
            Attached.Value = NoTarget;
            Flow.Value = FlowNone;
            heat = burn = 0f;
            if (health != null) health.IsDead.OnValueChanged += OnServerDeadChanged;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && health != null) health.IsDead.OnValueChanged -= OnServerDeadChanged;
            if (Local == this) Local = null;
        }

        // Dying empties the tank into the body (PlayerHealth.Kill has already read it).
        private void OnServerDeadChanged(bool previous, bool dead)
        {
            if (!dead) return;
            Energy.Value = 0f;
            ServerDetach();
        }

        // ---------- host ----------

        // Puts up to `watts` into the tank (never past Capacity); returns what was added.
        public float ServerAdd(float watts)
        {
            if (!IsServer || watts <= 0f || float.IsNaN(watts) || float.IsInfinity(watts)) return 0f;
            var added = Mathf.Min(watts, Mathf.Max(0f, Capacity - Energy.Value));
            if (added <= 0f) return 0f;
            Energy.Value += added;
            return added;
        }

        // Takes up to `watts` out of the tank; returns what was there.
        public float ServerTake(float watts)
        {
            if (!IsServer || watts <= 0f) return 0f;
            var given = Mathf.Min(watts, Energy.Value);
            Energy.Value -= given;
            return given;
        }

        // Knocked out of the tank by a creature: it lies on the floor as a puddle for a while (PowerPuddle).
        public void ServerLeak(float share)
        {
            if (!IsServer || share <= 0f) return;
            PowerPuddle.ServerSpill(transform.position, ServerTake(Energy.Value * Mathf.Clamp01(share)));
        }

        // This tick was drunk under overload (Suction). Past the safe time it costs health every second.
        public float Heat => heat;
        public void ServerHeat(float dt)
        {
            heatedFrame = Time.frameCount;
            heat += dt;
            if (heat < Suction.OverloadSafe) return;
            burn += dt;
            if (burn < 1f) return;
            burn -= 1f;
            if (health != null) health.ServerDrain(Suction.OverloadDamage);
        }

        // Drunk to the last drop, or full: a gulp everybody sees and hears.
        public void ServerGulp()
        {
            if (IsServer && IsSpawned) GulpRpc();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void GulpRpc()
        {
            if (gulp < 0.6f) return;
            gulp = 0f;
            ProtoAudio.PlayPitched(ProtoSound.Gulp, transform.position + Vector3.up * 0.2f, IsOwner ? 0.5f : 0.6f, Random.Range(0.94f, 1.06f));
        }

        public void ServerAttach(NetworkObject target, byte flow)
        {
            if (!IsServer || target == null) return;
            Attached.Value = target.NetworkObjectId;
            Flow.Value = flow;
        }

        public void ServerSetFlow(byte flow)
        {
            if (IsServer && Flow.Value != flow) Flow.Value = flow;
        }

        public void ServerDetach()
        {
            if (!IsServer) return;
            Attached.Value = NoTarget;
            Flow.Value = FlowNone;
        }

        // ---------- every peer ----------

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner)
            {
                var m = Mouse.current;
                var alive = health == null || !health.IsDead.Value;
                var wanted = alive && !CctvView.Viewing && (motor == null || !motor.Hanging.Value) && FirstPersonController.GameplayInputReady && !TempMonster.LocalPinned
                    && ((m != null && (m.leftButton.isPressed || m.rightButton.isPressed)) || (interactor != null && (interactor.AutomationHold || interactor.AutomationHoldRight)));
                if (Extended.Value != wanted) Extended.Value = wanted;
                var k = Keyboard.current;
                var shift = alive && MayOverload && (AutomationOverload || (FirstPersonController.GameplayInputReady && k != null && k.shiftKey.isPressed));
                if (Overload.Value != shift) Overload.Value = shift;
            }
            if (IsServer && heatedFrame < Time.frameCount - 1) { heat = Mathf.Max(0f, heat - Time.deltaTime); if (heat <= 0f) burn = 0f; }
            UpdateNose();
        }

        // Drinking from something that can be overloaded right now (the owner's Shift means that, not running).
        public bool MayOverload
        {
            get
            {
                if (!IsSpawned || Flow.Value != FlowIn) return false;
                var target = AttachedTarget();
                // (a disguised creature takes Shift like the appliance it pretends to be)
                return target != null && target is not Transmitter && !(target is TempMonster creature && creature.Mode.Value != CreatureMode.Disguised);
            }
        }

        // The view's nod as the nose pops off (FirstPersonController), 0..1..0.
        public float RecoilNod => recoil <= 0f ? 0f : Mathf.Sin((1f - recoil) * Mathf.PI) * recoil;

        // (a creature still passing itself off as an appliance must not give itself away by the missing pop)
        private static bool PopsOff(INoseTarget target) =>
            target is Appliance || (target is TempMonster creature && creature.Mode.Value == CreatureMode.Disguised);

        private INoseTarget AttachedTarget()
        {
            if (!IsSpawned || Attached.Value == NoTarget || NetworkManager == null || NetworkManager.SpawnManager == null) return null;
            return NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(Attached.Value, out var obj) ? obj.GetComponent<INoseTarget>() : null;
        }

        // Works out where the nose reaches for and hands it to the rig (which bends the real nose after the
        // animation has run).
        private void UpdateNose()
        {
            var dead = health != null && health.IsDead.Value;
            var target = dead ? null : AttachedTarget();
            if (motor == null) motor = GetComponent<FirstPersonController>();
            var hanging = !dead && motor != null && motor.IsSpawned && motor.Hanging.Value; // on the edge of a pit, by the nose
            var pointing = !dead && !hanging && target == null && motor != null && motor.IsSpawned && motor.Pointing;
            // The owner's nose already reaches for the thing in front of it before the host answers.
            if (target == null && IsOwner && Extended.Value && interactor != null && interactor.Target is INoseTarget aimed
                && (interactor.TargetKind == InteractKind.Hold || interactor.TargetKindRight == InteractKind.Hold)) target = aimed;
            var reaching = !dead && (Extended.Value || target != null || hanging || pointing);
            var dt = Time.deltaTime;
            extension = Mathf.MoveTowards(extension, reaching ? 1f : 0f, dt * (reaching ? 6f : 4f));

            var spring = reaching ? ShootSpring : DrawSpring;
            for (var left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.008f)
            {
                var h = Mathf.Min(left, 0.008f);
                shotSpeed += (((reaching ? 1f : 0f) - shot) * spring * spring - 2f * (reaching ? ShootDamping : 1f) * spring * shotSpeed) * h;
                shot += shotSpeed * h;
            }
            var solid = target != null || hanging;
            if (shot < 0f || (!reaching && shot < 0.004f)) { shot = 0f; shotSpeed = 0f; }
            if (solid && shot > 1f) { shot = 1f; shotSpeed = 0f; }
            if (solid && shot > 0.97f) { if (!landed) press = 1f; landed = true; }
            else if (!solid || shot < 0.5f) landed = false;
            press = Mathf.MoveTowards(press, 0f, dt / 0.22f);
            shoot = Mathf.Lerp(shoot, Mathf.Clamp(shotSpeed / 14f, -0.4f, 1f), 1f - Mathf.Exp(-25f * dt));

            // letting go of an appliance: a pop, and the head bobs back (nothing else does either)
            var attached = !dead && Attached.Value != NoTarget;
            if (attached && target != null) offAppliance = PopsOff(target);
            if (wasAttached && !attached && !dead && offAppliance && extension > 0.3f)
            {
                recoil = 1f;
                ProtoAudio.PlayPitched(ProtoSound.NosePop, tipPoint, IsOwner ? 0.45f : 0.55f, Random.Range(0.93f, 1.08f));
            }
            wasAttached = attached;
            recoil = Mathf.MoveTowards(recoil, 0f, dt / 0.32f);
            gulp = Mathf.MoveTowards(gulp, 1f, dt / 0.7f);

            var flow = dead ? FlowNone : Flow.Value;
            var over = flow == FlowIn && Overload.Value;
            if (flow != FlowNone) pulse += dt * (over ? 4.6f : 2.2f);
            if (avatar != null)
                avatar.NoseFlowTint = over ? new Color(1f, 1f, 0.75f) : flow == FlowIn ? new Color(0.6f, 1f, 0.95f) : flow == FlowOut ? new Color(1f, 0.9f, 0.45f) : (Color?)null;
            if (rig == null) return;

            var aim = interactor != null ? interactor.AimRotation : transform.rotation;
            var root = rig.NoseRoot;
            var free = root + aim * new Vector3(0f, -0.05f, ReachFor(this));
            // (pointing: straight at the spot, as far as the nose goes)
            if (pointing) free = root + Vector3.ClampMagnitude(motor.PointAt - root, ReachFor(this) * 0.75f);
            var goal = hanging ? motor.LedgePoint.Value : target != null ? target.NosePoint(root) : free;
            // the tip follows its goal with a thick, over-damped lag (no wobble)
            if (!tipValid || (extension <= 0.001f && shot <= 0f)) { tipPoint = goal; tipVelocity = Vector3.zero; tipValid = true; }
            tipVelocity += ((goal - tipPoint) * 220f - tipVelocity * 40f) * dt;
            tipPoint += tipVelocity * dt;

            rig.Belly = dead ? 0f : Fraction;
            rig.Flat = motor != null && motor.IsSpawned && motor.Crouched.Value;
            rig.Gulp = gulp < 1f ? Mathf.Sin(gulp * Mathf.PI) * Mathf.Sin(gulp * Mathf.PI * 2f + 0.3f) : 0f;
            rig.Nod = RecoilNod;
            // In a shut wardrobe an idle nose curls in to the belly: it would stick out through the doors.
            if (Time.time >= nextTuckLook)
            {
                nextTuckLook = Time.time + 0.15f;
                shutIn = !dead && SwingDoor.InClosedWardrobe(transform.position);
            }
            tuck = Mathf.MoveTowards(tuck, shutIn && !reaching && extension <= 0.001f && shot <= 0f ? 1f : 0f, dt * 5f);
            rig.NoseOut = Mathf.SmoothStep(0f, 1f, Mathf.Max(tuck, Mathf.Clamp01(shot * 4f)));
            rig.NoseReach = tuck > 0f ? 1f : shot;
            rig.NosePress = Press;
            rig.NoseStuck = solid && landed;
            rig.NoseGoal = Vector3.Lerp(tipPoint, root + transform.rotation * (TuckedTip * FirstPersonController.BodyScale), tuck);
            rig.NoseOver = hanging && extension > 0.5f ? motor.LedgeOver : null;
            rig.Pulse = pulse;
            rig.PulseDirection = flow == FlowIn ? 1 : flow == FlowOut ? -1 : 0;
            if (flow != FlowNone && Time.time >= nextGulp)
            {
                nextGulp = Time.time + (over ? 0.24f : 0.45f);
                // light charging tick: a little higher while drinking in, a little lower while pumping out
                ProtoAudio.PlayPitched(ProtoSound.Charge, tipPoint, IsOwner ? 0.16f : 0.1f, over ? 1.25f : flow == FlowIn ? 1.06f : 0.94f);
                if (over && Random.value < 0.45f) ProtoAudio.PlayPitched(ProtoSound.Spark, tipPoint, IsOwner ? 0.22f : 0.3f, Random.Range(1f, 1.3f));
            }
        }
    }
}
