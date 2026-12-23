using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // What every drink has in common (host): how fast a nose takes power, what that does to the drinker and the
    // stage, and how far it is heard. Appliances, fixtures, batteries, puddles and bodies all go through here;
    // the transmitter and living creatures do not (no overload there).
    public static class Suction
    {
        // Overload: Shift while drinking. Twice the speed, twice the noise, and it burns you after a while.
        public const float OverloadSpeed = 2f, OverloadNoise = 2f;
        public const float OverloadSafe = 4f;          // seconds before it hurts (it cools as fast as it heats)
        public const int OverloadDamage = 2;           // health each second past that
        public const float ExtraNoseNoise = 0.35f;     // each nose beyond the first on one thing carries this much further
        public const float TurboNoise = 1.25f;         // a nose with the turbo motor (however many) is heard this much further
        public const float OverchargedNoise = 2f;      // an overcharged appliance (one per map)

        // One tick of one nose on something holding `left` watts. fresh: power out of the building (counts for the
        // stage's voltage and the results), not power that was already the team's. share: of the usual speed. Returns the watts taken.
        public static float ServerDrink(PlayerInteractor who, PlayerNose nose, float left, float dt, bool fresh = true, float share = 1f)
        {
            var over = nose.Overload.Value;
            var taken = nose.ServerAdd(Mathf.Min(PlayerNose.SuckRateFor(who) * share * (over ? OverloadSpeed : 1f) * dt, left));
            nose.ServerSetFlow(taken > 0f ? PlayerNose.FlowIn : PlayerNose.FlowNone);
            if (taken <= 0f) return 0f;
            if (over) nose.ServerHeat(dt);
            if (left - taken <= 0.5f || nose.IsFull) nose.ServerGulp();
            if (fresh)
            {
                StageTally.Of(who.OwnerClientId).Sucked += taken;
                if (StageDirector.Instance != null) StageDirector.Instance.ServerAbsorbed(taken);
            }
            return taken;
        }

        // Every peer: how much further than usual a drink from this thing carries, from the noses on it.
        public static float NoiseFactor(NetworkBehaviour target)
        {
            if (target == null || !target.IsSpawned) return 1f;
            var id = target.NetworkObjectId;
            var noses = 0;
            var over = false;
            var turbo = false;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || !p.TryGetComponent<PlayerNose>(out var nose)) continue;
                if (nose.Attached.Value != id || nose.Flow.Value != PlayerNose.FlowIn) continue;
                noses++;
                over |= nose.Overload.Value;
                turbo |= PlayerItems.Level(p, Perk.Turbo) > 0;
            }
            return (1f + ExtraNoseNoise * Mathf.Max(0, noses - 1)) * (over ? OverloadNoise : 1f) * (turbo ? TurboNoise : 1f);
        }
    }
}
