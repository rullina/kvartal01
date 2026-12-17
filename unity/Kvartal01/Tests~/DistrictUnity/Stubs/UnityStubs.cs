// Минимальные заглушки ровно тех членов UnityEngine, которые использует адаптер U-20 (World/DistrictUnity).
// Это НЕ настоящий UnityEngine/URP: сигнатуры набраны по документации Unity 6 и в редакторе не сверялись.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public enum LightType { Spot = 0, Directional = 1, Point = 2 }
    public enum LightShadows { None = 0, Hard = 1, Soft = 2 }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 one => new Vector3(1f, 1f, 1f);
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

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);
        public static Quaternion Euler(float x, float y, float z) => new Quaternion(x, y, z, 1f);
        public static Quaternion LookRotation(Vector3 forward, Vector3 up) => new Quaternion(forward.x, forward.y, forward.z, 1f);
    }

    public struct Matrix4x4
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;

        public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) =>
            new Matrix4x4 { Position = pos, Rotation = q, Scale = s };
    }

    public class Object
    {
        public string name = "";
    }

    public class GameObject : Object
    {
        readonly List<Component> _components = new List<Component>();
        Transform _transform;

        public int layer;
        public Transform transform => _transform ?? (_transform = new Transform(this));

        public GameObject(string name = "") { this.name = name; }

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
                if (_components[i] is T typed) return typed;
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
        public Transform parent { get; private set; }
        public Vector3 position;
        public Vector3 localPosition;
        public Quaternion rotation = Quaternion.identity;
        public Quaternion localRotation = Quaternion.identity;
        public Vector3 localScale = Vector3.one;

        public Transform() { }
        internal Transform(GameObject owner) { AttachTo(owner); }

        public void SetParent(Transform newParent, bool worldPositionStays = true)
        {
            parent = newParent;
        }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
    }

    public class MonoBehaviour : Behaviour { }

    public class Collider : Component
    {
        public bool enabled = true;
    }

    public class BoxCollider : Collider
    {
        public Vector3 center;
        public Vector3 size;
    }

    public class Light : Behaviour
    {
        public LightType type = LightType.Point;
        public Color color;
        public float intensity = 1f;
        public float range = 10f;
        public float spotAngle = 30f;
        public LightShadows shadows = LightShadows.None;
    }
}
