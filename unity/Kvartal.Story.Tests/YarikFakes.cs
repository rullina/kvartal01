using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using Kvartal.Story;
using Kvartal.Story.Yarik;

namespace Kvartal.Story.Tests
{
    public sealed class FakeYarik : IYarikBody
    {
        public Vec3 Position { get; set; }
        public float TargetYaw { get; set; }
        public float ExtSpeed { get; set; }
        public float Crouch { get; set; }
        public bool YawLock { get; set; }
        public bool Flying { get; set; }
        public Vec3 PoseL { get; set; }
        public float PoseLK { get; set; }
        public Vec3 PoseR { get; set; }
        public float PoseRK { get; set; }
        public float Talking { get; set; }
        public int Step;
        public List<(int step, string voice, string text, float sec)> Says = new List<(int, string, string, float)>();
        public int LookCleared;

        public void Say(string voiceName, string subtitle, float seconds)
        {
            Says.Add((Step, voiceName, subtitle, seconds));
            Talking = seconds;
        }

        public void ClearLookTarget() { LookCleared++; }
    }

    public sealed class FakeGun : IYarikGun
    {
        public bool Enabled { get; set; } = true;
        public bool BodyTurn { get; set; } = true;
        public bool NeedsLos { get; set; } = true;
        public float PauseScale { get; set; } = 1f;
        public bool HasTarget { get; set; }
        public string[] Groups = { "swat", "police" };
        public int Lowered;
        public void SetTargetGroups(params string[] groups) { Groups = groups; }
        public void Lower() { Lowered++; }
    }

    public sealed class FakePlayer : IPlayerRef
    {
        public Vec3 Position { get; set; }
        public Vec3 CameraPosition { get; set; }
    }

    /// <summary>Плоский пол на высоте Floor, препятствия задаются предикатом.</summary>
    public sealed class FakeWorld : IYarikWorld
    {
        public float Floor;
        public Func<Vec3, Vec3, bool> BlockedFn = (a, b) => false;
        public float? GroundY(Vec3 p, float up, float down) => Floor;
        public bool Blocked(Vec3 from, Vec3 dir, float length) => BlockedFn(from, dir);
    }

    public sealed class FakeHatch : IHatch
    {
        public bool IsOpen { get; set; }
        public Vec3 Center { get; set; } = new Vec3(-18.95f, 8.45f, -1.65f);
        public Vec3 TopPoint { get; set; } = new Vec3(-18.95f, 9.02f, -2.75f);
        public Vec3 LidPivotPosition { get; set; } = new Vec3(-18.4f, 9.1f, -1.65f);
        public float RoofHeightValue = 9.0f;
        public List<Vec3> Path = new List<Vec3>
        {
            new Vec3(-18.95f, 9.5f, -2.75f), new Vec3(-18.6f, 9.5f, -1.65f), new Vec3(-18.6f, 8.4f, -1.65f),
            new Vec3(-18.6f, 4.37f, -1.65f), new Vec3(-19.85f, 4.35f, -1.65f),
        };
        public IReadOnlyList<Vec3> DescendPath => Path;
        public List<float> Opens = new List<float>();
        public int Installs;
        public float RoofHeight(float x, float z) => RoofHeightValue;
        public void Open(float seconds) { if (IsOpen) return; IsOpen = true; Opens.Add(seconds); }
        public void InstallLid() { Installs++; }
    }

    public sealed class FakeProp : ICarryProp
    {
        public bool Visible { get; set; }
        public Vec3 Position { get; set; }
        public float[] Carry;
        public int Attached;
        public void AttachToLeftHand(float[] carryPose) { Carry = carryPose; Attached++; }
    }

    /// <summary>Парта: сама двигается со скоростью, не дальше стены.</summary>
    public sealed class FakeDesk : IDesk
    {
        public bool IsValid { get; set; } = true;
        public Vec3 Position { get; set; }
        public bool Frozen { get; set; } = true;
        public Vec3 LinearVelocity { get; set; }
        public float? WallZ;   // дальше этой z парта не едет (движется к −Z)

        public void Step(float dt)
        {
            if (Frozen) return;
            Vec3 p = Position + LinearVelocity * dt;
            if (WallZ.HasValue && p.Z < WallZ.Value) { p = new Vec3(p.X, p.Y, WallZ.Value); LinearVelocity = Vec3.Zero; }
            Position = p;
        }
    }

    public sealed class FakeCover : ICoverObject
    {
        public Vec3 Position { get; set; }
    }

    public sealed class FakeThreat : IThreat
    {
        public Vec3 Position { get; set; }
        public bool Alive { get; set; } = true;
    }

    public sealed class FakeThreats : IThreatSource
    {
        public List<FakeThreat> All = new List<FakeThreat>();
        public IEnumerable<IThreat> InGroups(params string[] groups) { foreach (var t in All) yield return t; }
    }

    public sealed class FakeGlass : IGlass
    {
        public bool Broken { get; private set; }
        public Vec3 Impulse;
        public int ShatterStep = -1;
        public FakeYarik Clock;
        public void Shatter(Vec3 impulse) { Broken = true; Impulse = impulse; ShatterStep = Clock?.Step ?? -1; }
    }

    /// <summary>Случайные числа по сценарию; когда сценарий кончился, повторяет последнее значение.</summary>
    public sealed class FakeRandom : IRandom
    {
        readonly Queue<float> _floats = new Queue<float>();
        float _last;
        public int Ints;
        public FakeRandom(params float[] script) { foreach (var f in script) _floats.Enqueue(f); }
        public float NextFloat() { if (_floats.Count > 0) _last = _floats.Dequeue(); return _last; }
        public int NextInt(int n) { Ints++; return Ints % n; }
    }

    public sealed class FakeLid : ILidPivot { public float RotationZ { get; set; } }
}
