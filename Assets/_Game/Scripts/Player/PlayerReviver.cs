using CoOpHorror.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Player
{
    // Reviving a teammate: look at their body and hold E to pour your own energy into it. Filling the gauge
    // takes HoldSeconds; at the end it costs you Cost health and brings them back at 1 health. You need more
    // than Cost health to start. The gauge is the dead player's ReviveCharge (shown on the body prompt).
    public sealed class PlayerReviver : NetworkBehaviour
    {
        public const int Cost = 30;
        public const float HoldSeconds = 2.5f;

        // Local player is aiming at a body it could revive: E means "revive", not "radio".
        public static bool LocalLookingAtBody { get; private set; }

        // End-to-end tests: hold E without a keyboard (the body comes from PlayerInteractor.AutomationTarget).
        public bool AutomationHold { get; set; }

        private PlayerInteractor interactor;
        private PlayerHealth health;
        private FirstPersonController motor;
        private float sendAccumulated, nextPull;
        public static FirstPersonController LocalPullTarget { get; private set; }

        private void Awake()
        {
            interactor = GetComponent<PlayerInteractor>();
            health = GetComponent<PlayerHealth>();
            motor = GetComponent<FirstPersonController>();
        }

        private void Update()
        {
            if (IsSpawned && IsServer && pourTo != null && Time.time > pourUntil) ServerClosePour();
            if (!IsSpawned || !IsOwner) return;
            var body = interactor != null ? (interactor.AutomationTarget ?? interactor.Target) as Corpse : null;
            var dead = body != null ? body.Player : null;
            LocalLookingAtBody = dead != null && dead.IsDead.Value && !health.IsDead.Value;
            var k = Keyboard.current;
            // someone hanging over a pit by the nose: E pulls them out
            LocalPullTarget = !health.IsDead.Value && motor != null ? motor.HangerInReach() : null;
            if (LocalPullTarget != null && (AutomationHold || (FirstPersonController.GameplayInputReady && k != null && k.eKey.wasPressedThisFrame)) && Time.time >= nextPull)
            {
                nextPull = Time.time + 0.3f;
                motor.RequestPullUp(LocalPullTarget);
            }
            var e = AutomationHold || (FirstPersonController.GameplayInputReady && k != null && k.eKey.isPressed);
            if (!e || health.IsDead.Value) tending = null;
            else if (LocalLookingAtBody) tending = dead;
            // they are back and E is still down: power from the tank keeps running into them
            if (tending != null && !tending.IsDead.Value)
            {
                if ((sendAccumulated += Time.deltaTime) < 0.1f) return;
                PourTickRpc(sendAccumulated);
                sendAccumulated = 0f;
                return;
            }
            var holding = LocalLookingAtBody && (AutomationHold || (FirstPersonController.GameplayInputReady && k != null && k.eKey.isPressed));
            if (!holding || health.Health.Value <= Cost) { sendAccumulated = 0f; return; }
            sendAccumulated += Time.deltaTime;
            if (sendAccumulated < 0.1f) return;
            ReviveTickRpc(body.NetworkObject, sendAccumulated);
            sendAccumulated = 0f;
        }

        public override void OnNetworkDespawn()
        {
            if (!IsOwner) return;
            LocalLookingAtBody = false;
            LocalPullTarget = null;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ReviveTickRpc(NetworkObjectReference bodyRef, float seconds)
        {
            if (health.IsDead.Value || health.Health.Value <= Cost) return;
            if (!bodyRef.TryGet(out var obj) || !obj.TryGetComponent<Corpse>(out var body)) return;
            var dead = body.Player;
            if (dead == null || !dead.IsDead.Value || !body.ServerInRange(interactor)) return;
            var add = Mathf.CeilToInt(Mathf.Clamp(seconds, 0f, 0.5f) / HoldSeconds * PlayerHealth.ReviveThreshold);
            if (dead.ReviveCharge.Value + add >= PlayerHealth.ReviveThreshold)
            {
                health.ServerDrain(Cost); // the energy you gave
                body.ServerReviveFx();
                StageTally.Of(OwnerClientId).Revives++;
                ServerOpenPour(dead);
            }
            dead.ServerAddReviveCharge(add);
        }

        // ---------- pouring on (v0.27) ----------
        // Keeping E down after they come back gives them health out of the reviver's tank: PourWatts for each
        // point, PourMost points at the most. Letting go at once leaves them at 1 health, as always.
        public const float PourWatts = 10f, PourRate = 120f, PourReach = 3.5f;
        public const int PourMost = 50;
        private PlayerHealth tending;            // owner: whose body E has been held on
        private PlayerHealth pourTo;             // host
        private float pourUntil, pourRest, lastPour;
        private int poured;
        private PlayerNose nose;

        private void ServerOpenPour(PlayerHealth to)
        {
            pourTo = to;
            pourUntil = Time.time + 1.2f;        // (they need a moment to get up)
            pourRest = 0f;
            poured = 0;
            lastPour = Time.time;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PourTickRpc(float seconds)
        {
            if (pourTo == null || Time.time > pourUntil || !pourTo.IsSpawned || pourTo.IsDead.Value || health.IsDead.Value) return;
            if (nose == null) nose = GetComponent<PlayerNose>();
            var room = Mathf.Min(PourMost - poured, pourTo.Max - pourTo.Health.Value);
            if (nose == null || room <= 0 || nose.Energy.Value < 0.5f || (pourTo.transform.position - transform.position).sqrMagnitude > PourReach * PourReach)
            {
                ServerClosePour();
                return;
            }
            seconds = Mathf.Clamp(seconds, 0f, Mathf.Min(0.5f, Time.time - lastPour + 0.1f));
            lastPour = Time.time;
            pourUntil = Time.time + 0.5f;
            if (nose.Attached.Value != pourTo.NetworkObjectId) nose.ServerAttach(pourTo.NetworkObject, PlayerNose.FlowOut);
            pourRest += nose.ServerTake(Mathf.Min(PourRate * seconds, (room - pourRest) * PourWatts)) / PourWatts;
            var points = Mathf.Min(room, Mathf.FloorToInt(pourRest + 0.001f));
            if (points <= 0) return;
            pourRest -= points;
            poured += points;
            pourTo.Health.Value += points;
        }

        private void ServerClosePour()
        {
            if (nose != null && pourTo != null && nose.Attached.Value == pourTo.NetworkObjectId && nose.Flow.Value == PlayerNose.FlowOut) nose.ServerDetach();
            pourTo = null;
        }
    }
}
