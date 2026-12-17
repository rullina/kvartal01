// Минимальные заглушки ровно тех членов UnityEngine, UnityEngine.Audio и UnityEngine.UI,
// которые использует адаптер U-10 (Core/State).
// Это НЕ настоящий UnityEngine: сигнатуры набраны по документации Unity 6 / uGUI 2.0 и в редакторе не сверялись.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
    }

    public static class Mathf
    {
        public static float Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);
    }

    public static class Time
    {
        public static float deltaTime = 1f / 60f;
        public static float timeScale = 1f;
    }

    public static class Screen
    {
        public static int width = 1600;
        public static int height = 900;
    }

    public static class Application
    {
        public static string persistentDataPath = "";
    }

    public static class AudioListener
    {
        public static float volume = 1f;
    }

    public class Object { }

    public class GameObject : Object
    {
        public bool activeSelf { get; private set; } = true;
        public bool activeInHierarchy => activeSelf;
        public void SetActive(bool value) => activeSelf = value;
    }

    public class Component : Object
    {
        public GameObject gameObject { get; } = new GameObject();
        Transform _transform;
        public Transform transform => this is Transform t ? t : (_transform ?? (_transform = new Transform()));
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
    }

    public class MonoBehaviour : Behaviour { }

    public class Transform : Component
    {
        public Vector3 position;
        public Vector3 forward = Vector3.forward;

        public Vector3 InverseTransformPoint(Vector3 worldPos) => worldPos - position;
    }

    public class RectTransform : Transform
    {
        public Vector2 anchoredPosition;
    }

    public class Camera : Behaviour
    {
        public float fieldOfView = 62f;
        public float aspect = 16f / 9f;
        public Func<Vector3, Vector3> WorldToScreenPointHandler;

        public Vector3 WorldToScreenPoint(Vector3 worldPos) =>
            WorldToScreenPointHandler != null ? WorldToScreenPointHandler(worldPos) : new Vector3(800f, 450f, 10f);
    }
}

namespace UnityEngine.Audio
{
    public class AudioMixer : UnityEngine.Object
    {
        public readonly Dictionary<string, float> ExposedFloats = new Dictionary<string, float>();
        public HashSet<string> AllowedParams;

        public bool SetFloat(string name, float value)
        {
            if (AllowedParams != null && !AllowedParams.Contains(name))
            {
                return false;
            }
            ExposedFloats[name] = value;
            return true;
        }
    }
}

namespace UnityEngine.UI
{
    public class Text : UnityEngine.Behaviour
    {
        public string text = "";
    }
}
