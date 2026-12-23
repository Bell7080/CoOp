using CoOpHorror.Gameplay;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Voice
{
    // How one speaker sounds to one listener right now: the game's rules, worked out on the listener's own machine.
    // Voices are never a game sound: creatures do not hear them.
    public struct VoiceMix
    {
        public const float FullWithin = 2f;      // no falloff this close
        public const float OpenCutoff = 22000f;
        public const float WallCutoff = 1100f;   // behind one wall
        public const float WallsCutoff = 500f;   // behind two or more
        public const float WallGain = 0.6f;
        public const float DrownedGain = 0.12f;  // under a clock spider's alarm
        public const float NearWins = 0.3f;      // heard this well in person: their radio copy stays quiet

        public float Near;        // 0..1
        public float NearCutoff;
        public float Radio;       // 0..1
        public Vector3? RadioFrom; // out of the ship's speaker; none: in the ear

        private static readonly RaycastHit[] Hits = new RaycastHit[128];
        private static readonly float[] At = new float[24];

        public static float Falloff(float distance)
        {
            var t = Mathf.InverseLerp(FullWithin, VoiceRouting.ProximityRange, distance);
            return Mathf.Pow(1f - t, 1.6f);
        }

        public static VoiceMix Of(PlayerRadio listener, Vector3 ear, PlayerRadio speaker, Vector3 mouth)
        {
            var mix = new VoiceMix { NearCutoff = OpenCutoff };
            if (VoiceRouting.HearsNearby(listener, ear, speaker, mouth))
            {
                var walls = Walls(ear, mouth);
                mix.Near = Falloff(Vector3.Distance(ear, mouth)) * Mathf.Pow(WallGain, Mathf.Min(walls, 2));
                mix.NearCutoff = walls == 0 ? OpenCutoff : walls == 1 ? WallCutoff : WallsCutoff;
            }
            if (mix.Near < NearWins && VoiceRouting.HearsOverRadio(listener, speaker, speaker.Mode.Value))
            {
                mix.Radio = 1f;
                var stage = StageDirector.Instance;
                if (speaker.Mode.Value == RadioMode.Walkie && ShipMic.Instance != null && stage != null && stage.InShip(ear))
                    mix.RadioFrom = ShipMic.Instance.SpeakerPoint;
            }
            // The alarm on either head drowns everything out.
            if (TempMonster.Pinned(speaker.NetworkObjectId) || TempMonster.Pinned(listener.NetworkObjectId))
            {
                mix.Near *= DrownedGain;
                mix.Radio *= DrownedGain;
            }
            return mix;
        }

        // Walls, shut doors and floors on the way. Furniture, players and creatures do not hold a voice back.
        public static int Walls(Vector3 from, Vector3 to)
        {
            var way = to - from;
            if (way.sqrMagnitude < 0.01f) return 0;
            var n = Physics.RaycastNonAlloc(from, way.normalized, Hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var walls = 0;
            for (var i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (c.attachedRigidbody != null || c.GetComponentInParent<PlayerHealth>() != null || c.GetComponentInParent<TempMonster>() != null) continue;
                var size = c.bounds.size;
                var wall = size.y >= 1.8f && Mathf.Max(size.x, size.z) >= 0.7f;
                var floor = size.x >= 2f && size.z >= 2f;
                if (wall || floor) At[walls++] = Hits[i].distance;
            }
            // (two rooms side by side each have their own wall: faces this close together are one)
            System.Array.Sort(At, 0, walls);
            var count = 0;
            for (var i = 0; i < walls; i++) if (i == 0 || At[i] - At[i - 1] > 0.6f) count++;
            return count;
        }
    }
}
