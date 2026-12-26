using Kvartal.DemoCompare.ActorView;
using UnityEngine;

namespace Kvartal.BodyLab
{
    sealed class PhysXRig : Rig
    {
        // Same 17 part bind as the shared skin. PhysX runs independently of both plugins.
        static readonly Vector3[] Bind = {
            new(0,.99f,0),new(0,1.17f,0),new(0,1.39f,0),new(0,1.565f,0),new(0,1.72f,0),
            new(-.215f,1.33f,0),new(-.215f,1.05f,0),new(-.215f,.845f,0),
            new(.215f,1.33f,0),new(.215f,1.05f,0),new(.215f,.845f,0),
            new(-.095f,.76f,0),new(-.095f,.335f,0),new(-.095f,.085f,.055f),
            new(.095f,.76f,0),new(.095f,.335f,0),new(.095f,.085f,.055f)
        };
        static readonly int[] Parent = {-1,0,1,2,3,2,5,6,2,8,9,0,11,12,0,14,15};
        static readonly float[] Kg = {11,11,16.5f,1.5f,5,2.1f,1.3f,.45f,2.1f,1.3f,.45f,7.2f,3.6f,1.1f,7.2f,3.6f,1.1f};
        readonly Rigidbody[] parts = new Rigidbody[17];
        readonly ConfigurableJoint[] joints = new ConfigurableJoint[17];

        public PhysXRig(Transform root,Vector3 start,float kg)
        {
            float total=0;
            foreach(var m in Kg) total+=m;
            for(int i=0;i<17;i++)
            {
                var obj=new GameObject("Part "+i);
                obj.transform.SetParent(root,false);
                obj.transform.position=start+Bind[i];
                var b=parts[i]=obj.AddComponent<Rigidbody>();
                b.mass=Mass[i]=kg*Kg[i]/total;
                b.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                b.solverIterations=12;
                b.solverVelocityIterations=4;
                b.angularDamping=1.5f;
                var box=obj.AddComponent<BoxCollider>();
                box.size=i switch {
                    0=>new(.27f,.17f,.19f),1=>new(.2f,.19f,.18f),2=>new(.33f,.24f,.2f),
                    3=>new(.09f,.09f,.09f),4=>new(.19f,.22f,.2f),
                    5 or 8=>new(.09f,.28f,.09f),6 or 9=>new(.08f,.245f,.08f),
                    7 or 10=>new(.055f,.14f,.09f),11 or 14=>new(.14f,.42f,.14f),
                    12 or 15=>new(.11f,.4f,.11f),_=>new(.12f,.08f,.23f)
                };
                if(i==0) continue;
                var j=joints[i]=obj.AddComponent<ConfigurableJoint>();
                j.autoConfigureConnectedAnchor=false;
                j.connectedBody=parts[Parent[i]];
                Vector3 pivot=(Bind[i]+Bind[Parent[i]])*.5f;
                if(i==5 || i==8) pivot=new Vector3(Bind[i].x,1.46f,0);
                if(i==11 || i==14) pivot=new Vector3(Bind[i].x,.96f,0);
                if(i==13 || i==16) pivot=new Vector3(Bind[i].x,.13f,0);
                j.anchor=pivot-Bind[i];
                j.connectedAnchor=pivot-Bind[Parent[i]];
                j.xMotion=j.yMotion=j.zMotion=ConfigurableJointMotion.Locked;
                j.angularXMotion=j.angularYMotion=j.angularZMotion=ConfigurableJointMotion.Limited;
                bool knee=i==12 || i==15;
                float angle=i<=4 ? 32 : 85;
                j.lowAngularXLimit=new SoftJointLimit{limit=knee?-125:-angle};
                j.highAngularXLimit=new SoftJointLimit{limit=knee?5:angle};
                j.angularYLimit=j.angularZLimit=new SoftJointLimit{limit=knee?8:angle*.65f};
                j.rotationDriveMode=RotationDriveMode.Slerp;
            }
            Balance(true);
            Step(0,0);
        }
        public override void Balance(bool on)
        {
            for(int i=1;i<17;i++) joints[i].slerpDrive=new JointDrive {
                positionSpring=on?110:3,positionDamper=on?10:1,maximumForce=on?100:10
            };
        }
        public override void Impulse(int part,Vector3 j) => parts[part].AddForce(j,ForceMode.Impulse);
        public override void Step(float z,float speed)
        {
            for(int i=0;i<17;i++) Pose[i]=new PartPose(i,parts[i].position,parts[i].rotation);
        }
    }
}
