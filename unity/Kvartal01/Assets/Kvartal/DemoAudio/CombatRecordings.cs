using UnityEngine;

namespace Kvartal.DemoAudio
{
    internal static class CombatRecordings
    {
        static readonly CombatCue[] BankCues =
        {
            CombatCue.Mechanism, CombatCue.Reload, CombatCue.MagOut, CombatCue.MagIn,
            CombatCue.Slide, CombatCue.Metal, CombatCue.Glass
        };

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Smoke only. Exercise the real Player bank without installing an Sfx service or playing cues.
        internal static void Probe()
        {
            var loaded = new System.Collections.Generic.List<string>();
            foreach (var cue in BankCues)
            {
                var clip = Load(cue);
                if (!clip) continue;
                loaded.Add(cue.ToString());
                Object.Destroy(clip);
            }
            Debug.Log("KV-AUDIO 05E2_WIN64_PROBE bank=[" + string.Join(",", loaded) + "]");
        }
#endif

        // A successful result belongs to the installing service. Returning null selects synthesis.
        internal static AudioClip Load(CombatCue cue)
        {
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
            if (System.Array.IndexOf(BankCues, cue) < 0) return null;
            AudioClip clip = null;
            try
            {
#if UNITY_EDITOR
                string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", ".."));
                const bool packaged = false;
#else
                if (System.IntPtr.Size != 8 || Application.platform != RuntimePlatform.WindowsPlayer) return null;
                string root = PackagedAudio05E.LocalFolder(CombatRecordingBank.Folder, out _);
                const bool packaged = true;
#endif
                if (!CombatRecordingBank.TryRender(cue, root, packaged, out var samples)) return null;
                clip = AudioClip.Create("05E2 Bank " + cue, samples.Length, 1, CombatRecordingBank.Rate, false);
                if (clip && clip.SetData(samples, 0))
                {
                    clip.hideFlags = HideFlags.DontSave;
                    return clip;
                }
            }
            catch (System.Exception e) when (e is UnityException || e is System.ArgumentException ||
                e is System.IO.IOException || e is System.Security.SecurityException) { }
            if (clip)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) Object.DestroyImmediate(clip);
                else
#endif
                Object.Destroy(clip);
            }
#endif
            return null;
        }
    }
}
