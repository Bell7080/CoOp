using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The TV walker's screen is its face (every peer): the pictures are on one sheet (Art/Fx/TvFace.png, 8 x 4,
    // tools/art/make_tv_face.py) and only the glass, its own material slot, shows them.
    //   wandering: dark snow. Noticed somebody: a blurred face comes up out of the snow. Winding up: the face fills
    //   the screen, faster and faster, then a white flash right before it goes. Peering under furniture: one eye.
    //   Stunned: cracked colour bars. Dead: the picture falls in to a line, a dot, nothing.
    public sealed partial class TempMonster
    {
        private const int FaceColumns = 8, FaceRows = 4;
        private const int Snow = 0, Face = 4, Roar = 8, White = 12, Line = 13, Dot = 14, Off = 15, Bars = 16, Eye = 20;
        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");
        private Renderer screen;
        private int screenSlot = -1;
        private bool screenLooked;
        private Light faceGlow;
        public int ScreenCell { get; private set; } = -1;      // (development checks)

        private void UpdateTvScreen(CreatureMode mode, TvAct act)
        {
            if (!screenLooked)
            {
                screenLooked = true;
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.sharedMesh != null && r.sharedMesh.subMeshCount > 1 && r.sharedMaterials.Length > 1) { screen = r; screenSlot = 1; break; }
            }
            if (screen == null) return;
            var t = TvShownFor;
            var beat = Mathf.FloorToInt(Time.time * 11f);
            var any = (int)(Mathf.Abs(Mathf.Sin(beat * 12.9898f + 4.1f) * 43758.5f) % 4f);  // one of four, never the same rhythm
            var angry = false;
            int cell;
            var light = 1f;
            if (mode == CreatureMode.Dead)
            {
                cell = t < 0.12f ? White : t < 0.45f ? Line : t < 1.15f ? Dot : Off;
                light = cell == Off ? 0f : 1f;
            }
            else if (mode == CreatureMode.Stunned) { cell = Bars + any; light = Mathf.PerlinNoise(Time.time * 9f, 0.7f) > 0.72f ? 0.25f : 0.9f; }
            else if (act == TvAct.Windup)
            {
                angry = true;
                var left = TvWindup - t;
                // it flickers between the snow and the face, the face winning, then goes white
                var pace = Mathf.Lerp(7f, 22f, Mathf.Clamp01(t / TvWindup));
                cell = left < 0.22f ? White : Mathf.Repeat(t * pace, 1f) < Mathf.Lerp(0.45f, 0.9f, t / TvWindup) ? Roar + any : Snow + any;
            }
            else if (act == TvAct.Attack) { angry = true; cell = t is > 0.24f and < 0.36f ? White : Roar + any; }
            else if (act == TvAct.Peek) { angry = true; cell = Eye + (t < 0.16f ? 3 : (int)(t * 5f) % 3); }
            else if (act is TvAct.Charge or TvAct.Leap or TvAct.Kick) { angry = true; cell = Roar + any; }
            else if (IsSpawned && (Recognizing.Value || Chasing.Value || act is TvAct.Back or TvAct.Land)) cell = Mathf.PerlinNoise(Time.time * 5f, 2.3f) > 0.72f ? Snow + any : Face + any;
            else { cell = Snow + any; light = 0.5f; }
            // running out of power: the picture goes with it
            var weak = Weakness;
            if (weak > 0) light *= weak switch { 1 => 0.85f, 2 => 0.65f, _ => 0.45f } * (Mathf.PerlinNoise(Time.time * 7f, 5f) > 0.7f ? 0.4f : 1f);
            ScreenCell = cell;

            screen.GetPropertyBlock(block, screenSlot);
            block.SetVector(BaseMapSt, new Vector4(1f / FaceColumns, 1f / FaceRows, cell % FaceColumns / (float)FaceColumns, (FaceRows - 1 - cell / FaceColumns) / (float)FaceRows));
            var bright = cell == Off ? 1f : Mathf.Lerp(0.35f, 1f, light);
            block.SetColor(BaseColor, new Color(bright, bright, bright, 1f));
            screen.SetPropertyBlock(block, screenSlot);
            block.Clear();

            // the light it throws in front of itself (in the blackout: UpdateBlackoutGlow)
            if (faceGlow == null)
            {
                faceGlow = new GameObject("FaceGlow").AddComponent<Light>();
                faceGlow.transform.SetParent(transform, false);
                faceGlow.type = LightType.Point;
                faceGlow.shadows = LightShadows.None;
            }
            faceGlow.enabled = IsSpawned && light > 0f && !Blackout;
            faceGlow.transform.position = transform.position + Vector3.up * 1.2f + Flat(transform.forward).normalized * 0.75f;
            faceGlow.range = cell == White ? 7f : angry ? 4.5f : 3.2f;
            faceGlow.color = mode == CreatureMode.Stunned ? new Color(0.8f, 0.85f, 0.7f) : angry ? new Color(1f, 0.86f, 0.78f) : new Color(0.66f, 0.8f, 1f);
            faceGlow.intensity = (cell == White ? 7f : angry ? 2.6f : cell >= Face ? 1.6f : 0.7f) * light * (0.85f + 0.15f * (any / 3f));
        }

        // Every peer: the old programme it is still tuned to. Faint from the next room, clear when it stands behind you.
        private AudioSource tvVoice;
        private AudioLowPassFilter tvMuffle;
        private float nextTvMuffle, tvCutoff = 22000f;
        public const float TvVoiceRange = 15f;

        private void UpdateTvVoice(CreatureMode mode, TvAct act)
        {
            if (!IsSpawned || mode == CreatureMode.Dead)
            {
                if (tvVoice != null && tvVoice.isPlaying)
                {
                    tvVoice.pitch = Mathf.MoveTowards(tvVoice.pitch, 0.2f, Time.deltaTime * 1.4f);    // winds down
                    if (tvVoice.pitch <= 0.21f || !IsSpawned) tvVoice.Stop();
                }
                return;
            }
            if (tvVoice == null)
            {
                var go = new GameObject("TvVoice");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * 1.2f;
                tvVoice = go.AddComponent<AudioSource>();
                tvVoice.playOnAwake = false;
                tvVoice.loop = true;
                tvVoice.clip = ProtoAudio.Clip(ProtoSound.TvProgram);
                tvVoice.spatialBlend = 1f;
                tvVoice.dopplerLevel = 0f;
                tvVoice.rolloffMode = AudioRolloffMode.Custom;
                tvVoice.minDistance = 1f;
                tvVoice.maxDistance = TvVoiceRange;
                // steeper than life close up: how near it is should be plain with your back to it
                tvVoice.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(
                    new Keyframe(0f, 1f), new Keyframe(0.1f, 0.85f), new Keyframe(0.27f, 0.42f), new Keyframe(0.55f, 0.13f), new Keyframe(1f, 0f)));
                tvMuffle = go.AddComponent<AudioLowPassFilter>();
            }
            if (tvVoice.clip == null) return;
            if (!tvVoice.isPlaying) { tvVoice.time = (NetworkObjectId * 3.7f) % Mathf.Max(1f, tvVoice.clip.length - 0.1f); tvVoice.pitch = 0.9f; tvVoice.Play(); }
            if (Time.time >= nextTvMuffle)
            {
                nextTvMuffle = Time.time + 0.2f;
                var cam = Camera.main;
                var at = tvVoice.transform.position;
                var walled = cam != null && (cam.transform.position - at).sqrMagnitude < TvVoiceRange * TvVoiceRange && TvWallBetween(at, cam.transform.position);
                tvCutoff = walled ? 1100f : 6500f;
            }
            tvMuffle.cutoffFrequency = Mathf.Lerp(tvMuffle.cutoffFrequency, tvCutoff, 1f - Mathf.Exp(-6f * Time.deltaTime));
            var stunned = mode == CreatureMode.Stunned;
            // slowed and drunk when stunned, a tense drag as it winds up, quiet the moment before it strikes
            var pitch = stunned ? 0.55f + 0.2f * Mathf.PerlinNoise(Time.time * 3f, 1f) : act == TvAct.Windup ? Mathf.Lerp(0.9f, 1.7f, TvShownFor / TvWindup) : Chasing.Value ? 1.02f : 0.9f;
            var volume = act == TvAct.Peek ? 0.12f : stunned ? 0.35f : Chasing.Value ? 0.62f : 0.5f;
            tvVoice.pitch = Mathf.MoveTowards(tvVoice.pitch, pitch, Time.deltaTime * 2.5f);
            tvVoice.volume = Mathf.MoveTowards(tvVoice.volume, volume, Time.deltaTime * 1.5f);
        }
    }
}
