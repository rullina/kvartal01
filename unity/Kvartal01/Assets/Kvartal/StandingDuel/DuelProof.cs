using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Kvartal.Duel
{
    // Explicit, non-interactive player mode. Each JPEG packs both cameras at one model tick.
    internal static class DuelProof
    {
        const int Width = 640, Height = 360;
        public static IEnumerator Capture(DuelStage stage, string path)
        {
            Directory.CreateDirectory(path);
            Trial.CompareJab(Path.Combine(path, "compare.csv"));
            string frames = Path.Combine(path, "frames");
            Directory.CreateDirectory(frames);
            var end = new WaitForEndOfFrame();
            var watch = new Trial(Drill.Round);
            var bout = new Bout(null, watch.Distance, watch.Seed);
            var samples = new double[250];
            double previous = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            for (int i = -50; i < samples.Length; i++)
            {
                for (int j = 0; j < 4; j++) watch.Play(bout);
                stage.Present(bout, 94, 0);
                yield return end;
                double time = Time.realtimeSinceStartupAsDouble;
                if (i >= 0) samples[i] = (time - previous) * 1000;
                previous = time;
            }
            Array.Sort(samples);
            string bench = FormattableString.Invariant($"Unity {Application.unityVersion}, {SystemInfo.processorType}, {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}, single camera, 4 ticks/frame, n=250, p50={samples[124]:F2} p95={samples[237]:F2} p99={samples[247]:F2} ms");
            Debug.Log("KV-DUEL " + bench);

            var image = stage.Own(new Texture2D(Width * 2, Height, TextureFormat.RGB24, false));
            RenderTexture Target(Camera camera)
            {
                var texture = stage.Own(new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32));
                camera.targetTexture = texture;
                camera.aspect = Width / (float)Height;
                camera.enabled = true;
                return texture;
            }
            var eyes = Target(stage.Eyes);
            var side = Target(stage.Side);
            var area = new Rect(0, 0, Width, Height);
            int count = 0, contacts = 0, falls = 0;
            using (var audio = new BinaryWriter(File.Create(Path.Combine(path, "mix.s16le"))))
            using (var log = new DuelLog(Path.Combine(path, "duel.csv")))
            using (var index = new StreamWriter(Path.Combine(path, "frames.csv")))
            {
                index.WriteLine("trial,first,count,ticks");
                foreach (var trial in Trial.All())
                {
                    bout.Reset(trial.Distance, trial.Seed);
                    if (!bout.Player.Free || !bout.Rival.Free || bout.Stopped || bout.Tick != 0)
                        throw new InvalidOperationException("Duel reset");
                    log.Begin(bout, trial.Name, trial.Seed);
                    float impulse = 0;
                    var mix = new float[((trial.Duration + 3) / 4) * (DuelFeedback.Rate / 25)];
                    void React(Notice e)
                    {
                        if (e.Cue == Cue.Fall) falls++;
                        if (e.Cue != Cue.Contact) return;
                        contacts++;
                        var contact = new DuelFeedback(e);
                        impulse = contact.Angle;
                        var signal = DuelFeedback.Samples(contact.Sound);
                        int at = (int)(e.Time * DuelFeedback.Rate);
                        for (int j = 0; j < signal.Length && at + j < mix.Length; j++)
                            mix[at + j] += signal[j] * contact.Volume;
                    }
                    bout.Event += React;
                    int first = count;
                    while (bout.Tick < trial.Duration)
                    {
                        stage.Present(bout, 94, impulse);
                        yield return end;
                        var old = RenderTexture.active;
                        RenderTexture.active = eyes;
                        image.ReadPixels(area, 0, 0, false);
                        RenderTexture.active = side;
                        image.ReadPixels(area, Width, 0, false);
                        RenderTexture.active = old;
                        File.WriteAllBytes(Path.Combine(frames, $"{count++:D5}.jpg"), image.EncodeToJPG(89));
                        for (int j = 0; j < 4 && bout.Tick < trial.Duration; ++j)
                        {
                            impulse *= .84f;
                            trial.Play(bout, log.Record);
                        }
                    }
                    bout.Event -= React;
                    foreach (float sample in mix)
                        audio.Write((short)(Mathf.Clamp(sample, -1, 1) * 32767));
                    index.WriteLine($"{trial.Name},{first},{count - first},{trial.Duration}");
                    Debug.Log($"KV-DUEL {trial.Name} frames={count - first} hp={bout.Player.Health:F2}/{bout.Rival.Health:F2}");
                }
            }
            bool valid = contacts > 30 && falls >= 2;
            string summary = $"KV-DUEL {(valid ? "PASS" : "FAIL")} frames={count} contacts={contacts} falls={falls}\n{bench}\n";
            Debug.Log(summary);
            File.WriteAllText(Path.Combine(path, "result.txt"), summary);
            Application.Quit(valid ? 0 : 1);
        }
    }
}
