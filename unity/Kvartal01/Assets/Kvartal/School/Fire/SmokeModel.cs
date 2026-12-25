using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.School.Fire
{
    /// <summary>
    /// Room smoke layers (fire_fx.gd logic without particles or FogVolume).
    /// Upper layer volume determines its lower boundary and density.
    /// </summary>
    public sealed class SmokeModel
    {
        public const double SmokePerBurn = 0.6;
        /// <summary>Clear air near the floor keeps exits visible until smoke fills the room.</summary>
        public const double ClearZone = 0.9;

        public readonly Dictionary<string, FireRoom> Rooms;
        public readonly Dictionary<string, double> Depth = new Dictionary<string, double>();
        public readonly SmokeFlow Flow;

        public SmokeModel(IEnumerable<FireRoom> rooms, IEnumerable<SmokeOpening> openings)
        {
            Rooms = new Dictionary<string, FireRoom>();
            foreach (var room in rooms) Rooms[room.Name] = room;
            Flow = new SmokeFlow(Rooms, openings);
        }

        public static double Cap(FireRoom room)
        {
            double height = room.Y1 - room.Y0;
            return height > 2.0 ? Math.Max(height - ClearZone, height * 0.5) : height;
        }

        /// <summary>Visible fog density stays at zero while the layer is thinner than 5 cm.</summary>
        public double Density(string room)
        {
            if (!Depth.TryGetValue(room, out double d) || d <= 0.05) return 0.0;
            return Math.Min(1.15, d * 0.43);
        }

        /// <summary>One step adds smoke from burning cells, exchanges it through openings and vents it outside.</summary>
        public void Update(FireGrid grid, IReadOnlyDictionary<string, Vector3> drafts)
        {
            foreach (var cell in grid.Burning)
            {
                if (!Rooms.TryGetValue(cell.Room, out var room)) continue;
                Depth.TryGetValue(cell.Room, out double depth);
                Depth[cell.Room] = Math.Min(Cap(room),
                    depth + cell.Intensity * (cell.IsCeiling ? 0.4 : 1.0) * FireGrid.Step * SmokePerBurn / room.Rect.Area);
            }
            Flow.Exchange(Depth);
            foreach (var name in new List<string>(Depth.Keys))
            {
                Vector3 wind = Vector3.Zero;
                if (drafts != null) drafts.TryGetValue(name, out wind);
                double depth = Math.Min(Depth[name], Cap(Rooms[name]));
                double windLen = Math.Min(Math.Sqrt(Geo.LengthSquared(wind)), 2.0);
                depth -= FireGrid.Step * (0.015 + depth * (0.038 + 0.07 * windLen));
                if (depth <= 0.0)
                {
                    Depth.Remove(name);
                    continue;
                }
                Depth[name] = depth;
            }
        }
    }
}
