using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // Local presentation of replicated events. Fixed voices, distance culling, occlusion and ambience ducking.
    public sealed partial class HorrorAudio : MonoBehaviour
    {
        private static HorrorAudio instance;
        public static HorrorAudio Ensure()
        {
            if (instance == null) instance = new GameObject("HorrorAudio").AddComponent<HorrorAudio>();
            return instance;
        }
        private const int VoiceCount = 32;
        private readonly AudioSource[] voices = new AudioSource[VoiceCount];
        private readonly AudioLowPassFilter[] filters = new AudioLowPassFilter[VoiceCount];
        private readonly float[] ends = new float[VoiceCount];
        private readonly float[] lastEvent = new float[System.Enum.GetValues(typeof(ProtoSound)).Length];
        private readonly AudioSource[] loops = new AudioSource[5];
        private float nextStinger, duckUntil;
        private bool wasInRoom;

        private AudioSource Source(string label)
        {
            var go = new GameObject(label); go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>(); source.playOnAwake = false;
            source.rolloffMode = AudioRolloffMode.Logarithmic; source.minDistance = 1.5f;
            source.maxDistance = 26f; source.dopplerLevel = 0f; return source;
        }
        private void Awake()
        {
            instance = this;
            foreach(ProtoSound sound in System.Enum.GetValues(typeof(ProtoSound)))
            {
                foreach(var clip in ProtoAudio.Takes(sound))clip.LoadAudioData();
            }
            for (var i=0;i<lastEvent.Length;i++) lastEvent[i]=float.NegativeInfinity;
            for (var i=0;i<VoiceCount;i++) { voices[i]=Source("WorldVoice"); filters[i]=voices[i].gameObject.AddComponent<AudioLowPassFilter>(); }
            var clips=new[]{ProtoSound.AmbientBed,ProtoSound.ShipHum,ProtoSound.GeneratorLoop,ProtoSound.TelekinesisLoop,ProtoSound.GridHum};
            for(var i=0;i<loops.Length;i++)
            {
                loops[i]=Source(clips[i].ToString()); loops[i].clip=ProtoAudio.Clip(clips[i]);
                loops[i].loop=true; loops[i].volume=0f; loops[i].spatialBlend=i<2||i==4?0f:1f; if(i<2||i==4)loops[i].reverbZoneMix=0f;
            }
            BuildLayers();
        }
        private void OnDestroy() { if(instance==this)instance=null; }
        public void Play(ProtoSound sound,Vector3 position,float volume,float pitch=1f)
        {
            var camera=Camera.main;
            if(camera==null||volume<=0f)return;
            var distance=Vector3.Distance(position,camera.transform.position);
            if(distance>30f&&!Everywhere(sound))return;
            // Avoid piles of identical network/physics events becoming a wall of noise.
            var index=(int)sound;
            if(Time.unscaledTime-lastEvent[index]<0.045f)return;
            var clip=ProtoAudio.Pick(sound);
            if(clip==null)return;
            lastEvent[index]=Time.unscaledTime;
            Heard?.Add(sound);
            var slot=-1;
            for(var i=0;i<VoiceCount;i++)if(!voices[i].isPlaying){slot=i;break;}
            if(slot<0)
            {
                if(IsSmall(sound))return;
                slot=0;for(var i=1;i<VoiceCount;i++)if(ends[i]<ends[slot])slot=i;
            }
            var source=voices[slot];source.Stop();source.transform.position=position;
            var stinger=index>=(int)ProtoSound.StingerMetal&&index<=(int)ProtoSound.StingerBreath;
            var creature=index>=(int)ProtoSound.MonsterNotice&&index<=(int)ProtoSound.MonsterHit;
            source.minDistance=stinger?6f:creature?3.5f:1.5f;
            source.clip=clip;source.pitch=Mathf.Clamp(IsTuned(sound)?pitch:pitch*Random.Range(0.96f,1.04f),0.55f,1.7f);var global=Everywhere(sound); // the quest-complete chime is heard by everyone, everywhere
            source.spatialBlend=global||distance<0.65f?0f:1f;
            source.volume=Mathf.Clamp01(volume)*0.68f;
            filters[slot].cutoffFrequency=22000f;
            if(!global&&distance>2f&&Physics.Linecast(position,camera.transform.position,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                &&hit.collider.GetComponentInParent<PlayerHealth>()==null)
            {source.volume*=0.5f;filters[slot].cutoffFrequency=1800f;}
            ends[slot]=Time.unscaledTime+clip.length/source.pitch;source.Play();
            if(sound==ProtoSound.MonsterNotice||sound==ProtoSound.MonsterLunge||sound==ProtoSound.Shatter||sound==ProtoSound.Bang)
                duckUntil=Time.unscaledTime+1.5f;
        }
        private static bool IsStep(ProtoSound s)=>s is ProtoSound.FootstepConcrete or ProtoSound.FootstepMetal or ProtoSound.StepJangpan or ProtoSound.StepTatami
            or ProtoSound.StepTile or ProtoSound.StepWood or ProtoSound.StepCarpet;
        // The first to go when every voice is taken.
        private static bool IsSmall(ProtoSound s)=>IsStep(s)||s is ProtoSound.Pop or ProtoSound.ClockTick or ProtoSound.CoinDrop or ProtoSound.PinTick or ProtoSound.WheelTick;
        // A note that would sound wrong a shade higher or lower. Everything else never sounds quite the same twice.
        private static bool IsTuned(ProtoSound s)=>s is ProtoSound.Beep or ProtoSound.ToyBeep or ProtoSound.BellHit or ProtoSound.Alarm or ProtoSound.ClockAlarm
            or ProtoSound.TransmitterFull or ProtoSound.TransmitterBoom or ProtoSound.WinSmall or ProtoSound.WinBig or ProtoSound.MicrowaveDing or ProtoSound.KettleWhistle or ProtoSound.ClockChime;
        private void Loop(int index,float level,Vector3 position)
        {
            var source=loops[index]; source.transform.position=position;
            source.volume=Mathf.MoveTowards(source.volume,level,Time.unscaledDeltaTime*0.12f);
            if(source.clip==null)return;
            if(source.volume>0.001f&&!source.isPlaying)source.Play();
            if(source.volume<=0.001f&&source.isPlaying)source.Stop();
        }
        private void Update()
        {
            var player=PlayerHealth.Local;var camera=Camera.main;
            var active=player!=null&&player.IsSpawned&&camera!=null;
            if(!active)
            {
                for(var i=0;i<loops.Length;i++)Loop(i,0f,transform.position);
                StopLayers();
                if(wasInRoom){foreach(var voice in voices)voice.Stop();wasInRoom=false;}
                return;
            }
            if(!wasInRoom){wasInRoom=true;nextStinger=Time.unscaledTime+Random.Range(24f,42f);}
            var at=camera.transform.position;var stage=StageDirector.Instance;
            var cabin=stage!=null&&at.x>=stage.ShipMin.x&&at.x<=stage.ShipMax.x&&at.z>=stage.ShipMin.z&&at.z<=stage.ShipMax.z;
            var duck=(Time.unscaledTime<duckUntil?0.4f:1f)*Hush(at);
            var alive=!player.IsDead.Value;
            Loop(0,(cabin?0.07f:0.14f)*duck*(alive?1f:0.4f),at);
            Loop(1,cabin?0.085f*duck:0f,at);
            Loop(2,0f,at); // (the ship's generator is gone)
            // the wiring in the walls hums louder with the building's voltage (StageDirector.Voltage)
            var tier=StageDirector.CurrentTier;
            Loop(4,tier<2?0f:(cabin?0.35f:1f)*(tier==2?0.07f:tier==3?0.12f:0.19f)*duck,at);
            loops[4].pitch=0.85f+0.08f*tier;
            UpdateLayers(at,tier,cabin,alive,duck);
            Grabbable nearest=null;var best=15f*15f;
            foreach(var item in Grabbable.All)
            {
                if(item==null||!item.IsHeld)continue;
                var distance=(item.transform.position-at).sqrMagnitude;
                if(distance<best){best=distance;nearest=item;}
            }
            Loop(3,nearest!=null?0.15f:0f,nearest!=null?nearest.transform.position:at);
            if(Time.unscaledTime<nextStinger)return;
            nextStinger=Time.unscaledTime+Random.Range(24f,48f);
            if(cabin||!alive)return;
            Stinger(at);
        }

        // The noises in the dark. Most of them come from where a creature really is (its direction, not its
        // distance), the rest from somewhere it is not, so they are worth listening to and never certain.
        public const float StingerTruth=0.7f,StingerNear=12f,StingerFar=28f,StingerLieAngle=70f;
        public static Vector3 LastStinger{get;private set;}
        public static bool LastStingerTrue{get;private set;}
        public void Stinger(Vector3 at)
        {
            TempMonster real=null;var seen=0;
            foreach(var m in TempMonster.All) // (a disguised one keeps its secret)
                if(m!=null&&m.Alive&&m.Mode.Value!=CreatureMode.Disguised&&Random.Range(0,++seen)==0)real=m;
            var truth=real!=null&&Random.value<StingerTruth;
            Vector3 way;
            if(real==null)way=Quaternion.Euler(0f,Random.Range(0f,360f),0f)*Vector3.forward;
            else
            {
                way=real.transform.position-at;way.y=0f;
                way=way.sqrMagnitude>0.01f?way.normalized:Vector3.forward;
                if(!truth)way=Quaternion.Euler(0f,Random.Range(StingerLieAngle,360f-StingerLieAngle),0f)*way;
            }
            LastStinger=at+way*Random.Range(StingerNear,StingerFar);LastStingerTrue=truth;
            Play((ProtoSound)((int)ProtoSound.StingerMetal+Random.Range(0,4)),LastStinger,0.8f,Random.Range(0.94f,1.04f));
        }
    }
}
