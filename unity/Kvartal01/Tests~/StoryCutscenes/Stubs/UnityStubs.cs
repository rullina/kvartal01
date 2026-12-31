// Stub only the UnityEngine, UnityEngine.UI and UnityEngine.InputSystem members
// used by the U-80 / U-13 adapter (cutscenes, subtitles, choice).
// These are NOT real UnityEngine types. Signatures come from Unity 6 / uGUI 2.0 / Input System 1.x docs
// and remain unverified in the Unity editor.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HeaderAttribute : Attribute
    {
        public readonly string header;
        public HeaderAttribute(string header) { this.header = header; }
    }

    public sealed class DefaultExecutionOrder : Attribute
    {
        public readonly int order;
        public DefaultExecutionOrder(int order) => this.order = order;
    }

    public static class Application
    {
        public static bool isFocused = true;
        public static string persistentDataPath = "";
    }

    public static class AudioListener { public static bool pause; }
    public static class Debug
    {
        public static readonly List<string> Messages = new List<string>();
        public static void Log(string message) => Messages.Add(message);
        public static void LogWarning(string message) { }
    }
    public enum EventType { Repaint, Layout }
    public class Event
    {
        public static Event current = new Event();
        public EventType type;
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x+b.x, a.y+b.y, a.z+b.z);
        public override string ToString() => $"({x}, {y}, {z})";
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public static Quaternion identity => new Quaternion { w = 1f };
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1f, 1f, 1f, 1f);
        public static Color black => new Color(0f, 0f, 0f, 1f);
    }

    public static class Mathf
    {
        public static float Pow(float f, float p) => (float)Math.Pow(f, p);
        public static float Clamp01(float value) => value < 0f ? 0f : (value > 1f ? 1f : value);
    }

    public static class Time
    {
        public static int frameCount;
        public static float captureDeltaTime;
        public static float unscaledDeltaTime = 1f / 60f;
        public static float deltaTime = 1f / 60f;
        public static float fixedDeltaTime = 1f / 60f;
        public static float timeScale = 1f;
    }

    public static class Screen
    {
        public static int width = 1280;
        public static int height = 900;
    }

    public class Object { }

    public class GameObject : Object
    {
        public T AddComponent<T>() where T : Component, new() => new T();
        public bool activeSelf { get; private set; } = true;
        public void SetActive(bool value) => activeSelf = value;
    }

    public class Component : Object
    {
        public GameObject gameObject { get; } = new GameObject();
        public Transform transform { get; } = new Transform();
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled => enabled && gameObject.activeSelf;
    }

    public class MonoBehaviour : Behaviour { }

    public class Transform : Object
    {
        public GameObject gameObject { get; } = new GameObject();
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public Vector3 LastLookAtTarget { get; private set; }
        public bool HasLookedAt { get; private set; }

        public void LookAt(Vector3 worldPosition)
        {
            LastLookAtTarget = worldPosition;
            HasLookedAt = true;
        }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchoredPosition;
        public Vector2 sizeDelta;
    }

    public class Camera : Behaviour
    {
        public static Camera main;
        public Vector3 WorldToScreenPoint(Vector3 point) => point;
        public float nearClipPlane = 0.05f;
        public float farClipPlane = 500f;
        public float fieldOfView = 60f;
    }

    public class AudioClip : Object
    {
        public string name;
        public float length;
    }

    public class AudioSource : Behaviour
    {
        public AudioClip clip;
        public float volume = 1f;
        public float spatialBlend;
        public bool loop;
        public bool isPlaying { get; private set; }
        public int PlayCount { get; private set; }
        public int StopCount { get; private set; }

        public void Play()
        {
            isPlaying = true;
            PlayCount++;
        }

        public void Stop()
        {
            isPlaying = false;
            StopCount++;
        }
    }
}

namespace UnityEngine.Events
{
    public class UnityEvent<T>
    {
        readonly List<Action<T>> _listeners = new List<Action<T>>();
        public void AddListener(Action<T> call) { if (!_listeners.Contains(call)) _listeners.Add(call); }
        public void RemoveListener(Action<T> call) => _listeners.Remove(call);
        public void Invoke(T arg) { foreach (var l in _listeners.ToArray()) l(arg); }
    }
}

namespace UnityEngine.UI
{
    using UnityEngine.Events;

    public class Text : Behaviour
    {
        public string text = "";
        public int fontSize;
        public Color color = Color.white;
    }

    public class Image : Behaviour
    {
        public float fillAmount;
        public Color color = Color.white;
    }

    public class Toggle : Behaviour
    {
        bool _isOn;
        public readonly UnityEvent<bool> onValueChanged = new UnityEvent<bool>();

        public bool isOn
        {
            get => _isOn;
            set
            {
                if (_isOn == value) return;
                _isOn = value;
                onValueChanged.Invoke(_isOn);
            }
        }
    }
}

namespace UnityEngine.InputSystem
{
    public enum Key
    {
        None = 0,
        Space = 1,
        Enter = 2,
        E = 19,
        Escape = 60,
        NumpadEnter = 77,
    }

    public class ButtonControl
    {
        public bool isPressed;
        public bool wasPressedThisFrame;
        public bool wasReleasedThisFrame;
    }

    public class KeyControl : ButtonControl
    {
        public Key keyCode;
    }

    public class Keyboard
    {
        public static Keyboard current;
        public KeyControl escapeKey = new KeyControl();
        public KeyControl spaceKey = new KeyControl();
        public KeyControl bKey = new KeyControl();
        public readonly List<KeyControl> allKeys = new List<KeyControl>();
    }
}
