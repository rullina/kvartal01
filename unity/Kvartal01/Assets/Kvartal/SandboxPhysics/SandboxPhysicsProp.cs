using UnityEngine;
using Kvartal.School.Destruction.UnityAdapters;

namespace Kvartal.SandboxPhysics
{
    // Origin at the base of the model. The isolated test scene and the main scene
    // use exactly the same body, collider and reset path.
    public sealed class SandboxPhysicsProp : MonoBehaviour
    {
        public TextAsset model;
        [System.Serializable] sealed class ModelData
        {
            public Vector3[] vertices, normals;
            public int[] triangles;
        }
        Mesh mesh;
        public Material material;
        public Vector3 boxSize = Vector3.one;
        [Min(.1f)] public float mass = 5f;
        public Rigidbody Body { get; private set; }
        Vector3 startPosition;
        Quaternion startRotation;

        void Awake()
        {
            if (!model) throw new System.InvalidOperationException("SandboxPhysicsProp: missing model");
            var data = JsonUtility.FromJson<ModelData>(model.text);
            mesh = new Mesh { name = name + " environment mesh" };
            mesh.vertices = data.vertices;
            mesh.normals = data.normals;
            mesh.triangles = data.triangles;
            mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            gameObject.layer = DestructionAxes.WorldLayer;
            var collider = gameObject.AddComponent<BoxCollider>();
            collider.size = boxSize;
            collider.center = Vector3.up * (boxSize.y/2);
            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = mass;
            Body.linearDamping = .35f;
            Body.angularDamping = .6f;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            CaptureInitialState();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(Vector3.up*(boxSize.y/2),boxSize);
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }

        public void CaptureInitialState()
        {
            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        public void ResetState()
        {
            if (!Body) return;
            Body.position = startPosition;
            Body.rotation = startRotation;
            transform.SetPositionAndRotation(startPosition,startRotation);
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.WakeUp();
        }
    }
}
