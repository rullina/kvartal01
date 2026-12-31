using UnityEngine;

namespace Kvartal.Game.PredatorArt
{
    internal sealed class CanineRig
    {
        internal readonly bool Wolf;
        internal readonly float Height, Length;
        internal readonly (string Name, int Parent, Vector3 BindPoint)[] Joints =
            new (string, int, Vector3)[25];

        // Model space is metres. Shorten the dog's face beyond the stop.
        internal Vector3 Point(float x,float y,float z) =>
            new Vector3(x,y*Height,z*Length-(Wolf ? 0 : .21f*Mathf.Max(0,z-.62f)));

        internal Vector3 Offset(int i) => i==0 ? Joints[i].BindPoint :
            Joints[i].BindPoint - Joints[Joints[i].Parent].BindPoint;

        internal CanineRig(bool wolf)
        {
            Wolf = wolf;
            Height = wolf ? 1 : .82f;
            Length = wolf ? 1 : .86f;
            Joints[0] = ("Body",0,Point(0,.59f,0));
            Joints[1] = ("Chest",0,Point(0,.60f,.26f));
            Joints[2] = ("Hips",0,Point(0,.59f,-.30f));
            Joints[3] = ("Head",0,Point(0,.78f,.54f));
            Joints[4] = ("Mandible",3,Point(0,.746f,.591f));
            Joints[5] = ("Ear L",3,Point(-.071f,.861f,.536f));
            Joints[6] = ("Ear R",3,Point(.071f,.861f,.536f));
            Joints[7] = ("Tail",2,Point(0,.68f,-.436f));
            Joints[8] = ("Brush",7,Point(0,wolf ? .51f : .64f,-.648f));
            for (int i=0;i<4;i++)
            {
                int j = 9+i*4;
                bool fore = i<2;
                string side = (i%2==0 ? " L" : " R") + (fore ? " front" : " rear");
                float x = (i%2==0 ? -1 : 1) * (fore ? .10f : .092f);
                Joints[j] = (fore ? "Shoulder"+side : "Hip"+side,0,
                    fore ? Point(x,.608f,.29f) : Point(x,.59f,-.30f));
                Joints[j+1] = (fore ? "Elbow"+side : "Stifle"+side,0,
                    fore ? Point(x,.374f,.166f) : Point(x,.36f,-.18f));
                Joints[j+2] = (fore ? "Carpus"+side : "Hock"+side,0,
                    fore ? Point(x,.119f,.29f) : Point(x,.19f,-.416f));
                Joints[j+3] = ("Paw"+side,0,
                    fore ? Point(x,.046f,.312f) : Point(x,.046f,-.392f));
            }
        }

        // Four beats at a walk, diagonal pairs at a trot, staggered pairs at a bound.
        internal void Leg(Transform[] bones,int i,float phase,float move,float run,
            float dy,float dz,float bite,float fall,float tilt,float walk)
        {
            bool fore = i<2, left = i%2==0;
            int j = 9+i*4;
            float offset = left ? 0 : Mathf.Lerp(.5f,.14f,run);
            if (!fore) offset += Mathf.Lerp(.5f,.25f,walk);
            float t = Mathf.Repeat(phase+offset,1);
            float stance = Mathf.Lerp(.56f,.32f,run);
            float swing = Mathf.Clamp01((t-stance)/(1-stance));
            float step = t<stance ? .5f-t/stance : Mathf.SmoothStep(-.5f,.5f,swing);
            float lift = Mathf.Sin(swing*Mathf.PI)*move;
            float reach = step * Mathf.Lerp(.47f,.61f,run)*move;
            float fold = (fore ? .11f : -.12f) * (left ? 1 : .5f);
            Vector3 a = Offset(j), b = Offset(j+1), c = Offset(j+2), d = Offset(j+3);
            Vector3 shoulder = a + Point(0,0,reach*.24f);
            float bank = d.x * Mathf.Sin(tilt*Mathf.Deg2Rad) / Height;
            Vector3 paw = d + Point(0,lift*(.09f+.06f*run)-dy-bank+(fore ? .11f*bite : 0)
                +fall*(left ? .09f : .16f), reach-dz+fold*fall+(fore ? .16f*bite : 0));
            // Rotate the pastern during toe-off. Place the elbow or stifle on the
            // anatomical side of the line from the shoulder or hip to the wrist.
            float bend = lift*(fore ? 28 : 17) - 35*reach + 23*fall;
            Vector3 heel = paw - Quaternion.Euler(bend,0,0)*(d-c);
            Vector3 line = heel-shoulder;
            float upper = (b-a).magnitude, lower = (c-b).magnitude;
            float distance = Mathf.Clamp(line.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
            Vector3 dir = line.normalized;
            shoulder = heel-dir*distance;
            float along = (upper*upper-lower*lower+distance*distance)/(2*distance);
            float height = Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            Vector3 knee = shoulder+dir*along+new Vector3(0,-dir.z,dir.y)*(fore ? height : -height);
            Set(bones[j],shoulder,b-a,knee-shoulder);
            Set(bones[j+1],knee,c-b,heel-knee);
            Set(bones[j+2],heel,d-c,paw-heel);
            bones[j+3].SetLocalPositionAndRotation(paw,Quaternion.Euler(lift*26+33*fall,0,0));
        }

        static void Set(Transform bone,Vector3 origin,Vector3 rest,Vector3 posed)
        {
            float angle = Mathf.Atan2(rest.y*posed.z-rest.z*posed.y, Vector3.Dot(rest,posed));
            bone.SetLocalPositionAndRotation(origin,Quaternion.Euler(angle*Mathf.Rad2Deg,0,0));
        }
    }
}
