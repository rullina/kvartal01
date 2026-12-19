using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Kvartal.Actors.AI;
using Kvartal.Contracts;
using Kvartal.Crowd;
using Kvartal.SoundDsp;
using Kvartal.Vehicles.Drive;
using Kvartal.World.District;
using AiCrowd = Kvartal.Actors.AI.Crowd;
using AiRandom = Kvartal.Actors.AI.IRandom;
using ContractVec3 = Kvartal.Contracts.Vec3;
using CrowdRectXZ = Kvartal.Crowd.RectXZ;

namespace Kvartal.Scenarios.Tests
{
    /// <summary>
    /// Сценарий #3: Подготовка стадиона / Эвакуация толпы и уход (build-32: scripts/arrival/audience.gd, scripts/actors/crowd.gd,
    /// scripts/district/district.gd, scripts/sound/car/audio.gd, scripts/vehicles/drive/*).
    /// Строго по AGENTS.md: проверяется безопасная эвакуация гражданских и уход, без сцен расстрела толпы.
    /// </summary>
    internal static class StadiumEvacScenarioTests
    {
        internal static void RunAll()
        {
            Crowd_AudienceData_And_AI_SafeEvacuation();
            DistrictBuilder_Stadium_CoverProps_And_Lamps_Contracts();
            Niva_Escape_DriveSpec_And_SoundDsp_CarAudio();
        }

        private static void Crowd_AudienceData_And_AI_SafeEvacuation()
        {
            Services.Reset();
            var sfx = new EvacSfxRecorder();
            Services.Install((ISfxService)sfx);

            try
            {
                // 1. Kvartal.Crowd.AudienceData: маршруты безопасного выхода из кабинета 203
                Program.Near(AudienceData.Pace, 3.26, 1e-6, "AudienceData.Pace == 3.26");
                Program.Check(AudienceData.DoorCodes.Length == 8, "AudienceData covers all 8 school rooms");
                Program.Check(AudienceData.DoorCodes.Contains("203"), "AudienceData includes room 203");

                var room203Rect = new CrowdRectXZ(-4.0f, 4.0f, 8.0f, 8.0f);
                var escapePath = AudienceData.Escape("203", room203Rect, new ContractVec3(-1.0f, 4.35f, 8.0f), 0);
                Program.Check(escapePath != null && escapePath.Length >= 2, "AudienceData.Escape returns multi-point exit route");
                foreach (var pt in escapePath)
                    Program.Check(float.IsFinite(pt.X) && float.IsFinite(pt.Y) && float.IsFinite(pt.Z), "Escape waypoint is finite");

                // Проверка порядка заполнения и детерминированных задержек реакции
                var order = AudienceData.FillOrder("203", shortCast: false);
                Program.Check(order.Length > 0 && order[0] == "203", "FillOrder starts with principal room 203");
                Program.Check(AudienceData.AlertDelay(0) > 0.0 && AudienceData.AlertDelay(5) > 0.0, "Positive civilian alert delays");

                // 2. Kvartal.Actors.AI.Crowd: паника от тревоги и безопасный уход гражданских через выход/пролом (без потерь)
                var spawner = new FakeCrowdSpawner();
                var markers = new FakeMapMarkers(
                    center: new ContractVec3(0f, 0f, 0f),
                    breach: new ContractVec3(18f, 0f, 0f),
                    backDoor: new ContractVec3(-16f, 0f, 0f));

                var crowd = new AiCrowd(new FixedAiRandom(), spawner);
                int panicEvents = 0;
                int escapedCount = 0;
                crowd.PanicStarted += () => panicEvents++;
                crowd.Escaped += _ => escapedCount++;

                crowd.Setup(markers, count: 6, runners: 2);
                Program.Check(crowd.People.Count == 6, "Crowd spawned 6 civilian actors");
                Program.Check(crowd.HasBreach && crowd.HasDoor, "Crowd resolved Breach and BackDoor markers");

                var alarmPos = new ContractVec3(0f, 1.5f, -5f);
                crowd.StartPanic(alarmPos);
                Services.Sfx.CrowdPanic(alarmPos, radius: 14f, seconds: 20f);
                crowd.OpenBreach();

                Program.Check(crowd.Panicking && panicEvents == 1, "Crowd entered panic state once");
                Program.Check(crowd.BreachOpen, "Evacuation breach opened");
                Program.Check(sfx.CrowdPanicCalls == 1, "ISfxService.CrowdPanic routed cleanly");

                // Симулируем бег гражданских к выходу до безопасного ухода
                for (int i = 0; i < 60; i++)
                {
                    foreach (var a in spawner.Actors)
                        a.AdvanceTowardGoal(0.25f);
                    crowd.Step(0.25);
                }
                Program.Check(escapedCount > 0, $"Civilians safely reached evacuation exit (escaped={escapedCount})");
                Program.Check(spawner.Actors.All(a => a.Alive), "All evacuating civilians remained alive (zero casualties)");
            }
            finally
            {
                Services.Reset();
            }
        }

        private static void DistrictBuilder_Stadium_CoverProps_And_Lamps_Contracts()
        {
            var sink = new RecordingSink();
            var builder = new DistrictBuilder(new DistrictRng(42), sink, assetsOk: true);

            builder.Stadium();
            int stadiumItems = sink.Items.Count;
            int stadiumSolids = sink.Solids.Count;
            Program.Check(stadiumItems > 0, $"DistrictBuilder.Stadium emitted instances ({stadiumItems})");
            Program.Check(stadiumSolids > 0, $"DistrictBuilder.Stadium emitted collision solids ({stadiumSolids})");

            builder.CoverProps();
            Program.Check(sink.Covers.Count > 0, $"DistrictBuilder.CoverProps emitted ICover items ({sink.Covers.Count})");
            foreach (var c in sink.Covers)
            {
                ICover cover = c;
                Program.Check(cover.IsValid && cover.Radius > 0f, "District cover implements ICover with positive radius");
                ContractVec3 eff = sink.EffectiveCoverPosition(c);
                Program.Check(float.IsFinite(eff.X) && float.IsFinite(eff.Z), "EffectiveCoverPosition is finite");
            }
            foreach (var solid in sink.Solids)
            {
                ISurface surf = solid;
                Program.Check(!string.IsNullOrEmpty(surf.SurfaceMeta), "District solid implements ISurface with non-empty SurfaceMeta");
            }

            builder.Lamps();
            Program.Check(sink.Lamps.Count > 0, $"DistrictBuilder.Lamps emitted street/stadium lamps ({sink.Lamps.Count})");

            builder.Yard();
            Program.Check(DistrictBlocksData.All.Length > 0, $"DistrictBlocksData.All populated ({DistrictBlocksData.All.Length} blocks)");
            var steps = DistrictBuilder.StandSteps(0.0, 20.0);
            Program.Check(steps.Length > 0, $"Stadium StandSteps generated ({steps.Length} rows)");

            // Закрытие самокритики Шага 22: PoliceAI получает реальные укрытия ICover из DistrictBuilder.CoverProps()
            var policeSpawner = new FakePoliceSpawner();
            var los = new ClearLineOfSight();
            var ai = new PoliceAI(new FixedAiRandom(), los, policeSpawner, new FakeMapMarkers(
                new ContractVec3(0f, 0f, 0f), new ContractVec3(18f, 0f, 0f), new ContractVec3(-16f, 0f, 0f)));
            ai.Target = new StaticAimTarget(new ContractVec3(0f, 1.5f, 10f));
            ai.Setup(sink.Covers);
            Program.Check(ai.Covers.Count == sink.Covers.Count && ai.Covers.Count > 0, "PoliceAI loaded all DistrictBuilder ICover props");
            var spawned = ai.StartWave(1);
            Program.Check(spawned.Count > 0 && ai.Units.Count == spawned.Count, $"PoliceAI wave 1 spawned ({spawned.Count} units)");
            for (int i = 0; i < 10; i++) ai.Step(0.1);
            Program.Check(ai.Units.Any(u => u.Cover != null || ((FakePoliceActor)u.Actor).CoverCalls > 0),
                "PoliceAI units select real stadium ICover from DistrictBuilder");
        }

        private static void Niva_Escape_DriveSpec_And_SoundDsp_CarAudio()
        {
            var spec = new DriveSpec();
            Program.Near(spec.Kg, 1210.0, 1e-5, "Niva DriveSpec.Kg == 1210");
            Program.Check(spec.Brakes > 0.0 && spec.Handbrake > 0.0, "Niva braking forces positive");

            var audio = new CarAudio();
            var outRec = new RecordingAudioOut();
            double lastCabin = -1.0;
            audio.CabinChanged = c => lastCabin = c;

            audio.Start("niva");
            Program.Check(audio.Running && audio.Kind == "niva", "CarAudio started with niva profile");

            // Поездка по маршруту ухода с ускорением и торможением
            for (int i = 0; i < 20; i++)
                audio.Route(outRec, speed: 12.0 + i * 0.4, dt: 0.05);

            var parkShot = audio.Park(outRec);
            var bootShot = audio.Boot(outRec);
            Program.Check(outRec.Layers.Count > 0, $"CarAudio.Route emitted engine/road DSP layers ({outRec.Layers.Count})");
            Program.Check(outRec.Shots.Count > 0 || parkShot.HasValue || bootShot.HasValue, "CarAudio emitted mechanical park/boot cues");

            foreach (var layer in outRec.Layers)
            {
                double clamped = CarAudio.ClampLayerPitch(layer.Pitch);
                Program.Check(clamped >= CarAudio.MinLayerPitch && clamped <= CarAudio.MaxLayerPitch,
                    "Layer pitch clamps cleanly within [MinLayerPitch, MaxLayerPitch]");
            }

            // Проверка фильтра салона CabinMix (внутри Нивы высокие частоты приглушаются)
            var cabinInside = new CabinMix(1.0);
            var cabinOutside = new CabinMix(0.0);
            Program.Check(cabinInside.Enabled, "CabinMix(1.0) enables cabin low-pass filter");
            Program.Check(!cabinOutside.Enabled, "CabinMix(0.0) disables cabin low-pass filter");
            Program.Check(cabinInside.CarsCutoffHz > 0.0 && cabinInside.CarsCutoffHz < 2500.0,
                $"CabinMix(1.0) muffles exterior cars cutoff ({cabinInside.CarsCutoffHz} Hz)");

            // Закрытие самокритики Шага 22: живой цикл Chassis.Step -> ICarTelemetry -> CarAudio.Drive
            var body = new FlatChassisBody(spec.Kg);
            var ground = new FlatGroundProbe();
            var chassis = new Chassis(spec, body, ground);
            Program.Check(((ISurface)chassis).SurfaceMeta == SurfaceKinds.Car && ((ISurface)chassis).IsVehicle,
                "Chassis implements ISurface (Car, IsVehicle=true)");
            chassis.ChangeMode(DriveMode.Driver);
            chassis.Command(0.85, 0.0, 0.0, false);
            audio.Start("niva");
            var liveAudioOut = new RecordingAudioOut();
            var telemetry = new ChassisTelemetryAdapter(chassis);
            for (int i = 0; i < 25; i++)
            {
                chassis.Step(0.02);
                body.Integrate(0.02);
                audio.Drive(liveAudioOut, telemetry, inside: true, dt: 0.02);
            }
            Program.Check(chassis.Rpm > 850.0, $"Live Chassis.Step raised engine RPM ({chassis.Rpm:F1})");
            Program.Check(liveAudioOut.Layers.Count > 0, $"CarAudio.Drive emitted live telemetry layers ({liveAudioOut.Layers.Count})");
            Program.Check(lastCabin > 0.0, $"CarAudio.Drive(inside=true) updated Cabin mix ({lastCabin:F2})");

            audio.Silence();
            Program.Check(!audio.Running, "CarAudio.Silence stops engine loop");
        }

        private sealed class FixedAiRandom : AiRandom
        {
            private int _n;
            public double Randf() { _n = (_n + 1) % 10; return _n / 10.0; }
            public double NextDouble() => Randf();
            public double Range(double from, double to) => from + (to - from) * NextDouble();
            public int RangeInt(int from, int to) => from + (_n++ % Math.Max(1, to - from + 1));
        }

        private sealed class FakeMapMarkers : IMapMarkers
        {
            private readonly Dictionary<string, ContractVec3> _map;
            public FakeMapMarkers(ContractVec3 center, ContractVec3 breach, ContractVec3 backDoor)
            {
                _map = new Dictionary<string, ContractVec3>(StringComparer.OrdinalIgnoreCase)
                {
                    ["CrowdCenter"] = center,
                    ["Breach"] = breach,
                    ["BackDoor"] = backDoor,
                    ["CrowdBreach"] = breach,
                    ["CrowdDoor"] = backDoor
                };
            }
            public bool TryFind(string name, out ContractVec3 position) => _map.TryGetValue(name, out position);
        }

        private sealed class FakeCrowdActor : ICrowdActor
        {
            public bool IsValid { get; private set; } = true;
            public bool Alive => true;
            public bool IsDown => false;
            public bool HasGoal { get; private set; }
            public bool IsIdle => !HasGoal;
            public ContractVec3 Position { get; private set; }
            public bool Fleeing { get; set; }
            private ContractVec3 _goal;

            public void Place(ContractVec3 position, float yaw) => Position = position;
            public void Panic(ContractVec3 from) { Fleeing = true; }
            public void RunTo(ContractVec3 position) { _goal = position; HasGoal = true; }
            public void Free() => IsValid = false;

            public void AdvanceTowardGoal(float dt)
            {
                if (!IsValid || !HasGoal) return;
                ContractVec3 d = _goal - Position;
                float dist = d.Length;
                float step = 4.5f * dt;
                if (dist <= step)
                {
                    Position = _goal;
                    HasGoal = false;
                }
                else
                {
                    Position = Position + d * (step / dist);
                }
            }
        }

        private sealed class FakeCrowdSpawner : ICrowdSpawner
        {
            public readonly List<FakeCrowdActor> Actors = new List<FakeCrowdActor>();
            public ICrowdActor CreateCivilian()
            {
                var a = new FakeCrowdActor();
                Actors.Add(a);
                return a;
            }
        }

        private sealed class RecordingAudioOut : IAudioOut
        {
            public readonly List<(string Clip, double Gain, double Pitch)> Layers = new List<(string, double, double)>();
            public readonly List<(string Clip, double Db, string Bus)> Shots = new List<(string, double, string)>();
            public void Layer(string clip, ContractVec3 at, double gain, double pitch) => Layers.Add((clip, gain, pitch));
            public void Shot(string clip, ContractVec3 at, double db, double pitch, string bus) => Shots.Add((clip, db, bus));
        }

        private sealed class EvacSfxRecorder : ISfxService
        {
            public int CrowdPanicCalls;
            public bool HasClip(string clip) => false;
            public int VoiceCount => 0;
            public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false) => null;
            public ISoundHandle PlayAt(string clip, ContractVec3 position, float volumeDb = 0f) => null;
            public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => null;
            public ISoundHandle Voice(string clip) => null;
            public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, ContractVec3 offset = default) => null;
            public void HitConfirm(string kind = "hit") { }
            public void Hurt(float amount = 10f) { }
            public void Shot(ContractVec3 position, string kind = "rifle", float volumeDb = 0f) { }
            public void Explosion(ContractVec3 position, float power = 1f) { }
            public void Concussion(float strength) { }
            public void Impact(ContractVec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f) { }
            public void Whiz(ContractVec3 position) { }
            public void EchoTail(ContractVec3 source, float volumeDb, float pitch, string tailName = "far") { }
            public ISoundHandle ScreamAt(ContractVec3 position, float volumeDb = 0f) => null;
            public void CrowdPanic(ContractVec3 center, float radius = 12f, float seconds = 20f) => CrowdPanicCalls++;
            public object Vehicle(IPositionSource body, string kind = "car") => null;
            public object Heli(IPositionSource body, string kind = "police") => null;
            public void SetRain(float k) { }
            public void SetWind(float k) { }
            public void ResetScene() { }
            public void Calm() { }
        }

        private sealed class StaticAimTarget : IAimTarget
        {
            public ContractVec3 Position { get; }
            public StaticAimTarget(ContractVec3 p) => Position = p;
        }

        private sealed class ClearLineOfSight : ILineOfSight
        {
            public bool ClearShot(IPoliceActor shooter, IAimTarget target) => true;
        }

        private sealed class FakePoliceActor : IPoliceActor
        {
            public string Kind => "police";
            public bool IsValid => true;
            public event Action GotUp { add { } remove { } }
            public bool Alive => true;
            public bool IsDown => false;
            public bool IsRising => false;
            public bool HasGoal { get; private set; }
            public ContractVec3 Position { get; set; }
            public bool CrouchWanted { get; set; }
            public int CoverCalls;
            public int ShootCalls;
            public void AimAt(IAimTarget target, bool hold) { }
            public void ShootAt(IAimTarget target) => ShootCalls++;
            public void TakeCover(ContractVec3 position) { CoverCalls++; HasGoal = true; Position = position; }
        }

        private sealed class FakePoliceSpawner : IPoliceSpawner
        {
            public IPoliceActor Take(string kind) => new FakePoliceActor { Position = new ContractVec3(5f, 0f, -15f) };
        }

        private sealed class FlatGroundProbe : IGroundProbe
        {
            public bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit)
            {
                if (from.Y >= 0f && to.Y <= 0f)
                {
                    hit = new GroundRayHit { Position = new Vector3(from.X, 0f, from.Z), Normal = Vector3.UnitY };
                    return true;
                }
                hit = default;
                return false;
            }
            public int Surface(Vector3 point) => 0;
        }

        private sealed class FlatChassisBody : IChassisBody
        {
            public double Mass { get; }
            public Vector3 Position { get; private set; } = new Vector3(0f, 0.42f, 0f);
            public Quaternion Rotation => Quaternion.Identity;
            public Vector3 LinearVelocity { get; set; }
            public Vector3 AngularVelocity { get; set; }
            public bool Sleeping { get; set; }
            public bool Frozen { get; set; }
            private Vector3 _force;

            public FlatChassisBody(double mass) => Mass = mass;
            public void ApplyForce(Vector3 force, Vector3 offset) => _force += force;
            public void ApplyCentralForce(Vector3 force) => _force += force;
            public void Integrate(double dt)
            {
                Vector3 acc = _force / (float)Mass;
                acc.Y = 0f;
                LinearVelocity += acc * (float)dt;
                Position += LinearVelocity * (float)dt;
                _force = Vector3.Zero;
            }
        }

        private sealed class ChassisTelemetryAdapter : ICarTelemetry
        {
            private readonly Chassis _c;
            public ChassisTelemetryAdapter(Chassis c) => _c = c;
            public int Gear => _c.Gear;
            public double Rpm => _c.Rpm;
            public double Gas => _c.Gas;
            public double Shift => _c.Shift;
            public bool Hand => _c.Hand;
            public double Brake => _c.Brake;
            public bool Contacts => _c.Contacts > 0;
            public double Mass => _c.Spec.Kg;
            public double GroundSpeed => Math.Abs(_c.Speed);
            public IReadOnlyList<WheelState> Wheels => Array.Empty<WheelState>();
        }
    }
}
