using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoAudio
{
    // Explicit, scene-owned decoration of the current service. No scene hooks or input polling.
    [DisallowMultipleComponent]
    public sealed class CombatAudio : MonoBehaviour, ISfxService
    {
        public const int Capacity = 12;
        readonly Slot[] pool = new Slot[Capacity];
        readonly AudioClip[] clips = new AudioClip[Enum.GetValues(typeof(CombatCue)).Length];
        readonly List<AudioClip> owned = new List<AudioClip>();
        GameObject emitters;
        DemoAudioRig rig;
        CombatAudioProfile profile;
        ISfxService previous = NullSfx.Instance;
        IDisposable swat;
        ulong order;
        int variation;

        public static CombatAudio Install(DemoAudioRig rig, CombatAudioProfile profile = null)
        {
            if (!rig) throw new ArgumentNullException(nameof(rig));
            if (!Application.isPlaying || !rig.isActiveAndEnabled)
                throw new InvalidOperationException("Install combat audio on the active courtyard rig in Play Mode.");
            if (!profile) profile = Resources.Load<CombatAudioProfile>(CombatAudioProfile.ResourceKey);
            if (!profile) throw new InvalidOperationException("Missing 05-E2 combat profile.");

            var audio = rig.GetComponent<CombatAudio>();
            if (Services.Sfx is CombatAudio current && current != audio)
                throw new InvalidOperationException("Uninstall the previous combat rig before changing scenes.");
            if (!audio) audio = rig.gameObject.AddComponent<CombatAudio>();
            if (ReferenceEquals(Services.Sfx, audio) && audio.profile == profile) return audio;

            audio.Uninstall();
            audio.enabled = true;
            audio.Prepare(profile);
            audio.rig = rig;
            audio.previous = Services.Sfx;
            rig.SetCombatHeadroom(true);
            rig.PlaybackReset += audio.Quiet;
            Services.Install(audio);
            return audio;
        }

        // The combined scene references 04. This assembly can also compile and run without it.
        public void BindSwat<T>(Func<T, string> cue, Func<T, Vec3> position)
        {
            if (cue == null || position == null) throw new ArgumentNullException();
            if (!ReferenceEquals(Services.Sfx, this)) throw new InvalidOperationException("Install 05-E2 first.");
            swat?.Dispose();
            swat = GameEvents.Subscribe<T>(e =>
            {
                if (ReferenceEquals(Services.Sfx, this)) Swat(cue(e), position(e));
            });
        }

        public static void Swat(string cue, Vec3 position)
        {
            switch (cue)
            {
                case "Step": Services.Sfx.PlayAt("swat_step", position); break;
                case "SprintStep": Services.Sfx.PlayAt("swat_sprint", position); break;
                case "Reply": Services.Sfx.Shot(position, "swat"); break;
            }
        }

        public void Uninstall()
        {
            swat?.Dispose();
            swat = null;
            Quiet();
            if (rig)
            {
                rig.PlaybackReset -= Quiet;
                rig.SetCombatHeadroom(false);
            }
            rig = null;
            if (ReferenceEquals(Services.Sfx, this)) Services.Install(previous);
            previous = NullSfx.Instance;
        }

        void OnDisable() => Uninstall();
        void OnDestroy()
        {
            Uninstall();
            ReleaseClips();
            if (emitters) Destroy(emitters);
        }

        void Prepare(CombatAudioProfile settings)
        {
            if (!emitters)
            {
                emitters = new GameObject("05E2 Events");
                emitters.transform.SetParent(transform, false);
                for (int i = 0; i < pool.Length; i++)
                {
                    var child = new GameObject("Combat " + i);
                    child.transform.SetParent(emitters.transform, false);
                    var source = child.AddComponent<AudioSource>();
                    source.playOnAwake = source.loop = false;
                    source.dopplerLevel = source.volume = 0;
                    source.rolloffMode = AudioRolloffMode.Linear;
                    source.minDistance = 1.5f;
                    pool[i] = new Slot { Source = source };
                }
            }
            if (profile == settings) return;
            ReleaseClips();
            var bank = new List<string>();
            var procedural = new List<string>();
            for (int i = 0; i < clips.Length; ++i)
            {
                var cue = (CombatCue)i;
                clips[i] = settings.Assigned(cue);
                if (clips[i]) continue;
                var c = CombatRecordings.Load(cue);
                if (c) bank.Add(cue.ToString());
                else
                {
                    c = Synthesize(cue);
                    if (c) procedural.Add(cue.ToString());
                }
                if (c) owned.Add(c);
                else Debug.LogWarning("KV-AUDIO 05E2 unavailable=" + cue);
                clips[i] = c;
            }
            profile = settings;
            Debug.Log("KV-AUDIO 05E2 bank=[" + string.Join(",", bank) +
                      "] procedural=[" + string.Join(",", procedural) + "]");
        }

        static AudioClip Synthesize(CombatCue cue)
        {
            AudioClip clip = null;
            try
            {
                var pcm = CombatSignal.Render(cue);
                clip = AudioClip.Create("05E2 Synth " + cue, pcm.Length, 1, CombatSignal.Rate, false);
                if (clip && clip.SetData(pcm, 0)) return clip;
            }
            catch (UnityException) { }
            if (clip) Destroy(clip);
            return null;
        }

        void ReleaseClips()
        {
            foreach (var clip in owned) if (clip) Destroy(clip);
            owned.Clear();
            Array.Clear(clips, 0, clips.Length);
            profile = null;
        }

        // Handle identity groups one event's layers and prevents stale controls touching a reused slot.
        sealed class Handle : ISoundHandle
        {
            readonly CombatAudio owner;
            float db;
            public Handle(CombatAudio owner, float db) { this.owner = owner; this.db = db; }
            public bool IsPlaying
            {
                get
                {
                    if (owner)
                        foreach (var slot in owner.pool)
                            if (slot.Control == this && slot.Source && slot.Source.isPlaying) return true;
                    return false;
                }
            }
            public float VolumeDb
            {
                get => db;
                set { db = value; if (owner) owner.Balance(); }
            }
            public void Stop()
            {
                if (!owner) return;
                foreach (var slot in owner.pool) if (slot.Control == this) slot.Stop();
                owner.Balance();
            }
        }

        sealed class Slot
        {
            public AudioSource Source;
            public Handle Control;
            public ulong Order;
            public double End;
            public Vector3 Position;
            public float Gain;
            public float Level => Control == null ? Gain : Gain * CombatMix.Level(Control.VolumeDb);

            public void Stop()
            {
                Control = null;
                Gain = 0;
                if (!Source) return;
                Source.Stop(); // Also cancels PlayDelayed, even before the first sample.
                Source.clip = null;
                Source.volume = 0;
            }
        }

        void Quiet()
        {
            foreach (var slot in pool) slot?.Stop();
            variation = 0;
        }

        void LateUpdate()
        {
            if (!rig || AudioListener.pause) return;
            bool changed = false;
            double now = AudioSettings.dspTime;
            foreach (var slot in pool)
            {
                var source = slot.Source;
                if (!source.clip) continue;
                if (now >= slot.End && !source.isPlaying) { slot.Stop(); changed = true; }
                else if (source.spatialBlend > 0) source.transform.position = slot.Position;
            }
            if (changed) Balance();
        }

        void Balance()
        {
            float sum = 0;
            foreach (var slot in pool) sum += slot.Level;
            float trim = CombatMix.Trim(sum) * Mix.Unit(profile.master);
            foreach (var slot in pool)
                if (slot.Source.clip) slot.Source.volume = slot.Level * trim;
        }

        bool Emit(CombatCue cue, Vec3 point, float db, Handle handle = null, bool sprint = false)
        {
            var clip = clips[(int)cue];
            if (!rig || !rig.isActiveAndEnabled || !clip || !point.IsFinite || !Mix.Finite(db)) return false;
            var mix = CombatMix.For(cue, sprint);
            Slot next = pool[0];
            foreach (var slot in pool)
            {
                if (!slot.Source.clip) { next = slot; break; }
                if (slot.Order < next.Order) next = slot;
            }
            next.Stop();
            next.Control = handle;
            next.Gain = mix.Gain * (handle == null ? CombatMix.Level(db) : 1f);
            next.Order = ++order;
            next.Position = UnityAxes.ToUnity(point);
            var source = next.Source;
            source.transform.position = next.Position;
            source.spatialBlend = mix.Range > 0 ? 1 : 0;
            source.maxDistance = Mathf.Max(2f, mix.Range);
            source.outputAudioMixerGroup = profile.Group(mix.Bus);
            // Vary repetitive transients without changing reload timing or consuming game RNG.
            bool vary = cue == CombatCue.Step || cue == CombatCue.Casing || mix.Bus == CombatBus.Impacts ||
                        cue == CombatCue.Pistol || cue == CombatCue.Reply;
            source.pitch = vary ? (sprint ? 1.09f : 1f) + (++variation % 3 - 1) * .024f : 1f;
            source.clip = clip;
            next.End = AudioSettings.dspTime + mix.Delay + clip.length / source.pitch;
            Balance();
            if (mix.Delay > 0) source.PlayDelayed(mix.Delay);
            else source.Play();
            return true;
        }

        public void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f)
        {
            if (kind == "pistol")
            {
                Emit(CombatCue.Pistol, position, volumeDb);
                Emit(CombatCue.Mechanism, position, volumeDb);
                Emit(CombatCue.Reflection, position, volumeDb);
            }
            else if (kind == "swat") Emit(CombatCue.Reply, position, volumeDb);
            else previous.Shot(position, kind, volumeDb);
        }

        public void Impact(Vec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f)
        {
            // Only DemoPane knows whether an intact pane actually shattered.
            if (surface == SurfaceKinds.Glass) return;
            var cue = CombatMix.Contact(surface);
            if (cue.HasValue) Emit(cue.Value, position, volumeDb);
            else previous.Impact(position, surface, volumeDb);
        }

        public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false)
        {
            var cue = CombatMix.Local(clip);
            if (loop || !cue.HasValue) return previous.Play(clip, volumeDb, loop);
            var handle = new Handle(this, volumeDb);
            return Emit(cue.Value, Vec3.Zero, volumeDb, handle) ? handle : null;
        }

        public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f)
        {
            var cue = CombatMix.Spatial(clip);
            if (!cue.HasValue) return previous.PlayAt(clip, position, volumeDb);
            var handle = new Handle(this, volumeDb);
            bool sprint = clip == "swat_sprint";
            if (!Emit(cue.Value, position, volumeDb, handle, sprint)) return null;
            if (cue == CombatCue.Step) Emit(CombatCue.Gear, position, volumeDb, handle, sprint);
            return handle;
        }

        public bool HasClip(string clip)
        {
            var cue = CombatMix.Local(clip) ?? CombatMix.Spatial(clip);
            return cue.HasValue ? clips[(int)cue.Value] != null : previous.HasClip(clip);
        }

        public void ResetScene()
        {
            if (rig) rig.ResetPlayback();
            else Quiet();
            previous.ResetScene();
        }

        // Preserve the installed service's unrelated features, including real voices and vehicles.
        public int VoiceCount => previous.VoiceCount;
        public ISoundHandle PlayUi(string clip, float volumeDb = 0) => previous.PlayUi(clip, volumeDb);
        public ISoundHandle Voice(string clip) => previous.Voice(clip);
        public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0, Vec3 offset = default) =>
            previous.Attach(clip, source, volumeDb, offset);
        public void HitConfirm(string kind = "hit") => previous.HitConfirm(kind);
        public void Hurt(float amount = 10) => previous.Hurt(amount);
        public void Explosion(Vec3 position, float power = 1) => previous.Explosion(position, power);
        public void Concussion(float strength) => previous.Concussion(strength);
        public void Whiz(Vec3 position) => previous.Whiz(position);
        public void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName = "far") =>
            previous.EchoTail(source, volumeDb, pitch, tailName);
        public ISoundHandle ScreamAt(Vec3 position, float volumeDb = 0) => previous.ScreamAt(position, volumeDb);
        public void CrowdPanic(Vec3 center, float radius = 12, float seconds = 20) =>
            previous.CrowdPanic(center, radius, seconds);
        public object Vehicle(IPositionSource body, string kind = "car") => previous.Vehicle(body, kind);
        public object Heli(IPositionSource body, string kind = "police") => previous.Heli(body, kind);
        public void SetRain(float k) => previous.SetRain(k);
        public void SetWind(float k) => previous.SetWind(k);
        public void Calm() => previous.Calm();
    }
}
