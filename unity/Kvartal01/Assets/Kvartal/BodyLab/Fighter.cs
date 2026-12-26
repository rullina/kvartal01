using System;
using UnityEngine;
using Kvartal.DemoCompare.ActorView;

namespace Kvartal.BodyLab
{
    // One controller for all three solvers. Only impulses change the live pose.
    sealed class Fighter : IDisposable
    {
        public readonly Rig Body;
        public readonly float Kg;
        readonly ArsaModelView skin;
        readonly Vector3[] rest, previous, velocity;
        Vector3 home, startCenter;
        Trial trial;
        int age, hitAge=-1;
        bool relaxed;
        bool Wounded => trial==Trial.Leg || trial==Trial.Arm || trial==Trial.Torso;
        public bool Hit => hitAge>=0;
        public float Transfer {get; private set;}
        public float SpeedZ {get; private set;}
        public Vector3 At(int slot) => Body.At(slot);
        public float Height => At(0).y-Course.Ground(At(0));
        public Fighter(Engine engine,Transform parent,GameObject model,Vector3 start,float kg,bool armor)
        {
            home=start;
            Body=engine switch {
                Engine.ARSA=>new ArsaRig(start,kg),
                Engine.Open=>new OpenRig(start,kg),
                _=>new PhysXRig(parent,start,kg)
            };
            try
            {
                int count=Body.Pose.Length;
                rest=new Vector3[count]; previous=new Vector3[count]; velocity=new Vector3[count];
                for(int i=0;i<count;i++)
                {
                    Kg+=Body.Mass[i];
                    previous[i]=Body.Pose[i].Position;
                    rest[i]=previous[i]-start;
                    if(engine!=Engine.Open) rest[i].y-=.05f;
                }
                if(!(Mathf.Abs(Kg-kg)<.5f)) throw new InvalidOperationException($"Mass {Kg} expected {kg}");
                skin=new ArsaModelView(model,parent,engine==Engine.Open?PoseSource.Open:PoseSource.Arsa,Body.Pose,start,armor);
                startCenter=Body.Center();
            }
            catch { Body.Dispose(); throw; }
        }
        public void Present() => skin.Present(Body.Pose);
        void Push(int slot,Vector3 j) => Body.Impulse(Body.Id[slot],j);
        void Passive()
        {
            Body.Balance(false);
            relaxed=true;
        }
        public void Fire(Trial action)
        {
            trial=action; age=0;
            if(Wounded) Body.Balance(false);
            switch(action)
            {
                case Trial.Light: Push(2,Vector3.back*9); break;
                case Trial.Heavy: case Trial.Wall: case Trial.Stairs:
                    Passive();
                    Push(2,Vector3.back*108); Push(0,Vector3.back*52);
                    break;
                case Trial.Leg:
                    Push(11,new Vector3(1,-3,-12)); Push(12,Vector3.forward*3);
                    break;
                case Trial.Arm: Push(5,new Vector3(-4,0,-8)); break;
                case Trial.Torso: Push(2,new Vector3(4,0,-48)); break;
            }
        }
        public void Drive(float z,float speed)
        {
            float nose=z-Course.Nose;
            if(age==100 && Wounded) Body.Balance(true);
            var hip=At(0);
            if(!Hit && speed>0 && Mathf.Abs(hip.x)<.94f && nose>=hip.z-.45f &&
                nose-speed*Course.Dt<=Mathf.Max(hip.z,At(12).z)+.19f)
            {
                Passive();
                float incident=Mathf.Max(0,speed+SpeedZ);
                hitAge=0;
                // Low bumper takes the shins first. Support the pelvis above the lip.
                float j=incident*Kg;
                Push(12,Vector3.back*(.046f*j)); Push(15,Vector3.back*(.046f*j));
                Push(0,new Vector3(0,.085f,-.044f)*j);
                Push(1,Vector3.up*(.045f*j));
            }
            if(Hit && hitAge<42 && hip.z>nose-.42f && hip.z<z+.5f && hip.y<1.28f)
            {
                float lift=Mathf.Clamp((1.28f-hip.y)*140-velocity[0].y*12,0,55)*Kg*Course.Dt;
                Push(0,Vector3.up*(lift*.46f));
                Push(11,Vector3.up*(lift*.27f)); Push(14,Vector3.up*(lift*.27f));
            }
            if(relaxed)
            {
                if((Hit?hitAge:age)<204 || (Mathf.Abs(hip.x)<1.2f && Mathf.Abs(hip.z-z)<2.25f)) return;
                home=Course.Stand(hip,z);
                relaxed=false;
                Body.Balance(true);
                age=0; trial=Trial.Floor;
            }

            // Bounded virtual muscle impulses. Drive the whole arm so the hand can reach a bent leg.
            float bend=Mathf.Sin(Mathf.PI*Mathf.Min(1,age/120f));
            bool leg=trial==Trial.Leg;
            for(int i=0;i<rest.Length;i++)
            {
                var goal=home+rest[i];
                if(leg)
                {
                    if(i==Body.Id[11]) goal+=new Vector3(0,-.15f,.29f)*bend;
                    if(i==Body.Id[12]) goal+=new Vector3(0,.14f,.08f)*bend;
                    if(i==Body.Id[13]) goal+=new Vector3(0,.27f,-.35f)*bend;
                    if(i==Body.Id[5]) goal+=new Vector3(.02f,-.27f,.15f)*bend;
                    if(i==Body.Id[6]) goal=Vector3.Lerp(goal,At(11)+new Vector3(-.12f,.09f,.04f),bend);
                    if(i==Body.Id[7])
                    {
                        // PhysX hand and thigh boxes stop at contact. Keep native targets on the skin.
                        var offset=Body is PhysXRig?new Vector3(.035f,0,-.015f):new Vector3(-.02f,-.04f,.01f);
                        goal=Vector3.Lerp(goal,At(11)+offset,bend);
                    }
                    if(i==Body.Id[2] || i==Body.Id[4]) goal+=new Vector3(-.07f,-.4f,.42f)*bend;
                    if(i==0) goal+=new Vector3(.06f,-.32f,-.17f)*bend;
                }
                if(trial==Trial.Arm && i==Body.Id[6]) goal+=new Vector3(-.17f,.24f,.2f)*bend;
                if(trial==Trial.Torso && i==Body.Id[10]) goal=Vector3.Lerp(goal,At(2)+Vector3.forward*.14f,bend);
                float drive=leg?1+2*bend:1;
                if(leg && (i==Body.Id[7] || i==Body.Id[6])) drive+=(Body is PhysXRig?11:7)*bend;
                var a=(goal-Body.Pose[i].Position)*(175*drive)-velocity[i]*(23*Mathf.Sqrt(drive));
                if(Body is PhysXRig || Height<.76f) a.y+=9.81f;
                Body.Impulse(i,Vector3.ClampMagnitude(a,leg?230:58)*(Body.Mass[i]*Course.Dt));
            }
        }

        // Open LEAD banks 1/120 s pairs. Measure all velocities over the same pair.
        public void Step(int tick,float z,float speed)
        {
            Body.Step(z,speed);
            if((tick&1)==1)
            {
                for(int i=0;i<rest.Length;i++)
                {
                    var p=Body.Pose[i].Position;
                    if(!float.IsFinite(p.sqrMagnitude)) throw new InvalidOperationException("Non-finite pose");
                    velocity[i]=(p-previous[i])*60;
                    previous[i]=p;
                }
                var center=Body.Center();
                float v=(center.z-startCenter.z)*60;
                if(Hit && hitAge<90 && Mathf.Abs(z-center.z)<2.5f)
                    Transfer+=Kg*(SpeedZ-v);
                SpeedZ=v;
                startCenter=center;
            }
            if(Hit) hitAge++;
            age++;
        }
        public void Dispose() => Body.Dispose();
    }
}
