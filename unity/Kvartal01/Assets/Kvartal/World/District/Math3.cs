using System;
using Kvartal.Contracts;

namespace Kvartal.World.District
{
    /// <summary>Three-component vector (meters, Godot axes, +Y up, −Z forward).</summary>
    public readonly struct V3
    {
        public readonly double X, Y, Z;
        public V3(double x, double y, double z) { X = x; Y = y; Z = z; }

        public static readonly V3 Zero = new V3(0, 0, 0);
        public static readonly V3 Up = new V3(0, 1, 0);

        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
        public static V3 operator *(V3 a, double s) => new V3(a.X * s, a.Y * s, a.Z * s);
        public static V3 operator /(V3 a, double s) => new V3(a.X / s, a.Y / s, a.Z / s);

        public double Dot(V3 o) => X * o.X + Y * o.Y + Z * o.Z;
        public V3 Cross(V3 o) => new V3(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Normalized() { double l = Length; return l > 0 ? this / l : this; }
        public V3 Lerp(V3 to, double t) => this + (to - this) * t;
        /// <summary>Module boundary conversion, double V3 (procedural geometry) <-> float Kvartal.Contracts.Vec3.</summary>
        public Vec3 ToContract() => new Vec3((float)X, (float)Y, (float)Z);
        public static V3 FromContract(Vec3 v) => new V3(v.X, v.Y, v.Z);
        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }

    /// <summary>3×3 basis columns give transformed X, Y, Z axes like Godot's <c>Basis.x/y/z</c>.</summary>
    public readonly struct Basis3
    {
        public readonly V3 X, Y, Z;
        public Basis3(V3 x, V3 y, V3 z) { X = x; Y = y; Z = z; }

        public static readonly Basis3 Identity = new Basis3(new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1));

        static Basis3 FromRows(double a, double b, double c, double d, double e, double f, double g, double h, double i) =>
            new Basis3(new V3(a, d, g), new V3(b, e, h), new V3(c, f, i));

        /// <summary>Matrix rows (m[row][column]).</summary>
        double M(int row, int col)
        {
            V3 c = col == 0 ? X : col == 1 ? Y : Z;
            return row == 0 ? c.X : row == 1 ? c.Y : c.Z;
        }

        public static Basis3 operator *(Basis3 a, Basis3 b)
        {
            double[] r = new double[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    r[i * 3 + j] = a.M(i, 0) * b.M(0, j) + a.M(i, 1) * b.M(1, j) + a.M(i, 2) * b.M(2, j);
            return FromRows(r[0], r[1], r[2], r[3], r[4], r[5], r[6], r[7], r[8]);
        }

        /// <summary>Rotation around Y by angle, like <c>Basis(Vector3.UP, angle)</c>.</summary>
        public static Basis3 RotY(double a)
        {
            double c = Math.Cos(a), s = Math.Sin(a);
            return FromRows(c, 0, s, 0, 1, 0, -s, 0, c);
        }

        public static Basis3 RotX(double a)
        {
            double c = Math.Cos(a), s = Math.Sin(a);
            return FromRows(1, 0, 0, 0, c, -s, 0, s, c);
        }

        /// <summary><c>Basis.from_euler(Vector3(x, y, z))</c> uses Godot 4's default YXZ order.</summary>
        public static Basis3 FromEuler(double x, double y, double z)
        {
            double cx = Math.Cos(x), sx = Math.Sin(x), cy = Math.Cos(y), sy = Math.Sin(y), cz = Math.Cos(z), sz = Math.Sin(z);
            var xm = FromRows(1, 0, 0, 0, cx, -sx, 0, sx, cx);
            var ym = FromRows(cy, 0, sy, 0, 1, 0, -sy, 0, cy);
            var zm = FromRows(cz, -sz, 0, sz, cz, 0, 0, 0, 1);
            return ym * xm * zm;
        }

        /// <summary>Right multiplication by <c>Basis.from_scale</c> in <c>this * from_scale(s)</c> scales columns.</summary>
        public Basis3 ScaleColumns(double sx, double sy, double sz) => new Basis3(X * sx, Y * sy, Z * sz);

        /// <summary>Shortest rotation between unit vectors <paramref name="from"/> and <paramref name="to"/> via <c>Basis(Quaternion(from, to))</c>.</summary>
        public static Basis3 Arc(V3 from, V3 to)
        {
            V3 c = from.Cross(to);
            double d = from.Dot(to);
            double qx, qy, qz, qw;
            // Use (0, 1, 0, 0) for nearly opposite vectors, as in Godot 4.
            if (d < -1 + 1e-5) { qx = 0; qy = 1; qz = 0; qw = 0; }
            else
            {
                double s = Math.Sqrt((1.0 + d) * 2.0);
                double rs = 1.0 / s;
                qx = c.X * rs; qy = c.Y * rs; qz = c.Z * rs; qw = s * 0.5;
            }
            double len2 = qx * qx + qy * qy + qz * qz + qw * qw;
            double k = 2.0 / len2;
            double xs = qx * k, ys = qy * k, zs = qz * k;
            double wx = qw * xs, wy = qw * ys, wz = qw * zs;
            double xx = qx * xs, xy = qx * ys, xz = qx * zs;
            double yy = qy * ys, yz = qy * zs, zz = qz * zs;
            return FromRows(1 - (yy + zz), xy - wz, xz + wy,
                            xy + wz, 1 - (xx + zz), yz - wx,
                            xz - wy, yz + wx, 1 - (xx + yy));
        }

        /// <summary><c>Basis.looking_at(direction, up)</c> points −Z along <paramref name="direction"/>.</summary>
        public static Basis3 LookingAt(V3 direction, V3 up)
        {
            V3 z = -direction.Normalized();
            V3 x = up.Cross(z).Normalized();
            V3 y = z.Cross(x);
            return new Basis3(x, y, z);
        }

        public V3 Mul(V3 v) => X * v.X + Y * v.Y + Z * v.Z;
    }

    /// <summary>Transform with basis and translation, like <c>Transform3D</c>.</summary>
    public readonly struct Xf
    {
        public readonly Basis3 B;
        public readonly V3 O;
        public Xf(Basis3 b, V3 o) { B = b; O = o; }
        public static Xf At(double x, double y, double z) => new Xf(Basis3.Identity, new V3(x, y, z));
        public static Xf At(V3 o) => new Xf(Basis3.Identity, o);

        /// <summary>12 reference values in order of basis columns X, Y, Z and translation.</summary>
        public double[] ToArray() => new[] { B.X.X, B.X.Y, B.X.Z, B.Y.X, B.Y.Y, B.Y.Z, B.Z.X, B.Z.Y, B.Z.Z, O.X, O.Y, O.Z };

        public V3 Apply(V3 p) => B.Mul(p) + O;
        public Vec3 OriginContract => O.ToContract();
    }

    /// <summary>Floating-point color channels like Godot's <c>Color</c>.</summary>
    public readonly struct Rgba
    {
        public readonly float R, G, B, A;
        public Rgba(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }
        public static readonly Rgba Clear = new Rgba(0, 0, 0, 0);

        /// <summary>"#rrggbb" like <c>Color.html</c>.</summary>
        public static Rgba Hex(string hex)
        {
            Rgb8 c = Rgb8.Parse(hex);
            return new Rgba(c.R / 255f, c.G / 255f, c.B / 255f, 1f);
        }

        /// <summary><c>Color.darkened(amount)</c> scales channels by (1 − amount) and preserves alpha.</summary>
        public Rgba Darkened(float amount) => new Rgba(R * (1f - amount), G * (1f - amount), B * (1f - amount), A);

        public float[] ToArray() => new[] { R, G, B, A };
    }
}
