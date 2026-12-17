using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Vehicles.Police.UnityAdapters;
using UnityEngine;
using Xunit;

namespace Kvartal.Vehicles.Police.Tests
{
    /// <summary>Тесты Unity-адаптера полицейских машин (УАЗ / SWAT) и вертолётов (EC135 / Ми-35) (U-53).</summary>
    public class PoliceAdapterTests
    {
        sealed class RecordingCarSink : IPoliceCarEffectsSink
        {
            public readonly List<(CarFx Fx, Vector3 Pos, string Source)> Effects = new List<(CarFx, Vector3, string)>();
            public readonly List<(int Hits, int Max, bool Smoking)> EngineHits = new List<(int, int, bool)>();
            public int ArrivedCount;
            public int ExplodedCount;
            public float LastExplosionPower;

            public void OnCarEffect(CarFx fx, Vector3 unityPos, Vector3 unityNormal, string source) =>
                Effects.Add((fx, unityPos, source));
            public void OnCarEngineDamaged(int engineHits, int maxHits, bool smoking) =>
                EngineHits.Add((engineHits, maxHits, smoking));
            public void OnCarExploded(Vector3 unityPos, float power) { ExplodedCount++; LastExplosionPower = power; }
            public void OnCarArrived(Vector3 unityPos) => ArrivedCount++;
        }

        sealed class RecordingHeliSink : IPoliceHeliEffectsSink, IPoliceBallisticsSink
        {
            public readonly List<(HeliFx Fx, Vector3 Pos)> Effects = new List<(HeliFx, Vector3)>();
            public readonly List<(double Hp, int Stage)> DamageEvents = new List<(double, int)>();
            public readonly List<(string Text, double Dur)> Messages = new List<(string, double)>();
            public readonly List<float> Shakes = new List<float>();
            public readonly List<(Vector3 Origin, Vector3 Velocity, float Damage, string Source, bool Tracer)> Shots =
                new List<(Vector3, Vector3, float, string, bool)>();
            public readonly List<(Vector3 Origin, float Dist, bool Far, bool Report, float Heat)> ShotFx = new List<(Vector3, float, bool, bool, float)>();
            public int DestroyedCount;
            public int CrashedCount;

            public void OnHeliEffect(HeliFx fx, Vector3 unityPos) => Effects.Add((fx, unityPos));
            public void OnHeliDamaged(double hp, int stage) => DamageEvents.Add((hp, stage));
            public void OnHeliMessage(string text, double duration) => Messages.Add((text, duration));
            public void OnHeliShake(float amount) => Shakes.Add(amount);
            public void OnHeliShot(Vector3 unityOrigin, Vector3 unityVelocity, string source, float distance, bool playFar, bool playReport, float muzzleHeat) => ShotFx.Add((unityOrigin, distance, playFar, playReport, muzzleHeat));
            public void OnHeliDestroyed(Vector3 unityPos) => DestroyedCount++;
            public void OnHeliCrashed(Vector3 unityPos) => CrashedCount++;

            public void FireHeliShot(Vector3 unityOrigin, Vector3 unityVelocity, float gravity, float drag, float damage, string source, bool tracer) =>
                Shots.Add((unityOrigin, unityVelocity, damage, source, tracer));
        }

        sealed class FixedRandom : IRandom
        {
            readonly double _value;
            public FixedRandom(double value = 0.5) { _value = value; }
            public double Next() => _value;
        }

        [Fact]
        public void Uaz_drives_path_opens_doors_and_explodes_after_3_engine_hits()
        {
            var go = new GameObject("UAZ");
            var car = go.AddComponent<UnityPoliceCarBehaviour>();
            var wheelFL = new GameObject("WheelFL").transform;
            var doorL = new GameObject("DoorL").transform;
            var doorR = new GameObject("DoorR").transform;
            var red = new GameObject("RedLight").AddComponent<Light>();
            var blue = new GameObject("BlueLight").AddComponent<Light>();
            car.wheelTransforms = new[] { wheelFL };
            car.leftDoorTransform = doorL;
            car.rightDoorTransform = doorR;
            car.redSirenLight = red;
            car.blueSirenLight = blue;

            var sink = new RecordingCarSink();
            var ground = new UnityPoliceGroundProbe((pos, fb) => 0f);
            car.Initialize("uaz", ground, sink, new FixedRandom(0.5), index: 0);

            Assert.Equal(PoliceAxes.VehicleLayer, go.layer);
            Assert.True(car.IsVehicle);
            Assert.Equal(SurfaceKinds.Metal, car.SurfaceMeta);

            car.DrivePathUnity(new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, 15f),
                new Vector3(0f, 0f, 30f),
            });

            // Едем до финиша (60 Гц)
            for (int i = 0; i < 400; i++)
                car.StepPhysics(1.0 / 60.0);

            Assert.Equal(1, sink.ArrivedCount);
            Assert.True(car.Car.Stopped);
            Assert.True(wheelFL.localEulerAngles.x > 100f);
            Assert.True(doorL.localEulerAngles.y < -20f);
            Assert.True(doorR.localEulerAngles.y > 20f);
            Assert.True(red.enabled && blue.enabled);

            // 3 попадания в мотор (ShapeIndex = 0) -> взрыв, подброс остова, мигалки гаснут
            for (int hit = 0; hit < 3; hit++)
                car.BulletHitUnity(go.transform.position, Vector3.up, new Vector3(0f, 0f, -100f), 1.0, "rifle", shapeIndex: 0);

            Assert.True(car.Car.IsExploded);
            Assert.Equal(1, sink.ExplodedCount);
            Assert.InRange(sink.LastExplosionPower, 1.34f, 1.36f);
            Assert.False(red.enabled);
            Assert.False(blue.enabled);

            // На следующем шаге остов подпрыгивает (WreckHop > 0)
            car.StepPhysics(0.05);
            Assert.True(go.transform.position.y > 0.05f);
        }

        [Fact]
        public void Swat_armor_ricochets_bullets_and_explodes_only_with_force()
        {
            var go = new GameObject("SWAT");
            var car = go.AddComponent<UnityPoliceCarBehaviour>();
            var sink = new RecordingCarSink();
            car.Initialize("swat", new UnityPoliceGroundProbe((_, __) => 0f), sink, new FixedRandom(0.5), index: 1);
            car.ParkUnity(new Vector3(10f, 0f, 20f), unityYawDeg: 90f);

            // Попадание в броню (даже в зону мотора) -> ArmorSpark, не взрывается
            bool handled = car.BulletHitUnity(go.transform.position, Vector3.up, new Vector3(0f, 0f, -100f), 1.0, "rifle", shapeIndex: 0);
            Assert.True(handled);
            Assert.Contains(sink.Effects, e => e.Fx == CarFx.ArmorSpark);
            Assert.False(car.Car.IsExploded);

            // Обычный Explode(false) игнорируется броней, а Explode(force: true) (например РПГ) взрывает
            car.Explode(force: false);
            Assert.False(car.Car.IsExploded);
            car.Explode(force: true);
            Assert.True(car.Car.IsExploded);
            Assert.Equal(1, sink.ExplodedCount);
            Assert.InRange(sink.LastExplosionPower, 1.59f, 1.61f);
        }

        [Fact]
        public void Ec135_hitbox_zones_damage_stages_crash_rotors_and_searchlight()
        {
            var heliGo = new GameObject("EC135");
            var heli = heliGo.AddComponent<UnityPoliceHeliBehaviour>();
            heli.mainRotor = new GameObject("MainRotor").transform;
            heli.tailRotor = new GameObject("TailRotor").transform;
            heli.searchLight = new GameObject("SearchLight").AddComponent<Light>();
            heli.searchLightPivot = new GameObject("SearchPivot").transform;

            var targetGo = new GameObject("Player");
            targetGo.transform.position = new Vector3(0f, 0f, 0f);
            heli.targetTransform = targetGo.transform;

            var sink = new RecordingHeliSink();
            heli.GroundSampler = (_, __) => 0f;
            heli.Initialize("police", sink, sink, new FixedRandom(0.5));
            heli.HoverAtUnity(new Vector3(0f, 18f, 30f));

            var tailHitboxGo = new GameObject("TailHitbox");
            var tailHitbox = tailHitboxGo.AddComponent<UnityPoliceHeliHitbox>();
            tailHitbox.Bind(heli, "tail");
            Assert.Equal(PoliceAxes.HitboxLayer, tailHitboxGo.layer);

            var engineHitboxGo = new GameObject("EngineHitbox");
            var engineHitbox = engineHitboxGo.AddComponent<UnityPoliceHeliHitbox>();
            engineHitbox.Bind(heli, "engine");

            // Шаг полёта: винты крутятся, прожектор включён и наводится
            heli.StepPhysics(0.1);
            Assert.True(heli.MainRotorAngleDeg > 0f);
            Assert.True(heli.TailRotorAngleDeg > 0f);
            Assert.True(heli.searchLight.enabled);
            Assert.True(heli.searchLightPivot.LookAtCount >= 1);

            // Попадания из винтовки по хвосту (×2.0 = 2.0 урона) и мотору (×1.5 = 1.5 урона)
            double hpStart = heli.Heli.Health;
            tailHitbox.BulletHitUnity(heliGo.transform.position, Vector3.up, Vector3.forward, 1.0, "rifle");
            Assert.Equal(hpStart - 2.0, heli.Heli.Health, precision: 5);

            engineHitbox.BulletHitUnity(heliGo.transform.position, Vector3.up, Vector3.forward, 1.0, "rifle");
            Assert.Equal(hpStart - 3.5, heli.Heli.Health, precision: 5);

            // Добиваем до падения (Crash) и крушения (Wreck)
            for (int i = 0; i < 5; i++)
                tailHitbox.BulletHitUnity(heliGo.transform.position, Vector3.up, Vector3.forward, 1.0, "rifle");

            Assert.Equal(1, sink.DestroyedCount);
            Assert.Equal(HeliMode.Crash, heli.Heli.Mode);
            Assert.False(heli.searchLight.enabled);

            // Симулируем падение до земли -> Crashed + Wreck
            for (int i = 0; i < 600 && sink.CrashedCount == 0; i++)
                heli.StepPhysics(1.0 / 60.0);

            Assert.Equal(1, sink.CrashedCount);
            Assert.Equal(HeliMode.Wreck, heli.Heli.Mode);
        }

        [Fact]
        public void Mi35_gunship_is_invulnerable_fires_manual_shots_and_shakes_camera_low()
        {
            var heliGo = new GameObject("Mi35");
            var heli = heliGo.AddComponent<UnityPoliceHeliBehaviour>();
            heli.gunPivot = new GameObject("GunPivot").transform;
            heli.muzzlePoint = new GameObject("Muzzle").transform;
            heli.muzzlePoint.position = new Vector3(0f, 10f, 12f);

            var targetGo = new GameObject("Player");
            targetGo.transform.position = new Vector3(0f, 0f, 0f);
            heli.targetTransform = targetGo.transform;

            var sink = new RecordingHeliSink();
            heli.GroundSampler = (_, __) => 0f;
            heli.Initialize("gunship", sink, sink, new FixedRandom(0.5));
            heli.HoverAtUnity(new Vector3(0f, 10f, 10f));

            var bodyHitbox = new GameObject("BodyHitbox").AddComponent<UnityPoliceHeliHitbox>();
            bodyHitbox.Bind(heli, "body");

            // Броня Ми-35 неуязвима -> подсказка игроку через Message и эффект HitMetal
            bodyHitbox.BulletHitUnity(heliGo.transform.position, Vector3.up, Vector3.forward, 1.0, "rifle");
            Assert.True(heli.Heli.Alive);
            Assert.NotEmpty(sink.Messages);
            Assert.Contains(sink.Effects, e => e.Fx == HeliFx.HitMetal);

            // Ручной выстрел (как из сцены школы): наводит турель и отдаёт пулю в IPoliceBallisticsSink
            heli.FireManualUnity(new Vector3(0f, 1.5f, 0f), damage: 1.2, source: "mi35_scene");
            Assert.Equal(1, heli.gunPivot.LookAtCount);
            Assert.Single(sink.Shots);
            Assert.Equal("mi35_scene", sink.Shots[0].Source);
            Assert.InRange(sink.Shots[0].Damage, 1.19f, 1.21f);

            // Низкое зависание над игроком вызывает тряску камеры от потока винта (Shake)
            heli.StepPhysics(0.1);
            Assert.NotEmpty(sink.Shakes);
            Assert.True(sink.Shakes[0] > 0f);
        }

        [Fact]
        public void Axes_conversion_maps_godot_and_unity_angles_and_positions_consistently()
        {
            Vec3 g = new Vec3(3f, 5f, -12f);
            Vector3 u = PoliceAxes.ToUnity(g);
            Assert.Equal(3f, u.x);
            Assert.Equal(5f, u.y);
            Assert.Equal(12f, u.z);
            Vec3 back = PoliceAxes.ToGodot(u);
            Assert.Equal(g.X, back.X);
            Assert.Equal(g.Y, back.Y);
            Assert.Equal(g.Z, back.Z);

            // Godot Euler (rx, ry, rz) -> Unity (-rx, -ry, +rz) в градусах
            Vector3 deg = PoliceAxes.GodotEulerRadToUnityDeg(Math.PI / 6.0, Math.PI / 2.0, Math.PI / 4.0);
            Assert.InRange(deg.x, -30.01f, -29.99f);
            Assert.InRange(deg.y, -90.01f, -89.99f);
            Assert.InRange(deg.z, 44.99f, 45.01f);
        }
        [Fact]
        public void Car_hitbox_heli_shot_event_and_look_offsets_work()
        {
            // Дочерний хитбокс мотора (shapeIndex = 0) взрывает УАЗ с 3 попаданий из винтовки
            var carGo = new GameObject("UAZ_ChildHitbox");
            var car = carGo.AddComponent<UnityPoliceCarBehaviour>();
            var carSink = new RecordingCarSink();
            car.Initialize("uaz", new UnityPoliceGroundProbe((_, __) => 0f), carSink, new FixedRandom(0.5));

            var engineBoxGo = new GameObject("EngineCollider");
            var engineBox = engineBoxGo.AddComponent<UnityPoliceCarHitbox>();
            engineBox.Bind(car, zoneShapeIndex: 0);
            Assert.Equal(PoliceAxes.HitboxLayer, engineBoxGo.layer);
            Assert.True(engineBox.IsVehicle);

            for (int i = 0; i < 3; i++)
                engineBox.BulletHitUnity(carGo.transform.position, Vector3.up, Vector3.forward, 1.0, "rifle");
            Assert.True(car.Car.IsExploded);
            Assert.Equal(1, carSink.ExplodedCount);

            // Вертолёт: подписка на Heli.Shot -> OnHeliShot и поправочные углы осей турели/прожектора
            var heliGo = new GameObject("Mi35_Offsets");
            var heli = heliGo.AddComponent<UnityPoliceHeliBehaviour>();
            heli.gunPivot = new GameObject("GunPivot").transform;
            heli.gunLookOffsetEuler = new Vector3(0f, 90f, 0f);
            heli.searchLightPivot = new GameObject("SearchPivot").transform;
            heli.searchLightLookOffsetEuler = new Vector3(15f, 0f, 0f);
            heli.muzzlePoint = new GameObject("Muzzle").transform;
            heli.muzzlePoint.position = new Vector3(0f, 12f, 15f);

            var sink = new RecordingHeliSink();
            heli.GroundSampler = (_, __) => 0f;
            heli.Initialize("gunship", sink, sink, new FixedRandom(0.5));
            heli.HoverAtUnity(new Vector3(0f, 12f, 15f));

            heli.StepPhysics(0.05);
            Assert.NotEqual(Quaternion.identity, heli.searchLightPivot.localRotation);

            heli.FireManualUnity(new Vector3(0f, 1.5f, 0f), damage: 1.0, source: "mi35_offset_test");
            Assert.NotEqual(Quaternion.identity, heli.gunPivot.localRotation);
            Assert.Single(sink.ShotFx);
            Assert.True(sink.ShotFx[0].Heat > 0f);
        }
        [Fact]
        public void LookAt_and_offset_orient_gun_and_searchlight_along_expected_vectors()
        {
            var heliGo = new GameObject("HeliLookTest");
            var heli = heliGo.AddComponent<UnityPoliceHeliBehaviour>();
            heli.gunPivot = new GameObject("GunPivot").transform;
            heli.gunPivot.position = new Vector3(0f, 10f, 0f);
            heli.gunLookOffsetEuler = new Vector3(0f, 90f, 0f); // если у модели ствол смотрит вдоль -X/+X

            heli.searchLightPivot = new GameObject("SearchPivot").transform;
            heli.searchLightPivot.position = new Vector3(0f, 10f, 0f);
            heli.searchLightLookOffsetEuler = Vector3.zero;

            var sink = new RecordingHeliSink();
            heli.GroundSampler = (_, __) => 0f;
            heli.Initialize("gunship", sink, sink, new FixedRandom(0.5));
            heli.HoverAtUnity(new Vector3(0f, 10f, 0f));

            // Цель строго вдоль +Z на уровне y = 10 -> без поправки forward = (0, 0, 1); с поправкой +90° по Y -> forward = (1, 0, 0)
            heli.FireManualUnity(new Vector3(0f, 10f, 20f), damage: 1.0, source: "look_test");
            Vector3 gunForward = heli.gunPivot.localRotation * Vector3.forward;
            Assert.InRange(gunForward.x, 0.99f, 1.01f);
            Assert.InRange(gunForward.y, -0.01f, 0.01f);
            Assert.InRange(gunForward.z, -0.01f, 0.01f);

            // Прожектор без поправки направлен на SearchAim (вниз к цели)
            var targetGo = new GameObject("Target");
            targetGo.transform.position = new Vector3(0f, 0f, 10f);
            heli.targetTransform = targetGo.transform;
            heli.StepPhysics(0.05);
            Vector3 searchForward = heli.searchLightPivot.localRotation * Vector3.forward;
            Vector3 expectedDir = (heli.searchLightPivot.LastLookAtTarget - heli.searchLightPivot.position).normalized;
            Assert.True(Vector3.Dot(searchForward, expectedDir) > 0.999f);
        }

        [Fact]
        public void Scene_sink_drives_particles_audio_hud_shake_and_ballistics()
        {
            var sinkGo = new GameObject("SceneSink");
            var sceneSink = sinkGo.AddComponent<UnityPoliceSceneSink>();
            sceneSink.engineSmokeParticles = new GameObject("Smoke").AddComponent<ParticleSystem>();
            sceneSink.explosionParticles = new GameObject("ExplodeFx").AddComponent<ParticleSystem>();
            sceneSink.muzzleFlashParticles = new GameObject("MuzzleFx").AddComponent<ParticleSystem>();
            sceneSink.heliDamageSmokeParticles = new GameObject("HeliSmoke").AddComponent<ParticleSystem>();
            sceneSink.heliDamageFireParticles = new GameObject("HeliFire").AddComponent<ParticleSystem>();
            sceneSink.carAudioSource = new GameObject("CarAudio").AddComponent<AudioSource>();
            sceneSink.heliAudioSource = new GameObject("HeliAudio").AddComponent<AudioSource>();
            sceneSink.engineHitClip = new AudioClip("engine_hit");
            sceneSink.explosionClip = new AudioClip("car_boom");
            sceneSink.heliShotFarClip = new AudioClip("heli_far");
            sceneSink.heliShotReportClip = new AudioClip("heli_report");
            sceneSink.heliHitMetalClip = new AudioClip("heli_metal");

            int hudCount = 0, shakeCount = 0, shotCount = 0;
            sceneSink.OnHudMessage += (_, __) => hudCount++;
            sceneSink.OnCameraShake += _ => shakeCount++;
            sceneSink.OnBallisticShot += (_, __, ___, ____, _____, ______, _______) => shotCount++;

            // Машина: попадание в мотор -> дым и звук, 3-е попадание -> взрыв и остановка дыма мотора
            var car = new GameObject("UAZ_Sink").AddComponent<UnityPoliceCarBehaviour>();
            car.Initialize("uaz", new UnityPoliceGroundProbe((_, __) => 0f), sceneSink, new FixedRandom(0.5));
            car.BulletHitUnity(Vector3.zero, Vector3.up, Vector3.forward, 1.0, "rifle", shapeIndex: 0);
            Assert.True(sceneSink.engineSmokeParticles.isPlaying);
            Assert.Contains(sceneSink.engineHitClip, sceneSink.carAudioSource.PlayedClips);

            car.BulletHitUnity(Vector3.zero, Vector3.up, Vector3.forward, 1.0, "rifle", shapeIndex: 0);
            car.BulletHitUnity(Vector3.zero, Vector3.up, Vector3.forward, 1.0, "rifle", shapeIndex: 0);
            Assert.False(sceneSink.engineSmokeParticles.isPlaying);
            Assert.Equal(1, sceneSink.explosionParticles.PlayCount);
            Assert.Contains(sceneSink.explosionClip, sceneSink.carAudioSource.PlayedClips);

            // Вертолёт Ми-35: броня -> HUD + звук металла, ручной выстрел -> вспышка + баллистика, низкое висение -> тряска
            var heli = new GameObject("Mi35_Sink").AddComponent<UnityPoliceHeliBehaviour>();
            var targetGo = new GameObject("Player");
            targetGo.transform.position = Vector3.zero;
            heli.targetTransform = targetGo.transform;
            heli.GroundSampler = (_, __) => 0f;
            heli.Initialize("gunship", sceneSink, sceneSink, new FixedRandom(0.5));
            heli.HoverAtUnity(new Vector3(0f, 10f, 10f));

            var hb = new GameObject("BodyBox").AddComponent<UnityPoliceHeliHitbox>();
            hb.Bind(heli, "body");
            hb.BulletHitUnity(Vector3.zero, Vector3.up, Vector3.forward, 1.0, "rifle");
            Assert.True(hudCount >= 1);
            Assert.Contains(sceneSink.heliHitMetalClip, sceneSink.heliAudioSource.PlayedClips);

            heli.FireManualUnity(new Vector3(0f, 1.5f, 0f), damage: 1.0, source: "sink_test");
            Assert.Equal(1, sceneSink.muzzleFlashParticles.PlayCount);
            Assert.Equal(1, shotCount);

            heli.StepPhysics(0.1);
            Assert.True(shakeCount >= 1);
        }
    }
}