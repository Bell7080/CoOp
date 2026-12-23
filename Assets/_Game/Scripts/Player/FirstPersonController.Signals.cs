using CoOpHorror.Gameplay;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Player
{
    // v0.27: what a player tells the others without words. Alive, the wheel button points the nose at a spot and
    // everyone sees it marked for a moment (never what it is). Dead, a ghost can upset something electric close to
    // the teammate it watches: a lamp stutters, an appliance crackles and is heard.
    public sealed partial class FirstPersonController
    {
        // ---------- pointing ----------
        // Like the left button's nose: out for as long as the wheel is held, down again when it is let go. The owner
        // sees it at once; the host checks what it is told (SendEvery) and the others glide after it.
        public const float PointRange = 30f, PointSendEvery = 0.1f, PointShortest = 0.12f, PointLost = 1f;
        private const float PointGlide = 14f;
        public bool AutomationPoint { get; set; }     // the wheel, held
        // x, y, z: the spot; w: PointOff, or on something that can be marked / just out into the dark
        private const float PointOff = 0f, PointAir = 1f, PointMark = 2f;
        private readonly NetworkVariable<Vector4> pointed = new(Vector4.zero);
        private bool pointHeld, pointWas, pointSent, pointShown;
        private float pointFrom, nextPointSend, serverPointAt;
        private Vector4 pointMine;
        private Vector3 pointAt;
        public bool Pointing { get; private set; }
        public Vector3 PointAt => pointAt;

        // Owner. A press starts it; anything else the nose does, a window switch or a lost cursor ends it, and only
        // a fresh press starts it again.
        private void UpdatePointing(bool ready)
        {
            var m = Mouse.current;
            var down = AutomationPoint || (m != null && m.middleButton.isPressed);
            ready &= AutomationPoint || Application.isFocused;
            if (noseForShift == null) noseForShift = GetComponent<PlayerNose>();
            ready &= !Hanging.Value && !Climbing && (noseForShift == null || (!noseForShift.Extended.Value && noseForShift.Attached.Value == PlayerNose.NoTarget));
            if (!down || !ready) pointHeld = false;
            else if (!pointWas) { pointHeld = true; pointFrom = Time.time; nextPointSend = 0f; }
            pointWas = down;
            if (pointHeld)
            {
                var cam = Camera.main;
                var ray = cam != null && cam.transform.IsChildOf(transform) ? new Ray(cam.transform.position, cam.transform.forward) : new Ray(HeadPoint, AimPivot.forward);
                var spot = SkinnedHitboxes.Cast(ray.origin, ray.direction, PointRange, transform, null, out var hit);
                var at = spot ? hit.point : ray.GetPoint(PointRange);
                pointMine = new Vector4(at.x, at.y, at.z, spot ? PointMark : PointAir);
                if (Time.time < nextPointSend) return;
                nextPointSend = Time.time + PointSendEvery;
                pointSent = true;
                PointRpc(pointMine);
            }
            else if (pointSent && Time.time - pointFrom >= PointShortest) StopPointing(); // (a tap is still seen by the others)
        }

        private void StopPointing()
        {
            pointHeld = false;
            if (!pointSent) return;
            pointSent = false;
            if (IsSpawned) PointRpc(Vector4.zero);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PointRpc(Vector4 to)
        {
            var on = to.w == PointMark || to.w == PointAir;
            var at = (Vector3)to;
            if (on && (health == null || health.IsDead.Value || Hanging.Value || !((at - transform.position).sqrMagnitude < (PointRange + 3f) * (PointRange + 3f)))) on = false;
            serverPointAt = Time.time;
            var next = on ? to : Vector4.zero;
            if (pointed.Value != next) pointed.Value = next;
        }

        // Every peer, every frame: where this one's nose points, and the ring there.
        private void ShowPointing()
        {
            if (IsServer && pointed.Value.w != PointOff && (Time.time - serverPointAt > PointLost || health == null || health.IsDead.Value)) pointed.Value = Vector4.zero;
            var alive = health != null && !health.IsDead.Value;
            var now = !alive ? Vector4.zero : IsOwner ? (pointHeld ? pointMine : Vector4.zero) : pointed.Value;
            var was = Pointing;
            Pointing = now.w != PointOff;
            if (Pointing) pointAt = was && !IsOwner ? Vector3.Lerp(pointAt, now, 1f - Mathf.Exp(-PointGlide * Time.deltaTime)) : (Vector3)now;
            var mark = now.w == PointMark;
            if (mark)
            {
                var visual = pointShown ? null : GetComponent<PlayerAvatarVisual>();
                WorldMarks.Hold(this, pointAt, visual != null ? visual.NoseColor : Color.white);
            }
            else if (pointShown) WorldMarks.Release(this);
            pointShown = mark;
        }

        private void EndPointing()
        {
            pointHeld = pointSent = pointWas = Pointing = false;
            if (pointShown) WorldMarks.Release(this);
            pointShown = false;
        }

        // ---------- a ghost's prank ----------
        public const float PrankCooldown = 30f, PrankRadius = 6f, PrankReach = 12f, PrankSeconds = 2.5f;
        public bool AutomationPrank { get; set; }
        private float nextPrank, nextPrankLook, serverPrank = -100f;
        public Interactable PrankTarget { get; private set; }
        public bool PrankReady => Time.time >= nextPrank;

        private void UpdatePrank(Camera cam)
        {
            if (Time.time >= nextPrankLook)
            {
                nextPrankLook = Time.time + 0.2f;
                PrankTarget = PrankReady && SpectatingClient.HasValue ? FindPrank(cam) : null;
                WorldMarks.Ghost(PrankTarget != null ? MiddleOf(PrankTarget) : null);
            }
            var k = Keyboard.current;
            var press = (CursorCaptured && !IsTyping() && k != null && k.eKey.wasPressedThisFrame) || AutomationPrank;
            AutomationPrank = false;
            if (!press || !PrankReady || PrankTarget == null || !PrankTarget.IsSpawned) return;
            nextPrank = Time.time + PrankCooldown;
            PrankRpc(PrankTarget.NetworkObject);
            EndPrank();
        }

        private void EndPrank()
        {
            PrankTarget = null;
            WorldMarks.Ghost(null);
        }

        private static bool Prankable(Interactable thing) => thing != null && thing.IsSpawned
            && (thing is PowerLamp lamp ? lamp.Online && !lamp.Dark : thing is Appliance app && !app.IsGone && !app.IsEmpty);

        private static Vector3 MiddleOf(Interactable thing)
        {
            if (thing is PowerLamp lamp) return lamp.BulbPosition;
            var c = thing.GetComponentInChildren<Collider>();
            return c != null ? c.bounds.center : thing.transform.position;
        }

        // The lamp or appliance nearest the middle of what the ghost sees, in plain sight.
        private static Interactable FindPrank(Camera cam)
        {
            Interactable best = null;
            var most = 0.8f;
            var eye = cam.transform.position;
            void Consider(Interactable thing)
            {
                if (!Prankable(thing)) return;
                var way = MiddleOf(thing) - eye;
                var far = way.magnitude;
                if (far > PrankReach || far < 0.05f) return;
                var dot = Vector3.Dot(cam.transform.forward, way / far);
                if (dot <= most) return;
                if (Physics.Raycast(eye, way / far, out var hit, far - 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(thing.transform) && !SkinnedHitboxes.IsPlayerBody(hit.collider)) return;
                most = dot;
                best = thing;
            }
            foreach (var d in InstalledDevice.Devices) if (d is PowerLamp) Consider(d);
            foreach (var a in Appliance.All) Consider(a);
            return best;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PrankRpc(NetworkObjectReference reference)
        {
            if (health == null || !health.IsDead.Value || Time.time - serverPrank < PrankCooldown - 0.5f) return;
            if (!reference.TryGet(out var obj) || !obj.TryGetComponent<Interactable>(out var thing) || !Prankable(thing)) return;
            // only round the living: a ghost has nowhere else to be
            var at = MiddleOf(thing);
            var near = false;
            foreach (var p in PlayerHealth.All)
                near |= p != null && p.IsSpawned && !p.IsDead.Value && (p.transform.position - at).sqrMagnitude < (PrankReach + 5f) * (PrankReach + 5f);
            if (!near) return;
            serverPrank = Time.time;
            PrankedRpc(reference);
            if (thing is Appliance) Noise.Emit(at, PrankRadius, NoiseKind.Lure);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void PrankedRpc(NetworkObjectReference reference)
        {
            if (!reference.TryGet(out var obj) || !obj.TryGetComponent<Interactable>(out var thing)) return;
            if (thing is PowerLamp lamp)
            {
                lamp.Flicker(PrankSeconds);
                ProtoAudio.PlayPitched(ProtoSound.Buzz, lamp.BulbPosition, 0.3f, 0.8f);
                return;
            }
            var c = thing.GetComponentInChildren<Collider>();
            if (c != null) ElectricSpark.Burst(c.bounds, 6);
            ProtoAudio.PlayPitched(ProtoSound.StingerStatic, MiddleOf(thing), 0.55f, Random.Range(1.2f, 1.45f));
            ProtoAudio.PlayPitched(ProtoSound.Spark, MiddleOf(thing), 0.5f, Random.Range(0.9f, 1.1f));
        }
    }
}
