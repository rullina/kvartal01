using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    // Мини-модель объектов сцены: GameObject, компоненты, иерархия Transform. Достаточно для GetComponentInParent,
    // IsChildOf, AddComponent, FindObjectsByType. Жизненный цикл (Awake, Start, Update) не запускается:
    // тест вызывает нужные методы сам (методы MonoBehaviour в Unity закрыты, поэтому через рефлексию: StubScene.Invoke).

    public class Object
    {
        internal bool destroyed;
        public string name { get; set; } = "";

        public static void Destroy(Object obj, float t = 0f) { if (obj != null) obj.destroyed = true; if (obj is GameObject g) StubScene.Remove(g); }
        public static void DestroyImmediate(Object obj) => Destroy(obj);
        public static void DontDestroyOnLoad(Object target) { }

        public static T[] FindObjectsByType<T>(FindObjectsSortMode sortMode) where T : Object =>
            StubScene.All().SelectMany(g => g.GetComponents<Component>()).OfType<T>().ToArray();

        /// <summary>Как в Unity: уничтоженный объект равен null.</summary>
        public static implicit operator bool(Object exists) => !ReferenceEquals(exists, null) && !exists.destroyed;
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.destroyed, bn = ReferenceEquals(b, null) || b.destroyed;
            if (an || bn) return an && bn;
            return ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => o is Object other ? this == other : (o == null && destroyed);
        public override int GetHashCode() => base.GetHashCode();
    }

    public enum FindObjectsSortMode { None, InstanceID }

    /// <summary>Реестр объектов для FindObjectsByType. Тесты вызывают Clear().</summary>
    public static class StubScene
    {
        static readonly List<GameObject> objects = new List<GameObject>();
        internal static void Add(GameObject g) => objects.Add(g);
        internal static void Remove(GameObject g) => objects.Remove(g);
        internal static IEnumerable<GameObject> All() => objects.ToList();
        public static void Clear() => objects.Clear();

        /// <summary>Вызвать закрытый метод жизненного цикла (FixedUpdate, Start...), как это делает Unity.</summary>
        public static object Invoke(object target, string method, params object[] args)
        {
            var m = target.GetType().GetMethod(method,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (m == null) throw new MissingMethodException(target.GetType().Name, method);
            return m.Invoke(target, args);
        }
    }

    public class GameObject : Object
    {
        readonly List<Component> components = new List<Component>();
        public Transform transform { get; }

        public GameObject() : this("GameObject") { }

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform();
            Attach(transform);
            StubScene.Add(this);
        }

        void Attach(Component c) { c.gameObject = this; components.Add(c); }

        public T AddComponent<T>() where T : Component, new()
        {
            var c = new T();
            Attach(c);
            return c;
        }

        public T GetComponent<T>() => components.OfType<T>().FirstOrDefault();
        public T[] GetComponents<T>() => components.OfType<T>().ToArray();
        public T GetComponentInParent<T>()
        {
            for (var t = transform; t != null; t = t.parent)
            {
                var c = t.gameObject.GetComponent<T>();
                if (c != null) return c;
            }
            return default;
        }

        public string tag { get; set; } = "Untagged";
        public int layer { get; set; }
        public bool activeSelf { get; private set; } = true;
        public void SetActive(bool value) => activeSelf = value;
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject.transform;
        public string tag { get => gameObject.tag; set => gameObject.tag = value; }
        public T GetComponent<T>() => gameObject.GetComponent<T>();
        public T GetComponentInParent<T>() => gameObject.GetComponentInParent<T>();
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) => new Coroutine();
        public void StopAllCoroutines() { }
    }

    public class Coroutine { }

    public sealed class Transform : Component
    {
        Transform _parent;
        readonly List<Transform> _children = new List<Transform>();

        public Vector3 position { get; set; }
        public Quaternion rotation { get; set; } = Quaternion.identity;
        public Vector3 localPosition { get; set; }
        public Quaternion localRotation { get; set; } = Quaternion.identity;
        public Vector3 localScale { get; set; } = Vector3.one;

        public Transform parent
        {
            get => _parent;
            set
            {
                _parent?._children.Remove(this);
                _parent = value;
                _parent?._children.Add(this);
            }
        }

        public int childCount => _children.Count;
        public Transform GetChild(int i) => _children[i];

        public void SetParent(Transform p) => parent = p;
        public void SetPositionAndRotation(Vector3 pos, Quaternion rot) { position = pos; rotation = rot; }

        public bool IsChildOf(Transform p)
        {
            for (var t = this; t != null; t = t._parent)
                if (ReferenceEquals(t, p)) return true;
            return false;
        }

        public Vector3 forward => rotation * Vector3.forward;
    }

    public class Collider : Component
    {
        public bool isTrigger { get; set; }
        public bool enabled { get; set; } = true;
        /// <summary>Тест задаёт границы через BoundsOverride; для CharacterController границы считаются по капсуле.</summary>
        public virtual Bounds bounds => BoundsOverride;
        public Bounds BoundsOverride;
    }

    public class BoxCollider : Collider
    {
        public Vector3 size { get; set; } = Vector3.one;
    }

    public struct LayerMask
    {
        int mask;
        public int value { get => mask; set => mask = value; }
        public static implicit operator int(LayerMask m) => m.mask;
        public static implicit operator LayerMask(int v) => new LayerMask { mask = v };
    }

    public class Camera : Behaviour
    {
        static readonly List<Camera> cameras = new List<Camera>();

        public Camera() { cameras.Add(this); }

        public float nearClipPlane { get; set; } = 0.3f;
        public float farClipPlane { get; set; } = 1000f;
        public float depth { get; set; }
        public float fieldOfView { get; set; } = 60f;
        public float aspect { get; set; } = 16f / 9f;

        public static Camera[] allCameras => cameras.Where(c => !c.destroyed && c.enabled).ToArray();
        public static Camera main => cameras.FirstOrDefault(c => !c.destroyed && c.enabled && c.tag == "MainCamera");
    }
}
