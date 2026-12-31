#if KVARTAL_ONE_MAP
using System;
using UnityEngine;
using Random=System.Random;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.Game
{
    // One independent stream per actor, in the room's armored-first numbering.
    internal sealed class ArenaResponse
    {
        const float Dt=1f/60;
        readonly Random random;
        readonly bool arsa, armored;
        readonly float mass;
        int target=-1, hand=-1;
        float reach, brace;
        Vector3 toward;
        NativeSnapshot previous,latest;
        internal bool GroupBalance { get; private set; }

        internal void Observe(NativeSnapshot frame)
        {
            if (latest!=null && latest.Tick+1==frame.Tick) previous=latest;
            latest=frame;
        }
        internal bool Bracing => brace>0;
        internal bool Active => Bracing || target>=0;
        internal int Hand => target<0 ? -1 : hand;
        internal int Target => target;

        internal static int Number(bool civilian,int withinSuit,int armoredCount) =>
            withinSuit + (civilian ? armoredCount : 0);

        internal static float Delay(int number,bool arsa) =>
            (number*5+(arsa ? 0 : 2))%7*.065f;

        internal static bool ResetRequired(bool requestedArsa,bool actorArsa,bool broken,bool down,float hip,
            bool pinned,bool grabbed) =>
            requestedArsa==actorArsa && !pinned && !grabbed && (broken || down || hip<.55f);

        internal ArenaResponse(bool arsa,bool armored,float mass,int number)
        {
            this.arsa=arsa;
            this.armored=armored;
            this.mass=mass;
            random=new Random(4703+number*1051+(arsa ? 0 : 71));
        }

        // Decide before debiting HP. Damage and the decision to flinch are independent.
        internal bool Wound(HitKind part,bool protectedHit,float damage,float health)
        {
            if (protectedHit || damage<=0) return false;
            if (part==HitKind.Head || damage>=28) return true;
            float chance=(armored ? .25f : .53f)+.012f*damage;
            if (part==HitKind.Leg) chance+=.16f;
            if (health<55) chance+=.16f;
            return random.NextDouble()<Math.Min(.95f,chance);
        }

        internal void Begin(int part,bool wound,bool gun,bool upright,Vec3 direction,bool group)
        {
            // The range owns balance for both weapons. Only gunfire starts a brace.
            GroupBalance=group;
            if (!GroupBalance || !gun) brace=0;
            if (GroupBalance && gun && armored && upright)
            {
                toward=Unit(new Vector3(-direction.X,0,-direction.Z));
                brace=.45f+.18f*(float)random.NextDouble();
            }
            if (!wound) return;
            target=-1;
            bool lower=part==2 || part==3 || part==5 || part==6;
            if (arsa || !upright || (!lower && part<13)) return;
            target=part;
            hand=lower ? (part<4 ? 16 : 20) : (part<=16 ? 20 : 16);
            reach=.38f+.20f*(float)random.NextDouble();
        }

        internal void Cancel()
        {
            target=-1;
            brace=0;
            GroupBalance=false;
            previous=latest=null;
        }

        static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v,Vector3.up);
        static Vector3 Unit(Vector3 v) => v.normalized;
        static Vector3 Limit(Vector3 v,float max) => Vector3.ClampMagnitude(v,max);
        static Vec3 Native(Vector3 v) => new Vec3(v.x,v.y,v.z);
        static Vec3 Position(NativeSnapshot pose,int i)
        {
            if (pose.Parts[i].PartId==i) return pose.Parts[i].Position;
            foreach (var part in pose.Parts) if (part.PartId==i) return part.Position;
            throw new InvalidOperationException("Incomplete actor frame");
        }

        static Vector3 At(NativeSnapshot pose,int i)
        {
            var p=Position(pose,i);
            return new Vector3(p.X,p.Y,p.Z);
        }

        // All positions and impulses are in the native actor's local frame.
        internal void Step(NativeSnapshot pose,ISandboxBody body,Vec3 forward,bool handAllowed,bool braceAllowed)
        {
            int left=arsa ? 13 : 3, right=left+3, chest=arsa ? 2 : 10;
            Vector3 P(int id) => At(pose,id);
            Vector3 V(int id) => previous!=null && previous.Tick+1==pose.Tick
                ? (P(id)-At(previous,id))*60 : Vector3.zero;
            void Apply(int id,Vector3 force)
            {
                if (force.sqrMagnitude<.0001f) return;
                var result=body.Assist(id,Position(pose,id),Native(Limit(force,30)));
                if (!result.Ok) throw new InvalidOperationException(result.Reason);
            }

            if (!Active || body.Down || P(0).y<=.69f || Math.Min(P(left).y,P(right).y)>=.22f)
            {
                Cancel();
                return;
            }
            if (!braceAllowed) brace=0;
            if (Bracing)
            {
                brace-=Dt;
                float weight=Mathf.Clamp(brace*8,0,1);
                var feet=(P(left)+P(right))*.5f;
                var support=Flat(feet+toward*.07f-P(0));
                Apply(0,(support*19-Flat(V(0))*3.1f)*(mass*Dt*weight));
                var stance=Flat(P(right)-P(left));
                var spread=Unit(stance)*Mathf.Clamp((.32f-stance.magnitude)*5,0,1)*weight;
                Apply(left,-spread);
                Apply(right,spread);
                float crouch=Mathf.Clamp((P(0).y-feet.y-.73f)*12,0,1.5f);
                Apply(chest,(Flat(P(0)+toward*.12f-P(chest))*12-Vector3.up*crouch)*(mass*Dt*weight));
            }
            if (target>=0)
            {
                reach-=Dt;
                if (!handAllowed || reach<=0) target=-1;
                else
                {
                    var shoulder=P(hand-2);
                    var elbow=P(hand-1);
                    var goal=P(target)+new Vector3(forward.X,forward.Y,forward.Z)*.1f;
                    float length=Vector3.Distance(shoulder,elbow)+Vector3.Distance(elbow,P(hand));
                    if (Vector3.Distance(shoulder,goal)>length+.045f) target=-1;
                    else
                    {
                        var force=Limit((goal-P(hand))*36+(V(target)-V(hand))*4,53);
                        Apply(hand,force*(Dt*Mathf.Clamp(reach*5,0,1)));
                    }
                }
            }
            previous=Active ? pose : null;
        }
    }
}
#endif
