using System;
using System.IO;
using System.Security;
using System.Security.Cryptography;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Kvartal.DemoAudio.Editor")]

namespace Kvartal.DemoAudio
{
    // The same five approved originals drive build validation, Editor and Win64 playback.
    // Render once at installation. Never open a file on an event or audio callback.
    internal static class CombatRecordingBank
    {
        internal const string Folder = "Kvartal05E2";
        internal const int Rate = 44100;
        const int Window = 0, Shift = 1, Select = 2, Hood = 3, Ring = 4;
        internal static readonly (string Path, string Sha256)[] Sources =
        {
            ("audio/cars/glass.wav", "50bb3a0f6e1d8536ed6cae3e36978192259eefd1ecb9e128f740a4a6a433d543"),
            ("audio/cars/shift.wav", "207c4c1559282e4e7dec486a2dff691615199ddcbdcd992eda124a6eec092c56"),
            ("audio/cars/select.wav", "2584a23ec7d3e7826ca23ee8514cc9ba52f3e0fd4b4de04694122bbe8c7eb7d6"),
            ("audio/cars/dent.wav", "a4ae459076581a47d8b4bc2c2e4469d2d31ca6104e822ecef1582aa289a79127"),
            ("audio/sound/ricochet_metal.wav", "dfd7189965b33c8ad8b7e97c9ec0b30ee76e893ff7a32651f7695d97a83d9b4b")
        };

        internal static bool TryRender(CombatCue cue, string root, bool packaged, out float[] samples)
        {
            samples = null;
            if (string.IsNullOrEmpty(root)) return false;
            try
            {
                // A missing layer invalidates only the cues that depend on it.
                var cache = new (int Rate, float[] Pcm)[Sources.Length];
                (int Rate, float[] Pcm) Read(int index)
                {
                    if (cache[index].Pcm == null)
                    {
                        var file = Sources[index];
                        string path = Path.Combine(root, packaged ? Path.GetFileName(file.Path) : file.Path);
                        cache[index] = Decode(path, file.Sha256);
                    }
                    return cache[index];
                }

                float[] Mix(int ms) => new float[ms * Rate / 1000];
                float[] mix;
                switch (cue)
                {
                    case CombatCue.Glass:
                        mix = Mix(1380);
                        // Remove the 44 ms lead-in. Keep the debris at 0.5–1.2 s in the same voice.
                        Layer(mix, 0, Read(Window), 41, 1421, 1f, 0);
                        break;
                    case CombatCue.Metal:
                        mix = Mix(455);
                        Layer(mix, 0, Read(Hood), 36, 680, 1.44f, 185);
                        Layer(mix, 3, Read(Ring), 0, 440, 1f, 0, .65f);
                        break;
                    case CombatCue.Mechanism:
                        mix = Mix(87);
                        Layer(mix, 0, Read(Select), 188, 265, 1.55f, 740);
                        Layer(mix, 38, Read(Select), 315, 385, 1.45f, 580, .68f);
                        break;
                    case CombatCue.MagOut: mix = Mix(119); MagOut(mix, 0); break;
                    case CombatCue.MagIn:  mix = Mix(330); MagIn(mix, 0); break;
                    case CombatCue.Slide:  mix = Mix(120); Slide(mix, 0); break;
                    case CombatCue.Reload:
                        // D1 reports only the start. Do not infer slide motion. The shortest reload lasts 1.288 s.
                        mix = Mix(1280);
                        MagOut(mix, 0);
                        MagIn(mix, 950);
                        break;
                    default: return false;
                }
                float peak = 0;
                foreach (float value in mix) peak = Math.Max(peak, Math.Abs(value));
                if (peak <= 0) return false;
                for (int i = 0; i < mix.Length; i++) mix[i] *= .88f / peak;
                samples = mix;
                return true;

                void MagOut(float[] dst, int at) => Layer(dst, at, Read(Select), 30, 179, 1.26f, 250, 1.6f);
                // The donor’s third transient lands about 210 ms after insertion starts.
                void MagIn(float[] dst, int at) => Layer(dst, at, Read(Shift), 65, 514, 1.36f, 320);
                void Slide(float[] dst, int at)
                {
                    Layer(dst, at, Read(Select), 282, 405, 1.4f, 420);
                    Layer(dst, at + 72, Read(Shift), 195, 267, 1.55f, 620);
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException ||
                e is UnauthorizedAccessException || e is SecurityException || e is NotSupportedException ||
                e is ArgumentException || e is CryptographicException) { return false; }
        }

        static (int Rate, float[] Pcm) Decode(string path, string expected)
        {
            if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new InvalidDataException();
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                if (input.Length > PackagedAudio05E.MaxFileBytes ||
                    !string.Equals(BitConverter.ToString(sha.ComputeHash(input)).Replace("-", ""),
                                   expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                input.Position = 0;
                if (!PackagedAudio05E.TryDecode(input, out int rate, out float[] pcm))
                    throw new InvalidDataException();
                return (rate, pcm);
            }
        }

        // Millisecond edit points refer to the original. Resample to mono 44.1 kHz, trim the
        // donor's low body resonances and soften cuts over 0.5 ms at entry and 10 ms at exit.
        static void Layer(float[] mix, int delay, (int Rate, float[] Pcm) input, int start, int end,
                          float pitch, float highPassHz, float gain = 1f)
        {
            int offset = delay * Rate / 1000;
            double step = (double)input.Rate * pitch / Rate;
            double cursor = start * input.Rate / 1000.0;
            int count = Math.Min(mix.Length - offset, (int)((end - start) * Rate / (1000.0 * pitch)));
            float low = 0, alpha = 1f - (float)Math.Exp(-2 * Math.PI * highPassHz / Rate);
            for (int n = 0; n < count; ++n, cursor += step)
            {
                int k = (int)cursor;
                if (k + 1 >= input.Pcm.Length) break;
                float value = input.Pcm[k] + (input.Pcm[k + 1] - input.Pcm[k]) * (float)(cursor - k);
                low += alpha * (value - low);
                float fade = Math.Min(1f, Math.Min(n / 22f, (count - n - 1) / 441f));
                mix[offset + n] += (value - low) * gain * fade;
            }
        }
    }
}
