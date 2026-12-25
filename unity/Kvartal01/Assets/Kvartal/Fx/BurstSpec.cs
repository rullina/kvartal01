using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Fx
{
    /// <summary>
    /// One-shot particle burst (cfg dictionary for <c>VehFx.burst</c>). Field names and defaults
    /// match GDScript cfg.get(...). Derive CPUParticles3D settings from these fields.
    /// </summary>
    public sealed class BurstSpec
    {
        public double AmountF = 10;
        public double Life = 1.0, Rand = 0.4, Explode = 0.95, Size = 1.0;
        public FxMat Mat = FxMat.Smoke;
        public double GrowA = 1.0, GrowB = 1.0;
        public double VelMin = 1.0, VelMax = 3.0;
        public double Spread = 180.0;
        public Vector3 Dir = Vector3.UnitY;
        public Vector3 Gravity = Vector3.Zero;
        public double DampMin, DampMax;
        public ColorRamp Ramp;
        public double? Box;
        public double? Ring;
        public double Flatness;
        public double ScaleMin = 0.7;
        public double Spin = 30.0;
        public double Delay;
        public bool Local;

        public const double Randomness = 0.5;
        public const double ScaleMax = 1.0;

        /// <summary>Particle count is int(amount), minimum 1.</summary>
        public int Amount { get { return Math.Max(1, (int)AmountF); } }

        /// <summary>Quad size = size × maximum growth. Normalize the scale curve to that maximum.</summary>
        public double QuadSize { get { return Size * Math.Max(GrowA, GrowB); } }

        /// <summary>Lifetime scale curve grows from GrowA to GrowB at points 0 / 0.35 / 1.</summary>
        public FxCurve ScaleCurve
        {
            get
            {
                double top = Math.Max(GrowA, GrowB);
                return new FxCurve((0.0, GrowA / top), (0.35, (GrowA + (GrowB - GrowA) * 0.7) / top), (1.0, GrowB / top));
            }
        }

        public EmissionShape Shape { get { return Ring.HasValue ? EmissionShape.Ring : (Box.HasValue ? EmissionShape.Sphere : EmissionShape.Point); } }
        public double SphereRadius { get { return Box ?? 0.0; } }
        public double RingRadius { get { return Ring ?? 0.0; } }
        public double RingInner { get { return (Ring ?? 0.0) * 0.6; } }
        public const double RingHeight = 0.2;

        /// <summary>Emit immediately unless the Delay timer defers emission.</summary>
        public bool StartsEmitting { get { return Delay <= 0.0; } }

        /// <summary>Seconds from creation to particle node removal.</summary>
        public double FreeAfter { get { return Delay + Life * (1.0 + Rand) + 0.5; } }
    }

    /// <summary>Burst position relative to the explosion center or ground height.</summary>
    public sealed class PlacedBurst
    {
        public BurstSpec Spec;
        public Vector3 Offset;
        public bool OnGround;           // x and z relative to center, y = ground + GroundLift
        public double GroundLift;

        public Vec3 Position(Vec3 center, double groundY) =>
            FxLib.ToContract(Position(FxLib.FromContract(center), groundY));

        public Vector3 Position(Vector3 center, double groundY)
        {
            if (OnGround) return new Vector3(center.X, (float)(groundY + GroundLift), center.Z);
            return center + Offset;
        }
    }

    /// <summary>Continuous particle source (burner smoke and fire or burning debris).</summary>
    public sealed class EmitterSpec
    {
        public int Amount;
        public double Lifetime, Rand;
        public double QuadSize;
        public Vector3 Direction = Vector3.UnitY;
        public double Spread, VelMin, VelMax;
        public Vector3 Gravity;
        public double DampMin, DampMax;
        public FxCurve ScaleCurve;
        public double AngleMin = -180.0, AngleMax = 180.0;
        public double SpinMin, SpinMax;
        public EmissionShape Shape = EmissionShape.Point;
        public double SphereRadius;
        public bool Local;
        public FxMat Mat;
        public ColorRamp Ramp;
    }
}
