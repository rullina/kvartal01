// Only the value types used by NativeBody on the isolated Open path.
// No Unity physics, renderer or car calls in this executable.
using System;

namespace UnityEngine
{
    public readonly struct Vector3
    {
        public readonly float x, y, z;
        public Vector3(float x, float y, float z) => (this.x, this.y, this.z) = (x, y, z);
        public float sqrMagnitude => x*x + y*y + z*z;
        public static Vector3 operator *(Vector3 v, float f) => new(v.x*f, v.y*f, v.z*f);
        public static Vector3 operator -(Vector3 v, Vector3 u) => new(v.x-u.x, v.y-u.y, v.z-u.z);
        public static Vector3 operator +(Vector3 v, Vector3 u) => new(v.x+u.x, v.y+u.y, v.z+u.z);
        public static Vector3 zero => default;
        public static Vector3 forward => new(0,0,1);
        public static float Dot(Vector3 a, Vector3 b) => throw new NotSupportedException();
        public static Vector3 Cross(Vector3 a, Vector3 b) => throw new NotSupportedException();
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => throw new NotSupportedException();
    }

    public readonly struct Quaternion(float x, float y, float z, float w)
    {
        public readonly float x = x, y = y, z = z, w = w;
        public static Quaternion Inverse(Quaternion q) => throw new NotSupportedException();
        public static Vector3 operator *(Quaternion q, Vector3 v) => throw new NotSupportedException();
    }

    public struct Pose { public Vector3 position; public Quaternion rotation; }
    public static class Mathf
    {
        public static float Max(float a, float b) => MathF.Max(a,b);
        public static float Abs(float a) => MathF.Abs(a);
    }
}
