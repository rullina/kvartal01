// Минимальные заглушки ровно тех членов UnityEngine, которые использует адаптер U-52 (Vehicles/NivaUnity).
// Это НЕ настоящий UnityEngine: сигнатуры набраны по документации Unity 6 и в редакторе не сверялись.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector3 normalized
        {
            get
            {
                float m = magnitude;
                return m > 1e-6f ? new Vector3(x / m, y / m, z / m) : zero;
            }
        }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Bounds
    {
        public Vector3 center;
        public Vector3 size;
        public Bounds(Vector3 center, Vector3 size) { this.center = center; this.size = size; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);
        public static Quaternion LookRotation(Vector3 forward, Vector3 up) => new Quaternion(forward.x, forward.y, forward.z, 1f);
        public static Vector3 operator *(Quaternion q, Vector3 v) => v;
    }

    public static class Time
    {
        public static float fixedDeltaTime = 1f / 60f;
    }

    public class Object
    {
        public string name = "";
        public bool IsDestroyed { get; private set; }
        public static void Destroy(Object obj)
        {
            if (obj != null) obj.IsDestroyed = true;
        }
    }

    public class Material : Object
    {
        public Material(string name = "") { this.name = name; }
    }

    public class Mesh : Object
    {
        public Vector3[] vertices = Array.Empty<Vector3>();
        public Color32[] colors32;
        public int RecalculateNormalsCount { get; private set; }
        public int RecalculateBoundsCount { get; private set; }

        public void SetVertices(Vector3[] v) => vertices = (Vector3[])v.Clone();
        public void SetColors(Color32[] c) => colors32 = (Color32[])c.Clone();
        public void RecalculateNormals() => RecalculateNormalsCount++;
        public void RecalculateBounds() => RecalculateBoundsCount++;
    }

    public class GameObject : Object
    {
        readonly List<Component> _components = new List<Component>();
        Transform _transform;

        public int layer;
        public bool activeSelf { get; private set; } = true;
        public Transform transform => _transform ?? (_transform = new Transform(this));

        public GameObject(string name = "") { this.name = name; }
        public void SetActive(bool value) => activeSelf = value;

        public T AddComponent<T>() where T : Component, new()
        {
            var c = new T();
            c.AttachTo(this);
            _components.Add(c);
            return c;
        }

        public T GetComponent<T>() where T : Component
        {
            for (int i = 0; i < _components.Count; i++)
                if (_components[i] is T hit) return hit;
            return null;
        }
    }

    public class Component : Object
    {
        GameObject _go;
        public GameObject gameObject => _go ?? (_go = new GameObject());
        public Transform transform => this is Transform t ? t : gameObject.transform;
        internal void AttachTo(GameObject go) => _go = go;
    }

    public class Transform : Component
    {
        public Vector3 position;
        public Vector3 localPosition;
        public Quaternion rotation = Quaternion.identity;
        public Quaternion localRotation = Quaternion.identity;
        public Vector3 localEulerAngles;
        public Vector3 right = Vector3.right;
        public Vector3 up = Vector3.up;
        public Vector3 forward = Vector3.forward;

        public Transform() { }
        internal Transform(GameObject owner) { AttachTo(owner); }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
    }

    public class MonoBehaviour : Behaviour { }

    public class Renderer : Component
    {
        public bool enabled = true;
        public Material sharedMaterial;
        public Bounds bounds;
    }

    public class Collider : Component
    {
        public bool enabled = true;
    }

    public class BoxCollider : Collider
    {
        public Vector3 center;
        public Vector3 size;
    }

    public class Rigidbody : Component
    {
        public float mass = 1210f;
        public Vector3 linearVelocity;
        public Vector3 angularVelocity;
    }
}
