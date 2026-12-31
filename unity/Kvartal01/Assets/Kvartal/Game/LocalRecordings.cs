using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.Game
{
    // One manifest for local packaging and the native photo check. Ordinary builds need no private inputs.
    public static class LocalRecordings
    {
        public static IReadOnlyList<string> Keys { get; } = System.Array.AsReadOnly(new[]
        {
            "Animals/DogBark", "Animals/CanineGrowl", "Animals/WolfHowl",
            "Archery/Crossbow_LaunchArrow 01", "Archery/Crossbow_StringPull 01",
            "Archery/STP_WoodenBow_Shoot1", "Archery/STP_WoodenBow_StringPull",
            "Archery/ArrowPenetration_Wood 01", "Archery/ArrowPenetration_Wood 02"
        });

        public static bool Valid(string key, AudioClip clip) =>
            clip && clip.samples > 0 && clip.loadState != AudioDataLoadState.Failed &&
            clip.channels == (key.StartsWith("Animals/", System.StringComparison.Ordinal) ? 1 : 2);
    }
}
