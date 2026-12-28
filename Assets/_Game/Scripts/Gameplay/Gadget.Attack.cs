using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The attack items that lie in the world (2026-12-28 우성), host-run like the other gadgets. They hurt teammates too.
    // Overload (overload grenade, thrown): goes off OverloadFuse seconds later. Creatures within OverloadRadius lose
    //   OverloadWatts each, players within OverloadNear lose OverloadHurt; not through walls. Everything hears it.
    // Mine (high-voltage mine, set down): live after MineArms seconds; whoever steps on it first sets it off, creature
    //   (MineWatts) or player (MineHurt). Everything hears it.
    // Coil (Tesla coil, set down): charged with the nose (right button) up to CoilCharge watts in all. From CoilRests
    //   seconds after the last of it, it takes CoilWatts a second from the nearest creature it can see within
    //   CoilRadius, or, with none, CoilHurt health a second from the nearest player. It gives CoilGain for each watt.
    public sealed partial class Gadget
    {
        public const float OverloadFuse = 1.5f, OverloadRadius = 5f, OverloadWatts = 450f, OverloadNear = 3f, BlastNoise = 30f;
        public const int OverloadHurt = 20;
        public const float MineArms = 1.5f, MineReach = 0.24f, MineWatts = 600f;
        public const int MineHurt = 30;
        public const float CoilCharge = 400f, CoilGain = 1.2f, CoilRadius = 6f, CoilWatts = 50f, CoilHurt = 5f, CoilRests = 3f;
        private const float CoilTop = 0.42f;                             // where the sparks leave it

        public readonly NetworkVariable<float> Charged = new(0f);        // coil: all that was ever put in
        public readonly NetworkVariable<ulong> Struck = new(PlayerNose.NoTarget);   // coil: whom it is striking

        private float restUntil, nextPick, hurtDebt, nextCoilNoise, nextBolt;
        private TempMonster coilCreature;
        private PlayerHealth coilPlayer;

        private bool Attacks => Kind is GadgetKind.Overload or GadgetKind.Mine or GadgetKind.Coil;
        private bool CoilTakes => Kind == GadgetKind.Coil && IsSpawned && Charged.Value < CoilCharge - 0.5f;
        private bool MineLive => Armed.Value && Now >= BornAt.Value + MineArms;
        private Vector3 CoilHead => transform.position + transform.up * CoilTop;

        private string AttackHover() => Kind switch
        {
            GadgetKind.Overload => GameText.Get("store.overload"),
            GadgetKind.Mine => GameText.Get("store.mine") + "\n" + GameText.Get(MineLive ? "gadget.mineLive" : "gadget.mineArming"),
            _ => GameText.Get("store.coil") + "\n" + GameText.Format("hover.watts", Remaining, Mathf.RoundToInt(CoilCharge)),
        };

        // ---------- host ----------

        private void ServerTickAttack()
        {
            switch (Kind)
            {
                case GadgetKind.Overload:
                    if (Armed.Value && Now >= BornAt.Value + OverloadFuse) ServerOverload();
                    break;
                case GadgetKind.Mine:
                    if (MineLive) ServerMineStep();
                    break;
                case GadgetKind.Coil:
                    ServerTickCoil(Time.fixedDeltaTime);
                    break;
            }
        }

        // Can it get at `point`, or is there a wall in between? (other creatures, players and gadgets do not shield)
        private bool Open(Vector3 from, Vector3 point, Transform target)
        {
            if (!SkinnedHitboxes.Linecast(from, point, transform, target, out var hit)) return true;
            var c = hit.collider;
            return c.GetComponentInParent<TempMonster>() != null || SkinnedHitboxes.IsPlayerBody(c) || c.GetComponentInParent<Gadget>() != null;
        }

        private static Vector3 Middle(PlayerHealth p) => p.TryGetComponent<CharacterController>(out var c) ? p.transform.TransformPoint(c.center) : p.transform.position;

        private bool Sees(Vector3 from, TempMonster m) =>
            Open(from, m.NosePoint(from), m.transform) || Open(from, m.transform.position + m.transform.up * (m.EyeHeight * 0.8f), m.transform);

        private void ServerOverload()
        {
            Armed.Value = false;
            endAt = Time.time + 0.3f;
            var at = transform.position + Vector3.up * 0.25f;
            foreach (var m in new List<TempMonster>(TempMonster.All))
            {
                if (m == null || !m.IsSpawned || !m.Alive) continue;
                if (Vector3.Distance(m.NosePoint(at), at) > OverloadRadius || !Sees(at, m)) continue;
                m.ServerHurt(OverloadWatts, at);
                m.ServerFlinch(at);
            }
            foreach (var p in new List<PlayerHealth>(PlayerHealth.All))
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var middle = Middle(p);
                if (Vector3.Distance(middle, at) > OverloadNear || !Open(at, middle, p.transform)) continue;
                var away = middle - at;
                away.y = 0f;
                p.ServerApplyDamage(OverloadHurt, away.normalized * 5f + Vector3.up * 2.5f);
            }
            Noise.Emit(at, BlastNoise);
            AttackBlastRpc(at, OverloadRadius);
        }

        private void ServerMineStep()
        {
            var at = transform.position;
            foreach (var m in TempMonster.All)
            {
                if (m == null || !m.IsSpawned || !m.Alive || m.Mode.Value is CreatureMode.Latched or CreatureMode.Disguised) continue;
                var offset = m.transform.position - at;
                if (Mathf.Abs(offset.y) > 0.5f || new Vector2(offset.x, offset.z).magnitude > MineReach + m.FootRadius) continue;
                ServerMineBlow();
                m.ServerHurt(MineWatts, m.transform.position);   // (from under its feet: never the TV's screen)
                m.ServerFlinch(at);
                return;
            }
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var feet = CoOpHorror.Map.WaterPuddle.Feet(p);
                var offset = feet - at;
                if (offset.y < -0.3f || offset.y > 0.22f || new Vector2(offset.x, offset.z).magnitude > MineReach + 0.14f) continue;
                ServerMineBlow();
                offset.y = 0f;
                p.ServerApplyDamage(MineHurt, offset.normalized * 3f + Vector3.up * 5f);
                return;
            }
        }

        private void ServerMineBlow()
        {
            Armed.Value = false;
            endAt = Time.time + 0.25f;
            Noise.Emit(transform.position, BlastNoise);
            AttackBlastRpc(transform.position + Vector3.up * 0.1f, 2.2f);
        }

        private void ServerTickCoil(float dt)
        {
            var spent = Power.Value <= 0.01f;
            if (spent && Charged.Value >= CoilCharge - 0.5f && endAt <= 0f)
            {
                Struck.Value = PlayerNose.NoTarget;
                endAt = Time.time + 1.2f;              // burnt out
                CoilOutRpc();
            }
            if (spent || Time.time < restUntil)
            {
                if (Struck.Value != PlayerNose.NoTarget) Struck.Value = PlayerNose.NoTarget;
                return;
            }
            var from = CoilHead;
            if (Time.time >= nextPick)
            {
                nextPick = Time.time + 0.2f;
                PickCoilTarget(from);
                var id = coilCreature != null ? coilCreature.NetworkObjectId : coilPlayer != null ? coilPlayer.NetworkObjectId : PlayerNose.NoTarget;
                if (Struck.Value != id) Struck.Value = id;
            }
            if (coilCreature == null && coilPlayer == null) return;
            // both cost the same charge
            var given = Mathf.Min(CoilWatts / CoilGain * dt, Power.Value);
            Power.Value -= given;
            if (coilCreature != null) coilCreature.ServerHurt(given * CoilGain, from, true);
            else
            {
                hurtDebt += CoilHurt * dt;
                if (hurtDebt >= 1f)
                {
                    hurtDebt -= 1f;
                    coilPlayer.ServerApplyDamage(1, Vector3.zero);
                }
            }
            if (Time.time < nextCoilNoise) return;
            nextCoilNoise = Time.time + Appliance.NoisePeriod;
            Noise.Emit(transform.position, Noise.DrainRadius(200), NoiseKind.Drain);
        }

        private void PickCoilTarget(Vector3 from)
        {
            coilCreature = null;
            coilPlayer = null;
            var near = CoilRadius;
            foreach (var m in TempMonster.All)
            {
                if (m == null || !m.IsSpawned || !m.Alive || m.Mode.Value == CreatureMode.Disguised) continue;
                var d = Vector3.Distance(m.NosePoint(from), from);
                if (d >= near || !Sees(from, m)) continue;
                near = d;
                coilCreature = m;
            }
            if (coilCreature != null) return;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsSpawned || p.IsDead.Value) continue;
                var middle = Middle(p);
                var d = Vector3.Distance(middle, from);
                if (d >= near || !Open(from, middle, p.transform)) continue;
                near = d;
                coilPlayer = p;
            }
        }

        // Host: the nose pumps the tank into the coil.
        private bool ServerChargeCoil(PlayerInteractor who, float dt)
        {
            var nose = who.GetComponent<PlayerNose>();
            if (!CoilTakes || endAt > 0f || nose == null || nose.Energy.Value < 0.5f) return false;
            var given = nose.ServerTake(Mathf.Min(PlayerNose.SuckRate * dt, CoilCharge - Charged.Value));
            Charged.Value += given;
            Power.Value += given;
            restUntil = Time.time + CoilRests;
            nose.ServerSetFlow(given > 0f ? PlayerNose.FlowOut : PlayerNose.FlowNone);
            return given > 0f && CoilTakes;
        }

        // ---------- every peer ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void AttackBlastRpc(Vector3 at, float reach)
        {
            ProtoAudio.PlayPitched(ProtoSound.Bang, at, 1f, 0.75f);
            ProtoAudio.PlayPitched(ProtoSound.Zap, at, 1f, 0.7f);
            ProtoAudio.PlayPitched(ProtoSound.StingerStatic, at, 0.5f, 1.1f);
            AttackFx.Blast(at, reach, new Color(1f, 0.82f, 0.45f), 12);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void CoilOutRpc()
        {
            ProtoAudio.PlayPitched(ProtoSound.BreakerThrow, transform.position, 0.8f, 0.8f);
            ElectricSpark.Burst(new Bounds(CoilHead, Vector3.one * 0.2f), 5);
        }

        private Color AttackColor() => Kind switch
        {
            GadgetKind.Overload => !Armed.Value ? new Color(1.6f, 1.2f, 0.5f)
                : Mathf.PingPong((float)(Now - BornAt.Value) * (4f + 6f * (float)(Now - BornAt.Value)), 1f) > 0.5f ? new Color(1.7f, 0.9f, 0.15f) : new Color(0.2f, 0.1f, 0.02f),
            GadgetKind.Mine => MineLive ? new Color(1.5f, 0.12f, 0.08f) * (Mathf.Repeat(Time.time, 1.4f) < 0.16f ? 1f : 0.12f) : new Color(1.1f, 0.8f, 0.1f),
            _ => Struck.Value != PlayerNose.NoTarget ? new Color(0.8f, 1.3f, 1.8f) * Random.Range(0.6f, 1f) : Color.Lerp(new Color(0.06f, 0.07f, 0.1f), new Color(0.3f, 0.7f, 1.3f), GaugeFraction),
        };

        // The coil's lightning.
        private void ShowCoil()
        {
            if (Kind != GadgetKind.Coil || Struck.Value == PlayerNose.NoTarget || Time.time < nextBolt) return;
            nextBolt = Time.time + Random.Range(0.05f, 0.12f);
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(Struck.Value, out var obj)) return;
            var from = CoilHead;
            var to = obj.TryGetComponent<TempMonster>(out var m) ? m.NosePoint(from + Random.insideUnitSphere * 0.6f)
                : obj.TryGetComponent<PlayerHealth>(out var p) ? Middle(p) + Random.insideUnitSphere * 0.15f : obj.transform.position;
            ElectricSpark.Bolt(from, to, 0.035f, 0.13f);
            ElectricSpark.Bolt(from, to, 0.016f, 0.09f);
            if (Random.value < 0.3f) ProtoAudio.PlayPitched(ProtoSound.Spark, from, 0.55f, Random.Range(0.7f, 1.1f));
        }
    }
}
