// Only for Probe.csproj. Provide the value types touched by the ARSA path.
// Car and Open++ paths are deliberately unavailable outside Unity.
using System;
using UnityEngine;

namespace UnityEngine
{
    public struct Vector3(float x, float y, float z)
    {
        public float x = x, y = y, z = z;
        public static Vector3 zero => default;
        public static Vector3 forward => new(0, 0, 1);
        public float sqrMagnitude => Dot(this, this);
        public static float Dot(Vector3 a, Vector3 b) => a.x*b.x + a.y*b.y + a.z*b.z;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x, a.y+b.y, a.z+b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x-b.x, a.y-b.y, a.z-b.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x*b, a.y*b, a.z*b);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float f) => a + (b-a)*Math.Clamp(f, 0, 1);
        public static Vector3 Cross(Vector3 a, Vector3 b) => throw new NotSupportedException();
        public override string ToString() => $"{x},{y},{z}";
    }
    public struct Quaternion(float x, float y, float z, float w)
    {
        public float x = x, y = y, z = z, w = w;
        public static Vector3 operator *(Quaternion q, Vector3 v) => throw new NotSupportedException();
    }
    public struct Pose { public Quaternion rotation; public Vector3 position; }
    public static class Mathf { public static float Abs(float x) => MathF.Abs(x); }
}

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        void OpenCar(bool moving, Vector3 angular) => throw new NotSupportedException();
        void OpenStep(float seconds) => throw new NotSupportedException();
    }
}
