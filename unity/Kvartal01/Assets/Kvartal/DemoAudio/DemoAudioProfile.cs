using UnityEngine;
using UnityEngine.Audio;

namespace Kvartal.DemoAudio
{
    [CreateAssetMenu(menuName = "Kvartal/Demo Audio/Profile")]
    public sealed class DemoAudioProfile : ScriptableObject
    {
        [Header("Mixer returns (empty: Unity default output)")]
        public AudioMixerGroup ambienceGroup, footstepsGroup, vehicleGroup;
        [Header("Assign your imported clips; empty slots use the optional original preview tones")]
        public AudioClip ambience, hardStep, grassStep, gravelStep, engine, pavedRoad, looseRoad, brake;
        public bool previewWhenMissing = true;
        [Header("Linear trims; 1 is the built-in maximum, not +dB")]
        [Range(0f, 1f)] public float master = 1f, ambienceTrim = 1f, stepsTrim = 1f, vehicleTrim = 1f;
        [Min(.15f)] public float strideMetres = .78f;
        [Min(.1f)] public float teleportCutMetres = 3f;
    }
}
