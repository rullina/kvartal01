// Перевод Godot → Unity (docs/unity/export-format.md, раздел «Координаты»): S = diag(1, 1, -1).
// Позиции, вершины, нормали: S·v. Базис: S·B·S. UV: (u, 1-v). Порядок индексов не меняется
// (отражение Z и clockwise у Godot дают clockwise у Unity). Чистый C# без UnityEngine.
using System;
using Kvartal.Contracts;

namespace Kvartal.World
{
    /// <summary>Положение, поворот (кватернион x,y,z,w) и масштаб в системе Unity.</summary>
    public struct Trs
    {
        public float Px, Py, Pz, Qx, Qy, Qz, Qw, Sx, Sy, Sz;

        /// <summary>Положение в системе Unity как Kvartal.Contracts.Vec3.</summary>
        public Vec3 PositionContract => new Vec3(Px, Py, Pz);

        /// <summary>Масштаб как Kvartal.Contracts.Vec3.</summary>
        public Vec3 ScaleContract => new Vec3(Sx, Sy, Sz);
    }

    public static class Conv
    {
        /// <summary>Положение позы в осях ядра (Godot) как Kvartal.Contracts.Vec3.</summary>
        public static Vec3 ToCorePosition(Pose p) => new Vec3((float)p.Ox, (float)p.Oy, (float)p.Oz);

        /// <summary>Положение позы в осях Unity (смена знака Z) как Kvartal.Contracts.Vec3.</summary>
        public static Vec3 ToUnityPosition(Pose p) => new Vec3((float)p.Ox, (float)p.Oy, (float)-p.Oz);

        /// <summary>Матрица 4x4 Unity по позе Godot, 16 чисел по столбцам (порядок m00,m10,m20,m30, m01…), как Matrix4x4(column0…3).</summary>
        public static float[] ToUnityMatrix(Pose p)
        {
            return new float[]
            {
                (float)p.Xx, (float)p.Xy, (float)-p.Xz, 0,
                (float)p.Yx, (float)p.Yy, (float)-p.Yz, 0,
                (float)-p.Zx, (float)-p.Zy, (float)p.Zz, 0,
                (float)p.Ox, (float)p.Oy, (float)-p.Oz, 1
            };
        }

        public static void ToUnityMatrix(double[] src, int o, float[] dst, int d)
        {
            // src: O(3), X(3), Y(3), Z(3) подряд с индекса o; dst: 16 чисел с индекса d
            dst[d + 0] = (float)src[o + 3]; dst[d + 1] = (float)src[o + 4]; dst[d + 2] = (float)-src[o + 5]; dst[d + 3] = 0;
            dst[d + 4] = (float)src[o + 6]; dst[d + 5] = (float)src[o + 7]; dst[d + 6] = (float)-src[o + 8]; dst[d + 7] = 0;
            dst[d + 8] = (float)-src[o + 9]; dst[d + 9] = (float)-src[o + 10]; dst[d + 10] = (float)src[o + 11]; dst[d + 11] = 0;
            dst[d + 12] = (float)src[o]; dst[d + 13] = (float)src[o + 1]; dst[d + 14] = (float)-src[o + 2]; dst[d + 15] = 1;
        }

        /// <summary>Разложение позы на положение, поворот и масштаб (знак определителя уходит в масштаб X; сдвиг не поддержан).</summary>
        public static Trs ToUnityTrs(Pose p)
        {
            double[] m = ToUnityBasis(p);                       // 3x3, строки: m[r*3+c]
            double c0x = m[0], c0y = m[3], c0z = m[6], c1x = m[1], c1y = m[4], c1z = m[7], c2x = m[2], c2y = m[5], c2z = m[8];
            double sx = Math.Sqrt(c0x * c0x + c0y * c0y + c0z * c0z);
            double sy = Math.Sqrt(c1x * c1x + c1y * c1y + c1z * c1z);
            double sz = Math.Sqrt(c2x * c2x + c2y * c2y + c2z * c2z);
            double det = c0x * (c1y * c2z - c1z * c2y) - c1x * (c0y * c2z - c0z * c2y) + c2x * (c0y * c1z - c0z * c1y);
            if (det < 0) sx = -sx;
            var r = new double[9];
            double ax = Math.Abs(sx) > 1e-12 ? sx : 1, ay = sy > 1e-12 ? sy : 1, az = sz > 1e-12 ? sz : 1;
            for (int i = 0; i < 3; i++) { r[i * 3] = m[i * 3] / ax; r[i * 3 + 1] = m[i * 3 + 1] / ay; r[i * 3 + 2] = m[i * 3 + 2] / az; }
            if (Math.Abs(sx) <= 1e-12 || sy <= 1e-12 || sz <= 1e-12) r = Orthonormal(r);
            double qx, qy, qz, qw;
            MatToQuat(r, out qx, out qy, out qz, out qw);
            return new Trs { Px = (float)p.Ox, Py = (float)p.Oy, Pz = (float)-p.Oz, Qx = (float)qx, Qy = (float)qy, Qz = (float)qz, Qw = (float)qw, Sx = (float)sx, Sy = (float)sy, Sz = (float)sz };
        }

        /// <summary>Только положение и поворот (масштаб отброшен): для тел, форм и света, где Godot масштаб игнорирует.</summary>
        public static Trs ToUnityRigid(Pose p)
        {
            var t = ToUnityTrs(p);
            t.Sx = t.Sy = t.Sz = 1;
            if (Det(p) < 0) { /* зеркальная поза для тел не имеет смысла: поворот оставляем как есть */ }
            return t;
        }

        static double Det(Pose p)
        {
            return p.Xx * (p.Yy * p.Zz - p.Yz * p.Zy) - p.Yx * (p.Xy * p.Zz - p.Xz * p.Zy) + p.Zx * (p.Xy * p.Yz - p.Xz * p.Yy);
        }

        static double[] ToUnityBasis(Pose p)
        {
            // B' = S B S; B[r][c]: столбцы X,Y,Z. Строки B' = s_r * s_c * B[r][c].
            return new double[]
            {
                p.Xx, p.Yx, -p.Zx,
                p.Xy, p.Yy, -p.Zy,
                -p.Xz, -p.Yz, p.Zz
            };
        }

        static double[] Orthonormal(double[] m)
        {
            // Для вырожденных масштабов: столбцы нулевой длины заменяем перпендикулярными, остальное оставляем.
            double[] c0 = { m[0], m[3], m[6] }, c1 = { m[1], m[4], m[7] }, c2 = { m[2], m[5], m[8] };
            c0 = Norm(c0); c1 = Norm(c1);
            if (Len(c0) < 0.5 && Len(c1) < 0.5) { c0 = new double[] { 1, 0, 0 }; c1 = new double[] { 0, 1, 0 }; }
            else if (Len(c0) < 0.5) c0 = Cross(c1, new double[] { 0, 0, 1 });
            else if (Len(c1) < 0.5) c1 = Cross(new double[] { 0, 0, 1 }, c0);
            c0 = Norm(c0);
            c1 = Norm(Sub(c1, Mul(c0, Dot(c0, c1))));
            c2 = Cross(c0, c1);
            return new double[] { c0[0], c1[0], c2[0], c0[1], c1[1], c2[1], c0[2], c1[2], c2[2] };
        }

        static double Len(double[] v) { return Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]); }
        static double[] Norm(double[] v) { double l = Len(v); return l < 1e-12 ? new double[] { 0, 0, 0 } : new[] { v[0] / l, v[1] / l, v[2] / l }; }
        static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
        static double[] Mul(double[] a, double k) { return new[] { a[0] * k, a[1] * k, a[2] * k }; }
        static double[] Sub(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        static double[] Cross(double[] a, double[] b) { return new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] }; }

        /// <summary>Матрица поворота (строки m[r*3+c]) → кватернион.</summary>
        public static void MatToQuat(double[] m, out double x, out double y, out double z, out double w)
        {
            double tr = m[0] + m[4] + m[8];
            if (tr > 0)
            {
                double s = Math.Sqrt(tr + 1) * 2;
                w = 0.25 * s; x = (m[7] - m[5]) / s; y = (m[2] - m[6]) / s; z = (m[3] - m[1]) / s;
            }
            else if (m[0] > m[4] && m[0] > m[8])
            {
                double s = Math.Sqrt(1 + m[0] - m[4] - m[8]) * 2;
                w = (m[7] - m[5]) / s; x = 0.25 * s; y = (m[1] + m[3]) / s; z = (m[2] + m[6]) / s;
            }
            else if (m[4] > m[8])
            {
                double s = Math.Sqrt(1 + m[4] - m[0] - m[8]) * 2;
                w = (m[2] - m[6]) / s; x = (m[1] + m[3]) / s; y = 0.25 * s; z = (m[5] + m[7]) / s;
            }
            else
            {
                double s = Math.Sqrt(1 + m[8] - m[0] - m[4]) * 2;
                w = (m[3] - m[1]) / s; x = (m[2] + m[6]) / s; y = (m[5] + m[7]) / s; z = 0.25 * s;
            }
            double n = Math.Sqrt(x * x + y * y + z * z + w * w);
            x /= n; y /= n; z /= n; w /= n;
        }

        /// <summary>Поворот вектора кватернионом (для тестов).</summary>
        public static void Rotate(Trs t, float vx, float vy, float vz, out float ox, out float oy, out float oz)
        {
            // v' = v + 2w(q×v) + 2 q×(q×v)
            float cx = t.Qy * vz - t.Qz * vy, cy = t.Qz * vx - t.Qx * vz, cz = t.Qx * vy - t.Qy * vx;
            float dx = t.Qy * cz - t.Qz * cy, dy = t.Qz * cx - t.Qx * cz, dz = t.Qx * cy - t.Qy * cx;
            ox = vx + 2 * (t.Qw * cx + dx); oy = vy + 2 * (t.Qw * cy + dy); oz = vz + 2 * (t.Qw * cz + dz);
        }

        /// <summary>Номер слоя Unity для маски слоёв Godot через Kvartal.Contracts.CollisionLayers (младший бит k → слой 8+k ≤ 31; 0 → Default).</summary>
        public static int UnityLayer(int godotMask)
        {
            if (godotMask == 0) return 0;
            int k = 0;
            while (((godotMask >> k) & 1) == 0) k++;
            int godotLayer = Math.Min(k + 1, CollisionLayers.MaxGodotLayer);
            return CollisionLayers.ToUnityLayer(godotLayer);
        }

        /// <summary>Битовая маска слоёв Godot → маска Unity через Kvartal.Contracts.CollisionLayers.ToUnityMask.</summary>
        public static int UnityLayerMask(int godotMask) => CollisionLayers.ToUnityMask(godotMask);

        /// <summary>Извлечь имя поверхности ISurface.SurfaceMeta из JSON-значения WorldTag.metaValues.</summary>
        public static string ParseSurfaceMeta(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            string s = json.Trim();
            if (s.Length == 0 || s == "null") return null;
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
                s = s.Substring(1, s.Length - 2);
            return s.Length > 0 ? s : null;
        }
    }
}
