using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static readonly Vector3 zero = new Vector3(0, 0, 0);
        public static readonly Vector3 up = new Vector3(0, 1, 0);
        public static readonly Vector3 down = new Vector3(0, -1, 0);
        public static readonly Vector3 forward = new Vector3(0, 0, 1);
        public static readonly Vector3 right = new Vector3(1, 0, 0);
        public float magnitude => (float)Math.Sqrt(x * x + y * y + z * z);
        public Vector3 normalized
        {
            get
            {
                float m = magnitude;
                return m > 1e-6f ? new Vector3(x / m, y / m, z / m) : zero;
            }
        }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(
            a.y * b.z - a.z * b.y,
            a.z * b.x - a.x * b.z,
            a.x * b.y - a.y * b.x);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static readonly Quaternion identity = new Quaternion(0, 0, 0, 1);

        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float tx = 2f * (q.y * v.z - q.z * v.y);
            float ty = 2f * (q.z * v.x - q.x * v.z);
            float tz = 2f * (q.x * v.y - q.y * v.x);
            return new Vector3(
                v.x + q.w * tx + (q.y * tz - q.z * ty),
                v.y + q.w * ty + (q.z * tx - q.x * tz),
                v.z + q.w * tz + (q.x * ty - q.y * tx));
        }

        public static Quaternion Euler(float xDeg, float yDeg, float zDeg)
        {
            double rx = xDeg * Math.PI / 360.0;
            double ry = yDeg * Math.PI / 360.0;
            double rz = zDeg * Math.PI / 360.0;
            double cx = Math.Cos(rx), sx = Math.Sin(rx);
            double cy = Math.Cos(ry), sy = Math.Sin(ry);
            double cz = Math.Cos(rz), sz = Math.Sin(rz);
            return new Quaternion(
                (float)(cy * sx * cz + sy * cx * sz),
                (float)(sy * cx * cz - cy * sx * sz),
                (float)(cy * cx * sz - sy * sx * cz),
                (float)(cy * cx * cz + sy * sx * sz));
        }

        /// <summary>Левосторонний LookRotation (совпадает с UnityEngine.Quaternion.LookRotation).</summary>
        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
        {
            Vector3 f = forward.normalized;
            if (f.magnitude < 1e-6f) return identity;
            Vector3 r = Vector3.Cross(upwards, f).normalized;
            if (r.magnitude < 1e-6f)
                r = Vector3.Cross(Vector3.right, f).normalized;
            Vector3 u = Vector3.Cross(f, r);

            float m00 = r.x, m01 = u.x, m02 = f.x;
            float m10 = r.y, m11 = u.y, m12 = f.y;
            float m20 = r.z, m21 = u.z, m22 = f.z;
            float trace = m00 + m11 + m22;
            float qx, qy, qz, qw;
            if (trace > 0f)
            {
                float s = (float)Math.Sqrt(trace + 1f) * 2f;
                qw = 0.25f * s;
                qx = (m21 - m12) / s;
                qy = (m02 - m20) / s;
                qz = (m10 - m01) / s;
            }
            else if (m00 > m11 && m00 > m22)
            {
                float s = (float)Math.Sqrt(1f + m00 - m11 - m22) * 2f;
                qw = (m21 - m12) / s;
                qx = 0.25f * s;
                qy = (m01 + m10) / s;
                qz = (m02 + m20) / s;
            }
            else if (m11 > m22)
            {
                float s = (float)Math.Sqrt(1f + m11 - m00 - m22) * 2f;
                qw = (m02 - m20) / s;
                qx = (m01 + m10) / s;
                qy = 0.25f * s;
                qz = (m12 + m21) / s;
            }
            else
            {
                float s = (float)Math.Sqrt(1f + m22 - m00 - m11) * 2f;
                qw = (m10 - m01) / s;
                qx = (m02 + m20) / s;
                qy = (m12 + m21) / s;
                qz = 0.25f * s;
            }
            return new Quaternion(qx, qy, qz, qw);
        }
    }

    public class Object
    {
        public string name = "";
        public static void Destroy(Object obj) { }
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
        public Vector3 LastLookAtTarget { get; private set; }
        public int LookAtCount { get; private set; }

        public Transform() { }
        internal Transform(GameObject owner) { AttachTo(owner); }

        public void LookAt(Vector3 worldPosition)
        {
            LastLookAtTarget = worldPosition;
            LookAtCount++;
            Vector3 dir = worldPosition - position;
            if (dir.magnitude > 1e-6f)
            {
                Quaternion q = Quaternion.LookRotation(dir, Vector3.up);
                rotation = q;
                localRotation = q;
            }
        }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
    }

    public class MonoBehaviour : Behaviour { }

    public class Light : Behaviour
    {
        public float intensity = 1f;
    }

    public class AudioClip : Object
    {
        public AudioClip(string name = "") { this.name = name; }
    }

    public class AudioSource : Behaviour
    {
        public readonly List<AudioClip> PlayedClips = new List<AudioClip>();
        public void PlayOneShot(AudioClip clip)
        {
            if (clip != null) PlayedClips.Add(clip);
        }
    }

    public class ParticleSystem : Component
    {
        public bool isPlaying { get; private set; }
        public int PlayCount { get; private set; }
        public int StopCount { get; private set; }

        public void Play() { isPlaying = true; PlayCount++; }
        public void Stop() { isPlaying = false; StopCount++; }
    }

    public struct RaycastHit
    {
        public Vector3 point;
        public Vector3 normal;
        public float distance;
    }

    public static class Physics
    {
        public static Func<Vector3, Vector3, float, int, (bool Hit, RaycastHit Info)> RaycastHandler;

        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance, int layerMask)
        {
            if (RaycastHandler != null)
            {
                var res = RaycastHandler(origin, direction, maxDistance, layerMask);
                hitInfo = res.Info;
                return res.Hit;
            }
            hitInfo = default;
            return false;
        }
    }

    public static class Time
    {
        public static float fixedDeltaTime = 1f / 60f;
    }
}
