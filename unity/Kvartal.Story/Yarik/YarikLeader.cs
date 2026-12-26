using System;
using Kvartal.Contracts;
using System.Collections.Generic;
using System.Linq;

namespace Kvartal.Story.Yarik
{
    public enum LeaderState { Idle, Run, Wait, Window, Done }

    public enum WindowPhase { Approach, HopUp, Fire, HopDown }

    /// <summary>At a window stop, s is the route distance to the window. Compute the rest when the stop begins.</summary>
    public sealed class WindowStop
    {
        public double S;
        public Vec3 Pos, Out;
        public float SizeX, SizeY;
        public IGlass Glass;
        public bool Used;
        public Vec3 FloorPt, SillPt, From;
        public WindowPhase Phase;
        public double T;
    }

    /// <summary>
    /// AI leader from scripts/yarik/yarik_leader.gd. Yarik runs ahead of the player along the route, maintaining a lead.
    /// He waits and calls if the player falls behind. At some windows he jumps onto the sill and fires back.
    /// Call <see cref="Tick"/> once per physics step. Pass “Follow me!” («За мной!») and the other original Godot lines through
    /// IYarikBody.Say. Always show subtitles and play the voice recording if available.
    /// </summary>
    public sealed class YarikLeader
    {
        public const float Speed = 5.2f;
        public const float SpeedFast = 6.4f;
        public const float LeadMin = 3.0f;
        public const float LeadMax = 8.5f;
        public const float LeadResume = 6.5f;
        public const float WindowMinGap = 9.0f;
        /// <summary>The owner wrote these draft lines. Only the owner can authorize wording changes.</summary>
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
        public List<double> Cum = new List<double>();
        // use double scalars like GDScript float to match Godot's threshold crossings step for step
        public double S;
        public double PlayerS;
        public LeaderState State = LeaderState.Idle;
        public float RunSpeed = Speed;
        public float WindowChance = 0.55f;
        public float WindowTimeMin = 2.4f, WindowTimeMax = 4.5f;
        public bool CallsEnabled = true;
        public List<WindowStop> Stops = new List<WindowStop>();
        public double Lateral;
        public double CurrentSpeed;

        double _waitT;
        double _callT = 3.0;
        double _windowLeft;
        int _curStop = -1;
        double _duckT;
        double _blockedT;
        int _lastWp;

        /// <summary>Omit gun and threats to skip window stops, as when yarik.gun is absent.</summary>
        public YarikLeader(IYarikBody yarik, IPlayerRef player, IYarikWorld world, IRandom rng,
            IYarikGun gun = null, IThreatSource threats = null)
        {
            _yarik = yarik; _player = player; _world = world; _rng = rng; _gun = gun; _threats = threats;
        }

        public string StateName => State.ToString().ToLowerInvariant();
        public int CurrentStop => _curStop;

        // ---------------------------------------------------------------- route

        public void SetPath(IEnumerable<Vec3> route)
        {
            Path = route.ToList();
            Cum.Clear();
            double acc = 0.0;
            Cum.Add(0.0);
            for (int i = 1; i < Path.Count; i++)
            {
                acc += Path[i].DistanceTo(Path[i - 1]);
                Cum.Add(acc);
            }
            S = 0.0; PlayerS = 0.0;
            Stops.Clear();
        }

        public double Length => Cum.Count > 0 ? Cum[Cum.Count - 1] : 0.0;

        /// <summary>Point at distance d along the route.</summary>
        public Vec3 Sample(double d)
        {
            d = Math.Min(Math.Max(d, 0.0), Length);
            for (int i = 1; i < Path.Count; i++)
            {
                if (d <= Cum[i])
                {
                    double seg = Cum[i] - Cum[i - 1];
                    return Vec3.Lerp(Path[i - 1], Path[i], seg < 0.0001 ? 0f : (float)((d - Cum[i - 1]) / seg));
                }
            }
            return Path[Path.Count - 1];
        }

        public Vec3 Tangent(double d)
        {
            Vec3 a = Sample(Math.Max(d - 0.3, 0.0));
            Vec3 b = Sample(Math.Min(d + 0.3, Length));
            Vec3 t = (b - a).WithY(0f);
            return t.Length > 0.001f ? t.Normalized() : Vec3.Forward;
        }

        /// <summary>
        /// Second-floor corridor route from the hatch to x = toX (corridor_path). f2 is School.F2 (4.35).
        /// hatchBottom is the world position of the HatchBottom marker.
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

        /// <summary>Make stops from nearby windows on the route's floor only. Return the number of stops.</summary>
        public int FindWindows(IEnumerable<WindowInfo> windows, float maxDist = 5.0f)
        {
            Stops.Clear();
            if (Path.Count < 2) return 0;
            var found = new List<WindowStop>();
            foreach (var w in windows)
            {
                float floorY = w.FloorY ?? (w.Pos.Y - 1.8f);
                if (Math.Abs(floorY - Path[0].Y) > 0.6f) continue;
                float best = 1e9f; double bestS = 0.0;
                double d = 0.0;
                while (d <= Length)
                {
                    Vec3 q = Sample(d);
                    float dd = Hypot(q.X - w.Pos.X, q.Z - w.Pos.Z);
                    if (dd < best) { best = dd; bestS = d; }
                    d += 0.5;
                }
                if (best <= maxDist)
                    found.Add(new WindowStop { S = bestS, Pos = w.Pos, Out = w.Out, SizeX = w.SizeX, SizeY = w.SizeY, Glass = w.Glass });
            }
            found = found.OrderBy(f => f.S).ToList();
            double last = -999.0;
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

        // ---------------------------------------------------------------- controls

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

        /// <summary>Crouch and slow down after a helicopter passes overhead or an explosion occurs.</summary>
        public void Duck(float sec = 1.2f) { _duckT = Math.Max(_duckT, (double)sec); }

        void SetSpeed(double v)
        {
            CurrentSpeed = v;
            _yarik.ExtSpeed = (float)v;
        }

        // ---------------------------------------------------------------- main loop

        /// <summary>One physics step (_physics_process).</summary>
        public void Tick(double dt)
        {
            if (State == LeaderState.Idle || State == LeaderState.Done || Path.Count < 2) return;
            UpdatePlayerS();
            double lead = S - PlayerS;
            _duckT = Math.Max(0.0, _duckT - dt);
            if (State != LeaderState.Window)
                _yarik.Crouch = (float)YMath.MoveToward((double)_yarik.Crouch, _duckT > 0.0 ? 0.55 : 0.0, dt * 5.0);
            switch (State)
            {
                case LeaderState.Run: Run(dt, lead); break;
                case LeaderState.Wait: DoWait(dt, lead); break;
                case LeaderState.Window: DoWindow(dt); break;
            }
        }

        void Run(double dt, double lead)
        {
            if (_curStop < 0)
            {
                for (int i = 0; i < Stops.Count; i++)
                {
                    var st = Stops[i];
                    if (!st.Used && S >= st.S - 0.4)
                    {
                        st.Used = true;
                        // match Godot's order by rolling before checking for a target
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
                State = LeaderState.Wait; _waitT = 0.0; _callT = 0.6;
                WaitingForPlayer?.Invoke();
                return;
            }
            double want = RunSpeed * (_duckT <= 0.0 ? 1.0 : 0.65);
            if (lead < LeadMin) want = Math.Max(want, (double)SpeedFast);
            CurrentSpeed = YMath.MoveToward(CurrentSpeed, want, dt * 14.0);
            _yarik.ExtSpeed = (float)CurrentSpeed;
            Advance(CurrentSpeed * dt, dt);
            if (S >= Length - 0.05)
            {
                State = LeaderState.Done; SetSpeed(0f);
                Finished?.Invoke();
            }
        }

        void DoWait(double dt, double lead)
        {
            CurrentSpeed = YMath.MoveToward(CurrentSpeed, 0.0, dt * 18.0);
            _yarik.ExtSpeed = (float)CurrentSpeed;
            Vec3 d = _player.Position - _yarik.Position;
            _yarik.TargetYaw = YMath.YawTo(d.X, d.Z);
            _waitT += dt;
            _callT -= dt;
            if (_callT <= 0f)
            {
                _callT = 3.2;
                Call();
            }
            if (lead < LeadResume || _waitT > 25.0) State = LeaderState.Run;
        }

        void Call()
        {
            if (!CallsEnabled) return;
            _yarik.Say("", Calls[_rng.NextInt(Calls.Length)], 1.4f);
        }

        void Advance(double ds, double dt)
        {
            Vec3 ahead = Tangent(S);
            Vec3 from = Sample(S);
            // obstacle ahead, so try sidestepping or wait if blocked
            Vec3 side = ahead.Cross(Vec3.Up).Normalized();
            double best = Lateral;
            double[] cands = { Lateral, Lateral + 0.7, Lateral - 0.7, 0.0 };
            bool ok = false;
            foreach (double c in cands)
            {
                if (Math.Abs(c) > 1.1) continue;
                if (!Blocked(from + side * (float)c, ahead)) { best = c; ok = true; break; }
            }
            if (ok)
            {
                Lateral = YMath.MoveToward(Lateral, best, 3.0 * dt);
                _blockedT = 0.0;
                S += ds;
            }
            else
            {
                _blockedT += dt;
                if (_blockedT > 1.5)
                {
                    S += 1.2;   // if stuck, jump over the obstacle along the route
                    _blockedT = 0.0;
                }
            }
            Vec3 p = Sample(S) + side * (float)Lateral;
            p = p.WithY(Ground(p));
            Vec3 prev = _yarik.Position;
            _yarik.Position = p;
            Vec3 mv = (p - prev).WithY(0f);
            if (mv.Length > 0.001f) _yarik.TargetYaw = YMath.YawTo(mv.X, mv.Z);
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
            // project the player onto the nearest point ahead of the previous projection, allowing some backtracking
            Vec3 pp = _player.Position;
            float best = 1e9f; double bestS = PlayerS;
            double lo = Math.Max(PlayerS - 6.0, 0.0);
            double hi = Math.Min(PlayerS + 14.0, Length);
            double d = lo;
            while (d <= hi)
            {
                Vec3 q = Sample(d);
                float dd = Hypot(q.X - pp.X, q.Z - pp.Z);
                if (dd < best) { best = dd; bestS = d; }
                d += 0.4;
            }
            PlayerS = Math.Max(PlayerS - 0.5, bestS);
            if (best > 12.0f) PlayerS = bestS;   // player strayed far from the route
        }

        static float Hypot(float x, float z) => (float)Math.Sqrt(x * x + z * z);

        // ---------------------------------------------------------------- windows

        bool WindowHasTarget(WindowStop st)
        {
            if (_gun == null || _threats == null) return false;
            foreach (var n in _threats.InGroups("swat", "police", "heli"))
            {
                if (!n.Alive) continue;
                Vec3 to = n.Position - st.Pos;
                if (to.Dot(st.Out) > 0.0f && to.Length < 80.0f) return true;
            }
            return false;
        }

        double RandRange(float a, float b) => a + (b - a) * (double)_rng.NextFloat();

        void BeginWindow(int i)
        {
            _curStop = i;
            State = LeaderState.Window;
            _windowLeft = RandRange(WindowTimeMin, WindowTimeMax);
            var st = Stops[i];
            // The sill is 0.8 m above the floor and Yarik is 1.1 m tall. He runs up from the side, jumps onto the sill,
            // breaks the glass and fires. Compute the points once.
            Vec3 outv = st.Out;
            Vec3 along = outv.Cross(Vec3.Up).Normalized();
            Vec3 floorPt = st.Pos - outv * 0.95f;
            float side = (floorPt - _yarik.Position).Dot(along) < 0.0f ? 1.0f : -1.0f;
            floorPt = floorPt + along * (0.55f * -side);
            floorPt = floorPt.WithY(_yarik.Position.Y);
            Vec3 sill = st.Pos - outv * 0.12f + along * (0.4f * -side);
            sill = sill.WithY(st.Pos.Y - st.SizeY * 0.5f + 0.05f);
            st.FloorPt = floorPt; st.SillPt = sill;
            st.Phase = WindowPhase.Approach; st.T = 0.0;
            StoppedAtWindow?.Invoke(st);
            _gun.SetTargetGroups("swat", "police", "heli");
            _gun.NeedsLos = false;
            _gun.PauseScale = 0.45f;
            _gun.BodyTurn = true;
            _yarik.YawLock = true;
        }

        void DoWindow(double dt)
        {
            var st = Stops[_curStop];
            CurrentSpeed = YMath.MoveToward(CurrentSpeed, 0.0, dt * 20.0);
            _yarik.ExtSpeed = (float)CurrentSpeed;
            switch (st.Phase)
            {
                case WindowPhase.Approach:
                {
                    Vec3 to = (st.FloorPt - _yarik.Position).WithY(0f);
                    if (to.Length > 0.06f)
                    {
                        _yarik.Position = _yarik.Position + to.Normalized() * (float)Math.Min(to.Length, 5.0 * dt);
                        _yarik.ExtSpeed = 4.0f;
                        _yarik.TargetYaw = YMath.YawTo(to.X, to.Z);
                    }
                    else
                    {
                        st.Phase = WindowPhase.HopUp; st.T = 0.0; st.From = _yarik.Position;
                        _yarik.TargetYaw = YMath.YawTo(st.Out.X, st.Out.Z);   // facing outward
                    }
                    break;
                }
                case WindowPhase.HopUp:
                {
                    st.T += dt;
                    double k = Math.Min(Math.Max(st.T / 0.38, 0.0), 1.0);
                    Vec3 p = Vec3.Lerp(st.From, st.SillPt, (float)k);
                    p = p.WithY(p.Y + (float)(Math.Sin(k * Math.PI) * 0.35));
                    _yarik.Position = p;
                    _yarik.Flying = false;
                    if (k >= 1.0)
                    {
                        st.Phase = WindowPhase.Fire;
                        var glass = st.Glass;
                        if (glass != null && !glass.Broken) glass.Shatter(st.Out * 4.0f);   // broke the glass
                    }
                    break;
                }
                case WindowPhase.Fire:
                {
                    _windowLeft -= dt;
                    if (!_gun.HasTarget && _windowLeft > 0.8) _windowLeft -= dt;
                    _yarik.Crouch = (float)YMath.MoveToward((double)_yarik.Crouch, 0.0, dt * 6.0);
                    if (_windowLeft <= 0.0)
                    {
                        st.Phase = WindowPhase.HopDown; st.T = 0.0; st.From = _yarik.Position;
                        _gun.Lower();
                    }
                    break;
                }
                case WindowPhase.HopDown:
                {
                    st.T += dt;
                    double k = Math.Min(Math.Max(st.T / 0.32, 0.0), 1.0);
                    Vec3 p = Vec3.Lerp(st.From, st.FloorPt, (float)k);
                    p = p.WithY(p.Y + (float)(Math.Sin(k * Math.PI) * 0.25));
                    _yarik.Position = p;
                    if (k >= 1.0)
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
