using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI
{
    /// <summary>
    /// Порт scripts/actors/police_ai.gd. Высадка, бег к укрытию и цикл
    /// «сидит за укрытием → выглядывает → очередь по игроку → прячется», перебежки между укрытиями.
    /// Порядок обращений к генератору случайных чисел совпадает с GDScript: на этом держится золотая сверка.
    /// Тик вызывать из FixedUpdate (60 Гц).
    /// </summary>
    public sealed class PoliceAI
    {
        public enum UnitState { Moving, Cover, Peek }

        public sealed class Unit
        {
            public IPoliceActor Actor;
            public UnitState State = UnitState.Moving;
            public ICover Cover;
            public bool LostCover;
            public double T;
            public double Reloc;
            /// <summary>Укрытия дальше этого от точки не рассматриваются (школа: бесконечность не подходит).</summary>
            public double MaxCover = double.PositiveInfinity;
        }

        public struct Wave { public int Police, Swat; }

        // Темп очередей: пара (мин, макс) секунд сидения за укрытием; время выглядывания; интервал перебежек.
        static readonly Dictionary<string, (double min, double max)> Cadence = new Dictionary<string, (double, double)>
        {
            { "police", (1.45, 2.25) },
            { "swat", (0.82, 1.42) },
        };
        static readonly Dictionary<string, double> Peek = new Dictionary<string, double> { { "police", 0.95 }, { "swat", 1.25 } };
        const double RelocateMin = 9.0, RelocateMax = 17.0;

        /// <summary>Волна 1: 4 ППС (2 УАЗа по 2). Волна 2: ещё 4 ППС и 8 SWAT (2 броневика по 4). Неизвестный номер — как волна 2.</summary>
        public static readonly Dictionary<int, Wave> Waves = new Dictionary<int, Wave>
        {
            { 1, new Wave { Police = 4, Swat = 0 } },
            { 2, new Wave { Police = 4, Swat = 8 } },
        };

        public readonly List<Unit> Units = new List<Unit>();
        public readonly List<ICover> Covers = new List<ICover>();

        /// <summary>Цель ИИ (игрок). Если null или недействительна, берётся из FindPlayer.</summary>
        public IAimTarget Target;
        public Func<IAimTarget> FindPlayer = () => null;
        /// <summary>Падала ли цель за время (is_instance_valid): адаптер ставит false, когда игрок удалён.</summary>
        public Func<IAimTarget, bool> TargetValid = t => t != null;

        public IMapMarkers Map;
        public IRandom Random;
        public ILineOfSight Los;
        public IPoliceSpawner Spawner;

        readonly Dictionary<ICover, Unit> taken = new Dictionary<ICover, Unit>();

        public event Action<int, List<IPoliceActor>> WaveSpawned;

        public PoliceAI(IRandom random, ILineOfSight los, IPoliceSpawner spawner, IMapMarkers map = null)
        {
            Random = random;
            Los = los;
            Spawner = spawner;
            Map = map;
        }

        /// <summary>Собрать список укрытий (аналог setup: группа "cover").</summary>
        public void Setup(IEnumerable<ICover> covers)
        {
            Covers.Clear();
            Covers.AddRange(covers);
        }

        /// <summary>Для сценария: волна n. Бойцы появляются у PoliceEntry/SwatEntry и тянутся к PoliceStop1..4/SwatStop1..4.</summary>
        public List<IPoliceActor> StartWave(int n)
        {
            Wave cfg;
            if (!Waves.TryGetValue(n, out cfg)) cfg = Waves[2];
            var output = new List<IPoliceActor>();
            foreach (var kind in new[] { "police", "swat" })
            {
                int cnt = kind == "police" ? cfg.Police : cfg.Swat;
                if (cnt == 0) continue;
                string pre = kind == "police" ? "Police" : "Swat";
                Vec3 e;
                if (!Find(pre + "Entry", out e)) e = new Vec3(40f, 0f, -30f);
                var pts = new List<Vec3>();
                var stops = new List<Vec3>();
                for (int i = 0; i < cnt; i++)
                {
                    pts.Add(e + new Vec3((float)Random.Range(-1.5, 1.5), 0.05f, (float)((i - cnt * 0.5) * 1.1)));
                    Vec3 st;
                    if (Find(string.Format("{0}Stop{1}", pre, i % 4 + 1), out st)) stops.Add(st);
                }
                output.AddRange(Deploy(kind, pts, stops));
            }
            WaveSpawned?.Invoke(n, output);
            return output;
        }

        bool Find(string name, out Vec3 pos)
        {
            pos = Vec3.Zero;
            return Map != null && Map.TryFind(name, out pos);
        }

        /// <summary>Высадить отряд: points — где появляются, stops — к каким точкам тянуться при выборе укрытий (можно пусто).</summary>
        public List<IPoliceActor> Deploy(string kind, IList<Vec3> points, IList<Vec3> stops = null)
        {
            var output = new List<IPoliceActor>();
            for (int i = 0; i < points.Count; i++)
            {
                var a = Spawner.Take(kind);
                a.Position = points[i];
                Vec3 hint = stops != null && stops.Count > 0 ? stops[i % stops.Count] : points[i];
                Add(a, hint);
                output.Add(a);
            }
            return output;
        }

        /// <summary>Взять бойца под управление. hint — точка, около которой искать укрытие; maxCover — предел расстояния до укрытия.</summary>
        public Unit Add(IPoliceActor a, Vec3? hint = null, double maxCover = double.PositiveInfinity)
        {
            var u = new Unit { Actor = a, MaxCover = maxCover };
            u.Reloc = double.IsPositiveInfinity(maxCover) ? Random.Range(RelocateMin, RelocateMax) : 1e9;
            Units.Add(u);
            a.GotUp += () => OnGotUp(u);
            SendToCover(u, hint ?? a.Position, null);
            return u;
        }

        IAimTarget GetTarget()
        {
            if (Target == null || !TargetValid(Target)) Target = FindPlayer();
            return Target;
        }

        void SendToCover(Unit u, Vec3 near, ICover exclude)
        {
            ICover best = null;
            double bd = 1e9;
            foreach (var c in Covers)
            {
                Unit owner;
                if (!c.IsValid || c == exclude || (taken.TryGetValue(c, out owner) && owner != u)) continue;
                double d = c.Position.DistanceTo(near) + Random.Randf() * 3.0;
                if (d > u.MaxCover) continue;
                if (d < bd) { bd = d; best = c; }
            }
            if (u.Cover != null) taken.Remove(u.Cover);
            u.Cover = best;
            u.LostCover = false;
            u.State = UnitState.Moving;
            u.Actor.AimAt(null, false);
            if (best == null)
            {
                u.Actor.TakeCover(near);
                return;
            }
            taken[best] = u;
            u.Actor.TakeCover(Spot(best));
        }

        /// <summary>Точка за укрытием: с противоположной от игрока стороны.</summary>
        Vec3 Spot(ICover c)
        {
            var t = GetTarget();
            Vec3 away = Vec3.Back;
            if (t != null)
            {
                away = (c.Position - t.Position).WithY(0f).Normalized();
            }
            float r = c.Radius;
            return c.Position + away * (r + 0.55f) + away.CrossUp() * (float)Random.Range(-0.4, 0.4);
        }

        /// <summary>Адаптер вызывает, когда боец поднялся (сигнал got_up); подписка через IPoliceActor.GotUp делает это сама.</summary>
        void OnGotUp(Unit u)
        {
            if (!u.Actor.IsValid || !u.Actor.Alive) return;
            u.State = UnitState.Peek;
            u.T = Peek[u.Actor.Kind];
            u.Actor.CrouchWanted = false;
            Burst(u);
        }

        /// <summary>Один физический шаг (dt в секундах, 1/60).</summary>
        public void Step(double dt)
        {
            // WorldBreaker убирает объект из группы сразу, оставляя узел в дереве.
            for (int i = Covers.Count - 1; i >= 0; i--)
            {
                var c = Covers[i];
                if (c.IsValid) continue;
                Covers.RemoveAt(i);
                Unit ownerUnit;
                if (taken.TryGetValue(c, out ownerUnit))
                {
                    ownerUnit.Cover = null;
                    ownerUnit.LostCover = true;
                    taken.Remove(c);
                }
            }
            var tgt = GetTarget();
            foreach (var u in Units.ToArray())
            {
                if (!u.Actor.IsValid || !u.Actor.Alive)
                {
                    if (u.Cover != null) taken.Remove(u.Cover);
                    Units.Remove(u);
                    continue;
                }
                var a = u.Actor;
                if (a.IsDown || a.IsRising) continue;
                if (u.LostCover) SendToCover(u, a.Position, null);
                switch (u.State)
                {
                    case UnitState.Moving:
                        if (!a.HasGoal)
                        {
                            u.State = UnitState.Cover;
                            u.T = Random.Range(0.4, 1.2);
                            a.CrouchWanted = true;
                            a.AimAt(tgt, false);
                        }
                        break;
                    case UnitState.Cover:
                        u.T -= dt;
                        u.Reloc -= dt;
                        if (u.Reloc <= 0.0 && Covers.Count > 1)
                        {
                            u.Reloc = Random.Range(RelocateMin, RelocateMax);
                            // перебежка: к соседнему укрытию, чаще — ближе к игроку
                            Vec3 toward = a.Position;
                            if (tgt != null && Random.Randf() < 0.6)
                            {
                                var p = a.Position;
                                var q = tgt.Position;
                                toward = new Vec3(p.X + (q.X - p.X) * 0.25f, p.Y + (q.Y - p.Y) * 0.25f, p.Z + (q.Z - p.Z) * 0.25f);
                            }
                            float rx = (float)Random.Range(-10.0, 10.0);
                            float rz = (float)Random.Range(-10.0, 10.0);
                            toward = toward + new Vec3(rx, 0f, rz);
                            SendToCover(u, toward, u.Cover);
                        }
                        else if (u.T <= 0.0 && tgt != null)
                        {
                            u.State = UnitState.Peek;
                            u.T = Peek[a.Kind];
                            a.CrouchWanted = false;
                            Burst(u);
                        }
                        break;
                    case UnitState.Peek:
                        u.T -= dt;
                        if (u.T <= 0.0)
                        {
                            u.State = UnitState.Cover;
                            var cd = Cadence[a.Kind];
                            u.T = Random.Range(cd.min, cd.max);
                            a.CrouchWanted = true;
                            a.AimAt(tgt, false);
                        }
                        break;
                }
            }
        }

        void Burst(Unit u)
        {
            var tgt = GetTarget();
            if (tgt == null) return;
            if (Los.ClearShot(u.Actor, tgt)) u.Actor.ShootAt(tgt);
            else u.Actor.AimAt(tgt, true); // выглянул, но цели не видно
        }
    }
}
