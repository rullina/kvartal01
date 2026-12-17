using System;
using System.Collections.Generic;
using Kvartal.Core.Ballistics;

namespace Kvartal.Vehicles.Police
{
    public enum HeliMode { Idle, Route, Hover, Orbit, Attack, Crash, Wreck }

    /// <summary>Параметры вида вертолёта (CFG из heli.gd и размеры из heli_models.gd).</summary>
    public sealed class HeliSpec
    {
        public string Kind;
        public double Hp;
        public double Rate;
        public int BurstMin, BurstMax;
        public double GapMin, GapMax;
        public double Speed;
        public double Damage;
        public double BurstCap;
        public double Spread;
        public double HitChance;
        public double Flash;
        public double RotorRadius;
        public bool Invulnerable;
        public double OrbitDir;

        public static HeliSpec Police() => new HeliSpec
        {
            Kind = "police", Hp = 10.0, Rate = 12.0, BurstMin = 10, BurstMax = 18, GapMin = 0.9, GapMax = 1.8, Speed = 210.0,
            Damage = 1.0, BurstCap = 4.0, Spread = 0.55, HitChance = 0.05, Flash = 1.5, RotorRadius = 5.35, Invulnerable = false, OrbitDir = -1.0,
        };

        public static HeliSpec Gunship() => new HeliSpec
        {
            Kind = "gunship", Hp = double.PositiveInfinity, Rate = 30.0, BurstMin = 40, BurstMax = 70, GapMin = 1.1, GapMax = 2.0, Speed = 250.0,
            Damage = 0.7, BurstCap = 4.0, Spread = 0.8, HitChance = 0.025, Flash = 1.9, RotorRadius = 8.6, Invulnerable = true, OrbitDir = 1.0,
        };

        public static HeliSpec For(string kind) => kind == "gunship" ? Gunship() : Police();
    }

    /// <summary>Идущая очередь (burst из heli.gd).</summary>
    public sealed class HeliBurst
    {
        public int Left;
        public int Total;
        public Vec3 Start;
        public Vec3 End;
        public double Acc;
        public double Aimed;
    }

    public struct RoutePoint
    {
        public Vec3 P;
        public double V;
        public RoutePoint(Vec3 p, double v) { P = p; V = v; }
    }

    /// <summary>
    /// Вертолёт: "police" (сбиваемый: ~10 попаданий из винтовки или ~50 пуль пулемёта) или "gunship"
    /// (тяжёлый ударный, неуязвимый, миниган по игроку). Чистая модель heli.gd и heli_hitbox.gd без узлов.
    /// Вперёд = −Z узла; Yaw — курс в системе three.js (0 = нос в +Z мира), в узле поворот (−Tilt, Yaw + π, −Bank).
    /// Модель, лучи на землю, наводка пушки и дуло приходят через IHeliEnvironment, эффекты — событиями.
    /// </summary>
    public sealed class PoliceHeli
    {
        public const double Grav = 9.8;

        /// <summary>Множитель урона по зоне (ZONE).</summary>
        public static double ZoneWeight(string zone)
        {
            switch (zone)
            {
                case "engine": return 1.5;
                case "tail": return 2.0;
                default: return 1.0;   // body, boom, wing и неизвестные зоны
            }
        }

        /// <summary>Вес попадания по источнику (WEIGHT): винтовка 1, пуля пулемёта 0.2 (≈50 пуль на 10 HP).</summary>
        public static double HitWeight(string source)
        {
            switch (source)
            {
                case "rifle": return 1.0;
                case "mg": return 0.2;
                default: return 0.0;
            }
        }

        readonly IRandom rnd;
        readonly IHeliEnvironment env;

        public HeliSpec Spec { get; }
        public string Kind => Spec.Kind;

        public double Health;
        public double MaxHealth;
        public bool Invulnerable;
        public bool WeaponsFree = true;
        public bool Alive = true;
        public Vec3 CrashPoint = new Vec3(-42f, 0f, -30f);
        public Vec3 ArenaCenter = new Vec3(-23f, 0f, -21f);

        public HeliMode Mode = HeliMode.Idle;
        public double ModeT;
        public double SimTime;
        public double Phase;
        public Vec3 Position;
        public Vec3 Vel;
        public Vec3 Acc;
        public double Yaw;
        public double YawRate;
        public double Tilt;
        public double Bank;
        public double Rpm = 1.0;
        public double TailSpin = 1.0;
        public int Stage;
        public double OrbitDir;
        public double Theta;
        public double OrbitTime = 8.0;
        public Vec3 AttackPoint;
        public Vec3 AttackSlide;
        public double AttackTime = 6.5;
        public bool OnStation;
        public List<RoutePoint> Route = new List<RoutePoint>();
        public int Wp;
        public Vec3 HoverPos;
        public bool EngageAfterRoute;
        public double CrashVy;
        public double SpinRate;
        public double BurnT;
        public bool AllowOrbitFire;
        public double GunCool = 2.5;
        public HeliBurst Burst;
        public int ShotN;
        public double MuzzleHeat;
        public double ArmorMsgT = -100.0;
        public bool SearchOn = true;
        public Vec3 SearchAim;
        /// <summary>Куда светит прожектор в режиме hover (сцена школы); null — по умолчанию.</summary>
        public Vec3? SearchOverride;
        /// <summary>Ручной огонь (сцена школы): собственный ИИ вертолёта не стреляет.</summary>
        public bool ManualFire;

        /// <summary>Сбит (начал падать).</summary>
        public event Action<PoliceHeli> Destroyed;
        /// <summary>Упал и взорвался.</summary>
        public event Action<PoliceHeli> Crashed;
        /// <summary>Долетел до конца fly_path.</summary>
        public event Action Arrived;
        /// <summary>Попадание (в том числе в броню).</summary>
        public event Action<PoliceHeli, BulletHitInfo> Damaged;
        /// <summary>Подсказка игроку (hud.message): текст, секунды.</summary>
        public event Action<string, double> Message;
        public event Action<HeliFx, Vec3> Effect;
        /// <summary>Каждый выстрел: для трассера и звука.</summary>
        public event Action<HeliShot> Shot;
        /// <summary>Тряска камеры от потока винта (VehFx.shake).</summary>
        public event Action<double> Shake;

        public PoliceHeli(HeliSpec spec, IRandom random, IHeliEnvironment environment)
        {
            Spec = spec; rnd = random; env = environment;
            MaxHealth = spec.Hp; Health = MaxHealth;
            Invulnerable = spec.Invulnerable;
            OrbitDir = spec.OrbitDir;
            Phase = rnd.Next() * 3.0;
        }

        public PoliceHeli(string kind, IRandom random, IHeliEnvironment environment)
            : this(HeliSpec.For(kind), random, environment) { }

        public string ModeName
        {
            get
            {
                switch (Mode)
                {
                    case HeliMode.Route: return "route";
                    case HeliMode.Hover: return "hover";
                    case HeliMode.Orbit: return "orbit";
                    case HeliMode.Attack: return "attack";
                    case HeliMode.Crash: return "crash";
                    case HeliMode.Wreck: return "wreck";
                    default: return "idle";
                }
            }
        }

        // ---------- Команды ----------

        /// <summary>Пролёт по точкам со скоростью speed (на последней точке 0.6 от неё), в конце зависает и шлёт Arrived.</summary>
        public void FlyPath(IReadOnlyList<Vec3> points, double speed = 26.0)
        {
            if (!Alive || points.Count == 0) return;
            Route = new List<RoutePoint>();
            for (int i = 0; i < points.Count; i++)
                Route.Add(new RoutePoint(points[i], i < points.Count - 1 ? speed : speed * 0.6));
            Wp = 0; EngageAfterRoute = false;
            SetMode(HeliMode.Route);
        }

        public void HoverAt(Vec3 pos)
        {
            if (!Alive) return;
            HoverPos = pos;
            SetMode(HeliMode.Hover);
        }

        /// <summary>Бой: орбита вокруг центра и заходы на атаку.</summary>
        public void Engage(Vec3? center = null)
        {
            if (!Alive) return;
            if (center.HasValue) ArenaCenter = center.Value;
            Theta = Math.Atan2((double)Position.Z - ArenaCenter.Z, (double)Position.X - ArenaCenter.X);
            OrbitTime = 8.0 + rnd.Next() * 3.0;
            SetMode(HeliMode.Orbit);
        }

        /// <summary>Подлёт как в kvartal-12: из-за домов, низко над крышей игрока, потом бой.</summary>
        public void Approach(Vec3? fromDir = null)
        {
            Vec3 roof = Eye() - new Vec3(0f, 1.45f, 0f);
            Vec3 dir = (fromDir ?? new Vec3(-0.62f, 0f, -0.78f)).Normalized();
            Vec3 side = new Vec3(-dir.Z, 0f, dir.X);
            double far = Kind == "gunship" ? 260.0 : 230.0;
            Route = new List<RoutePoint>
            {
                new RoutePoint(roof + PMath.Mul(dir, far) + new Vec3(0f, 26f, 0f), 34.0),
                new RoutePoint(roof + PMath.Mul(dir, 90.0) - PMath.Mul(side, 10.0) + new Vec3(0f, 16f, 0f), 32.0),
                new RoutePoint(roof + PMath.Mul(dir, 25.0) - PMath.Mul(side, 4.0) + new Vec3(0f, 11f, 0f), 26.0),
                new RoutePoint(roof + PMath.Mul(side, 3.0) + new Vec3(0f, Kind == "gunship" ? 13f : 10.5f, 0f), 24.0),
                new RoutePoint(roof - PMath.Mul(dir, 30.0) + PMath.Mul(side, 12.0) + new Vec3(0f, 15f, 0f), 17.0),
            };
            Position = Route[0].P;
            Yaw = YawTo(Route[0].P, Route[1].P);
            Vel = PMath.Mul((Route[1].P - Route[0].P).Normalized(), Route[0].V);
            Wp = 0; EngageAfterRoute = true;
            SetMode(HeliMode.Route);
        }

        public void SetMode(HeliMode m) { Mode = m; ModeT = 0.0; }

        // ---------- Цель ----------

        bool HasTarget => env != null && env.HasTarget;

        public Vec3 Eye() => HasTarget ? env.TargetEye : ArenaCenter + new Vec3(0f, 10f, 0f);

        static double YawTo(Vec3 a, Vec3 b) => Math.Atan2((double)b.X - a.X, (double)b.Z - a.Z);

        /// <summary>Курс, при котором правый борт модели (+X, дверь стрелка) смотрит на цель.</summary>
        static double YawSideTo(Vec3 a, Vec3 b) => Math.Atan2(-((double)b.Z - a.Z), (double)b.X - a.X);

        // ---------- Полёт ----------

        double Fly(double dt, Vec3 tgt, Vec3 tvel, double face, double vmax, double amax = 7.0)
        {
            Vec3 pos = Position;
            Vec3 d = tgt - pos;
            double dist = d.Length;
            Vec3 vd = tvel + d * 1.15f;
            if (vd.Length > vmax) vd = vd.Normalized() * (float)vmax;
            Vec3 a = (vd - Vel) * 1.9f;
            double ah = (float)Math.Sqrt(a.X * a.X + a.Z * a.Z);
            float ax = a.X, az = a.Z;
            if (ah > amax) { ax = (float)(a.X * (amax / ah)); az = (float)(a.Z * (amax / ah)); }
            a = new Vec3(ax, (float)PMath.Clamp(a.Y, -4.5, 4.5), az);
            Vel = Vel + a * (float)dt;
            pos = pos + Vel * (float)dt;
            Position = pos;
            Acc = PMath.Lerp(Acc, a, 1.0 - Math.Exp(-dt * 5.0));
            double diff = PMath.Wrap(face - Yaw);
            double maxRate = Kind == "gunship" ? 0.75 : 1.0;
            YawRate = PMath.Lerp(YawRate, PMath.Clamp(diff * 1.5, -maxRate, maxRate), 1.0 - Math.Exp(-dt * 2.2));
            Yaw = PMath.Wrap(Yaw + YawRate * dt);
            var f = new Vec3((float)Math.Sin(Yaw), 0f, (float)Math.Cos(Yaw));
            var l = new Vec3((float)Math.Cos(Yaw), 0f, (float)-Math.Sin(Yaw));
            double aF = Acc.Dot(f), aL = Acc.Dot(l), vF = Vel.Dot(f), vL = Vel.Dot(l);
            double t = SimTime + Phase;
            double tiltT = Math.Atan2(aF, Grav) * 0.85 + vF * 0.0075 + Math.Sin(t * 0.53) * 0.012;
            double bankT = -Math.Atan2(aL, Grav) * 0.95 - vL * 0.004 + Math.Sin(t * 0.71) * 0.016 - YawRate * 0.05;
            Tilt = PMath.Lerp(Tilt, PMath.Clamp(tiltT, -0.3, 0.3), 1.0 - Math.Exp(-dt * 3.0));
            Bank = PMath.Lerp(Bank, PMath.Clamp(bankT, -0.7, 0.7), 1.0 - Math.Exp(-dt * 3.0));
            return dist;
        }

        /// <summary>Поворот узла вертолёта в радианах (X, Y, Z) как в Godot: (−Tilt, Yaw + π, −Bank).</summary>
        public (double X, double Y, double Z) Rotation => (-Tilt, Yaw + Math.PI, -Bank);

        public void Step(double dt)
        {
            SimTime += dt;
            ModeT += dt;
            switch (Mode)
            {
                case HeliMode.Route: ThinkRoute(dt); break;
                case HeliMode.Hover: ThinkHover(dt); break;
                case HeliMode.Orbit:
                case HeliMode.Attack: ThinkEngage(dt); break;
                case HeliMode.Crash: ThinkCrash(dt); break;
                case HeliMode.Wreck: BurnT += dt; break;
                default: Fly(dt, Position, Vec3.Zero, Yaw, 4.0); break;
            }
            StepGun(dt);
            Downwash(dt);
            if (Stage == 2 && Alive)
            {
                Bank += Math.Sin(SimTime * 9.3) * 0.004;
                YawRate += Math.Sin(SimTime * 5.1) * 0.01;
            }
        }

        void ThinkRoute(double dt)
        {
            RoutePoint w = Route[Wp];
            bool hasNext = Wp + 1 < Route.Count;
            RoutePoint nxt = hasNext ? Route[Wp + 1] : w;
            Vec3 tv = hasNext ? PMath.Mul((nxt.P - w.P).Normalized(), w.V) : Vec3.Zero;
            Vec3 look = Vel.LengthSquared > 1.0 ? Vel : tv;
            double face = look.LengthSquared < 0.01 ? Yaw : Math.Atan2(look.X, look.Z);
            double d = Fly(dt, w.P, tv, face, w.V + 6.0, 9.0);
            bool passed = hasNext && (Position - w.P).Dot(nxt.P - w.P) > 0.0;
            if (d < 10.0 || (passed && d < 30.0) || (!hasNext && d < 3.0)) Wp++;
            Vec3 eye = Eye();
            Vec3 aim = Position + Vel * 1.6f;
            aim = aim.WithY((float)((double)eye.Y - 1.45 - 3.0));
            if (Position.DistanceTo(eye) < 45.0) aim = PMath.Lerp(aim, eye, 0.7);
            SearchAim = aim;
            if (Wp >= Route.Count)
            {
                if (EngageAfterRoute) Engage();
                else
                {
                    HoverAt(Route[Route.Count - 1].P);
                    Arrived?.Invoke();
                }
            }
        }

        void ThinkHover(double dt)
        {
            Vec3 eye = Eye();
            double face = Yaw;
            if (HasTarget) face = Kind == "gunship" ? YawTo(Position, eye) : YawSideTo(Position, eye);
            Fly(dt, HoverPos, Vec3.Zero, face, 14.0, 6.0);
            double s = SimTime * 0.8 + Phase;
            SearchAim = eye + new Vec3((float)(Math.Sin(s) * 3.0), 0f, (float)(Math.Cos(s * 1.3) * 3.0));
            if (SearchOverride.HasValue) SearchAim = SearchOverride.Value;
            OnStation = Position.DistanceTo(HoverPos) < 6.0;
        }

        void ThinkEngage(double dt)
        {
            Vec3 eye = Eye();
            Vec3 c = ArenaCenter;
            bool gun = Kind == "gunship";
            if (Mode == HeliMode.Orbit)
            {
                double r = 34.0 + 6.0 * Math.Sin(SimTime * 0.11 + Phase);
                double alt = (gun ? 30.0 : 25.0) + 4.0 * Math.Sin(SimTime * 0.17 + Phase * 2.0);
                double spd = gun ? 13.0 : 15.0;
                double w = OrbitDir * spd / r;
                Theta += w * dt;
                double lead = Theta + w * 1.2;
                var tgt = new Vec3((float)(c.X + r * Math.Cos(lead)), (float)(c.Y + alt), (float)(c.Z + r * Math.Sin(lead)));
                Vec3 tv = new Vec3((float)-Math.Sin(lead), 0f, (float)Math.Cos(lead)) * (float)OrbitDir * (float)spd;
                double face = Math.Atan2(tv.X, tv.Z) + (!gun ? 0.25 * OrbitDir : 0.0);
                Fly(dt, tgt, tv, face, spd + 8.0, 7.5);
                double s = SimTime * 0.8 + Phase;
                SearchAim = eye + new Vec3((float)(Math.Sin(s) * 7.0), 0f, (float)(Math.Cos(s * 1.3) * 7.0));
                if (ModeT > OrbitTime) BeginAttack();
            }
            else
            {
                AttackPoint = AttackPoint + AttackSlide * (float)dt;
                Vec3 tv = AttackSlide;
                if (gun)
                {
                    var dd = new Vec3((float)((double)eye.X - AttackPoint.X), 0f, (float)((double)eye.Z - AttackPoint.Z));
                    if (dd.Length > 34.0)
                    {
                        AttackPoint = AttackPoint + dd.Normalized() * (float)dt * 3.2f;
                        tv = tv + dd.Normalized() * 3.2f;
                    }
                }
                double face = gun ? YawTo(Position, eye) : YawSideTo(Position, eye);
                double far = Position.DistanceTo(AttackPoint);
                if (!OnStation && far < 6.0) OnStation = true;
                if (!OnStation)
                {
                    ModeT = Math.Min(ModeT, 0.01);
                    Fly(dt, AttackPoint, tv, face, 20.0, 8.0);
                }
                else Fly(dt, AttackPoint, tv, face, 9.0, 5.0);
                SearchAim = eye + new Vec3((float)(Math.Sin(SimTime * 2.1) * 1.2), 0f, (float)(Math.Cos(SimTime * 1.7) * 1.2));
                if (ModeT > AttackTime)
                {
                    Theta = Math.Atan2((double)Position.Z - c.Z, (double)Position.X - c.X);
                    OrbitTime = 7.0 + rnd.Next() * 5.0;
                    SetMode(HeliMode.Orbit);
                }
            }
        }

        void BeginAttack()
        {
            Vec3 eye = Eye();
            bool gun = Kind == "gunship";
            Vec3 dir = new Vec3((float)((double)Position.X - eye.X), 0f, (float)((double)Position.Z - eye.Z));
            if (dir.LengthSquared < 1.0) dir = new Vec3(0f, 0f, -1f);
            dir = dir.Normalized();
            // не висим за спиной у дома: держимся над стадионом (как в оригинале)
            if (dir.Z > 0.35) { dir = new Vec3(dir.X, dir.Y, 0.35f); dir = dir.Normalized(); }
            double dist = gun ? 52.0 : 31.0;
            AttackPoint = eye + PMath.Mul(dir, dist);
            AttackPoint = AttackPoint.WithY((float)((double)eye.Y + (gun ? 16.0 : 10.0)));
            AttackSlide = PMath.Mul(PMath.Mul(new Vec3(-dir.Z, 0f, dir.X), rnd.Next() < 0.5 ? -1.0 : 1.0), gun ? 2.2 : 2.8);
            OnStation = false;
            AttackTime = gun ? 8.0 : 6.5 + rnd.Next() * 2.0;
            SetMode(HeliMode.Attack);
        }

        // ---------- Стрельба ----------

        /// <summary>Одна пуля в точку aim с разбросом (для сценариев). dmg &lt; 0 — урон по умолчанию.</summary>
        public void FireManual(Vec3 aim, double dmg = -1.0, string source = "")
        {
            env.AimGun(aim);
            Vec3 o = env.MuzzlePosition;
            Vec3 dir = (aim - o).Normalized();
            dir = dir + new Vec3((float)rnd.Range(-0.003, 0.003), (float)rnd.Range(-0.003, 0.003), (float)rnd.Range(-0.003, 0.003));
            dir = dir.Normalized();
            string src = source != "" ? source : (Kind == "police" ? "heli" : "gunship");
            Vec3 vel = PMath.Mul(dir, Spec.Speed);
            env.Fire(o, vel, 2.5, 0.0, dmg < 0.0 ? Spec.Damage : dmg, src, false);
            ShotN++;
            MuzzleHeat = 1.0;
            double d = o.DistanceTo(Eye());
            Shot?.Invoke(new HeliShot(o, vel, src, d, ShotN % 3 == 0, ShotN % 8 == 0));
        }

        void StepGun(double dt)
        {
            MuzzleHeat = Math.Max(0.0, MuzzleHeat - dt * 8.0);
            if (ManualFire) return;
            if (!Alive || Mode == HeliMode.Crash || Mode == HeliMode.Wreck) return;
            GunCool -= dt;
            bool canFire = WeaponsFree && HasTarget && (
                (Mode == HeliMode.Attack && OnStation)
                || (Mode == HeliMode.Hover && OnStation)
                || (Mode == HeliMode.Orbit && Kind == "police" && Position.DistanceTo(Eye()) < 48.0 && AllowOrbitFire));
            if (Burst == null)
            {
                if (canFire && GunCool <= 0.0) StartBurst();
                else
                {
                    env?.AimGun(Eye());
                    return;
                }
            }
            Burst.Acc += dt * Spec.Rate;
            while (Burst.Acc >= 1.0 && Burst.Left > 0)
            {
                Burst.Acc -= 1.0; Burst.Left -= 1;
                FireRound();
            }
            if (Burst.Left <= 0)
            {
                Burst = null;
                GunCool = rnd.Range(Spec.GapMin, Spec.GapMax);
                AllowOrbitFire = rnd.Next() < 0.35;
            }
        }

        void StartBurst()
        {
            Vec3 eye = Eye();
            Vec3 feet = eye - new Vec3(0f, 1.45f, 0f);
            double a = rnd.Next() * PMath.Tau;
            double r = rnd.Range(6.5, 11.0);
            var start = new Vec3((float)(eye.X + Math.Cos(a) * r), feet.Y, (float)(eye.Z + Math.Sin(a) * r));
            Vec3 side = new Vec3((float)-Math.Sin(a), 0f, (float)Math.Cos(a));
            side = side * (float)(rnd.Next() < 0.5 ? -1.0 : 1.0);
            side = side * (float)rnd.Range(1.4, 2.6);
            Vec3 back = new Vec3((float)-Math.Cos(a), 0f, (float)-Math.Sin(a)) * (float)rnd.Range(5.0, 9.0);
            Vec3 end = feet + side + back;
            int n = (int)Math.Round(rnd.Range(Spec.BurstMin, Spec.BurstMax), MidpointRounding.AwayFromZero);
            Burst = new HeliBurst { Left = n, Total = n, Start = start, End = end, Acc = 0.0, Aimed = 0.0 };
        }

        void FireRound()
        {
            Vec3 eye = Eye();
            double u = 1.0 - (double)Burst.Left / Burst.Total;
            Vec3 aim = PMath.Lerp(Burst.Start, Burst.End, u);
            double ax = aim.X + (rnd.Next() + rnd.Next() - 1.0) * Spec.Spread * 2.0;
            double az = aim.Z + (rnd.Next() + rnd.Next() - 1.0) * Spec.Spread * 2.0;
            double ay = (double)eye.Y - 1.45 + rnd.Range(-0.2, 0.4);
            aim = new Vec3((float)ax, (float)ay, (float)az);
            // редкие «прицельные» пули — только они реально могут задеть (не больше BurstCap HP за очередь)
            if (rnd.Next() < Spec.HitChance && Burst.Aimed + Spec.Damage <= Spec.BurstCap)
            {
                Burst.Aimed += Spec.Damage;
                aim = eye + new Vec3((float)rnd.Range(-0.35, 0.35), (float)-rnd.Range(0.1, 0.8), (float)rnd.Range(-0.35, 0.35));
            }
            env.AimGun(aim);
            Vec3 o = env.MuzzlePosition;
            Vec3 dir = (aim - o).Normalized();
            dir = dir + new Vec3((float)rnd.Range(-0.004, 0.004), (float)rnd.Range(-0.004, 0.004), (float)rnd.Range(-0.004, 0.004));
            dir = dir.Normalized();
            string src = Kind == "police" ? "heli" : "gunship";
            Vec3 vel = PMath.Mul(dir, Spec.Speed);
            env.Fire(o, vel, 2.5, 0.0, Spec.Damage, src, false);
            ShotN++;
            MuzzleHeat = 1.0;
            double d = o.DistanceTo(eye);
            Shot?.Invoke(new HeliShot(o, vel, src, d, Kind == "police" || ShotN % 3 == 0, ShotN % (Kind == "police" ? 3 : 8) == 0));
        }

        // ---------- Попадания ----------

        /// <summary>
        /// Вызывается хитбоксами (heli_hitbox.gd): info.Zone уже записана хитбоксом, зона по умолчанию body.
        /// Всегда возвращает false: дырку в корпусе рисует баллистика.
        /// </summary>
        public bool OnBullet(BulletHitInfo info)
        {
            string src = info.Source ?? "";
            double w = HitWeight(src);
            Effect?.Invoke(HeliFx.HitSpark, info.Position);
            if (w <= 0.0) return false;
            Effect?.Invoke(HeliFx.HitMetal, info.Position);
            info.IsTarget = true;
            if (Invulnerable)
            {
                if (SimTime - ArmorMsgT > 6.0)
                {
                    ArmorMsgT = SimTime;
                    Message?.Invoke("Броня! Этот вертолёт так не взять", 2.0);
                }
                Damaged?.Invoke(this, info);
                return false;
            }
            if (!Alive) return false;
            Health -= w * ZoneWeight(info.Zone ?? "body");
            Bank += rnd.Range(-0.06, 0.06);
            YawRate += rnd.Range(-0.25, 0.25);
            int was = Stage;
            Stage = Health <= MaxHealth * 0.3 ? 2 : (Health <= MaxHealth * 0.6 ? 1 : 0);
            if (Stage > was)
            {
                if (Stage == 1) Message?.Invoke("Попал! Вертолёт дымит", 2.0);
                if (Stage == 2) Message?.Invoke("Двигатель горит!", 2.0);
                Effect?.Invoke(HeliFx.DamageStage, Position);
            }
            Damaged?.Invoke(this, info);
            if (Health <= 0.0) StartCrash();
            return false;
        }

        // ---------- Падение и остов ----------

        void StartCrash()
        {
            if (Mode == HeliMode.Crash || Mode == HeliMode.Wreck) return;
            Alive = false; Burst = null;
            CrashVy = Vel.Y; SpinRate = YawRate;
            SetMode(HeliMode.Crash);
            Message?.Invoke("Хвостовой винт отказал! Он падает!", 2.0);
            Effect?.Invoke(HeliFx.CrashStart, Position);
            Destroyed?.Invoke(this);
        }

        void ThinkCrash(double dt)
        {
            TailSpin = Math.Max(0.0, TailSpin - dt * 1.5);
            Rpm = Math.Max(0.55, Rpm - dt * 0.06);
            SpinRate = Math.Min(3.8, SpinRate + dt * 1.6);
            Yaw += SpinRate * dt;
            Vec3 to = CrashPoint - Position;
            to = to.WithY(0f);
            Vec3 want = to.LengthSquared > 4.0 ? PMath.Mul(to.Normalized(), Math.Min(11.0, to.Length * 0.6)) : Vec3.Zero;
            double k = 1.0 - Math.Exp(-dt * 0.9);
            CrashVy = Math.Max(-10.0, CrashVy - dt * 3.6);
            Vel = new Vec3((float)PMath.Lerp(Vel.X, want.X, k), (float)CrashVy, (float)PMath.Lerp(Vel.Z, want.Z, k));
            Position = Position + Vel * (float)dt;
            double t = ModeT;
            Bank = PMath.Lerp(Bank, 0.32 * Math.Sin(t * 2.6) + 0.15, 1.0 - Math.Exp(-dt * 4.0));
            Tilt = PMath.Lerp(Tilt, 0.22 * Math.Sin(t * 1.9 + 1.0) - 0.1, 1.0 - Math.Exp(-dt * 4.0));
            double ground = env.GroundY(Position, CrashPoint.Y);
            if (Position.Y <= ground + 0.9) Impact(ground);
        }

        void Impact(double ground)
        {
            SetMode(HeliMode.Wreck);
            Position = Position.WithY((float)(ground + 0.55));
            Vel = Vec3.Zero; Rpm = 0.0; SearchOn = false;
            Bank = 1.05 * (rnd.Next() < 0.5 ? -1.0 : 1.0); Tilt = 0.18;
            Effect?.Invoke(HeliFx.Impact, Position);
            Crashed?.Invoke(this);
        }

        // ---------- Поток от винта ----------

        void Downwash(double dt)
        {
            if (!Alive || !HasTarget) return;
            Vec3 tp = env.TargetPosition;
            double dx = (double)Position.X - tp.X, dz = (double)Position.Z - tp.Z;
            double d = (float)Math.Sqrt((float)(dx * dx + dz * dz));
            double hgt = (double)Position.Y - tp.Y;
            double k = PMath.Clamp(1.0 - d / (Spec.RotorRadius * 3.2), 0, 1)
                       * PMath.Clamp(1.0 - (hgt - 4.0) / (Kind == "gunship" ? 32.0 : 26.0), 0, 1);
            if (k > 0.02) Shake?.Invoke(k * dt * (Kind == "gunship" ? 1.0 : 0.8) * 1.2);
        }
    }
}
