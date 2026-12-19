using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Actors.Bodies
{
    /// <summary>
    /// Кровь (логика gore.gd без текстур и частиц): лимиты декалей ран и луж, рост лужи, базис декали по нормали,
    /// параметры брызг. Процедурные текстуры пятна и лужи рисует адаптер: шум и ГСЧ Godot не воспроизводятся.
    /// Старейшие декали убираются первыми: в Forward+ кластер вмещает ограниченное число элементов, а гора тел даёт сотни ран.
    /// </summary>
    public static class Gore
    {
        public const string SurfaceKind = SurfaceKinds.Flesh;
        public const int WoundMax = 160;
        public const int PoolMax = 40;
        /// <summary>
        /// Слои видимости мешей для декалей (Godot visual cull_mask / URP Rendering Layer Mask, а не физические слои CollisionLayers):
        /// декали ран (WoundLayer = 2) красят только меши людей, лужи (WorldLayer = 1) — только геометрию мира.
        /// </summary>
        public const int WoundLayer = 2;
        public const int WorldLayer = 1;
        public const double WoundSize = 0.11;
        public const double WoundDepth = 0.16;
        public const double PoolGrowSeconds = 7.0;
        public const double PoolDepth = 0.6;
        public const double PoolStart = 0.1;
        public const double PoolMaxSize = 1.1;

        // Брызги: одноразовый выброс, 14 капель, жизнь 0,55 с, конус 22°.
        public const int SprayAmount = 14;
        public const double SprayLifetime = 0.55;
        public const double SpraySpread = 22.0;
        public const double SpraySpeedMin = 1.5;
        public const double SpraySpeedMax = 4.5;

        /// <summary>Размер лужи через t секунд: кубическое замедление (TRANS_CUBIC, EASE_OUT) от 0,1 до <paramref name="max"/>.</summary>
        public static double PoolGrowth(double elapsed, double max)
        {
            double x = Math.Min(1.0, Math.Max(0.0, elapsed / PoolGrowSeconds));
            double eased = 1.0 - Math.Pow(1.0 - x, 3.0);
            return PoolStart + (max - PoolStart) * eased;
        }

        /// <summary>Контрактная перегрузка BasisUp поверх Kvartal.Contracts.Vec3.</summary>
        public static (Vec3 x, Vec3 y, Vec3 z) BasisUp(Vec3 normal)
        {
            var (x, y, z) = BasisUp(BodyManager.FromContract(normal));
            return (BodyManager.ToContract(x), BodyManager.ToContract(y), BodyManager.ToContract(z));
        }

        /// <summary>Оси декали: Y по нормали, X и Z вокруг неё (_basis_up).</summary>
        public static (Vector3 x, Vector3 y, Vector3 z) BasisUp(Vector3 normal)
        {
            Vector3 up = Geo.Normalized(normal);
            Vector3 side = Math.Abs(Vector3.Dot(up, Vector3.UnitX)) < 0.9f ? Vector3.UnitX : -Vector3.UnitZ;
            Vector3 bx = Geo.Normalized(Vector3.Cross(side, up));
            Vector3 bz = Geo.Normalized(Vector3.Cross(bx, up));
            return (bx, up, bz);
        }
    }

    /// <summary>Учёт декалей с лимитом (_track): при превышении убираются самые старые, невалидные забываются.</summary>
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
