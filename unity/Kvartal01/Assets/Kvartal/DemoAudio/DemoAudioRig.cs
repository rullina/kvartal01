using UnityEngine;
using UnityEngine.Audio;

namespace Kvartal.DemoAudio
{
    [DisallowMultipleComponent]
    public sealed class DemoAudioRig : MonoBehaviour
    {
        [SerializeField] DemoAudioProfile profile;
        readonly StepClock gait = new StepClock();
        readonly AudioClip[] generated = new AudioClip[8];
        AudioSource bed, feet, motor, tyres, pads;
        GameObject emitters;
        bool cabin, brakeHeld;
        float sceneTrim = 1f;
        internal event System.Action PlaybackReset;
        const float BrakeAttackSeconds = .045f, BrakeReleaseSeconds = .09f;

        // Install on one stable scene-owned object. Never registers a process-global service.
        public static DemoAudioRig Install(GameObject owner, DemoAudioProfile settings)
        {
            if (!owner) throw new System.ArgumentNullException(nameof(owner));
            if (!settings) throw new System.ArgumentNullException(nameof(settings));
            var rig = owner.GetComponent<DemoAudioRig>();
            if (!rig) rig = owner.AddComponent<DemoAudioRig>();
            rig.Configure(settings);
            return rig;
        }

        public void Configure(DemoAudioProfile settings)
        {
            if (!settings) throw new System.ArgumentNullException(nameof(settings));
            bool changed = profile != settings;
            profile = settings;
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            if (changed) Quiet();
            Begin();
        }

        void OnEnable() { if (Application.isPlaying && profile) Begin(); }
        void OnDisable() { Quiet(); }
        void OnDestroy()
        {
            Quiet();
            if (emitters) Destroy(emitters);
            foreach (var clip in generated) if (clip) Destroy(clip);
        }

        void Begin()
        {
            if (!emitters)
            {
                emitters = new GameObject("05E Emitters");
                emitters.transform.SetParent(transform, false);
                bed = Make("Ambience", 0f);
                feet = Make("Footsteps", 1f);
                motor = Make("Engine", 1f);
                tyres = Make("Road", 1f);
                pads = Make("Brake", 1f);
            }
            bed.outputAudioMixerGroup = profile.ambienceGroup;
            feet.outputAudioMixerGroup = profile.footstepsGroup;
            motor.outputAudioMixerGroup = tyres.outputAudioMixerGroup = pads.outputAudioMixerGroup = profile.vehicleGroup;
            if (profile.previewWhenMissing)
            {
                // Prime only missing slots at setup, never synthesize PCM in a movement callback.
                for (int i = 0; i < generated.Length; ++i) Clip((Voice)i);
            }
            PlayLoop(bed, Clip(Voice.Ambience), BedGain(), 1f);
        }

        AudioSource Make(string label, float blend)
        {
            var child = new GameObject(label);
            child.transform.SetParent(emitters.transform, false);
            var a = child.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = blend; a.dopplerLevel = 0;
            a.minDistance = 1.2f; a.maxDistance = 28f; a.rolloffMode = AudioRolloffMode.Linear;
            a.volume = 0; return a;
        }

        AudioClip Clip(Voice voice)
        {
            AudioClip c;
            switch (voice)
            {
                case Voice.Ambience: c = profile.ambience; break;
                case Voice.HardStep: c = profile.hardStep; break;
                case Voice.GrassStep: c = profile.grassStep; break;
                case Voice.GravelStep: c = profile.gravelStep; break;
                case Voice.Engine: c = profile.engine; break;
                case Voice.Paved: c = profile.pavedRoad; break;
                case Voice.Loose: c = profile.looseRoad; break;
                default: c = profile.brake; break;
            }
            if (c || !profile.previewWhenMissing) return c;
            int i = (int)voice;
            if (!generated[i])
            {
                float[] samples = PreviewSignal.Render(voice);
                c = AudioClip.Create("05E Preview " + voice, samples.Length, 1, PreviewSignal.Rate, false);
                c.SetData(samples, 0); generated[i] = c;
            }
            return generated[i];
        }

        // Change headroom without restarting a loop, replaying a step or editing a shared asset.
        internal void SetCombatHeadroom(bool reserved)
        {
            float trim = reserved ? CombatMix.CourtyardTrim : 1f;
            if (sceneTrim == trim) return;
            float ratio = trim / sceneTrim;
            sceneTrim = trim;
            if (bed) bed.volume *= ratio;
            if (feet) feet.volume *= ratio;
            if (motor) motor.volume *= ratio;
            if (tyres) tyres.volume *= ratio;
            if (pads) pads.volume *= ratio;
        }

        float Gain(float trim) => Mix.Unit(trim) * Mix.Unit(profile.master) * sceneTrim;
        float BedGain() => Mix.BedMax * Gain(profile.ambienceTrim) * (cabin ? .55f : 1f);

        static void StopVoice(AudioSource a)
        {
            if (!a) return;
            a.Stop(); a.clip = null; a.volume = 0;
        }
        static void PlayLoop(AudioSource a, AudioClip c, float vol, float pitch)
        {
            if (!c || vol <= 0f) { if (a.clip) StopVoice(a); return; }
            a.volume = vol; a.pitch = pitch;
            if (a.clip == c && a.loop) return; // Repeated samples do not restart; paused listener stays paused.
            a.Stop(); a.clip = c; a.loop = true; a.Play();
        }

        static bool Valid(Vector3 p) => Mix.Finite(p.x) && Mix.Finite(p.y) && Mix.Finite(p.z);
        bool Active => isActiveAndEnabled && emitters && profile;
        public void SampleWalker(Vector3 sole, bool grounded, bool seated, Footing surface)
        {
            if (!Active) return;
            feet.volume = Mix.StepMax * Gain(profile.stepsTrim);
            if (!Valid(sole) || !grounded || seated) { gait.Reset(); StopVoice(feet); return; }
            if (gait.Advance(sole.x, sole.z, true, false, profile.strideMetres, profile.teleportCutMetres))
            {
                feet.transform.position = sole;
                var v = surface == Footing.Grass ? Voice.GrassStep : surface == Footing.Gravel ? Voice.GravelStep : Voice.HardStep;
                // One exclusive voice: the next onset cannot push the peak up by stacking identical clips.
                feet.Stop(); feet.clip = Clip(v); feet.loop = false; feet.pitch = 1f;
                if (feet.clip && feet.volume > 0) feet.Play();
            }
        }

        public void SampleVehicle(Vector3 axle, bool driver, float metresPerSecond, int gear,
                                  float brake01, bool wheelContact, bool listenerInCabin, RoadBed road) =>
            SampleVehicle(axle, driver, metresPerSecond, gear, brake01, wheelContact, listenerInCabin, road, null);

        public void SampleVehicle(Vector3 axle, bool driver, float metresPerSecond, int gear,
                                  float brake01, bool wheelContact, bool listenerInCabin, RoadBed road,
                                  float? engineRpm)
        {
            if (!Active) return;
            bool validAxle = Valid(axle);
            driver &= validAxle;
            cabin = driver && listenerInCabin;
            PlayLoop(bed, Clip(Voice.Ambience), BedGain(), 1f);
            var m = Mix.Vehicle(driver, metresPerSecond, gear, brake01, wheelContact, cabin, engineRpm);
            if (validAxle) motor.transform.position = tyres.transform.position = axle;
            motor.spatialBlend = tyres.spatialBlend = m.Blend;
            // A release tail stays at the last car position when the driver leaves.
            if (driver)
            {
                pads.transform.position = axle;
                pads.spatialBlend = m.Blend;
            }
            float trim = Gain(profile.vehicleTrim);
            PlayLoop(motor, m.Motor > 0 ? Clip(Voice.Engine) : null, m.Motor * trim, m.MotorPitch);
            PlayLoop(tyres, m.Road > 0 ? Clip(road == RoadBed.Loose ? Voice.Loose : Voice.Paved) : null, m.Road * trim, m.RoadPitch);
            SampleBrake(m.Brake * trim);
        }

        void SampleBrake(float target)
        {
            if (AudioListener.pause) return;
            bool requested = target > 0f;
            bool rising = requested && !brakeHeld;
            brakeHeld = requested;
            if (rising && !pads.isPlaying)
            {
                StopVoice(pads);
                var clip = Clip(Voice.Brake);
                if (!clip) return;
                // One event per braking interval: never wrap a recorded squeal.
                pads.clip = clip; pads.loop = false; pads.pitch = 1f;
                pads.Play(); // Starts at zero gain; attack begins on the next sample frame.
                return;
            }
            if (!pads.clip) return;
            if (!pads.isPlaying) { StopVoice(pads); return; }

            float ramp = target > pads.volume ? BrakeAttackSeconds : BrakeReleaseSeconds;
            float delta = Mathf.Min(.025f, Time.unscaledDeltaTime);
            float volume = Mathf.MoveTowards(pads.volume, target, Mix.BrakeMax * delta / ramp);
            var activeClip = pads.clip;
            float remaining = (float)(activeClip.samples - pads.timeSamples) / activeClip.frequency;
            pads.volume = Mathf.Min(volume, Mix.BrakeMax * Mathf.Clamp01(remaining / BrakeReleaseSeconds));
            if (!requested && pads.volume <= 0f) StopVoice(pads);
        }

        void Quiet()
        {
            PlaybackReset?.Invoke();
            gait.Reset(); cabin = brakeHeld = false;
            StopVoice(bed); StopVoice(feet); StopVoice(motor); StopVoice(tyres); StopVoice(pads);
        }

        // For scene reset or teleport. No clone, mixer change, listener creation, or static state.
        public void ResetPlayback()
        {
            Quiet();
            if (Application.isPlaying && isActiveAndEnabled && profile) Begin();
        }
    }
}
