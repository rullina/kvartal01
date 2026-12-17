using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Doors
{
    /// <summary>Что выбитая створка отдаёт хосту: начальные скорости летящего полотна (RigidBody, 14 кг, 40 с).</summary>
    public struct KnockResult
    {
        public Vec3 LinearVelocity;
        public Vec3 AngularVelocity;
    }

    /// <summary>
    /// scripts/school/door_leaf.gd как конечный автомат без сцены: закрыта, открывается, открыта, закрывается, выбита.
    /// Створка поворачивается на петлях (разгон и торможение, smootherstep), откидывается от открывшего; закрывающаяся
    /// створка стоит, пока игрок в полосе двери; распахнутая — «призрак» (слой GhostLayer). Меши, коллайдеры и частицы — на хосте.
    /// </summary>
    public sealed class DoorLeaf : ISurface
    {
        public static readonly double OpenAngle = 105.0 * Math.PI / 180.0;
        public const double SwingTimeOpen = 0.8;     // с на полный поворот на 105°
        public const double SwingTimeClose = 0.65;
        public const int SolidLayer = 1 << (CollisionLayers.World - 1);
        public const int GhostLayer = 1 << (CollisionLayers.DoorGhost - 1);        // слой распахнутой створки: ничего не толкает, но луч F её находит

        public string SurfaceMeta => SurfaceKinds.Wood;
        public bool IsVehicle => false;

        public double Hp = 160.0;
        public bool Knocked;
        public double Width = 1.0;
        public double Height = 2.15;
        public Basis3 BasisW = Basis3.Identity;
        public Xf ClosedXf = new Xf(Basis3.Identity, Vec3.Zero);
        public Xf GlobalTransform = new Xf(Basis3.Identity, Vec3.Zero);
        public Vec3 Hinge = Vec3.Zero;               // мировая точка петель (край створки со стороны −X)
        public double Angle;                          // текущий угол поворота вокруг петель
        public double Target;
        public int CollisionLayer = SolidLayer;

        double _from;
        double _t = 1.0;                              // прогресс движения 0..1 (1 — стоит)
        double _dur = 0.7;

        /// <summary>SchoolDoorLeaf.make: pos — низ проёма в мире, b — базис, w и h — размер проёма. Створка чуть меньше проёма.</summary>
        public static DoorLeaf Make(Vec3 pos, Basis3 b, double w, double h)
        {
            var d = new DoorLeaf();
            d.Width = w - 0.04;
            d.Height = h - 0.03;
            d.BasisW = b;
            d.ClosedXf = new Xf(b, pos + new Vec3(0f, (float)(h * 0.5), 0f));
            d.GlobalTransform = d.ClosedXf;
            d.Hinge = d.ClosedXf.Mul(new Vec3((float)(-d.Width * 0.5), 0f, 0f));
            return d;
        }

        public bool IsOpen { get { return Math.Abs(Target) > 0.01; } }

        public bool IsMoving { get { return _t < 1.0 || Math.Abs(Angle - Target) > 0.002; } }

        /// <summary>Прогресс текущего движения 0…1 и его длительность (для тестов и отладки).</summary>
        public double Progress { get { return _t; } }
        public double Duration { get { return _dur; } }

        /// <summary>Повернуть створку на петлях: transform = поворот вокруг вертикали через точку петель · закрытое положение.</summary>
        public void SetAngle(double a)
        {
            Angle = a;
            Basis3 r = Basis3.AroundY(a);
            // Transform3D(R, hinge) * Transform3D(I, -hinge) * closed
            Vec3 moved = ClosedXf.Origin - Hinge;
            GlobalTransform = new Xf(r.Mul(ClosedXf.Basis), r.Mul(moved) + Hinge);
        }

        /// <summary>Сразу открыть/закрыть без звука и анимации (начальное состояние при постройке школы).</summary>
        public void OpenNow(Vec3 from)
        {
            Vec3 n = ClosedXf.Basis.Z;
            Target = n.Dot(from - Hinge) > 0.0f ? OpenAngle : -OpenAngle;
            _t = 1.0;
            SetAngle(Target);
            UpdateLayer();
        }

        public void CloseNow()
        {
            Target = 0.0;
            _t = 1.0;
            SetAngle(0.0);
            UpdateLayer();
        }

        /// <summary>Закрытая и движущаяся створка твёрдая; распахнутая — «призрак»: ИИ без навигации ходит по прямой и застревал бы на ней.</summary>
        void UpdateLayer()
        {
            CollisionLayer = (IsOpen && !IsMoving) ? GhostLayer : SolidLayer;
        }

        /// <summary>Открыть или закрыть. from — откуда открывают: створка уходит на противоположную сторону от него.</summary>
        public void Toggle(Vec3 from, IDoorHost host)
        {
            if (Knocked)
                return;
            CollisionLayer = SolidLayer;
            if (IsOpen)
            {
                Go(0.0, SwingTimeClose);
                host.Play("door_creak", GlobalTransform.Origin, -2.0);
            }
            else
            {
                Vec3 n = ClosedXf.Basis.Z;
                float side = n.Dot(from - Hinge);
                Go(side > 0.0f ? OpenAngle : -OpenAngle, SwingTimeOpen);
                host.Play("door_open", GlobalTransform.Origin, -3.0);
            }
        }

        /// <summary>Начать плавное движение к углу a; время пропорционально оставшемуся пути.</summary>
        void Go(double a, double fullTime)
        {
            _from = Angle;
            Target = a;
            _t = 0.0;
            _dur = Math.Max(0.2, fullTime * Math.Abs(a - Angle) / OpenAngle);
        }

        /// <summary>Открыть, если закрыта (для тех, кто идёт сквозь дверь: бойцы, Ярик). Закрытую рукой игрока не трогаем.</summary>
        public bool OpenFor(Vec3 from, IDoorHost host)
        {
            if (Knocked || IsOpen || IsMoving)
                return false;
            Toggle(from, host);
            return true;
        }

        /// <summary>Идущий из точки pos со скоростью v (в плоскости) через ближайшие ahead метров упрётся в эту створку.</summary>
        public bool WalkerAhead(Vec3 pos, Vec3 v, double ahead)
        {
            Vec3 l = GlobalTransform.ToLocal(pos);
            if (l.Y < -Height * 0.5 - 0.6 || l.Y > Height * 0.5 - 0.3)
                return false;                         // ноги идущего на этом этаже
            if (Math.Abs(l.Z) > ahead || Math.Abs(l.X) > Width * 0.5 + 0.3)
                return false;
            Vec3 lv = GlobalTransform.Basis.InverseMul(v);
            return l.Z * lv.Z < -0.05f;               // движется к плоскости створки
        }

        /// <summary>Чтобы закрывающейся дверью не сдвинуть и не заклинить игрока: пока он в её полосе, створка стоит.</summary>
        public bool Blocked(IEnumerable<Vec3> players)
        {
            foreach (Vec3 p in players)
            {
                Vec3 l = GlobalTransform.ToLocal(p + new Vec3(0f, 0.9f, 0f));
                if (Math.Abs(l.Z) < 0.5 && Math.Abs(l.X) < Width * 0.5 + 0.1 && Math.Abs(l.Y) < Height * 0.5 + 0.1)
                    return true;
            }
            return false;
        }

        /// <summary>_physics_process: один шаг движения створки.</summary>
        public void PhysicsStep(double dt, IEnumerable<Vec3> players, IDoorHost host)
        {
            if (Knocked || _t >= 1.0)
                return;                               // стоит (угол может задать внешний код, например тест)
            if (Target == 0.0 && Blocked(players))
                return;
            _t = Math.Min(1.0, _t + dt / _dur);
            double k = _t * _t * _t * (_t * (_t * 6.0 - 15.0) + 10.0);   // smootherstep: мягкий старт и остановка
            SetAngle(Lerp(_from, Target, k));
            if (_t >= 1.0)
            {
                SetAngle(Target);
                if (Target == 0.0)
                    host.Play("door_shut", GlobalTransform.Origin, -2.0);
                UpdateLayer();
            }
        }

        static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

        /// <summary>Попадание пули: урон по умолчанию 30; при hp ≤ 0 дверь выбивается по направлению пули. false: дырку рисует Ballistics.</summary>
        /// <summary>Попадание пули по общему контракту <see cref="BulletHitInfo"/> (Kvartal.Contracts).</summary>
        public bool BulletHit(BulletHitInfo info, IDoorHost host, IRandom random, out KnockResult knock)
        {
            if (info == null)
            {
                knock = default(KnockResult);
                return false;
            }
            return BulletHit(info.Damage, info.Position, info.Velocity, host, random, out knock);
        }

        public bool BulletHit(double damage, Vec3 position, Vec3 velocity, IDoorHost host, IRandom random, out KnockResult knock)
        {
            knock = default(KnockResult);
            if (Knocked)
                return false;
            Hp -= damage;
            host.Chips(position, 6);
            if (Hp <= 0.0)
                knock = KnockOut(velocity.Normalized(), host, random);
            return false;
        }

        /// <summary>Выбить дверь: створка летит по dir (или по нормали к стене), падает в коридор. Уже выбитая возвращает нули.</summary>
        public KnockResult KnockOut(Vec3 dir, IDoorHost host, IRandom random)
        {
            if (Knocked)
                return default(KnockResult);
            Knocked = true;
            if (dir.Length < 0.1f)
                dir = -BasisW.Z * 1.0f;
            var r = new KnockResult();
            Vec3 flat = new Vec3(dir.X, 0f, dir.Z).Normalized();
            r.LinearVelocity = flat * (float)random.RandfRange(5.0, 8.0) + new Vec3(0f, 1.5f, 0f);
            float ax = (float)random.RandfRange(-2.0, 2.0), ay = (float)random.RandfRange(-1.0, 1.0), az = (float)random.RandfRange(-3.0, 3.0);
            r.AngularVelocity = new Vec3(ax, ay, az);
            host.Chips(GlobalTransform.Origin, 24);
            host.Play("fence", GlobalTransform.Origin, 2.0);
            host.Shake(0.15);
            return r;
        }
    }
}
