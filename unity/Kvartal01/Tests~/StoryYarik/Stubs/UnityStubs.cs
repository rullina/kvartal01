// Минимальные заглушки ровно тех членов UnityEngine, которые использует адаптер U-82 (действия и ведущий Ярика).
// Это НЕ настоящий UnityEngine / PhysX: сигнатуры набраны по документации Unity 6 и в редакторе не сверялись.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector3 normalized
        {
            get
            {
                float m = magnitude;
                return m > 1e-8f ? new Vector3(x / m, y / m, z / m) : zero;
            }
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
        public override string ToString() => $"({x}, {y}, {z})";
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);

        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
        {
            Vector3 z = forward.normalized;
            Vector3 x = Cross(upwards.normalized, z).normalized;
            Vector3 y = Cross(z, x);

            float m00 = x.x, m01 = y.x, m02 = z.x;
            float m10 = x.y, m11 = y.y, m12 = z.y;
            float m20 = x.z, m21 = y.z, m22 = z.z;
            float trace = m00 + m11 + m22;
            if (trace > 0f)
            {
                float s = (float)Math.Sqrt(trace + 1f) * 2f;
                return new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s);
            }
            if (m00 > m11 && m00 > m22)
            {
                float s = (float)Math.Sqrt(1f + m00 - m11 - m22) * 2f;
                return new Quaternion(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s);
            }
            if (m11 > m22)
            {
                float s = (float)Math.Sqrt(1f + m11 - m00 - m22) * 2f;
                return new Quaternion((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s);
            }
            else
            {
                float s = (float)Math.Sqrt(1f + m22 - m00 - m11) * 2f;
                return new Quaternion((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s);
            }
        }

        static Vector3 Cross(Vector3 a, Vector3 b) =>
            new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    }

    public static class Mathf
    {
        public const float Rad2Deg = 57.29578f;
        public const float Deg2Rad = 0.017453292f;

        public static float DeltaAngle(float current, float target)
        {
            float d = (target - current) % 360f;
            if (d > 180f) d -= 360f;
            if (d < -180f) d += 360f;
            return d;
        }

        public static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float d = DeltaAngle(current, target);
            if (-maxDelta < d && d < maxDelta) return target;
            return current + Math.Sign(d) * maxDelta;
        }
    }

    public static class Time
    {
        public static float deltaTime = 1f / 60f;
        public static float fixedDeltaTime = 1f / 60f;
        public static double timeAsDouble = 0.0;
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
        readonly List<object> _components = new List<object>();

        public void AttachComponent(object comp) => _components.Add(comp);

        public T GetComponent<T>() where T : class
        {
            if (this is T self) return self;
            for (int i = 0; i < _components.Count; i++)
                if (_components[i] is T match) return match;
            return null;
        }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
    }

    public class MonoBehaviour : Behaviour { }

    public class Transform : Component
    {
        public Vector3 position;
        public Vector3 localPosition;
        public Vector3 eulerAngles;
        public Vector3 localEulerAngles;
        public Quaternion localRotation = Quaternion.identity;
        public Transform parent { get; private set; }

        public void SetParent(Transform p, bool worldPositionStays) => parent = p;
    }

    public class Rigidbody : Component
    {
        public Vector3 position;
        public Vector3 linearVelocity;
        public float mass = 1f;
        public bool isKinematic;
    }

    public class Collider : Component
    {
        public Rigidbody attachedRigidbody;
    }

    public struct RaycastHit
    {
        public Vector3 point;
        public Collider collider;
    }

    public static class Physics
    {
        public static Func<Vector3, Vector3, float, int, (bool hit, RaycastHit info)> RaycastHandler;
        public static Func<Vector3, Vector3, float, int, RaycastHit[]> RaycastAllHandler;

        public static void Reset()
        {
            RaycastHandler = null;
            RaycastAllHandler = null;
        }

        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance, int layerMask)
        {
            if (RaycastHandler != null)
            {
                var res = RaycastHandler(origin, direction, maxDistance, layerMask);
                hitInfo = res.info;
                return res.hit;
            }
            hitInfo = default;
            return false;
        }

        public static RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction, float maxDistance, int layerMask)
        {
            return RaycastAllHandler != null ? RaycastAllHandler(origin, direction, maxDistance, layerMask) : Array.Empty<RaycastHit>();
        }
    }
}
