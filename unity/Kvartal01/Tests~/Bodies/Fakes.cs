using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies.Tests
{
    /// <summary>Кость-заглушка: скорость затухает по заданному периоду, спит, когда стоит достаточно долго.</summary>
    public sealed class FakeBone : IBodyBone
    {
        public Vector3 Position { get; set; }
        public Vector3 LinearVelocity { get; set; }
        public Vector3 AngularVelocity { get; set; }
        public double Mass { get; set; } = 5.0;
        public double LinearDamp { get; set; } = 0.15;
        public double AngularDamp { get; set; } = 2.0;
        public bool Sleeping { get; set; }
        public int Layer, Mask;
        public readonly List<FakeBone> Ignored = new List<FakeBone>();
        public readonly List<(Vector3 impulse, Vector3 offset)> Impulses = new List<(Vector3, Vector3)>();
        public readonly List<Vector3> Central = new List<Vector3>();

        public void SetCollision(int layer, int mask) { Layer = layer; Mask = mask; }
        public void IgnoreCollisionWith(IBodyBone other) => Ignored.Add((FakeBone)other);
        public void ApplyImpulse(Vector3 impulse, Vector3 offset) => Impulses.Add((impulse, offset));
        public void ApplyCentralImpulse(Vector3 impulse) => Central.Add(impulse);
    }

    public sealed class FakeActor : IRagdollActor
    {
        public readonly List<FakeBone> BoneList = new List<FakeBone>();
        public IReadOnlyList<IBodyBone> Bones => BoneList.ConvertAll(b => (IBodyBone)b);
        public bool Valid { get; set; } = true;
        public bool Frozen { get; set; }
        public bool Simulating = true;
        public bool PoseEffects = true;
        public bool SkeletonManual;
        public bool Removed;
        public object AppliedPose;
        public string Name;

        public FakeActor(string name, Vector3 at, int bones = 14)
        {
            Name = name;
            for (int i = 0; i < bones; i++) BoneList.Add(new FakeBone { Position = at + new Vector3(0, i * 0.1f, 0) });
        }

        public void StopSimulation() => Simulating = false;
        public void StartSimulation() => Simulating = true;
        public void ApplyPose(object pose) => AppliedPose = pose;
        public void SetPoseEffects(bool active) => PoseEffects = active;
        public void FreezeSkeleton() => SkeletonManual = true;
        public void ThawSkeleton() => SkeletonManual = false;
        public void Remove() { Removed = true; Valid = false; }

        public void Set(Vector3 velocity, bool sleeping = false)
        {
            foreach (var b in BoneList) { b.LinearVelocity = velocity; b.AngularVelocity = Vector3.Zero; b.Sleeping = sleeping; }
        }
    }

    public sealed class FakeCamera : ICameraView
    {
        public Vector3 Eye;
        public Vector3 Forward = -Vector3.UnitZ;
        public bool InFrustum(Vector3 p) => Vector3.Dot(p - Eye, Forward) > 0f;
        public double DistanceTo(Vector3 p) => (p - Eye).Length();
    }

    public sealed class FakeWorld : IBodyWorld
    {
        public ICameraView Camera { get; set; }
        public bool Support = true;
        public Func<Vector3, IRagdollActor, double?> Top = (p, a) => null;
        public double? CorpseTopBelow(Vector3 point, IRagdollActor self) => Top(point, self);
        public bool HasSupportBelow(Vector3 pelvis, IRagdollActor self) => Support;
    }
}
