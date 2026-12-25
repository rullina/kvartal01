using System;
using System.Collections.Generic;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Core.Tests
{
    /// <summary>Box collider with the data a bullet needs.</summary>
    sealed class Box : IBulletCollider, IBulletTarget
    {
        public string Name;
        public Vec3 Center, Size;
        public int Layer = 1;                 // Godot layer number (1..32), as in collision_layer = 1 << (n-1)
        public bool IsPlayer;
        public bool HasTarget;
        public bool Handled;
        public int Calls;
        public string SurfaceMeta { get; set; }
        public bool IsVehicle { get; set; }
        public IBulletTarget Target => HasTarget ? this : null;

        public bool BulletHit(BulletHitInfo info) { Calls++; return Handled; }

        public Vec3 Min => new Vec3(Center.X - Size.X / 2, Center.Y - Size.Y / 2, Center.Z - Size.Z / 2);
        public Vec3 Max => new Vec3(Center.X + Size.X / 2, Center.Y + Size.Y / 2, Center.Z + Size.Z / 2);
    }

    /// <summary>
    /// Recreate the floor, walls, targets and triggers from tests/ballistics_vectors.gd. Use the slab method for segment-box intersections.
    /// Bullets ignore layer 21 (movement capsules) and the player is invisible to their own bullets.
    /// </summary>
    sealed class TestWorld : IBulletWorld
    {
        public readonly List<Box> Boxes = new List<Box>();
        public Vec3 PlayerPosition = new Vec3(5f, 0f, 10f);

        public TestWorld()
        {
            Boxes.Add(new Box { Name = "floor", Size = new Vec3(400, 1, 400), Center = new Vec3(0, -0.5f, 0) });
            Boxes.Add(new Box { Name = "wall_stone", Size = new Vec3(60, 20, 1), Center = new Vec3(0, 10, -50) });
            Boxes.Add(new Box { Name = "wall_wood", Size = new Vec3(1, 10, 60), Center = new Vec3(40, 5, 0), SurfaceMeta = "wood" });
            Boxes.Add(new Box { Name = "car", Size = new Vec3(4, 2, 2), Center = new Vec3(-30, 1, 0), IsVehicle = true });
            Boxes.Add(new Box { Name = "car_child", Size = new Vec3(4, 2, 2), Center = new Vec3(0, 1, 35), IsVehicle = true });
            Boxes.Add(new Box { Name = "thin", Size = new Vec3(40, 10, 0.1f), Center = new Vec3(0, 5, 60) });
            Boxes.Add(new Box { Name = "target", Size = new Vec3(1, 1, 1), Center = new Vec3(10, 1.5f, -20), HasTarget = true, Handled = true });
            Boxes.Add(new Box { Name = "target_open", Size = new Vec3(1, 1, 1), Center = new Vec3(-10, 1.5f, -20), HasTarget = true, Handled = false });
            Boxes.Add(new Box { Name = "area_layer21", Size = new Vec3(4, 4, 0.5f), Center = new Vec3(0, 1.6f, -10), Layer = 21 });
            Boxes.Add(new Box { Name = "heli_hitbox", Size = new Vec3(2, 2, 2), Center = new Vec3(20, 1.5f, -20), Layer = 3, HasTarget = true, Handled = false });
            Boxes.Add(new Box { Name = "player_stub", Size = new Vec3(0.58f, 1.74f, 0.58f), Center = new Vec3(5, 0.87f, 10), Layer = 4, IsPlayer = true, HasTarget = true, Handled = true });
        }

        public bool TryGetPlayerPosition(out Vec3 position) { position = PlayerPosition; return true; }

        public bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit)
        {
            hit = default;
            double best = double.MaxValue;
            Box bestBox = null;
            Vec3 bestN = Vec3.Zero;
            Vec3 d = to - from;
            foreach (var b in Boxes)
            {
                if (b.Layer == 21) continue;
                if (excludePlayer && b.IsPlayer) continue;
                if (!Slab(from, d, b, out double t, out Vec3 n)) continue;
                if (t < best) { best = t; bestBox = b; bestN = n; }
            }
            if (bestBox == null) return false;
            hit = new RayHit(from + d * (float)best, bestN, bestBox, 0);
            return true;
        }

        /// <summary>Find where a ray enters a box using the slab method. A ray starting inside does not hit.</summary>
        static bool Slab(Vec3 o, Vec3 d, Box b, out double tEnter, out Vec3 normal)
        {
            tEnter = 0; normal = Vec3.Zero;
            double t0 = 0, t1 = 1;
            double[] origin = { o.X, o.Y, o.Z }, dir = { d.X, d.Y, d.Z };
            double[] mn = { b.Min.X, b.Min.Y, b.Min.Z }, mx = { b.Max.X, b.Max.Y, b.Max.Z };
            int axis = -1; int sign = 0;
            for (int i = 0; i < 3; i++)
            {
                if (Math.Abs(dir[i]) < 1e-12)
                {
                    if (origin[i] < mn[i] || origin[i] > mx[i]) return false;
                    continue;
                }
                double ta = (mn[i] - origin[i]) / dir[i], tb = (mx[i] - origin[i]) / dir[i];
                int s = -1;
                if (ta > tb) { (ta, tb) = (tb, ta); s = 1; }
                if (ta > t0) { t0 = ta; axis = i; sign = s; }
                if (tb < t1) t1 = tb;
                if (t0 > t1) return false;
            }
            if (axis < 0) return false; // starts inside
            tEnter = t0;
            normal = new Vec3(axis == 0 ? sign : 0, axis == 1 ? sign : 0, axis == 2 ? sign : 0);
            return true;
        }
    }
}
