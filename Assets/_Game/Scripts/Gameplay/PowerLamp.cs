using CoOpHorror.Localization;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // A ceiling lamp hanging low on its cord. On from the start; the more of its power noses drink, the dimmer
    // it gets (with a nervous flicker near the end) until it goes dark. Lit lamps also clear the dark vision
    // around them (WorldVision.hlsl), so a lit area can be seen from far away.
    public sealed class PowerLamp : InstalledDevice
    {
        public const int MaxShaderLamps = 16;
        public const float VisionReach = 6f;   // metres of cleared dark around a fully lit lamp

        public string NameKey = "lamp.ceiling";
        public Light Bulb;
        public Renderer Glass;
        public GameObject Fixture;

        public const float Brightness = 0.65f;   // scale on the scene bulb (lamps were too bright)
        private MaterialPropertyBlock block;
        private float fullIntensity;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LampsId = Shader.PropertyToID("_ElecLamps");
        private static readonly int LampCountId = Shader.PropertyToID("_ElecLampCount");
        private static readonly Vector4[] Packed = new Vector4[MaxShaderLamps];
        private static readonly System.Collections.Generic.List<Vector4> Lit = new();   // bulb position, reach
        private static int publishedFrame = -1;
        private static int publishedCount;

        public override string DisplayName => GameText.Get(NameKey);

        // Switched off for a while by a breaker remote or an EMP grenade (shop). Its power stays where it is.
        public readonly Unity.Netcode.NetworkVariable<double> DarkUntil = new(0d);
        public bool Dark => IsSpawned && NetworkManager != null && NetworkManager.ServerTime.Time < DarkUntil.Value;

        // Host: every lamp within `radius` of `at` goes dark for `seconds`. Returns how many.
        public static int ServerDarken(Vector3 at, float radius, float seconds)
        {
            var count = 0;
            foreach (var d in Devices)
            {
                if (d is not PowerLamp lamp || !lamp.IsSpawned || !lamp.IsServer) continue;
                if ((lamp.BulbPosition - at).sqrMagnitude > radius * radius) continue;
                lamp.DarkUntil.Value = System.Math.Max(lamp.DarkUntil.Value, lamp.NetworkManager.ServerTime.Time + seconds);
                lamp.DarkFxRpc();
                count++;
            }
            return count;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) DarkUntil.Value = 0d;
        }

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        private void DarkFxRpc() => ProtoAudio.PlayPitched(ProtoSound.BulbDie, BulbPosition, 0.6f, 1f);

        // brightness: falls faster than the power (a half-drained lamp is clearly dim), flickers when low
        public float Level
        {
            get
            {
                var f = Online && !Dark ? Fraction : 0f;
                var level = f * f;
                if (f > 0f && f < 0.35f) level *= 0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 9f, transform.position.x);
                if (Time.time < flashUntil) return Mathf.Clamp01((flashUntil - Time.time) / FlashSeconds * 1.6f) * 1.4f;
                if (Time.time < flickerUntil) level *= Mathf.PerlinNoise(Time.time * 17f, transform.position.z) > 0.45f ? 1f : 0.15f;
                return level;
            }
        }

        // Every peer: it stutters for a moment (a nose drains a fixture close by, something disturbs the grid).
        private float flickerUntil;
        public void Flicker(float seconds) => flickerUntil = Mathf.Max(flickerUntil, Time.time + seconds);

        // Every peer: every lamp of the building blazes up once, dead ones too (the transmitter is full).
        private const float FlashSeconds = 0.7f;
        private float flashUntil;
        public static void FlashAll()
        {
            foreach (var d in Devices) if (d is PowerLamp lamp) lamp.flashUntil = Time.time + FlashSeconds;
        }

        // Every peer: the `count` lit lamps nearest to `at` (within `radius`, not `except`) stutter.
        public static void FlickerNear(Vector3 at, float radius, int count, float seconds, InstalledDevice except = null)
        {
            PowerLamp first = null, second = null;
            float d1 = radius * radius, d2 = d1;
            foreach (var d in Devices)
            {
                if (d is not PowerLamp lamp || lamp == except || !lamp.IsSpawned || !lamp.Online || lamp.Dark) continue;
                var distance = (lamp.BulbPosition - at).sqrMagnitude;
                if (distance < d1) { second = first; d2 = d1; first = lamp; d1 = distance; }
                else if (distance < d2) { second = lamp; d2 = distance; }
            }
            if (first != null) first.Flicker(seconds);
            if (second != null && count > 1) second.Flicker(seconds);
        }

        public Vector3 BulbPosition => Bulb != null ? Bulb.transform.position : transform.position;

        protected override void Awake()
        {
            base.Awake();
            block = new MaterialPropertyBlock();
            if (Bulb != null) baseIntensity = Bulb.intensity;
            fullIntensity = baseIntensity * Brightness;
        }

        private float baseIntensity;

        // Every peer, by the map: a lamp hung higher or lower over the floor than the prefab's 2 m (the 3 m homes
        // hang it flush under the ceiling) is scaled so the floor under it is as bright as before.
        public void SetBrightness(float scale)
        {
            fullIntensity = baseIntensity * Brightness * scale;
        }

        private void Update()
        {
            Publish();
            var level = Level;
            if (Bulb != null)
            {
                Bulb.enabled = level > 0.01f;
                Bulb.intensity = fullIntensity * level;
            }
            if (Glass == null) return;
            Glass.GetPropertyBlock(block);
            block.SetColor(BaseColor, Color.Lerp(new Color(0.08f, 0.08f, 0.07f), new Color(1f, 0.9f, 0.65f), level));
            Glass.SetPropertyBlock(block);
        }

        // Once a frame: the lit lamps nearest the camera go to the vision shader.
        private static void Publish()
        {
            if (publishedFrame == Time.frameCount) return;
            publishedFrame = Time.frameCount;
            var cam = Camera.main;
            var eye = cam != null ? cam.transform.position : Vector3.zero;
            Lit.Clear();
            foreach (var d in Devices)
                if (d is PowerLamp lamp && lamp.IsSpawned && (lamp.Online || Time.time < lamp.flashUntil)) Lit.Add(Pack(lamp.BulbPosition, VisionReach * Mathf.Sqrt(lamp.Level)));
            foreach (var b in DecoyDevice.All) // a decoy bulb from the shop is a lamp too
                if (b != null && b.Level > 0f) Lit.Add(Pack(b.LightPosition, DecoyDevice.BulbReach * Mathf.Sqrt(b.Level)));
            foreach (var m in TempMonster.Glowing) // a TV walker's own screen in the blackout
                if (m != null) Lit.Add(Pack(m.GlowPosition, VisionReach));
            var shop = ShopFlow.InShop ? ShopArea.Instance : null; // the shop between two stages is lit throughout
            if (shop != null && shop.Lamps != null)
                foreach (var lamp in shop.Lamps) if (lamp != null) Lit.Add(Pack(lamp.position, ShopArea.LampReach));
            Lit.Sort((a, b) => ((Vector3)a - eye).sqrMagnitude.CompareTo(((Vector3)b - eye).sqrMagnitude));
            publishedCount = Mathf.Min(Lit.Count, MaxShaderLamps);
            for (var i = 0; i < MaxShaderLamps; i++)
            {
                Packed[i] = i < publishedCount ? Lit[i] : Vector4.zero;
            }
            Shader.SetGlobalVectorArray(LampsId, Packed);
            Shader.SetGlobalFloat(LampCountId, publishedCount);
        }

        private static Vector4 Pack(Vector3 at, float reach) => new(at.x, at.y, at.z, reach);

        private static float Near(Vector3 position, Vector3 bulb, float reach)
        {
            var near = Mathf.Clamp01(1f - Vector3.Distance(position, bulb) / Mathf.Max(reach, 0.01f));
            return near * near * (3f - 2f * near);
        }

        // Any peer (the host's creatures use it): how lit a spot is by every lamp still on, 0..1, using the
        // same reach as the vision shader but without its nearest-to-camera limit.
        public static float LitByAnyLamp(Vector3 position)
        {
            var lit = 0f;
            foreach (var d in Devices)
            {
                if (d is not PowerLamp lamp || !lamp.IsSpawned || !lamp.Online) continue;
                lit = Mathf.Max(lit, Near(position, lamp.BulbPosition, VisionReach * Mathf.Sqrt(lamp.Level)));
            }
            foreach (var b in DecoyDevice.All)
                if (b != null && b.Level > 0f) lit = Mathf.Max(lit, Near(position, b.LightPosition, DecoyDevice.BulbReach * Mathf.Sqrt(b.Level)));
            return lit;
        }

        // Same as the shader's ElecLampLight (HUD labels use it so they show in lit areas too).
        public static float LightAt(Vector3 position)
        {
            var lit = 0f;
            for (var i = 0; i < publishedCount; i++)
            {
                var reach = Packed[i].w;
                var near = Mathf.Clamp01(1f - Vector3.Distance(position, Packed[i]) / Mathf.Max(reach, 0.01f));
                lit = Mathf.Max(lit, near * near * (3f - 2f * near));
            }
            return lit;
        }
    }
}
