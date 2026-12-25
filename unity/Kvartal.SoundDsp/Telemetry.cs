using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.SoundDsp
{
    public struct WheelState
    {
        public bool Touching;
        public int Surface;       // 0 asphalt, 1 wet, 2 grass, 3 gravel (drive/surfaces.gd)
        public double LoadN;
        public double SlipAngle;
        public double Slip;
        public double SlipRatio;
        public Vec3 Hub;
        public double Travel;
    }

    /// <summary>Vehicle data used by audio (the `car` fields in Godot's `audio.gd.drive`).</summary>
    public interface ICarTelemetry
    {
        int Gear { get; }
        double Rpm { get; }
        double Gas { get; }
        double Shift { get; }
        bool Hand { get; }
        double Brake { get; }
        bool Contacts { get; }
        double Mass { get; }
        /// <summary>Speed along the surface in m/s from linear_velocity.slide(basis.y).length().</summary>
        double GroundSpeed { get; }
        IReadOnlyList<WheelState> Wheels { get; }
    }
}
