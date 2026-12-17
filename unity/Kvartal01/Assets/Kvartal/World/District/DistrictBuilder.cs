using System;
using System.Collections.Generic;

namespace Kvartal.World.District
{
    /// <summary>
    /// Построитель геометрии района: порт участков <c>scripts/district/district.gd</c> без движка. Вызывается этап за этапом в том же порядке,
    /// что и <c>_ready()</c>; ряд <c>rnd()</c> общий (<see cref="DistrictRng"/>), его состояние на входе в этап берут из меток
    /// (<c>Data/district_data.json</c>, <see cref="DistrictStages"/>).
    /// Портировано: земля и дороги, разметка, стадион, газон и клумбы, деревья и кусты, укрытия стадиона, фонари.
    /// Не портировано: школа, блок Б, заборы, дома (<see cref="HousePlanner"/> выбирает только цвета), столбы, машины, пожарная лестница.
    /// </summary>
    public sealed partial class DistrictBuilder
    {
        readonly DistrictRng rng;
        readonly IDistrictSink sink;
        readonly bool assetsOk;
        bool leafCard;
        MatKind curLeaf;

        /// <param name="assetsOk">Есть ли текстуры и модели (<c>assets_ok</c> в Godot): листовые карты крон, скамейки и контейнеры моделями.</param>
        public DistrictBuilder(DistrictRng rng, IDistrictSink sink, bool assetsOk = true)
        {
            this.rng = rng;
            this.sink = sink;
            this.assetsOk = assetsOk;
        }

        public DistrictRng Rng => rng;

        // ------------------------------------------------------------ палитры

        static Rgba C(string hex) => Rgba.Hex(hex);

        static readonly string[] Forest = { "#477c38", "#619339", "#779e39", "#92af43", "#54832f", "#739930", "#87a839" };
        static readonly string[] Lime = { "#8eaa3d", "#a7bc46", "#a2b742", "#c8c851", "#86a639" };

        // ------------------------------------------------------------ случайные числа (rnd, range_f, pick)

        double Rnd() => rng.Next();
        double RangeF(double a, double b) => rng.RangeF(a, b);
        string Pick(string[] a) => a[rng.PickIndex(a.Length)];

        // ------------------------------------------------------------ примитивы

        /// <summary><c>box()</c>: единичный куб, повёрнутый Euler(rx, −a, rz) и растянутый до (w, h, d).</summary>
        void Box(double x, double y, double z, double w, double h, double d, Rgba c, double a = 0.0, MatKind mat = MatKind.City,
            bool shadow = true, double rx = 0.0, double rz = 0.0)
        {
            Basis3 bas = Basis3.FromEuler(rx, -a, rz).ScaleColumns(w, h, d);
            sink.Instance(MeshKind.Box, mat, new Xf(bas, new V3(x, y, z)), c, shadow, Rgba.Clear);
        }

        /// <summary><c>beam()</c>: цилиндр между двумя точками радиуса r (диаметр 2r у единичного меша: масштаб (r, длина, r)).</summary>
        void Beam(V3 p, V3 q, double r, Rgba c, bool shadow = true, MatKind mat = MatKind.City)
        {
            V3 v = q - p;
            double h = v.Length;
            if (h < 1e-4) return;
            Basis3 bas = Basis3.Arc(V3.Up, v / h).ScaleColumns(r, h, r);
            sink.Instance(MeshKind.Cyl, mat, new Xf(bas, (p + q) * 0.5), c, shadow, Rgba.Clear);
        }

        void Solid(double x, double z, double w, double d, double a, double h, string kind, double y0 = 0.0) =>
            sink.Solid(kind, x, z, w, d, a, h, y0);

        void Cover(double x, double z, double w, double h, double d, double a, string name) =>
            sink.Cover(name, x, z, w, h, d, a);

        /// <summary><c>ground()</c>: плоскость земли w × d, поворот −a, высота y.</summary>
        void Ground(double x, double z, double w, double d, Rgba col, double y = 0.02, double a = 0.0, int kind = 1) =>
            sink.GroundPlane("plane", w, d, new Xf(Basis3.RotY(-a), new V3(x, y, z)), col, kind);

        /// <summary><c>road()</c>: ломаная из прямоугольников; широкие (больше 4 м) получают обочину.</summary>
        void Road(double[][] p, double w, Rgba col, double lev = 0.017, int kind = 2)
        {
            for (int i = 1; i < p.Length; i++)
            {
                double x = p[i - 1][0], z = p[i - 1][1], X = p[i][0], Z = p[i][1];
                double a = Math.Atan2(Z - z, X - x);
                double l = Len2((X - x), (Z - z));
                Ground((x + X) / 2.0, (z + Z) / 2.0, l + w * 0.32, w, col, lev, a, kind);
                if (w > 4.0)
                    Ground((x + X) / 2.0, (z + Z) / 2.0, l + w * 0.5, w + 1.65, C("#9c9a8e"), 0.008, a, 2);
            }
        }

        /// <summary>Длина <c>Vector2</c> в Godot считается во float: повторяем, чтобы пороговые сравнения совпадали.</summary>
        static double Len2(double x, double y)
        {
            float fx = (float)x, fy = (float)y;
            return MathF.Sqrt(fx * fx + fy * fy);
        }

        void Line(double x, double z, double X, double Z, double d, Rgba c, double y = 0.055) =>
            Box((x + X) / 2.0, y, (z + Z) / 2.0, Len2(X - x, Z - z) + 0.02, 0.012, d, c, Math.Atan2(Z - z, X - x), MatKind.City, false);
    }
}
