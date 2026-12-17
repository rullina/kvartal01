using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI.Tests
{
    /// <summary>Генератор с постоянным значением (для проверки границ диапазонов).</summary>
    public sealed class ConstRandom : IRandom
    {
        readonly double v;
        public int Draws;
        public ConstRandom(double v) { this.v = v; }
        public double Randf() { Draws++; return v; }
    }

    public sealed class FakeTarget : IAimTarget
    {
        public Vec3 Pos;
        public Vec3 Position => Pos;
    }

    public sealed class FakeCover : ICover
    {
        public Vec3 Pos;
        public float R = 0.9f;
        public bool Valid = true;
        public Vec3 Position => Pos;
        public float Radius => R;
        public bool IsValid => Valid;
        public FakeCover(float x, float y, float z) { Pos = new Vec3(x, y, z); }
    }

    public sealed class FakeLos : ILineOfSight
    {
        public bool Clear = true;
        public bool ClearShot(IPoliceActor shooter, IAimTarget target) => Clear;
    }

    public sealed class FakeMap : IMapMarkers
    {
        public readonly Dictionary<string, Vec3> Markers = new Dictionary<string, Vec3>();
        public bool TryFind(string name, out Vec3 position) => Markers.TryGetValue(name, out position);
    }

    /// <summary>Заглушка бойца. Движение и расход случайных чисел те же, что в tools/unity-ai/godot/stub_actor.gd.</summary>
    public sealed class FakePolice : IPoliceActor
    {
        static readonly double[] Speed = { 1.4, 3.5, 6.0 };
        readonly IRandom rng;
        public bool Valid = true;
        public bool IsAlive = true;
        public string State = "idle"; // idle | move | down | knocked | rising
        public bool Goal;
        public Vec3 GoalPos;
        public int Pace = 1;
        public bool CoverGoal;
        public bool Crouch;
        public IAimTarget AimNode;
        public bool AimHold;
        public int Shots;
        public int TakeCoverCalls;
        public Vec3 LastCoverPoint;
        string kind;
        Vec3 pos;

        public FakePolice(IRandom rng, string kind) { this.rng = rng; this.kind = kind; }

        public bool IsValid => Valid;
        public bool Alive => IsAlive;
        public bool IsDown => State == "down" || State == "knocked";
        public bool IsRising => State == "rising";
        public bool HasGoal => Goal;
        public string Kind => kind;
        public Vec3 Position { get => pos; set => pos = value; }
        public bool CrouchWanted { get => Crouch; set => Crouch = value; }

        public event Action GotUp;
        public void RaiseGotUp() { GotUp?.Invoke(); }

        public void AimAt(IAimTarget target, bool hold) { AimNode = target; AimHold = hold; }

        public void ShootAt(IAimTarget target)
        {
            AimNode = target;
            if (target == null || !IsAlive) return;
            Shots += kind == "swat" ? 3 : 1 + (rng.Randf() < 0.45 ? 1 : 0);
        }

        public void TakeCover(Vec3 p)
        {
            TakeCoverCalls++;
            LastCoverPoint = p;
            Go(p, 1, true);
        }

        void Go(Vec3 p, int pace, bool cover)
        {
            if (!IsAlive) return;
            GoalPos = p; Goal = true; Pace = pace; CoverGoal = cover;
            Crouch = false;
        }

        public void Step(double dt)
        {
            if (!IsAlive || !Goal || State == "rising") return;
            Vec3 rest = (GoalPos - pos).WithY(0f);
            if (rest.Length < 0.45f)
            {
                Goal = false;
                if (CoverGoal) Crouch = true;
            }
            else
            {
                double d = Math.Min(Speed[Pace] * dt, rest.Length);
                pos = pos + rest.Normalized() * (float)d;
            }
        }
    }

    public sealed class FakePoliceSpawner : IPoliceSpawner
    {
        public readonly List<FakePolice> Made = new List<FakePolice>();
        readonly IRandom rng;
        public FakePoliceSpawner(IRandom rng) { this.rng = rng; }
        public IPoliceActor Take(string kind)
        {
            var a = new FakePolice(rng, kind);
            Made.Add(a);
            return a;
        }
    }

    /// <summary>Заглушка гражданского, как tools/unity-ai/godot/stub_actor.gd (kind = civilian).</summary>
    public sealed class FakeCivilian : ICrowdActor
    {
        static readonly double[] Speed = { 1.4, 3.5, 6.0 };
        readonly IRandom rng;
        public bool Valid = true;
        public bool IsAlive = true;
        public string State = "idle";
        public bool Goal;
        public Vec3 GoalPos;
        public int Pace = 1;
        public bool Flee;
        public bool Freed;
        public float Yaw;
        public double Scream;
        public int PanicCalls;
        Vec3 pos;

        public FakeCivilian(IRandom rng) { this.rng = rng; }

        public bool IsValid => Valid && !Freed;
        public bool Alive => IsAlive;
        public bool IsDown => State == "down" || State == "knocked";
        public bool HasGoal => Goal;
        public bool IsIdle => State == "idle";
        public Vec3 Position => pos;
        public bool Fleeing { get => Flee; set => Flee = value; }

        public void Place(Vec3 position, float yaw) { pos = position; Yaw = yaw; }

        public void RunTo(Vec3 p) => Go(p, Flee ? 2 : 1);

        public void Panic(Vec3 from)
        {
            PanicCalls++;
            if (!IsAlive) return;
            bool first = !Flee;
            Flee = true;
            Vec3 away = (pos - from).WithY(0f);
            if (away.Length < 0.1f) away = new Vec3((float)(rng.Randf() - 0.5), 0f, (float)(rng.Randf() - 0.5));
            away = RotateY(away.Normalized(), (float)rng.Range(-0.8, 0.8));
            if (first) Scream = rng.Range(0.1, 1.2);
            Go(pos + away * (float)rng.Range(14.0, 28.0), 2);
        }

        /// <summary>Vector3.rotated(Vector3.UP, a) в Godot: против часовой стрелки при взгляде сверху вниз.</summary>
        static Vec3 RotateY(Vec3 v, float a)
        {
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new Vec3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
        }

        void Go(Vec3 p, int pace)
        {
            if (!IsAlive) return;
            GoalPos = p; Goal = true; Pace = pace;
        }

        public void Free() { Freed = true; }

        public void Step(double dt)
        {
            if (!IsAlive || !Goal || State == "rising") return;
            Vec3 rest = (GoalPos - pos).WithY(0f);
            if (rest.Length < 0.45f) Goal = false;
            else
            {
                double d = Math.Min(Speed[Pace] * dt, rest.Length);
                pos = pos + rest.Normalized() * (float)d;
            }
        }
    }

    public sealed class FakeCivilianSpawner : ICrowdSpawner
    {
        public readonly List<FakeCivilian> Made = new List<FakeCivilian>();
        readonly IRandom rng;
        public FakeCivilianSpawner(IRandom rng) { this.rng = rng; }
        public ICrowdActor CreateCivilian()
        {
            var a = new FakeCivilian(rng);
            Made.Add(a);
            return a;
        }
    }

    public sealed class FakeBed : IPanicBed
    {
        public float Db = -60f;
        public void SetVolumeDb(float db) { Db = db; }
    }
}
