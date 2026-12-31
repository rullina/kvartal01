using UnityEngine;

namespace Kvartal.Game.Predators
{
    // A short pair of barks or a longer rising howl. One spatial source per animal.
    public sealed class PredatorCall : MonoBehaviour
    {
        AudioSource source;
        AudioClip distant, warning;
        bool ownsDistant, ownsWarning;

        internal static PredatorCall Create(Transform root, bool wolf)
        {
            var call = root.gameObject.AddComponent<PredatorCall>();
            var audio = call.source = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 2;
            audio.maxDistance = wolf ? 25 : 17;
            audio.dopplerLevel = 0;
            call.distant = Resolve(wolf, false, out call.ownsDistant);
            call.warning = Resolve(wolf, true, out call.ownsWarning);
            return call;
        }

        static AudioClip Resolve(bool wolf, bool close, out bool generated)
        {
            string key = close ? "Animals/CanineGrowl" : wolf ? "Animals/WolfHowl" : "Animals/DogBark";
            var clip = Resources.Load<AudioClip>(key);
            generated = !clip || clip.loadState == AudioDataLoadState.Failed;
            Debug.Log($"KV-AUDIO animal={key} recorded={!generated}");
            return generated ? Build(wolf, close) : clip;
        }

        internal void Play(bool close)
        {
            if (AudioListener.pause || Time.timeScale <= 0) return;
            source.clip = close ? warning : distant;
            source.volume = close ? .62f : .45f;
            source.Play();
        }

        internal void Stop()
        {
            if (source) source.Stop();
        }

        void OnDestroy()
        {
            if (ownsDistant && distant) Destroy(distant);
            if (ownsWarning && warning) Destroy(warning);
        }

        static AudioClip Build(bool wolf, bool close)
        {
            const int rate = 22050;
            float duration = close ? (wolf ? .5f : .6f) : (wolf ? 1.45f : .72f);
            var samples = new float[(int)(duration * rate)];
            float phase = 0, hiss = 0;
            var random = new System.Random(wolf ? 901 : 207);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / samples.Length;
                float u = wolf ? t : (2 * t) % 1;
                float envelope = wolf ? Mathf.Sin(Mathf.PI * u) :
                    Mathf.Min(1, u * 22) * Mathf.Max(0, 1 - u * 1.36f);
                float pitch = wolf ? (close ? 85 + 12 * Mathf.Sin(43 * u) : 245 + 145 * envelope) :
                    (close ? 116 : 170) + 110 * Mathf.Exp(-6 * u) - 28 * u;
                hiss = .68f * hiss + .32f * (float)(2 * random.NextDouble() - 1);
                phase += 2 * Mathf.PI * pitch / rate * (1 + .09f * hiss);
                float voice = .42f * Mathf.Sin(phase) + .25f * Mathf.Sin(phase * 2)
                    + .14f * Mathf.Sin(phase * 3) + .1f * Mathf.Sin(phase * 5);
                float rough = close ? .8f : wolf ? .1f : .46f;
                samples[i] = envelope * Mathf.Clamp(voice * (1 + rough * hiss) + rough * hiss, -1, 1);
            }
            var clip = AudioClip.Create(wolf ? "Wolf" : "Dog", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
