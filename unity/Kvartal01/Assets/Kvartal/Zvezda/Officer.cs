using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Kvartal.Contracts;
namespace Kvartal.I13
{
    public sealed class Segment : MonoBehaviour, IBulletTarget
    {
        public int slot;
        public Action<int,BulletHitInfo> onHit;
        public bool BulletHit(BulletHitInfo hit){
            hit.Zone=Officer.Zone(slot);hit.IsTarget=true;
            onHit(slot,hit);return true;
        }
    }
    public sealed class Officer
    {
        // D2 has three spine bones. The second gets the mean of Spine1 and Spine2.
        public static readonly string[] Slots={"Pelvis","L Thigh","L Calf","L Foot","R Thigh","R Calf","R Foot",
            "Spine","Spine1","Spine1","Spine2","Neck","Head","L Clavicle","L UpperArm","L Forearm","L Hand",
            "R Clavicle","R UpperArm","R Forearm","R Hand"};
        public static string Zone(int i)=> i==0 || (i>=7 && i<=10)?"torso":i<7?"leg":i<13?"head":"arm";
        public readonly Transform Root;
        public readonly Transform[] Bone;
        readonly Quaternion[] rest,zero;
        readonly Vector3[] local;
        public readonly SphereCollider[] targets=new SphereCollider[21];
        public Vector3[] Pos=new Vector3[21];
        public Officer(Transform root,NativeBody body,Action<int,BulletHitInfo> shot){
            Root=root;
            var all=root.GetComponentsInChildren<Transform>(true);
            Bone=Slots.Select(s=>all.First(t=>t.name=="Bip01 "+s)).ToArray();
            rest=Bone.Select(t=>Quaternion.Euler(0,180,0)*t.rotation).ToArray();
            local=Bone.Select(t=>t.localPosition).ToArray();
            zero=body.Q.ToArray();
            for(int i=0;i<21;i++){
                var obj=new GameObject(Slots[i]){layer=9};obj.transform.SetParent(root,false);
                var seg=obj.AddComponent<Segment>();seg.slot=i;seg.onHit=shot;
                var c=targets[i]=obj.AddComponent<SphereCollider>();c.isTrigger=true;
                c.radius=i==0?.16f:i==12?.122f:i==11?.072f:i<7?(i==1||i==4?.123f:.107f):i<=10?.161f:i==13||i==17?.085f:.088f;
            }
        }
        public void Apply(NativeBody body,Vector3 offset,float guard,float attack,bool nativeArms=false){
            for(int i=0;i<21;i++){
                Bone[i].localPosition=local[i];
                Pos[i]=offset+body.P[i];
            }
            Bone[0].position=Pos[0];
            // Read world rotations in hierarchy order. Preserve lengths even on very fast impacts.
            foreach(int i in order){
                Quaternion delta=body.Q[i]*Quaternion.Inverse(zero[i]);
                if(i==8)delta=Quaternion.Slerp(delta,body.Q[9]*Quaternion.Inverse(zero[9]),.5f);
                Bone[i].rotation=delta*rest[i];
            }
            Aim(0,7,Pos[7]-Pos[0]);Aim(7,8,Pos[8]-Pos[7]);Aim(8,10,Pos[10]-Pos[8]);Aim(10,11,Pos[11]-Pos[10]);
            Aim(11,12,Pos[12]-Pos[11]);
            for(int i=1;i<5;i+=3){
                Aim(i,i+1,Pos[i+1]-Bone[i].position);
                Aim(i+1,i+2,Pos[i+2]-Bone[i+1].position);
            }
            // Preserve the SDK hand and forearm rotations in the simultaneous courtyard.
            if(!nativeArms) for(int i=13;i<=17;i+=4){
                float sign=i==13?1:-1;
                Aim(i,i+1,Pos[i]-Bone[i].position+Vector3.right*sign*.09f);
                Vector3 hand=Vector3.Lerp(Pos[i+3],Pos[12]+new Vector3(sign*.062f,0,-.19f),guard);
                if(i==13)hand=Vector3.Lerp(hand,Pos[12]+new Vector3(.03f,-.02f,-.78f),attack);
                Vector3 to=hand-Bone[i+1].position;
                Vector3 pole=Vector3.ProjectOnPlane(new Vector3(sign*.26f,-1,.2f),to).normalized;
                float reach=Mathf.Clamp(to.magnitude,.05f,.559f);
                float along=(reach*reach+.29f*.29f-.27f*.27f)/(2*reach);
                var elbow=to.normalized*along+pole*Mathf.Sqrt(Mathf.Max(0,.29f*.29f-along*along));
                Aim(i+1,i+2,elbow);Aim(i+2,i+3,hand-Bone[i+2].position);
                Bone[i+3].rotation=Bone[i+2].rotation*Quaternion.Inverse(rest[i+2])*rest[i+3];
                Pos[i+1]=(Bone[i+1].position+Bone[i+2].position)*.5f;
                Pos[i+2]=(Bone[i+2].position+Bone[i+3].position)*.5f;
                Pos[i+3]=Bone[i+3].position;
            }
            Pos[12]=Bone[12].position+Bone[12].rotation*Quaternion.Inverse(rest[12])*Vector3.up*.088f;
            for(int i=0;i<21;i++)targets[i].transform.position=Pos[i];
        }
        static readonly int[] order={0,7,8,10,11,12,1,2,3,4,5,6,13,14,15,16,17,18,19,20};
        void Aim(int a,int b,Vector3 dir){
            if(dir.sqrMagnitude>.000001f)Bone[a].rotation=Quaternion.FromToRotation(Bone[b].position-Bone[a].position,dir)*Bone[a].rotation;
        }
    }
}
