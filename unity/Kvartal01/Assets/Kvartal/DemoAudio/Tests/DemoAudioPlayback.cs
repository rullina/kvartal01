using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoAudio.Tests
{
    public sealed class DemoAudioPlayback
    {
        GameObject owner;
        DemoAudioProfile settings;
        GameObject testListener;
        [SetUp]
        public void SetUp()
        {
            if (!Object.FindFirstObjectByType<AudioListener>())
            {
                testListener = new GameObject("05E test-only listener");
                testListener.AddComponent<AudioListener>();
            }
            owner = new GameObject("05E fixture");
            settings = ScriptableObject.CreateInstance<DemoAudioProfile>();
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(owner); Object.Destroy(settings);
            if (testListener) Object.Destroy(testListener);
            yield return null;
        }
        AudioSource Lane(string label) => owner.transform.Find("05E Emitters/" + label).GetComponent<AudioSource>();
        int Count => owner.GetComponentsInChildren<AudioSource>(true).Length;

        [UnityTest]
        public IEnumerator PlaybackResetAndSecondInstall()
        {
            int before = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length;
            var rig = DemoAudioRig.Install(owner, settings);
            yield return null;
            Assert.AreEqual(5, Count);
            Assert.AreEqual(before, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length);
            var bed = Lane("Ambience"); var feet = Lane("Footsteps"); var motor = Lane("Engine");
            var road = Lane("Road"); var brake = Lane("Brake");
            Assert.IsTrue(bed.isPlaying); Assert.IsTrue(bed.loop);
            Assert.AreEqual(0f, bed.spatialBlend); Assert.IsFalse(feet.isPlaying);
            var feetPos = new Vector3(3, 1, 9);
            rig.SampleWalker(feetPos - Vector3.right, true, false, Footing.Grass);
            rig.SampleWalker(feetPos, true, false, Footing.Grass);
            Assert.IsTrue(feet.isPlaying); Assert.IsFalse(feet.loop);
            Assert.AreEqual(feetPos, feet.transform.position); Assert.AreEqual(1f, feet.spatialBlend);
            Assert.AreEqual("05E Preview GrassStep", feet.clip.name); Assert.AreEqual(Mix.StepMax, feet.volume, .0001f);
            settings.stepsTrim = .25f;
            rig.SampleWalker(feetPos, true, false, Footing.Grass);
            Assert.AreEqual(.25f * Mix.StepMax, feet.volume, .0001f);
            rig.SampleWalker(feetPos, true, true, Footing.Grass);
            Assert.IsFalse(feet.isPlaying);
            var x = new Vector3(-7, 1, 5);
            rig.SampleVehicle(x, true, 9, 2, 1, true, false, RoadBed.Loose);
            foreach (var a in new[] { motor, road, brake })
            {
                Assert.IsTrue(a.isPlaying); Assert.AreEqual(a != brake, a.loop);
                Assert.AreEqual(x, a.transform.position);
                Assert.AreEqual(1f, a.spatialBlend);
            }
            float outside = road.volume;
            Assert.AreEqual("05E Preview Loose", road.clip.name);
            yield return new WaitForSecondsRealtime(.10f);
            int cursor = bed.timeSamples;
            Assert.Greater(cursor, 0, "Requires an enabled Unity audio output.");
            Assert.AreSame(rig, DemoAudioRig.Install(owner, settings));
            Assert.AreEqual(5, Count);
            Assert.GreaterOrEqual(bed.timeSamples, cursor, "Idempotent install must not rewind the ambience.");
            rig.SampleVehicle(x, true, 9, 2, 0, true, true, RoadBed.Paved);
            Assert.Less(road.volume, outside);
            Assert.Less(motor.spatialBlend, 1f); Assert.Less(bed.volume, Mix.BedMax);
            Assert.AreEqual("05E Preview Paved", road.clip.name);
            rig.SampleVehicle(x, false, 4, 1, 1, true, false, RoadBed.Paved);
            Assert.IsFalse(motor.isPlaying || road.isPlaying);
            rig.ResetPlayback(); rig.ResetPlayback();
            Assert.IsFalse(brake.isPlaying); Assert.IsNull(brake.clip);
            Assert.AreEqual(5, Count); Assert.IsTrue(bed.isPlaying); Assert.IsFalse(feet.isPlaying || motor.isPlaying);
            owner.SetActive(false); Assert.IsFalse(bed.isPlaying);
            owner.SetActive(true); Assert.AreEqual(5, Count); Assert.IsTrue(bed.isPlaying);
        }

        [UnityTest]
        public IEnumerator BrakeOneShotReleasesAndDoesNotReplayWhileHeld()
        {
            var clip = AudioClip.Create("05E brake fixture", 16000, 1, 16000, false);
            settings.brake = clip;
            var rig = DemoAudioRig.Install(owner, settings);
            var brake = Lane("Brake");
            void Sample(float command) =>
                rig.SampleVehicle(Vector3.zero, true, 9f, 1, command, true, false, RoadBed.Paved);

            try
            {
                Sample(1f);
                Assert.AreSame(clip, brake.clip);
                Assert.IsFalse(brake.loop);
                Assert.AreEqual(0f, brake.volume);
                double deadline = Time.realtimeSinceStartupAsDouble + .6;
                while (brake.volume < .8f * Mix.BrakeMax && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                    Sample(1f);
                }
                Assert.GreaterOrEqual(brake.volume, .8f * Mix.BrakeMax, "Requires an enabled Unity audio output.");
                Assert.LessOrEqual(brake.volume, Mix.BrakeMax);

                float before = brake.volume;
                Sample(0f);
                Assert.AreSame(clip, brake.clip, "The release must not immediately discard a playing clip.");
                Assert.That(brake.volume, Is.GreaterThan(0f).And.LessThan(before));
                deadline = Time.realtimeSinceStartupAsDouble + 2;
                while (brake.clip && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                    Sample(0f);
                }
                Assert.IsNull(brake.clip, "The released one-shot must stop and clear its source.");

                Sample(1f);
                Assert.AreSame(clip, brake.clip, "A new braking interval must start a fresh one-shot.");
                deadline = Time.realtimeSinceStartupAsDouble + 3;
                while (brake.clip && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                    Sample(1f);
                }
                Assert.IsNull(brake.clip, "A held brake must allow the original clip to end.");
                for (int i = 0; i < 4; i++)
                {
                    yield return null;
                    Sample(1f);
                    Assert.IsNull(brake.clip, "Holding the brake after clip end must not retrigger it.");
                }

                Sample(0f); Sample(1f);
                Assert.AreSame(clip, brake.clip);
                rig.ResetPlayback();
                Assert.IsNull(brake.clip, "An explicit reset still stops immediately.");
                Assert.AreEqual(5, Count);
            }
            finally { Object.Destroy(clip); }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator AuthoredPresetRoutesAllFiveVoicesToItsOwnMixer()
        {
            var p = UnityEditor.AssetDatabase.LoadAssetAtPath<DemoAudioProfile>(
                "Assets/Kvartal/DemoAudio/Resources/Kvartal/DemoAudio/CourtyardPreview.asset");
            Assert.IsNotNull(p);
            DemoAudioRig.Install(owner, p);
            Assert.IsNotNull(p.ambienceGroup);
            Assert.AreSame(p.ambienceGroup, Lane("Ambience").outputAudioMixerGroup);
            Assert.AreSame(p.footstepsGroup, Lane("Footsteps").outputAudioMixerGroup);
            foreach (string n in new[] { "Engine", "Road", "Brake" })
                Assert.AreSame(p.vehicleGroup, Lane(n).outputAudioMixerGroup);
            yield return null;
        }
#endif

        [UnityTest]
        public IEnumerator ReplacementProfileCanBeSilentOrUseAnAssignedClip()
        {
            var rig = DemoAudioRig.Install(owner, settings);
            var alt = ScriptableObject.CreateInstance<DemoAudioProfile>();
            var supplied = AudioClip.Create("supplied", 16000, 1, 16000, false);
            try
            {
                alt.previewWhenMissing = false; alt.ambience = supplied; alt.master = .5f;
                rig.Configure(alt);
                Assert.AreSame(supplied, Lane("Ambience").clip);
                Assert.AreEqual(.5f * Mix.BedMax, Lane("Ambience").volume, .0001f);
                rig.SampleVehicle(Vector3.zero, true, 8f, 2, 1f, true, false, RoadBed.Loose);
                Assert.IsFalse(Lane("Engine").isPlaying || Lane("Road").isPlaying || Lane("Brake").isPlaying);
                Assert.AreEqual(5, Count);
            }
            finally { rig.Configure(settings); Object.Destroy(supplied); Object.Destroy(alt); }
            yield return null;
        }
    }
}
