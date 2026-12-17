using System;
using System.Collections.Generic;
using System.Linq;

namespace Kvartal.Story.Yarik
{
    public enum LeaderState { Idle, Run, Wait, Window, Done }

    public enum WindowPhase { Approach, HopUp, Fire, HopDown }

    /// <summary>Остановка у окна: s — длина маршрута до окна, остальное считается при начале остановки.</summary>
    public sealed class WindowStop
    {
        public float S;
        public Vec3 Pos, Out;
        public float SizeX, SizeY;
        public IGlass Glass;
        public bool Used;
        public Vec3 FloorPt, SillPt, From;
        public WindowPhase Phase;
        public float T;
    }

    /// <summary>
    /// Порт scripts/yarik/yarik_leader.gd: ИИ-ведущий. Бежит впереди игрока по маршруту, держит дистанцию
    /// «вожака», ждёт и зовёт, если игрок отстал, у окон иногда запрыгивает на подоконник и отстреливается.
    /// Вызывать <see cref="Tick"/> один раз за физический шаг. Реплики («За мной!» и другие) идут через
    /// IYarikBody.Say тем же текстом, что в Godot: субтитры всегда, запись голоса если она есть.
    /// </summary>
    public sealed class YarikLeader
    {
        public const float Speed = 5.2f;
        public const float SpeedFast = 6.4f;
        public const float LeadMin = 3.0f;
        public const float LeadMax = 8.5f;
        public const float LeadResume = 6.5f;
        public const float WindowMinGap = 9.0f;
        /// <summary>Черновые реплики владельца-сценариста, текст не менять без его решения.</summary>
        public static readonly string[] Calls = { "Сюда, быстрее!", "За мной!", "Не стой, давай!", "Бегом, бегом!" };

        public event Action<int> Waypoint;
        public event Action Finished;
        public event Action<WindowStop> StoppedAtWindow;
        public event Action WaitingForPlayer;

        readonly IYarikBody _yarik;
        readonly IPlayerRef _player;
        readonly IYarikGun _gun;
        readonly IYarikWorld _world;
        readonly IThreatSource _threats;
        readonly IRandom _rng;

        public List<Vec3> Path = new List<Vec3>();
        public List<float> Cum = new List<float>();
        public float S;
        public float PlayerS;
        public LeaderState State = LeaderState.Idle;
        public float RunSpeed = Speed;
        public float WindowChance = 0.55f;
        public float WindowTimeMin = 2.4f, WindowTimeMax = 4.5f;
        public bool CallsEnabled = true;
        public List<WindowStop> Stops = new List<WindowStop>();
        public float Lateral;
        public float CurrentSpeed;

        float _waitT;
        float _callT = 3.0f;
        float _windowLeft;
        int _curStop = -1;
        float _duckT;
        float _blockedT;
        int _lastWp;

        /// <summary>gun и threats можно не передавать: тогда у окон не останавливается (как без yarik.gun).</summary>
        public YarikLeader(IYarikBody yarik, IPlayerRef player, IYarikWorld world, IRandom rng,
            IYarikGun gun = null, IThreatSource threats = null)
        {
            _yarik = yarik; _player = player; _world = world; _rng = rng; _gun = gun; _threats = threats;
        }

        public string StateName => State.ToString().ToLowerInvariant();
        public int CurrentStop => _curStop;

        // ---------------------------------------------------------------- маршрут

        public void SetPath(IEnumerable<Vec3> route)
        {
            Path = route.ToList();
            Cum.Clear();
            float acc = 0f;
            Cum.Add(0f);
            for (int i = 1; i < Path.Count; i++)
            {
                acc += Path[i].DistanceTo(Path[i - 1]);
                Cum.Add(acc);
            }
            S = 0f; PlayerS = 0f;
            Stops.Clear();
        }

        public float Length => Cum.Count > 0 ? Cum[Cum.Count - 1] : 0f;

        /// <summary>Точка маршрута на длине d.</summary>
        public Vec3 Sample(float d)
        {
            d = YMath.Clamp(d, 0f, Length);
            for (int i = 1; i < Path.Count; i++)
            {
                if (d <= Cum[i])
                {
                    float seg = Cum[i] - Cum[i - 1];
                    return Vec3.Lerp(Path[i - 1], Path[i], seg < 0.0001f ? 0f : (d - Cum[i - 1]) / seg);
                }
            }
            return Path[Path.Count - 1];
        }

        public Vec3 Tangent(float d)
        {
            Vec3 a = Sample(Math.Max(d - 0.3f, 0f));
            Vec3 b = Sample(Math.Min(d + 0.3f, Length));
            Vec3 t = (b - a).WithY(0f);
            return t.Length() > 0.001f ? t.Normalized() : Vec3.Forward;
        }

        /// <summary>
        /// Маршрут по коридору 2 этажа от люка к x = toX (corridor_path). f2 — School.F2 (4,35),
        /// hatchBottom — мировая позиция маркера HatchBottom.
        /// </summary>
        public static List<Vec3> CorridorPath(float f2, Vec3 hatchBottom, float toX = 20.0f)
        {
            var o = new List<Vec3>();
            Vec3 hb = hatchBottom;
            o.Add(new Vec3(hb.X, f2, hb.Z));
            o.Add(new Vec3(hb.X, f2, 2.0f));
            o.Add(new Vec3(hb.X + 0.6f, f2, 3.5f));
            float step = toX > hb.X ? 4.0f : -4.0f;
            float x = hb.X + 0.6f;
            while (Math.Abs(toX - x) > 4.0f)
            {
                x += step;
                o.Add(new Vec3(x, f2, 3.5f));
            }
            o.Add(new Vec3(toX, f2, 3.5f));
            return o;
        }

        /// <summary>Окна рядом с маршрутом → точки остановок (только этаж маршрута). Возвращает число остановок.</summary>
        public int FindWindows(IEnumerable<WindowInfo> windows, float maxDist = 5.0f)
        {
            Stops.Clear();
            if (Path.Count < 2) return 0;
            var found = new List<WindowStop>();
            foreach (var w in windows)
            {
                float floorY = w.FloorY ?? (w.Pos.Y - 1.8f);
                if (Math.Abs(floorY - Path[0].Y) > 0.6f) continue;
                float best = 1e9f, bestS = 0f;
                float d = 0f;
                while (d <= Length)
                {
                    Vec3 q = Sample(d);
                    float dd = Hypot(q.X - w.Pos.X, q.Z - w.Pos.Z);
                    if (dd < best) { best = dd; bestS = d; }
                    d += 0.5f;
                }
                if (best <= maxDist)
                    found.Add(new WindowStop { S = bestS, Pos = w.Pos, Out = w.Out, SizeX = w.SizeX, SizeY = w.SizeY, Glass = w.Glass });
            }
            found = found.OrderBy(f => f.S).ToList();
            float last = -999f;
            foreach (var f in found)
            {
                if (f.S - last >= WindowMinGap && f.S > 4.0f)
                {
                    Stops.Add(f);
                    last = f.S;
                }
            }
            return Stops.Count;
        }

        // ---------------------------------------------------------------- управление

        public void Go()
        {
            if (Path.Count < 2) return;
            State = LeaderState.Run;
            _yarik.ClearLookTarget();
            _yarik.Position = Sample(S);
            if (_gun != null) _gun.BodyTurn = false;
        }

        public void Halt()
        {
            State = LeaderState.Idle;
            SetSpeed(0f);
        }

        /// <summary>Пригнуться и замедлиться (вертолёт прошёл над головой, взрыв).</summary>
        public void Duck(float sec = 1.2f) { _duckT = Math.Max(_duckT, sec); }

        void SetSpeed(float v)
        {
            CurrentSpeed = v;
            _yarik.ExtSpeed = v;
        }

        // ---------------------------------------------------------------- цикл

        /// <summary>Один физический шаг (_physics_process).</summary>
        public void Tick(float dt)
        {
            if (State == LeaderState.Idle || State == LeaderState.Done || Path.Count < 2) return;
            UpdatePlayerS();
            float lead = S - PlayerS;
            _duckT = Math.Max(0f, _duckT - dt);
            if (State != LeaderState.Window)
                _yarik.Crouch = YMath.MoveToward(_yarik.Crouch, _duckT > 0f ? 0.55f : 0f, dt * 5.0f);
            switch (State)
            {
                case LeaderState.Run: Run(dt, lead); break;
                case LeaderState.Wait: DoWait(dt, lead); break;
                case LeaderState.Window: DoWindow(dt); break;
            }
        }

        void Run(float dt, float lead)
        {
            if (_curStop < 0)
            {
                for (int i = 0; i < Stops.Count; i++)
                {
                    var st = Stops[i];
                    if (!st.Used && S >= st.S - 0.4f)
                    {
                        st.Used = true;
                        // порядок как в Godot: сначала бросок кубика, потом проверка цели
                        if (_rng.NextFloat() < WindowChance && WindowHasTarget(st))
                        {
                            BeginWindow(i);
                            return;
                        }
                    }
                }
            }
            if (lead > LeadMax)
            {
                State = LeaderState.Wait; _waitT = 0f; _callT = 0.6f;
                WaitingForPlayer?.Invoke();
                return;
            }
            float want = RunSpeed * (_duckT <= 0f ? 1.0f : 0.65f);
            if (lead < LeadMin) want = Math.Max(want, SpeedFast);
            CurrentSpeed = YMath.MoveToward(CurrentSpeed, want, dt * 14.0f);
            _yarik.ExtSpeed = CurrentSpeed;
            Advance(CurrentSpeed * dt, dt);
            if (S >= Length - 0.05f)
            {
                State = LeaderState.Done; SetSpeed(0f);
                Finished?.Invoke();
            }
        }

        void DoWait(float dt, float lead)
        {
            CurrentSpeed = YMath.MoveToward(CurrentSpeed, 0f, dt * 18.0f);
            _yarik.ExtSpeed = CurrentSpeed;
            Vec3 d = _player.Position - _yarik.Position;
            _yarik.TargetYaw = YMath.YawTo(d.X, d.Z);
            _waitT += dt;
            _callT -= dt;
            if (_callT <= 0f)
            {
                _callT = 3.2f;
                Call();
            }
            if (lead < LeadResume || _waitT > 25.0f) State = LeaderState.Run;
        }

        void Call()
        {
            if (!CallsEnabled) return;
            _yarik.Say("", Calls[_rng.NextInt(Calls.Length)], 1.4f);
        }

        void Advance(float ds, float dt)
        {
            Vec3 ahead = Tangent(S);
            Vec3 from = Sample(S);
            // препятствие впереди: пробуем обойти боком, иначе ждём
            Vec3 side = ahead.Cross(Vec3.Up).Normalized();
            float best = Lateral;
            float[] cands = { Lateral, Lateral + 0.7f, Lateral - 0.7f, 0.0f };
            bool ok = false;
            foreach (float c in cands)
            {
                if (Math.Abs(c) > 1.1f) continue;
                if (!Blocked(from + side * c, ahead)) { best = c; ok = true; break; }
            }
            if (ok)
            {
                Lateral = YMath.MoveToward(Lateral, best, 3.0f * dt);
                _blockedT = 0f;
                S += ds;
            }
            else
            {
                _blockedT += dt;
                if (_blockedT > 1.5f)
                {
                    S += 1.2f;   // застрял: перепрыгиваем препятствие по маршруту
                    _blockedT = 0f;
                }
            }
            Vec3 p = Sample(S) + side * Lateral;
            p = p.WithY(Ground(p));
            Vec3 prev = _yarik.Position;
            _yarik.Position = p;
            Vec3 mv = (p - prev).WithY(0f);
            if (mv.Length() > 0.001f) _yarik.TargetYaw = YMath.YawTo(mv.X, mv.Z);
            _yarik.YawLock = false;
            CheckWaypointEvents();
        }

        void CheckWaypointEvents()
        {
            while (_lastWp + 1 < Cum.Count && S >= Cum[_lastWp + 1])
            {
                _lastWp++;
                Waypoint?.Invoke(_lastWp);
            }
        }

        bool Blocked(Vec3 p, Vec3 dir) => _world.Blocked(p + new Vec3(0, 0.45f, 0), dir, 0.9f);

        float Ground(Vec3 p) => _world.GroundY(p, 0.8f, 1.2f) ?? p.Y;

        void UpdatePlayerS()
        {
            // ближайшая проекция игрока на маршрут, только вперёд от прежней (с запасом назад)
            Vec3 pp = _player.Position;
            float best = 1e9f, bestS = PlayerS;
            float lo = Math.Max(PlayerS - 6.0f, 0f);
            float hi = Math.Min(PlayerS + 14.0f, Length);
            float d = lo;
            while (d <= hi)
            {
                Vec3 q = Sample(d);
                float dd = Hypot(q.X - pp.X, q.Z - pp.Z);
                if (dd < best) { best = dd; bestS = d; }
                d += 0.4f;
            }
            PlayerS = Math.Max(PlayerS - 0.5f, bestS);
            if (best > 12.0f) PlayerS = bestS;   // игрок ушёл далеко от маршрута
        }

        static float Hypot(float x, float z) => (float)Math.Sqrt(x * x + z * z);

        // ---------------------------------------------------------------- окна

        bool WindowHasTarget(WindowStop st)
        {
            if (_gun == null || _threats == null) return false;
            foreach (var n in _threats.InGroups("swat", "police", "heli"))
            {
                if (!n.Alive) continue;
                Vec3 to = n.Position - st.Pos;
                if (to.Dot(st.Out) > 0.0f && to.Length() < 80.0f) return true;
            }
            return false;
        }

        float RandRange(float a, float b) => a + (b - a) * _rng.NextFloat();

        void BeginWindow(int i)
        {
            _curStop = i;
            State = LeaderState.Window;
            _windowLeft = RandRange(WindowTimeMin, WindowTimeMax);
            var st = Stops[i];
            // подоконник на 0,8 м выше пола, а Ярик ростом 1,1 м: подбегает сбоку, запрыгивает на подоконник,
            // выбивает стекло и стреляет. Точки считаются один раз.
            Vec3 outv = st.Out;
            Vec3 along = outv.Cross(Vec3.Up).Normalized();
            Vec3 floorPt = st.Pos - outv * 0.95f;
            float side = (floorPt - _yarik.Position).Dot(along) < 0.0f ? 1.0f : -1.0f;
            floorPt = floorPt + along * (0.55f * -side);
            floorPt = floorPt.WithY(_yarik.Position.Y);
            Vec3 sill = st.Pos - outv * 0.12f + along * (0.4f * -side);
            sill = sill.WithY(st.Pos.Y - st.SizeY * 0.5f + 0.05f);
            st.FloorPt = floorPt; st.SillPt = sill;
            st.Phase = WindowPhase.Approach; st.T = 0f;
            StoppedAtWindow?.Invoke(st);
            _gun.SetTargetGroups("swat", "police", "heli");
            _gun.NeedsLos = false;
            _gun.PauseScale = 0.45f;
            _gun.BodyTurn = true;
            _yarik.YawLock = true;
        }

        void DoWindow(float dt)
        {
            var st = Stops[_curStop];
            CurrentSpeed = YMath.MoveToward(CurrentSpeed, 0f, dt * 20.0f);
            _yarik.ExtSpeed = CurrentSpeed;
            switch (st.Phase)
            {
                case WindowPhase.Approach:
                {
                    Vec3 to = (st.FloorPt - _yarik.Position).WithY(0f);
                    if (to.Length() > 0.06f)
                    {
                        _yarik.Position = _yarik.Position + to.Normalized() * Math.Min(to.Length(), 5.0f * dt);
                        _yarik.ExtSpeed = 4.0f;
                        _yarik.TargetYaw = YMath.YawTo(to.X, to.Z);
                    }
                    else
                    {
                        st.Phase = WindowPhase.HopUp; st.T = 0f; st.From = _yarik.Position;
                        _yarik.TargetYaw = YMath.YawTo(st.Out.X, st.Out.Z);   // лицом наружу
                    }
                    break;
                }
                case WindowPhase.HopUp:
                {
                    st.T += dt;
                    float k = YMath.Clamp(st.T / 0.38f, 0f, 1f);
                    Vec3 p = Vec3.Lerp(st.From, st.SillPt, k);
                    p = p.WithY(p.Y + (float)Math.Sin(k * Math.PI) * 0.35f);
                    _yarik.Position = p;
                    _yarik.Flying = false;
                    if (k >= 1.0f)
                    {
                        st.Phase = WindowPhase.Fire;
                        var glass = st.Glass;
                        if (glass != null && !glass.Broken) glass.Shatter(st.Out * 4.0f);   // выбил стекло
                    }
                    break;
                }
                case WindowPhase.Fire:
                {
                    _windowLeft -= dt;
                    if (!_gun.HasTarget && _windowLeft > 0.8f) _windowLeft -= dt;
                    _yarik.Crouch = YMath.MoveToward(_yarik.Crouch, 0f, dt * 6.0f);
                    if (_windowLeft <= 0f)
                    {
                        st.Phase = WindowPhase.HopDown; st.T = 0f; st.From = _yarik.Position;
                        _gun.Lower();
                    }
                    break;
                }
                case WindowPhase.HopDown:
                {
                    st.T += dt;
                    float k = YMath.Clamp(st.T / 0.32f, 0f, 1f);
                    Vec3 p = Vec3.Lerp(st.From, st.FloorPt, k);
                    p = p.WithY(p.Y + (float)Math.Sin(k * Math.PI) * 0.25f);
                    _yarik.Position = p;
                    if (k >= 1.0f)
                    {
                        _gun.SetTargetGroups("swat", "police");
                        _gun.NeedsLos = true;
                        _gun.PauseScale = 1.0f;
                        _gun.BodyTurn = false;
                        _curStop = -1;
                        State = LeaderState.Run;
                        _yarik.YawLock = false;
                    }
                    break;
                }
            }
        }
    }
}
