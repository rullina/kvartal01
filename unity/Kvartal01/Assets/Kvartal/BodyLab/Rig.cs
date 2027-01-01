using System;
using Kvartal.DemoCompare.ActorView;
using UnityEngine;

namespace Kvartal.BodyLab
{
    enum Engine { ARSA, Open, PhysX }
    enum Trial { Floor, Stairs, Wall, Car, Leg, Arm, Torso, Light, Heavy }

    static class Course
    {
        public const float Dt = 1f / 120, CarKg = 1210, Nose = 1.8f;
        public static readonly Bounds[] Solid = {
            new(new(0,-.25f,0), new(48,.5f,48)),
            new(new(-5,1.5f,-1.2f), new(5,3,.4f)),
            new(new(5,.09f,-1.8f), new(3,.18f,.6f)),
            new(new(5,.18f,-1.2f), new(3,.36f,.6f)),
            new(new(5,.27f,-.6f), new(3,.54f,.6f)),
            new(new(5,.36f,.6f), new(3,.72f,1.8f))
        };
        // Bumper, bonnet, cabin. The Niva drives along -Z.
        public static readonly Bounds[] Car = {
            new(new(0,.45f,-1.66f),new(1.64f,.38f,.28f)),
            new(new(0,.65f,-1.04f),new(1.58f,.64f,1.22f)),
            new(new(0,.94f,.66f),new(1.57f,1.35f,2.2f)),
            new(new(-.70f,.33f,-1.15f),new(.245f,.66f,.66f)),
            new(new(.70f,.33f,-1.15f),new(.245f,.66f,.66f)),
            new(new(-.70f,.33f,1.05f),new(.245f,.66f,.66f)),
            new(new(.70f,.33f,1.05f),new(.245f,.66f,.66f))
        };
        public static float Ground(Vector3 p)
        {
            float y = 0;
            for (int i=2;i<Solid.Length;i++)
            {
                var b = Solid[i];
                if (Mathf.Abs(p.x-b.center.x)<=b.extents.x && Mathf.Abs(p.z-b.center.z)<=b.extents.z)
                    y = Mathf.Max(y,b.max.y);
            }
            return y;
        }
        public static Vector3 Stand(Vector3 p, float car)
        {
            p.y = 0;
            var wall = Solid[1];
            if (Mathf.Abs(p.x-wall.center.x)<wall.extents.x+.5f && Mathf.Abs(p.z-wall.center.z)<.83f)
                p.z = p.z >= wall.center.z ? wall.max.z+.63f : wall.min.z-.63f;
            if (Mathf.Abs(p.x)<1.3f && Mathf.Abs(p.z-car)<2.35f) p.x = p.x < 0 ? -1.4f : 1.4f;
            if (Mathf.Abs(p.x-5)<1.9f && p.z > -2.35f && p.z < 1.8f)
            {
                p.x = Mathf.Clamp(p.x,4,6);
                p.z = Mathf.Clamp(Mathf.Round(p.z/.6f)*.6f,-2.4f,1.8f);
            }
            p.y = Ground(p);
            return p;
        }
    }

    abstract class Rig : IDisposable
    {
        public readonly PartPose[] Pose;
        public readonly float[] Mass;
        public readonly int[] Id;
        public Vector3 At(int slot) => Pose[Id[slot]].Position;
        protected Rig(bool open=false)
        {
            Pose = new PartPose[open ? 21 : 17];
            Mass = new float[Pose.Length];
            Id = open ? new[]{0,7,10,11,12,14,15,16,18,19,20,1,2,3,4,5,6}
                      : new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16};
        }
        public abstract void Impulse(int part, Vector3 j);
        public abstract void Step(float z, float speed);
        public virtual void Balance(bool on) {}
        public virtual void Dispose() {}
        public Vector3 Center()
        {
            var c = Vector3.zero;
            float m = 0;
            for(int i=0;i<Mass.Length;i++) { c += Pose[i].Position*Mass[i]; m += Mass[i]; }
            return c/m;
        }
    }
}
