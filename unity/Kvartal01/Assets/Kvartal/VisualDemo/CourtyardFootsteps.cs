using Kvartal.SoundDsp;
using UnityEngine;

namespace Kvartal.VisualDemo
{
    // Existing CC0 gravel samples temporarily stand in for the hard pavers. No global audio service.
    internal sealed class CourtyardFootsteps
    {
        const float Stride = 1.42f;
        const float MinTravel = .002f;
        readonly AudioClip[] clips = new AudioClip[4];
        readonly AudioSource output;
        readonly FootstepsMix mix = new FootstepsMix();
        readonly GodotRandom random = new GodotRandom(unchecked((ulong)System.Environment.TickCount));
        AudioListener ownListener;
        float distance;

        internal bool Ready => output && clips[0] && clips[1] && clips[2] && clips[3];
        internal bool Playing => output && output.isPlaying;
        internal int Count { get; private set; }
        internal string LastClip { get; private set; }

        internal CourtyardFootsteps(GameObject walker)
        {
            for (int i = 0; i < clips.Length; i++)
                clips[i] = Resources.Load<AudioClip>("CourtyardFootsteps/step_gravel" + i);
            if (!clips[0] || !clips[1] || !clips[2] || !clips[3])
                Debug.LogWarning("KV-COURTYARD-AUDIO: нет банка шагов; в Unity выполните Kvartal → Visual Demo → Подготовить шаги (CC0) или пересоберите Courtyard Win64.");
            output = walker.AddComponent<AudioSource>();
            output.playOnAwake = false;
            output.spatialBlend = 0f;
        }

        internal void Begin()
        {
            if (!Ready) return;
            foreach (var listener in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (listener.isActiveAndEnabled) return;
            if (!ownListener) ownListener = output.gameObject.AddComponent<AudioListener>();
            else ownListener.enabled = true;
        }

        internal void Advance(Vector3 displacement, bool grounded, bool walking)
        {
            if (!grounded)
            {
                distance = 0f;
                return;
            }
            if (!walking || !Ready) return;

            float travelled = new Vector2(displacement.x, displacement.z).magnitude;
            if (travelled < MinTravel) return;
            distance += travelled;
            if (distance < Stride) return;
            distance -= Stride;

            string key = mix.Clip("gravel", random);
            int index = key[key.Length - 1] - '0';
            output.PlayOneShot(clips[index], Mathf.Pow(10f, (float)FootstepsMix.VolumeDb(false, 0, 0) / 20f));
            LastClip = key;
            Count++;
        }

        internal void Reset()
        {
            distance = 0f;
            if (output) output.Stop();
        }

        internal void End()
        {
            Reset();
            if (ownListener) ownListener.enabled = false;
        }
    }
}
