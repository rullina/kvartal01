#if KVARTAL_ONE_MAP
using System;

namespace Kvartal.Game
{
    // Metres in a single immutable road frame. Both vehicles read the same
    // field. No timestamps, render frame indices, GPU readbacks or collider IDs.
    internal sealed class MudSoil
    {
        internal const int Nx = 160, Nz = 224, Row = Nx + 1, Count = Row * (Nz + 1);
        internal const float Cell = 1f / 16;
        const double Interval = .04625; // four pressure samples per tread print
        const float Radius = .142f, Shoulder = .209f;
        struct Trail
        {
            public bool Valid;
            public float X, Z;
            public int Phase;
            public double Carry;
        }
        readonly Trail[] paths = new Trail[8];
        readonly float[] cuts = new float[Count], ridges = new float[Count];
        internal readonly float[] Cover = new float[Count];
        internal int MinX, MaxX, MinZ, MaxZ;
        internal bool Dirty => MaxX >= MinX;
        internal int Deposits { get; private set; }
        internal float Peak { get; private set; }
        internal Action<float,float,float,float> Print;

        internal MudSoil() => Acknowledge();

        internal void Acknowledge()
        {
            MinX = Nx;
            MinZ = Nz;
            MaxX = MaxZ = -1;
        }

        internal void Clear()
        {
            Array.Clear(paths, 0, paths.Length);
            Array.Clear(cuts, 0, Count);
            Array.Clear(ridges, 0, Count);
            Peak = Deposits = MinX = MinZ = 0;
            MaxX = Nx;
            MaxZ = Nz;
        }

        internal float Read(float x, float z) => Sample(cuts, x, z);
        internal static float Sample(float[] field, float x, float z)
        {
            x = x / Cell + Nx / 2;
            z = z / Cell + Nz / 2;
            if (x < 0 || x >= Nx || z < 0 || z >= Nz) return 0;
            int i = (int)x, j = (int)z, k = j * Row + i;
            float u = x - i, v = z - j;
            return (field[k] * (1-u) + field[k+1] * u) * (1-v)
                + (field[k+Row] * (1-u) + field[k+Row+1] * u) * v;
        }

        // The asphalt mesh remains opaque below this thin overlay. Leave a film
        // above it and pile displaced material up into two narrow shoulders.
        internal float Relief(int k, float thickness) =>
            .014f * ridges[k] - Math.Min(.032f * cuts[k], Math.Max(0, thickness - .004f));

        internal void Break(int wheel) => paths[wheel] = default;

        internal void Travel(int wheel, float x, float z, float wet, float loadN,
            float speed, float slip, float dt)
        {
            if (dt <= 0) return;
            ref Trail p = ref paths[wheel];
            if (wet < .02f || loadN < 40)
            {
                p = default;
                return;
            }
            double dx = x - p.X, dz = z - p.Z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            if (!p.Valid || distance > Math.Min(1.6, .06 + 45 * dt))
                p = new Trail { Valid = true };
            else if (distance > 0 && Math.Abs(speed) > .035f)
            {
                float pressure = Math.Min(1.45f, (float)Math.Sqrt(loadN / 3000f));
                float dose = wet * pressure * (.124f + .026f * Math.Min(1, Math.Abs(slip) / 4));
                double along = Interval - p.Carry;
                while (along <= distance)
                {
                    float px = p.X + (float)(dx * along / distance);
                    float pz = p.Z + (float)(dz * along / distance);
                    if (Sample(Cover, px, pz) > .02f)
                    {
                        Press(px, pz, dose);
                        if (++p.Phase == 4)
                        {
                            p.Phase = 0;
                            Print?.Invoke(px, pz, (float)(dx / distance), (float)(dz / distance));
                        }
                    }
                    along += Interval;
                }
                p.Carry = distance + Interval - along;
            }
            p.X = x;
            p.Z = z;
        }

        void Press(float x, float z, float dose)
        {
            int cx = (int)(x / Cell + Nx / 2), cz = (int)(z / Cell + Nz / 2);
            int x0 = Math.Max(0,cx-3), x1 = Math.Min(Nx,cx+4);
            int z0 = Math.Max(0,cz-3), z1 = Math.Min(Nz,cz+4);
            for (int j = z0; j <= z1; j++)
            for (int i = x0; i <= x1; i++)
            {
                int k = j * Row + i;
                if (Cover[k] < .02f) continue;
                float a = (i - Nx/2) * Cell - x, b = (j - Nz/2) * Cell - z;
                float r2 = a*a + b*b;
                if (r2 >= Shoulder * Shoulder) continue;
                float weight = dose * Math.Min(1, Cover[k] * 3);
                if (r2 < Radius * Radius)
                {
                    float f = 1 - r2 / (Radius * Radius);
                    cuts[k] += (1 - cuts[k]) * weight * f * f;
                    Peak = Math.Max(Peak, cuts[k]);
                }
                else
                {
                    float t = (r2 - Radius * Radius) / (Shoulder * Shoulder - Radius * Radius);
                    ridges[k] += (1 - ridges[k]) * weight * t * (1 - t) * 2;
                }
            }
            MinX = Math.Min(MinX, x0);
            MinZ = Math.Min(MinZ, z0);
            MaxX = Math.Max(MaxX, x1);
            MaxZ = Math.Max(MaxZ, z1);
            Deposits++;
        }
    }
}
#endif
