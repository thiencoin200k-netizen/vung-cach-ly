using UnityEngine;
using UnityEngine.Rendering;

namespace VungCachLy
{
    [System.Serializable]
    public class VCLMotion
    {
        [Header("Locomotion (metres and seconds)")]
        [Min(.1f)] public float walk=1.45f, run=3.5f;
        [Tooltip("Horizontal speed change per second while moving and stopping.")]
        [Min(1)] public float acceleration=18, braking=25;
        [Tooltip("Camera recovery speed after an obstruction.")]
        [Min(1)] public float cameraRecovery=9;
        [Tooltip("Seconds used to soften vertical camera movement on stair treads.")]
        [Range(.01f,.2f)] public float stairSmoothing=.07f;
        [Header("First-person viewmodel")]
        [Tooltip("Camera-local alignment of the authored FPS rig, in metres.")]
        public Vector3 viewmodelOffset=Vector3.zero;
        [Tooltip("Small angular inertia on the viewmodel parent. Does not change camera rotation.")]
        [Range(0,2)] public float sway=1;
        [Tooltip("Small supporting footstep motion on the viewmodel parent.")]
        [Range(0,2)] public float bob=1;
        [Tooltip("Blend response between authored poses. Higher values respond faster.")]
        [Min(1)] public float response=14;
    }
    // The rig clips own the arm pose. This parent adds only small camera-independent inertia.
    internal sealed class VCLArms
    {
        readonly Transform motion, model;
        readonly VCLMotion tuning;
        readonly Animation animation;
        readonly System.Collections.Generic.Dictionary<string, AnimationState> states =
            new System.Collections.Generic.Dictionary<string, AnimationState>();
        public readonly Transform grip;
        float phase, elapsed, walkBlend, runBlend, holdBlend, impact, pushTime = 10;
        Vector3 offset, angles;

        public VCLArms(Transform camera, GameObject source, VCLMotion tuning)
        {
            this.tuning = tuning;
            motion = new GameObject("FirstPersonMotion").transform;
            motion.SetParent(camera,false);
            model = Object.Instantiate(source,motion).transform;
            model.localPosition = tuning.viewmodelOffset;
            model.localRotation = Quaternion.identity;
            animation = model.GetComponentInChildren<Animation>();
            if (!animation || !animation.GetClip("FP_Idle"))
                throw new System.InvalidOperationException("Assign the rigged Thiên FPS viewmodel to VCLSession.");
            animation.Stop();
            animation.enabled = false;
            foreach (AnimationState state in animation)
            {
                state.enabled = false;
                state.wrapMode = state.name == "FP_Push" ? WrapMode.ClampForever : WrapMode.Loop;
                states.Add(state.name,state);
            }
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            var hand = System.Array.Find(model.GetComponentsInChildren<Transform>(),t=>t.name=="Hand.R");
            grip = new GameObject("HeldItemSocket").transform;
            grip.SetParent(hand,false);
            Sample("FP_Idle",1,0);
            animation.Sample();
        }

        void Sample(string name, float weight, float time)
        {
            var state=states[name];
            state.enabled=weight>.0001f;
            state.weight=weight;
            state.time=time;
        }

        public bool TryPush()
        {
            if (grip.childCount>0 || pushTime<.9f) return false;
            pushTime=0;
            return true;
        }

        public bool TriggerMeleeSwing()
        {
            if (pushTime < 0.35f) return false;
            pushTime = 0;
            return true;
        }

        public void Draw(bool visible, Vector3 velocity, Vector2 lookRate, bool grounded,
            float landing, float clearance, float dt, bool reduce)
        {
            motion.gameObject.SetActive(visible && clearance>.06f);
            if (dt<=0 || !visible) return;
            elapsed+=dt;
            pushTime+=dt;
            float blend=1-Mathf.Exp(-tuning.response*dt);
            float speed=grounded ? new Vector2(velocity.x,velocity.z).magnitude : 0;
            float runTarget=Mathf.InverseLerp(tuning.walk*1.12f,tuning.run*.9f,speed);
            runBlend=Mathf.Lerp(runBlend,runTarget,blend);
            walkBlend=Mathf.Lerp(walkBlend,Mathf.InverseLerp(.06f,.28f,speed)*(1-runTarget),blend);
            holdBlend=Mathf.Lerp(holdBlend,grip.childCount>0 ? 1 : 0,blend);
            phase+=speed*dt/Mathf.Lerp(1.159f,1.95f,runBlend);
            float push=pushTime<.6f ? Mathf.SmoothStep(0,1,pushTime/.06f)
                *Mathf.SmoothStep(0,1,(.6f-pushTime)/.10f) : 0;
            float baseWeight=(1-push)*(1-holdBlend);
            Sample("FP_Idle",Mathf.Max(0,1-walkBlend-runBlend)*baseWeight,elapsed%3);
            Sample("FP_Walk",walkBlend*baseWeight,Mathf.Repeat(phase,1)*states["FP_Walk"].length);
            Sample("FP_Run",runBlend*baseWeight,Mathf.Repeat(phase,1)*states["FP_Run"].length);
            Sample("FP_Hold",holdBlend*(1-push),elapsed%3);
            Sample("FP_Push",push,Mathf.Clamp01(pushTime/.6f)*states["FP_Push"].length);
            animation.Sample();

            float strength = reduce ? 0.2f : 1f;
            impact=Mathf.Max(impact*Mathf.Exp(-12*dt),Mathf.Clamp01(landing/8));
            float breath = Mathf.Sin(elapsed * 2.1f) * 0.0012f;
            float bob=Mathf.Sin(phase*4*Mathf.PI)*Mathf.Clamp01(speed/tuning.walk)*.0025f*tuning.bob;
            var target=new Vector3(0,breath+bob-impact*.009f,0)*strength;
            target+=new Vector3(0,-.10f,-.085f)*(1-clearance);
            offset=Vector3.Lerp(offset,target,blend);
            var tilt=new Vector3(Mathf.Clamp(lookRate.y*.002f,-.6f,.6f),
                Mathf.Clamp(-lookRate.x*.002f,-.6f,.6f),
                Mathf.Clamp(-velocity.x*.18f,-.5f,.5f))*strength*tuning.sway;
            angles=Vector3.Lerp(angles,tilt,blend);
            motion.SetLocalPositionAndRotation(offset,Quaternion.Euler(angles));
        }
    }
}

