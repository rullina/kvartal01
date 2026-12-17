using System;
using System.Collections.Generic;
using Kvartal.Core.Ballistics;

namespace Kvartal.Vehicles.Police
{
    /// <summary>Параметры вида машины, которые в Godot лежали в vehicle_models.gd.</summary>
    public sealed class CarSpec
    {
        public string Kind;
        public double Cruise;
        public double EngineHits;
        public double WheelRadius;
        public double DoorOpen;
        public bool Armored;
        /// <summary>Сила взрыва (Explosion.spawn).</summary>
        public double ExplosionPower;
        /// <summary>Зона каждой коллизионной формы по индексу (BulletHitInfo.ShapeIndex): engine, body, wheel.</summary>
        public string[] ShapeZones;

        public static CarSpec Uaz() => new CarSpec
        {
            Kind = "uaz", Cruise = 13.0, EngineHits = 3.0, WheelRadius = 0.435, DoorOpen = 1.05, Armored = false, ExplosionPower = 1.35,
            ShapeZones = new[] { "engine", "body", "wheel", "wheel" },
        };

        public static CarSpec Swat() => new CarSpec
        {
            Kind = "swat", Cruise = 11.0, EngineHits = 5.0, WheelRadius = 0.5, DoorOpen = 1.7, Armored = true, ExplosionPower = 1.6,
            ShapeZones = new[] { "engine", "body", "wheel", "wheel" },
        };

        public static CarSpec For(string kind) => kind == "swat" ? Swat() : Uaz();
    }

    /// <summary>
    /// Полицейская машина: УАЗ ППС ("uaz") или броневик SWAT ("swat"). Чистая модель vehicle.gd без узлов:
    /// езда по пути с разгоном и торможением, клевок носом, двери на остановке, попадания по мотору
    /// (дым, огонь, взрыв), подброс остова. Вперёд = −Z, позиция — точка на земле под центром.
    /// Свет мигалок, звук и осколки делает адаптер по событиям.
    /// </summary>
    public sealed class PoliceCar
    {
        public const double Accel = 6.0;
        public const double Brake = 7.5;

        /// <summary>Вес попадания по мотору от источника (HIT_WEIGHT). Прочие источники (NPC) машину не портят.</summary>
        public static double HitWeight(string source)
        {
            switch (source)
            {
                case "rifle": return 1.0;
                case "mg": return 0.5;
                default: return 0.0;
            }
        }

        readonly IRandom rnd;
        readonly ICarEnvironment env;
        BezierPath curve;

        public CarSpec Spec { get; }
        public string Kind => Spec.Kind;
        public bool Armored => Spec.Armored;
        public int Index;
        public bool GroundSnap;

        public double Cruise;
        public double EngineHits;
        public bool IsExploded { get; private set; }
        public bool Moving { get; private set; }
        public bool Stopped { get; private set; }
        public double Speed;
        public double Dist;
        public double PathLength { get; private set; }
        public double Yaw;
        public double FlashClock;
        public double DoorAngle;
        public double PitchV;
        public double Pitch;
        public double WheelSpin;
        public Vec3 Position;

        // остов
        public double WreckVy;
        public double WreckHop;
        public double WreckPitch;
        public double WreckRoll;

        /// <summary>Выход на конечную точку пути.</summary>
        public event Action Arrived;
        /// <summary>Взрыв (один раз): огненный шар, капот, двери и два колеса летят, остов горит ~46 с.</summary>
        public event Action<PoliceCar> Exploded;
        /// <summary>Попадание по мотору: накопленный вес попаданий.</summary>
        public event Action<PoliceCar, double> EngineDamaged;
        /// <summary>Эффект попадания (искры, звук, дым).</summary>
        public event Action<CarFx, BulletHitInfo> Effect;

        public PoliceCar(CarSpec spec, IRandom random, ICarEnvironment environment = null, int index = 0)
        {
            Spec = spec; rnd = random; env = environment; Index = index;
            Cruise = spec.Cruise;
        }

        public PoliceCar(string kind, IRandom random, ICarEnvironment environment = null, int index = 0)
            : this(CarSpec.For(kind), random, environment, index) { }

        /// <summary>Ехать по точкам (мировые координаты, на земле). Последняя точка — место остановки.</summary>
        public void DrivePath(IReadOnlyList<Vec3> points, double cruiseSpeed = -1.0)
        {
            if (IsExploded || points.Count < 2) return;
            if (cruiseSpeed > 0.0) Cruise = cruiseSpeed;
            curve = new BezierPath(points);
            PathLength = curve.Length;
            Dist = 0.0;
            Speed = Cruise * 0.6;
            Moving = true; Stopped = false;
            DoorAngle = 0.0;
            Position = points[0];
            Vec3 d = points[1] - points[0];
            Yaw = Math.Atan2(-(double)d.X, -(double)d.Z);
        }

        /// <summary>Поставить машину без движения (точка, курс в радианах: 0 = смотрит в −Z).</summary>
        public void Park(Vec3 at, double heading)
        {
            Position = at; Yaw = heading;
            Moving = false; Stopped = true; Speed = 0.0;
        }

        /// <summary>Положение кузова по высоте при подбросе остова (sway.position.y).</summary>
        public double SwayY => WreckHop;

        /// <summary>Мигалка: true — горит красная, false — синяя (_lights).</summary>
        public bool RedPhase => (int)Math.Floor((FlashClock + Index * 0.23) * 11.0) % 2 == 0;

        /// <summary>Пульс яркости мигалок 0.35…1.</summary>
        public double LightPulse => 0.35 + 0.65 * Math.Abs(Math.Sin((FlashClock + Index * 0.15) * 22.0));

        public void Step(double dt)
        {
            FlashClock += dt;
            if (IsExploded) { Wreck(dt); return; }
            if (Moving) Drive(dt);
            Doors(dt);
        }

        void Drive(double dt)
        {
            double left = PathLength - Dist;
            double vStop = Math.Sqrt(Math.Max(0.0, 2.0 * Brake * left));
            double target = Math.Min(Cruise, vStop);
            if (Speed < target) Speed = Math.Min(target, Speed + Accel * dt);
            else Speed = Math.Max(target, Speed - Brake * 1.4 * dt);
            // как в оригинале: prev_speed берётся после обновления скорости, поэтому decel всегда 0
            double prevSpeed = Speed;
            Dist = Math.Min(PathLength, Dist + Speed * dt);
            Vec3 p = curve.Sample(Dist);
            Vec3 ahead = curve.Sample(Math.Min(PathLength, Dist + 2.0));
            if (GroundSnap && env != null) p = p.WithY((float)env.GroundY(p, p.Y));
            Vec3 dir = ahead - curve.Sample(Math.Max(0.0, Dist - 0.5));
            float flat = (float)Math.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
            if (flat > 0.05)
            {
                double want = Math.Atan2(-(double)dir.X, -(double)dir.Z);
                Yaw = PMath.LerpAngle(Yaw, want, 1.0 - Math.Exp(-dt * 6.0));
            }
            Position = p;
            WheelSpin += Speed * dt / Spec.WheelRadius;
            // клевок носом при торможении
            double decel = (prevSpeed - Speed) / Math.Max(dt, 1e-4);
            PitchV += (-(PMath.Clamp(decel, -3, 8) * 0.004) - Pitch) * 40.0 * dt;
            PitchV *= Math.Exp(-dt * 6.0);
            Pitch += PitchV * dt;
            if (left < 0.05 || (Speed < 0.05 && left < 1.0)) Stop();
        }

        void Stop()
        {
            Moving = false; Stopped = true; Speed = 0.0;
            PitchV -= 0.25;
            Arrived?.Invoke();
        }

        void Doors(double dt)
        {
            double want = Stopped ? Spec.DoorOpen : 0.0;
            DoorAngle = PMath.MoveToward(DoorAngle, want, dt * 2.2);
        }

        /// <summary>
        /// Попадание пули (то, что вызывает Ballistics). Мотор: дым → огонь → взрыв.
        /// true — машина обработала попадание сама (броня или взрыв), дырка не нужна.
        /// Зона берётся по индексу формы столкновения и записывается в info.Zone.
        /// </summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (IsExploded) return false;
            double w = HitWeight(info.Source ?? "");
            string zone = "body";
            var zones = Spec.ShapeZones;
            if (zones != null && info.ShapeIndex >= 0 && info.ShapeIndex < zones.Length) zone = zones[info.ShapeIndex];
            info.Zone = zone;
            if (Spec.Armored)
            {
                // броня: искры и рикошет, без урона (SWAT не взрывается)
                Effect?.Invoke(CarFx.ArmorSpark, info);
                return true;
            }
            if (zone == "engine" && w > 0.0)
            {
                info.IsTarget = true;
                EngineHits += w;
                EngineDamaged?.Invoke(this, EngineHits);
                Effect?.Invoke(CarFx.EngineHit, info);
                if (EngineHits >= Spec.EngineHits)
                {
                    Explode();
                    return true;
                }
            }
            else
            {
                Effect?.Invoke(CarFx.BodyHit, info);
            }
            return false;
        }

        /// <summary>Взрыв машины (один раз). Бронированная взрывается только с force.</summary>
        public void Explode(bool force = false)
        {
            if (IsExploded || (Spec.Armored && !force)) return;
            IsExploded = true;
            Moving = false; Stopped = true; Speed = 0.0;
            // подброс остова
            WreckVy = 3.4;
            WreckPitch = rnd.Range(-0.11, 0.11);
            WreckRoll = rnd.Range(-0.12, 0.12);
            Exploded?.Invoke(this);
        }

        void Wreck(double dt)
        {
            if (WreckHop > 0.0 || WreckVy > 0.0)
            {
                WreckVy -= dt * 14.0;
                WreckHop = Math.Max(0.0, WreckHop + WreckVy * dt);
                if (WreckHop == 0.0) WreckVy = 0.0;
            }
        }
    }
}
