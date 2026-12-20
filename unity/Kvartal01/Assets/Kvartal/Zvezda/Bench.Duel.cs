using System;
using UnityEngine;

namespace Kvartal.I13
{
    public partial class Bench
    {
        static float Extend(int age)=>age<0||age>=26?0:Mathf.Clamp01(Mathf.Min(age/10f,(26-age)/16f));
        static float DistanceToSweep(Vector3 p,Vector3 from,Vector3 to){
            var d=to-from;return (p-from-d*Mathf.Clamp01(Vector3.Dot(p-from,d)/Mathf.Max(.000001f,d.sqrMagnitude))).magnitude;
        }
        void Duel(Cmd cmd){
            var dif=Flat(player.position-rig.Pos[0]);float dist=dif.magnitude;
            bool upright=rig.Pos[0].y>.7f && body.Support;
            bool defend=auto&&!exchange?(trial==2||trial==3)&&frame<49:frame%174>90 && frame%174<137;
            if(upright && dist>.855f && frame-npcStart>27 && (!auto||trial!=1))
                origin+=dif.normalized*Mathf.Min(dist-.85f,dt*1.15f);
            guard=Mathf.MoveTowards(guard,upright&&defend?1:0,dt*9);
            if(upright&&!defend && frame-lastAttack>62 && (((!auto||exchange) && dist<.94f)||(auto&&trial==3&&frame>50))){
                npcStart=lastAttack=frame;if(answer<0)answer=frame;
            }
            attack=upright?Extend(frame-npcStart):0;
            if(cmd.fire && !cmd.hold && frame-playerStart>=27){
                playerStart=frame;serial++;if(action<0)action=frame;
            }
            int age=frame-playerStart;
            glove.localPosition=Vector3.Lerp(cmd.hold?new Vector3(-.12f,-.04f,.25f):new Vector3(-.18f,-.16f,.34f),
                new Vector3(0,-.02f,.86f),Extend(age));
            guardHand.localPosition=cmd.hold?new Vector3(.125f,-.04f,.25f):new Vector3(.18f,-.16f,.34f);
            if(age>0 && age<=10){
                Physics.SyncTransforms();var d=glove.position-lastFist;
                if(Physics.SphereCast(lastFist,.075f,d.normalized,out var hit,d.magnitude,1<<9,QueryTriggerInteraction.Collide)){
                    int i=hit.collider.GetComponent<Segment>().slot;
                    bool block=guard>.5f && (i==15||i==16||i==19||i==20);
                    if(block)blocked=true;
                    Mark(serial,i,view.transform.forward*(block?3:11),block?0:12);
                }
            }
            lastFist=glove.position;
        }
        void DuelReply(Cmd cmd){
            if(frame-npcStart<=12 && frame>npcStart){
                var head=view.transform.position;
                var point=cmd.hold?head+view.transform.forward*.215f:head;
                if(DistanceToSweep(point,lastNpc,rig.Pos[16])<.235f && gate.Accept(-npcStart-1,true)){
                    received++;trace+=(cmd.hold?" parry@":" reply@")+frame;
                    if(!cmd.hold)pitch-=2;
                }
            }
            lastNpc=rig.Pos[16];
        }
    }
}
