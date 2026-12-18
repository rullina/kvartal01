using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using Kvartal.School.Fracture;
using UnityEngine;
using UnityEngine.Rendering;
using Mathf = UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace Kvartal.DemoReactions
{
    // One shared triangular prism mesh per window. The physical proxies use thin boxes
    // for swept contacts on floors, sill and walls. Only the smaller chips are particles.
    internal sealed class GlassFragments
    {
        public const int Limit = 32;
        static int live;
        public int Count { get; private set; }
        readonly Transform owner;
        readonly Material material;
        readonly Mesh mesh;
        GameObject batch;
        Vector3 direction;

        public GlassFragments(Transform owner, Material material)
        {
            this.owner = owner;
            this.material = material;
            mesh = Prism();
        }

        public void Spawn(Vector3 center, float width, float height, GlassShatter shatter, int requested)
        {
            if (batch) return;
            batch = new GameObject("Falling glass") { layer = DestructionAxes.DebrisLayer };
            batch.transform.SetParent(owner, false);
            batch.transform.position = center;
            var random = new FractureRandom(4099);
            float Range(float a, float b) => (float)random.Range(a, b);
            direction = DestructionAxes.ToUnity(shatter.Direction);
            var spec = shatter.Particles[0];
            int count = Mathf.Clamp(requested, 0, Mathf.Min(Limit - live, spec.Amount));
            int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
            for (int i = 0; i < count; ++i)
            {
                var part = new GameObject("Glass shard") { layer = DestructionAxes.DebrisLayer };
                var t = part.transform;
                t.SetParent(batch.transform, false);
                float u = (i % columns + Range(.32f, .68f)) / columns - .5f;
                float v = (i / columns + Range(.32f, .68f)) / Mathf.Ceil((float)count / columns) - .5f;
                t.localPosition = new Vector3(u * width, v * height, 0);
                t.localRotation = Quaternion.Euler(0, 0, Range(0, 360));
                t.localScale = new Vector3(spec.QuadW * Range(.85f, 2.2f), spec.QuadH * Range(.6f, 1.9f), .012f);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var surface = part.AddComponent<MeshRenderer>();
                surface.sharedMaterial = material;
                surface.shadowCastingMode = ShadowCastingMode.Off;
                part.AddComponent<BoxCollider>().size = Vector3.one;
                var body = part.AddComponent<Rigidbody>();
                body.mass = .5f * t.localScale.x * t.localScale.y * .006f * 2500;
                body.linearDamping = .25f;
                body.angularDamping = .5f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.linearVelocity = direction * Range(spec.VelMin, Mathf.Min(spec.VelMax, 3f))
                    + owner.right * Range(-1, 1) + Vector3.up * Range(-.3f, 1.2f);
                body.angularVelocity = new Vector3(Range(-5, 5), Range(-5, 5), Range(-5, 5));
                Count++;
                live++;
            }
        }

        public void Spray(Vector3 contact, int count, float life)
        {
            if (!batch || count <= 0) return;
            var spray = new GameObject("Glass chips") { layer = DestructionAxes.DebrisLayer };
            spray.transform.SetParent(batch.transform, false);
            spray.transform.SetPositionAndRotation(contact, Quaternion.LookRotation(direction));
            var system = spray.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startSize = new ParticleSystem.MinMaxCurve(.012f, .043f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 6);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 2 * Mathf.PI);
            main.gravityModifier = 1;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55;
            shape.radius = .025f;
            var collisions = system.collision;
            collisions.type = ParticleSystemCollisionType.World;
            collisions.collidesWith = 1 << DestructionAxes.WorldLayer;
            collisions.bounce = .18f;
            collisions.enabled = true;
            var renderer = spray.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            system.Play();
            system.Emit(Mathf.Min(count, 100));
        }

        public void Clear()
        {
            live -= Count;
            Count = 0;
            if (batch)
            {
                batch.SetActive(false);
                Release(batch);
                batch = null;
            }
        }

        public void Dispose()
        {
            Clear();
            if (mesh) Release(mesh);
        }

        static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        static Mesh Prism()
        {
            var a = new Vector3(-.5f, -.5f, -.5f);
            var b = new Vector3(.5f, -.31f, -.5f);
            var c = new Vector3(-.23f, .5f, -.5f);
            var d = a + Vector3.forward;
            var e = b + Vector3.forward;
            var f = c + Vector3.forward;
            var result = new Mesh
            {
                name = "D2 shard",
                vertices = new[] { a,c,b, d,e,f, a,b,e,d, b,c,f,e, c,a,d,f },
                triangles = new[] { 0,1,2, 3,4,5, 6,7,8, 6,8,9, 10,11,12, 10,12,13, 14,15,16, 14,16,17 }
            };
            result.RecalculateNormals();
            return result;
        }
    }
}
