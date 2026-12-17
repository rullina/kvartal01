// Минимальные заглушки ровно тех членов UnityEngine, которые использует адаптер U-23 (School/DestructionUnity).
// Это НЕ настоящий UnityEngine/PhysX: сигнатуры набраны по документации Unity 6 и в редакторе не сверялись.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public enum ForceMode
    {
        Force = 0,
        Impulse = 1,
        VelocityChange = 2,
        Acceleration = 5,
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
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
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);
        public static Quaternion Euler(float x, float y, float z) => new Quaternion(x, y, z, 1f);
        public static Quaternion LookRotation(Vector3 forward, Vector3 up) => new Quaternion(forward.x, forward.y, forward.z, 1f);
    }

    public static class Time
    {
        public static float deltaTime = 1f / 60f;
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

        public List<T> GetComponents<T>() where T : Component
        {
            var list = new List<T>();
            for (int i = 0; i < _components.Count; i++)
                if (_components[i] is T typed) list.Add(typed);
            return list;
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
        public Quaternion rotation = Quaternion.identity;

        public Transform() { }
        internal Transform(GameObject owner) { AttachTo(owner); }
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

    public class Rigidbody : Component
    {
        public float mass = 1f;
        public float linearDamping;
        public float angularDamping;
        public bool isKinematic;
        public Vector3 linearVelocity;
        public Vector3 angularVelocity;

        public int ForceCalls { get; private set; }
        public int TorqueCalls { get; private set; }
        public Vector3 LastForce { get; private set; }
        public Vector3 LastForcePoint { get; private set; }
        public Vector3 LastTorque { get; private set; }

        public void AddForce(Vector3 force, ForceMode mode = ForceMode.Force)
        {
            ForceCalls++;
            LastForce = force;
        }

        public void AddForceAtPosition(Vector3 force, Vector3 position, ForceMode mode = ForceMode.Force)
        {
            ForceCalls++;
            LastForce = force;
            LastForcePoint = position;
        }

        public void AddTorque(Vector3 torque, ForceMode mode = ForceMode.Force)
        {
            TorqueCalls++;
            LastTorque = torque;
        }
    }
}
