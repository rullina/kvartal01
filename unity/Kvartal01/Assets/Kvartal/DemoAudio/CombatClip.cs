using UnityEngine;

namespace Kvartal.DemoAudio
{
    // A caller can own local 2D/3D playback without installing the global combat audio service.
    public static class CombatClip
    {
        public static AudioClip Create(CombatCue cue)
        {
            var samples = CombatSignal.Render(cue);
            var clip = AudioClip.Create(cue.ToString(), samples.Length, 1, CombatSignal.Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
