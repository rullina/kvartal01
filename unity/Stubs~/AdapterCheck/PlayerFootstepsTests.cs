using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Core.Player;
using Kvartal.Core.Player.Adapter;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.AdapterCheck
{
    /// <summary>Шаги игрока: события ядра → локальный выход или Services.Sfx.Play. Слуха и настоящих клипов здесь нет.</summary>
    public class PlayerFootstepsTests
    {
        sealed class RecordingSfx : ISfxService
        {
            public readonly List<(string clip, float db)> Played = new List<(string, float)>();
            public bool HasClip(string clip) => true;
            public int VoiceCount => 0;
            public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false) { Played.Add((clip, volumeDb)); return null; }
            public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f) => null;
            public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => null;
            public ISoundHandle Voice(string clip) => null;
            public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, Vec3 offset = default) => null;
            public void HitConfirm(string kind = "hit") { }
            public void Hurt(float amount = 10f) { }
            public void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f) { }
            public void Explosion(Vec3 position, float power = 1f) { }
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

        RecordingSfx sfx;
        PlayerAdapter player;
        PlayerFootsteps steps;

        [SetUp]
        public void Setup()
        {
            StubScene.Clear();
            Physics.Handler = null;
            sfx = new RecordingSfx();
            Services.Install((ISfxService)sfx);
            var go = new GameObject("player");
            go.AddComponent<CharacterController>();
            player = go.AddComponent<PlayerAdapter>();
            player.head = new GameObject("head").transform;
            player.cam = new GameObject("cam").AddComponent<Camera>();
            StubScene.Invoke(player, "Awake");
            steps = go.AddComponent<PlayerFootsteps>();
            steps.player = player;
            StubScene.Invoke(steps, "Awake");
            StubScene.Invoke(steps, "OnEnable");
            steps.Seed(7);
        }

        [TearDown]
        public void Teardown() => Services.Reset();

        static void Floor(string name, string surface = null, string parentName = null)
        {
            var go = new GameObject(name);
            if (parentName != null)
            {
                var parent = new GameObject(parentName);
                go.transform.parent = parent.transform;
                if (surface != null) parent.AddComponent<BulletSurface>().surface = surface;
            }
            else if (surface != null)
                go.AddComponent<BulletSurface>().surface = surface;
            var box = go.AddComponent<BoxCollider>();
            Physics.Handler = (Vector3 o, Vector3 d, RaycastHit[] r, float max, int mask, QueryTriggerInteraction q) =>
            {
                r[0] = new RaycastHit { collider = box, distance = 0.3f, normal = Vector3.up };
                return 1;
            };
        }

        [Test]
        public void GroundKindFollowsSurfaceTagAndNames()
        {
            Assert.AreEqual("tile", steps.GroundKind(), "луча нет — плитка");
            Floor("pavement");
            Assert.AreEqual("tile", steps.GroundKind());
            Floor("lawn", surface: "grass");
            Assert.AreEqual("grass", steps.GroundKind());
            Floor("RoofSlab");
            Assert.AreEqual("metal", steps.GroundKind(), "по имени: крыша — металл");
            Floor("floor", surface: "water", parentName: "puddle_area");
            Assert.AreEqual("water", steps.GroundKind(), "метка берётся у родителя");
            Floor("x", surface: "leaves");
            Assert.AreEqual("grass", steps.GroundKind(), "листва озвучена как трава");
            Floor("floor", surface: "parquet");
            Assert.AreEqual("wood", steps.GroundKind(), "паркет озвучен как дерево");
            Floor("broken_glass");
            Assert.AreEqual("glass", steps.GroundKind(), "по имени: стекло — glass");
            Floor("floor", surface: "dirt", parentName: "yard");
            Assert.AreEqual("gravel", steps.GroundKind(), "земля у родителя — гравий");
        }

        [Test]
        public void ExtendedSurfaceStepsPlayNewClips()
        {
            var onFootstep = typeof(PlayerFootsteps).GetMethod("OnFootstep", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            foreach (var pair in new[] { ("wood_floor", "wood", "step_wood"), ("shards_area", "shards", "step_glass"), ("gravel_road", "gravel", "step_gravel") })
            {
                sfx.Played.Clear();
                Floor(pair.Item1, surface: pair.Item2);
                onFootstep.Invoke(steps, new object[] { false });
                onFootstep.Invoke(steps, new object[] { false });
                Assert.AreEqual(2, sfx.Played.Count);
                StringAssert.StartsWith(pair.Item3, sfx.Played[0].clip);
                StringAssert.StartsWith(pair.Item3, sfx.Played[1].clip);
                Assert.AreNotEqual(sfx.Played[0].clip, sfx.Played[1].clip, pair.Item2 + ": два одинаковых подряд не выдаём");
            }
        }

        [Test]
        public void StepsPlayClipsForSurfaceWithVolumeByStance()
        {
            Floor("lawn", surface: "grass");
            var onFootstep = typeof(PlayerFootsteps).GetMethod("OnFootstep", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onFootstep.Invoke(steps, new object[] { true });
            onFootstep.Invoke(steps, new object[] { false });
            Assert.AreEqual(2, sfx.Played.Count);
            StringAssert.StartsWith("step_grass", sfx.Played[0].clip);
            StringAssert.StartsWith("step_grass", sfx.Played[1].clip);
            Assert.AreNotEqual(sfx.Played[0].clip, sfx.Played[1].clip, "два одинаковых подряд не выдаём");
            Assert.AreEqual(-7f, sfx.Played[0].db, 1e-4, "бег −10 + 3 дБ");
            Assert.AreEqual(-10f, sfx.Played[1].db, 1e-4);

            Floor("pavement");
            onFootstep.Invoke(steps, new object[] { false });
            StringAssert.StartsWith("boot", sfx.Played[2].clip);
        }

        [Test]
        public void LocalOutputReceivesPreviewSurfacesWithoutAlsoPlayingGlobalSfx()
        {
            var local = new List<(string clip, float db)>();
            steps.LocalFootstepOutput = (clip, db) => local.Add((clip, db));
            var surfaces = new[] { "grass", "metal", "gravel" };
            foreach (string surface in surfaces)
            {
                Floor(surface); // Имена объектов совпадают с дорожкой полигона.
                StubScene.Invoke(steps, "OnFootstep", false);
            }

            Assert.AreEqual(surfaces.Length, local.Count);
            for (int i = 0; i < surfaces.Length; i++)
            {
                StringAssert.IsMatch("^step_" + surfaces[i] + "[0-3]$", local[i].clip);
                Assert.AreEqual(-10f, local[i].db, 1e-4);
            }
            Assert.IsEmpty(sfx.Played);

            steps.LocalFootstepOutput = null;
            Floor("metal");
            StubScene.Invoke(steps, "OnFootstep", false);
            Assert.AreEqual(surfaces.Length, local.Count);
            Assert.AreEqual(1, sfx.Played.Count);
            StringAssert.IsMatch("^step_metal[0-3]$", sfx.Played[0].clip);
            Assert.AreEqual(-10f, sfx.Played[0].db, 1e-4);
        }

        [Test]
        public void LandingAndRungsUseGodotNamesAndLevels()
        {
            CharacterController.MoveHandler = (c, m) => (Vector3.zero, true);
            // посадка: событие ядра приходит через PlayerAdapter.Landed
            var landed = typeof(PlayerFootsteps).GetMethod("OnLanded", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var rung = typeof(PlayerFootsteps).GetMethod("OnRung", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            landed.Invoke(steps, null);
            rung.Invoke(steps, null);
            Assert.AreEqual(("land", -4f), sfx.Played[0]);
            StringAssert.IsMatch("^rung[01]$", sfx.Played[1].clip);
            Assert.AreEqual(-6f, sfx.Played[1].db, 1e-4);
        }
    }
}
