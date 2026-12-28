using CoOpHorror.Gameplay;
using CoOpHorror.Localization;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Player
{
    // The shop's attack items in a player's paws (2026-12-28 우성). There is no attack without buying one.
    //   Swatter   R: hits the creature in front, within the nose's reach. SwatWatts, it flinches; SwatUses swings.
    //   Squirt    R: soaks a creature (TempMonster.ServerSoak); no damage. SquirtUses shots.
    //   Harpoon   R: a plug on a cord. In a creature it drinks from it for HarpoonSeconds, HarpoonRate times as fast
    //             as this nose; the tank gets the nose's usual share. Rooted meanwhile. R again, a wall in between or
    //             too far away: the cord comes off.
    //   Nozzle    R while the nose is on a creature: it drinks NozzleRate times as fast for NozzleSeconds. Rooted, loud,
    //             and nothing more in the tank than without it.
    //   High-voltage nose (permanent, on top of the discharge nose): the discharge also takes HighVoltageWatts.
    //   Lightning receiver (permanent): right button held, a bolt as far as SparkReach out of the tank. SparkSeconds of it
    //             and it overheats. It burns teammates it touches.
    // Thrown and set down ones are Gadgets (Gadget.Attack). The owner asks; the host decides, hurts and pays.
    // How much each may do for its price: Docs/GAME_DESIGN.md (at most 1.5 W of damage for a watt of tank; the turbo
    // motor and the transformer change nothing here but the harpoon and the nozzle).
    public sealed partial class PlayerItems
    {
        public const float SwatWatts = 100f, SwatCooldown = 1f, SwatAngle = 32f;
        public const int SwatUses = 12;
        public const int SquirtUses = 6;
        public const float SquirtReach = 7f, SquirtAngle = 9f, SquirtCooldown = 0.5f;
        public const int HarpoonUses = 3;
        public const float HarpoonReach = 10f, HarpoonAngle = 6f, HarpoonSeconds = 5f, HarpoonRate = 1.5f, HarpoonCooldown = 0.6f;
        private const float CordSlack = 2f, CordBlocked = 0.3f;   // metres past its reach / seconds behind something before it comes off
        public const float NozzleSeconds = 8f, NozzleRate = 3f, NozzleNoise = 2f;
        public const float HighVoltageCost = 100f, HighVoltageWatts = 150f;
        public const float SparkReach = 8f, SparkAngle = 9f, SparkWatts = 60f, SparkCost = 50f;
        public const float SparkSeconds = 4f, SparkRest = 2f, SparkBurn = 8f;   // a second for a teammate in the way
        private const float SparkTap = 0.22f;                                   // a shorter press is a discharge

        public GameObject OverloadPrefab, MinePrefab, CoilPrefab;   // (Gadget, registered for spawning)
        public GameObject SwatterModel, SquirtModel, HarpoonModel, PlugModel;   // held in the paw (with their own hulls)

        public readonly NetworkVariable<uint> Uses = new(0u);          // what is left in each slot, one byte each
        public readonly NetworkVariable<double> ToolReadyAt = new(0d);
        public readonly NetworkVariable<ulong> CordOn = new(PlayerNose.NoTarget);   // the creature the harpoon is in
        public readonly NetworkVariable<double> CordUntil = new(0d);
        public readonly NetworkVariable<double> NozzleUntil = new(0d);
        public readonly NetworkVariable<bool> SparkWanted = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<bool> Sparking = new(false);
        public readonly NetworkVariable<double> SparkReadyAt = new(0d);
        public readonly NetworkVariable<byte> InPaw = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public bool AutomationSpark { get; set; }       // development checks: the right button held

        public bool Corded => IsSpawned && CordOn.Value != PlayerNose.NoTarget;
        public bool NozzleOn => IsSpawned && NozzleUntil.Value > 0d;
        public static bool LocalRooted => Local != null && (Local.Corded || Local.NozzleOn);
        public static float NozzleBoost(Component who) => who != null && who.TryGetComponent<PlayerItems>(out var items) && items.NozzleOn ? NozzleRate : 1f;

        // Any peer: how often what is in this slot can still be used. 0: it is a one-off.
        public int UsesLeft(int slot) => slot < 0 || slot >= MaxSlots ? 0 : (int)((Uses.Value >> (slot * 8)) & 0xffu);

        public static int UsesOf(ItemKind kind) => kind switch
        {
            ItemKind.Swatter => SwatUses,
            ItemKind.WaterGun => SquirtUses,
            ItemKind.Harpoon => HarpoonUses,
            _ => 0,
        };

        private static bool IsTool(ItemKind kind) => kind is ItemKind.Swatter or ItemKind.WaterGun or ItemKind.Harpoon;

        private bool squeezing;
        private float squeezed = -1f, heat, burnt, blockedFor, cordShare, nextDrink, nextCrackle;

        private void ServerSetUses(int slot, int left)
        {
            var mask = 0xffu << (slot * 8);
            Uses.Value = (Uses.Value & ~mask) | ((uint)Mathf.Clamp(left, 0, 255) << (slot * 8));
        }

        // Host: one use less; the last one breaks it.
        private void ServerSpend(int slot)
        {
            var left = UsesLeft(slot) - 1;
            if (left > 0) { ServerSetUses(slot, left); return; }
            var kind = ItemAt(slot);
            ServerSet(slot, ItemKind.None);
            BrokeRpc((byte)kind);
        }

        private void ServerEndAttacks()
        {
            CordOn.Value = PlayerNose.NoTarget;
            CordUntil.Value = NozzleUntil.Value = 0d;
            if (Sparking.Value) Sparking.Value = false;
        }

        // ---------- owner ----------

        // R with one of these in the slot. False: not one of them.
        private bool OwnerAttackUse(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Swatter:
                case ItemKind.WaterGun:
                    if (Now < ToolReadyAt.Value) return true;
                    if (kind == ItemKind.Swatter) SwatRpc((byte)Selected); else SquirtRpc((byte)Selected);
                    return true;
                case ItemKind.Harpoon:
                    if (Corded) { ReelRpc(); return true; }
                    if (Now >= ToolReadyAt.Value) HarpoonRpc((byte)Selected);
                    return true;
                case ItemKind.Overload:
                    ThrowRpc((byte)Selected, (byte)kind);
                    return true;
                case ItemKind.Mine:
                case ItemKind.Coil:
                    PlaceRpc((byte)Selected, (byte)kind);
                    return true;
                case ItemKind.Nozzle:
                    if (NozzleOn) return true;
                    if (NosedCreature() == null) { ItemHud.Notice(GameText.Get("items.nozzleIdle"), true); return true; }
                    NozzleRpc((byte)Selected);
                    return true;
            }
            return false;
        }

        // The right button for whoever has the lightning receiver. Held: lightning. A tap at a creature close by is
        // still the discharge nose's. On something that takes power (the transmitter, a lamp) it fills that, as always.
        private void OwnerSpark(bool held)
        {
            var pressed = held && !squeezing;
            squeezing = held;
            var filling = interactor == null || interactor.TargetKindRight != InteractKind.None || interactor.HoldingUse || interactor.HandsFull || CctvView.Viewing || Corded;
            var close = HasShocker.Value && interactor != null && interactor.Target is TempMonster m && m.Alive
                && (m.NosePoint(interactor.EyePosition) - interactor.EyePosition).magnitude <= ShockReach;
            if (pressed) squeezed = filling ? -1f : Time.time;
            var want = false;
            if (!held)
            {
                if (squeezed >= 0f && Time.time - squeezed < SparkTap && close) OwnerShock();
                squeezed = -1f;
            }
            else if (squeezed >= 0f && !filling)
            {
                want = SparkWanted.Value || !close || Time.time - squeezed >= SparkTap;
                if (want && !SparkWanted.Value)
                {
                    if (Now < SparkReadyAt.Value) { ItemHud.Notice(GameText.Get("items.sparkHot"), true); squeezed = -1f; want = false; }
                    else if (nose == null || nose.Energy.Value < 1f) { ItemHud.Notice(GameText.Get("items.sparkEmpty"), true); squeezed = -1f; want = false; }
                }
                else if (want && (Now < SparkReadyAt.Value || nose.Energy.Value < 0.5f)) { squeezed = -1f; want = false; }   // (let go before the next one)
            }
            if (SparkWanted.Value != want) SparkWanted.Value = want;
        }

        private void OwnerTickPaw(bool free)
        {
            var kind = free ? ItemAt(Selected) : ItemKind.None;
            var shown = IsTool(kind) ? (byte)kind : (byte)0;
            if (InPaw.Value != shown) InPaw.Value = shown;
        }

        private TempMonster NosedCreature() => nose == null || !nose.IsSpawned ? null : Creature(nose.Attached.Value) is { } m && m.Mode.Value is not (CreatureMode.Disguised or CreatureMode.Latched) ? m : null;

        private static TempMonster Creature(ulong id)
        {
            if (id == PlayerNose.NoTarget) return null;
            foreach (var m in TempMonster.All) if (m != null && m.Alive && m.NetworkObjectId == id) return m;
            return null;
        }

        // ---------- aiming (the host's word counts; peers use it to draw) ----------

        // The creature nearest the line of sight, within `angle` of it and `reach`, with nothing solid in between.
        private TempMonster Aimed(float reach, float angle, out Vector3 point)
        {
            var eye = interactor.EyePosition;
            var ahead = interactor.AimForward;
            TempMonster best = null;
            point = eye + ahead * reach;
            if (SkinnedHitboxes.Cast(eye, ahead, reach, transform, null, out var wall))
            {
                point = wall.point;
                var struck = wall.collider.GetComponentInParent<TempMonster>();
                if (struck != null && struck.Alive) return struck;
            }
            var least = angle;
            foreach (var m in TempMonster.All)
            {
                if (m == null || !m.Alive) continue;
                var along = Vector3.Dot(m.transform.position + m.transform.up * (m.EyeHeight * 0.6f) - eye, ahead);
                if (along < -1f || along > reach + 2f) continue;
                var p = m.NosePoint(eye + ahead * Mathf.Clamp(along, 0.2f, reach));
                var way = p - eye;
                if (way.magnitude > reach) continue;
                var off = way.magnitude < 0.35f ? 0f : Vector3.Angle(ahead, way);
                if (off >= least || Blocked(eye, p, m)) continue;
                least = off;
                best = m;
                point = p;
            }
            return best;
        }

        private bool Blocked(Vector3 from, Vector3 to, TempMonster m) => SkinnedHitboxes.Linecast(from, to, transform, m.transform, out _);

        // ---------- host ----------

        private bool ServerMayStrike(byte slot, ItemKind kind)
        {
            if (interactor == null || !ServerMayUse(slot, kind) || Now < ToolReadyAt.Value - 0.05d || Corded) return false;
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SwatRpc(byte slot)
        {
            if (!ServerMayStrike(slot, ItemKind.Swatter)) return;
            ToolReadyAt.Value = Now + SwatCooldown;
            var m = Aimed(PlayerInteractor.NoseAssistRange, SwatAngle, out var point);
            SwatFxRpc(point, m != null);
            if (m != null)
            {
                m.ServerHurt(SwatWatts, interactor.EyePosition);
                m.ServerFlinch(transform.position);
            }
            ServerSpend(slot);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SquirtRpc(byte slot)
        {
            if (!ServerMayStrike(slot, ItemKind.WaterGun)) return;
            ToolReadyAt.Value = Now + SquirtCooldown;
            var m = Aimed(SquirtReach, SquirtAngle, out var point);
            SquirtFxRpc(point);
            if (m != null) m.ServerSoak();
            ServerSpend(slot);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void HarpoonRpc(byte slot)
        {
            if (!ServerMayStrike(slot, ItemKind.Harpoon)) return;
            ToolReadyAt.Value = Now + HarpoonCooldown;
            var m = Aimed(HarpoonReach, HarpoonAngle, out var point);
            HarpoonFxRpc(point, m != null);
            if (m != null)
            {
                m.ServerGiveAway();
                cordShare = m.HitShare(interactor.EyePosition);
                blockedFor = 0f;
                CordOn.Value = m.NetworkObjectId;
                CordUntil.Value = Now + HarpoonSeconds;
            }
            ServerSpend(slot);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ReelRpc() => ServerUnplug();

        private void ServerUnplug()
        {
            if (!Corded) return;
            CordOn.Value = PlayerNose.NoTarget;
            CordUntil.Value = 0d;
            ToolReadyAt.Value = Now + HarpoonCooldown;
            UnplugFxRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void NozzleRpc(byte slot)
        {
            if (!ServerMayUse(slot, ItemKind.Nozzle) || NozzleOn || NosedCreature() == null) return;
            ServerSet(slot, ItemKind.None);
            NozzleUntil.Value = Now + NozzleSeconds;
            NozzleFxRpc();
        }

        // Host, every frame.
        private void ServerTickAttacks()
        {
            var dt = Time.deltaTime;
            var free = Alive && !TempMonster.Pinned(NetworkObjectId);
            if (Corded) ServerTickCord(free, dt);
            if (NozzleOn && (!free || Now >= NozzleUntil.Value || NosedCreature() == null)) NozzleUntil.Value = 0d;
            ServerTickSpark(free, dt);
        }

        private void ServerTickCord(bool free, float dt)
        {
            var m = Creature(CordOn.Value);
            if (m == null || !free || Now >= CordUntil.Value) { ServerUnplug(); return; }
            var eye = interactor.EyePosition;
            var point = m.NosePoint(eye);
            blockedFor = Blocked(eye, point, m) ? blockedFor + dt : 0f;
            if (blockedFor > CordBlocked || (point - eye).magnitude > HarpoonReach + CordSlack) { ServerUnplug(); return; }
            m.ServerSiphon(interactor, PlayerNose.SuckRateFor(this) * HarpoonRate * dt, cordShare, dt);
            if (Time.time < nextDrink) return;
            nextDrink = Time.time + Appliance.NoisePeriod;
            Noise.Emit(m.transform.position, Noise.DrainRadius(500), NoiseKind.Drain);
        }

        private void ServerTickSpark(bool free, float dt)
        {
            var on = SparkWanted.Value && free && PerkLevel(Perk.Lightning) > 0 && nose != null && nose.Energy.Value > 0.5f && nose.Attached.Value == PlayerNose.NoTarget
                && !Corded && Now >= SparkReadyAt.Value;
            if (on)
            {
                heat += dt;
                if (heat >= SparkSeconds)
                {
                    heat = 0f;
                    on = false;
                    SparkReadyAt.Value = Now + SparkRest;
                    OverheatRpc();
                }
            }
            else heat = Mathf.Max(0f, heat - dt * SparkSeconds / SparkRest);
            if (Sparking.Value != on) Sparking.Value = on;
            if (!on) { burnt = 0f; return; }
            var paid = nose.ServerTake(SparkCost * dt) / (SparkCost * dt);
            var m = Aimed(SparkReach, SparkAngle, out var end);
            if (m != null) m.ServerHurt(SparkWatts * dt * paid, interactor.EyePosition, true);
            ServerBurnTeam(interactor.EyePosition, end, dt);
            if (Time.time < nextDrink) return;
            nextDrink = Time.time + Appliance.NoisePeriod;
            Noise.Emit(end, Noise.DrainRadius(500), NoiseKind.Drain);
        }

        // Teammates the bolt brushes past.
        private void ServerBurnTeam(Vector3 from, Vector3 to, float dt)
        {
            var touched = false;
            burnt += SparkBurn * dt;
            var hurts = Mathf.FloorToInt(burnt);
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || p == health || !p.IsSpawned || p.IsDead.Value) continue;
                var middle = p.TryGetComponent<CharacterController>(out var c) ? p.transform.TransformPoint(c.center) : p.transform.position;
                var tall = c != null ? c.height * 0.5f : 0.5f;
                var way = to - from;
                var t = Mathf.Clamp01(Vector3.Dot(middle - from, way) / Mathf.Max(0.01f, way.sqrMagnitude));
                var off = from + way * t - middle;
                if (new Vector2(off.x, off.z).magnitude > 0.45f || Mathf.Abs(off.y) > tall + 0.1f) continue;
                touched = true;
                if (hurts > 0) p.ServerApplyDamage(hurts, Vector3.zero);
            }
            burnt = touched ? burnt - hurts : 0f;
        }

        // ---------- every peer ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SwatFxRpc(Vector3 at, bool hit)
        {
            swungAt = Time.time;
            ProtoAudio.PlayPitched(ProtoSound.Jump, PawPoint, 0.55f, 1.7f);
            if (!hit) return;
            ProtoAudio.PlayPitched(ProtoSound.Zap, at, 0.9f, 1.35f);
            ProtoAudio.PlayPitched(ProtoSound.Clunk, at, 0.6f, 1.5f);
            ElectricSpark.Burst(new Bounds(at, Vector3.one * 0.25f), 6);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SquirtFxRpc(Vector3 at)
        {
            swungAt = Time.time;
            ProtoAudio.PlayPitched(ProtoSound.Slosh, PawPoint, 0.7f, 1.5f);
            ProtoAudio.PlayPitched(ProtoSound.Splat, at, 0.4f, 1.6f);
            AttackFx.Squirt(Muzzle, at);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void HarpoonFxRpc(Vector3 at, bool hit)
        {
            swungAt = shotAt = Time.time;
            shotTo = at;
            ProtoAudio.PlayPitched(ProtoSound.Pop, PawPoint, 0.9f, 0.7f);
            ProtoAudio.PlayPitched(hit ? ProtoSound.PlugIn : ProtoSound.Clunk, at, 0.9f, 1f);
            if (hit) ElectricSpark.Burst(new Bounds(at, Vector3.one * 0.2f), 5);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void UnplugFxRpc()
        {
            ProtoAudio.PlayPitched(ProtoSound.NosePop, plugAt, 0.8f, 0.8f);
            shotAt = Time.time - ShotOut;      // it reels in from where it was
            shotTo = plugAt;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void NozzleFxRpc()
        {
            var at = nose != null ? nose.TipPosition : transform.position;
            ProtoAudio.PlayPitched(ProtoSound.PlugIn, at, 0.9f, 0.8f);
            ProtoAudio.PlayPitched(ProtoSound.VoltageRise, at, 0.7f, 1.3f);
            if (IsOwner) ItemHud.Notice(GameText.Format("items.nozzleOn", Mathf.RoundToInt(NozzleSeconds)), false);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void OverheatRpc()
        {
            var at = nose != null ? nose.TipPosition : transform.position;
            ProtoAudio.PlayPitched(ProtoSound.Buzz, at, 0.7f, 0.6f);
            ElectricSpark.Burst(new Bounds(at, Vector3.one * 0.15f), 4);
            if (IsOwner) ItemHud.Notice(GameText.Get("items.sparkHot"), true);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BrokeRpc(byte kind)
        {
            ProtoAudio.PlayPitched(ProtoSound.Shatter, PawPoint, 0.45f, 1.5f);
            if (IsOwner) ItemHud.Notice(GameText.Format(kind == (byte)ItemKind.Swatter ? "items.broke" : "items.usedUp", GameText.Get(NameKey((ItemKind)kind))), true);
        }

        // ---------- what is in the paw, the cord, the lightning: every peer ----------

        private const float ShotOut = 0.09f, ShotBack = 0.35f;
        private const float BreakShown = 0.4f;           // the last swing is still seen
        private float swungAt = -10f, shotAt = -10f, nextJag, pawShownUntil;
        private Vector3 shotTo, plugAt;
        private MoleRig pawRig;
        private Transform tool;
        private ItemKind toolKind;
        private GameObject plug;
        private LineRenderer cord;
        private readonly LineRenderer[] bolts = new LineRenderer[3];
        private Light boltLight;
        private AudioSource hum;

        public static bool SeenFromOutside { get; set; }   // development films: the owner's tool where everybody else sees it
        private Transform Eye => IsOwner && !SeenFromOutside && Camera.main != null && Camera.main.transform.IsChildOf(transform) ? Camera.main.transform : null;

        // Where the right paw holds it: beside the view for its owner, in the paw for everybody else.
        private Vector3 PawPoint
        {
            get
            {
                var eye = Eye;
                if (eye != null) return eye.TransformPoint(toolKind == ItemKind.Swatter ? new Vector3(0.21f, -0.2f, 0.3f) : new Vector3(0.2f, -0.17f, 0.42f));
                if (pawRig == null) pawRig = GetComponent<MoleRig>();
                return pawRig != null ? pawRig.RightPaw : transform.position;
            }
        }

        private Quaternion PawAim => Eye != null ? Eye.rotation : interactor != null ? interactor.AimRotation : transform.rotation;
        private Vector3 Muzzle => PawPoint + PawAim * new Vector3(0f, 0.05f, toolKind == ItemKind.Harpoon ? 0.26f : 0.16f);

        private void LateUpdate()
        {
            if (!IsSpawned) return;
            ShowTool();
            ShowCord();
            ShowSpark();
        }

        private void ShowTool()
        {
            var kind = Alive ? (ItemKind)InPaw.Value : ItemKind.None;
            if (kind != ItemKind.None) pawShownUntil = Time.time + BreakShown;
            else if (Alive && tool != null && Time.time < pawShownUntil) kind = toolKind;
            if (kind != toolKind || (tool == null && kind != ItemKind.None))
            {
                if (tool != null) Destroy(tool.gameObject);
                tool = null;
                toolKind = kind;
                var model = kind switch { ItemKind.Swatter => SwatterModel, ItemKind.WaterGun => SquirtModel, ItemKind.Harpoon => HarpoonModel, _ => null };
                if (model != null) tool = Hold(model);
            }
            if (tool == null) return;
            var age = Time.time - swungAt;
            var turn = Quaternion.identity;
            var push = Vector3.zero;
            if (toolKind == ItemKind.Swatter)
            {
                // back over the shoulder, then down across the view
                var t = Mathf.Clamp01(age / 0.34f);
                var angle = t >= 1f ? 0f : t < 0.18f ? Mathf.Lerp(0f, -35f, t / 0.18f) : t < 0.5f ? Mathf.Lerp(-35f, 78f, (t - 0.18f) / 0.32f) : Mathf.Lerp(78f, 0f, (t - 0.5f) / 0.5f);
                turn = Quaternion.Euler(angle, -angle * 0.35f, 0f);
                push = new Vector3(-0.1f, 0.02f, 0.12f) * Mathf.Sin(t * Mathf.PI);
            }
            else if (age < 0.25f)
            {
                var kick = Mathf.Sin(age / 0.25f * Mathf.PI);
                turn = Quaternion.Euler(-9f * kick, 0f, 0f);
                push = new Vector3(0f, 0f, -0.05f * kick);
            }
            tool.SetPositionAndRotation(PawPoint + PawAim * push, PawAim * turn);
        }

        // Part of this body from now on (its aim and its nose look past it); it never bumps into its own holder.
        private Transform Hold(GameObject model)
        {
            var held = Instantiate(model, PawPoint, PawAim).transform;
            held.SetParent(transform, true);
            if (TryGetComponent<CharacterController>(out var own))
                foreach (var c in held.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(own, c, true);
            return held;
        }

        // The plug flies out, stays in the creature, and is reeled in again.
        private void ShowCord()
        {
            var m = Corded ? Creature(CordOn.Value) : null;
            var age = Time.time - shotAt;
            var on = m != null || age < ShotOut + ShotBack;
            if (cord == null)
            {
                if (!on) return;
                cord = AttackFx.Line(transform, "HarpoonCord", AttackFx.Cord, 0.022f, 14);
            }
            cord.enabled = on;
            if (!on) { if (plug != null) Destroy(plug); return; }
            if (plug == null && PlugModel != null) plug = Hold(PlugModel).gameObject;
            var from = Muzzle;
            Vector3 to;
            if (m != null)
            {
                to = m.NosePoint(from);
                if (age < ShotOut) to = Vector3.Lerp(from, to, age / ShotOut);
                plugAt = to;
                if (Time.time >= nextCrackle)
                {
                    nextCrackle = Time.time + Random.Range(0.12f, 0.3f);
                    ElectricSpark.Burst(new Bounds(to, Vector3.one * 0.12f), 1);
                    ProtoAudio.PlayPitched(ProtoSound.Charge, to, 0.22f, 1.25f);
                }
            }
            else to = age < ShotOut ? Vector3.Lerp(from, shotTo, age / ShotOut) : Vector3.Lerp(shotTo, from, (age - ShotOut) / ShotBack);
            var way = to - from;
            if (plug != null && way.sqrMagnitude > 0.0001f) plug.transform.SetPositionAndRotation(to - way.normalized * 0.06f, Quaternion.LookRotation(way));
            AttackFx.Hang(cord, from, to - way.normalized * 0.06f, m != null ? 0.12f : 0.03f);
        }

        private void ShowSpark()
        {
            var on = Sparking.Value && Alive && interactor != null && nose != null;
            if (bolts[0] == null)
            {
                if (!on) return;
                for (var i = 0; i < bolts.Length; i++) bolts[i] = AttackFx.Line(transform, "Lightning", AttackFx.Bolt, i == 0 ? 0.045f : 0.018f, 16);
                boltLight = new GameObject("LightningGlow").AddComponent<Light>();
                boltLight.transform.SetParent(transform, false);
                boltLight.type = LightType.Point;
                boltLight.range = 6f;
                boltLight.shadows = LightShadows.None;
                boltLight.color = new Color(0.55f, 0.85f, 1f);
                hum = boltLight.gameObject.AddComponent<AudioSource>();
                hum.clip = ProtoAudio.Clip(ProtoSound.PuddleBuzz);
                hum.loop = true;
                hum.playOnAwake = false;
                hum.spatialBlend = 1f;
                hum.minDistance = 1.5f;
                hum.maxDistance = 22f;
                hum.volume = 0.7f;
                hum.pitch = 1.5f;
            }
            foreach (var b in bolts) b.enabled = on;
            boltLight.enabled = on;
            if (on != hum.isPlaying) { if (on) hum.Play(); else hum.Stop(); }
            if (!on || Time.time < nextJag) return;
            nextJag = Time.time + 0.035f;
            var hit = Aimed(SparkReach, SparkAngle, out var end);
            var from = nose.TipPosition;
            for (var i = 0; i < bolts.Length; i++) AttackFx.Jag(bolts[i], from, end + (i == 0 ? Vector3.zero : Random.insideUnitSphere * 0.2f), i == 0 ? 0.16f : 0.34f);
            boltLight.transform.position = Vector3.Lerp(from, end, 0.75f);
            boltLight.intensity = Random.Range(3f, 7f);
            if (hit != null && Random.value < 0.5f) ElectricSpark.Burst(new Bounds(end, Vector3.one * 0.3f), 1);
            if (Random.value < 0.25f) ProtoAudio.PlayPitched(ProtoSound.Spark, end, 0.35f, Random.Range(0.9f, 1.3f));
        }

        private void ClearAttackLooks()
        {
            if (tool != null) Destroy(tool.gameObject);
            if (plug != null) Destroy(plug);
        }
    }
}
