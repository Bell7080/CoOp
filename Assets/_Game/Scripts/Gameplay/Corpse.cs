using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The discharged body a dead player leaves behind (spawned by the host from the player prefab's
    // CorpsePrefab). A teammate holds E on it to pour in their own energy (PlayerReviver: costs 30 health)
    // and the player comes back here at 1 health. Keep the button down to carry it with telekinesis — into the ship, where
    // the ship's surge right before launch revives it. What was in the dead player's tank stays in the body: with
    // power in it, the left button drinks (while your tank has room) and the right button carries; what is left goes
    // back to its owner when they come back.
    // (The surge: see above.) The dead player meanwhile spectates as a ghost.
    public sealed class Corpse : Grabbable, INoseTarget
    {
        public const float HitCooldown = 0.22f; // per hitter, host side
        public const int MinHit = 10;
        public const int MaxHit = 15;
        public const ulong NoPlayer = ulong.MaxValue;

        public static readonly List<Corpse> Bodies = new();

        public Renderer BodyRenderer;
        public Renderer HeadRenderer;
        public Transform Model;          // the slumped mole (presentation; flops around)
        public Transform Blood;          // legacy flat pool decal (pre-v0.18 prefabs): hidden; CorpseBleed spills real blood

        // Floppy corpse (presentation only): lying, the lump sags flat and its limbs splay; lifted, it hangs
        // round and heavy, drags behind its motion, and its head, arms, legs and nose droop
        // toward the ground; hitting the floor squashes it. Thick, slow springs: a heavy, viscous body.
        private static readonly Vector3 LyingScale = new(1.25f, 0.42f, 1.2f);
        // (The same along every axis: a squashed body's 223 hulls are cooked again whenever a bone turns, which cost
        // 13 ms a frame for as long as somebody carried it. Head, limbs and nose still droop.)
        private static readonly Vector3 HangingScale = new(0.94f, 0.94f, 0.94f);
        private const float SquashedPose = 0.05f;   // seconds between poses on the way from one to the other
        private static readonly string[] DroopBones = { "Head", "Nose1", "ArmL1", "ArmL2", "ArmR1", "ArmR2", "LegL", "LegR" };
        private Transform[] droop;
        private Quaternion[] droopBind;
        private Vector3 scale, scaleVelocity, lastPosition, lastVelocity, lean, leanVelocity;
        private float hang, droopAmount;
        private float nextPose;
        private bool posed;             // lying in its final pose
        private Quaternion posedAt = Quaternion.identity;
        private CorpseBleed bleed;
        private Quaternion modelBaseRotation;
        private Vector3 modelBasePosition;

        public readonly NetworkVariable<ulong> PlayerObjectId = new(NoPlayer);
        public readonly NetworkVariable<ulong> PlayerClientId = new(0);
        public readonly NetworkVariable<float> Power = new(0f);
        private float nextNoise;
        private Collider[] pieces;

        public bool HasPower => IsSpawned && Power.Value > 0.5f;
        private bool DrinksWith(PlayerInteractor who) => HasPower && !PlayerNose.TankFull(who) && !HeldBy(who) && !who.HandsFull;
        public override bool NoseLatches(PlayerInteractor who, bool right) => !right && DrinksWith(who);

        // Host: takes everything out of it (its owner is back, or the ship has cashed it in).
        public float ServerTakePower()
        {
            if (!IsServer) return 0f;
            var watts = Power.Value;
            Power.Value = 0f;
            return watts;
        }

        public override string HoverInfo(PlayerInteractor who) => HasPower ? DisplayName + "\n" + GameText.Format("hover.applianceWatts", Mathf.CeilToInt(Power.Value)) : string.Empty;

        public Vector3 NosePoint(Vector3 from)
        {
            pieces ??= GetComponentsInChildren<Collider>(true);
            var piece = SkinnedHitboxes.Nearest(pieces, from, out var surface);
            return piece == null ? transform.position + Vector3.up * 0.2f : Vector3.Lerp(surface, piece.bounds.center, 0.2f);
        }

        private MaterialPropertyBlock block;
        private float flashUntil;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public override string DisplayName => GameText.Format("corpse.name", PlayerClientId.Value);
        protected override bool ResetToHomeOnSpawn => false;

        protected override void Awake()
        {
            // HIGHEST RULE (AGENTS.md): the body lies there as its bone hulls (convex, so the rigidbody can move
            // them), not as the old flat box around it. Before Grabbable collects its solid colliders.
            foreach (var box in GetComponents<BoxCollider>()) DestroyImmediate(box);
            SkinnedHitboxes.Ensure(gameObject, Model != null ? Model : transform);
            base.Awake();
            Bodies.Add(this);
            block = new MaterialPropertyBlock();
            scale = LyingScale;
            // The blood is its own object now (BloodPool, spilled by CorpseBleed), not a sheet stuck to the body.
            if (Blood != null) Blood.gameObject.SetActive(false);
            bleed = GetComponent<CorpseBleed>();
            if (bleed == null) bleed = gameObject.AddComponent<CorpseBleed>();
            bleed.Body = BodyRenderer;
            if (Model != null)
            {
                modelBaseRotation = Model.localRotation;
                modelBasePosition = Model.localPosition;
                var list = new List<Transform>();
                foreach (var name in DroopBones)
                    foreach (var t in Model.GetComponentsInChildren<Transform>(true))
                        if (t.name == name) { list.Add(t); break; }
                droop = list.ToArray();
                droopBind = new Quaternion[droop.Length];
                for (var i = 0; i < droop.Length; i++) droopBind[i] = droop[i].localRotation;
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            lastPosition = transform.position;
            bleed.Begin();
        }

        public override void OnDestroy()
        {
            Bodies.Remove(this);
            base.OnDestroy();
        }

        public static Corpse Of(ulong playerObjectId)
        {
            foreach (var c in Bodies) if (c != null && c.IsSpawned && c.PlayerObjectId.Value == playerObjectId) return c;
            return null;
        }

        public PlayerHealth Player =>
            IsSpawned && NetworkManager != null && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(PlayerObjectId.Value, out var obj)
                ? obj.GetComponent<PlayerHealth>() : null;

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            var player = Player;
            if (player == null || !player.IsDead.Value || HeldBy(who)) return InteractKind.None;
            var mine = who.GetComponent<PlayerHealth>();
            var canRevive = mine != null && mine.Health.Value > PlayerReviver.Cost;
            var revive = canRevive
                ? GameText.Format("interact.reviveHold", PlayerClientId.Value, PlayerReviver.Cost, player.RevivePercent)
                : GameText.Format("interact.reviveWeak", PlayerReviver.Cost);
            if (who.HandsFull)
            {
                prompt = revive;
                return InteractKind.None;
            }
            prompt = revive + " · " + (DrinksWith(who)
                ? GameText.Format("interact.corpseDrink", Mathf.CeilToInt(Power.Value)) : GameText.Get("interact.corpseCarry"));
            return InteractKind.Hold;
        }

        // Right button: carries it while the left one drinks.
        public override InteractKind DescribeRight(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            var player = Player;
            if (player == null || !player.IsDead.Value || HeldBy(who) || !DrinksWith(who)) return InteractKind.None;
            prompt = GameText.Get("interact.corpseCarryRight");
            return InteractKind.Hold;
        }

        public override bool ServerHoldRight(PlayerInteractor who, float dt) => Player != null && ServerGrabTick(who);

        // Spark when a revive completes (PlayerReviver).
        public void ServerReviveFx()
        {
            if (IsSpawned) HitFxRpc();
        }

        public override bool ServerHold(PlayerInteractor who, float dt)
        {
            if (Player == null) return false;
            if (!who.TryGetComponent<PlayerNose>(out var nose) || nose.Attached.Value != NetworkObjectId) return ServerGrabTick(who);
            // the nose is on it: drinking, until it is empty or the drinker is full (then a new press carries)
            if (!HasPower || nose.IsFull) return false;
            Power.Value = Mathf.Max(0f, Power.Value - Suction.ServerDrink(who, nose, Power.Value, dt, false));
            if (Time.time >= nextNoise)
            {
                nextNoise = Time.time + Appliance.NoisePeriod;
                Noise.Emit(transform.position, Noise.DrainRadius(30) * Suction.NoiseFactor(this), NoiseKind.Drain);
            }
            return HasPower;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void HitFxRpc()
        {
            flashUntil = Time.time + 0.15f;
            ProtoAudio.Play(ProtoSound.Zap, transform.position, 0.7f);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!IsSpawned) return;
            bleed.Held = IsHeld;
            if (Model == null) return;
            var velocity = (transform.position - lastPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
            var dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 1f / 30f); // (a hitch must not make the spring overshoot)
            lastPosition = transform.position;
            if (velocity.sqrMagnitude > 400f) velocity = Vector3.zero; // teleports
            var accel = (velocity - lastVelocity) / dt;
            lastVelocity = velocity;

            hang = Mathf.MoveTowards(hang, IsHeld ? 1f : 0f, dt * 2.5f);
            var target = Vector3.Lerp(LyingScale, HangingScale, hang);
            // landing hard: a squash that oozes back
            if (accel.y > 25f) scaleVelocity += new Vector3(1.2f, -2.5f, 1.2f) * Mathf.Clamp01(accel.y / 120f);
            // viscous spring (over-damped)
            scaleVelocity += (target - scale) * (60f * dt) - scaleVelocity * Mathf.Min(1f, 12f * dt);
            scale += scaleVelocity * dt;
            // (never squashed to nothing or inside out: its hulls take this scale)
            for (var i = 0; i < 3; i++) scale[i] = Mathf.Clamp(scale[i], 0.3f, 1.6f);
            if (hang >= 1f && (target - scale).sqrMagnitude < 1e-4f && scaleVelocity.sqrMagnitude < 0.01f) { scale = target; scaleVelocity = Vector3.zero; }
            droopAmount = Mathf.MoveTowards(droopAmount, Mathf.Lerp(0.45f, 0.85f, hang), dt * 1.5f);
            // Lying still: the pose stays exactly as it is. (A squashed body's hulls are cooked again on every change of
            // a bone, however small.)
            var settled = !IsHeld && hang <= 0f && Mathf.Approximately(droopAmount, 0.45f) && scaleVelocity.sqrMagnitude < 1e-5f
                && (target - scale).sqrMagnitude < 1e-5f && lean.sqrMagnitude < 0.01f && Quaternion.Angle(posedAt, transform.rotation) < 1f;
            if (settled && posed) return;
            if (scale != HangingScale)
            {
                if (!settled && Time.time < nextPose) return;
                nextPose = Time.time + SquashedPose;
            }
            posed = settled;
            posedAt = transform.rotation;
            Model.localScale = scale;
            // hanging: it dangles below the hold point and trails behind its motion
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            var leanTarget = new Vector3(Mathf.Clamp(flat.z * 6f, -25f, 25f), 0f, Mathf.Clamp(-flat.x * 6f, -25f, 25f)) * hang;
            lean = Vector3.SmoothDamp(lean, leanTarget, ref leanVelocity, 0.35f);
            Model.localRotation = Quaternion.Inverse(transform.rotation) * Quaternion.Euler(lean.x, 0f, lean.z) * transform.rotation * modelBaseRotation;
            Model.localPosition = modelBasePosition + Vector3.down * (0.35f * hang);

            // head, arms, legs and nose sag toward the ground (more when lifted)
            if (droop == null) return;
            for (var i = 0; i < droop.Length; i++)
            {
                var bone = droop[i];
                if (bone == null) continue;
                bone.localRotation = droopBind[i];
                var tip = bone.childCount > 0 ? bone.GetChild(0).position - bone.position : bone.up;
                if (tip.sqrMagnitude < 1e-6f) continue;
                var toDown = Quaternion.FromToRotation(tip, Vector3.down);
                bone.rotation = Quaternion.Slerp(Quaternion.identity, toDown, droopAmount) * bone.rotation;
            }
        }

        private void Update()
        {
            if (!IsSpawned) return;
            // Host: down a pit (killed over it, thrown in): it comes back aboard, like the body of one who fell to
            // their death. It would fall for good otherwise, and nobody could bring them round.
            if (IsServer && transform.position.y < PlayerHealth.FallKillHeight)
            {
                ServerTeleport(Networking.RoomController.PickRespawnPosition(transform) - Vector3.up * 0.6f);
                Debug.Log("[ElecMole] A body from the pit is back aboard");
            }
            // Soaked in blood; a spark of current now and then (and when someone pours energy in).
            var color = new Color(0.5f, 0.05f, 0.04f);
            if (Time.time < flashUntil || Random.value < 0.008f) color = new Color(0.55f, 0.9f, 1f);
            Tint(BodyRenderer, color);
            Tint(HeadRenderer, color);
        }

        private void Tint(Renderer r, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(block);
            block.SetColor(BaseColor, c);
            r.SetPropertyBlock(block);
        }
    }
}
