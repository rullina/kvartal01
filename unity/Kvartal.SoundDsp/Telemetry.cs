using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.SoundDsp
{
    public struct WheelState
    {
        public bool Touching;
        public int Surface;       // 0 асфальт, 1 мокрое, 2 трава, 3 гравий (drive/surfaces.gd)
        public double LoadN;
        public double SlipAngle;
        public double Slip;
        public double SlipRatio;
        public Vec3 Hub;
        public double Travel;
    }

    /// <summary>Что звук читает у машины (в Godot — поля `car` в `audio.gd.drive`).</summary>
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
        /// <summary>linear_velocity.slide(basis.y).length(): скорость вдоль поверхности, м/с.</summary>
        double GroundSpeed { get; }
        IReadOnlyList<WheelState> Wheels { get; }
    }
}
