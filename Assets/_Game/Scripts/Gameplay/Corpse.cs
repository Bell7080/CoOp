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
        public Transform Model;          // the melted mole (presentation)
        public Transform[] Jelly = System.Array.Empty<Transform>(); // its jelly bones (ElecMoleMelt), children of Model
        public float NoseFrom, NoseTo;   // where the nose starts and ends along the model's z (ElecMoleMelt)
        public Transform Blood;          // legacy flat pool decal (pre-v0.18 prefabs): hidden; CorpseBleed spills real blood

        // A lump of slime (presentation only; 2026-12-24, 우성). Its mesh is already melted (ElecMoleMelt); here every
        // jelly bone hangs on a soft spring in the world, tied to its neighbours, so the lump lags behind its own
        // motion, wobbles on after a stop, spreads when it lands, gives way to feet, and lifted it sags like dough:
        // the rim and the nose droop round the hold. The bones only move, they are never scaled or turned, and the
        // hulls ride along with the skin (MoveHulls).
        private const float Wobble = 11.5f;          // spring, radians a second (about 1.8 wobbles a second)
        private const float WobbleDamping = 0.2f;    // 1 = none left over
        private const float Neighbours = 70f;        // how strongly a wave runs on to the next bones
        private const float MostLying = 0.13f, MostHanging = 0.24f; // metres a bone may leave its place
        private const float LiftLying = 0.05f;       // ... upward, on the floor (never down into it)
        private const float FootReach = 0.38f;       // a foot this close pushes the slime
        private const float WobbleStep = 1f / 90f;
        private const float Sticky = 9f;             // how hard the lying slime clings to the floor when shoved
        private const float WobbleFor = 1.1f, CalmDown = 1.2f, SetDown = 0.7f; // seconds it wobbles freely after its last move, then sets
        private Vector3[] jellyRest, jellyAt, jellyVelocity, jellyOffset;
        private int[][] jellyNext;
        private float jellyReach, hang, calm;
        private bool jellyLoose, still;
        private HullRide[] rides;
        private Vector3 lastPosition;
        private Quaternion lastRotation;
        private CorpseBleed bleed;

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
            var hitboxes = SkinnedHitboxes.Ensure(gameObject, Model != null ? Model : transform);
            base.Awake();
            Bodies.Add(this);
            block = new MaterialPropertyBlock();
            // The blood is its own object now (BloodPool, spilled by CorpseBleed), not a sheet stuck to the body.
            if (Blood != null) Blood.gameObject.SetActive(false);
            bleed = GetComponent<CorpseBleed>();
            if (bleed == null) bleed = gameObject.AddComponent<CorpseBleed>();
            bleed.Body = BodyRenderer;
            FindJelly();
            RideHulls(hitboxes);
            // the hulls wobble; the weight does not: a steady middle, or the lump would rock itself about
            if (jellyRest != null && TryGetComponent<Rigidbody>(out var rigid))
            {
                rigid.centerOfMass = new Vector3(0f, 0.1f, 0f);
                rigid.inertiaTensor = new Vector3(1.6f, 3f, 1.6f);
                rigid.inertiaTensorRotation = Quaternion.identity;
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            RestJelly();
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
            JoltJelly(1.2f);
            ProtoAudio.Play(ProtoSound.Zap, transform.position, 0.7f);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!IsSpawned) return;
            bleed.Held = IsHeld;
            Wobbles(IsHeld, Time.deltaTime);
        }

        private void FindJelly()
        {
            if (Model == null || Jelly == null || Jelly.Length == 0) return;
            foreach (var bone in Jelly) if (bone == null) return;
            var n = Jelly.Length;
            jellyRest = new Vector3[n];
            jellyAt = new Vector3[n];
            jellyVelocity = new Vector3[n];
            jellyOffset = new Vector3[n];
            jellyNext = new int[n][];
            for (var i = 0; i < n; i++)
            {
                jellyRest[i] = Jelly[i].localPosition;
                jellyReach = Mathf.Max(jellyReach, new Vector2(jellyRest[i].x, jellyRest[i].z).magnitude);
            }
            for (var i = 0; i < n; i++)
            {
                var near = new List<int>();
                for (var k = 0; k < n; k++) if (k != i && (jellyRest[k] - jellyRest[i]).sqrMagnitude < 0.34f * 0.34f) near.Add(k);
                jellyNext[i] = near.ToArray();
            }
            RestJelly();
        }

        private void RestJelly()
        {
            lastPosition = transform.position;
            lastRotation = transform.rotation;
            still = false;
            if (jellyRest == null) return;
            for (var i = 0; i < jellyRest.Length; i++)
            {
                jellyVelocity[i] = Vector3.zero;
                jellyAt[i] = Model.TransformPoint(JellyPlace(i));
                Jelly[i].localPosition = JellyPlace(i);
            }
            MoveHulls();
        }

        // Where a bone wants to be: in the lump as it lies, or hanging round the hold - the further out, the deeper.
        private Vector3 JellyPlace(int i)
        {
            var rest = jellyRest[i];
            if (hang <= 0f) return rest;
            var out01 = Mathf.Clamp01(new Vector2(rest.x, rest.z).magnitude / Mathf.Max(0.01f, jellyReach));
            var ease = hang * hang * (3f - 2f * hang);
            return rest + new Vector3(-rest.x * 0.34f * out01, 0.05f - 0.36f * out01 * out01, -rest.z * 0.34f * out01) * ease;
        }

        // ---------- right way up ----------
        // Slime has no back to lie on: dropped upside down or on its edge it rolls over, face up. Something in the way
        // (furniture) and it gives up after a few tries, until it is moved again.
        private const float RightedUp = 0.94f, TippedUp = 0.55f, RollSeconds = 1.4f;
        private const int RollTries = 3;
        private float rollUntil, nextRoll;
        private int rolls;

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!IsServer || !IsSpawned || Body.isKinematic) return;
            if (IsHeld) { rolls = 0; rollUntil = nextRoll = 0f; return; }
            // Slime clings: a kick moves it on a little. (It shot off at 4.6 m/s and climbed whatever stood in the way.)
            var way = Body.linearVelocity;
            if (Mathf.Abs(way.y) < 0.6f && way.x * way.x + way.z * way.z > 0.03f * 0.03f) Body.AddForce(new Vector3(way.x, 0f, way.z) * -Sticky, ForceMode.Acceleration);
            var up = transform.up;
            if (up.y > RightedUp) { rolls = 0; rollUntil = 0f; return; }
            if (Time.time >= rollUntil)
            {
                if (up.y > TippedUp || rolls >= RollTries || Time.time < nextRoll) return;
                rolls++;
                rollUntil = Time.time + RollSeconds;
                nextRoll = rollUntil + 0.6f;
            }
            var axis = Vector3.Cross(up, Vector3.up);
            axis = axis.sqrMagnitude > 0.01f ? axis.normalized : transform.forward; // (flat on its face: over its side)
            var angle = Vector3.Angle(up, Vector3.up) * Mathf.Deg2Rad;
            Body.AddTorque(axis * (110f * Mathf.Min(angle, 1f)) - Body.angularVelocity * 14f, ForceMode.Acceleration);
        }

        // Everything in the slime jumps (a revive's current).
        private void JoltJelly(float speed)
        {
            if (jellyRest == null) return;
            for (var i = 0; i < jellyVelocity.Length; i++) jellyVelocity[i] += Random.insideUnitSphere * speed + Vector3.up * (speed * 0.5f);
            jellyLoose = true;
        }

        // One frame of the slime. Public so that editor checks can run it without a network.
        public void Wobbles(bool held, float frame)
        {
            if (jellyRest == null || frame <= 0f) return;
            var moved = transform.position - lastPosition;
            if (moved.sqrMagnitude > 1.5f * 1.5f) { RestJelly(); return; } // (put somewhere else)
            var turned = Quaternion.Angle(lastRotation, transform.rotation);
            hang = Mathf.MoveTowards(hang, held ? 1f : 0f, frame * (held ? 2.2f : 5f));
            var poked = !held && Feet();
            // lying still: nothing to do until something moves it
            // (the last bit of rocking as the body itself settles, now a firm lump, does not count)
            var disturbed = held || hang > 0f || poked || jellyLoose || turned > 40f * frame || (moved / frame).sqrMagnitude > 0.25f * 0.25f;
            if (still && !disturbed)
            {
                if (transform.position != lastPosition || transform.rotation != lastRotation) { RestJelly(); still = true; }
                return;
            }
            // The wobbling hulls nudge the body and the nudged body wobbles: a badly lying lump would buck like that for
            // ever. So only a real shove counts as moved here (falling, thrown), not that rocking.
            var shoved = (moved / frame).sqrMagnitude > 0.8f * 0.8f || turned > 200f * frame;
            calm = still || held || hang > 0f || poked || jellyLoose || shoved ? 0f : calm + frame;
            var damping = Mathf.Lerp(WobbleDamping, 1f, (calm - WobbleFor) / CalmDown);
            jellyLoose = false;
            still = false;
            var fromPosition = lastPosition;
            var fromRotation = lastRotation;
            lastPosition = transform.position;
            lastRotation = transform.rotation;

            frame = Mathf.Min(frame, 0.1f);
            var steps = Mathf.Max(1, Mathf.CeilToInt(frame / WobbleStep));
            var dt = frame / steps;
            var set = Mathf.Clamp01((calm - WobbleFor - CalmDown) / SetDown); // and what is left sinks away
            var most = Mathf.Lerp(MostLying, MostHanging, hang) * (1f - set);
            var toLocal = Quaternion.Inverse(Model.rotation);
            var floor = hang > 0f ? FloorBelow() : float.NegativeInfinity;
            var upright = Mathf.Max(0f, Model.up.y);
            var n = jellyRest.Length;
            var fastest = 0f;
            var furthest = 0f;
            for (var s = 1; s <= steps; s++)
            {
                // (the body's own way through this frame, so a slow frame wobbles like a fast one)
                var t = s / (float)steps;
                var back = Vector3.Lerp(fromPosition, lastPosition, t) - lastPosition;
                var twist = Quaternion.Slerp(fromRotation, lastRotation, t) * Quaternion.Inverse(lastRotation);
                for (var i = 0; i < n; i++)
                    jellyOffset[i] = jellyAt[i] - (lastPosition + back + twist * (Model.TransformPoint(JellyPlace(i)) - lastPosition));
                fastest = furthest = 0f;
                for (var i = 0; i < n; i++)
                {
                    var next = jellyNext[i];
                    var pull = Vector3.zero;
                    foreach (var k in next) pull += jellyOffset[k] - jellyOffset[i];
                    if (next.Length > 0) pull *= Neighbours / next.Length;
                    // the rim and the nose are slower than the middle: the wave runs outward
                    var spring = Wobble * Mathf.Lerp(1.15f, 0.8f, Mathf.Clamp01(jellyRest[i].magnitude / Mathf.Max(0.01f, jellyReach)));
                    var place = jellyAt[i] - jellyOffset[i];
                    var v = jellyVelocity[i] + (pull - jellyOffset[i] * (spring * spring) - jellyVelocity[i] * (2f * damping * spring)) * dt;
                    var offset = toLocal * (jellyAt[i] + v * dt - place);
                    var local = toLocal * v;
                    if (hang < 0.5f)
                    {
                        // on the floor: what comes down on it runs outward instead (a splat)
                        if (offset.y < 0f)
                        {
                            offset.y = 0f;
                            if (local.y < 0f)
                            {
                                var way = new Vector3(jellyRest[i].x, 0f, jellyRest[i].z);
                                if (way.sqrMagnitude > 1e-4f) local += way.normalized * (-local.y * 0.45f);
                                local.y = 0f;
                            }
                        }
                        else if (offset.y > LiftLying) { offset.y = LiftLying; local.y = Mathf.Min(local.y, 0f); }
                    }
                    var far = offset.magnitude;
                    if (far > most)
                    {
                        var way = offset / far;
                        offset = way * most;
                        local -= way * Mathf.Max(0f, Vector3.Dot(local, way));
                        far = most;
                    }
                    jellyVelocity[i] = Model.rotation * local;
                    jellyAt[i] = place + Model.rotation * offset;
                    // what hangs down to the floor piles up there while it is being lifted
                    var least = floor + jellyRest[i].y * upright;
                    if (jellyAt[i].y < least) { jellyAt[i].y = least; jellyVelocity[i].y = Mathf.Max(0f, jellyVelocity[i].y); }
                    fastest = Mathf.Max(fastest, local.sqrMagnitude);
                    furthest = Mathf.Max(furthest, far);
                }
            }
            if (set >= 1f || (!held && hang <= 0f && !poked && fastest < 0.015f * 0.015f && furthest < 0.003f)) { RestJelly(); still = true; return; }
            for (var i = 0; i < n; i++) Jelly[i].localPosition = Model.InverseTransformPoint(jellyAt[i]);
            MoveHulls();
        }

        private static readonly RaycastHit[] Below = new RaycastHit[16];

        // The floor (or table) the carried slime hangs over; only what stands still counts.
        private float FloorBelow()
        {
            var from = Model.position + Vector3.up * 0.3f;
            var count = Physics.RaycastNonAlloc(from, Vector3.down, Below, 1.8f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            var floor = float.NegativeInfinity;
            for (var i = 0; i < count; i++)
                if (Below[i].rigidbody == null && Below[i].normal.y > 0.7f && Below[i].collider.GetComponentInParent<PlayerHealth>() == null) floor = Mathf.Max(floor, Below[i].point.y);
            return floor;
        }

        // ---------- hulls ----------
        // HIGHEST RULE (AGENTS.md): the skin follows four bones at once, so a hull that only went along with one of them
        // came up to 9 cm off the drooping lump. Each hull is carried by the very blend that carries the skin at its
        // middle, and tilts with the skin around it. It is moved and turned, never squashed: nothing is cooked again.
        public const float JellySpread = 0.17f;      // how softly the bones share the skin (ElecMoleMelt)
        private const float RideReach = 0.035f;      // how far to either side the tilt is read

        private struct HullRide
        {
            public Transform Hull;
            public int Bone;
            public Vector3 Pivot, Middle;            // the hull's middle, in its bone's and in the model's space
            public BoneWeight At, Left, Right, Back, Front;
        }

        // The jelly bones carrying a spot of the lying lump (model space): the nearest across the floor, softly. A bone
        // fades out before the next one takes its place among the four (all lose what the fifth would have), or the skin
        // would tear along that line. nose: how far along the nose (NoseWay; 0 on the body) - its own bone, the last
        // one, takes over there, once the fourth has faded. The mesh is skinned with this as well.
        public static BoneWeight JellyWeight(Vector3 at, Vector3[] rest, float nose)
        {
            var skinBones = rest.Length - 1;
            int b0 = 0, b1 = 0, b2 = 0, b3 = 0;
            float w0 = 0f, w1 = 0f, w2 = 0f, w3 = 0f, w4 = 0f;
            for (var b = 0; b < skinBones; b++)
            {
                float x = rest[b].x - at.x, z = rest[b].z - at.z;
                var w = Mathf.Exp(-(x * x + z * z) / (2f * JellySpread * JellySpread)) + 1e-9f;
                if (w > w0) { w4 = w3; b3 = b2; w3 = w2; b2 = b1; w2 = w1; b1 = b0; w1 = w0; b0 = b; w0 = w; }
                else if (w > w1) { w4 = w3; b3 = b2; w3 = w2; b2 = b1; w2 = w1; b1 = b; w1 = w; }
                else if (w > w2) { w4 = w3; b3 = b2; w3 = w2; b2 = b; w2 = w; }
                else if (w > w3) { w4 = w3; b3 = b; w3 = w; }
                else if (w > w4) w4 = w;
            }
            var less = Mathf.Lerp(w4, w3, Mathf.InverseLerp(0.05f, 0.25f, nose));
            var own = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.8f, nose));
            w0 += 1e-9f - less; w1 = Mathf.Max(0f, w1 - less); w2 = Mathf.Max(0f, w2 - less); w3 = Mathf.Max(0f, w3 - less);
            var share = (1f - own) / (w0 + w1 + w2 + w3);
            w0 *= share; w1 *= share; w2 *= share; w3 *= share;
            if (own > 0f)
            {
                b3 = skinBones; w3 = own;
                // (Unity wants the heaviest first)
                if (w3 > w2) { (b2, b3) = (b3, b2); (w2, w3) = (w3, w2); }
                if (w2 > w1) { (b1, b2) = (b2, b1); (w1, w2) = (w2, w1); }
                if (w1 > w0) { (b0, b1) = (b1, b0); (w0, w1) = (w1, w0); }
            }
            return new BoneWeight { boneIndex0 = b0, weight0 = w0, boneIndex1 = b1, weight1 = w1, boneIndex2 = b2, weight2 = w2, boneIndex3 = b3, weight3 = w3 };
        }

        // 0 where the nose leaves the face .. 1 at its tip.
        public static float NoseWay(float z, float from, float to) => Mathf.Clamp01((z - from) / Mathf.Max(0.01f, to - from));

        private void RideHulls(SkinnedHitboxes hitboxes)
        {
            rides = null;
            if (jellyRest == null || hitboxes == null) return;
            var nose = new HashSet<Collider>();
            if (HeadRenderer != null) foreach (var hull in hitboxes.HullsOf(HeadRenderer)) nose.Add(hull);
            var list = new List<HullRide>();
            foreach (var hull in hitboxes.Hulls)
            {
                var bone = System.Array.IndexOf(Jelly, hull.transform.parent);
                if (bone < 0 || hull.sharedMesh == null) continue;
                var pivot = hull.sharedMesh.bounds.center;
                var middle = jellyRest[bone] + pivot;
                var own = nose.Contains(hull);
                BoneWeight Weight(Vector3 at) => JellyWeight(at, jellyRest, own ? NoseWay(at.z, NoseFrom, NoseTo) : 0f);
                list.Add(new HullRide
                {
                    Hull = hull.transform, Bone = bone, Pivot = pivot, Middle = middle, At = Weight(middle),
                    Left = Weight(middle + Vector3.left * RideReach), Right = Weight(middle + Vector3.right * RideReach),
                    Back = Weight(middle + Vector3.back * RideReach), Front = Weight(middle + Vector3.forward * RideReach),
                });
            }
            rides = list.ToArray();
            MoveHulls();
        }

        private Vector3 JellyMoved(in BoneWeight w) =>
            jellyMoved[w.boneIndex0] * w.weight0 + jellyMoved[w.boneIndex1] * w.weight1 + jellyMoved[w.boneIndex2] * w.weight2 + jellyMoved[w.boneIndex3] * w.weight3;

        private Vector3[] jellyMoved;

        private void MoveHulls()
        {
            if (rides == null) return;
            jellyMoved ??= new Vector3[jellyRest.Length];
            for (var i = 0; i < jellyMoved.Length; i++) jellyMoved[i] = Jelly[i].localPosition - jellyRest[i];
            for (var i = 0; i < rides.Length; i++)
            {
                ref var ride = ref rides[i];
                var across = new Vector3(2f * RideReach, 0f, 0f) + JellyMoved(ride.Right) - JellyMoved(ride.Left);
                var along = new Vector3(0f, 0f, 2f * RideReach) + JellyMoved(ride.Front) - JellyMoved(ride.Back);
                var up = Vector3.Cross(along, across);
                var turn = up.sqrMagnitude > 1e-12f && up.y > 0f ? Quaternion.LookRotation(Vector3.Cross(across, up), up) : Quaternion.identity;
                // (its bone only moves, so the bone's space is the model's, shifted)
                var middle = ride.Middle + JellyMoved(ride.At) - Jelly[ride.Bone].localPosition;
                ride.Hull.SetLocalPositionAndRotation(middle - turn * ride.Pivot, turn);
            }
        }

        // Someone walking up against it pushes the slime ahead of their feet.
        private bool Feet()
        {
            var any = false;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value || !p.TryGetComponent<PlayerInteractor>(out var who)) continue;
                var feet = p.transform.position + Vector3.down;
                var gap = feet - transform.position;
                if (Mathf.Abs(gap.y) > 0.5f || new Vector2(gap.x, gap.z).sqrMagnitude > 1.1f * 1.1f) continue;
                var speed = new Vector3(who.MotionVelocity.x, 0f, who.MotionVelocity.z);
                if (speed.sqrMagnitude < 0.2f * 0.2f) continue;
                for (var i = 0; i < jellyAt.Length; i++)
                {
                    var away = jellyAt[i] - feet;
                    away.y = 0f;
                    var far = away.magnitude;
                    if (far > FootReach || far < 1e-3f) continue;
                    var push = (away / far * 0.5f + speed.normalized * 0.5f) * (Mathf.Min(speed.magnitude, 4f) * 5f * (1f - far / FootReach));
                    jellyVelocity[i] += push * Mathf.Min(Time.deltaTime, 0.05f);
                    any = true;
                }
            }
            return any;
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
