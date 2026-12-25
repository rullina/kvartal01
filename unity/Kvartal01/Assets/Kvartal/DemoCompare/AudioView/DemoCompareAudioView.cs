using System;
using UnityEngine;

namespace Kvartal.DemoCompare.AudioView
{
    [DisallowMultipleComponent]
    public sealed class DemoCompareAudioView : MonoBehaviour, IDemoAudioOutput
    {
        // One output profile for every backend. The host configures the component once.
        [SerializeField, Range(1, 16)] private int voices = 4;
        [SerializeField, Range(0, 1)] private float master = 0.65f;
        [SerializeField, Range(0, 1)] private float action = 0.75f;
        [SerializeField, Range(0, 1)] private float contact = 0.85f;
        private AudioEventRouter router;
        private readonly AudioClip[] clips = new AudioClip[4];
        private AudioSource[] sources;
        private double[] busyUntil;
        private GameObject pool;

        public AudioEventCounts Counts => router == null ? default : router.Counts;
        public int VoiceLimit => sources == null ? Mathf.Clamp(voices, 1, 16) : sources.Length;

        public ulong BeginSession()
        {
            if (!isActiveAndEnabled) throw new InvalidOperationException("Enable the DemoCompare audio view before starting.");
            if (sources == null) Prepare();
            return Router.BeginSession();
        }

        // Call on the Unity main thread, once per confirmed result (never on input).
        public AudioDecision Submit(ulong session, ulong eventId, AudioCueKind kind, string material = null) =>
            Router.Submit(session, eventId, kind, material);

        public void SetPaused(bool value) => Router.SetPaused(value);
        public void EndSession() => router?.EndSession();

        private AudioEventRouter Router => router ?? (router = new AudioEventRouter(this));

        private void Prepare()
        {
            pool = new GameObject("DemoCompare audio voices");
            pool.transform.SetParent(transform, false);
            sources = new AudioSource[Mathf.Clamp(voices, 1, 16)];
            busyUntil = new double[sources.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource source = pool.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0; // apples-to-apples mix despite different native body positions
                sources[i] = source;
            }
            for (int i = 0; i < clips.Length; i++)
            {
                var tone = (AudioTone)i;
                float[] pcm = DemoCueSignal.Render(tone);
                AudioClip clip = AudioClip.Create("D2 " + tone, pcm.Length, 1, DemoCueSignal.SampleRate, false);
                if (clip != null && clip.SetData(pcm, 0)) clips[i] = clip;
                else if (clip != null) Destroy(clip);
            }
        }

        AudioDecision IDemoAudioOutput.TryIssue(AudioTone tone)
        {
            if (!isActiveAndEnabled || pool == null || sources == null || AudioListener.pause)
                return AudioDecision.Unavailable;
            var clip = clips[(int)tone];
            // A specific cue can be unavailable without breaking the session. Only contact
            // cues may fall back to neutral contact; never substitute contact for action.
            if (clip == null && tone != AudioTone.Action) clip = clips[(int)AudioTone.ContactDefault];
            if (clip == null) return AudioDecision.Unavailable;
            double now = AudioSettings.dspTime;
            for (int i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (source == null || !source.isActiveAndEnabled) continue;
                if (busyUntil[i] > now || source.isPlaying) continue;
                source.clip = clip;
                source.volume = Mathf.Clamp01(master) * Mathf.Clamp01(tone == AudioTone.Action ? action : contact);
                source.Play();
                busyUntil[i] = now + (double)clip.samples / clip.frequency;
                return AudioDecision.Issued;
            }
            return AudioDecision.Busy;
        }

        void IDemoAudioOutput.StopVoices()
        {
            if (sources == null) return;
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] != null) sources[i].Stop();
                busyUntil[i] = 0;
            }
        }

        private void OnDisable() => EndSession();
        private void OnDestroy()
        {
            if (pool != null) Destroy(pool);
            foreach (var clip in clips) if (clip != null) Destroy(clip);
        }
    }
}
