using System;
using Kvartal.Contracts;

namespace Kvartal.Doors
{
    // Дубль Vec3 удалён: модуль использует Kvartal.Contracts.Vec3.

    /// <summary>Basis Godot, столбцами: X, Y, Z — образы осей.</summary>
    public readonly struct Basis3
    {
        public readonly Vec3 X, Y, Z;
        public Basis3(Vec3 x, Vec3 y, Vec3 z) { X = x; Y = y; Z = z; }
        public static readonly Basis3 Identity = new Basis3(new Vec3(1f, 0f, 0f), new Vec3(0f, 1f, 0f), new Vec3(0f, 0f, 1f));

        /// <summary>Поворот вокруг вертикали Y на угол a (рад), как Basis(Vector3.UP, a).</summary>
        public static Basis3 AroundY(double a)
        {
            float c = (float)Math.Cos((float)a), s = (float)Math.Sin((float)a);
            return new Basis3(new Vec3(c, 0f, -s), new Vec3(0f, 1f, 0f), new Vec3(s, 0f, c));
        }

        public Vec3 Mul(Vec3 v)
        {
            return new Vec3(X.X * v.X + Y.X * v.Y + Z.X * v.Z, X.Y * v.X + Y.Y * v.Y + Z.Y * v.Z, X.Z * v.X + Y.Z * v.Y + Z.Z * v.Z);
        }

        /// <summary>Обратное преобразование для ортонормированного базиса (транспонирование).</summary>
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

    /// <summary>Что нужно от случайных чисел (глобальный randf_range GDScript, double); в Unity — адаптер над System.Random.</summary>
    public interface IRandom
    {
        double RandfRange(double from, double to);
    }

    /// <summary>Звук, частицы и тряска — на хосте (Unity-адаптер); логика только сообщает, что произошло.</summary>
    public interface IDoorHost
    {
        void Play(string sound, Vec3 at, double db);
        void Chips(Vec3 at, int count);
        void Shake(double amount);
    }
}
