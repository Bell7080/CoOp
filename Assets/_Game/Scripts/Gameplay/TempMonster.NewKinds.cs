using System.Collections.Generic;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace CoOpHorror.Gameplay
{
    // The three creatures v0.27 added. None of them chases like the first three: each has its own brain here (host), on
    // top of the shared patrol, stun, drinking and death.
    //
    // Power strip ("plug me in"): it wants power, not people. With the transmitter more than half full it makes for the
    // ship; if the door is open it walks in, plugs itself into the transmitter and takes StealRate watts a
    // second. With the door shut it waits outside a while, then plugs into a lamp nearby. Everything it took is in its
    // body and comes back in its battery when it is drained to death. It only shoves whoever crowds it.
    //
    // Blanket ghost: feels only people who hide (in a wardrobe, under furniture, or crouched for HideFelt
    // seconds) within BlanketSense; somebody up and about only within arm's reach. It slips through the gap and
    // wraps itself round them: no moving, WrapDamage a second, until a teammate pulls it off or they thrash free.
    //
    // Boiling kettle: trots after the nearest person within KettleSense and comes to the boil over BoilSeconds; then it
    // whistles for half the map to hear, scalds whoever is within ScaldRange, and has to cool down. Drinking from it
    // takes it off the boil; it changes over to anybody who is closer.
    public sealed partial class TempMonster
    {
        private bool NewKind => Kind is CreatureKind.PowerStrip or CreatureKind.BlanketGhost or CreatureKind.KettleWalker || V36Kind;

        // Every peer: a clip held as long as this lasts (RigAnimator), or null.
        public string HeldClip => !IsSpawned ? null
            : IsTv ? TvClip   // (TempMonster.Tv)
            : V36Kind ? V36Clip   // (TempMonster.V36)
            : Kind == CreatureKind.PowerStrip && PluggedIn.Value ? "Plug"
            : Kind == CreatureKind.BlanketGhost && Mode.Value == CreatureMode.Latched ? "Wrap"
            : Kind == CreatureKind.KettleWalker && Whistling.Value ? "Boil" : null;

        private void ServerThinkNew()
        {
            switch (Kind)
            {
                case CreatureKind.PowerStrip: ServerThinkStrip(); break;
                case CreatureKind.BlanketGhost: ServerThinkBlanket(); break;
                case CreatureKind.KettleWalker: ServerThinkKettle(); break;
                default: ServerThinkV36(); break;
            }
        }

        private void ServerResetNew()
        {
            if (!IsServer || !IsSpawned) return;
            if (PluggedIn.Value) PluggedIn.Value = false;
            if (Mode.Value != CreatureMode.Dead) Loot.Value = 0f;
            Boil.Value = 0f;
            if (Whistling.Value) Whistling.Value = false;
            stripWaited = coolingUntil = whistleUntil = 0f;
            stripLamp = null;
            slipTarget = null;
            if (Slipping.Value) Slipping.Value = false;
            follow = null;
            ServerResetV36();
        }

        // Walks somewhere, or strolls when there is nowhere to go.
        private void ServerStroll()
        {
            if (investigating) investigating = false;
            ServerPatrol();
        }

        // ---------- power strip ----------

        public const float StealRate = 40f, StealStart = 0.5f, StealStop = 0.3f;
        public const float StripWait = 5f, StripLampRange = 16f, StripReach = 2.1f;
        public const float ShoveRange = 1.35f, ShoveCooldown = 2f;
        public const int ShoveDamage = 15;

        public readonly NetworkVariable<bool> PluggedIn = new(false);
        public readonly NetworkVariable<Vector3> PlugPoint = new(Vector3.zero);
        public readonly NetworkVariable<float> Loot = new(0f);     // watts it has stolen
        private float stripWaited, nextShove, nextLampLook;
        private PowerLamp stripLamp;
        private bool stealing;

        private void ServerThinkStrip()
        {
            ServerShoveClose();
            var ship = Transmitter.Instance;
            var usable = ship != null && ship.IsSpawned && ship.IsCharging && !Blackout;
            if (!usable) stealing = false;
            else if (ship.Fraction > StealStart) stealing = true;
            else if (ship.Fraction < StealStop) stealing = false;
            if (!stealing) { Unplug(); stripLamp = null; stripWaited = 0f; ServerStroll(); return; }

            var intake = ship.Intake != null ? ship.Intake.position : ship.transform.position + Vector3.up;
            if (!ShipShut || InsideShip(transform.position))
            {
                stripLamp = null;
                stripWaited = 0f;
                if (Flat(intake - transform.position).magnitude < StripReach && InsideShip(transform.position))
                {
                    Plug(intake);
                    var taken = Mathf.Min(StealRate * Time.deltaTime, ship.Stored.Value);
                    ship.Stored.Value -= taken;
                    Loot.Value += taken;
                    return;
                }
                Unplug();
                agent.speed = InvestigateSpeed * SurgeHaste;
                MoveTo(FloorNear(ship.transform.position, intake));
                return;
            }

            // shut out: a lamp will do for now
            if (stripLamp != null)
            {
                if (!stripLamp.Online) { stripLamp = null; stripWaited = 0f; Unplug(); return; }
                var under = stripLamp.BulbPosition;
                if (Flat(under - transform.position).magnitude < 1f)
                {
                    Plug(under);
                    var sip = Mathf.Min(StealRate * Time.deltaTime, stripLamp.Power.Value);
                    stripLamp.Power.Value -= sip;
                    Loot.Value += sip;
                    return;
                }
                Unplug();
                agent.speed = InvestigateSpeed * SurgeHaste;
                MoveTo(new Vector3(under.x, transform.position.y, under.z));
                return;
            }
            Unplug();
            var front = DoorPosition + Vector3.right * 1.8f;
            if (Flat(front - transform.position).magnitude > 1.5f)
            {
                agent.speed = InvestigateSpeed * SurgeHaste;
                MoveTo(front);
                return;
            }
            HaltAgent();
            FaceTowards(DoorPosition, 200f);
            stripWaited += Time.deltaTime;
            if (stripWaited < StripWait || Time.time < nextLampLook) return;
            nextLampLook = Time.time + 1f;
            var best = StripLampRange * StripLampRange;
            foreach (var device in InstalledDevice.Devices)
            {
                if (device is not PowerLamp lamp || !lamp.IsSpawned || !lamp.Online || InsideShip(lamp.transform.position)) continue;
                var d = (lamp.BulbPosition - transform.position).sqrMagnitude;
                if (d >= best || !NavMesh.SamplePosition(new Vector3(lamp.BulbPosition.x, transform.position.y, lamp.BulbPosition.z), out var floor, 0.9f, NavMesh.AllAreas)) continue;
                if (!Reachable(floor.position, out _)) continue;
                best = d;
                stripLamp = lamp;
            }
        }

        // The nearest spot on the floor to the transmitter's intake it can stand on.
        private static Vector3 FloorNear(Vector3 machine, Vector3 intake)
        {
            var side = Flat(intake - machine);
            var at = new Vector3(intake.x, machine.y, intake.z) + (side.sqrMagnitude > 0.01f ? side.normalized * 0.7f : Vector3.zero);
            return NavMesh.SamplePosition(at, out var hit, 2.5f, NavMesh.AllAreas) ? hit.position : at;
        }

        private void Plug(Vector3 point)
        {
            HaltAgent();
            FaceTowards(point, 300f);
            if (PluggedIn.Value) return;
            PlugPoint.Value = point;
            PluggedIn.Value = true;
            PlugFxRpc(point);
        }

        private void Unplug()
        {
            if (!PluggedIn.Value) return;
            PluggedIn.Value = false;
            nextRepath = 0f;
        }

        private void ServerShoveClose()
        {
            if (Time.time < nextShove) return;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var offset = p.transform.position - transform.position;
                if (Flat(offset).magnitude > ShoveRange || Mathf.Abs(offset.y) > 1.8f) continue;
                nextShove = Time.time + ShoveCooldown;
                p.ServerApplyDamage(ShoveDamage, (Flat(offset).sqrMagnitude > 0.01f ? Flat(offset).normalized : transform.forward) * 8f + Vector3.up * 2f, this);
                ShoveFxRpc();
                return;
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void PlugFxRpc(Vector3 at)
        {
            ProtoAudio.Play(ProtoSound.PlugIn, at, 0.9f);
            ElectricSpark.Burst(new Bounds(at, Vector3.one * 0.15f), 4);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShoveFxRpc()
        {
            ProtoAudio.PlayPitched(HitSound, transform.position + Vector3.up * 0.6f, 0.6f, 1.25f);
            if (HeldClip != null) return;
            var rig = GetComponentInChildren<RigAnimator>();
            if (rig != null) rig.PlayOnce(rig.AttackState, 0.7f);
        }

        // ---------- blanket ghost ----------

        public const float BlanketSense = 10f, BlanketNear = 2f, HideFelt = 8f;
        public const float WrapDamage = 4f;            // a second
        public const int WrapShakes = 20;
        public const float SlipFrom = 2.4f, SlipSeconds = 0.8f;

        // Sliding in under the furniture or through the gap of a door: cloth, it does not shove whoever is in there out.
        public readonly NetworkVariable<bool> Slipping = new(false);
        private void OnSlip(bool was, bool now)
        {
            var soft = now || Mode.Value == CreatureMode.Latched;
            if (hitboxes != null) hitboxes.SetTrigger(soft);
            if (body != null) body.isTrigger = soft;
        }

        private PlayerHealth slipTarget;
        private Vector3 slipStart;
        private float slipBegan, wrapDebt, nextFeel;
        private PlayerHealth felt;
        private static readonly Dictionary<ulong, float> LowSince = new();
        private static int lowFrame = -1;

        // Host: how long everybody has been crouched without getting up.
        private static void WatchLow()
        {
            if (lowFrame == Time.frameCount) return;
            lowFrame = Time.frameCount;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned) continue;
                var low = !p.IsDead.Value && p.TryGetComponent<FirstPersonController>(out var body) && body.Crouched.Value;
                if (!low) LowSince.Remove(p.NetworkObjectId);
                else if (!LowSince.ContainsKey(p.NetworkObjectId)) LowSince[p.NetworkObjectId] = Time.time;
            }
        }

        private static bool Hiding(PlayerHealth p) =>
            p.TryGetComponent<FirstPersonController>(out var body) && InHidingPlace(body)
            || LowSince.TryGetValue(p.NetworkObjectId, out var since) && Time.time - since >= HideFelt;

        private void ServerThinkBlanket()
        {
            WatchLow();
            if (Time.time >= nextFeel)
            {
                nextFeel = Time.time + 0.2f;
                PlayerHealth next = null;
                var best = float.MaxValue;
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value || Pinned(p.NetworkObjectId)) continue;
                    var offset = p.transform.position - transform.position;
                    if (Mathf.Abs(offset.y) > 2.5f) continue;
                    var d = Flat(offset).magnitude;
                    // (already on its way, it does not lose them for getting up a moment too late)
                    var reach = Hiding(p) ? BlanketSense : p == felt ? BlanketNear * 1.6f : BlanketNear;
                    if (d > reach || d >= best) continue;
                    best = d;
                    next = p;
                }
                if (next != null && felt == null) NoticeFxRpc();
                felt = next;
            }
            if (Chasing.Value != (felt != null)) Chasing.Value = felt != null;
            if (felt == null) { ServerStroll(); return; }
            agent.speed = ChaseSpeed * SurgeHaste;
            MoveTo(felt.transform.position);
            var gap = Flat(felt.transform.position - transform.position).magnitude;
            if (gap > SlipFrom || Time.time < nextAttack || !SameSide(felt)) return;
            if (AttackDelay > 0f)
            {
                if (prepUntil <= 0f) prepUntil = Time.time + AttackDelay;
                if (Time.time < prepUntil) { HaltAgent(); return; }
                prepUntil = 0f;
            }
            // through the gap: no path leads under a bed or into a wardrobe
            slipTarget = felt;
            Slipping.Value = true;
            slipStart = transform.position;
            slipBegan = Time.time;
            HaltAgent();
            agent.enabled = false;
            LungeFxRpc();
        }

        // Not through a wall of the building: the floor beside them is a short walk from here.
        private bool SameSide(PlayerHealth p)
        {
            if (!NavMesh.SamplePosition(p.transform.position + Vector3.down, out var beside, 2.2f, NavMesh.AllAreas)) return false;
            probe ??= new NavMeshPath();
            if (!agent.CalculatePath(beside.position, probe) || probe.status != NavMeshPathStatus.PathComplete) return false;
            var length = 0f;
            var corners = probe.corners;
            for (var i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length < SlipFrom + 1.6f;
        }

        // Host: sliding in. True while it does (its agent is off).
        private bool ServerTickSlip()
        {
            if (slipTarget == null) return false;
            var p = slipTarget;
            var gone = !p.IsSpawned || p.IsDead.Value || Pinned(p.NetworkObjectId) || Flat(p.transform.position - slipStart).magnitude > SlipFrom + 1.4f;
            if (Mode.Value != CreatureMode.Active || gone) { ServerSlipBack(); return Mode.Value == CreatureMode.Active; }
            var t = Mathf.Clamp01((Time.time - slipBegan) / SlipSeconds);
            var to = p.transform.position + Vector3.down;
            transform.position = Vector3.Lerp(slipStart, to, t * t * (3f - 2f * t));
            FaceTowards(to, 500f);
            if (t < 1f) return true;
            slipTarget = null;
            ServerWrap(p);
            Slipping.Value = false;
            return true;
        }

        private void ServerSlipBack()
        {
            slipTarget = null;
            Slipping.Value = false;
            nextAttack = Time.time + 1.5f;
            if (Mode.Value == CreatureMode.Dead) return;
            if (!NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas)) hit.position = slipStart;
            transform.position = hit.position;
            agent.enabled = true;
            agent.Warp(hit.position);
        }

        private void ServerWrap(PlayerHealth p)
        {
            victim = p;
            felt = null;
            Chasing.Value = false;
            shakes = passShakes = 0;
            pullProgress = wrapDebt = 0f;
            latchStart = Time.time;
            LatchedTo.Value = p.NetworkObjectId;
            Mode.Value = CreatureMode.Latched;
            PlaceWrapped();
            if (p.TryGetComponent<PlayerInteractor>(out var hands)) hands.ServerLetGoOfEverything();
            LatchFxRpc(p.OwnerClientId);
            if (PlayerItems.ServerStaticFur(p, this)) ServerRelease(true, -p.transform.forward);
        }

        // Over their head, whatever their posture.
        public const float WrapDrop = 0.77f + FirstPersonController.StandEyeY; // (0.23 m over the floor, whatever the mole's size)
        private void PlaceWrapped()
        {
            var eye = victim.TryGetComponent<FirstPersonController>(out var m) && m.AimPivot != null ? m.AimPivot.position : victim.transform.position + Vector3.up * 0.72f;
            transform.SetPositionAndRotation(eye + Vector3.down * WrapDrop, victim.transform.rotation);
        }

        private void ServerTickWrapped()
        {
            PlaceWrapped();
            wrapDebt += WrapDamage * Time.deltaTime;
            if (wrapDebt < WrapDamage) return;          // once a second
            wrapDebt -= WrapDamage;
            victim.ServerApplyDamage(Mathf.RoundToInt(WrapDamage), Vector3.zero, this);
            if (victim.IsDead.Value) ServerRelease(false, Vector3.zero);
        }

        // Every peer, after everything has moved: over the head of this peer's own copy of them.
        private bool wrapShown;
        private void UpdateWrapVisual()
        {
            if (Kind != CreatureKind.BlanketGhost) return;
            CacheRestPose();
            if (deathVisual == null) return;
            var nm = NetworkManager;
            if (IsSpawned && Mode.Value == CreatureMode.Latched && nm != null && nm.SpawnManager != null
                && nm.SpawnManager.SpawnedObjects.TryGetValue(LatchedTo.Value, out var who) && who != null)
            {
                wrapShown = true;
                var eye = who.TryGetComponent<FirstPersonController>(out var m) && m.AimPivot != null ? m.AimPivot.position : who.transform.position + Vector3.up * 0.72f;
                deathVisual.SetPositionAndRotation(eye + Vector3.down * WrapDrop, who.transform.rotation);
                return;
            }
            if (!wrapShown) return;
            wrapShown = false;
            deathVisual.localPosition = restPosition;
            deathVisual.localRotation = restRotation;
        }

        // The cloth itself, for the hem round the victim's own eyes (ScreenFx).
        public Texture ClothTexture
        {
            get
            {
                var skin = GetComponentInChildren<SkinnedMeshRenderer>();
                return skin != null && skin.sharedMaterial != null ? skin.sharedMaterial.mainTexture : null;
            }
        }

        // The local player is wrapped up: no walking, no jumping.
        public static bool LocalWrapped => LocalWrapper != null;
        public static TempMonster LocalWrapper
        {
            get
            {
                var me = PlayerInteractor.Local;
                if (me == null || !me.IsSpawned) return null;
                foreach (var m in All)
                    if (m != null && m.IsSpawned && m.Kind == CreatureKind.BlanketGhost && m.Mode.Value == CreatureMode.Latched && m.LatchedTo.Value == me.NetworkObjectId) return m;
                return null;
            }
        }

        // ---------- kettle ----------

        public const float KettleSense = 8f, BoilSeconds = 30f, WhistleSeconds = 3f, WhistleRadius = 40f;
        public const float ScaldRange = 2f, CoolSeconds = 20f, CoolByDrinking = 0.16f, KettleGap = 1.2f;
        public const int ScaldDamage = 15;

        public readonly NetworkVariable<float> Boil = new(0f);      // 0..1
        public readonly NetworkVariable<bool> Whistling = new(false);
        private PlayerHealth follow;
        private float whistleUntil, coolingUntil, nextFollowLook;
        public PlayerHealth Following => follow;

        private void ServerThinkKettle()
        {
            if (Whistling.Value)
            {
                HaltAgent();
                if (Time.time < whistleUntil) return;
                Whistling.Value = false;
                coolingUntil = Time.time + CoolSeconds;
            }
            if (Time.time < coolingUntil)
            {
                Boil.Value = Mathf.Clamp01((coolingUntil - Time.time) / CoolSeconds) * 0.6f;
                follow = null;
                HaltAgent();
                return;
            }
            if (Time.time >= nextFollowLook)
            {
                nextFollowLook = Time.time + 0.25f;
                PlayerHealth next = null;
                var best = KettleSense;
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                    var offset = p.transform.position - transform.position;
                    if (Mathf.Abs(offset.y) > 3f) continue;
                    var d = Flat(offset).magnitude - (p == follow ? 0.4f : 0f); // (does not dither between two)
                    if (d >= best || !Reachable(p.transform.position + Vector3.down, out _)) continue;
                    best = d;
                    next = p;
                }
                follow = next;
            }
            if (follow == null)
            {
                if (Boil.Value > 0f) Boil.Value = Mathf.Max(0f, Boil.Value - Time.deltaTime / BoilSeconds);
                ServerStroll();
                return;
            }
            Boil.Value = Mathf.Min(1f, Boil.Value + Time.deltaTime / BoilSeconds);
            if (Boil.Value >= 1f) { ServerWhistle(); return; }
            if (Flat(follow.transform.position - transform.position).magnitude > KettleGap)
            {
                agent.speed = ChaseSpeed * SurgeHaste;
                MoveTo(follow.transform.position + Vector3.down);
            }
            else
            {
                HaltAgent();
                FaceTowards(follow.transform.position, 300f);
            }
        }

        private void ServerWhistle()
        {
            HaltAgent();
            Whistling.Value = true;
            whistleUntil = Time.time + WhistleSeconds;
            Noise.Emit(transform.position, WhistleRadius, NoiseKind.Bang);
            var from = transform.position + Vector3.up * 0.9f;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var offset = p.transform.position - transform.position;
                if (Flat(offset).magnitude > ScaldRange || Mathf.Abs(offset.y - 1f) > 1.6f) continue;
                if (SkinnedHitboxes.Linecast(from, p.transform.position, transform, p.transform, out _)) continue; // (behind a wall)
                p.ServerApplyDamage(ScaldDamage, Flat(offset).normalized * 4f + Vector3.up * 2f, this);
            }
        }

        private void ServerCoolDown(float dt)
        {
            if (Kind != CreatureKind.KettleWalker || Whistling.Value || Time.time < coolingUntil) return;
            Boil.Value = Mathf.Max(0f, Boil.Value - CoolByDrinking * dt);
        }

        // ---------- every peer: what it looks and sounds like ----------

        private AudioSource loopA, loopB;
        private ParticleSystem steam;
        private LineRenderer cable;
        private static Material cableMaterial;
        private float nextArc;

        private void UpdateNewFx()
        {
            if (!NewKind) return;
            if (V36Kind) { UpdateV36Fx(); return; }
            var alive = IsSpawned && !PoweredDown;
            switch (Kind)
            {
                case CreatureKind.PowerStrip:
                    var plugged = alive && PluggedIn.Value;
                    KindLoop(ref loopA, ProtoSound.StripDrain, plugged ? 0.6f : 0f, 1f, 24f);
                    ShowCable(plugged);
                    break;
                case CreatureKind.BlanketGhost:
                    var on = alive && Mode.Value != CreatureMode.Stunned;
                    KindLoop(ref loopA, ProtoSound.BlanketHum, on ? Mode.Value == CreatureMode.Latched ? 0.55f : Chasing.Value ? 0.4f : 0.22f : 0f, Chasing.Value ? 1.15f : 1f, 16f);
                    break;
                case CreatureKind.KettleWalker:
                    var boil = alive ? Boil.Value : 0f;
                    KindLoop(ref loopA, ProtoSound.KettleBoil, 0.55f * Mathf.Clamp01(boil * 1.3f), 0.8f + 0.4f * boil, 20f);
                    // thin and uncertain in the last seconds, then all of it
                    var pipe = alive && Whistling.Value ? 1f : Mathf.Clamp01((boil - 0.85f) / 0.15f) * 0.2f;
                    KindLoop(ref loopB, ProtoSound.KettleWhistle, coolingShown ? 0f : pipe, alive && Whistling.Value ? 1.1f : 0.85f, 48f);
                    coolingShown = alive && !Whistling.Value && (coolingShown ? boil > 0.02f : wasWhistling);
                    wasWhistling = alive && Whistling.Value;
                    ShowSteam(alive ? Whistling.Value ? 1f : boil * boil * 0.6f : 0f);
                    break;
            }
        }

        private bool coolingShown, wasWhistling;

        private void KindLoop(ref AudioSource source, ProtoSound sound, float volume, float pitch, float reach)
        {
            if (source == null)
            {
                if (volume <= 0f) return;
                var go = new GameObject("Loop_" + sound);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * 0.9f;
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = reach > 40f ? 4f : 1.6f;
                source.maxDistance = reach;
                source.dopplerLevel = 0f;
                source.clip = ProtoAudio.Clip(sound);
                source.volume = 0f;
            }
            source.volume = Mathf.MoveTowards(source.volume, volume * 0.68f, Time.deltaTime * 2.5f);
            source.pitch = pitch;
            if (source.volume > 0f && !source.isPlaying && source.clip != null) source.Play();
            else if (source.volume <= 0f && source.isPlaying) source.Stop();
        }

        // Steam out of the spout and from under the lid.
        private void ShowSteam(float amount)
        {
            if (steam == null)
            {
                if (amount <= 0f) return;
                var go = new GameObject("Steam");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 1.22f, 0.4f);
                go.transform.localRotation = Quaternion.Euler(-65f, 0f, 0f);
                steam = go.AddComponent<ParticleSystem>();
                steam.Stop();
                var main = steam.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.3f);
                main.gravityModifier = -0.03f;
                main.maxParticles = 160;
                var shape = steam.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 16f;
                shape.radius = 0.04f;
                var size = steam.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.2f));
                var fade = steam.colorOverLifetime;
                fade.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                fade.color = g;
                var look = steam.GetComponent<ParticleSystemRenderer>();
                look.sharedMaterial = TelekinesisAura.Mist;
                look.shadowCastingMode = ShadowCastingMode.Off;
                look.receiveShadows = false;
                steam.Play();
            }
            var emission = steam.emission;
            emission.rateOverTime = amount <= 0.01f ? 0f : 4f + 60f * amount;
            var m = steam.main;
            m.startColor = new Color(0.85f, 0.87f, 0.88f, 0.1f + 0.2f * amount);
        }

        // The lead between its raised plugs and what it is plugged into.
        private void ShowCable(bool on)
        {
            if (cable == null)
            {
                if (!on) return;
                var go = new GameObject("PlugLead");
                go.transform.SetParent(transform, false);
                cable = go.AddComponent<LineRenderer>();
                cable.positionCount = 12;
                cable.widthMultiplier = 0.03f;
                cable.shadowCastingMode = ShadowCastingMode.Off;
                cable.receiveShadows = false;
                if (cableMaterial == null)
                {
                    cableMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "PlugLead (runtime)" };
                    cableMaterial.SetColor(BaseColor, new Color(0.26f, 0.24f, 0.19f));
                }
                cable.sharedMaterial = cableMaterial;
            }
            cable.enabled = on;
            if (!on) return;
            var from = transform.position + Vector3.up * 1.72f;
            var to = PlugPoint.Value;
            for (var i = 0; i < cable.positionCount; i++)
            {
                var t = i / (cable.positionCount - 1f);
                cable.SetPosition(i, Vector3.Lerp(from, to, t) + Vector3.down * (0.22f * Mathf.Sin(t * Mathf.PI)) + new Vector3(Mathf.Sin(Time.time * 9f + t * 8f), 0f, Mathf.Cos(Time.time * 7f + t * 6f)) * (0.012f * Mathf.Sin(t * Mathf.PI)));
            }
            if (Time.time < nextArc) return;
            nextArc = Time.time + Random.Range(0.4f, 1.1f);
            ElectricSpark.Burst(new Bounds(to, Vector3.one * 0.12f), 1);
        }
    }
}
