using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fire
{
    /// <summary>
    /// School fire simulation (school_fire.gd logic without nodes or physics).
    /// The host (Unity wrapper) builds cells, provides visibility checks and subscribes to
    /// <see cref="CellStepped"/> to damage surfaces. Uses School world coordinates.
    /// </summary>
    public sealed class FireSim : IBlastable
    {
        public const double PlumeRadius = 1.7;
        public const double PlumeHeat = 70.0;
        public const int MaxBlasts = 16;
        public const double BottleHeat = 250.0;
        public const double DraftPerWindow = 0.65;

        public readonly FireGrid Grid = new FireGrid();
        public readonly SmokeModel Smoke;
        /// <summary>Ceiling finish by room, heated by the rising plume.</summary>
        public readonly Dictionary<string, List<FireCell>> Ceilings = new Dictionary<string, List<FireCell>>();
        /// <summary>Draft per room. A broken window draws air inward.</summary>
        public readonly Dictionary<string, Vector3> Drafts = new Dictionary<string, Vector3>();

        /// <summary>Pre-step work such as synchronizing furniture and bodies.</summary>
        public Action BeforeStep;
        /// <summary>Whether a ray from the blast reaches the cell. The surface itself does not obstruct it.</summary>
        public Func<Vector3, FireCell, bool> BlastVisible;
        /// <summary>Whether heat can pass between cells in different rooms (ray test). Null means always clear.</summary>
        public Func<FireCell, FireCell, bool> CrossRoomClear;
        /// <summary>Called to apply damage for each cell burning at the start of the step.</summary>
        public Action<FireCell> CellStepped;

        private readonly List<Vector4> _blasts = new List<Vector4>();

        public FireSim(IEnumerable<FireRoom> rooms, IEnumerable<SmokeOpening> openings)
        {
            Smoke = new SmokeModel(rooms, openings);
        }

        public bool Sleeping =>
            Grid.Warm.IsEmpty && Grid.Burning.IsEmpty && Smoke.Depth.Count == 0 && _blasts.Count == 0;

        public FireCell AddCell(Vector3 p, FireKind kind, string room)
        {
            var cell = Grid.Add(p, kind);
            cell.Room = room;
            return cell;
        }

        /// <summary>Room ceiling finish. Cells must already be registered via <see cref="AddCell"/>.</summary>
        public void SetCeiling(string room, List<FireCell> cells)
        {
            if (cells.Count > 0) Ceilings[room] = cells;
        }

        /// <summary>A slab collapse removes the ceiling beneath that section and any fire on it.</summary>
        public void DropCeiling(Rect2 rect, double y, Action<FireCell> onRemoved = null)
        {
            var area = rect.Grow(0.2f);
            foreach (var list in Ceilings.Values)
            {
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var cell = list[i];
                    if (Math.Abs(cell.Pos.Y - y) < 0.2 && area.HasPoint(new Vector2(cell.Pos.X, cell.Pos.Z)))
                    {
                        Grid.Remove(cell);
                        onRemoved?.Invoke(cell);
                        list.RemoveAt(i);
                    }
                }
            }
        }

        /// <summary>A broken window draws air into the room (out is the window's outward normal).</summary>
        public void BreakWindow(string room, Vector3 outward)
        {
            Drafts.TryGetValue(room, out Vector3 old);
            Drafts[room] = old - outward * (float)DraftPerWindow;
        }

        /// <summary>Blast radius in meters. Accept only if something nearby can heat up, up to 16 blasts per step.</summary>
        /// <summary>Kvartal.Contracts.IBlastable accepts a blast in Godot coordinates.</summary>
        public void ApplyBlast(Vec3 position, double power) => OnBlast(Geo.FromContract(position), Geo.Clamp(power * 1.4, 0.8, 2.2));

        public bool OnBlast(Vector3 pos, double radius)
        {
            if (_blasts.Count < MaxBlasts && Grid.Nearby(pos, radius + 1.8).Count > 0)
            {
                _blasts.Add(new Vector4(pos, (float)radius));
                return true;
            }
            return false;
        }

        /// <summary>Bullet hit on a fuel cylinder or bottle.</summary>
        public void OnBottleHit(FireCell cell) => Grid.Heat(cell, BottleHeat);

        /// <summary>Hot gases rise many meters beyond the neighboring cell layer.</summary>
        private void Lift()
        {
            foreach (var source in Grid.Burning)
            {
                if (source.Kind == FireKind.Ceiling || !Ceilings.TryGetValue(source.Room, out var list)) continue;
                double power = source.Intensity * (source.IsCovering ? 0.5 : 1.0);
                foreach (var cell in list)
                {
                    if (cell.Fuel <= 0.0 || Grid.Burning.Contains(cell)) continue;
                    double rise = cell.Pos.Y - source.Pos.Y;
                    float dx = cell.Pos.X - source.Pos.X, dz = cell.Pos.Z - source.Pos.Z;
                    double span = Math.Sqrt(dx * dx + dz * dz);
                    if (rise < 0.2 || span > PlumeRadius) continue;
                    Grid.Heat(cell, PlumeHeat * power * (1.0 - span / PlumeRadius) / (1.0 + 0.18 * rise * rise) * FireGrid.Step);
                }
            }
        }

        private bool Clear(FireCell a, FireCell b)
        {
            // School rooms are convex. Furniture inside does not block convection.
            if (a.Room.Length > 0 && a.Room == b.Room) return true;
            return CrossRoomClear == null || CrossRoomClear(a, b);
        }

        /// <summary>One 0.2 s step in school_fire._step order.</summary>
        public void Step()
        {
            BeforeStep?.Invoke();
            foreach (var blast in _blasts)
            {
                var pos = new Vector3(blast.X, blast.Y, blast.Z);
                double reach = blast.W + 1.8;
                foreach (var cell in Grid.Nearby(pos, reach))
                {
                    if (BlastVisible == null || BlastVisible(pos, cell))
                    {
                        double dist = Math.Sqrt(Geo.DistanceSquared(pos, cell.Pos));
                        Grid.Heat(cell, (650.0 + 150.0 * blast.W) * (1.0 - dist / reach));
                    }
                }
            }
            _blasts.Clear();
            foreach (var cell in Grid.Burning)
            {
                Drafts.TryGetValue(cell.Room, out Vector3 draft);
                cell.Draft = draft;
            }
            Lift();
            var previous = Grid.Burning.ToArray();
            Grid.Tick(Clear);
            foreach (var cell in previous) CellStepped?.Invoke(cell);
            Smoke.Update(Grid, Drafts);
        }

        /// <summary>Runs 0.2 s steps per physics frame with a capped accumulator.</summary>
        public void Advance(double delta) => Grid.Advance(delta, Step);
    }
}
