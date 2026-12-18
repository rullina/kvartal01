using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kvartal.DemoAudio.Tests
{
    public sealed class SwatWindowAudio
    {
        const float StepSeconds = 1f / 60;
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        const string Step = "05E2 Synth Step", Gear = "05E2 Synth Gear", Reply = "05E2 Synth Reply",
            Pistol = "05E2 Synth Pistol", Mechanism = "05E2 Bank Mechanism", Tail = "05E2 Synth Reflection",
            Glass = "05E2 Bank Glass", Metal = "05E2 Bank Metal";

        [UnityTest]
        public IEnumerator RealPistolSwatWindowAndTenResets()
        {
            yield return new EnterPlayMode(!EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0);
            var checks = Exercise();
            try
            {
                while (checks.MoveNext()) yield return checks.Current;
            }
            finally { (checks as IDisposable)?.Dispose(); }
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator ExitIfInterrupted()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        static IEnumerator Exercise()
        {
            var owner = new GameObject("04 and 05 audio test");
            var previous = Services.Sfx;
            var otherListeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
                .Where(x => x.isActiveAndEnabled).ToArray();
            var quiet = ScriptableObject.CreateInstance<DemoAudioProfile>();
            quiet.previewWhenMissing = false;
            float timeScale = Time.timeScale;
            bool pause = AudioListener.pause;
            float volume = AudioListener.volume;
            try
            {
                foreach (var other in otherListeners) other.enabled = false;
                Time.timeScale = 0;
                AudioListener.pause = false;
                AudioListener.volume = 1;
                Services.Install(NullSfx.Instance);

                Transform Place(string label, Vector3 position)
                {
                    var t = new GameObject(label).transform;
                    t.SetParent(owner.transform, false);
                    t.position = position;
                    return t;
                }

                var listener = Place("Audio listener", Vector3.zero).gameObject.AddComponent<AudioListener>();
                var origin = new Vector3(110, 30, 110);
                Place("SwatStart", origin);
                Place("Cover", origin + Vector3.forward * 5);
                var paneAnchor = Place("Pane", origin + new Vector3(4, .9f, 3));
                paneAnchor.rotation = Quaternion.Euler(0, -90, 0);
                var eye = Place("Observer", origin + new Vector3(0, 1.6f, 11));
                var steel = Place("Steel target", origin + new Vector3(-4, 1.6f, 3));
                steel.gameObject.AddComponent<BoxCollider>().size = new Vector3(2, 2, .2f);
                steel.gameObject.AddComponent<BulletSurface>().surface = SurfaceKinds.Metal;
                var camera = Place("PM camera", eye.position).gameObject.AddComponent<Camera>();
                camera.enabled = false;
                var session = camera.gameObject.AddComponent<D1Session>();
                session.Bind(camera, eye, D2Encounter.BulletMask);
                // The accepted session owns the simulator but keeps it private. Drive the existing
                // loop with explicit input edges and fixed steps to align events in one Unity frame.
                var loop = (D1Loop)typeof(D1Session).GetField("loop", PrivateInstance).GetValue(session);
                var encounter = D2Encounter.Install(owner.transform, eye, loop.Simulation);
                var actor = encounter.Officer;
                var pane = encounter.Window;
                var rig = DemoAudioRig.Install(owner, quiet);
                var originalSources = owner.GetComponentsInChildren<AudioSource>(true);
                var audio = CombatAudio.Install(rig);
                var allSources = owner.GetComponentsInChildren<AudioSource>(true);
                var pool = allSources.Except(originalSources).ToArray();
                Assert.AreEqual(5, originalSources.Length);
                Assert.AreEqual(12, pool.Length);

                var bus = GameEvents.Bus;
                int swatBaseline = bus.SubscriberCount<SwatSound>();
                int glassBaseline = bus.SubscriberCount<GlassShattered>();
                int shotBaseline = bus.SubscriberCount<ShotFired>();
                int breaks = 0, lastBreakFrame = -1, lastReplyFrame = -1;
                var cues = new List<SwatSound>();
                var hits = new List<BulletHitInfo>();
                session.HitLanded += hits.Add;
                void Bind() => audio.BindSwat<SwatSound>(e => e.Cue.ToString(), e => e.Position);
                Bind();
                Bind();
                using var swatObserver = bus.Subscribe<SwatSound>(e =>
                {
                    cues.Add(e);
                    if (e.Cue == SwatCue.Reply) lastReplyFrame = Time.frameCount;
                });
                using var glassObserver = bus.Subscribe<GlassShattered>(_ =>
                {
                    breaks++;
                    lastBreakFrame = Time.frameCount;
                });

                AudioSource[] Assigned() => pool.Where(s => s.clip).ToArray();
                AudioSource Source(string name) => Assigned().Single(s => s.clip.name == name);
                void Expect(params string[] names) =>
                    CollectionAssert.AreEquivalent(names, Assigned().Select(s => s.clip.name).ToArray());
                void Spatial(AudioSource source, Vector3 expected, float range, string busName)
                {
                    Assert.Less(Vector3.Distance(expected, source.transform.position), .001f, source.clip.name);
                    Assert.AreEqual(1, source.spatialBlend, source.clip.name);
                    Assert.AreEqual(1.5f, source.minDistance, .0001f);
                    Assert.AreEqual(range, source.maxDistance, .0001f);
                    Assert.AreEqual(AudioRolloffMode.Linear, source.rolloffMode);
                    Assert.AreEqual(busName, source.outputAudioMixerGroup.name);
                }
                void Stable(bool installed, bool officerActive)
                {
                    CollectionAssert.AreEquivalent(allSources, owner.GetComponentsInChildren<AudioSource>(true));
                    Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
                        .Count(l => l.isActiveAndEnabled));
                    Assert.AreEqual(swatBaseline + (installed ? 2 : 1), bus.SubscriberCount<SwatSound>());
                    Assert.AreEqual(glassBaseline + 1, bus.SubscriberCount<GlassShattered>());
                    Assert.AreEqual(shotBaseline + (officerActive ? 1 : 0), bus.SubscriberCount<ShotFired>());
                    var reset = (Action)typeof(DemoAudioRig).GetField("PlaybackReset", PrivateInstance).GetValue(rig);
                    Assert.AreEqual(installed ? 1 : 0, reset?.GetInvocationList().Length ?? 0);
                    Assert.AreSame(installed ? (ISfxService)audio : NullSfx.Instance, Services.Sfx);
                }
                void Fire(Vector3 at, bool atWindow = false)
                {
                    camera.transform.position = atWindow
                        ? paneAnchor.position + new Vector3(-2.4f, .7f, 0)
                        : eye.position;
                    camera.transform.LookAt(at);
                    int before = session.Shots;
                    loop.Frame(true, false, false, false, false, false, true, .3);
                    loop.Weapon.PhysicsStep(.2);
                    loop.Frame(true, true, false, false, true, false, true, StepSeconds);
                    Assert.AreEqual(before + 1, session.Shots);
                }
                void FlushBullets()
                {
                    Physics.SyncTransforms();
                    for (int i = 0; i < 250 && session.ActiveBullets > 0; ++i)
                        loop.Step(StepSeconds, session);
                    Assert.Zero(session.ActiveBullets);
                }
                void Reset()
                {
                    session.ResetSession();
                    encounter.ResetEncounter();
                    audio.ResetScene();
                    hits.Clear();
                    Assert.IsFalse(pane.Broken);
                    Expect();
                    Assert.IsFalse(pool.Any(s => s.isPlaying));
                    Stable(true, false);
                }
                void ConfigureSpeed(float speed)
                {
                    using var serialized = new SerializedObject(actor);
                    serialized.FindProperty("runSpeed").floatValue = speed;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                void TickActor()
                {
                    Physics.SyncTransforms();
                    actor.Tick(StepSeconds);
                }
                void WaitForReply()
                {
                    audio.ResetScene();
                    for (int i = 0; i < 600 && actor.Replies == 0; ++i)
                    {
                        TickActor();
                        if (actor.Replies == 0 && pool.Any(source => source.clip)) audio.ResetScene();
                    }
                    Assert.AreEqual(1, actor.Replies);
                    Assert.AreEqual(lastReplyFrame, Time.frameCount);
                    Assert.AreEqual(1, loop.Simulation.Shots.Count(b => b.Source == "police"));
                    var e = cues.Last(c => c.Cue == SwatCue.Reply);
                    var muzzle = actor.Rig.Muzzle.position;
                    Assert.Less(Vector3.Distance(muzzle, UnityAxes.ToUnity(e.Position)), .001f);
                    Spatial(Source(Reply), muzzle, 70, "Guns");
                }

                foreach (bool sprint in new[] { false, true })
                {
                    ConfigureSpeed(sprint ? 3.3f : 1.6f);
                    encounter.AfterExit();
                    int steps = 0, sprints = 0;
                    for (int i = 0; i < 400; ++i)
                    {
                        cues.Clear();
                        if (pool.Any(source => source.clip)) audio.ResetScene();
                        TickActor();
                        foreach (var e in cues.Where(c => c.Cue == SwatCue.Step || c.Cue == SwatCue.SprintStep))
                        {
                            bool running = e.Cue == SwatCue.SprintStep;
                            if (running) sprints++; else steps++;
                            var foot = UnityAxes.ToUnity(e.Position);
                            Spatial(Source(Step), foot, 28, "Foley");
                            Spatial(Source(Gear), foot, 28, "Foley");
                            Assert.AreEqual(running ? .13f : .10f, Source(Step).volume, .0001f);
                            Assert.AreEqual(running ? .036f : .028f, Source(Gear).volume, .0001f);
                            Assert.AreEqual(cues.Count(c => c.Cue == SwatCue.Reply) + 2, Assigned().Length);
                        }
                    }
                    Assert.IsFalse(actor.GoingToCover);
                    Assert.Zero(actor.Speed);
                    Assert.Greater(sprint ? sprints : steps, 0);
                    if (!sprint) Assert.Zero(sprints);
                    cues.Clear();
                    audio.ResetScene();
                    for (int i = 0; i < 120; ++i) TickActor();
                    Assert.IsFalse(cues.Any(c => c.Cue == SwatCue.Step || c.Cue == SwatCue.SprintStep));
                    Assert.IsFalse(Assigned().Any(s => s.clip.name == Step || s.clip.name == Gear));
                    Debug.Log($"KV-04-05 GAIT limit={(sprint ? 3.3 : 1.6)} walk={steps} run={sprints} stopped=120");
                    Reset();
                }

                // Let the native mixer drain the gait commands before sampling the combined output.
                listener.transform.position = eye.position;
                double settleUntil = Time.realtimeSinceStartupAsDouble + .25;
                while (Time.realtimeSinceStartupAsDouble < settleUntil) yield return null;
                encounter.AfterExit();
                Fire(pane.Center, true); // Hold this real PM token in flight while the officer reaches cover.
                Assert.AreEqual(1, loop.Simulation.Shots.Count(b => b.Source == "rifle"));
                WaitForReply();
                Assert.AreEqual(1, loop.Simulation.Shots.Count(b => b.Source == "rifle"));
                var centerAtFire = pane.Center;
                listener.transform.position = eye.position;
                Assert.AreEqual(centerAtFire, pane.Center, "Moving the listener must leave the window in the projectile path.");
                Fire(steel.position);
                FlushBullets();
                Debug.Log("KV-04-05 CONTACTS " + string.Join(", ", hits.Select(h =>
                    ((UnityBulletCollider)h.Collider).Collider.name + "@" + UnityAxes.ToUnity(h.Position))) +
                    $" paneBroken={pane.Broken} glassEvents={breaks}");
                Assert.IsTrue(hits.Any(h => ReferenceEquals(h.Collider.Target, pane.Glass)), "PM contact with window");
                Assert.IsTrue(hits.Any(h => ((UnityBulletCollider)h.Collider).Collider.transform == steel));
                Expect(Pistol, Mechanism, Tail, Metal, Reply, Glass);
                Spatial(Source(Glass), pane.Center, 45, "Impacts");
                Assert.AreEqual(Time.frameCount, lastBreakFrame);
                Assert.AreEqual(lastReplyFrame, lastBreakFrame);
                Assert.AreEqual(1, breaks);
                Assert.AreEqual(.52f, Assigned().Sum(s => s.volume), .0001f);
                float inputCeiling = Assigned().Sum(source =>
                {
                    var clip = source.clip;
                    Assert.AreEqual(1, clip.channels, clip.name);
                    var pcm = new float[clip.samples];
                    Assert.IsTrue(clip.GetData(pcm, 0), clip.name);
                    return source.volume * pcm.Max(sample => Mathf.Abs(sample));
                });
                Assert.LessOrEqual(inputCeiling, .52001f);
                Debug.Log($"KV-04-05 OVERLAP frame={Time.frameCount} pm=3 metal=1 reply=1 glass=1 " +
                    $"gain={Assigned().Sum(s => s.volume):F5} inputPeakBound={inputCeiling:F6}");
                var sampler = SampleOutput(.65f, "overlap", (left, right) =>
                    Assert.Less(Mathf.Max(left, right), 1f, "Digital peak at the Listener"),
                    new[] { Source(Pistol), Source(Glass), Source(Reply) });
                while (sampler.MoveNext()) yield return sampler.Current;

                for (int i = 0; i < 5; ++i)
                {
                    Fire(steel.position);
                    FlushBullets();
                }
                Assert.AreEqual(12, Assigned().Length);
                Assert.AreEqual(3, Assigned().Count(s => s.clip.name == Metal));
                Assert.IsTrue(Assigned().All(s => s.clip.name == Pistol || s.clip.name == Mechanism ||
                    s.clip.name == Tail || s.clip.name == Metal));
                Assert.AreEqual(.52f, Assigned().Sum(s => s.volume), .0001f);
                Stable(true, true);
                Debug.Log("KV-04-05 POOL used=12 totalSources=17 newest=3x4 gain=0.52");

                for (int pass = 1; pass <= 10; ++pass)
                {
                    int before = breaks;
                    audio.ResetScene();
                    if (pass > 1) Assert.IsFalse(pane.Broken);
                    if (!pane.Broken)
                    {
                        Fire(pane.Center, true);
                        FlushBullets();
                        Expect(Pistol, Mechanism, Tail, Glass);
                        Spatial(Source(Glass), pane.Center, 45, "Impacts");
                        Assert.AreEqual(++before, breaks);
                    }
                    audio.ResetScene();
                    int previousContacts = session.HitLandedCount;
                    Fire(pane.Center, true);
                    FlushBullets();
                    Expect(Pistol, Mechanism, Tail);
                    Assert.AreEqual(previousContacts, session.HitLandedCount);
                    Assert.AreEqual(before, breaks);
                    Reset();
                    double until = Time.realtimeSinceStartupAsDouble + .115;
                    while (Time.realtimeSinceStartupAsDouble < until) yield return null;
                    Expect();
                    Assert.IsFalse(pool.Any(s => s.isPlaying));
                    Stable(true, false);
                }
                Assert.AreEqual(10, breaks);
                Debug.Log("KV-04-05 RESET passes=10 breaks=10 repeatSounds=0 delayed=0 sources=17 listeners=1");

                Fire(steel.position);
                FlushBullets();
                Expect(Pistol, Mechanism, Tail, Metal);
                audio.enabled = false;
                Expect();
                Stable(false, false);
                audio.enabled = true;
                Assert.AreSame(audio, CombatAudio.Install(rig));
                Bind();
                Stable(true, false);
                double resumeAt = Time.realtimeSinceStartupAsDouble + .115;
                while (Time.realtimeSinceStartupAsDouble < resumeAt) yield return null;
                Expect();

                encounter.AfterExit();
                WaitForReply();
                Vector3 referenceMuzzle = Source(Reply).transform.position;
                Reset();
                float near = 0;
                foreach (float x in new[] { -2f, 2f, 52f })
                {
                    // Apply the listener pose before Play can submit the first, loudest block.
                    listener.transform.position = referenceMuzzle - Vector3.right * x;
                    double listenerReady = Time.realtimeSinceStartupAsDouble + .065;
                    while (Time.realtimeSinceStartupAsDouble < listenerReady) yield return null;
                    encounter.AfterExit();
                    WaitForReply();
                    var source = Source(Reply);
                    float signed = listener.transform.InverseTransformPoint(source.transform.position).x;
                    Assert.AreEqual(x, signed, .015f);
                    var stereo = SampleOutput(.54f, $"reply x={x:F1}", (left, right) =>
                    {
                        Assert.Greater(x < 0 ? left : right, x < 0 ? right : left);
                        if (x == 2f) near = right;
                        if (x == 52f && near > 0) Assert.Less(right, near);
                    });
                    while (stereo.MoveNext()) yield return stereo.Current;
                    Reset();
                }
                Debug.Log("KV-04-05 LIFECYCLE disable=previous enable+install+bind=restored swat=1 listeners=1");
            }
            finally
            {
                owner.SetActive(false);
                Services.Install(previous);
                AudioListener.pause = pause;
                AudioListener.volume = volume;
                Time.timeScale = timeScale;
                foreach (var other in otherListeners) if (other) other.enabled = true;
                Object.Destroy(owner);
                Object.Destroy(quiet);
            }
        }

        static IEnumerator SampleOutput(float seconds, string scenario, Action<float, float> check,
            AudioSource[] voices = null)
        {
            if (AudioSettings.GetConfiguration().speakerMode != AudioSpeakerMode.Stereo)
            {
                Debug.Log($"KV-04-05 OUTPUT {scenario} unavailable=non-stereo");
                yield break;
            }
            var samples = new float[1024];
            float[] peaks = new float[2];
            int[] progression = voices == null ? null : new int[voices.Length];
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            do
            {
                yield return null;
                if (voices != null)
                    for (int i = 0; i < voices.Length; ++i)
                        if (voices[i].clip) progression[i] = Math.Max(progression[i], voices[i].timeSamples);
                for (int channel = 0; channel < 2; ++channel)
                {
                    AudioListener.GetOutputData(samples, channel);
                    foreach (float sample in samples)
                        peaks[channel] = Mathf.Max(peaks[channel], Mathf.Abs(sample));
                }
            } while (Time.realtimeSinceStartupAsDouble < until);
            Debug.Log($"KV-04-05 OUTPUT {scenario} L={peaks[0]:F6} R={peaks[1]:F6}" +
                (progression == null ? "" : " sourceSamples=" + string.Join(",", progression)));
            if (peaks.Max() == 0) Debug.Log("KV-04-05 OUTPUT unavailable=silent-listener");
            else check(peaks[0], peaks[1]);
        }
    }
}
