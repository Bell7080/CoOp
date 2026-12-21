using CoOpHorror.Gameplay;
using UnityEngine;

namespace CoOpHorror.Player
{
    // Every peer hears the observed players. Cosmetic cadence does not send movement/gameplay RPCs.
    public sealed class PlayerFoley : MonoBehaviour
    {
        public const float RubberSoles=0.6f; // footstep noise radius with rubber soles (shop): -40 %
        private FirstPersonController motor;
        private PlayerHealth health;
        private Vector3 previous;
        private bool initialized,wasGrounded;
        private float stride,airSince;
        // Steps walked so far (whole part: footsteps heard; fraction: how far into the next one). The owner's
        // head bob rides on it, so the camera dips exactly when a footstep sounds (FirstPersonController).
        public float StepPhase{get;private set;}
        private void Awake(){motor=GetComponent<FirstPersonController>();health=GetComponent<PlayerHealth>();}
        private void LateUpdate()
        {
            var position=transform.position;
            if(!motor.IsSpawned||health.IsDead.Value){initialized=false;return;}
            if(!initialized){previous=position;initialized=true;stride=0f;return;}
            var offset=position-previous;previous=position;
            if(offset.sqrMagnitude>4f){stride=0f;wasGrounded=false;return;}
            var grounded=SkinnedHitboxes.Cast(position+Vector3.up*0.05f,Vector3.down,1.14f,transform,null,out var floor); // (not its own feet)
            if(!grounded&&wasGrounded){airSince=Time.time;if(offset.y>0.01f)ProtoAudio.Play(ProtoSound.Jump,position,0.16f);}
            if(grounded&&!wasGrounded&&Time.time-airSince>0.18f)ProtoAudio.Play(ProtoSound.Land,position,0.3f);
            wasGrounded=grounded;
            if(!grounded)return;
            var flat=new Vector2(offset.x,offset.z).magnitude;
            if(flat<0.001f)return;
            var speed=flat/Mathf.Max(Time.deltaTime,0.001f);
            var threshold=motor.Crouched.Value?1.2f:speed>FirstPersonController.WalkSpeed+0.6f?1.8f:1.45f;
            // (counted as a share of a step, so switching between walking and running does not skip a beat)
            stride+=flat/threshold;StepPhase=Mathf.Floor(StepPhase)+Mathf.Min(stride,0.999f);
            if(stride<1f)return;
            stride%=1f;StepPhase=Mathf.Floor(StepPhase)+1f+stride;
            var stage=StageDirector.Instance;
            var metal=stage!=null&&position.x>=stage.ShipMin.x&&position.x<=stage.ShipMax.x&&position.z>=stage.ShipMin.z&&position.z<=stage.ShipMax.z;
            var soles=PlayerItems.Level(this,Perk.RubberSoles)>0?RubberSoles:1f; // rubber soles (shop): quieter steps
            var volume=(motor.Crouched.Value?0.09f:speed>FirstPersonController.WalkSpeed+0.6f?0.42f:0.24f)*Mathf.Lerp(1f,soles,0.5f);
            ProtoAudio.PlayPitched(metal?ProtoSound.FootstepMetal:ProtoSound.FootstepConcrete,floor.point,volume,Random.Range(0.92f,1.08f));
            // Host: footsteps are a noise the fan crawler hunts by (crouching is silent).
            if(motor.IsServer&&!motor.Crouched.Value)Noise.Emit(floor.point,(speed>FirstPersonController.WalkSpeed+0.6f?Noise.RunRadius:Noise.WalkRadius)*soles,NoiseKind.Footstep);
        }
    }
}
