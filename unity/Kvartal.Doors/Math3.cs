using System;
using Kvartal.Contracts;

namespace Kvartal.Doors
{
    // This module uses Kvartal.Contracts.Vec3 after removal of the duplicate Vec3.

    /// <summary>Godot Basis with the transformed X, Y and Z axes as columns.</summary>
    public readonly struct Basis3
    {
        public readonly Vec3 X, Y, Z;
        public Basis3(Vec3 x, Vec3 y, Vec3 z) { X = x; Y = y; Z = z; }
        public static readonly Basis3 Identity = new Basis3(new Vec3(1f, 0f, 0f), new Vec3(0f, 1f, 0f), new Vec3(0f, 0f, 1f));

        /// <summary>Rotate by a radians about the vertical Y axis, as in Basis(Vector3.UP, a).</summary>
        public static Basis3 AroundY(double a)
        {
            float c = (float)Math.Cos((float)a), s = (float)Math.Sin((float)a);
            return new Basis3(new Vec3(c, 0f, -s), new Vec3(0f, 1f, 0f), new Vec3(s, 0f, c));
        }

        public Vec3 Mul(Vec3 v)
        {
            return new Vec3(X.X * v.X + Y.X * v.Y + Z.X * v.Z, X.Y * v.X + Y.Y * v.Y + Z.Y * v.Z, X.Z * v.X + Y.Z * v.Y + Z.Z * v.Z);
        }

        /// <summary>Invert an orthonormal basis by transposing it.</summary>
        public Vec3 InverseMul(Vec3 v) { return new Vec3(X.Dot(v), Y.Dot(v), Z.Dot(v)); }

        public Basis3 Mul(Basis3 b) { return new Basis3(Mul(b.X), Mul(b.Y), Mul(b.Z)); }
    }

    public readonly struct Xf
    {
        public readonly Basis3 Basis;
        public readonly Vec3 Origin;
        public Xf(Basis3 basis, Vec3 origin) { Basis = basis; Origin = origin; }
        public Vec3 Mul(Vec3 p) { return Basis.Mul(p) + Origin; }
        public Vec3 ToLocal(Vec3 p) { return Basis.InverseMul(p - Origin); }
    }

    /// <summary>Random number interface for GDScript's global randf_range (double). Unity uses a System.Random adapter.</summary>
    public interface IRandom
    {
        double RandfRange(double from, double to);
    }

    /// <summary>Logic reports events. The host (Unity adapter) handles sound, particles and camera shake.</summary>
    public interface IDoorHost
    {
        void Play(string sound, Vec3 at, double db);
        void Chips(Vec3 at, int count);
        void Shake(double amount);
    }
}
