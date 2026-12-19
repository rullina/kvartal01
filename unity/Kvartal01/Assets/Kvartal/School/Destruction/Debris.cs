using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.School.Destruction
{
    /// <summary>Одиночный обломок (School.spawn_debris): коробка с телом, скоростью и вращением.</summary>
    public sealed class DebrisSpec
    {
        public Vec3 Position, Size, Rotation, LinearVelocity, AngularVelocity;
        /// <summary>0 — штукатурка внутренняя, 1 — основной обломок, 2 — наружный.</summary>
        public int MaterialIndex;
        public float Mass;
        public bool Exterior;
    }

    /// <summary>Кусок стены без опоры (School.spawn_chunk + хвост SchoolWall._release_island): одно тело из нескольких боксов.</summary>
    public sealed class ChunkSpec
    {
        public const float AngularDamp = 1.1f;
        public const float LinearDamp = 0.15f;
        public const float VisualScale = 0.98f;      // меш бокса
        public const float CollisionScale = 0.96f;   // форма бокса
        public const float BigArea = 0.45f;          // крупный кусок остаётся препятствием для игрока

        /// <summary>Центры боксов в мире и их размеры.</summary>
        public List<(Vec3 Center, Vec3 Size)> Boxes = new List<(Vec3, Vec3)>();
        public Basis3 Basis;
        /// <summary>Среднее центров боксов (не по площади).</summary>
        public Vec3 Center;
        public float Mass;
        public float Area;
        public bool Big => Area >= BigArea;
        public Vec3 LinearVelocity, AngularVelocity;
        public bool Exterior;
        /// <summary>Ячеек в куске (≤ 24).</summary>
        public int Cells;
    }

    /// <summary>Что стене нужно от школы (в Godot: свойство school). Если хозяина нет, обломки не создаются.</summary>
    public interface ISchoolHost
    {
        void SpawnDebris(DebrisSpec spec);
        void SpawnChunk(ChunkSpec spec);
        void Dust(Vec3 position, float radius);
    }

    public static class DebrisFactory
    {
        public const float DensityConcrete = 1600f;

        /// <summary>School.spawn_debris. Порядок вызовов случайного числа повторяет GDScript.</summary>
        public static DebrisSpec Make(Vec3 at, Vec3 size, Vec3 from, float power, bool exterior, IRandom rnd)
        {
            var d = new DebrisSpec { Position = at, Size = size, Exterior = exterior };
            d.Mass = Math.Max(size.X * size.Y * size.Z * DensityConcrete, 2f);
            d.MaterialIndex = rnd.Next() < 0.6f ? 1 : (exterior ? 2 : 0);
            float rx = rnd.Next(), ry = rnd.Next(), rz = rnd.Next();
            d.Rotation = new Vec3(rx, ry, rz) * 0.6f;
            float dx = rnd.Next() - 0.5f, dy = rnd.Next() * 0.4f, dz = rnd.Next() - 0.5f;
            Vec3 dir = (at - from).Normalized() + new Vec3(dx, dy, dz) * 0.6f;
            d.LinearVelocity = dir * power * rnd.Range(0.4f, 1.0f);
            float ax = rnd.Next() - 0.5f, ay = rnd.Next() - 0.5f, az = rnd.Next() - 0.5f;
            d.AngularVelocity = new Vec3(ax, ay, az) * 8f;
            return d;
        }
    }

    /// <summary>
    /// Лимит обломков School._track: не больше 260 тел, старые удаляются первыми; медленные (< 0,3 м/с)
    /// замораживаются через 9 с после появления.
    /// </summary>
    public sealed class DebrisBudget
    {
        public const int Max = 260;
        public const float FreezeAfter = 9f;
        public const float FreezeSpeed = 0.3f;

        sealed class Entry { public int Id; public float Age; public bool Checked; }

        readonly List<Entry> _list = new List<Entry>();
        int _next = 1;

        public int Count => _list.Count;
        public event Action<int> Evicted;
        public event Action<int> Frozen;

        /// <summary>Добавить тело. Возвращает его id; вытесненные старые приходят в Evicted.</summary>
        public int Track()
        {
            var e = new Entry { Id = _next++ };
            _list.Add(e);
            while (_list.Count > Max)
            {
                int old = _list[0].Id;
                _list.RemoveAt(0);
                Evicted?.Invoke(old);
            }
            return e.Id;
        }

        /// <summary>Тело исчезло само (удалено миром).</summary>
        public void Forget(int id) => _list.RemoveAll(e => e.Id == id);

        /// <param name="speed">Скорость тела по id; null — тела уже нет.</param>
        public void Tick(float dt, Func<int, float?> speed)
        {
            foreach (var e in _list.ToArray())
            {
                e.Age += dt;
                if (e.Checked || e.Age < FreezeAfter) continue;
                e.Checked = true;   // проверка один раз: быстрое тело потом не замораживается
                float? v = speed(e.Id);
                if (v.HasValue && v.Value < FreezeSpeed) Frozen?.Invoke(e.Id);
            }
        }
    }
}
