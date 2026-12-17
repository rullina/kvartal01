using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fire
{
    /// <summary>
    /// Контакт с пламенем (порт exposure.gd). В точке действует самый горячий источник,
    /// без сложения урона от каждой соседней ячейки. Преграды проверяет хост через <c>visible</c>.
    /// </summary>
    public sealed class FireExposure<TActor> where TActor : class
    {
        public const int Interval = 3;
        public const int MaxBodies = 12;
        public const double ContactRadius = 1.55;
        public const double PlayerDps = 22.0;
        public const double ActorDps = 30.0;
        /// <summary>Секунд игрового времени между проверками контакта.</summary>
        public const double CheckSeconds = FireGrid.Step * Interval;

        public readonly Dictionary<TActor, FireCell> Bodies = new Dictionary<TActor, FireCell>();
        private readonly FireGrid _grid;
        private readonly Func<Vector3, Vector3, bool> _visible;
        private readonly HashSet<TActor> _burned = new HashSet<TActor>();
        public int Elapsed;

        public FireExposure(FireGrid grid, Func<Vector3, Vector3, bool> visible)
        {
            _grid = grid;
            _visible = visible;
        }

        public bool IsBurned(TActor actor) => _burned.Contains(actor);

        /// <summary>Сила огня в точке: 0..1,35, учтены загораживающие преграды.</summary>
        public double Strength(Vector3 p)
        {
            double peak = 0.0;
            foreach (var cell in _grid.Burning)
            {
                float d2 = Geo.DistanceSquared(p, cell.Pos);
                if (d2 > ContactRadius * ContactRadius) continue;
                double heat = (1.0 - Geo.Smoothstep(0.25, 1.55, Math.Sqrt(d2))) * cell.Intensity;
                if (cell.IsCovering) heat *= 0.35;
                if (heat > peak && _visible(cell.Pos, p)) peak = heat;
            }
            return Math.Min(peak, 1.35);
        }

        public static double PlayerDamage(double strength) => PlayerDps * CheckSeconds * strength;
        public static double ActorDamage(double strength) => ActorDps * CheckSeconds * strength;

        /// <summary>Урон огнём по игроку в формате Kvartal.Contracts.DamageInfo.</summary>
        public static DamageInfo PlayerDamageInfo(double strength, Vec3? origin = null) =>
            new DamageInfo(PlayerDamage(strength), DamageKind.Fire, origin, "fire");

        /// <summary>Применить урон огнём к цели Kvartal.Contracts.IFlammable.</summary>
        public static bool ApplyActorFire(IFlammable target, double strength) =>
            target != null && target.ApplyFire(ActorDamage(strength));

        /// <summary>Погибший от огня актёр становится горящим телом (не более 12).</summary>
        public FireCell AddBody(TActor actor, Vector3 p, string room)
        {
            if (_burned.Contains(actor) || Bodies.Count >= MaxBodies) return null;
            var cell = _grid.Add(p, FireKind.Cloth);
            cell.Room = room;
            Bodies[actor] = cell;
            _grid.Heat(cell, 300.0);
            return cell;
        }

        public void Forget(TActor actor)
        {
            if (Bodies.TryGetValue(actor, out var cell))
            {
                _grid.Remove(cell);
                Bodies.Remove(actor);
            }
        }

        /// <summary>Тела следуют за хитбоксами; выгоревшее тело помечается и забывается.</summary>
        public void FollowBodies(Func<TActor, (bool exists, bool alive, Vector3 pos, string room)> probe)
        {
            foreach (var actor in new List<TActor>(Bodies.Keys))
            {
                var cell = Bodies[actor];
                if (cell.Fuel <= 0.0)
                {
                    _burned.Add(actor);
                    Forget(actor);
                    continue;
                }
                var state = probe(actor);
                if (!state.exists || state.alive)
                {
                    Forget(actor);
                    continue;
                }
                _grid.Move(cell, state.pos);
                cell.Room = state.room;
                if (!_grid.Burning.Contains(cell)) _grid.Heat(cell, 300.0);
            }
        }

        /// <summary>Непрозрачность дымной завесы перед камерой: 0..0,74.</summary>
        public static double VeilAlpha(double eyeY, double roomTop, double smokeDepth)
        {
            double baseLevel = roomTop - smokeDepth;
            return Geo.Smoothstep(baseLevel - 0.15, baseLevel + 0.45, eyeY) * 0.74;
        }
    }
}
