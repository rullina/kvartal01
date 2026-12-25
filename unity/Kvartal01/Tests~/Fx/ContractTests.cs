using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Fx.Tests
{
    public static class ContractTests
    {
        public static void Run(TestContext t)
        {
            // 1. Round-trip conversion between System.Numerics.Vector3 and Kvartal.Contracts.Vec3.
            var orig = new Vector3(4.5f, 1.25f, -9.75f);
            Vec3 c = FxLib.ToContract(orig);
            Vector3 back = FxLib.FromContract(c);
            t.Check(orig == back, "FxLib.ToContract/FromContract round-trip");

            // 2. FxLib and DebrisModel layers match Kvartal.Contracts.CollisionLayers / LayerMasks.
            t.Check(FxLib.LayerWorld == CollisionLayers.Bit(CollisionLayers.World), "FxLib.LayerWorld == Bit(World)");
            t.Check(FxLib.LayerVehicle == CollisionLayers.Bit(CollisionLayers.Vehicle), "FxLib.LayerVehicle == Bit(Vehicle)");
            t.Check(FxLib.LayerDebris == CollisionLayers.Bit(CollisionLayers.Debris), "FxLib.LayerDebris == Bit(Debris)");
            t.Check(DebrisModel.CollisionLayer == CollisionLayers.Bit(CollisionLayers.Debris), "DebrisModel.CollisionLayer == Bit(Debris)");
            t.Check(DebrisModel.CollisionMask == LayerMasks.WorldAndVehicle, "DebrisModel.CollisionMask == LayerMasks.WorldAndVehicle");

            // 3. Check parity of DebrisModel.Mass(Vec3) and ShapeSize(Vec3) overloads.
            var sz = new Vector3(0.02f, 0.3f, 0.5f);
            t.Near(DebrisModel.Mass(FxLib.ToContract(sz)), DebrisModel.Mass(sz), 1e-12, "DebrisModel.Mass(Vec3) parity");
            t.Check(FxLib.FromContract(DebrisModel.ShapeSize(FxLib.ToContract(sz))) == DebrisModel.ShapeSize(sz), "DebrisModel.ShapeSize(Vec3) parity");

            // 4. CamShake reads ISettingsService.Shake and Services.Settings.
            var shake = new CamShake();
            shake.Add(0.8);
            var settingsOff = new FakeSettings { Shake = false };
            t.Check(shake.Step(0.016, settingsOff, hasCamera: true), "CamShake.Step(settingsOff) returns true");
            t.Check(shake.Level == 0.0 && shake.HOffset == 0.0 && shake.VOffset == 0.0, "CamShake disabled via ISettingsService.Shake=false");

            try
            {
                var settingsOn = new FakeSettings { Shake = true };
                Services.Install(settingsOn);
                shake.Add(0.6);
                t.Check(shake.Step(0.016, hasCamera: true), "CamShake.Step(Services.Settings) returns true");
                t.Check(shake.Level > 0.0 && (shake.HOffset != 0.0 || shake.VOffset != 0.0), "CamShake active via Services.Settings");
            }
            finally
            {
                Services.Reset();
            }

            // 5. ExplosionSpec covers IBlastable, shock and lamp radii, PlacedBurst(Vec3) and sound via ISfxService.
            var spec = ExplosionSpec.Build(1.35);
            var center = new Vec3(10f, 1f, -5f);
            var nearPos = new Vec3(10f + (float)(spec.BlastRadius - 0.5), 1f, -5f);
            var farPos = new Vec3(10f + (float)(spec.BlastRadius + 0.5), 1f, -5f);
            var nearTarget = new FakeBlastable();
            var farTarget = new FakeBlastable();

            t.Check(spec.InBlastRadius(center, nearPos), "ExplosionSpec.InBlastRadius near");
            t.Check(!spec.InBlastRadius(center, farPos), "ExplosionSpec.InBlastRadius far");
            t.Check(spec.ApplyBlastIfInRange(center, nearPos, nearTarget), "ApplyBlastIfInRange hits near target");
            t.Check(!spec.ApplyBlastIfInRange(center, farPos, farTarget), "ApplyBlastIfInRange skips far target");
            t.Check(nearTarget.Calls == 1 && nearTarget.LastPos.Equals(center), "IBlastable received center Vec3");
            t.Near(nearTarget.LastPower, 1.35, 1e-12, "IBlastable received explosion power");
            t.Check(farTarget.Calls == 0, "Far IBlastable untouched");

            t.Check(spec.InLampRadius(center, new Vec3(10f + (float)(spec.LampRadius - 0.1), 1f, -5f)), "InLampRadius inside");
            t.Check(!spec.InLampRadius(center, new Vec3(10f + (float)(spec.LampRadius + 0.1), 1f, -5f)), "InLampRadius outside");

            var sfx = new FakeSfx();
            spec.PlaySound(center, sfx);
            spec.PlayBrokenLampSound(center, sfx);
            t.Check(sfx.ExplosionCalls == 1 && sfx.LastExplosionPos.Equals(center), "ExplosionSpec.PlaySound calls ISfxService.Explosion");
            t.Near(sfx.LastExplosionPower, 1.35f, 1e-6, "ExplosionSpec.PlaySound passes power");
            t.Check(sfx.PlayAtCalls == 1 && sfx.LastPlayAtKey == SurfaceKinds.Glass, "ExplosionSpec.PlayBrokenLampSound plays glass at -4 dB");
            t.Near(sfx.LastPlayAtDb, -4f, 1e-6, "ExplosionSpec.PlayBrokenLampSound db == -4");

            // PlacedBurst.Position(Vec3, double) parity
            foreach (PlacedBurst pb in spec.Bursts)
            {
                Vec3 pContract = pb.Position(center, 0.25);
                Vector3 pNum = pb.Position(FxLib.FromContract(center), 0.25);
                t.Check(FxLib.FromContract(pContract) == pNum, "PlacedBurst.Position(Vec3) parity");
            }
        }

        sealed class FakeSettings : ISettingsService
        {
            public int Fov => 94;
            public double Sensitivity => 1.0;
            public bool InvertY => false;
            public bool Subtitles => true;
            public bool Bob => true;
            public bool Shake { get; set; } = true;
            public bool Marker => true;
            public int Quality => -1;
            public int AutoLevel => 3;
            public double Volume(string channel) => 100.0;
            public bool Held(int action) => false;
            public string KeyName(int action) => "";
            public event Action Changed { add { } remove { } }
        }

        sealed class FakeBlastable : IBlastable
        {
            public int Calls;
            public Vec3 LastPos;
            public double LastPower;
            public void ApplyBlast(Vec3 position, double power)
            {
                Calls++;
                LastPos = position;
                LastPower = power;
            }
        }

        sealed class FakeSfx : ISfxService
        {
            public int ExplosionCalls;
            public Vec3 LastExplosionPos;
            public float LastExplosionPower;
            public int PlayAtCalls;
            public string LastPlayAtKey;
            public float LastPlayAtDb;

            public bool HasClip(string clip) => false;
            public int VoiceCount => 0;
            public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false) => null;
            public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f)
            {
                PlayAtCalls++;
                LastPlayAtKey = clip;
                LastPlayAtDb = volumeDb;
                return null;
            }
            public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => null;
            public ISoundHandle Voice(string clip) => null;
            public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, Vec3 offset = default) => null;
            public void HitConfirm(string kind = "hit") { }
            public void Hurt(float amount = 10f) { }
            public void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f) { }
            public void Explosion(Vec3 position, float power = 1f)
            {
                ExplosionCalls++;
                LastExplosionPos = position;
                LastExplosionPower = power;
            }
            public void Concussion(float strength) { }
            public void Impact(Vec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f) { }
            public void Whiz(Vec3 position) { }
            public void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName = "far") { }
            public ISoundHandle ScreamAt(Vec3 position, float volumeDb = 0f) => null;
            public void CrowdPanic(Vec3 center, float radius = 12f, float seconds = 20f) { }
            public object Vehicle(IPositionSource body, string kind = "car") => null;
            public object Heli(IPositionSource body, string kind = "police") => null;
            public void SetRain(float k) { }
            public void SetWind(float k) { }
            public void ResetScene() { }
            public void Calm() { }
        }
    }
}
