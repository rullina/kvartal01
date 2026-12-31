#if UNITY_5_3_OR_NEWER || KVARTAL_REPLAY_TESTS
using System;
using System.IO;
using UnityEngine;

namespace Kvartal.Contracts
{
    // Only a dedicated replay process has a virtual keyboard, mouse and pointer lock.
    // Cache once, before the first scene. A valid play run creates its own save file.
    public static class ReplayWindow
    {
#if KVARTAL_GAME && UNITY_STANDALONE_WIN && ENABLE_INPUT_SYSTEM && !UNITY_EDITOR
        public static readonly bool Virtual = ValidRequest(Environment.GetCommandLineArgs(),
            Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR"));
#else
        public static readonly bool Virtual = false;
#endif

        public static bool Focused => Virtual || Application.isFocused;

        public static bool ValidRequest(string[] args, string profile)
        {
            const string flag = "-kvGameReplay";
            int index = args == null ? -1 : Array.IndexOf(args, flag);
            if (index < 0 || index + 1 >= args.Length || index != Array.LastIndexOf(args, flag)) return false;
            string mode = args[index + 1];
            if (mode != "play" && mode != "resume") return false;
            foreach (var arg in args)
                if (arg == "-nivaCheck" || arg == "-kvYarikCheck" || arg == "-kvBench" ||
                    arg == "-kvTavda" || arg == "-kvTavdaReplay" || arg == "-kvCombatProof" ||
                    arg == "-kvVehicleProof" || arg == "-kvWildlifeProof") return false;
            return !string.IsNullOrEmpty(profile) && Path.IsPathFullyQualified(profile) &&
                Directory.Exists(profile) && Guid.TryParseExact(Path.GetFileName(profile), "N", out _) &&
                File.Exists(Path.Combine(profile, "courtyard.mission")) == (mode == "resume") &&
                !File.Exists(Path.Combine(profile, "courtyard.mission.bak"));
        }
    }
}
#endif
