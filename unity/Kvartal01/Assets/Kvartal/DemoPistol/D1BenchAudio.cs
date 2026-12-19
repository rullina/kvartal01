using UnityEngine;
using Kvartal.Contracts;

namespace Kvartal.DemoPistol
{
    // Standalone range only. Deliberately abstract cues, not recordings; never replaces an installed game mix.
    public sealed class D1BenchAudio : MonoBehaviour, ISfxService
    {
        public int Shots { get; private set; }
        public int Reloads { get; private set; }
        public int Impacts { get; private set; }
        public string LastSurface { get; private set; }
        readonly AudioClip[] clips = new AudioClip[5];
        AudioSource speaker;
        void Awake()
        {
            if (Services.Sfx != NullSfx.Instance) return;
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            Services.Install((ISfxService)this);
        }

        void PlayCue(int id, float db)
        {
            if (speaker == null) return;
            if (clips[id] == null)
            {
                const int rate = 22050;
                var data = new float[rate / (id == 4 ? 5 : 10)];
                float hz = new[] { 146f, 308f, 92f, 216f, 712f }[id];
                for (int i = 0; i < data.Length; i++)
                {
                    float t = (float)i / rate, decay = Mathf.Exp(-6f * i / data.Length);
                    data[i] = .34f * decay * Mathf.Sin(2f * Mathf.PI * hz * t);
                }
                clips[id] = AudioClip.Create("D1 range cue " + id, data.Length, 1, rate, false);
                clips[id].SetData(data, 0);
            }
            speaker.PlayOneShot(clips[id], Mathf.Clamp01(Mathf.Pow(10f, db / 20f)));
        }

        void OnDestroy()
        {
            if (ReferenceEquals(Services.Sfx, this)) Services.Install((ISfxService)null);
            foreach (var clip in clips) if (clip != null) Destroy(clip);
        }

        public bool HasClip(string clip) => clip == "metal";
        public int VoiceCount => 0;
        public void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName = "far") { }
        public object Vehicle(IPositionSource body, string kind = "car") => null;
        public object Heli(IPositionSource body, string kind = "police") => null;
        public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false)
        {
            if (clip == "metal") { Reloads++; PlayCue(1, volumeDb); }
            return null;
        }
        public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f) => null;
        public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => null;
        public ISoundHandle Voice(string clip) => null;
        public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, Vec3 offset = default) => null;
        public void HitConfirm(string kind = "hit") { }
        public void Hurt(float amount = 10f) { }
        public void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f) { if (kind == "pistol") { Shots++; PlayCue(0, volumeDb); } }
        public void Explosion(Vec3 position, float power = 1f) { }
        public void Concussion(float strength) { }
        public void Impact(Vec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f)
        {
            Impacts++; LastSurface = surface;
            PlayCue(surface == SurfaceKinds.Metal ? 4 : surface == SurfaceKinds.Wood ? 3 : 2, volumeDb);
        }
        public void Whiz(Vec3 position) { }
        public ISoundHandle ScreamAt(Vec3 position, float volumeDb = 0f) => null;
        public void CrowdPanic(Vec3 center, float radius = 12f, float seconds = 20f) { }
        public void SetRain(float k) { }
        public void SetWind(float k) { }
        public void ResetScene() { }
        public void Calm() { }
    }
}
