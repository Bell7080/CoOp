using System.Collections.Generic;
using CoOpHorror.Gameplay;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoOpHorror.Map
{
    // A heating pipe that has burst (KoreaMap, 2026-12-29): every Period seconds it hisses, and then blows steam across the
    // way for a moment. The steam scalds whoever stands in it, and no creature sees through it. When it blows is worked
    // out from the host's clock, so every peer sees the same without anything being sent; only the host hurts anybody.
    public sealed class SteamVent : MonoBehaviour
    {
        public const float Period = 13f, Warning = 1.8f, Blow = 3.6f, Reach = 2.4f, Radius = 0.75f, HurtEvery = 0.5f;
        public const int Hurt = 4;
        private static readonly List<SteamVent> All = new();
        private static readonly Vector3 Nozzle = new(0f, 1.1f, 0.24f);     // steam_pipe, make_furniture.py

        private float offset, nextHurt;
        private int stage;                          // 0 quiet, 1 hissing, 2 blowing
        private ParticleSystem steam;

        public Vector3 Mouth => transform.TransformPoint(Nozzle);
        public bool Blowing => stage == 2;

        public static SteamVent Fit(GameObject pipe, int seed)
        {
            var vent = pipe.AddComponent<SteamVent>();
            vent.offset = (seed & 0x7fffffff) % 97 / 97f * Period;
            return vent;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        // Is there blowing steam on the way from a to b?
        public static bool Blocks(Vector3 a, Vector3 b)
        {
            foreach (var v in All)
            {
                if (!v.Blowing) continue;
                var middle = v.Mouth + v.transform.forward * (Reach / 2f);
                var along = b - a;
                var t = Mathf.Clamp01(Vector3.Dot(middle - a, along) / Mathf.Max(0.001f, along.sqrMagnitude));
                if ((a + along * t - middle).sqrMagnitude < 1f) return true;
            }
            return false;
        }

        private void Update()
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsListening) return;
            var t = (float)((net.ServerTime.Time + offset) % Period);
            var now = t < Period - Warning - Blow ? 0 : t < Period - Blow ? 1 : 2;
            if (now != stage)
            {
                stage = now;
                if (now == 1) ProtoAudio.PlayPitched(ProtoSound.KettleBoil, Mouth, 0.5f, 1.5f);
                if (now == 2) ProtoAudio.PlayPitched(ProtoSound.DryerBlow, Mouth, 0.9f, 1.4f);
                Show();
            }
            if (stage != 2 || !net.IsServer || Time.time < nextHurt) return;
            nextHurt = Time.time + HurtEvery;
            foreach (var p in new List<PlayerHealth>(PlayerHealth.All))
                if (p != null && p.IsSpawned && !p.IsDead.Value && Reaches(p.transform.position)) p.ServerDrain(Hurt);
        }

        // Is a player whose middle is at `p` in the steam? Not through a wall or a piece of furniture.
        public bool Reaches(Vector3 p)
        {
            var away = p - Mouth;
            var ahead = Vector3.Dot(away, transform.forward);
            if (ahead < -0.2f || ahead > Reach || Mathf.Abs(away.y) > 1.2f) return false;
            var side = Vector3.Dot(away, transform.right);
            return Mathf.Abs(side) <= Radius;
        }

        private void Show()
        {
            if (steam == null)
            {
                var go = new GameObject("Steam");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Nozzle;
                steam = go.AddComponent<ParticleSystem>();
                steam.Stop();
                var main = steam.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.3f);
                main.gravityModifier = -0.04f;
                main.maxParticles = 140;
                var shape = steam.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 13f;
                shape.radius = 0.04f;
                var size = steam.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 2.6f));
                var fade = steam.colorOverLifetime;
                fade.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
                fade.color = g;
                var look = steam.GetComponent<ParticleSystemRenderer>();
                look.sharedMaterial = TelekinesisAura.Mist;
                look.shadowCastingMode = ShadowCastingMode.Off;
                look.receiveShadows = false;
                steam.Play();
            }
            var emission = steam.emission;
            emission.rateOverTime = stage == 0 ? 0f : stage == 1 ? 14f : 110f;
            var m = steam.main;
            m.startSpeed = stage == 2 ? new ParticleSystem.MinMaxCurve(2.2f, 3.4f) : new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            m.startSize = stage == 2 ? new ParticleSystem.MinMaxCurve(0.3f, 0.6f) : new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            m.startColor = new Color(0.85f, 0.87f, 0.88f, stage == 2 ? 0.34f : 0.2f);
        }
    }
}
