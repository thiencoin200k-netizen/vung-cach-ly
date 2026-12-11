using System;
using System.Linq;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace VungCachLy
{
    public sealed partial class VCLVerification
    {
        bool TryUse(VCLPlayer p,VCLInteractable target)
        {
            var boxes=target.GetComponentsInChildren<Collider>().OrderByDescending(b=>b.bounds.size.sqrMagnitude);
            foreach(var b in boxes)
            {
                Vector3 point=b.bounds.center;
                for(int ring=0;ring<3;ring++)
                for(int i=0;i<24;i++)
                {
                    float angle=i*Mathf.PI/12;
                    var pos=new Vector3(point.x+Mathf.Cos(angle)*(.55f+ring*.52f),16.46f,point.z+Mathf.Sin(angle)*(.55f+ring*.52f));
                    if(pos.x>1.14f||pos.x< -6.45f||pos.z<16.17f||pos.z>23.83f)continue;
                    if(Physics.CheckCapsule(pos+Vector3.up*.24f,pos+Vector3.up*1.48f,.21f,1,QueryTriggerInteraction.Ignore))continue;
                    p.Teleport(pos);
                    if(!session.CanReach(p,target,point))continue;
                    // Exercise the same target ray used by the camera before asking the host to act.
                    var eye=pos+Vector3.up*1.61f;
                    if(!Physics.Raycast(eye,(point-eye).normalized,out var hit,session.interactionReach,session.interactionLayers,QueryTriggerInteraction.Collide)
                        || hit.collider.GetComponentInParent<VCLInteractable>()!=target)continue;
                    if(session.Interact(1,target.interactionId,hit.point))return true;
                }
            }
            return false;
        }
        IEnumerator Household()
        {
            if(!session.Playing) session.Solo();
            session.SetPause(false);
            var actor=session.Players[1];
            var log=new List<string>{"id\tinitial_prompt\tuse\tchanged\treverse_prompt\treverse\trestored\tout_of_reach_blocked"};
            foreach(var item in session.Interactions.Values.Where(t=>t.household).OrderBy(t=>t.interactionId))
            {
                if(item.interactionId=="Milk"){session.Interactions["Fridge"].SetState(true,false);Physics.SyncTransforms();}
                var start=item.state;string prompt=item.Prompt();
                bool use=TryUse(actor,item);
                // The sample is independent of VSync. Capture the real animated end state.
                yield return new WaitForSeconds(item.household.seconds+.10f);
                bool changed=item.state!=start&&!item.household.Moving;
                if(item.household.Portable)changed &= item.household.owner==1 && item.household.portableVisual.IsChildOf(actor.view.transform);
                if(item.household.linkedLight)changed &= item.household.linkedLight.enabled==item.state;
                string second=item.Prompt();
                bool undo;
                if(item.household.pulse)
                {
                    yield return new WaitForSeconds(.9f);
                    undo=!item.state;
                }
                else if(item.household.seat)
                {
                    changed &= actor.Seat==item.household;
                    undo=use && session.Interact(1,item.interactionId,item.transform.position);
                }
                else undo=use && TryUse(actor,item);
                yield return new WaitForSeconds(item.household.seconds+.10f);
                bool restored=item.state==start && !item.household.Moving && item.household.owner==0;
                actor.Teleport(new Vector3(-7.75f,16.5f,3));
                bool far=!session.Interact(1,item.interactionId,item.transform.position);
                bool passed=use && changed && undo && restored && far && second!=prompt;
                log.Add(string.Join("\t",new[]{item.interactionId,prompt,use.ToString(),changed.ToString(),second,undo.ToString(),restored.ToString(),far.ToString()}));
                Check(passed,"household "+item.interactionId);
                if(item.interactionId=="Milk"){session.Interactions["Fridge"].SetState(false,false);Physics.SyncTransforms();}
            }
            var dir=Path.Combine(Application.dataPath,"../Captures/Home0603/Household");
            Directory.CreateDirectory(dir); File.WriteAllLines(Path.Combine(dir,"PlayMode-matrix.tsv"),log);
            Finish();
        }
    }
}
