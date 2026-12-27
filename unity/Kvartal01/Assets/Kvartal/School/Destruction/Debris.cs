using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.School.Destruction
{
    /// <summary>One box fragment with a body, velocity and spin (School.spawn_debris).</summary>
    public sealed class DebrisSpec
    {
        public Vec3 Position, Size, Rotation, LinearVelocity, AngularVelocity;
        /// <summary>0 = interior plaster, 1 = main fragment, 2 = exterior fragment.</summary>
        public int MaterialIndex;
        public float Mass;
        public bool Exterior;
    }

    /// <summary>Unsupported wall chunk with multiple boxes in one body (School.spawn_chunk and the end of SchoolWall._release_island).</summary>
    public sealed class ChunkSpec
    {
        public const float AngularDamp = 1.1f;
        public const float LinearDamp = 0.15f;
        public const float VisualScale = 0.98f;      // box mesh
        public const float CollisionScale = 0.96f;   // box collider
        public const float BigArea = 0.45f;          // large chunks still block the player

        /// <summary>World-space box centers and dimensions.</summary>
        public List<(Vec3 Center, Vec3 Size)> Boxes = new List<(Vec3, Vec3)>();
        public Basis3 Basis;
        /// <summary>Mean box center, unweighted by area.</summary>
        public Vec3 Center;
        public float Mass;
        public float Area;
        public bool Big => Area >= BigArea;
        public Vec3 LinearVelocity, AngularVelocity;
        public bool Exterior;
        /// <summary>Cells per chunk (≤ 24).</summary>
        public int Cells;
    }

    /// <summary>Wall dependencies on the school (Godot's school property). No host means no debris.</summary>
    public interface ISchoolHost
    {
        void SpawnDebris(DebrisSpec spec);
        void SpawnChunk(ChunkSpec spec);
        void Dust(Vec3 position, float radius);
    }

    public static class DebrisFactory
    {
        public const float DensityConcrete = 1600f;

        /// <summary>School.spawn_debris preserves the GDScript random draw order.</summary>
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
    /// School._track keeps at most 260 bodies, evicting the oldest first. Bodies moving slower than 0.3 m/s
    /// freeze 9 s after spawning.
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
        public int Limit = Max;
        public event Action<int> Evicted;
        public event Action<int> Frozen;

        /// <summary>Adds a body and returns its ID. Evicted reports displaced bodies.</summary>
        public int Track()
        {
            var e = new Entry { Id = _next++ };
            _list.Add(e);
            while (_list.Count > Math.Max(1, Limit))
            {
                int old = _list[0].Id;
                _list.RemoveAt(0);
                Evicted?.Invoke(old);
            }
            return e.Id;
        }

        /// <summary>The world removed the body independently.</summary>
        public void Forget(int id) => _list.RemoveAll(e => e.Id == id);

        /// <param name="speed">Speed by body ID, or null if the body is gone.</param>
        public void Tick(float dt, Func<int, float?> speed)
        {
            foreach (var e in _list.ToArray())
            {
                e.Age += dt;
                if (e.Checked || e.Age < FreezeAfter) continue;
                e.Checked = true;   // Check once. Fast bodies never freeze later.
                float? v = speed(e.Id);
                if (v.HasValue && v.Value < FreezeSpeed) Frozen?.Invoke(e.Id);
            }
        }
    }
}
