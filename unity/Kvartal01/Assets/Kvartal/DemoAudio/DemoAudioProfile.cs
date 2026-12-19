using UnityEngine;
using UnityEngine.Audio;

namespace Kvartal.DemoAudio
{
    [CreateAssetMenu(menuName = "Kvartal/Demo Audio/Profile")]
    public sealed class DemoAudioProfile : ScriptableObject
    {
        public const string PreviewResourceKey = "Kvartal/DemoAudio/CourtyardPreview";
#if UNITY_EDITOR
        public const string LocalEditorPath = "Assets/Kvartal05ELocal/CourtyardLocal.asset";
#endif

        public static DemoAudioProfile LoadCourtyard()
        {
#if UNITY_EDITOR
            // The private audition profile and its dependencies are not part of the Player.
            var local = UnityEditor.AssetDatabase.LoadAssetAtPath<DemoAudioProfile>(LocalEditorPath);
            if (local) return local;
#endif
            var preview = Resources.Load<DemoAudioProfile>(PreviewResourceKey);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            return WinPlayerAudio05E.Select(preview);
#else
            return preview;
#endif
        }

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
