using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
namespace UnityEditor {
  public class MenuItem : Attribute { public MenuItem(string s) {} }
  public enum BuildTarget { StandaloneWindows64 }
  public enum BuildTargetGroup { Standalone }
  [Flags] public enum BuildOptions { None = 0, Development = 1 }
  [Flags] public enum StaticEditorFlags { BatchingStatic = 1, OccluderStatic = 2, OccludeeStatic = 4 }
  public static class PlayerSettings {
    public static string companyName, productName; public static ColorSpace colorSpace; public static bool runInBackground, enableFrameTimingStats;
    public static int defaultScreenWidth, defaultScreenHeight; public static FullScreenMode fullScreenMode;
    public static void SetUseDefaultGraphicsAPIs(BuildTarget t, bool b) {}
    public static void SetGraphicsAPIs(BuildTarget t, GraphicsDeviceType[] a) {}
    public static void SetScriptingBackend(UnityEditor.Build.NamedBuildTarget t, ScriptingImplementation s) {}
    public static string GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget t) => "";
    public static void SetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget t, string s) {}
  }
  public enum ScriptingImplementation { Mono2x }
  public static class EditorApplication { public static void Exit(int c) {} }
  public static class EditorUtility { public static void SetDirty(UnityEngine.Object o) {} }
  public static class AssetDatabase {
    public static T LoadAssetAtPath<T>(string p) where T : UnityEngine.Object => null;
    public static void CreateAsset(UnityEngine.Object o, string p) {}
    public static void SaveAssets() {} public static void Refresh() {}
  }
  public static class GameObjectUtility { public static void SetStaticEditorFlags(GameObject g, StaticEditorFlags f) {} }
  public struct BuildPlayerOptions { public string[] scenes; public string locationPathName; public BuildTarget target; public BuildTargetGroup targetGroup; public BuildOptions options; }
  public static class BuildPipeline { public static UnityEditor.Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions o) => null; }
  public class EditorBuildSettingsScene { public bool enabled; public string path; public EditorBuildSettingsScene(string p, bool e) {} }
  public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes { get; set; } }
}
namespace UnityEditor.Build { public struct NamedBuildTarget { public static NamedBuildTarget Standalone; } }
namespace UnityEditor.Build.Reporting {
  public enum BuildResult { Succeeded, Failed }
  public class BuildSummary { public BuildResult result; public int totalErrors, totalWarnings; public ulong totalSize; }
  public class BuildReport { public BuildSummary summary; }
}
namespace UnityEditor.SceneManagement {
  public enum NewSceneSetup { EmptyScene } public enum NewSceneMode { Single }
  public static class EditorSceneManager { public static Scene NewScene(NewSceneSetup s, NewSceneMode m) => default; public static bool SaveScene(Scene s, string p) => true; }
}
