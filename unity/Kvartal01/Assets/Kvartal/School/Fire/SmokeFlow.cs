using System;
using System.Collections.Generic;

namespace Kvartal.School.Fire
{
    /// <summary>Interior opening between two rooms (port of SmokeFlow.Opening).</summary>
    public sealed class SmokeOpening
    {
        public string A = "";
        public string B = "";
        public double Top;
        public double Height;
        public double Width;
        /// <summary>Open fraction (0..1). Null means no door leaf and always open.</summary>
        public Func<double> Aperture;

        /// <summary>sin(|angle|), capped at 90°. A missing or dislodged door leaf counts as fully open.</summary>
        public static double LeafAperture(double angle, bool knocked)
        {
            if (knocked) return 1.0;
            return Math.Sin(Math.Min(Math.Abs(angle), Math.PI * 0.5));
        }

        public double CurrentAperture() => Aperture == null ? 1.0 : Aperture();
    }

    /// <summary>Smoke transfer through standard interior openings. Layer depth in meters from the ceiling (port of smoke_flow.gd).</summary>
    public sealed class SmokeFlow
    {
        /// <summary>In-game flow rate for a one-meter difference.</summary>
        public const double FlowSpeed = 8.0;

        private readonly List<SmokeOpening> _openings;
        private readonly Dictionary<string, FireRoom> _rooms;

        public SmokeFlow(Dictionary<string, FireRoom> rooms, IEnumerable<SmokeOpening> openings)
        {
            _rooms = rooms;
            _openings = new List<SmokeOpening>();
            foreach (var link in openings)
            {
                // As in the original, ignore openings into the same room or an unknown room.
                if (link.A == link.B || link.A.Length == 0 || link.B.Length == 0) continue;
                _openings.Add(link);
            }
        }

        public int OpeningCount => _openings.Count;

        private double Head(string name, SmokeOpening link, Dictionary<string, double> smoke)
        {
            smoke.TryGetValue(name, out double depth);
            double baseLevel = _rooms[name].Y1 - depth;
            return Geo.Clamp(link.Top - baseLevel, 0.0, link.Height);
        }

        public void Exchange(Dictionary<string, double> smoke)
        {
            // Use one snapshot so smoke cannot cross a chain of rooms in a single step.
            var volumes = new Dictionary<string, double>();
            var order = new List<string>();
            foreach (var link in _openings)
            {
                if (!smoke.ContainsKey(link.A) && !smoke.ContainsKey(link.B)) continue;
                double diff = Head(link.A, link, smoke) - Head(link.B, link, smoke);
                double volume = diff * Math.Sqrt(Math.Abs(diff)) * FlowSpeed * link.Width * link.CurrentAperture() * FireGrid.Step;
                if (Math.Abs(volume) < 1e-5) continue; // Godot's is_zero_approx
                Add(volumes, order, link.A, -volume);
                Add(volumes, order, link.B, volume);
            }
            foreach (var name in order)
            {
                var room = _rooms[name];
                double change = volumes[name] / room.Rect.Area;
                smoke.TryGetValue(name, out double depth);
                smoke[name] = Geo.Clamp(depth + change, 0.0, room.Y1 - room.Y0);
            }
        }

        private static void Add(Dictionary<string, double> volumes, List<string> order, string name, double v)
        {
            if (volumes.TryGetValue(name, out double old)) volumes[name] = old + v;
            else { volumes[name] = v; order.Add(name); }
        }
    }
}
