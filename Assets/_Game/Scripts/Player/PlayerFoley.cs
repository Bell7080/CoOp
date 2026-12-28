using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Player
{
    // Every peer hears the observed players. Cosmetic cadence does not send movement/gameplay RPCs.
    public sealed class PlayerFoley : MonoBehaviour
    {
        public const float RubberSoles=0.6f; // footstep noise radius with rubber soles (shop): -40 %
        public const float SloshFrom=0.5f; // the tank is heard when walking from this full
        public const float BigTankSloshFrom=0.25f; // ... with a big tank (shop): more room to slop about in
        private PlayerNose nose;
        private FirstPersonController motor;
        private PlayerHealth health;
        private Vector3 previous;
        private bool initialized,wasGrounded;
        private float stride,airSince,nextPant;
        // Steps walked so far (whole part: footsteps heard; fraction: how far into the next one). The owner's
        // head bob rides on it, so the camera dips exactly when a footstep sounds (FirstPersonController).
        public float StepPhase{get;private set;}
        public FloorKind Ground{get;private set;} // under the last step
        // Metres per StepPhase, which is one cycle of the matching clip (tools/blender/make_mole_motion.py): the left foot
        // comes down on the whole step, the right one half way to the next.
        public const float WalkStride=1.45f,RunStride=1.8f,CrawlStride=1.2f;
        public const float RunFrom=FirstPersonController.WalkSpeed+0.6f; // faster than this is running
        public float AirTime{get;private set;} // seconds off the floor (RigAnimator: jump and fall)
        public float LandedAt{get;private set;}=float.NegativeInfinity;
        private void Awake(){motor=GetComponent<FirstPersonController>();health=GetComponent<PlayerHealth>();}
        private void LateUpdate()
        {
            var position=transform.position;
            if(!motor.IsSpawned||health.IsDead.Value){initialized=false;AirTime=0f;return;}
            if(motor.Panting.Value&&Time.time>=nextPant)
            {
                nextPant=Time.time+FirstPersonController.PantEvery;
                ProtoAudio.PlayPitched(ProtoSound.Pant,motor.HeadPoint,motor.IsOwner?0.09f:0.16f,Random.Range(0.92f,0.98f));
                if(motor.IsServer)Noise.Emit(position,FirstPersonController.PantRadius,NoiseKind.Footstep);
            }
            if(motor.Hanging.Value){initialized=false;AirTime=0f;return;}
            if(!initialized){previous=position;initialized=true;stride=0f;return;}
            var offset=position-previous;previous=position;
            if(offset.sqrMagnitude>4f){stride=0f;wasGrounded=false;AirTime=0f;return;}
            var grounded=SkinnedHitboxes.Cast(position+Vector3.up*0.05f,Vector3.down,1.14f,transform,null,out var floor); // (not its own feet)
            // On a slope (a gangway) the round foot of the capsule rests on its side and its middle hangs too far over the floor
            // for that ray: a ball as wide as the capsule finds it.
            var ball=0.9f*(motor.IsFlat?FirstPersonController.FlatRadius:motor.Crouched.Value?FirstPersonController.CrouchRadius:FirstPersonController.StandRadius);
            grounded=grounded||SkinnedHitboxes.Cast(position+Vector3.up*0.05f,Vector3.down,1.14f-ball,transform,null,out floor,ball);
            if(!grounded&&wasGrounded){airSince=Time.time;if(offset.y>0.01f)ProtoAudio.Play(ProtoSound.Jump,position,0.16f);}
            if(grounded&&!wasGrounded&&Time.time-airSince>0.18f)
            {
                ProtoAudio.Play(ProtoSound.Land,position,0.3f);
                if(AirTime>0.18f)LandedAt=Time.time;
            }
            AirTime=grounded?0f:AirTime+Time.deltaTime;
            wasGrounded=grounded;
            if(!grounded)return;
            var flat=new Vector2(offset.x,offset.z).magnitude;
            if(flat<0.001f)return;
            var speed=flat/Mathf.Max(Time.deltaTime,0.001f);
            var threshold=motor.Crouched.Value?CrawlStride:speed>RunFrom?RunStride:WalkStride;
            // (counted as a share of a step, so switching between walking and running does not skip a beat)
            // (hurt: a long step and a quick one on the bad leg)
            var badLeg=motor.Limping&&(int)StepPhase%2==1;
            if(motor.Limping)threshold*=badLeg?0.7f:1.25f;
            var before=stride;
            stride+=flat/threshold;StepPhase=Mathf.Floor(StepPhase)+Mathf.Min(stride,0.999f);
            // the other foot: only heard, softly (creatures hunt by one step in a cycle, and the head bob stays on them)
            if(before<0.5f&&stride>=0.5f&&stride<1f)StepSound(position,floor,speed,0.5f);
            if(stride<1f)return;
            stride%=1f;StepPhase=Mathf.Floor(StepPhase)+1f+stride;
            var (soles,carry)=StepSound(position,floor,speed,1f);
            if(badLeg)BloodDrips.Emit(position+Vector3.down*0.5f+transform.right*0.09f,Vector3.zero,0.004f,transform,FirstPersonController.TrailSeconds);
            // a tank half full or more slops about with every step
            if(nose==null)nose=GetComponent<PlayerNose>();
            var full=nose!=null?nose.Fraction:0f;
            var sloshes=nose!=null&&nose.TankBonus.Value>0f?BigTankSloshFrom:SloshFrom;
            if(full>=sloshes)ProtoAudio.PlayPitched(ProtoSound.Slosh,position,(motor.Crouched.Value?0.5f:1f)*Mathf.Lerp(0.16f,0.36f,Mathf.InverseLerp(sloshes,1f,full)),Random.Range(0.9f,1.1f)*Mathf.Lerp(1.12f,0.88f,full));
            // Host: footsteps are a noise the fan crawler hunts by (crouching is silent).
            if(motor.IsServer&&!motor.Crouched.Value)Noise.Emit(floor.point,(speed>RunFrom?Noise.RunRadius:Noise.WalkRadius)*soles*carry,NoiseKind.Footstep);
        }

        // One foot coming down. Returns how much the soles and the floor change how far it carries.
        private (float soles,float carry) StepSound(Vector3 position,RaycastHit floor,float speed,float loud)
        {
            var stage=StageDirector.Instance;
            var ship=stage!=null&&position.x>=stage.ShipMin.x&&position.x<=stage.ShipMax.x&&position.z>=stage.ShipMin.z&&position.z<=stage.ShipMax.z;
            var soles=PlayerItems.Level(this,Perk.RubberSoles)>0?RubberSoles:1f; // rubber soles (shop): quieter steps
            var volume=(motor.Crouched.Value?0.09f:speed>RunFrom?0.42f:0.24f)*Mathf.Lerp(1f,soles,0.5f);
            // what is underfoot decides how it sounds and how far it is heard
            var ground=ship?FloorKind.Metal:FloorSurface.Of(floor.collider);
            if(loud>=1f)Ground=ground;
            var carry=FloorSurface.Reach(ground);
            ProtoAudio.PlayPitched(FloorSurface.Step(ground),floor.point,loud*volume*Mathf.Lerp(1f,carry,0.6f),Random.Range(0.92f,1.08f));
            return (soles,carry);
        }
    }
}
