using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kvartal.Contracts;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.TestTools;

namespace Kvartal.DemoAudio.Tests
{
    public sealed class CombatAudioRouting
    {
        const string Profile = CombatAudioProfile.ResourceKey;
        static readonly Vec3 Left = new Vec3(-4, 1, -6), Right = new Vec3(7, 2, 3);

        [Test]
        public void CombatReturnsBelongToTheCourtyardMixer()
        {
            var stock = Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey);
            var p = Resources.Load<CombatAudioProfile>(Profile);
            Assert.IsNotNull(p);
            var mixer = stock.ambienceGroup.audioMixer;
            var groups = new[] { p.gunsGroup, p.yardGroup, p.impactsGroup, p.foleyGroup };
            foreach (var group in groups)
            {
                Assert.IsNotNull(group);
                Assert.AreSame(mixer, group.audioMixer);
            }
            CollectionAssert.AreEqual(new[] { "Guns", "YardShots", "Impacts", "Foley" },
                groups.Select(g => g.name).ToArray());
        }

        static EnterPlayMode EnterGame() => new EnterPlayMode(!EditorSettings.enterPlayModeOptionsEnabled ||
            (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0);

        [UnityTest]
        public IEnumerator DefaultInstallLoadsAllCombatSlotsAndRigResetCancelsDelayedCues()
        {
            yield return EnterGame();
            var previous = Services.Sfx;
            var owner = new GameObject("05-E2 stock test");
            try
            {
                Services.Install(NullSfx.Instance);
                var rig = DemoAudioRig.Install(owner,
                    Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey));
                var original = owner.GetComponentsInChildren<AudioSource>(true);
                var audio = CombatAudio.Install(rig);
                var sfx = Services.Sfx;
                var pool = owner.GetComponentsInChildren<AudioSource>(true).Except(original).ToArray();
                void Expect(params string[] names)
                {
                    var clips = pool.Where(a => a.clip).Select(a => a.clip).ToArray();
                    CollectionAssert.AreEquivalent(names.Select(n => "05E2 " + n).ToArray(),
                        clips.Select(c => c.name).ToArray());
                    foreach (var clip in clips)
                    {
                        Assert.AreEqual(1, clip.channels, clip.name);
                        Assert.Greater(clip.samples, 0, clip.name);
                    }
                    rig.ResetPlayback();
                    AssertEmpty(pool);
                }

                sfx.Shot(Left, "pistol");
                Expect("Synth Pistol", "Bank Mechanism", "Synth Reflection");
                foreach (var (key, name) in new[] { ("metal", "Reload"), ("pm_mag_out", "MagOut"),
                                                  ("pm_mag_in", "MagIn"), ("pm_slide", "Slide") })
                {
                    Assert.IsTrue(sfx.HasClip(key), key);
                    sfx.Play(key);
                    Expect("Bank " + name);
                }
                sfx.PlayAt("casing", Left);
                Expect("Synth Casing");
                audio.PlayerHit(20, Vec3.Right, Vector3.right, false);
                Expect("Synth PlayerHit");
                Assert.IsTrue(sfx.HasClip("vehicle_damage"));
                sfx.PlayAt("vehicle_damage", Right);
                Expect("Synth VehicleDamage");
                sfx.Impact(Left, "wood");
                Expect("Synth Wood");
                sfx.Impact(Left, "metal");
                Expect("Bank Metal");
                sfx.Impact(Left, "stone");
                Expect("Synth Stone");
                sfx.PlayAt("glass_break", Right);
                Expect("Bank Glass");
                sfx.Shot(Right, "swat");
                Expect("Synth Reply");
                sfx.PlayAt("swat_step", Right);
                Expect("Synth Step", "Synth Gear");
                var until = Time.realtimeSinceStartupAsDouble + .15;
                while (Time.realtimeSinceStartupAsDouble < until) yield return null;
                AssertEmpty(pool);
            }
            finally
            {
                owner.SetActive(false);
                Services.Install(previous);
                Object.Destroy(owner);
            }
            yield return new ExitPlayMode();
        }

        // EditMode CI can exercise the real components in Play Mode even without an audio device.
        // A clip assignment proves routing only. CombatAudioPlayback checks the output separately.
        [UnityTest]
        public IEnumerator InstalledServiceRoutesEventsAndCanBeRemovedWithoutOwningTheScene()
        {
            yield return EnterGame();
            // EnterPlayMode reloads the domain. Construct the iterator with captured locals
            // afterwards so its compiler-generated closure survives until teardown.
            var checks = CheckInstalledService();
            try
            {
                while (checks.MoveNext()) yield return checks.Current;
            }
            finally { (checks as System.IDisposable)?.Dispose(); }
            yield return new ExitPlayMode();
        }

        static IEnumerator CheckInstalledService()
        {
            var previous = Services.Sfx;
            var ballistics = Services.Ballistics;
            var other = new OtherModule();
            var bus = GameEvents.Bus;
            int hits = bus.SubscriberCount<HitLanded>(), breaks = bus.SubscriberCount<GlassShattered>();
            var listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
            var owner = new GameObject("05-E2 test");
            owner.transform.position = new Vector3(2, 1, 8);
            var p = Object.Instantiate(Resources.Load<CombatAudioProfile>(Profile));
            var clips = new List<AudioClip>();
            AudioClip Cue(string key)
            {
                var clip = AudioClip.Create(key, 16000, 1, 16000, false);
                clips.Add(clip);
                return clip;
            }
            try
            {
                Services.Install((ISfxService)other);
                Services.Install((IBallisticsService)other);
                var rig = DemoAudioRig.Install(owner,
                    Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey));
                Assert.AreSame(other, Services.Sfx, "The regular rig must not replace Sfx.");
                var original = owner.GetComponentsInChildren<AudioSource>(true);
                Assert.AreEqual(5, original.Length);
                p.pistol = Cue("pm"); p.mechanism = Cue("action"); p.reflection = Cue("yard");
                p.reload = Cue("reload"); p.magOut = Cue("out"); p.magIn = Cue("in"); p.slide = Cue("slide");
                p.casing = Cue("brass"); p.wood = Cue("wood"); p.metal = Cue("metal");
                p.stone = Cue("stone"); p.glass = Cue("glass");
                p.playerHit = Cue("player"); p.vehicleDamage = Cue("chassis");
                p.step = Cue("step"); p.gear = Cue("gear"); p.reply = Cue("reply");

                using var observer = bus.Subscribe<Officer>(_ => other.Heard++);
                var audio = CombatAudio.Install(rig, p);
                Assert.AreSame(audio, Services.Sfx);
                var all = owner.GetComponentsInChildren<AudioSource>(true);
                var pool = all.Except(original).ToArray();
                Assert.AreEqual(12, pool.Length);
                Assert.AreEqual(CombatAudio.Capacity, pool.Length);
                BindTwice(audio);
                var until = Time.realtimeSinceStartupAsDouble + .15;
                while (Time.realtimeSinceStartupAsDouble < until) yield return null;
                AssertEmpty(pool);
                CheckRouting(p, pool);
                CheckDamage(audio, p, pool);
                CheckOverlapAndReset(rig, original, pool);
                Assert.Greater(other.Resets, 0);
                Assert.AreEqual(hits, bus.SubscriberCount<HitLanded>());
                Assert.AreEqual(breaks, bus.SubscriberCount<GlassShattered>());
                Assert.AreEqual(4, other.Heard, "An existing subscription must survive rebinding and reset.");
                Services.Sfx.PlayUi("menu");
                Services.Sfx.Shot(Right, "rifle");
                Assert.AreEqual("menu", other.Ui);
                Assert.AreEqual("rifle", other.ShotKind);
                Assert.AreEqual(other.VoiceCount, Services.Sfx.VoiceCount);

                for (int i = 0; i < 2; ++i)
                {
                    Services.Sfx.Shot(Left, "pistol");
                    Assert.AreSame(audio, CombatAudio.Install(rig, p));
                    Assert.AreEqual(3, pool.Count(a => a.clip), "Repeat install must not rewind the shot.");
                    audio.Uninstall();
                    Assert.AreSame(other, Services.Sfx);
                    AssertEmpty(pool);
                    Assert.AreEqual(1, bus.SubscriberCount<Officer>());
                    Assert.AreEqual(Mix.BedMax, original.Single(a => a.gameObject.name == "Ambience").volume, .0001f);
                    Assert.AreSame(audio, CombatAudio.Install(rig, p));
                    BindTwice(audio);
                    CollectionAssert.AreEquivalent(all, owner.GetComponentsInChildren<AudioSource>(true));
                    GameEvents.Publish(new Officer("Reply", Left));
                    Assert.AreEqual(1, pool.Count(a => a.clip == p.reply));
                    Services.Sfx.ResetScene();
                    Assert.AreEqual(2, bus.SubscriberCount<Officer>());
                    AssertEmpty(pool);
                }
                Assert.AreSame(other, Services.Ballistics);
                Assert.AreSame(bus, GameEvents.Bus);
                CollectionAssert.AreEquivalent(listeners, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None));

                owner.SetActive(false);
                Assert.AreSame(other, Services.Sfx);
                Assert.AreEqual(1, bus.SubscriberCount<Officer>());
                Assert.Throws<System.InvalidOperationException>(() => CombatAudio.Install(rig, p));
                owner.SetActive(true);
                Assert.AreSame(other, Services.Sfx, "Re-enabling a scene object must not capture Sfx.");
                Assert.AreSame(audio, CombatAudio.Install(rig, p));
                BindTwice(audio);

                var replacement = new OtherModule();
                Services.Sfx.Shot(Left, "pistol");
                Services.Install((ISfxService)replacement);
                GameEvents.Publish(new Officer("Reply", Left));
                Assert.IsNull(replacement.ShotKind, "A displaced service must not forward old subscriptions.");
                audio.Uninstall();
                Assert.AreSame(replacement, Services.Sfx);
                AssertEmpty(pool);
                CombatAudio.Install(rig, p);
                BindTwice(audio);
                Services.Install((ISfxService)other);
                audio.enabled = false;
                Assert.AreSame(other, Services.Sfx);
                Assert.AreEqual(1, bus.SubscriberCount<Officer>());
                Object.Destroy(audio);
                yield return null;
                yield return null; // Destroying the component also schedules its child pool for destruction.
                Assert.AreSame(other, Services.Sfx);
                CollectionAssert.AreEquivalent(original, owner.GetComponentsInChildren<AudioSource>(true));
            }
            finally
            {
                owner.SetActive(false);
                Services.Install(previous);
                Services.Install(ballistics);
                Object.Destroy(owner);
                Object.Destroy(p);
                foreach (var clip in clips) Object.Destroy(clip);
            }
        }

        [UnityTearDown]
        public IEnumerator ExitIfInterrupted()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        // Mimics the payload shape of 04 without a reference to its assembly.
        readonly struct Officer
        {
            public readonly string Cue;
            public readonly Vec3 Position;
            public Officer(string cue, Vec3 position) { Cue = cue; Position = position; }
        }

        static void BindTwice(CombatAudio audio)
        {
            for (int i = 0; i < 2; i++)
                audio.BindSwat<Officer>(e => e.Cue, e => e.Position);
            Assert.AreEqual(2, GameEvents.Bus.SubscriberCount<Officer>(), "One observer, one bridge.");
        }

        static void AssertEmpty(AudioSource[] pool)
        {
            foreach (var a in pool) Assert.IsNull(a.clip, "Idle, reset or removed service must be silent.");
        }

        static void CheckRouting(CombatAudioProfile p, AudioSource[] pool)
        {
            var sfx = Services.Sfx;
            void Check(AudioClip clip, AudioMixerGroup group, float gain, Vec3? point = null, float range = 45f)
            {
                var routed = pool.Where(a => a.clip == clip).ToArray();
                Assert.AreEqual(1, routed.Length, clip.name);
                var a = routed[0];
                Assert.AreSame(group, a.outputAudioMixerGroup, clip.name);
                Assert.AreEqual(gain, a.volume, .0001f, clip.name);
                Assert.IsFalse(a.playOnAwake || a.loop, clip.name);
                Assert.AreEqual(point.HasValue ? 1f : 0f, a.spatialBlend, clip.name);
                if (!point.HasValue) return;
                var pos = point.Value;
                Assert.AreEqual(new Vector3(pos.X, pos.Y, -pos.Z), a.transform.position, clip.name);
                Assert.AreEqual(AudioRolloffMode.Linear, a.rolloffMode, clip.name);
                Assert.AreEqual(1.5f, a.minDistance, .0001f, clip.name);
                Assert.AreEqual(range, a.maxDistance, .0001f, clip.name);
            }
            void End(int count = 1)
            {
                Assert.AreEqual(count, pool.Count(a => a.clip));
                sfx.ResetScene();
                AssertEmpty(pool);
            }

            sfx.Shot(Left, "pistol");
            Check(p.pistol, p.gunsGroup, .30f);
            Check(p.mechanism, p.gunsGroup, .065f);
            Check(p.reflection, p.yardGroup, .075f, Left);
            End(3);

            sfx.Play("metal", -18f);
            Check(p.reload, p.gunsGroup, .45f * Mathf.Pow(10, -18f / 20f));
            End();
            foreach (var (key, clip) in new[] { ("pm_mag_out", p.magOut), ("pm_mag_in", p.magIn), ("pm_slide", p.slide) })
            {
                sfx.Play(key);
                Check(clip, p.gunsGroup, .09f);
                End();
            }
            sfx.PlayAt("casing", Right);
            Check(p.casing, p.foleyGroup, .07f, Right, 16f);
            End();

            foreach (var (surface, clip) in new[] { ("wood", p.wood), ("metal", p.metal),
                                                   ("stone", p.stone), ("concrete", p.stone) })
            {
                sfx.Impact(Left, surface);
                Check(clip, p.impactsGroup, .14f, Left);
                End();
            }
            for (int i = 0; i < 2; i++)
            {
                sfx.Impact(Left, "glass");
                AssertEmpty(pool);
                sfx.PlayAt("glass_break", Right, -6f);
                Check(p.glass, p.impactsGroup, .26f * Mathf.Pow(10, -6f / 20f), Right);
                End();
            }
            GameEvents.Publish(new Officer("Alert", Right));
            AssertEmpty(pool);
            foreach (bool sprint in new[] { false, true })
            {
                GameEvents.Publish(new Officer(sprint ? "SprintStep" : "Step", Left));
                Check(p.step, p.foleyGroup, sprint ? .13f : .10f, Left, 28f);
                Check(p.gear, p.foleyGroup, sprint ? .036f : .028f, Left, 28f);
                End(2);
            }
            GameEvents.Publish(new Officer("Reply", Right));
            Check(p.reply, p.gunsGroup, .20f, Right, 70f);
            End();
        }

        static void CheckDamage(CombatAudio audio, CombatAudioProfile p, AudioSource[] pool)
        {
            // The listener turned left. Its right side now points along Unity +Z (core -Z).
            audio.PlayerHit(2.5, Vec3.Zero, Vector3.forward, false);
            AssertEmpty(pool);
            audio.PlayerHit(15, Vec3.Forward, Vector3.forward, false);
            var hit = pool.Single(a => a.clip == p.playerHit);
            Assert.AreEqual(.65f, hit.panStereo, .0001f);
            Assert.AreEqual(0f, hit.spatialBlend);
            Assert.AreEqual(.28f * Mathf.Pow(10, -.25f), hit.volume, .0001f);
            Assert.AreSame(p.impactsGroup, hit.outputAudioMixerGroup);
            var stale = audio.PlayAt("vehicle_damage", Left, -6);
            Assert.IsNotNull(stale);
            var car = pool.Single(a => a.clip == p.vehicleDamage);
            Assert.AreEqual(UnityAxes.ToUnity(Left), car.transform.position);
            Assert.AreEqual(1f, car.spatialBlend);
            Assert.AreEqual(38f, car.maxDistance);
            Assert.AreEqual(.24f * Mathf.Pow(10, -.3f), car.volume, .0001f);
            Assert.AreSame(p.impactsGroup, car.outputAudioMixerGroup);

            for (int i = 0; i < 3 * pool.Length; i++) audio.Impact(Right, "metal");
            Assert.AreSame(hit, pool.Single(a => a.clip == p.playerHit));
            Assert.AreSame(car, pool.Single(a => a.clip == p.vehicleDamage));
            Assert.AreEqual(.52f, pool.Sum(a => a.volume), .0001f);
            audio.Shot(Right, "pistol");
            audio.PlayerHit(.1, Vec3.Back, Vector3.forward, true);
            Assert.AreEqual(1, pool.Count(a => a.clip));
            Assert.AreEqual(-.65f, pool.Single(a => a.clip == p.playerHit).panStereo, .0001f);
            audio.Shot(Left, "swat");
            Assert.IsNull(audio.PlayAt("vehicle_damage", Left));
            Assert.AreEqual(1, pool.Count(a => a.clip));

            bool paused = AudioListener.pause;
            float scale = Time.timeScale;
            try
            {
                AudioListener.pause = true;
                audio.ResetScene();
                audio.PlayerHit(20, Vec3.Right, Vector3.right, false);
                Assert.IsNull(audio.PlayAt("vehicle_damage", Left));
                AssertEmpty(pool);
                AudioListener.pause = false;
                Time.timeScale = 0;
                audio.Shot(Left, "swat");
                AssertEmpty(pool);
            }
            finally
            {
                Time.timeScale = scale;
                AudioListener.pause = paused;
            }

            audio.PlayerHit(20, Vec3.Right, Vector3.right, false);
            Assert.IsNotNull(audio.PlayAt("vehicle_damage", Right));
            stale.Stop();
            Assert.AreEqual(2, pool.Count(a => a.clip));
            audio.ResetScene();
            audio.Shot(Left, "pistol");
            Assert.AreEqual(0f, pool.Single(a => a.clip == p.pistol).panStereo, .0001f);
            audio.ResetScene();
            AssertEmpty(pool);
        }

        static void CheckOverlapAndReset(DemoAudioRig rig, AudioSource[] original, AudioSource[] pool)
        {
            var sfx = Services.Sfx;
            var pair = sfx.PlayAt("swat_step", Left);
            Assert.IsNotNull(pair);
            pair.VolumeDb = -6f;
            Assert.AreEqual(.128f * Mathf.Pow(10, -6f / 20f), pool.Sum(a => a.volume), .0001f);
            pair.Stop();
            AssertEmpty(pool);
            var stale = sfx.PlayAt("casing", Left);
            Assert.IsNotNull(stale);
            sfx.ResetScene();
            rig.SampleWalker(Vector3.zero, true, false, Footing.Hard);
            rig.SampleWalker(Vector3.right, true, false, Footing.Hard);
            rig.SampleVehicle(Vector3.one, true, 16, 2, 1, true, false, RoadBed.Paved);
            Assert.IsTrue(original.All(a => a.clip != null));
            Assert.AreEqual(Mix.MotorMax * .55f, original.Single(a => a.gameObject.name == "Engine").volume, .0001f);
            sfx.Shot(Left, "pistol");
            sfx.Shot(Right, "pistol");
            Assert.AreEqual(6, pool.Count(a => a.clip));
            Assert.AreEqual(.52f, pool.Sum(a => a.volume), .0001f);
            for (int i = 0; i < 3 * pool.Length; i++)
                sfx.Impact(i % 2 == 0 ? Left : Right, "metal");
            stale.VolumeDb = -80f;
            stale.Stop();
            Assert.AreEqual(pool.Length, pool.Count(a => a.clip));
            Assert.AreEqual(.52f, pool.Sum(a => a.volume), .0001f);
            Assert.LessOrEqual(original.Sum(a => a.volume) + pool.Sum(a => a.volume), 1f);
            sfx.Shot(Right, "pistol");
            sfx.ResetScene();
            sfx.ResetScene();
            AssertEmpty(pool);
            Assert.AreEqual("Ambience", original.Single(a => a.clip).gameObject.name);
        }

        sealed class OtherModule : ISfxService, IBallisticsService
        {
            public int Heard, Resets;
            public string Ui, ShotKind;
            public void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer) { }
            public void Clear() { }
            public bool HasClip(string clip) => false;
            public int VoiceCount => 7;
            public ISoundHandle Play(string clip, float volumeDb, bool loop) => null;
            public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb) => null;
            public ISoundHandle PlayUi(string clip, float volumeDb) { Ui = clip; return null; }
            public ISoundHandle Voice(string clip) => null;
            public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb, Vec3 offset) => null;
            public void HitConfirm(string kind) { }
            public void Hurt(float amount) { }
            public void Shot(Vec3 position, string kind, float volumeDb) => ShotKind = kind;
            public void Explosion(Vec3 position, float power) { }
            public void Concussion(float strength) { }
            public void Impact(Vec3 position, string surface, float volumeDb) { }
            public void Whiz(Vec3 position) { }
            public void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName) { }
            public ISoundHandle ScreamAt(Vec3 position, float volumeDb) => null;
            public void CrowdPanic(Vec3 center, float radius, float seconds) { }
            public object Vehicle(IPositionSource body, string kind) => null;
            public object Heli(IPositionSource body, string kind) => null;
            public void SetRain(float k) { }
            public void SetWind(float k) { }
            public void ResetScene() => Resets++;
            public void Calm() { }
        }
    }
}
