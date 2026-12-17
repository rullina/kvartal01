using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI
{
    /// <summary>
    /// Порт scripts/actors/crowd.gd: толпа во дворе. Стоят у CrowdCenter; при выстреле паника и разбег от стрелка;
    /// когда открыт пролом — бегут к Breach и дальше за забор, там исчезают; после начала паники из BackDoor
    /// выбегают «беглецы» каждые 1,1–2,6 с. Громкость гула паники растёт с числом бегущих.
    /// Порядок обращений к генератору случайных чисел совпадает с GDScript (золотая сверка).
    /// Тик вызывать из FixedUpdate (60 Гц).
    /// </summary>
    public sealed class Crowd
    {
        public readonly List<ICrowdActor> People = new List<ICrowdActor>();
        public Vec3 Center, Breach, BackDoor;
        public bool HasBreach, HasDoor, Panicking, BreachOpen;
        public int RunnersLeft;
        public double NextRunner;
        public float ScatterRadius = 30f;
        public double BedDb = -60.0;

        public IRandom Random;
        public ICrowdSpawner Spawner;
        /// <summary>Игрок (если есть): от него разбегаются по сигналу сценария и по звуку выстрела.</summary>
        public Func<IAimTarget> FindPlayer = () => null;
        /// <summary>Создаёт гул паники при первом тике паники (Sfx.play("panic", -60, true)); null — звука нет.</summary>
        public Func<IPanicBed> CreateBed = () => null;

        public event Action PanicStarted;
        public event Action<ICrowdActor> Escaped;

        Vec3 shooter = Vec3.Zero;
        readonly HashSet<ICrowdActor> passed = new HashSet<ICrowdActor>();
        readonly Dictionary<ICrowdActor, float> lanes = new Dictionary<ICrowdActor, float>();
        IPanicBed bed;

        sealed class Timer { public double Left; public Action Fire; }
        readonly List<Timer> timers = new List<Timer>();

        public Crowd(IRandom random, ICrowdSpawner spawner)
        {
            Random = random;
            Spawner = spawner;
        }

        /// <summary>Для сценария: паника от выстрела игрока.</summary>
        public void Panic()
        {
            var pl = FindPlayer();
            StartPanic(pl != null ? pl.Position : Center + new Vec3(0f, 0f, 30f));
        }

        public void Setup(IMapMarkers map, int count = 24, int runners = 12)
        {
            Vec3 m;
            Center = map != null && map.TryFind("CrowdCenter", out m) ? m : Vec3.Zero;
            if (map != null && map.TryFind("Breach", out m)) { Breach = m; HasBreach = true; }
            if (map != null && map.TryFind("BackDoor", out m)) { BackDoor = m; HasDoor = true; }
            RunnersLeft = runners;
            for (int i = 0; i < count; i++)
            {
                var a = Spawner.CreateCivilian();
                double ang = Random.Randf() * (Math.PI * 2.0);
                double r = Random.Range(1.5, 8.0);
                var pos = Center + new Vec3((float)(Math.Cos(ang) * r), 0.05f, (float)(Math.Sin(ang) * r * 0.7));
                Vec3 toC = Center - pos;
                float yaw = (float)(Math.Atan2(-toC.X, -toC.Z) + Random.Range(-0.9, 0.9));
                a.Place(pos, yaw);
                Track(a);
            }
        }

        public void Track(ICrowdActor a) { People.Add(a); }

        /// <summary>Узел вышел из сцены (tree_exiting): убрать из списка. Безопасно вызывать повторно.</summary>
        public void Remove(ICrowdActor a)
        {
            People.Remove(a);
            passed.Remove(a);
            lanes.Remove(a);
        }

        /// <summary>Попадание пули (Ballistics.hit_landed): выстрел винтовки или пулемёта рядом с площадкой пугает толпу.</summary>
        public void OnShot(string source, Vec3 position, Vec3 velocity)
        {
            if (source != "rifle" && source != "mg") return;
            if (position.DistanceTo(Center) < 55f)
            {
                var pl = FindPlayer();
                StartPanic(pl != null ? pl.Position : position - velocity.Normalized() * 40f);
            }
        }

        public void StartPanic(Vec3 from)
        {
            shooter = from;
            if (Panicking) return;
            Panicking = true;
            NextRunner = 0.8;
            foreach (var a in People.ToArray())
            {
                if (a.Alive)
                {
                    a.Fleeing = true;
                    Scatter(a, Random.Range(0.15, 1.2));
                }
            }
            PanicStarted?.Invoke();
        }

        /// <summary>Пролом в заборе открыт: все бегущие — туда.</summary>
        public void OpenBreach()
        {
            BreachOpen = true;
            foreach (var a in People.ToArray())
                if (a.Alive && a.Fleeing) ToBreach(a);
        }

        void Scatter(ICrowdActor a, double delay = 0.0)
        {
            // Куда бежать: подальше от стрелка, но в пределах площадки (как pickScatter в kvartal-12)
            Vec3 best = Center;
            double score = -1e9;
            var ap = a.Position;
            for (int k = 0; k < 6; k++)
            {
                double ang = Random.Randf() * (Math.PI * 2.0);
                double r = Math.Sqrt(Random.Randf()) * ScatterRadius;
                var p = Center + new Vec3((float)(Math.Cos(ang) * r), 0f, (float)(Math.Sin(ang) * r));
                float away = Vec3.Flat(p.X - shooter.X, p.Z - shooter.Z) - Vec3.Flat(ap.X - shooter.X, ap.Z - shooter.Z);
                float travel = Vec3.Flat(p.X - ap.X, p.Z - ap.Z);
                double sc = away * 0.3 - Math.Abs(travel - 18.0) * 0.3 + Random.Randf() * 12.0;
                if (sc > score) { score = sc; best = p; }
            }
            if (delay > 0.0)
            {
                var target = best;
                timers.Add(new Timer
                {
                    Left = delay,
                    Fire = () =>
                    {
                        if (a.IsValid && a.Alive) { a.Panic(shooter); a.RunTo(target); }
                    },
                });
            }
            else
            {
                a.Panic(shooter);
                a.RunTo(best);
            }
        }

        Vec3 OutDir()
        {
            var d = (Breach - Center).WithY(0f);
            return d.Length > 0.1f ? d.Normalized() : Vec3.Forward;
        }

        void ToBreach(ICrowdActor a)
        {
            // В GDScript значение по умолчанию get_meta("lane", randf_range(...)) считается всегда, даже если мета есть:
            // поток случайных чисел тратится на каждый вызов.
            float fresh = (float)Random.Range(-1.6, 1.6);
            float lane;
            if (!lanes.TryGetValue(a, out lane)) lane = fresh;
            lanes[a] = lane;
            var od = OutDir();
            var side = od.CrossUp();
            if (passed.Contains(a)) a.RunTo(Breach + od * 30f + side * lane * 3f);
            else a.RunTo(Breach - od * 1f + side * lane * 0.5f);
        }

        void SpawnRunner(bool scripted = true)
        {
            if (scripted) RunnersLeft -= 1;
            var a = Spawner.CreateCivilian();
            float dx = (float)Random.Range(-0.3, 0.3);
            a.Place(BackDoor + new Vec3(dx, 0.05f, 0f), 0f);
            a.Fleeing = true;
            Track(a);
            if (BreachOpen) ToBreach(a);
            else Scatter(a);
        }

        /// <summary>Один физический шаг (dt в секундах, 1/60).</summary>
        public void Step(double dt)
        {
            // Отложенный разбег (аналог create_timer): срабатывает в начале шага, когда время вышло.
            if (timers.Count > 0)
            {
                foreach (var t in timers.ToArray()) t.Left -= dt;
                foreach (var t in timers.ToArray())
                {
                    if (t.Left > 0.0) continue;
                    timers.Remove(t);
                    t.Fire();
                }
            }
            if (!Panicking) return;
            if (HasDoor && RunnersLeft > 0)
            {
                NextRunner -= dt;
                if (NextRunner <= 0.0)
                {
                    NextRunner = Random.Range(1.1, 2.6);
                    SpawnRunner();
                }
            }
            int fleeing = 0;
            foreach (var a in People.ToArray())
            {
                if (!a.Alive || a.IsDown) continue;
                fleeing++;
                if (BreachOpen && HasBreach)
                {
                    var p = a.Position;
                    float flat = Vec3.Flat(p.X - Breach.X, p.Z - Breach.Z);
                    bool did = passed.Contains(a);
                    if (!did && flat < 2.2f)
                    {
                        passed.Add(a);
                        ToBreach(a);
                    }
                    else if (did && flat > 24f)
                    {
                        Escaped?.Invoke(a);
                        passed.Remove(a);
                        a.Free();
                        Remove(a);
                        continue;
                    }
                    else if (!a.HasGoal)
                    {
                        ToBreach(a);
                    }
                }
                else if (!a.HasGoal && a.IsIdle)
                {
                    if (Random.Randf() < dt * 0.8) Scatter(a);
                }
            }
            PanicBed(fleeing, dt);
        }

        void PanicBed(int fleeing, double dt)
        {
            if (bed == null)
            {
                bed = CreateBed();
                if (bed == null) return;
            }
            double target = fleeing == 0 ? -60.0 : Lerp(-22.0, -6.0, Math.Min(1.0, fleeing / 10.0));
            BedDb = MoveToward(BedDb, target, dt * 20.0);
            bed.SetVolumeDb((float)BedDb);
        }

        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        static double MoveToward(double from, double to, double delta) =>
            Math.Abs(to - from) <= delta ? to : from + Math.Sign(to - from) * delta;

        /// <summary>Конец сцены: гул паники убрать (в Godot queue_free() в _exit_tree).</summary>
        public void Dispose() { bed = null; }
    }
}
