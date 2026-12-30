using System.Collections.Generic;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace CoOpHorror.Gameplay
{
    // Each creature's own behaviour on top of the common brain (TempMonster.cs).
    //
    // TV walker (light): sees far only into lit places (lamps, flashlights, a drain flare); a flashlight beam
    // on it makes it turn and come. Its attack is a 1 s wind-up (screen flashing, channel static), then a
    // straight charge that cannot steer: everyone in the line is hit, and if it misses into a wall or a shut
    // door it cracks and is stunned (2.5 s / 4 s, drainable). CCTV cameras near it fill with static.
    //
    // Fan crawler (sound): it starts the stage as one more desk fan on a side table, looking and reading like
    // the real 50 W fan, and turns into the creature only when a nose drinks from it (right in your face).
    // Then it hunts by ear: short sight, hears running, walking, doors, radios. Once it has a target it keeps
    // it out of sight range and through its own gust and overheat, and gives up only when the target really
    // hides (behind cover, under furniture, crouched out of view and quiet). After a lunge it blows a 1.5 s
    // gust that shoves players, swings doors open and spills tanks, then overheats for 3 s (drainable). In the
    // blackout it runs for the ship and searches around its door (TempMonster.Patrol).
    //
    // Clock spider (time): ticks all the time (louder up close), rings an alarm every 90 s (every 6 s in the
    // blackout, the first within a second) that calls the others over, sees in the dark and under furniture, and spins webs as it goes
    // (TempMonster.Webs). It leaps onto a player's head (its legs hang into the victim's first-person view,
    // and wrap round their skull for everyone else): slowed, no nose, and its alarm rings the whole time it
    // clings. Torn off quickly it is just a fright; left on, after a few seconds the ringing calls every
    // creature that can hear it straight to the victim, from further and further away, and it bites now and
    // then (muffled and only heard close by inside a shut wardrobe). A teammate holding the left button on it
    // tears it off; alone, shake it off with A / D. After a while it lets go by itself.
    public sealed partial class TempMonster
    {
        // TV walker
        public const float TvWindup = 1f;
        public const float TvWallStun = 2.5f;
        public const float TvDoorStun = 4f;
        public const float LockedDoorStunScale = 2f;
        public const float BeamNoticeRange = 20f;
        public const float BulbNoticeRange = 20f;   // a decoy bulb in plain sight
        public const float BeamHalfAngle = 31f;      // the flashlight's spot cone
        public const float LitThreshold = 0.3f;
        public const float JamRange = 10f;           // CCTV static around a TV walker
        public const float JamStrength = 0.7f;
        // Fan crawler
        public const float FanOverheat = 3f;
        public const float GustSeconds = 1.5f;
        public const float GustRange = 6f;
        public const float GustHalfAngle = 45f;
        public const float GustPush = 7f;
        public const float GustLeak = 0.05f;         // share of the tank blown out per gust tick
        public const float AmbushAfter = 1f;         // seconds of drinking before it wakes in your face
        public const float DisguiseRadius = 0.22f, DisguiseHeight = 0.6f; // its collider while it is a desk fan
        // Clock spider
        public const float AlarmEvery = 90f;
        public const float AlarmEveryBlackout = 6f;
        public const float BlackoutSight = 20f;      // TV: how far it sees by its own screen in the blackout (at least)
        public const float FanBlackoutHaste = 1.4f;  // fan: how much faster it runs in the blackout
        public const float AlarmSeconds = 3f;
        public const float AlarmRadius = 18f;
        public const float LatchQuietSeconds = 3f;   // ringing, but only the victim's teammates come running yet
        public const float LatchCallEvery = 0.5f;    // then the others hear it, again and again...
        public const float LatchCallRadiusMin = 9f, LatchCallRadiusMax = 26f;
        public const float LatchCallGrowSeconds = 8f; // ...from further and further away
        public const float LatchMaxSeconds = 20f;    // it lets go by itself in the end
        public const float LatchBiteEvery = 4f;
        public const int LatchDamage = 10;           // landing on them
        public const int LatchBiteDamage = 6;
        public const float MuffledAlarmRadius = 6f;  // inside a shut wardrobe
        public const float LatchSlow = 0.55f;
        public const float PullSeconds = 1.5f;       // a teammate tearing it off
        public const int ShakesToEscape = 18;        // alternating A / D presses, alone
        public const float SpiderThrownStun = 4f;

        private CreatureSenses senses;
        private float modeUntil;            // host clock (Time.time) for stunned / asleep / disguised
        private float windupUntil, gustUntil, nextGustTick, ringUntil, nextAlarm;
        private bool gustPending;
        private Vector3 chargeDirection;
        private readonly HashSet<PlayerHealth> chargeHits = new();
        private PlayerHealth victim;
        private float latchStart, nextLatchCall, nextBite, pullProgress;
        private int shakes;
        private float nextTick;
        private bool shakeLeft, shakeAny;
        private static readonly RaycastHit[] CastHits = new RaycastHit[128];

        public CreatureSenses Senses => senses;
        public bool PoweredDown => IsSpawned && (Mode.Value == CreatureMode.Dead || Mode.Value == CreatureMode.Disguised);

        // Death (every peer): it tips over on its side, then sinks and shrinks away.
        public const float TvDieSeconds = 1.6f;
        public const float DeathFall = 0.6f, DeathLinger = 0.8f, DeathFade = 1.8f;
        private float deathStart = -1f;
        private Transform deathVisual;
        private Vector3 restPosition, restScale;
        private Quaternion restRotation;
        private bool restCached;
        private static bool Blackout
        {
            get
            {
                var stage = StageDirector.Instance;
                return stage != null && stage.IsSpawned && stage.Phase.Value is StagePhase.Launching or StagePhase.Escaped;
            }
        }

        private static CreatureKind KindFromName(string objectName)
        {
            if (objectName.Contains("TvWalker")) return CreatureKind.TvWalker;
            if (objectName.Contains("FanCrawler")) return CreatureKind.FanCrawler;
            if (objectName.Contains("ClockSpider")) return CreatureKind.ClockSpider;
            if (objectName.Contains("PowerStrip")) return CreatureKind.PowerStrip;
            if (objectName.Contains("BlanketGhost")) return CreatureKind.BlanketGhost;
            if (objectName.Contains("KettleWalker")) return CreatureKind.KettleWalker;
            if (objectName.Contains("SnapCamera")) return CreatureKind.SnapCamera;
            if (objectName.Contains("MicrowaveWalker")) return CreatureKind.MicrowaveWalker;
            if (objectName.Contains("VacuumBeast")) return CreatureKind.VacuumBeast;
            if (objectName.Contains("ClockMan")) return CreatureKind.ClockMan;
            return CreatureKind.Generic;
        }

        // The local player has a clock spider on their back (no nose, A / D to shake).
        public static bool LocalPinned
        {
            get
            {
                var me = PlayerInteractor.Local;
                return me != null && me.IsSpawned && Pinned(me.NetworkObjectId);
            }
        }

        // Any peer: a clock spider clings to this player object.
        public static bool Pinned(ulong player)
        {
            foreach (var m in All)
                if (m != null && m.IsSpawned && m.Mode.Value == CreatureMode.Latched && m.LatchedTo.Value == player) return true;
            return false;
        }

        // Any peer: how much static a TV walker puts on a camera at this spot (0..JamStrength).
        public static float JamAt(Vector3 position)
        {
            var jam = 0f;
            foreach (var m in All)
            {
                if (m == null || !m.IsSpawned || m.Kind != CreatureKind.TvWalker || m.PoweredDown) continue;
                var d = Vector3.Distance(position, m.transform.position + Vector3.up);
                if (d < JamRange) jam = Mathf.Max(jam, (1f - d / JamRange) * JamStrength);
            }
            return jam;
        }

        // Host: back to a fresh start (new room, quick restart, teleport).
        // "disguised": start (again) as a desk fan on its table (the fan crawler at the start of a stage).
        private void ServerResetCreature(bool disguised)
        {
            var mode = disguised ? CreatureMode.Disguised : CreatureMode.Active;
            if (Mode.Value != mode) Mode.Value = mode;
            Power.Value = Capacity; // full health
            ambushProgress = 0f;
            LatchedTo.Value = NoVictim;
            LatchLoudAt.Value = 0d;
            victim = null;
            windupUntil = gustUntil = ringUntil = 0f;
            ServerResetWebs();
            gustPending = false;
            ServerEndSearch();
            ServerEndSiege();
            sieged = sawHide = targetWasIn = false;
            culprit = stunOnLanding = null;
            glareUntil = prepUntil = dazzledUntil = 0f;
            WetUntil.Value = 0d;
            flinchUntil = steady = 0f;
            ServerEndTv();
            ServerResetNew();
            nextAlarm = Time.time + AlarmEvery;
            ServerResetPatrol();
            ServerResetSurface();
            if (body != null) body.isTrigger = false;
        }

        // Every peer: a clinging spider does not shove its victim around; the disguised fan looks (and is as
        // big as) a desk fan, and turns into the crawler when it wakes.
        private void OnModeChanged(CreatureMode previous, CreatureMode current)
        {
            var disguised = current == CreatureMode.Disguised;
            CacheRestPose();
            if (current == CreatureMode.Dead) { if (deathStart < 0f) deathStart = Time.time; }
            else if (deathStart >= 0f || previous == CreatureMode.Dead)
            {
                // back for a new stage: stand up again
                deathStart = -1f;
                if (deathVisual != null)
                {
                    deathVisual.localPosition = restPosition;
                    deathVisual.localRotation = restRotation;
                    deathVisual.localScale = restScale;
                    deathVisual.gameObject.SetActive(true);
                }
            }
            if (body != null)
            {
                body.enabled = current != CreatureMode.Dead;
                body.isTrigger = current == CreatureMode.Latched;
                body.radius = disguised && DisguiseVisual != null ? DisguiseRadius : bodyRadius;
                body.height = disguised && DisguiseVisual != null ? DisguiseHeight : bodyHeight;
                body.center = disguised && DisguiseVisual != null ? new Vector3(0f, DisguiseHeight / 2f, 0f) : bodyCenter;
            }
            if (hitboxes != null) hitboxes.SetTrigger((current == CreatureMode.Latched && Kind != CreatureKind.ClockMan) || Slipping.Value); // clinging: does not shove its victim
            if (DisguiseVisual != null) DisguiseVisual.SetActive(disguised);
            if (CreatureVisual != null && current != CreatureMode.Dead) CreatureVisual.SetActive(!disguised || DisguiseVisual == null);
            if (previous == CreatureMode.Disguised && !disguised && IsSpawned)
            {
                // the "fan" unfolds: a bang and a burst of the creature's attack animation
                ProtoAudio.Play(ProtoSound.Bang, transform.position + Vector3.up * 0.5f, 0.8f);
                var rig = GetComponentInChildren<RigAnimator>();
                if (rig != null) rig.PlayOnce(rig.AttackState, 0.8f);
            }
        }

        // ---------- busy states (host) ----------

        // Host: everything that keeps the creature from its usual patrol / chase this frame.
        private bool ServerTickBusy()
        {
            switch (Mode.Value)
            {
                case CreatureMode.Stunned: // (draining it does not hold it: it gets up on time)
                    HaltAgent();
                    if (Time.time >= modeUntil) ServerWake(false);
                    return true;
                case CreatureMode.Dead:
                    return true;
                case CreatureMode.Disguised:
                    return true; // just a fan on a table until a nose drinks from it (TempMonster.Power)
            }
            if (ServerTickFlinch()) return true; // (TempMonster.Damage)
            if (ServerTickGlare()) return true;
            if (Chasing.Value && target == null) Chasing.Value = false;
            if (ServerTickDazzle()) { HaltAgent(); return true; }
            if (ServerTickTv()) return true; // (TempMonster.Tv)

            // Spider: standing still spinning a web.
            if (webPauseUntil > 0f)
            {
                if (Time.time < webPauseUntil && target == null) { HaltAgent(); return true; }
                webPauseUntil = 0f;
            }

            // TV: the wind-up before a charge (stands, screen flashing, then goes in a straight line).
            if (windupUntil > 0f)
            {
                HaltAgent();
                if (target != null) FaceTowards(target.transform.position, 360f);
                if (Time.time < windupUntil) return true;
                windupUntil = 0f;
                var aim = target != null ? Flat(target.transform.position - transform.position) : transform.forward;
                chargeDirection = aim.sqrMagnitude > 0.01f ? aim.normalized : transform.forward;
                transform.rotation = Quaternion.LookRotation(chargeDirection);
                chargeHits.Clear();
                rammed.Clear();
                lungeUntil = Time.time + LungeSeconds;
                LungeFxRpc();
                return false;
            }

            // Fan: the gust after a lunge, then it overheats.
            if (gustUntil > 0f)
            {
                HaltAgent();
                ServerTickGust();
                if (Time.time >= gustUntil) { gustUntil = 0f; ServerStun(senses.StunSeconds); }
                return true;
            }

            // Spider: the alarm on the hour.
            if (Kind == CreatureKind.ClockSpider)
            {
                if (ringUntil > 0f)
                {
                    HaltAgent();
                    if (Time.time < ringUntil) return true;
                    ringUntil = 0f;
                }
                else if (Time.time >= nextAlarm && !Blackout) // (in the blackout: ServerTickBlackoutAlarm)
                {
                    nextAlarm = Time.time + AlarmEvery;
                    ringUntil = Time.time + AlarmSeconds;
                    Noise.Emit(transform.position, AlarmRadius, NoiseKind.Alarm);
                    AlarmFxRpc(false);
                    HaltAgent();
                    return true;
                }
            }
            return false;
        }

        // ---------- lunges ----------

        private void ServerStartLunge()
        {
            nextLunge = Time.time + LungeCooldown + LungeSeconds;
            if (Kind == CreatureKind.TvWalker)
            {
                windupUntil = Time.time + TvWindup + AttackDelay;
                nextLunge += TvWindup;
                WindupFxRpc();
                return;
            }
            lungeUntil = Time.time + LungeSeconds;
            if (Kind == CreatureKind.FanCrawler) gustPending = true;
            LungeFxRpc();
        }

        // Host, TV: the straight charge. Returns true while charging (it moves itself).
        private bool ServerTickCharge()
        {
            if (Kind != CreatureKind.TvWalker || !Lunging) return false;
            if (agent.hasPath) agent.ResetPath();
            agent.isStopped = true;
            var step = chargeDirection * (LungeSpeed * HurtHaste * Time.deltaTime);
            if (ChargeBlocked(out var door, out var locked))
            {
                lungeUntil = 0f;
                ImpactFxRpc();
                tvWalkRound = chargeHits.Count == 0;
                ServerStun(locked ? TvDoorStun * LockedDoorStunScale : door ? TvDoorStun : TvWallStun);
                return true;
            }
            var before = transform.position;
            agent.Move(step);
            transform.rotation = Quaternion.LookRotation(chargeDirection);
            // ran into the edge of the walkable floor (a wall the cast missed)
            if (Flat(transform.position - before).magnitude < step.magnitude * 0.25f && Time.time > lungeUntil - LungeSeconds + 0.15f)
            {
                lungeUntil = 0f;
                ImpactFxRpc();
                tvWalkRound = chargeHits.Count == 0;
                ServerStun(TvWallStun);
            }
            nextRepath = 0f;
            return true;
        }

        // Host, TV: something solid (not a player) right ahead of the charge. "door": a shut sliding door.
        // "locked": a hinged door shut with an electronic lock (shop): it does not give, and the TV is out twice as long.
        private bool ChargeBlocked(out bool door, out bool locked)
        {
            door = locked = false;
            var origin = transform.position + Vector3.up * Mathf.Max(0.6f, EyeHeight * 0.6f);
            var reach = (body != null ? body.radius : 0.45f) + 0.3f;
            var count = Physics.SphereCastNonAlloc(origin, 0.3f, chargeDirection, CastHits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var c = CastHits[i].collider;
                if (c == null || c.transform.IsChildOf(transform) || c.GetComponentInParent<PlayerHealth>() != null || c.GetComponentInParent<TempMonster>() != null) continue; // (others it bowls over, ServerRamOthers)
                var hinged = c.GetComponentInParent<SwingDoor>();
                if (hinged != null && !hinged.Locked) continue; // it barges through hinged doors
                locked = hinged != null;
                if (CastHits[i].distance <= 0f && CastHits[i].point == Vector3.zero) continue; // started inside (floor contact)
                if (CastHits[i].normal.y > 0.5f && c.GetComponentInParent<Map.FurniturePiece>() == null) continue; // a slope it can run up (the way to a deck), not a wall
                door = c.GetComponentInParent<PoweredDoor>() != null;
                return true;
            }
            return false;
        }

        // Host, TV: everyone in the charge line is hit once.
        private void ServerChargeHits()
        {
            ServerRamOthers();
            ServerTvChargeHits(); // (TempMonster.Tv)
        }

        // Host, fan: a lunge just ended (hit or miss): blow.
        private void ServerAfterMove()
        {
            if (!gustPending || Lunging || Kind != CreatureKind.FanCrawler) return;
            gustPending = false;
            gustUntil = Time.time + GustSeconds;
            nextGustTick = 0f;
            GustFxRpc();
        }

        private void ServerTickGust()
        {
            if (Time.time < nextGustTick) return;
            nextGustTick = Time.time + 0.25f;
            var origin = transform.position + Vector3.up * EyeHeight;
            var forward = Flat(transform.forward).normalized;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var offset = Flat(p.transform.position - transform.position);
                if (offset.magnitude > GustRange || (offset.sqrMagnitude > 0.01f && Vector3.Angle(forward, offset) > GustHalfAngle)) continue;
                if (SkinnedHitboxes.Linecast(origin, p.transform.position, transform, null, out var hit)
                    && hit.collider.GetComponentInParent<PlayerHealth>() != p && !hit.collider.transform.IsChildOf(transform)) continue;
                var away = offset.sqrMagnitude > 0.01f ? offset.normalized : forward;
                p.ServerPush(away * GustPush + Vector3.up * 1.2f);
                if (p.TryGetComponent<PlayerNose>(out var tank)) tank.ServerLeak(GustLeak);
            }
            ServerBlowSpiders(origin, forward);
            foreach (var door in SwingDoor.All)
            {
                if (door == null || !door.IsSpawned) continue;
                var offset = Flat(door.transform.position - transform.position);
                if (offset.magnitude > GustRange || Vector3.Angle(forward, offset) > GustHalfAngle) continue;
                door.ServerBlow(transform.position);
            }
        }

        // Host, waking from the disguise: off its table onto the nearest walkable floor, agent on.
        private void ServerDropToFloor()
        {
            if (agent.enabled) return;
            if (!NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas)) return;
            transform.position = hit.position;
            if (sync != null && sync.CanCommitToTransform) sync.Teleport(hit.position, transform.rotation, transform.localScale);
            agent.enabled = true;
            agent.Warp(hit.position);
        }

        // ---------- TV: light ----------

        // Host: is light on this player (their own flashlight, a lamp, an appliance flaring as it is drained)?
        public const float FullBellyShines = 0.8f;
        private static bool IsLit(PlayerHealth p)
        {
            if (p.TryGetComponent<PlayerFlashlight>(out var torch) && torch.IsSpawned && torch.On.Value) return true;
            if (p.TryGetComponent<PlayerNose>(out var tank) && tank.Fraction >= FullBellyShines) return true; // it glows through the belly
            var position = p.transform.position;
            if (PowerLamp.LitByAnyLamp(position) > LitThreshold) return true;
            foreach (var a in Appliance.All)
                if (a != null && a.IsSpawned && a.Draining.Value && (a.transform.position - position).sqrMagnitude < a.DrainRadius * a.DrainRadius * 0.25f) return true;
            return false;
        }

        // Host, TV: a flashlight beam on it from anywhere it can be seen from: it turns and comes for the light.
        private void ServerNoticeBeams()
        {
            if (Kind != CreatureKind.TvWalker || ServerNoticeBulbs() || investigating) return;
            var me = transform.position + Vector3.up * EyeHeight;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                if (!p.TryGetComponent<PlayerFlashlight>(out var torch) || !torch.IsSpawned || !torch.On.Value) continue;
                if (!p.TryGetComponent<PlayerInteractor>(out var aim)) continue;
                var eye = aim.EyePosition;
                var toMe = me - eye;
                if (toMe.magnitude > BeamNoticeRange + PlayerFlashlight.ExtraNotice(p) || Vector3.Angle(aim.AimForward, toMe) > BeamHalfAngle) continue;
                if (SkinnedHitboxes.Linecast(eye, me, transform, p.transform, out var hit)
                    && !hit.collider.transform.IsChildOf(transform) && !hit.collider.transform.IsChildOf(p.transform)) continue;
                investigating = true;
                noisePosition = p.transform.position;
                lingerUntil = 0f;
                return;
            }
        }

        // Host, TV: a burning decoy bulb it can see. It walks over and stays by it until the bulb dies (or someone
        // walks into its sight). A light beats whatever it was on its way to look at.
        private bool ServerNoticeBulbs()
        {
            var me = transform.position + Vector3.up * EyeHeight;
            foreach (var d in DecoyDevice.All)
            {
                if (d == null || !d.IsSpawned || d.Kind != DecoyKind.Bulb || !d.On) continue;
                var at = d.LightPosition;
                if (investigating && (noisePosition - at).sqrMagnitude < 1f) return true; // already going there
                if ((at - me).sqrMagnitude > BulbNoticeRange * BulbNoticeRange) continue;
                if (SkinnedHitboxes.Linecast(me, at, transform, d.transform, out var hit) && !hit.collider.transform.IsChildOf(d.transform)) continue;
                investigating = true;
                noisePosition = at;
                lingerUntil = 0f;
                return true;
            }
            return false;
        }

        // ---------- spider: clinging ----------

        private void ServerLatch(PlayerHealth p)
        {
            ServerResetSurface(); // (it may land on them from the ceiling)
            victim = p;
            target = null;
            Chasing.Value = false;
            Recognizing.Value = false;
            lungeUntil = 0f;
            HaltAgent();
            agent.enabled = false;
            latchStart = Time.time;
            nextLatchCall = Time.time + LatchQuietSeconds;
            nextBite = Time.time + LatchBiteEvery;
            LatchLoudAt.Value = NetTime + LatchQuietSeconds;
            pullProgress = 0f;
            shakes = passShakes = 0;
            passTo = null;
            LatchedTo.Value = p.NetworkObjectId;
            Mode.Value = CreatureMode.Latched;
            transform.SetPositionAndRotation(BackOf(p), p.transform.rotation);
            if (p.TryGetComponent<PlayerInteractor>(out var hands)) hands.ServerLetGoOfEverything();
            if (p.TryGetComponent<FirstPersonController>(out var motor)) motor.SlowRpc(LatchMaxSeconds + 1f, LatchSlow);
            p.ServerApplyDamage(LatchDamage, Vector3.zero, this);
            LatchFxRpc(p.OwnerClientId);
            if (PlayerItems.ServerStaticFur(p, this)) ServerRelease(true, -p.transform.forward);
        }

        private void ServerTickLatched()
        {
            if (Kind == CreatureKind.ClockMan) { ServerTickJailed(); return; } // (TempMonster.V36)
            if (victim == null || !victim.IsSpawned || victim.IsDead.Value) { ServerRelease(false, Vector3.zero); return; }
            if (Kind == CreatureKind.BlanketGhost) { ServerTickWrapped(); return; }
            transform.SetPositionAndRotation(BackOf(victim), victim.transform.rotation);
            var held = Time.time - latchStart;
            if (Time.time >= nextBite)
            {
                nextBite = Time.time + LatchBiteEvery;
                victim.ServerApplyDamage(LatchBiteDamage, Vector3.zero, this);
                BiteFxRpc(victim.OwnerClientId);
                if (victim.IsDead.Value) { ServerRelease(false, Vector3.zero); return; }
            }
            if (Time.time >= nextLatchCall)
            {
                // Not torn off in time: everything that hears the ringing comes for the victim.
                nextLatchCall = Time.time + LatchCallEvery;
                var muffled = SwingDoor.InClosedWardrobe(victim.transform.position);
                var grow = Mathf.Clamp01((held - LatchQuietSeconds) / LatchCallGrowSeconds);
                var radius = muffled ? MuffledAlarmRadius : Mathf.Lerp(LatchCallRadiusMin, LatchCallRadiusMax, grow);
                Noise.Emit(victim.transform.position, radius, NoiseKind.Alarm);
                foreach (var m in All)
                    if (m != null && m != this) m.ServerHearAlarmOn(victim, radius);
            }
            if (held < LatchMaxSeconds) return;
            // Rang itself out: it hops off their head, dazed.
            ServerRelease(true, -victim.transform.forward);
        }

        // On top of the victim's head (it grips their skull; the victim sees its legs over their eyes).
        private static Vector3 BackOf(PlayerHealth p) =>
            (p.TryGetComponent<FirstPersonController>(out var m) && m.AimPivot != null ? m.AimPivot.position : p.transform.position + Vector3.up * 0.72f)
            + Vector3.up * 0.1f;

        // Host: off the victim's back, onto the floor (stunned when torn or shaken off, or after ringing).
        private void ServerRelease(bool stun, Vector3 throwDirection)
        {
            if (Kind == CreatureKind.ClockMan) { ServerOpenCase(stun); return; } // (it stays where it is: TempMonster.V36)
            var from = victim != null ? victim.transform.position : transform.position;
            if (victim != null && victim.IsSpawned && victim.TryGetComponent<FirstPersonController>(out var motor)) motor.SlowRpc(0f, 1f);
            victim = null;
            LatchedTo.Value = NoVictim;
            LatchLoudAt.Value = 0d;
            if (Kind == CreatureKind.BlanketGhost) transform.rotation = Quaternion.LookRotation(Flat(transform.forward).sqrMagnitude > 0.01f ? Flat(transform.forward) : Vector3.forward);
            Mode.Value = CreatureMode.Active;
            var drop = from + Vector3.down + Flat(throwDirection).normalized * 1.3f;
            if (!NavMesh.SamplePosition(drop, out var hit, 3f, NavMesh.AllAreas) && !NavMesh.SamplePosition(from, out hit, 4f, NavMesh.AllAreas))
                hit.position = homePosition;
            transform.position = hit.position;
            if (sync != null && sync.CanCommitToTransform) sync.Teleport(hit.position, transform.rotation, transform.localScale);
            agent.enabled = true;
            agent.Warp(hit.position);
            nextLunge = Time.time + 3f;
            nextAttack = Time.time + AttackCooldown;
            if (stun) ServerStun(senses.StunSeconds);
        }

        // Victim (owner): alternate A and D to shake it off.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ShakeRpc(RpcParams rpcParams = default)
        {
            if (Mode.Value != CreatureMode.Latched || victim == null || rpcParams.Receive.SenderClientId != victim.OwnerClientId) return;
            if (Kind == CreatureKind.ClockSpider && ServerTryPassOn()) return;
            if (++shakes < (Kind == CreatureKind.BlanketGhost ? WrapShakes : Kind == CreatureKind.ClockMan ? JailShakes : ShakesToEscape)) return;
            ServerRelease(true, victim.transform.right * (Random.value < 0.5f ? -1f : 1f));
        }

        // Host, a shake while a teammate is pressed up against them: after a few of those it is on the teammate's head.
        public const float PassRange = 1.2f;
        public const int PassShakes = 4;
        private int passShakes;
        private PlayerHealth passTo;

        private bool ServerTryPassOn()
        {
            PlayerHealth near = null;
            var best = PassRange * PassRange;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || p == victim || !p.IsSpawned || p.IsDead.Value || Pinned(p.NetworkObjectId)) continue;
                var offset = p.transform.position - victim.transform.position;
                if (Mathf.Abs(offset.y) > 1.2f || Flat(offset).sqrMagnitude > best) continue;
                best = Flat(offset).sqrMagnitude;
                near = p;
            }
            if (near != passTo) { passTo = near; passShakes = 0; }
            if (near == null || ++passShakes < PassShakes) return false;
            if (victim.TryGetComponent<FirstPersonController>(out var motor)) motor.SlowRpc(0f, 1f);
            passTo = null;
            passShakes = 0;
            ServerLatch(near);
            return true;
        }

        // ---------- every peer ----------

        // The spider's ticking (faster and louder on someone's back) and the victim's A / D shaking.
        private void CacheRestPose()
        {
            if (restCached) return;
            deathVisual = CreatureVisual != null ? CreatureVisual.transform : transform.Find("Visual");
            if (deathVisual == null) return;
            restPosition = deathVisual.localPosition;
            restRotation = deathVisual.localRotation;
            restScale = deathVisual.localScale;
            restCached = true;
        }

        // Every peer: the dead creature keels over on its side, lies still a moment, then sinks and shrinks away.
        private void UpdateDeathFx()
        {
            if (!IsSpawned || Mode.Value != CreatureMode.Dead || deathStart < 0f) return;
            CacheRestPose();
            if (deathVisual == null || !deathVisual.gameObject.activeSelf) return;
            var t = Time.time - deathStart;
            // (the TV falls over backwards in its own clip: it only lies there and sinks)
            var falls = IsTv ? TvDieSeconds : DeathFall;
            var fall = IsTv ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / falls));
            var fade = Mathf.Clamp01((t - falls - DeathLinger) / DeathFade);
            deathVisual.localRotation = Quaternion.AngleAxis(88f * fall, Vector3.forward) * restRotation;
            deathVisual.localPosition = restPosition + Vector3.down * (0.35f * fade);
            deathVisual.localScale = restScale * Mathf.Lerp(1f, 0.02f, fade * fade);
            if (fade >= 1f) deathVisual.gameObject.SetActive(false);
        }

        private void UpdatePeerFx()
        {
            UpdateDeathFx();
            UpdateBlackoutGlow();
            UpdateWeakLook();
            UpdateEyeShine();
            UpdateDisguiseBreath();
            UpdateNewFx();
            UpdateTvFx();
            UpdateDrips();
            if (!IsSpawned || Kind is not (CreatureKind.ClockSpider or CreatureKind.BlanketGhost or CreatureKind.ClockMan)) return;
            var latched = Mode.Value == CreatureMode.Latched;
            if (PoweredDown) return;
            if (Kind == CreatureKind.ClockSpider) UpdateAlarmLoop(latched);
            if (Kind == CreatureKind.ClockSpider && !latched && Time.time >= nextTick && Time.time >= silentUntil) // (silent just before it drops from the ceiling)
            {
                nextTick = Time.time + 0.6f;
                ProtoAudio.PlayPitched(ProtoSound.ClockTick, transform.position + Vector3.up * 0.8f, 0.4f, 1f);
            }
            var me = PlayerInteractor.Local;
            if (!latched || me == null || LatchedTo.Value != me.NetworkObjectId || !FirstPersonController.GameplayInputReady) return;
            var k = Keyboard.current;
            if (k == null) return;
            var a = k.aKey.wasPressedThisFrame;
            var d = k.dKey.wasPressedThisFrame;
            if (!a && !d) return;
            var pressedLeft = a;
            if (!shakeAny || pressedLeft != shakeLeft) ShakeRpc();
            shakeAny = true;
            shakeLeft = pressedLeft;
        }

        // ---------- effects ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void WindupFxRpc() => ProtoAudio.Play(ProtoSound.StingerStatic, transform.position + Vector3.up, 0.8f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ImpactFxRpc()
        {
            ProtoAudio.Play(ProtoSound.Shatter, transform.position + Vector3.up, 0.8f);
            ProtoAudio.Play(ProtoSound.Bang, transform.position + Vector3.up, 0.6f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void GustFxRpc()
        {
            ProtoAudio.Play(ProtoSound.Gust, transform.position + Vector3.up, 0.9f);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void AlarmFxRpc(bool muffled) =>
            ProtoAudio.PlayPitched(ProtoSound.ClockAlarm, transform.position + Vector3.up, muffled ? 0.35f : 1f, muffled ? 0.9f : 1f);

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void LatchFxRpc(ulong victimClient)
        {
            ProtoAudio.Play(HitSound, transform.position, 0.7f);
            var rig = GetComponentInChildren<RigAnimator>();
            if (rig != null) rig.PlayOnce(rig.AttackState, 0.45f); // the strike as it lands on them
            if (NetworkManager != null && victimClient == NetworkManager.LocalClientId) CrashIntro.Scare(0.45f, 0.8f);
        }

        // Every peer: it bites into the scalp while it rings.
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BiteFxRpc(ulong victimClient)
        {
            ProtoAudio.PlayPitched(HitSound, transform.position, 0.45f, 1.3f);
            if (NetworkManager != null && victimClient == NetworkManager.LocalClientId) CrashIntro.Scare(0.2f, 0.35f);
        }

        // Every peer: the alarm rings on and on while it clings (the victim hears it right on their head; inside
        // a shut wardrobe it is muffled). Once it is loud enough for the other creatures it gets shriller.
        private AudioSource alarmLoop;
        private AudioLowPassFilter alarmFilter;

        private void UpdateAlarmLoop(bool latched)
        {
            if (!latched)
            {
                if (alarmLoop != null && alarmLoop.isPlaying) alarmLoop.Stop();
                return;
            }
            if (alarmLoop == null)
            {
                var go = new GameObject("AlarmLoop");
                go.transform.SetParent(transform, false);
                alarmLoop = go.AddComponent<AudioSource>();
                alarmLoop.playOnAwake = false;
                alarmLoop.loop = true;
                alarmLoop.clip = ProtoAudio.Clip(ProtoSound.ClockAlarm);
                alarmLoop.rolloffMode = AudioRolloffMode.Logarithmic;
                alarmLoop.minDistance = 3f;
                alarmLoop.maxDistance = 32f;
                alarmLoop.dopplerLevel = 0f;
                alarmFilter = go.AddComponent<AudioLowPassFilter>();
            }
            if (alarmLoop.clip == null) return;
            var at = clingShown && deathVisual != null ? deathVisual.position : transform.position;
            alarmLoop.transform.position = at;
            var muffled = SwingDoor.InClosedWardrobe(at);
            var loud = ClingLoud;
            alarmLoop.spatialBlend = LatchedToLocal ? 0.3f : 1f;
            alarmLoop.volume = (muffled ? 0.25f : loud ? 0.85f : 0.6f) * 0.68f;
            alarmLoop.pitch = loud ? 1.18f : 1.05f;
            alarmFilter.cutoffFrequency = muffled ? 1500f : 22000f;
            if (!alarmLoop.isPlaying) alarmLoop.Play();
        }
    }
}
