using System;
using System.Collections.Generic;

namespace UnityEditor
{
    public static class EditorApplication
    {
        public static int ExitCode { get; private set; } = -1;
        public static void Exit(int returnValue) { ExitCode = returnValue; }
    }

    public enum BuildTarget { StandaloneWindows64, StandaloneLinux64 }

    [Flags]
    public enum BuildOptions { None = 0, Development = 1 }

    public class EditorBuildSettingsScene
    {
        public string path;
        public bool enabled;
    }

    public static class EditorBuildSettings
    {
        public static EditorBuildSettingsScene[] scenes { get; set; } = new EditorBuildSettingsScene[0];
    }

    public struct BuildPlayerOptions
    {
        public string[] scenes;
        public string locationPathName;
        public BuildTarget target;
        public BuildOptions options;
    }

    public static class BuildPipeline
    {
        /// <summary>Return a report with result Unknown without running a build.</summary>
        public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions options) => new Build.Reporting.BuildReport();
    }
}

namespace UnityEditor.Build.Reporting
{
    public enum BuildResult { Unknown, Succeeded, Failed, Cancelled }

    public class BuildSummary
    {
        public BuildResult result { get; set; } = BuildResult.Unknown;
    }

    public class BuildReport
    {
        public BuildSummary summary { get; } = new BuildSummary();
    }
}
