using CoOpHorror.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoOpHorror.Player
{
    // F toggles the flashlight (free: there is no shared power any more). Players left behind by the ship
    // lose it. On/off is host-written.
    public sealed class PlayerFlashlight : NetworkBehaviour
    {
        public const float BeamIntensity = 6.5f;   // weak on purpose: the high-beam upgrades bring it back up
        public const float BeamRange = 15f;
        // High-beam flashlight (shop), tiers 1-3: brighter and further, cuts deeper into the dark, but a TV
        // walker notices the beam from further away too.
        public const float TierBrightness = 0.35f, TierRange = 0.2f, TierNotice = 6f;
        public const float MoleEyesBoost = 0.3f;    // mole eyes (shop): +30 % sight in the dark

        public int Tier => PlayerItems.Level(this, Perk.Torch);
        public static float ExtraNotice(Component who) => TierNotice * PlayerItems.Level(who, Perk.Torch);

        public readonly NetworkVariable<bool> On = new(false);

        private PlayerHealth health;
        private FirstPersonController motor;
        private Light beam;
        public Light Beam => beam;   // MoleEyeballs moves it to the eyes for everyone else

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            motor = GetComponent<FirstPersonController>();
            var pivot = motor != null && motor.AimPivot != null ? motor.AimPivot : transform;
            var go = new GameObject("FlashlightBeam");
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = new Vector3(0.18f, -0.12f, 0.15f);
            beam = go.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.color = new Color(1f, 0.95f, 0.82f);
            beam.range = BeamRange;
            beam.spotAngle = 62f;
            beam.innerSpotAngle = 30f;
            beam.intensity = BeamIntensity;
            beam.shadows = LightShadows.None;
            beam.enabled = false;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) On.Value = false;
            On.OnValueChanged += SwitchSound;
            // Only your own torch casts shadows (cost); it is what carves the dark.
            beam.shadows = IsOwner ? LightShadows.Soft : LightShadows.None;
            beam.shadowStrength = 0.9f;
        }

        public override void OnNetworkDespawn()
        {
            On.OnValueChanged -= SwitchSound;
            if (IsOwner)
            {
                Shader.SetGlobalFloat("_ElecTorch", 0f);
                Shader.SetGlobalFloat("_ElecVisionActive", 0f);
                Shader.SetGlobalFloat("_ElecTorchBoost", 0f);
                Shader.SetGlobalFloat("_ElecSightBoost", 0f);
            }
            base.OnNetworkDespawn();
        }

        private void SwitchSound(bool previous,bool current)
        {
            if(previous!=current)ProtoAudio.Play(ProtoSound.FlashSwitch,beam.transform.position,0.4f);
        }

        private bool Dead => health != null && health.IsDead.Value;

        private void Update()
        {
            if (!IsSpawned) { beam.enabled = false; return; }

            if (IsOwner && FirstPersonController.GameplayInputReady && !Dead && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                ToggleRpc();

            if (IsServer && On.Value)
            {
                var stage = StageDirector.Instance;
                // Only death or being left behind turns it off.
                if (Dead || (stage != null && stage.IsLeftBehind(health))) On.Value = false;
            }

            if (IsOwner)
            {
                Shader.SetGlobalFloat("_ElecTorch", On.Value && !Dead ? 1f : 0f);
                Shader.SetGlobalFloat("_ElecVisionActive", 1f);
                Shader.SetGlobalFloat("_ElecTorchBoost", TierRange * Tier);
                Shader.SetGlobalFloat("_ElecSightBoost", PlayerItems.Level(this, Perk.MoleEyes) > 0 ? MoleEyesBoost : 0f);
                var camera = Camera.main;
                if (camera != null)
                {
                    Shader.SetGlobalVector("_ElecEye", camera.transform.position);
                    Shader.SetGlobalVector("_ElecForward", camera.transform.forward);
                }
            }
            beam.enabled = On.Value;
            if (!beam.enabled) return;
            var tier = Tier;
            beam.intensity = BeamIntensity * (1f + TierBrightness * tier);
            beam.range = BeamRange * (1f + TierRange * tier);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ToggleRpc()
        {
            if (Dead) return;
            var stage = StageDirector.Instance;
            if (!On.Value && stage != null && stage.IsLeftBehind(health)) return;
            On.Value = !On.Value;
        }
    }
}
