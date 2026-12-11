using System.Collections;
using UnityEngine;

namespace VungCachLy
{
    // The same replicated state also drives lights, shelf contents, and screen indicators.
    [DisallowMultipleComponent]
    public sealed class VCLHomeAction : MonoBehaviour
    {
        public string whenOff, whenOn;
        public Vector3 travel, turn;
        public Vector3 scaleOn = Vector3.one;
        public bool checkClearance;
        public Transform portableVisual;
        public int owner;
        public string detail;
        public AudioClip sound, loop;
        AudioSource loopSource;
        Transform originalParent;
        Vector3 originalPosition;
        Quaternion originalRotation;
        public bool Portable => portableVisual != null;
        public bool seat;
        public Vector3 seatSurface;
        public float seatHeading;
        int seatedActor;

        void ApplySeat()
        {
            var s=VCLSession.Instance;
            if(!seat || !s || seatedActor==owner)return;
            if(seatedActor!=0 && s.Players.TryGetValue(seatedActor,out var leaving))leaving.LeaveSeat();
            seatedActor=owner;
            if(owner!=0 && s.Players.TryGetValue(owner,out var entering))entering.TakeSeat(this);
        }

        public void UpdateCarry()
        {
            if (!portableVisual) return;
            if (!originalParent)
            {
                originalParent=portableVisual.parent;
                originalPosition=portableVisual.localPosition;
                originalRotation=portableVisual.localRotation;
            }
            var session=VCLSession.Instance;
            if (owner!=0 && session && session.Players.TryGetValue(owner,out var actor))
            {
                var hand=actor.local && !actor.thirdPerson ? actor.view.transform : actor.visual;
                portableVisual.SetParent(hand,false);
                portableVisual.localPosition=hand==actor.visual?new Vector3(.22f,.86f,.12f):new Vector3(.18f,-.19f,.38f);
                portableVisual.localRotation=Quaternion.Euler(0,0,-8);
            }
            else
            {
                portableVisual.SetParent(originalParent,false);
                portableVisual.localPosition=originalPosition; portableVisual.localRotation=originalRotation;
            }
        }
        public bool pulse;
        public float seconds = .44f;
        [Min(0)] public float holdSeconds;
        public Light linkedLight;
        public GameObject indicator;
        public Renderer illuminatedSurface;
        public Material litMaterial;
        public string onMessage, offMessage;
        Vector3 origin,scale;
        Quaternion rotation;
        Material surface;
        bool initialized;
        float amount;
        Coroutine running;
        public bool Moving => running != null;

        void Initialize()
        {
            if (initialized) return;
            origin=transform.localPosition; rotation=transform.localRotation; scale=transform.localScale;
            if (illuminatedSurface) surface=illuminatedSurface.sharedMaterial;
            initialized=true;
        }
        public void Apply(bool on,bool animate)
        {
            Initialize();
            UpdateCarry();
            ApplySeat();
            if (pulse && animate && on && VCLSession.Instance.Authoritative) StartCoroutine(ReleaseButton());
            if (animate && sound) AudioSource.PlayClipAtPoint(sound,transform.position,.42f);
            if (loop)
            {
                if (on && !loopSource)
                {
                    loopSource=gameObject.AddComponent<AudioSource>(); loopSource.playOnAwake=false;
                    loopSource.spatialBlend=1; loopSource.minDistance=.65f; loopSource.maxDistance=6;
                    loopSource.clip=loop; loopSource.loop=true; loopSource.volume=.25f;
                }
                if (loopSource) { if (on && !loopSource.isPlaying) loopSource.Play(); else if (!on) loopSource.Stop(); }
            }
            if (running!=null) { StopCoroutine(running); running=null; }
            if (linkedLight) linkedLight.enabled=on;
            if (indicator) indicator.SetActive(on);
            if (illuminatedSurface && litMaterial) illuminatedSurface.sharedMaterial=on?litMaterial:surface;
            float end=on?1:0;
            if (!animate || !isActiveAndEnabled || Mathf.Abs(amount-end)<.001f) Pose(end);
            else running=StartCoroutine(Animate(end));
        }
        IEnumerator ReleaseButton()
        {
            yield return new WaitForSeconds(.8f);
            VCLSession.Instance.FinishPulse(GetComponent<VCLInteractable>());
        }
        IEnumerator Animate(float end)
        {
            float start=amount;
            for(float t=0;t<1;t+=Time.deltaTime/Mathf.Max(.04f,seconds*Mathf.Abs(end-start)))
            {
                Pose(Mathf.Lerp(start,end,Mathf.SmoothStep(0,1,t)));yield return null;
            }
            Pose(end);running=null;
        }
        void Pose(float t)
        {
            amount=t;
            transform.localPosition=origin+rotation*(travel*t);
            transform.localRotation=rotation*Quaternion.Slerp(Quaternion.identity,Quaternion.Euler(turn),t);
            transform.localScale=Vector3.Scale(scale,Vector3.Lerp(Vector3.one,scaleOn,t));
        }
        public bool Obstructed(bool desired)
        {
            if (Moving) return true;
            if (!checkClearance) return false;
            Initialize();
            float restore=amount;
            var boxes=GetComponentsInChildren<BoxCollider>();
            try
            {
                for(int i=1;i<=14;i++)
                {
                    Pose(Mathf.Lerp(restore,desired?1:0,i/14f));
                    foreach(var player in VCLSession.Instance.Players.Values)
                    {
                        var cc=player.GetComponent<CharacterController>();
                        foreach(var box in boxes)
                        {
                            Vector3 delta; float depth;
                            if (Physics.ComputePenetration(box,box.transform.position,box.transform.rotation,
                                cc,cc.transform.position,cc.transform.rotation,out delta,out depth) && depth>.005f) return true;
                        }
                    }
                }
                return false;
            }
            finally {Pose(restore);}
        }
    }
}
