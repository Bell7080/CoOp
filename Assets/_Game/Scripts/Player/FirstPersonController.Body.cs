using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Map;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Player
{
    // v0.27: what a body goes through. Out of breath it pants (and is heard), a long drop squashes it flat, going
    // over the edge of a pit it hangs on by the nose for a moment, it can lean round a corner, and badly hurt it
    // limps and bleeds. The owner decides all of it (movement is the owner's), everyone else reads it here.
    public sealed partial class FirstPersonController
    {
        private static NetworkVariable<T> Mine<T>(T value) where T : unmanaged, System.IEquatable<T> =>
            new(value, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public readonly NetworkVariable<bool> Panting = Mine(false);
        public readonly NetworkVariable<bool> Hanging = Mine(false);
        public readonly NetworkVariable<Vector3> LedgePoint = Mine(Vector3.zero);   // where the nose holds on
        public readonly NetworkVariable<float> Lean = Mine(0f);                     // -1 left .. 1 right (as far as there is room)

        // ---------- out of breath ----------
        public const float PantRadius = 3f;      // how far the panting is heard
        public const float PantEvery = 1.7f;     // seconds between breaths (2026-12-24, 우성: getting stamina back was too much of a show)
        private float pantSway;

        // ---------- hurt ----------
        public const int HurtHealth = 30;
        public const float LimpSpeed = 0.9f;
        public const float TrailSeconds = 40f;   // how long the drops a hurt mole leaves stay on the floor
        public bool Limping => IsSpawned && health != null && !health.IsDead.Value && health.Health.Value <= HurtHealth;

        // ---------- a long drop ----------
        public const float SplatDrop = 2.2f, SplatSeconds = 1f, SplatRadius = 9f;
        private float fallTop = float.NegativeInfinity, splatUntil;
        public bool Splatted => Time.time < splatUntil;
        private double lastSplat = -10d;   // host

        // Owner, after moving: how far this fall has come down since its highest point.
        private void WatchFall(bool grounded)
        {
            var y = transform.position.y;
            if (Hanging.Value) { fallTop = y; return; }
            if (!grounded) { fallTop = Mathf.Max(fallTop, y); return; }
            var drop = fallTop - y;
            fallTop = y;
            if (drop < SplatDrop || drop > 60f) return;
            splatUntil = Time.time + SplatSeconds;
            impulse = Vector3.zero;
            SplatRpc();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        private void SplatRpc()
        {
            var feet = transform.position + Vector3.down * 0.95f;
            ProtoAudio.PlayPitched(ProtoSound.Splat, feet, IsOwner ? 0.6f : 0.75f, Random.Range(0.94f, 1.06f));
            if (!IsServer || NetworkManager.ServerTime.Time - lastSplat < 0.5d) return;
            lastSplat = NetworkManager.ServerTime.Time;
            Noise.Emit(feet, SplatRadius, NoiseKind.Bang);
        }

        // ---------- leaning ----------
        public const float LeanOut = 0.42f * BodyScale, LeanOutLow = 0.2f * BodyScale;    // metres the head comes out to the side (standing, crouched)
        public const float LeanTilt = 19f, LeanTiltLow = 22f;     // degrees the body tips over its feet for that
        private const float LeanHead = 0.2f * BodyScale;                      // room the head needs beside it
        public float AutomationLean { get; set; }                 // development checks: -1 or 1

        // The tip of the body over its feet, the same on every peer (PlayerAvatarVisual).
        public float LeanAngle => IsSpawned && !Flat.Value ? Lean.Value * (Crouched.Value ? LeanTiltLow : LeanTilt) : 0f;
        private float LeanOffset => IsSpawned && !Flat.Value ? Lean.Value * (Crouched.Value ? LeanOutLow : LeanOut) : 0f;
        public bool Leaning => IsSpawned && Mathf.Abs(Lean.Value) > 0.3f;
        public Vector3 HeadPoint => AimPivot != null ? AimPivot.position : transform.position + Vector3.up * StandEyeY;

        // Owner: Z and C (Q leaves the CCTV and E pulls teammates up, so those stay what they are). The head never
        // goes where a wall is: it only comes out as far as there is room for it, so nothing can be seen through.
        private void UpdateLean(float wanted, bool running, float dt)
        {
            if (running || Flat.Value || Splatted || Hanging.Value) wanted = 0f;
            if (wanted != 0f)
            {
                var most = Crouched.Value ? LeanOutLow : LeanOut;
                var eye = transform.position + Vector3.up * (Crouched.Value ? CrouchEyeY : StandEyeY);
                if (SkinnedHitboxes.Cast(eye, transform.right * Mathf.Sign(wanted), most + 0.05f, transform, null, out var wall, LeanHead))
                    wanted *= Mathf.Clamp01((wall.distance - 0.05f) / most);
            }
            var now = Mathf.MoveTowards(Lean.Value, wanted, dt * 5f);
            if (now != Lean.Value) Lean.Value = now;
        }

        // ---------- hanging on over a pit ----------
        public const float HangSeconds = 3f;
        public const float HangGrab = 1.4f;        // how far from the edge the nose still catches it
        public const float HangDrop = 1.1f + StandEyeY; // the body's root this far under the floor: the eyes 1.1 m down, whatever its size
        public const float ClimbStamina = 20f;     // what climbing out alone costs, in ClimbPresses pushes
        public const int ClimbPresses = 5;
        public const float PullRange = 3f;         // a teammate this close can pull them out (E)
        private const float ClimbSeconds = 0.55f;
        private float hangLeft, climbT = -1f;
        private int climbPushes;
        private bool hangSpent;                    // this fall has already been caught once
        private MapPlan climbedOutOf;              // climbed out alone on this map: that works once
        private Vector3 hangAt, standAt, climbFrom;
        private PlayerNose hangNose;
        public bool AutomationPush { get; set; }   // development checks: one push of Space

        // The nose goes up on the pit's side and comes down over the edge onto the floor (every peer).
        public Vector3 LedgeOver
        {
            get
            {
                var back = transform.position - LedgePoint.Value;
                back.y = 0f;
                return LedgePoint.Value + back.normalized * 0.42f + Vector3.up * 0.75f;
            }
        }

        public bool Climbing => climbT >= 0f;
        public float HangLeft => Hanging.Value ? hangLeft : 0f;
        public bool CanClimbOut => Hanging.Value && !Climbing && (climbedOutOf == null || climbedOutOf != CurrentPlan)
            && Stamina >= ClimbStamina * (ClimbPresses - climbPushes) / ClimbPresses - 0.01f;

        private static MapPlan CurrentPlan => StageMap.Instance != null ? StageMap.Instance.Plan : null;

        // Owner, every frame while alive. True: locked up in the clock man's case (TempMonster.V36), crouched and held where
        // its cell is. The capsule is off meanwhile, or it would fight the case it stands in.
        private bool jailed;
        private bool UpdateJailed(float dt)
        {
            var clock = TempMonster.JailerOf(NetworkObjectId);
            if (clock == null)
            {
                if (jailed) { jailed = false; controller.enabled = true; fallTop = transform.position.y; }
                return false;
            }
            jailed = true;
            if (Hanging.Value || Climbing) LetGo();
            if (!Crouched.Value) Crouched.Value = true;
            if (Flat.Value) Flat.Value = false;
            if (Lean.Value != 0f) Lean.Value = 0f;
            if (Panting.Value) Panting.Value = false;
            ResetJumpGrace();
            verticalVelocity = 0f;
            impulse = Vector3.zero;
            Wish = Vector3.zero;
            ApplyStance();
            controller.enabled = false;
            transform.position = clock.CellPoint;
            return true;
        }

        // Owner, every frame while alive. True: the body is the ledge's, no walking or falling this frame.
        private bool UpdateLedge(bool push, float dt)
        {
            push |= AutomationPush;
            AutomationPush = false;
            if (Climbing) { Climb(dt); return true; }
            if (!Hanging.Value)
            {
                if (controller.isGrounded) hangSpent = false;
                if (controller.isGrounded || hangSpent || verticalVelocity >= 0f || !NoseFree || !FindLedge(out var hold, out var body, out var stand)) return false;
                hangSpent = true;
                hangLeft = HangSeconds;
                climbPushes = 0;
                hangAt = body;
                standAt = stand;
                LedgePoint.Value = hold;
                Hanging.Value = true;
                verticalVelocity = 0f;
                impulse = Vector3.zero;
                HangRpc();
            }
            if (Crouched.Value) Crouched.Value = false;
            if (Flat.Value) Flat.Value = false;
            Panting.Value = false;
            if (Lean.Value != 0f) Lean.Value = 0f;
            ResetJumpGrace();
            hangLeft -= dt;
            if (hangLeft <= 0f || TempMonster.LocalPinned || TempMonster.LocalWrapped) { LetGo(); return false; }
            // swung in under the edge, then dangling a little
            var target = hangAt + Vector3.up * (Mathf.Sin(Time.time * 5f) * 0.03f);
            controller.stepOffset = 0f;
            controller.Move(Vector3.ClampMagnitude(target - transform.position, 7f * dt));
            fallTop = transform.position.y;
            if (push && CanClimbOut)
            {
                Stamina = Mathf.Max(0f, Stamina - ClimbStamina / ClimbPresses);
                staminaRestAt = Time.time + StaminaRegenDelay;
                hangAt += Vector3.up * 0.06f;
                if (++climbPushes >= ClimbPresses) { climbedOutOf = CurrentPlan; BeginClimb(); }
            }
            return true;
        }

        private bool NoseFree
        {
            get
            {
                if (hangNose == null) hangNose = GetComponent<PlayerNose>();
                return hangNose != null && hangNose.Attached.Value == PlayerNose.NoTarget && !TempMonster.LocalPinned && !TempMonster.LocalWrapped
                    && (interactor == null || !interactor.HoldingUse);
            }
        }

        // The nearest stretch of floor round the pit this body is dropping into, with room to stand on it.
        private bool FindLedge(out Vector3 hold, out Vector3 body, out Vector3 stand)
        {
            hold = body = stand = default;
            var plan = CurrentPlan;
            var at = transform.position;
            var feet = at.y - 1f;
            if (plan == null || feet > -0.25f || feet < -1.7f) return false;
            var p = new Vector2(at.x, at.z);
            var best = HangGrab;
            var found = false;
            foreach (var room in plan.Rooms)
            {
                var over = false;
                foreach (var h in room.Holes) over |= h.Contains(p);
                if (!over) continue;
                // (one pit is often several rectangles side by side: any of their edges may be the nearest floor)
                foreach (var h in room.Holes)
                    foreach (var (edge, floor) in Sides(h, p, 1f)) Try(room, edge, floor, ref hold, ref body, ref stand);
                foreach (var b in room.Bridges)
                    foreach (var (edge, floor) in Sides(b, p, -1f)) Try(room, edge, floor, ref hold, ref body, ref stand);
            }
            return found;

            void Try(PlanRoom room, Vector2 edge, Vector2 floor, ref Vector3 h, ref Vector3 b, ref Vector3 s)
            {
                var distance = Vector2.Distance(p, edge);
                if (distance >= best || !IsFloor(room, edge + floor * 0.1f)) return;
                for (var i = 1; i < 6; i++) if (IsFloor(room, Vector2.Lerp(p, edge, i / 6f))) return; // (nothing but pit up to it)
                var along = new Vector2(-floor.y, floor.x);
                foreach (var (deep, side) in Spots)
                {
                    var q = edge + floor * deep + along * side;
                    if (!IsFloor(room, q)) continue;
                    var root = new Vector3(q.x, 1.03f, q.y);
                    if (!FitsCapsule(root, StandCenterY, StandHeight, standingRadius)) continue;
                    best = distance;
                    found = true;
                    h = new Vector3(edge.x + floor.x * 0.12f, 0.03f, edge.y + floor.y * 0.12f);
                    var under = edge - floor * 0.75f;
                    b = new Vector3(under.x, -HangDrop, under.y);
                    s = root;
                    return;
                }
            }
        }

        private static readonly (float deep, float side)[] Spots =
            { (0.55f, 0f), (0.8f, 0f), (0.55f, 0.5f), (0.55f, -0.5f), (0.9f, 0.6f), (0.9f, -0.6f), (1.2f, 0f), (0.4f, 0f) };

        private static bool IsFloor(PlanRoom room, Vector2 q)
        {
            if (!room.Rect.Contains(q)) return false;
            foreach (var b in room.Bridges) if (b.Contains(q)) return true;
            foreach (var h in room.Holes) if (h.Contains(q)) return false;
            return true;
        }

        // The nearest point of each side of a rectangle, and which way the floor lies from there
        // (outward: 1 out of a hole, -1 into a bridge).
        private static IEnumerable<(Vector2 edge, Vector2 floor)> Sides(Rect r, Vector2 p, float outward)
        {
            var x = Mathf.Clamp(p.x, r.xMin + 0.05f, r.xMax - 0.05f);
            var z = Mathf.Clamp(p.y, r.yMin + 0.05f, r.yMax - 0.05f);
            yield return (new Vector2(r.xMin, z), Vector2.left * outward);
            yield return (new Vector2(r.xMax, z), Vector2.right * outward);
            yield return (new Vector2(x, r.yMin), Vector2.down * outward);
            yield return (new Vector2(x, r.yMax), Vector2.up * outward);
        }

        private void LetGo()
        {
            climbT = -1f;
            controller.enabled = true;
            if (Hanging.Value) Hanging.Value = false;
        }

        private void BeginClimb()
        {
            if (Climbing || !Hanging.Value) return;
            climbT = 0f;
            climbFrom = transform.position;
            controller.enabled = false;
        }

        // Straight up along the wall, then over the edge onto the floor.
        private void Climb(float dt)
        {
            climbT = Mathf.Min(1f, climbT + dt / ClimbSeconds);
            var over = new Vector3(climbFrom.x, standAt.y + 0.12f, climbFrom.z);
            transform.position = climbT < 0.6f
                ? Vector3.Lerp(climbFrom, over, Mathf.SmoothStep(0f, 1f, climbT / 0.6f))
                : Vector3.Lerp(over, standAt, Mathf.SmoothStep(0f, 1f, (climbT - 0.6f) / 0.4f));
            fallTop = transform.position.y;
            if (climbT < 1f) return;
            verticalVelocity = 0f;
            LetGo();
        }

        // A teammate at the edge asks (their own player object sends it): the host checks they are close enough.
        public void RequestPullUp(FirstPersonController hanger)
        {
            if (IsSpawned && IsOwner && hanger != null) PullRpc(hanger.NetworkObject);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PullRpc(NetworkObjectReference reference)
        {
            if (!reference.TryGet(out var obj) || !obj.TryGetComponent<FirstPersonController>(out var hanger) || !CanPull(hanger)) return;
            hanger.PulledUpRpc();
        }

        // Every peer: may this (living, standing) player pull that one out?
        public bool CanPull(FirstPersonController hanger) =>
            hanger != null && hanger != this && hanger.IsSpawned && hanger.Hanging.Value && !Hanging.Value
            && health != null && !health.IsDead.Value && (hanger.LedgePoint.Value - (transform.position + Vector3.down)).sqrMagnitude < PullRange * PullRange;

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void PulledUpRpc() => BeginClimb();

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        private void HangRpc() => ProtoAudio.PlayPitched(ProtoSound.NoseGrip, transform.position + Vector3.up * 0.3f, IsOwner ? 0.6f : 0.7f, 1f);

        // The one hanging in reach that this player is looking at (PlayerReviver's E, the key hint).
        public FirstPersonController HangerInReach()
        {
            FirstPersonController best = null;
            var most = 0.45f;   // (looking roughly that way)
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.TryGetComponent<FirstPersonController>(out var other) || !CanPull(other)) continue;
                var dot = Vector3.Dot(AimPivot != null ? AimPivot.forward : transform.forward, (other.LedgePoint.Value - HeadPoint).normalized);
                if (dot > most) { most = dot; best = other; }
            }
            return best;
        }
    }
}
