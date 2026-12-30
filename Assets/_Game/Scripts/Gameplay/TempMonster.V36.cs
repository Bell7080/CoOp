using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Map;
using CoOpHorror.Player;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace CoOpHorror.Gameplay
{
    // The four creatures v0.36 added, in the way of TempMonster.NewKinds: a brain of its own each (host), on top of the
    // shared patrol, stun, drinking and death. None of them shares its way of finding people, or what it does to
    // them, with another creature.
    //
    // Snap camera (grade 1): a narrow view (SnapHalfAngle, SnapSight). Whoever it sees it aims at, charging its flash
    // for AimSeconds: get out of its sight and there is no picture. The flash blinds whoever looks at it (briefly
    // whoever looks away) and marks them for MarkSeconds, when the hunters nearby know where they are. It never hurts.
    //
    // Microwave (grade 2): stops and turns on the spot like a lighthouse. Somebody with power in the tank caught in
    // its light is heated while they stay in it: after HeatSeconds the tank bursts (half of it lands on the floor).
    // Step behind something, or pour the power out: it takes no notice of an empty tank.
    //
    // Vacuum (grade 2): a rival. It goes about the building drinking the appliances (up to EatMost watts), comes for the
    // sound of a drink from twice as far as the others, and drinks from a player's tank at a distance. A nose on it
    // slows that down, two noses at once choke it: it coughs half of its loot up. What it holds is all in its battery.
    //
    // Clock man (grade 3): moves only while nobody looks at it, and a camera counts. One pair of eyes holds it for
    // HoldAlone seconds, then it takes a lurch; two pairs hold it for good. On its hour it chimes and is somewhere
    // else. Whoever it catches is locked up in its case until a teammate opens the door, or they rattle it open.
    public sealed partial class TempMonster
    {
        private bool V36Kind => Kind is CreatureKind.SnapCamera or CreatureKind.MicrowaveWalker or CreatureKind.VacuumBeast or CreatureKind.ClockMan;

        private string V36Clip => Mode.Value == CreatureMode.Latched ? "Jail"
            : Mode.Value != CreatureMode.Active ? null
            : Kind switch
            {
                CreatureKind.SnapCamera when Aiming.Value => "Aim",
                CreatureKind.MicrowaveWalker when Scanning.Value => "Cook",
                CreatureKind.VacuumBeast when Hose.Value != NoVictim => "Suck",
                CreatureKind.ClockMan when Watched.Value => "Frozen",
                _ => null,
            };

        private void ServerThinkV36()
        {
            switch (Kind)
            {
                case CreatureKind.SnapCamera: ServerThinkSnap(); break;
                case CreatureKind.MicrowaveWalker: ServerThinkMicrowave(); break;
                case CreatureKind.VacuumBeast: ServerThinkVacuum(); break;
                case CreatureKind.ClockMan: ServerThinkClock(); break;
            }
        }

        private void ServerResetV36()
        {
            if (Aiming.Value) Aiming.Value = false;
            if (Scanning.Value) Scanning.Value = false;
            Cooking.Value = Hose.Value = NoVictim;
            CookHeat.Value = Strain.Value = 0f;
            if (Watched.Value) Watched.Value = false;
            snapTarget = cookTarget = prey = grabTarget = null;
            food = null;
            marks.Clear();
            eaten = tugFor = gazeFor = 0f;
            drainHeardUntil = lurchUntil = chimeAt = 0f;
            nextSnap = Time.time + 2f;
            scanFrom = Time.time + 6f;
            nextChime = Time.time + ChimeEvery;
        }

        // ---------- shared ----------

        // Nothing solid between a point on it and somebody's body.
        private bool ClearTo(Vector3 from, PlayerHealth p)
        {
            var crouched = p.TryGetComponent<FirstPersonController>(out var b) && b.IsSpawned && b.Crouched.Value;
            var to = SightPoint(p, crouched);
            return !SkinnedHitboxes.Linecast(from, to, transform, p.transform, out _) && !SteamVent.Blocks(from, to) && !SwingDoor.InClosedWardrobe(p.transform.position);
        }

        private static bool Free(PlayerHealth p) => p != null && p.IsSpawned && !p.IsDead.Value && !Pinned(p.NetworkObjectId);

        private static float Watts(PlayerHealth p) => p.TryGetComponent<PlayerNose>(out var tank) ? tank.Energy.Value : 0f;

        // This spot is on the picture somebody has in front of them (a 16:9 view, 70 degrees high).
        private const float ViewTanV = 0.7f, ViewTanH = 1.245f;
        private static bool OnScreen(Vector3 eye, Quaternion aim, Vector3 spot, float tanH, float tanV)
        {
            var d = Quaternion.Inverse(aim) * (spot - eye);
            return d.z > 0.05f && Mathf.Abs(d.x) <= d.z * tanH && Mathf.Abs(d.y) <= d.z * tanV;
        }

        private static bool LooksAt(PlayerHealth p, Vector3 spot) =>
            p.TryGetComponent<PlayerInteractor>(out var aim) && OnScreen(aim.EyePosition, aim.AimRotation, spot, ViewTanH, ViewTanV);

        // ---------- snap camera ----------

        public const float SnapSight = 15f, SnapHalfAngle = 28f, AimSeconds = 1.4f, SnapEvery = 14f;
        public const float BlindSeconds = 3f, BlindTurnedAway = 0.8f;
        public const float MarkSeconds = 12f, MarkReach = 25f;

        public readonly NetworkVariable<bool> Aiming = new(false);
        private PlayerHealth snapTarget;
        private float snapAt, nextSnap, snapLost, nextSnapLook, scurryUntil, nextMarkCall;
        private readonly List<(PlayerHealth who, float until)> marks = new();

        private Vector3 LensPoint => transform.position + transform.up * EyeHeight + transform.forward * 0.25f;

        private bool InPicture(PlayerHealth p, float range, float halfAngle)
        {
            if (p == null || !p.IsSpawned || p.IsDead.Value) return false;
            var offset = p.transform.position - transform.position;
            return offset.magnitude <= range && Vector3.Angle(Flat(transform.forward), Flat(offset)) <= halfAngle && ClearTo(LensPoint, p);
        }

        private void ServerThinkSnap()
        {
            ServerTickMarks();
            if (snapTarget != null)
            {
                HaltAgent();
                var there = snapTarget.IsSpawned && !snapTarget.IsDead.Value;
                if (there) FaceTowards(snapTarget.transform.position, 120f);
                snapLost = there && InPicture(snapTarget, SnapSight + 2f, 50f) ? 0f : snapLost + Time.deltaTime;
                if (snapLost > 0.3f) { ServerLowerCamera(2.5f); return; }
                if (Time.time >= snapAt) ServerFlash();
                return;
            }
            if (Time.time >= nextSnap && Time.time >= nextSnapLook)
            {
                nextSnapLook = Time.time + 0.15f;
                var best = float.MaxValue;
                foreach (var p in PlayerHealth.All)
                {
                    if (!Free(p)) continue;
                    var d = (p.transform.position - transform.position).sqrMagnitude;
                    if (d >= best || !InPicture(p, SnapSight, SnapHalfAngle)) continue;
                    best = d;
                    snapTarget = p;
                }
                if (snapTarget != null)
                {
                    HaltAgent();
                    snapAt = Time.time + AimSeconds + AttackDelay;
                    snapLost = 0f;
                    Aiming.Value = true;
                    ChargeFxRpc();
                    return;
                }
            }
            ServerStroll();
            var scurry = Time.time < scurryUntil;   // (off it goes with its picture)
            if (scurry) agent.speed = ChaseSpeed * SurgeHaste;
            if (Chasing.Value != scurry) Chasing.Value = scurry;
        }

        private void ServerLowerCamera(float wait)
        {
            snapTarget = null;
            Aiming.Value = false;
            nextSnap = Time.time + wait;
        }

        private void ServerFlash()
        {
            foreach (var p in PlayerHealth.All)
            {
                if (!InPicture(p, SnapSight + 2f, 45f)) continue;
                marks.RemoveAll(m => m.who == p);
                marks.Add((p, Time.time + MarkSeconds));
                PhotoRpc(LooksAt(p, LensPoint) ? BlindSeconds : BlindTurnedAway, RpcTarget.Single(p.OwnerClientId, RpcTargetUse.Temp));
            }
            ServerLowerCamera(SnapEvery);
            scurryUntil = Time.time + 5f;
            patrolUntil = 0f;
            nextMarkCall = 0f;
            FlashFxRpc();
        }

        // Whoever is in the picture: the hunters round about know where they are, for as long as the mark lasts.
        private void ServerTickMarks()
        {
            marks.RemoveAll(m => m.who == null || !m.who.IsSpawned || m.who.IsDead.Value || Time.time >= m.until);
            if (marks.Count == 0 || Time.time < nextMarkCall) return;
            nextMarkCall = Time.time + 1f;
            foreach (var (p, _) in marks)
                foreach (var m in All)
                    if (m != null && m != this) m.ServerHearAlarmOn(p, MarkReach);
        }

        public int MarkCount => marks.Count;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ChargeFxRpc() => ProtoAudio.Play(ProtoSound.CameraCharge, transform.position + Vector3.up * EyeHeight, 0.9f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void FlashFxRpc()
        {
            ProtoAudio.Play(ProtoSound.CameraFlash, transform.position + Vector3.up * EyeHeight, 1f);
            flashedAt = Time.time;
            var rig = GetComponentInChildren<RigAnimator>();
            if (rig != null) rig.PlayOnce(rig.AttackState, 0.6f);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void PhotoRpc(float seconds, RpcParams rpcParams = default)
        {
            ScreenFx.Blind(seconds);
            ItemHud.Notice(GameText.Get("creature.photo"), true);
        }

        private float flashedAt = -10f;
        private Light flashLamp;

        private void UpdateFlashLamp()
        {
            var left = 1f - (Time.time - flashedAt) / 0.35f;
            if (left <= 0f && flashLamp == null) return;
            if (flashLamp == null) flashLamp = Lamp("FlashLamp", LightType.Point, new Vector3(0f, EyeHeight, 0.45f), new Color(0.92f, 0.96f, 1f), 16f);
            flashLamp.enabled = left > 0f;
            flashLamp.intensity = 14f * Mathf.Clamp01(left) * Mathf.Clamp01(left);
        }

        private Light Lamp(string name, LightType type, Vector3 at, Color color, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.localPosition = at;
            l.type = type;
            l.color = color;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // ---------- microwave ----------

        public const float ScanTurn = 45f, ScanSeconds = 16f, ScanRest = 9f;    // a full turn takes 8 s
        public const float BeamRange = 20f, BeamCone = 10f, BeamFollow = 50f;
        public const float HeatSeconds = 3.5f, HeatLeast = 20f, BurstShare = 0.5f, CookRest = 6f;

        public readonly NetworkVariable<bool> Scanning = new(false);
        public readonly NetworkVariable<ulong> Cooking = new(NoVictim);
        public readonly NetworkVariable<float> CookHeat = new(0f);     // 0..1
        private PlayerHealth cookTarget;
        private float scanFrom, scanTo, cookLost;
        private Vector3 WindowPoint => transform.position + transform.up * 1.15f + transform.forward * 0.3f;

        // In the light: this near the middle of the beam, nothing in between, something in the tank to heat.
        private bool InBeam(PlayerHealth p, float cone)
        {
            if (!Free(p) || Watts(p) < HeatLeast) return false;
            var offset = p.transform.position - transform.position;
            if (offset.magnitude > BeamRange || Mathf.Abs(offset.y - 1f) > 3f) return false;
            // (close by a body fills more of it)
            var spread = cone + Mathf.Atan2(0.3f, Mathf.Max(0.3f, Flat(offset).magnitude)) * Mathf.Rad2Deg;
            return Vector3.Angle(Flat(transform.forward), Flat(offset)) <= spread && ClearTo(WindowPoint, p);
        }

        private void ServerThinkMicrowave()
        {
            if (!Scanning.Value)
            {
                ServerStroll();
                if (Time.time < scanFrom) return;
                Scanning.Value = true;
                scanTo = Time.time + ScanSeconds;
            }
            HaltAgent();
            if (cookTarget == null)
            {
                if (Time.time >= scanTo) { ServerCloseOven(ScanRest); return; }
                transform.Rotate(0f, ScanTurn * SurgeHaste * Time.deltaTime, 0f);
                foreach (var p in PlayerHealth.All)
                {
                    if (!InBeam(p, BeamCone)) continue;
                    cookTarget = p;
                    cookLost = 0f;
                    Cooking.Value = p.NetworkObjectId;
                    NoticeFxRpc();
                    break;
                }
                if (cookTarget == null) return;
            }
            if (!Free(cookTarget) || Watts(cookTarget) < HeatLeast) { ServerLetCool(); return; }
            FaceTowards(cookTarget.transform.position, BeamFollow * SurgeHaste);
            if (InBeam(cookTarget, BeamCone))
            {
                cookLost = 0f;
                CookHeat.Value = Mathf.Min(1f, CookHeat.Value + Time.deltaTime / (HeatSeconds + AttackDelay));
                if (CookHeat.Value >= 1f) ServerDing();
                return;
            }
            cookLost += Time.deltaTime;
            CookHeat.Value = Mathf.Max(0f, CookHeat.Value - Time.deltaTime / 2f);
            if (cookLost > 1.5f) ServerLetCool();
        }

        private void ServerLetCool()
        {
            cookTarget = null;
            Cooking.Value = NoVictim;
            CookHeat.Value = 0f;
        }

        private void ServerCloseOven(float rest)
        {
            ServerLetCool();
            Scanning.Value = false;
            scanFrom = Time.time + rest;
        }

        private void ServerDing()
        {
            var p = cookTarget;
            ServerCloseOven(CookRest);
            var away = Flat(p.transform.position - transform.position).normalized;
            if (p.TryGetComponent<PlayerNose>(out var tank)) tank.ServerLeak(BurstShare);
            p.ServerApplyDamage(AttackDamage, away * 5f + Vector3.up * 3f, this);
            DingFxRpc(p.transform.position, p.OwnerClientId);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void DingFxRpc(Vector3 at, ulong client)
        {
            ProtoAudio.Play(ProtoSound.MicrowaveDing, transform.position + Vector3.up * 1.2f, 1f);
            ProtoAudio.PlayPitched(ProtoSound.Splat, at, 0.9f, 0.8f);
            ElectricSpark.Burst(new Bounds(at, Vector3.one * 0.5f), 6);
            var rig = GetComponentInChildren<RigAnimator>();
            if (rig != null) rig.PlayOnce(rig.AttackState, 0.7f);
            if (NetworkManager != null && client == NetworkManager.LocalClientId) CrashIntro.Scare(0.4f, 0.6f);
        }

        // 0..1: how hot the local player's tank is (ScreenFx).
        public static float LocalHeat
        {
            get
            {
                var me = PlayerInteractor.Local;
                if (me == null || !me.IsSpawned) return 0f;
                var heat = 0f;
                foreach (var m in All)
                    if (m != null && m.IsSpawned && m.Kind == CreatureKind.MicrowaveWalker && m.Cooking.Value == me.NetworkObjectId) heat = Mathf.Max(heat, m.CookHeat.Value);
                return heat;
            }
        }

        private Light beamLamp, ovenLamp;

        private void UpdateBeam(bool on)
        {
            if (beamLamp == null)
            {
                if (!on) return;
                beamLamp = Lamp("Beam", LightType.Spot, new Vector3(0f, 1.15f, 0.32f), new Color(1f, 0.82f, 0.4f), BeamRange + 2f);
                beamLamp.transform.localRotation = Quaternion.Euler(3f, 0f, 0f);
                beamLamp.spotAngle = BeamCone * 2f + 8f;
                beamLamp.innerSpotAngle = BeamCone * 2f - 4f;
                beamLamp.shadows = LightShadows.Hard;      // (what the light does not reach, it does not see)
                ovenLamp = Lamp("Oven", LightType.Point, new Vector3(0f, 1.2f, 0.5f), new Color(1f, 0.78f, 0.36f), 2.2f);
            }
            beamLamp.enabled = ovenLamp.enabled = on;
            ShowShaft(on);
            if (!on) return;
            var hot = CookHeat.Value;
            beamLamp.color = Color.Lerp(new Color(1f, 0.82f, 0.4f), new Color(1f, 0.38f, 0.12f), hot);
            beamLamp.intensity = Mathf.Lerp(45f, 110f, hot);
            ovenLamp.intensity = Mathf.Lerp(1.4f, 3.5f, hot);
        }

        // The beam in the air, so that anybody can see from the side where it is and where it stops (at the first wall in
        // its way). The screen pass draws it over the dark (WorldVision.hlsl, ElecBeams): this only says where it is.
        private const int BeamsShown = 3;           // ELEC_MAX_BEAMS
        private static readonly List<TempMonster> Beams = new();
        private static readonly Vector4[] beamFrom = new Vector4[BeamsShown], beamAlong = new Vector4[BeamsShown], beamTint = new Vector4[BeamsShown];
        private static readonly int BeamFromId = Shader.PropertyToID("_ElecBeams"), BeamAlongId = Shader.PropertyToID("_ElecBeamDirs"),
            BeamTintId = Shader.PropertyToID("_ElecBeamTints"), BeamCountId = Shader.PropertyToID("_ElecBeamCount");
        private float beamReach, nextBeamCast;

        private void ShowShaft(bool on)
        {
            if (on != Beams.Contains(this)) { if (on) Beams.Add(this); else Beams.Remove(this); }
            else if (!on) return;
            if (on && Time.time >= nextBeamCast)
            {
                nextBeamCast = Time.time + 0.05f;
                var t = beamLamp.transform;
                beamReach = 0f;
                for (var i = -1; i <= 1; i++)
                    beamReach = Mathf.Max(beamReach, Physics.Raycast(t.position, Quaternion.AngleAxis(i * BeamCone * 0.5f, Vector3.up) * t.forward, out var hit, BeamRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : BeamRange);
            }
            var n = 0;
            foreach (var m in Beams)
            {
                if (n == BeamsShown) break;
                if (m == null || m.beamLamp == null) continue;
                Vector4 from = m.beamLamp.transform.position, along = m.beamLamp.transform.forward, tint = m.beamLamp.color;
                from.w = m.beamReach;
                along.w = Mathf.Tan((BeamCone + 1.5f) * Mathf.Deg2Rad);
                tint.w = Mathf.Lerp(0.26f, 0.45f, m.CookHeat.Value);
                beamFrom[n] = from;
                beamAlong[n] = along;
                beamTint[n++] = tint;
            }
            Shader.SetGlobalVectorArray(BeamFromId, beamFrom);
            Shader.SetGlobalVectorArray(BeamAlongId, beamAlong);
            Shader.SetGlobalVectorArray(BeamTintId, beamTint);
            Shader.SetGlobalFloat(BeamCountId, n);
        }

        // ---------- vacuum ----------

        public const float EatRate = 25f, EatMost = 600f, EatLeast = 15f, EatReach = 1.7f, EatSearch = 40f;
        public const float SipRate = 30f, SipTugged = 12f, SipRange = 5f, SipSeconds = 6f, SipRest = 5f, SipLeast = 25f;
        public const float ChokeAfter = 1.5f, ChokeSpill = 0.5f, BiteRange = 1.35f, BiteEvery = 2.6f, DrainHeardFor = 20f;

        // What is at the other end of the suction: an appliance or a player (NoVictim: nothing).
        public readonly NetworkVariable<ulong> Hose = new(NoVictim);
        private PlayerHealth prey;
        private Appliance food;
        private float eaten, tugFor, drainHeardUntil, sipUntil, nextSip, nextPreyLook, nextFoodLook, nextBiteAt;
        private Vector3 drainHeard;
        public float Eaten => eaten;

        // (from OnNoise) somebody else is drinking: it hears that from twice as far as any other creature.
        private void ServerHearDrain(Vector3 at)
        {
            if (Kind != CreatureKind.VacuumBeast) return;
            drainHeard = at;
            drainHeardUntil = Time.time + DrainHeardFor;
        }

        private int NosesOnIt()
        {
            var n = 0;
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsSpawned && !p.IsDead.Value && p.TryGetComponent<PlayerNose>(out var nose) && nose.Attached.Value == NetworkObjectId && nose.Flow.Value == PlayerNose.FlowIn) n++;
            return n;
        }

        private void LetHoseGo()
        {
            if (Hose.Value != NoVictim) Hose.Value = NoVictim;
        }

        private void ServerThinkVacuum()
        {
            var noses = NosesOnIt();
            tugFor = noses >= 2 ? tugFor + Time.deltaTime : 0f;
            if (tugFor >= ChokeAfter) { ServerChoke(); return; }
            ServerBiteClose();

            if (Time.time >= nextPreyLook)
            {
                nextPreyLook = Time.time + 0.15f;
                var had = prey;
                prey = null;
                var best = float.MaxValue;
                if (Time.time >= nextSip)
                    foreach (var p in PlayerHealth.All)
                    {
                        if (!Free(p) || Watts(p) < (p == had ? 1f : SipLeast)) continue;
                        var offset = p.transform.position - transform.position;
                        var d = Flat(offset).magnitude;
                        if (d > SipRange + (p == had ? 1f : 0f) || Mathf.Abs(offset.y - 1f) > 2f || d >= best || !ClearTo(transform.position + Vector3.up * EyeHeight, p)) continue;
                        best = d;
                        prey = p;
                    }
                if (prey != null && had == null) { sipUntil = Time.time + SipSeconds; NoticeFxRpc(); }
                else if (prey == null && had != null) nextSip = Time.time + 1.5f;
            }
            if (prey != null)
            {
                HaltAgent();
                FaceTowards(prey.transform.position, 200f);
                if (Time.time >= sipUntil) { prey = null; nextSip = Time.time + SipRest; LetHoseGo(); return; }
                Hose.Value = prey.NetworkObjectId;
                if (prey.TryGetComponent<PlayerNose>(out var tank)) Loot.Value += tank.ServerTake((noses > 0 ? SipTugged : SipRate) * Time.deltaTime);
                return;
            }

            if (Time.time < drainHeardUntil)
            {
                LetHoseGo();
                food = null;
                agent.speed = InvestigateSpeed * SurgeHaste;
                MoveTo(drainHeard);
                if (Flat(drainHeard - transform.position).magnitude < 2f || (!agent.pathPending && agent.remainingDistance < 0.6f)) drainHeardUntil = 0f;
                return;
            }

            if (eaten < EatMost && (food == null || !Edible(food)) && Time.time >= nextFoodLook)
            {
                nextFoodLook = Time.time + 2f;
                food = ServerFindFood();
            }
            if (eaten >= EatMost || food == null || !Edible(food)) { LetHoseGo(); food = null; ServerStroll(); return; }
            if (Flat(food.transform.position - transform.position).magnitude < EatReach || (Flat(food.transform.position - transform.position).magnitude < EatReach + 1f && !agent.pathPending && agent.hasPath && agent.remainingDistance < 0.5f))
            {
                HaltAgent();
                FaceTowards(food.transform.position, 200f);
                Hose.Value = food.NetworkObjectId;
                var sip = food.ServerSuckedDry(Mathf.Min(EatRate * Time.deltaTime, EatMost - eaten));
                eaten += sip;
                Loot.Value += sip;
                return;
            }
            LetHoseGo();
            agent.speed = PatrolSpeed * 1.2f * SurgeHaste;
            MoveTo(food.transform.position);
        }

        private static bool Edible(Appliance a) =>
            a != null && a.IsSpawned && !a.Overcharged.Value && a.Power.Value > EatLeast
            && (StageDirector.Instance == null || !StageDirector.Instance.JobNeeds(a));

        private static readonly List<Appliance> Menu = new();
        private Appliance ServerFindFood()
        {
            Menu.Clear();
            foreach (var a in Appliance.All)
                if (Edible(a) && (a.transform.position - transform.position).sqrMagnitude < EatSearch * EatSearch && !InsideShip(a.transform.position)) Menu.Add(a);
            var here = transform.position;
            Menu.Sort((a, b) => (a.transform.position - here).sqrMagnitude.CompareTo((b.transform.position - here).sqrMagnitude));
            for (var i = 0; i < Menu.Count && i < 6; i++)
            {
                var at = Menu[i].transform.position;
                if (Reachable(at, out var floor) && Flat(floor - at).magnitude < EatReach + 0.6f && Mathf.Abs(floor.y - at.y) < 2f) return Menu[i];
            }
            return null;
        }

        private void ServerBiteClose()
        {
            if (Time.time < nextBiteAt) return;
            foreach (var p in PlayerHealth.All)
            {
                if (!Free(p)) continue;
                var offset = p.transform.position - transform.position;
                if (Flat(offset).magnitude > BiteRange || Mathf.Abs(offset.y - 1f) > 1.6f || Vector3.Angle(Flat(transform.forward), Flat(offset)) > 80f) continue;
                nextBiteAt = Time.time + BiteEvery + AttackDelay;
                Slam(p, offset, 6f, 2.5f);
                return;
            }
        }

        // Two noses pulling at once: it coughs up half of what it holds, and has to sit down.
        private void ServerChoke()
        {
            var up = Loot.Value * ChokeSpill;
            tugFor = 0f;
            prey = null;
            LetHoseGo();
            if (PowerPuddle.ServerSpill(transform.position + transform.forward * 0.9f + Vector3.up * 0.5f, up) != null) Loot.Value -= up;
            nextSip = Time.time + senses.StunSeconds + SipRest;
            ChokeFxRpc();
            ServerStun(senses.StunSeconds);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ChokeFxRpc()
        {
            ProtoAudio.PlayPitched(ProtoSound.Splat, transform.position + Vector3.up, 1f, 0.7f);
            ProtoAudio.PlayPitched(ProtoSound.Gulp, transform.position + Vector3.up, 0.9f, 0.6f);
        }

        // The power on its way into its mouth.
        private LineRenderer stream;
        private Transform mouth;
        private static Material streamMaterial;

        private void ShowStream(bool on)
        {
            NetworkObject from = null;
            on = on && NetworkManager != null && NetworkManager.SpawnManager != null && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(Hose.Value, out from) && from != null;
            if (stream == null)
            {
                if (!on) return;
                stream = new GameObject("Suction").AddComponent<LineRenderer>();
                stream.transform.SetParent(transform, false);
                stream.positionCount = 14;
                stream.shadowCastingMode = ShadowCastingMode.Off;
                stream.receiveShadows = false;
                stream.widthCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.6f, 0.05f), new Keyframe(1f, 0.09f));
                if (streamMaterial == null)
                {
                    streamMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Suction (runtime)" };
                    streamMaterial.SetColor(BaseColor, new Color(0.62f, 1f, 0.9f));
                }
                stream.sharedMaterial = streamMaterial;
                foreach (var t in GetComponentsInChildren<Transform>()) if (t.name == "Head") mouth = t;
            }
            stream.enabled = on;
            if (!on) return;
            var a = from.transform.position + Vector3.up * (from.TryGetComponent<PlayerHealth>(out _) ? -0.45f : 0.12f);
            var b = mouth != null ? mouth.position + transform.forward * 0.16f : transform.position + transform.up * EyeHeight + transform.forward * 0.6f;
            for (var i = 0; i < stream.positionCount; i++)
            {
                var t = i / (stream.positionCount - 1f);
                var loose = Mathf.Sin(t * Mathf.PI);
                stream.SetPosition(i, Vector3.Lerp(a, b, t) + (transform.right * Mathf.Sin(t * 11f - Time.time * 17f) + Vector3.up * Mathf.Cos(t * 9f - Time.time * 14f)) * (0.07f * loose));
            }
        }

        // ---------- clock man ----------

        public const float GazeRange = 25f, HoldAlone = 10f, LurchSeconds = 1f, ClockSense = 25f;
        public const float GrabRange = 1.5f, GrabReach = 2f, GrabWindup = 0.4f;
        public const float ChimeEvery = 120f, ChimeWarning = 3f, ChimeNear = 6f, ChimeFar = 10f;
        public const float JailDamage = 20f, JailOpenSeconds = 2.5f;     // a second; a teammate's hold on the door
        public const int JailShakes = 40;
        public const float CellFloor = 0.7f, CellForward = 0.02f;

        public readonly NetworkVariable<bool> Watched = new(false);
        public readonly NetworkVariable<float> Strain = new(0f);        // 0..1: a single pair of eyes about to lose it
        public int Watchers { get; private set; }                       // host
        private PlayerHealth grabTarget, clockTarget;
        private bool tippedOut;
        private float gazeFor, lurchUntil, grabAt, emptyAt, nextGazeLook, nextClockLook, nextChime, chimeAt;

        // Host: how many pairs of eyes are on a clock standing at this spot. Somebody at the ship's panel sees by camera.
        private int EyesOn(Vector3 feet)
        {
            var n = 0;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value || !p.TryGetComponent<PlayerInteractor>(out var aim)) continue;
                var cctv = CctvCamera.ServerWatching(p.OwnerClientId);
                if (cctv != null)
                {
                    if (cctv.Online && cctv.Head != null && Seen(cctv.Head.position, cctv.Head.rotation, cctv.ServerTanH, cctv.ServerTanH * 0.75f, feet, cctv.transform)) n++;
                    continue;
                }
                if (Seen(aim.EyePosition, aim.AimRotation, ViewTanH, ViewTanV, feet, p.transform)) n++;
            }
            return n;
        }

        private bool Seen(Vector3 eye, Quaternion aim, float tanH, float tanV, Vector3 feet, Transform own)
        {
            if ((feet - eye).sqrMagnitude > GazeRange * GazeRange) return false;
            foreach (var h in GazeHeights)
            {
                var spot = feet + Vector3.up * h;
                if (OnScreen(eye, aim, spot, tanH, tanV) && !SkinnedHitboxes.Linecast(eye, spot, transform, own, out _)) return true;
            }
            return false;
        }
        private static readonly float[] GazeHeights = { 1.6f, 1f, 0.35f };

        private void ServerThinkClock()
        {
            if (Time.time >= nextGazeLook) { nextGazeLook = Time.time + 0.05f; Watchers = EyesOn(transform.position); }
            ServerTickChime();
            if (grabTarget != null)
            {
                HaltAgent();
                if (Free(grabTarget)) FaceTowards(grabTarget.transform.position, 500f);
                if (Time.time < grabAt) return;
                var p = grabTarget;
                grabTarget = null;
                nextAttack = Time.time + 2f;
                if (Free(p) && Flat(p.transform.position - transform.position).magnitude < GrabReach && Mathf.Abs(p.transform.position.y - transform.position.y - 1f) < 1.5f && ClearTo(transform.position + Vector3.up, p)) ServerJail(p);
                return;
            }
            var lurching = Time.time < lurchUntil;
            if (Watchers == 1 && !lurching)
            {
                gazeFor += Time.deltaTime;
                if (gazeFor >= HoldAlone) { gazeFor = 0f; lurchUntil = Time.time + LurchSeconds; lurching = true; }
            }
            else gazeFor = Mathf.Max(0f, gazeFor - Time.deltaTime * (Watchers > 1 ? 4f : 0.5f));
            Strain.Value = Watchers == 1 ? Mathf.Clamp01((gazeFor - HoldAlone + 3f) / 3f) : 0f;
            var held = Watchers > 0 && !lurching;
            if (Watched.Value != held) Watched.Value = held;
            if (held) { HaltAgent(); return; }

            if (Time.time >= nextClockLook)
            {
                nextClockLook = Time.time + 0.25f;
                clockTarget = null;
                var best = ClockSense;
                foreach (var p in PlayerHealth.All)
                {
                    if (!Free(p) || InsideShip(p.transform.position)) continue;
                    var offset = p.transform.position - transform.position;
                    if (Mathf.Abs(offset.y) > 4f || Flat(offset).magnitude >= best || !Reachable(p.transform.position + Vector3.down, out _)) continue;
                    best = Flat(offset).magnitude;
                    clockTarget = p;
                }
            }
            if (Chasing.Value != (clockTarget != null)) Chasing.Value = clockTarget != null;
            if (clockTarget == null) { ServerStroll(); return; }
            agent.speed = ChaseSpeed * SurgeHaste;
            MoveTo(clockTarget.transform.position + Vector3.down);
            var gap = clockTarget.transform.position - transform.position;
            if (Time.time < nextAttack || Flat(gap).magnitude > GrabRange || Mathf.Abs(gap.y - 1f) > 1.2f || !ClearTo(transform.position + Vector3.up, clockTarget)) return;
            grabTarget = clockTarget;
            grabAt = Time.time + GrabWindup + AttackDelay;
            HaltAgent();
            LungeFxRpc();
        }

        // On the hour: the bell first, for everybody to look about them; then, if nobody has it in sight, it stands
        // somewhere near one of them, where none of them is looking.
        private void ServerTickChime()
        {
            if (chimeAt > 0f)
            {
                if (Time.time < chimeAt) return;
                chimeAt = 0f;
                if (Watchers > 0 || grabTarget != null) return;
                var near = new List<PlayerHealth>();
                foreach (var p in PlayerHealth.All) if (Free(p) && !InsideShip(p.transform.position)) near.Add(p);
                if (near.Count == 0) return;
                var to = near[Random.Range(0, near.Count)].transform.position + Vector3.down;
                var turn = Random.Range(0f, 360f);
                for (var i = 0; i < 24; i++)
                {
                    var side = Quaternion.Euler(0f, turn + i * 137.5f, 0f) * Vector3.forward * Mathf.Lerp(ChimeNear, ChimeFar, i % 6 / 5f);
                    if (!NavMesh.SamplePosition(to + side, out var hit, 1f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - to.y) > 1.5f) continue;
                    if (Flat(hit.position - to).magnitude < ChimeNear - 1f || InsideShip(hit.position) || !Reachable(hit.position, out _) || EyesOn(hit.position) > 0) continue;
                    agent.Warp(hit.position);
                    if (sync != null && sync.CanCommitToTransform) sync.Teleport(hit.position, transform.rotation, transform.localScale);
                    nextRepath = nextGazeLook = nextClockLook = 0f;
                    Jumps++;
                    return;
                }
                return;
            }
            if (Time.time < nextChime) return;
            nextChime = Time.time + ChimeEvery;
            chimeAt = Time.time + ChimeWarning;
            ChimeFxRpc();
        }

        public int Jumps { get; private set; }

        // Development checks: its hour is now.
        public void ServerChimeNow() => nextChime = 0f;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ChimeFxRpc()
        {
            var at = transform.position + Vector3.up * 1.6f;
            ProtoAudio.Play(ProtoSound.ClockChime, at, 1f);
            // heard all over the building, from the side it stands on
            var cam = Camera.main;
            if (cam != null && (at - cam.transform.position).magnitude > 16f) ProtoAudio.PlayPitched(ProtoSound.ClockChime, cam.transform.position + (at - cam.transform.position).normalized * 16f, 0.5f, 0.97f);
        }

        // ---------- in the clock's case ----------

        // Where somebody locked up in it stands (their root, a metre over their feet), any peer.
        public Vector3 CellPoint => transform.position + transform.up * (CellFloor + 1f) + transform.forward * CellForward;

        // The clock this player is locked up in, any peer.
        public static TempMonster JailerOf(ulong player)
        {
            foreach (var m in All)
                if (m != null && m.IsSpawned && m.Kind == CreatureKind.ClockMan && m.Mode.Value == CreatureMode.Latched && m.LatchedTo.Value == player) return m;
            return null;
        }

        private void ServerJail(PlayerHealth p)
        {
            HaltAgent();
            victim = p;
            Chasing.Value = Watched.Value = false;
            Strain.Value = 0f;
            shakes = passShakes = 0;
            pullProgress = wrapDebt = emptyAt = 0f;
            latchStart = Time.time;
            LatchedTo.Value = p.NetworkObjectId;
            Mode.Value = CreatureMode.Latched;
            if (p.TryGetComponent<PlayerInteractor>(out var hands)) hands.ServerLetGoOfEverything();
            p.ServerTeleport(CellPoint, transform.eulerAngles.y);
            JailFxRpc(p.OwnerClientId);
            if (PlayerItems.ServerStaticFur(p, this)) ServerRelease(true, transform.forward);
        }

        private void ServerTickJailed()
        {
            HaltAgent();
            if (victim == null || !victim.IsSpawned) { ServerRelease(false, Vector3.zero); return; }
            if (victim.IsDead.Value)
            {
                if (emptyAt <= 0f)
                {
                    // it tips the body out, or nobody could get to it, and stays shut for as long as their last scene runs
                    emptyAt = Time.time + KillScene.SecondsOf(CreatureKind.ClockMan) + 0.2f;
                    tippedOut = false;
                }
                if (!tippedOut && victim.Body != null)   // (the body may be there a moment later than the death)
                {
                    tippedOut = true;
                    victim.Body.ServerTeleport(CellDoorStep() + Vector3.up * 0.35f);
                }
                if (Time.time >= emptyAt) ServerRelease(false, Vector3.zero);
                return;
            }
            wrapDebt += JailDamage * Time.deltaTime;
            if (wrapDebt < JailDamage) return;       // once a second
            wrapDebt -= JailDamage;
            victim.ServerApplyDamage(Mathf.RoundToInt(JailDamage), Vector3.zero, this);
        }

        // In front of the door, or beside it when a wall is there.
        private static readonly float[] StepTurns = { 0f, 50f, -50f, 100f, -100f, 180f };
        private Vector3 CellDoorStep()
        {
            var best = transform.position;
            var most = -1f;
            foreach (var turn in StepTurns)
            {
                var step = transform.position + Quaternion.Euler(0f, turn, 0f) * transform.forward * 1.1f;
                if (NavMesh.Raycast(transform.position, step, out var wall, NavMesh.AllAreas)) step = wall.position;
                if (NavMesh.SamplePosition(step, out var hit, 1.5f, NavMesh.AllAreas)) step = hit.position;
                var off = Flat(step - transform.position).magnitude;
                if (off > 0.9f) return step;
                if (off <= most) continue;
                most = off;
                best = step;
            }
            return best;
        }

        // Host (from ServerRelease): the door flies open and whoever was in there is put down in front of it.
        private void ServerOpenCase(bool stun)
        {
            var p = victim;
            victim = null;
            LatchedTo.Value = NoVictim;
            LatchLoudAt.Value = 0d;
            Mode.Value = CreatureMode.Active;
            if (p != null && p.IsSpawned && !p.IsDead.Value) p.ServerTeleport(CellDoorStep() + Vector3.up * 1.05f, transform.eulerAngles.y);
            nextAttack = Time.time + 3f;
            nextRepath = 0f;
            OpenFxRpc();
            if (stun) ServerStun(senses.StunSeconds);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void JailFxRpc(ulong client)
        {
            ProtoAudio.PlayPitched(ProtoSound.DoorThud, transform.position + Vector3.up, 1f, 0.8f);
            ProtoAudio.PlayPitched(ProtoSound.DoorLatch, transform.position + Vector3.up, 0.9f, 0.9f);
            if (NetworkManager != null && client == NetworkManager.LocalClientId) CrashIntro.Scare(0.5f, 0.8f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void OpenFxRpc()
        {
            ProtoAudio.PlayPitched(ProtoSound.DoorMove, transform.position + Vector3.up, 1f, 1.1f);
            var rig = GetComponentInChildren<RigAnimator>();
            if (rig != null) rig.PlayOnce(rig.AttackState, 0.7f);
        }

        // ---------- every peer: what they look and sound like ----------

        private float nextTock;
        private bool tock;

        private void UpdateV36Fx()
        {
            var alive = IsSpawned && !PoweredDown;
            var awake = alive && Mode.Value == CreatureMode.Active;
            switch (Kind)
            {
                case CreatureKind.SnapCamera:
                    UpdateFlashLamp();
                    break;
                case CreatureKind.MicrowaveWalker:
                    var on = awake && Scanning.Value;
                    KindLoop(ref loopA, ProtoSound.MicrowaveHum, on ? 0.5f + 0.4f * CookHeat.Value : 0f, 1f + 0.35f * CookHeat.Value, 26f);
                    UpdateBeam(on);
                    break;
                case CreatureKind.VacuumBeast:
                    var sucking = awake && Hose.Value != NoVictim;
                    KindLoop(ref loopA, ProtoSound.VacuumRoar, alive ? sucking ? 0.75f : 0.2f : 0f, sucking ? 1.05f : 0.7f, 30f);
                    ShowStream(sucking);
                    break;
                case CreatureKind.ClockMan:
                    // you hear it coming: it ticks as it walks, and holds its breath while it is looked at
                    if (!alive) break;
                    var strain = Watched.Value ? Strain.Value : 0f;
                    if (Time.time < nextTock || (Watched.Value && strain <= 0f)) break;
                    nextTock = Time.time + (strain > 0f ? Mathf.Lerp(0.4f, 0.1f, strain) : Chasing.Value ? 0.3f : 0.5f);
                    tock = !tock;
                    ProtoAudio.PlayPitched(ProtoSound.ClockManTick, transform.position + Vector3.up * 1.6f, strain > 0f ? 0.7f : 0.55f, (tock ? 1f : 0.84f) * (1f + 0.25f * strain));
                    break;
            }
        }
    }
}
