using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UnityEngine
{
    public static class Time
    {
        public static float fixedDeltaTime { get; set; } = 0.02f;
        public static float deltaTime { get; set; } = 0.016f;
        public static float unscaledDeltaTime { get; set; } = 0.016f;
        public static float timeScale { get; set; } = 1f;
        public static int captureFramerate { get; set; }
    }

    public static class Screen
    {
        public static int width { get; private set; } = 1024;
        public static int height { get; private set; } = 576;
        public static void SetResolution(int w, int h, bool fullscreen) { width = w; height = h; }
    }

    public static class Application
    {
        public static string unityVersion => "stub";
        public static bool isFocused { get; set; } = true;
        public static int ExitCode { get; private set; } = -1;
        public static void Quit(int exitCode) { ExitCode = exitCode; }
    }

    public static class SystemInfo
    {
        public static string graphicsDeviceName => "stub";
    }

    public static class Debug
    {
        public static List<string> Log_ { get; } = new List<string>();
        public static void Log(object message) => Log_.Add("log: " + message);
        public static void LogWarning(object message) => Log_.Add("warn: " + message);
        public static void LogError(object message) => Log_.Add("error: " + message);
    }

    /// <summary>
    /// JsonUtility uses System.Text.Json to read public fields and arrays, ignoring extra keys as Unity does.
    /// Unlike Unity, ToJson also writes public properties. prettyPrint leaves the set of fields and properties unchanged.
    /// </summary>
    public static class JsonUtility
    {
        static readonly JsonSerializerOptions options = new JsonSerializerOptions
        {
            IncludeFields = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };

        public static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, options);
        public static string ToJson(object obj, bool prettyPrint = false) =>
            JsonSerializer.Serialize(obj, obj.GetType(), new JsonSerializerOptions(options) { WriteIndented = prettyPrint });
    }

    public class Texture2D : Object
    {
        public int width { get; }
        public int height { get; }
        public Texture2D(int width, int height) { this.width = width; this.height = height; }
    }

    public static class ScreenCapture
    {
        /// <summary>The stub renders nothing, so there is no frame unless the test supplies one.</summary>
        public static Func<Texture2D> Provider;
        public static Texture2D CaptureScreenshotAsTexture() => Provider?.Invoke();
    }

    public static class ImageConversion
    {
        public static byte[] EncodeToPNG(this Texture2D tex) => new byte[0];
    }

    public class WaitForFixedUpdate : YieldInstruction { }
    public class WaitForEndOfFrame : YieldInstruction { }
    public class YieldInstruction { }

    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, AfterAssembliesLoaded, BeforeSplashScreen, SubsystemRegistration }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute() { }
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType) { }
    }
}

namespace UnityEngine.Profiling
{
    public static class Profiler
    {
        public static long GetTotalAllocatedMemoryLong() => GC.GetTotalMemory(false);
    }
}

namespace Unity.Profiling
{
    public sealed class ProfilerCategory
    {
        public static readonly ProfilerCategory Render = new ProfilerCategory("Render");
        public string Name { get; }
        ProfilerCategory(string name) { Name = name; }
    }

    public struct ProfilerRecorder : IDisposable
    {
        public static ProfilerRecorder StartNew(ProfilerCategory category, string statName, int capacity = 1) => default;
        /// <summary>No counters are available. Valid is always false.</summary>
        public bool Valid => false;
        public long LastValue => 0;
        public void Dispose() { }
    }
}
