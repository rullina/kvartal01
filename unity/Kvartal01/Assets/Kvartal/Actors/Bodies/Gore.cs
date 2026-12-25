using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Actors.Bodies
{
    /// <summary>
    /// Blood logic from gore.gd covers wound and pool decal limits, pool growth, decal orientation and splash settings.
    /// The adapter draws procedural stains and pools. It does not reproduce Godot noise or RNG.
    /// Remove oldest decals first. Forward+ clusters have limited capacity and piles of bodies produce hundreds of wounds.
    /// </summary>
    public static class Gore
    {
        public const string SurfaceKind = SurfaceKinds.Flesh;
        public const int WoundMax = 160;
        public const int PoolMax = 40;
        /// <summary>
        /// Decals use mesh visibility layers (Godot visual cull_mask / URP Rendering Layer Mask), separate from physics CollisionLayers.
        /// Wounds (WoundLayer = 2) affect only human meshes. Pools (WorldLayer = 1) affect only world geometry.
        /// </summary>
        public const int WoundLayer = 2;
        public const int WorldLayer = 1;
        public const double WoundSize = 0.11;
        public const double WoundDepth = 0.16;
        public const double PoolGrowSeconds = 7.0;
        public const double PoolDepth = 0.6;
        public const double PoolStart = 0.1;
        public const double PoolMaxSize = 1.1;

        // One splash emits 14 droplets in a 22° cone for 0.55 s.
        public const int SprayAmount = 14;
        public const double SprayLifetime = 0.55;
        public const double SpraySpread = 22.0;
        public const double SpraySpeedMin = 1.5;
        public const double SpraySpeedMax = 4.5;

        /// <summary>Pool size after t seconds eases from 0.1 to <paramref name="max"/> (TRANS_CUBIC, EASE_OUT).</summary>
        public static double PoolGrowth(double elapsed, double max)
        {
            double x = Math.Min(1.0, Math.Max(0.0, elapsed / PoolGrowSeconds));
            double eased = 1.0 - Math.Pow(1.0 - x, 3.0);
            return PoolStart + (max - PoolStart) * eased;
        }

        /// <summary>BasisUp overload for Kvartal.Contracts.Vec3.</summary>
        public static (Vec3 x, Vec3 y, Vec3 z) BasisUp(Vec3 normal)
        {
            var (x, y, z) = BasisUp(BodyManager.FromContract(normal));
            return (BodyManager.ToContract(x), BodyManager.ToContract(y), BodyManager.ToContract(z));
        }

        /// <summary>Decal axes (_basis_up). Y follows the normal, with X and Z around it.</summary>
        public static (Vector3 x, Vector3 y, Vector3 z) BasisUp(Vector3 normal)
        {
            Vector3 up = Geo.Normalized(normal);
            Vector3 side = Math.Abs(Vector3.Dot(up, Vector3.UnitX)) < 0.9f ? Vector3.UnitX : -Vector3.UnitZ;
            Vector3 bx = Geo.Normalized(Vector3.Cross(side, up));
            Vector3 bz = Geo.Normalized(Vector3.Cross(bx, up));
            return (bx, up, bz);
        }
    }

    /// <summary>Track decals up to the limit (_track). Drop the oldest excess decals and forget invalid ones.</summary>
    public sealed class DecalLimiter<T> where T : class
    {
        private readonly int _cap;
        private readonly Func<T, bool> _valid;
        private readonly Action<T> _remove;
        private readonly List<T> _list = new List<T>();

        public DecalLimiter(int cap, Func<T, bool> isValid, Action<T> remove)
        {
            _cap = cap;
            _valid = isValid;
            _remove = remove;
        }

        public int Count => _list.Count;
        public IReadOnlyList<T> Items => _list;

        public void Track(T decal)
        {
            _list.Add(decal);
            if (_list.Count <= _cap) return;
            var keep = new List<T>();
            foreach (var x in _list) if (_valid(x)) keep.Add(x);
            while (keep.Count > _cap)
            {
                var old = keep[0];
                keep.RemoveAt(0);
                _remove(old);
            }
            _list.Clear();
            _list.AddRange(keep);
        }
    }
}
