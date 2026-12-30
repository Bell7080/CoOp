using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // What v0.27 added to all of them (host decides, every peer shows):
    //  - running out of power shows: at 50 / 25 / 10 % they go dim, limp and slow down, and under 25 % they need
    //    longer to get an attack ready;
    //  - they get in each other's way: a charging TV knocks others out, a gust blows a spider off its wall, and
    //    whoever was knocked out stands staring at the culprit for a moment (it costs nobody any power);
    //  - a flashlight in its face makes the clock spider flinch;
    //  - shut out by the ship's door they pace in front of it and hammer on it (the face shows in ShipFaces).
    public sealed partial class TempMonster
    {
        // ---------- running low ----------

        public const float SlowAttack = 0.3f;          // seconds longer to get ready, under a quarter

        // 0 = fine, 1 = under a half, 2 = under a quarter, 3 = under a tenth. The disguised never show it.
        public int Weakness
        {
            get
            {
                if (!IsSpawned || Mode.Value is CreatureMode.Disguised or CreatureMode.Dead || Capacity <= 0) return 0;
                var left = Power.Value / Capacity;
                return left > 0.5f ? 0 : left > 0.25f ? 1 : left > 0.1f ? 2 : 3;
            }
        }

        private float HurtHaste => Weakness switch { 0 => 1f, 1 => 0.9f, 2 => 0.8f, _ => 0.65f };
        private float AttackDelay => Weakness >= 2 ? SlowAttack : 0f;
        private float prepUntil;

        private Renderer[] skins;
        private int shownWeakness = -1;

        // Every peer: dimmer the emptier it is, stuttering at the end. (One texture per creature, so its screen and
        // eyes go dim together with the rest of it.)
        private void UpdateWeakLook()
        {
            var weak = Weakness;
            if (weak == 0 && shownWeakness <= 0) { shownWeakness = 0; return; }
            shownWeakness = weak;
            skins ??= (CreatureVisual != null ? CreatureVisual : gameObject).GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var level = weak switch { 0 => 1f, 1 => 0.78f, 2 => 0.58f, _ => 0.4f };
            if (weak >= 2 && Mathf.PerlinNoise(Time.time * 7f, NetworkObjectId % 64) > (weak == 3 ? 0.55f : 0.68f)) level *= 0.55f;
            foreach (var r in skins)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColor, new Color(level, level, level, 1f));
                r.SetPropertyBlock(block);
            }
        }

        // ---------- each other ----------

        public const float RammedStun = 3f;
        public const float GlareSeconds = 4f;
        private TempMonster culprit;
        private float glareUntil;
        private readonly System.Collections.Generic.HashSet<TempMonster> rammed = new();

        public TempMonster GlaringAt => glareUntil > 0f ? culprit : null;

        // Host: another creature knocked it out.
        private bool ServerKnockedBy(TempMonster by, float seconds)
        {
            if (by == null || by == this || Mode.Value == CreatureMode.Disguised || !ServerZap(seconds)) return false;
            culprit = by;
            return true;
        }

        // Host: up again (or still down), it turns on whoever did that. True while it stares.
        private bool ServerTickGlare()
        {
            if (culprit == null) return false;
            if (!culprit.Alive) { culprit = null; glareUntil = 0f; return false; }
            if (glareUntil <= 0f) glareUntil = Time.time + GlareSeconds;
            if (Time.time >= glareUntil) { culprit = null; glareUntil = 0f; nextRepath = 0f; return false; }
            HaltAgent();
            FaceTowards(culprit.transform.position, 240f);
            if (Chasing.Value) Chasing.Value = false;
            return true;
        }

        // Host, TV: whoever else stands in the line of its charge.
        private void ServerRamOthers()
        {
            foreach (var m in All)
            {
                if (m == null || m == this || !m.IsSpawned || !m.Alive || rammed.Contains(m) || m.OffFloor) continue;
                var offset = m.transform.position - transform.position;
                if (Flat(offset).magnitude > AttackRange || Mathf.Abs(offset.y) > 1.6f) continue;
                if (Vector3.Dot(Flat(offset), chargeDirection) < 0f || TvWallBetween(transform.position + Vector3.up, m.transform.position + Vector3.up)) continue; // (in front of it, not behind a wall)
                rammed.Add(m);
                if (m.ServerKnockedBy(this, RammedStun)) RamFxRpc(m.transform.position + Vector3.up);
            }
        }

        // Host, fan: its gust blows a spider off the wall, or along the floor.
        private void ServerBlowSpiders(Vector3 origin, Vector3 forward)
        {
            foreach (var m in All)
            {
                if (m == null || m == this || !m.IsSpawned || !m.Alive || m.Kind != CreatureKind.ClockSpider || m.Mode.Value != CreatureMode.Active) continue;
                var offset = Flat(m.transform.position - transform.position);
                if (offset.magnitude > GustRange || (offset.sqrMagnitude > 0.01f && Vector3.Angle(forward, offset) > GustHalfAngle)) continue;
                if (SkinnedHitboxes.Linecast(origin, m.transform.position + m.transform.up * 0.4f, transform, m.transform, out _)) continue;
                var away = offset.sqrMagnitude > 0.01f ? offset.normalized : forward;
                if (m.surface == Surface.Falling) continue;
                if (m.OffFloor)
                {
                    m.ServerStartFall(null);
                    m.fallVelocity = away * 3f;
                    m.stunOnLanding = this;
                }
                else m.agent.Move(away * (GustPush * 0.25f * 0.4f));
            }
        }

        private TempMonster stunOnLanding;

        // Host, spider: just hit the floor.
        private void ServerLandedFromGust()
        {
            var by = stunOnLanding;
            stunOnLanding = null;
            if (by != null && Mode.Value == CreatureMode.Active) ServerKnockedBy(by, LandStun);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void RamFxRpc(Vector3 at)
        {
            ProtoAudio.Play(ProtoSound.Bang, at, 0.8f);
            ProtoAudio.PlayPitched(ProtoSound.StingerMetal, at, 0.6f, 1.2f);
        }

        // ---------- a light in its face (spider) ----------

        public const float DazzleRange = 6f, DazzleSeconds = 1.2f, DazzleCooldown = 8f;
        private float dazzledUntil, nextDazzle;
        public bool Dazzled => Time.time < dazzledUntil;

        // Any peer: this player's flashlight is on the creature's face.
        private bool LitInTheFace(PlayerHealth p, float range)
        {
            if (p == null || !p.IsSpawned || p.IsDead.Value) return false;
            if (!p.TryGetComponent<PlayerFlashlight>(out var torch) || !torch.IsSpawned || !torch.On.Value) return false;
            if (!p.TryGetComponent<PlayerInteractor>(out var aim)) return false;
            var me = transform.position + transform.up * EyeHeight;
            var eye = aim.EyePosition;
            var toMe = me - eye;
            if (toMe.magnitude > range || Vector3.Angle(aim.AimForward, toMe) > BeamHalfAngle * 0.6f) return false;
            if (Vector3.Angle(transform.forward, -toMe) > 75f) return false;   // from the front only
            return !SkinnedHitboxes.Linecast(eye, me, transform, p.transform, out _);
        }

        // Host. True while it flinches.
        private bool ServerTickDazzle()
        {
            if (Kind != CreatureKind.ClockSpider || Mode.Value != CreatureMode.Active) return false;
            if (Dazzled) return true;
            if (Time.time < nextDazzle) return false;
            foreach (var p in PlayerHealth.All)
            {
                if (!LitInTheFace(p, DazzleRange)) continue;
                dazzledUntil = Time.time + DazzleSeconds;
                nextDazzle = Time.time + DazzleCooldown;
                lungeUntil = 0f;
                DazzleFxRpc();
                return true;
            }
            return false;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void DazzleFxRpc() => ProtoAudio.PlayPitched(ProtoSound.NoticeSpider, transform.position + Vector3.up * 0.5f, 0.7f, 1.45f);

        // Every peer, spider: its eyes throw the beam back.
        private Light eyeShine;
        private float nextShineCheck, shine, shineWanted;

        public float EyeShine => shine;

        private void UpdateEyeShine()
        {
            if (Kind != CreatureKind.ClockSpider) return;
            if (Time.time >= nextShineCheck)
            {
                nextShineCheck = Time.time + 0.1f;
                shineWanted = 0f;
                if (IsSpawned && !PoweredDown)
                    foreach (var p in PlayerHealth.All) if (LitInTheFace(p, 12f)) { shineWanted = 1f; break; }
            }
            shine = Mathf.MoveTowards(shine, shineWanted, Time.deltaTime * 6f);
            if (eyeShine == null)
            {
                if (shine <= 0f) return;
                eyeShine = new GameObject("EyeShine").AddComponent<Light>();
                eyeShine.transform.SetParent(transform, false);
                eyeShine.type = LightType.Point;
                eyeShine.range = 1.1f;
                eyeShine.color = new Color(1f, 0.93f, 0.62f);
                eyeShine.shadows = LightShadows.None;
            }
            eyeShine.enabled = shine > 0f;
            eyeShine.transform.position = transform.position + transform.up * EyeHeight + transform.forward * 0.42f;
            eyeShine.intensity = 3.2f * shine;
        }

        // ---------- at the ship's door ----------

        public const float SiegeMin = 8f, SiegeMax = 12f;
        // Pacing and knocking outside the shut door (every peer: ShipFaces shows its face at the windows).
        public readonly NetworkVariable<bool> AtShipDoor = new(false);
        private float siegeUntil, nextKnock, nextPace;
        private bool sieged;
        private Vector3 pacePoint;
        public int Knocks { get; private set; }

        private static Vector3 DoorPosition => StageDirector.Instance != null && StageDirector.Instance.ShipDoor != null
            ? StageDirector.Instance.ShipDoor.transform.position : MapPlanDoor;
        private static readonly Vector3 MapPlanDoor = CoOpHorror.Map.MapPlan.ShipDoor;

        private static bool ShipShut => StageDirector.Instance != null && StageDirector.Instance.IsSpawned
            && StageDirector.Instance.ShipDoor != null && !StageDirector.Instance.ShipDoor.Open.Value;

        public static bool InsideShip(Vector3 p) => p.x > -26f && p.x < -18.1f && p.z > -23f && p.z < -15f && p.y > -0.5f && p.y < 5f;

        // Host: the one it is after is behind the shut door.
        private bool ServerStartSiege()
        {
            if (siegeUntil > 0f) return true;
            if (sieged || target == null || !Searches || Blackout || OffFloor || !ShipShut) return false;
            if (!InsideShip(target.transform.position) || InsideShip(transform.position)) return false;
            if (Flat(DoorPosition - transform.position).magnitude > 25f) return false;
            sieged = true;
            siegeUntil = Time.time + 30f;               // (the clock starts once it is there)
            nextKnock = nextPace = 0f;
            target = null;
            sawHide = targetWasIn = false;
            investigating = false;
            Recognizing.Value = false;
            Chasing.Value = false;
            lungeUntil = 0f;
            ServerEndSearch();
            return true;
        }

        private void ServerEndSiege()
        {
            siegeUntil = 0f;
            if (AtShipDoor.Value) AtShipDoor.Value = false;
        }

        // True: it is busy with the door.
        private bool ServerTickSiege()
        {
            if (siegeUntil <= 0f) return false;
            if (!ShipShut)
            {
                // it opened: in it goes
                ServerEndSiege();
                investigating = true;
                noisePosition = DoorPosition + Vector3.left * 2f;
                lingerUntil = 0f;
                return false;
            }
            if (Time.time >= siegeUntil) { ServerEndSiege(); return false; }
            var there = Flat(DoorPosition + Vector3.right * 1.6f - transform.position).magnitude < 2.6f;
            if (there && !AtShipDoor.Value)
            {
                AtShipDoor.Value = true;
                siegeUntil = Time.time + Random.Range(SiegeMin, SiegeMax);
                nextKnock = Time.time + 0.5f;
            }
            if (!AtShipDoor.Value)
            {
                agent.speed = InvestigateSpeed * SurgeHaste;
                MoveTo(DoorPosition + Vector3.right * 1.6f);
                return true;
            }
            if (Time.time >= nextKnock)
            {
                // steps up, hammers a few times
                if (Flat(DoorPosition + Vector3.right * 1.1f - transform.position).magnitude < 1.5f)
                {
                    HaltAgent();
                    FaceTowards(DoorPosition, 400f);
                    if (Vector3.Angle(Flat(transform.forward), Flat(DoorPosition - transform.position)) > 25f) return true;
                    Knocks++;
                    nextKnock = Time.time + Random.Range(1.3f, 2.4f);
                    nextPace = Time.time + 0.7f;
                    KnockFxRpc();
                    return true;
                }
                agent.speed = PatrolSpeed * 1.3f * SurgeHaste;
                MoveTo(DoorPosition + Vector3.right * 1.1f);
                return true;
            }
            if (Time.time >= nextPace)
            {
                nextPace = Time.time + Random.Range(1f, 1.8f);
                pacePoint = DoorPosition + new Vector3(Random.Range(1.2f, 2.2f), 0f, Random.Range(-1.6f, 1.6f));
                nextRepath = 0f;
            }
            agent.speed = PatrolSpeed * SurgeHaste;
            MoveTo(pacePoint);
            return true;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void KnockFxRpc()
        {
            ProtoAudio.PlayPitched(ProtoSound.DoorKnock, DoorPosition + Vector3.up * 1.2f, 0.9f, Random.Range(0.9f, 1.08f));
            var rig = GetComponentInChildren<RigAnimator>();
            if (rig != null) rig.PlayOnce(rig.AttackState, 0.5f);
        }

        // ---------- their own voices ----------

        public ProtoSound StepSound => Kind switch
        {
            CreatureKind.TvWalker => ProtoSound.StepTv,
            CreatureKind.FanCrawler => ProtoSound.StepFan,
            CreatureKind.ClockSpider => ProtoSound.StepSpider,
            CreatureKind.PowerStrip => ProtoSound.StepStrip,
            CreatureKind.KettleWalker => ProtoSound.StepKettle,
            CreatureKind.SnapCamera => ProtoSound.StepSpider,
            CreatureKind.MicrowaveWalker or CreatureKind.ClockMan => ProtoSound.StepTv,
            CreatureKind.VacuumBeast => ProtoSound.StepFan,
            _ => ProtoSound.Clunk,
        };

        private ProtoSound NoticeSound => Kind switch
        {
            CreatureKind.TvWalker => ProtoSound.NoticeTv,
            CreatureKind.FanCrawler => ProtoSound.NoticeFan,
            CreatureKind.ClockSpider => ProtoSound.NoticeSpider,
            CreatureKind.BlanketGhost => ProtoSound.NoticeBlanket,
            _ => ProtoSound.MonsterNotice,
        };

        private ProtoSound HitSound => Kind switch
        {
            CreatureKind.TvWalker => ProtoSound.HitTv,
            CreatureKind.FanCrawler => ProtoSound.HitFan,
            CreatureKind.ClockSpider => ProtoSound.HitSpider,
            _ => ProtoSound.MonsterHit,
        };

        private ProtoSound LungeSound => Kind switch
        {
            CreatureKind.TvWalker => ProtoSound.AttackTv,
            CreatureKind.FanCrawler => ProtoSound.AttackFan,
            CreatureKind.ClockSpider => ProtoSound.AttackSpider,
            _ => ProtoSound.MonsterLunge,
        };
    }
}
