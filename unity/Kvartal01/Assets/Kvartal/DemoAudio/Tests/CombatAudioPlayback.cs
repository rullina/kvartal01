using System.Collections;
using System.Linq;
using Kvartal.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoAudio.Tests
{
    public sealed class CombatAudioPlayback
    {
        // Run in a quiet scene with stereo output. Sampled Unity output is not a hardware capture.
        [UnityTest]
        public IEnumerator StereoReplyDirectionDistanceAndCombinedOutput()
        {
            if (AudioSettings.GetConfiguration().speakerMode != AudioSpeakerMode.Stereo ||
                Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(a => a.isPlaying))
                Assert.Ignore("Requires stereo and no unrelated playing sources.");

            var previous = Services.Sfx;
            var owner = new GameObject("05-E2 stereo test");
            var listener = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
                .FirstOrDefault(l => l.isActiveAndEnabled);
            if (!listener) listener = owner.AddComponent<AudioListener>();
            var quiet = ScriptableObject.CreateInstance<DemoAudioProfile>();
            quiet.previewWhenMissing = false;
            var profile = Object.Instantiate(Resources.Load<CombatAudioProfile>(CombatAudioProfile.ResourceKey));
            var probe = AudioClip.Create("05-E2 mono probe", 32000, 1, 16000, false);
            try
            {
                var waveform = new float[probe.samples];
                for (int i = 0; i < waveform.Length; i++)
                    waveform[i] = .25f * Mathf.Sin(2f * Mathf.PI * 440f * i / probe.frequency);
                Assert.IsTrue(probe.SetData(waveform, 0));
                profile.reply = probe;
                profile.playerHit = probe;
                profile.vehicleDamage = probe;
                Services.Install(NullSfx.Instance);
                var rig = DemoAudioRig.Install(owner, quiet);
                var audio = CombatAudio.Install(rig, profile);
                var samples = new float[1024];
                float Peak(int channel)
                {
                    AudioListener.GetOutputData(samples, channel);
                    float peak = 0;
                    foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                    return peak;
                }

                var ear = listener.transform;
                float near = 0;
                foreach (float x in new[] { -2f, 2f, 52f })
                {
                    Services.Sfx.Shot(UnityAxes.ToCore(ear.position + ear.right * x), "swat");
                    var source = owner.GetComponentsInChildren<AudioSource>().Single(a => a.clip == probe);
                    yield return new WaitForSecondsRealtime(.25f);
                    Assert.Greater(source.timeSamples, 0, "Enable audio output for the playback suite.");
                    float l = Peak(0), r = Peak(1);
                    Assert.Greater(x < 0 ? l : r, x < 0 ? r : l, $"Stereo balance at X={x}");
                    if (x == 2f) near = r;
                    if (x == 52f) Assert.Less(r, near * .5f, "Linear attenuation at 52 of 70 metres.");
                    Services.Sfx.ResetScene();
                }

                foreach (float side in new[] { -1f, 1f })
                {
                    audio.PlayerHit(30, UnityAxes.ToCore(ear.right * side), ear.right, false);
                    yield return new WaitForSecondsRealtime(.25f);
                    Assert.Greater(Peak(side < 0 ? 0 : 1), Peak(side < 0 ? 1 : 0), "Local hit pan");
                    audio.ResetScene();

                    audio.PlayAt("vehicle_damage", UnityAxes.ToCore(ear.position + ear.right * side * 3));
                    yield return new WaitForSecondsRealtime(.25f);
                    Assert.Greater(Peak(side < 0 ? 0 : 1), Peak(side < 0 ? 1 : 0), "Spatial chassis impact");
                    audio.ResetScene();
                }

                audio.Uninstall();
                rig.Configure(Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey));
                CombatAudio.Install(rig);
                var point = UnityAxes.ToCore(ear.position);
                rig.SampleVehicle(ear.position, true, 13, 2, 0f, true, false, RoadBed.Paved);
                Services.Sfx.Shot(point, "pistol");
                Services.Sfx.Impact(point, "metal");
                Services.Sfx.PlayAt("glass_break", point, -6);
                audio.PlayerHit(30, Vec3.Right, ear.right, false);
                audio.PlayAt("vehicle_damage", point);
                float sampledPeak = 0;
                var until = Time.realtimeSinceStartupAsDouble + .6;
                do
                {
                    yield return null;
                    sampledPeak = Mathf.Max(sampledPeak, Mathf.Max(Peak(0), Peak(1)));
                } while (Time.realtimeSinceStartupAsDouble < until);
                Debug.Log($"KV-AUDIO 05E2_PLAYMODE stereo sampledPeak={sampledPeak:F5}");
                Assert.That(sampledPeak, Is.GreaterThan(0f).And.LessThan(1f));
            }
            finally
            {
                owner.SetActive(false);
                Services.Install(previous);
                Object.Destroy(owner);
                Object.Destroy(profile);
                Object.Destroy(probe);
                Object.Destroy(quiet);
            }
        }
    }
}
