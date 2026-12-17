using System;
using System.Collections.Generic;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Пули как снаряды (порт scripts/ballistics.gd). Каждый физический кадр: скорость, гравитация, сопротивление,
    /// луч от прошлой позиции к новой. Попадание: BulletHit у цели; если цель не взяла его на себя,
    /// просит дырку, искры и звук поверхности (событие SurfaceImpact). Эффекты рисуют Fx и Sound, здесь только логика.
    /// Пространство координат как в Godot (правая система, вперёд -Z): адаптер Unity переводит на границе.
    /// </summary>
    public sealed class BulletSimulator
    {
        /// <summary>Пуля живёт не дольше 4 с.</summary>
        public const double MaxAge = 4.0;
        /// <summary>Ниже этой высоты пуля пропадает.</summary>
        public const float MinY = -50f;
        /// <summary>Свист слышен, если пуля прошла ближе 3 м от головы (голова на 1.6 м над ногами).</summary>
        public const float WhizDistance = 3.0f;
        public const float PlayerHeadHeight = 1.6f;
        /// <summary>Источники, чьи пули не задевают игрока и не свистят.</summary>
        public static readonly string[] PlayerSources = { "rifle", "mg", "yarik" };

        readonly List<Bullet> shots = new List<Bullet>();

        public IReadOnlyList<Bullet> Shots => shots;

        /// <summary>Выстрел: origin, источник (signal discharged).</summary>
        public event Action<Vec3, string> Discharged;
        /// <summary>Попадание уже разобрано (signal hit_landed): HUD, звук отметки.</summary>
        public event Action<BulletHitInfo> HitLanded;
        /// <summary>Цель не обработала попадание: поставить дырку, искры и пыль, играть звук поверхности surface.</summary>
        public event Action<BulletHitInfo, string> SurfaceImpact;
        /// <summary>Пуля пролетела близко от головы игрока: позиция ближайшей точки.</summary>
        public event Action<Vec3> Whiz;

        public void Clear() => shots.Clear();

        public Bullet Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer = false)
        {
            var b = new Bullet
            {
                Pos = origin, Vel = velocity, Gravity = gravity, Drag = drag, Damage = damage, Source = source,
                Tracer = tracer, FromPlayer = Array.IndexOf(PlayerSources, source) >= 0,
            };
            shots.Add(b);
            Discharged?.Invoke(origin, source);
            return b;
        }

        /// <summary>Один физический кадр. Пули обходятся с конца, как в оригинале: порядок событий совпадает.</summary>
        public void Step(double dt, IBulletWorld world)
        {
            bool hasPlayer = world.TryGetPlayerPosition(out Vec3 playerPos);
            float fdt = (float)dt;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Bullet s = shots[i];
                s.Age += dt;
                // В GDScript скаляры double, компоненты Vector3 float32: порядок приведений тот же.
                s.Vel = new Vec3(s.Vel.X, (float)(s.Vel.Y - s.Gravity * dt), s.Vel.Z);
                s.Vel = s.Vel * (float)(1.0 - s.Drag * dt);
                Vec3 next = s.Pos + s.Vel * fdt;
                bool hit = world.Raycast(s.Pos, next, s.FromPlayer, out RayHit r);
                if (!s.FromPlayer && !s.Whizzed && hasPlayer) CheckWhiz(s, next, playerPos);
                if (hit)
                {
                    Impact(s, r);
                    shots.RemoveAt(i);
                    continue;
                }
                s.Pos = next;
                if (s.Age > MaxAge || s.Pos.Y < MinY) shots.RemoveAt(i);
            }
        }

        void CheckWhiz(Bullet s, Vec3 next, Vec3 playerPos)
        {
            Vec3 head = playerPos + new Vec3(0f, PlayerHeadHeight, 0f);
            Vec3 seg = next - s.Pos;
            // t считается в double, как все скаляры GDScript.
            double t = Math.Clamp((double)(head - s.Pos).Dot(seg) / Math.Max((double)seg.LengthSquared, 1e-6), 0.0, 1.0);
            Vec3 p = s.Pos + seg * (float)t;
            if (p.DistanceTo(head) < WhizDistance && t < 1.0)
            {
                s.Whizzed = true;
                Whiz?.Invoke(p);
            }
        }

        void Impact(Bullet s, RayHit r)
        {
            var info = new BulletHitInfo
            {
                Position = r.Position, Normal = r.Normal, Velocity = s.Vel, Damage = s.Damage,
                Source = s.Source, Collider = r.Collider, ShapeIndex = r.ShapeIndex,
            };
            bool handled = r.Collider?.Target != null && r.Collider.Target.BulletHit(info);
            if (!handled) SurfaceImpact?.Invoke(info, SurfaceOf(r.Collider));
            HitLanded?.Invoke(info);
        }

        /// <summary>Поверхность для звука: метаданные surface, иначе металл у техники, иначе камень.</summary>
        public static string SurfaceOf(IBulletCollider c)
        {
            if (c != null)
            {
                if (c.SurfaceMeta != null) return c.SurfaceMeta;
                if (c.IsVehicle) return "metal";
            }
            return "stone";
        }
    }
}
