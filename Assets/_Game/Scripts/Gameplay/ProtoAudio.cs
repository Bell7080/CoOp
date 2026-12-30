using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    public enum ProtoSound
    {
        Beep, Click, Buzz, Bang, Zap, Clunk, Pop, Alarm, Rumble, Shatter,
        MonsterNotice, MonsterLunge, MonsterHit, FootstepConcrete, FootstepMetal,
        Jump, Land, DoorMove, FlashSwitch, PlayerHurt, PlayerDeath,
        Revive, Radio, Delivery, StingerMetal, StingerStatic,
        StingerScrape, StingerBreath, AmbientBed, ShipHum, TelekinesisLoop, GeneratorLoop,
        TransmitterFull, Charge, DoorThud, DoorLatch,
        // v0.27 (recorded CC0 sounds, cut and levelled by tools/audio/make_sfx.py)
        Slosh, Gulp, NosePop, Spark, PuddleBuzz,
        KettleBoil, KettleWhistle, MicrowaveHum, MicrowaveDing, WasherRumble, RadioSong, TapeSong, TvProgram,
        FanWhirr, DryerBlow, FridgeHum, VacuumRoar, VoltageRise, GridHum,
        StepTv, StepFan, StepSpider, StepStrip, StepKettle, NoticeTv, NoticeFan, NoticeSpider, NoticeBlanket,
        AttackTv, AttackFan, AttackSpider, HitTv, HitFan, HitSpider, DoorKnock, BreathIn, BreathOut, PlugIn, StripDrain, BlanketHum,
        StepJangpan, StepTatami, StepTile, StepWood, StepCarpet, Pant, Splat, NoseGrip, CctvSpeaker,
        ToiletFlush, CarAlarm, GateMotor, BreakerThrow, OfficeBroadcast, Coins, Paper,
        LayerPulse, LayerDread, LayerSurge, TransmitterBoom, HeartBeat,
        // v0.34 (what used to borrow another sound at an odd pitch now has its own)
        ToyBeep, BulbDie, DoorCreak, Stun, ClockAlarm, ClockTick, BellHit, SpiderDaze, Gust, WebSpit, WebTear, Swish,
        CoinDrop, Purchase, LeverPull, ReelSpin, ReelStop, WheelTick, PinTick, CapsuleDrop, CrankNotch,
        WinSmall, WinBig, LoseBet, DecoySong,
        // v0.36 (synthesised: tools/audio/synth_v36.py)
        CameraCharge, CameraFlash, ClockChime, ClockManTick
    }

    // Resources/Audio/Sfx holds the v0.27 clips (Docs/Audio/SFX_SOURCES.tsv), one file or takes numbered _1, _2 ...;
    // Resources/Audio/ElevenLabs the older ones. Gameplay authority never lives in this audio facade.
    public static class ProtoAudio
    {
        private static readonly Dictionary<ProtoSound, AudioClip[]> Clips = new();
        private static readonly Dictionary<ProtoSound, int> Last = new();

        // Every take of a sound (most have one).
        public static AudioClip[] Takes(ProtoSound sound)
        {
            if (Clips.TryGetValue(sound, out var takes) && (takes.Length == 0 || takes[0] != null)) return takes;
            var found = new List<AudioClip>();
            var one = Resources.Load<AudioClip>("Audio/Sfx/" + sound);
            if (one != null) found.Add(one);
            else
                for (var i = 1; ; i++)
                {
                    var take = Resources.Load<AudioClip>("Audio/Sfx/" + sound + "_" + i);
                    if (take == null) break;
                    found.Add(take);
                }
            if (found.Count == 0)
            {
                var old = Resources.Load<AudioClip>("Audio/ElevenLabs/" + sound);
                if (old != null) found.Add(old);
            }
            return Clips[sound] = found.ToArray();
        }

        public static AudioClip Clip(ProtoSound sound)
        {
            var takes = Takes(sound);
            return takes.Length > 0 ? takes[0] : null;
        }

        // Another take than the last time.
        public static AudioClip Pick(ProtoSound sound)
        {
            var takes = Takes(sound);
            if (takes.Length < 2) return takes.Length > 0 ? takes[0] : null;
            var i = Last.TryGetValue(sound, out var last) ? (last + Random.Range(1, takes.Length)) % takes.Length : Random.Range(0, takes.Length);
            Last[sound] = i;
            return takes[i];
        }

        public static void Play(ProtoSound sound, Vector3 position, float volume) => PlayPitched(sound, position, volume, 1f);
        public static void PlayPitched(ProtoSound sound, Vector3 position, float volume, float pitch)
        {
            if (Application.isPlaying) HorrorAudio.Ensure().Play(sound, position, volume, pitch);
        }
    }
}
