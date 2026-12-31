using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.DemoRange
{
    // Each live burst keeps its own material. Recycle the oldest on the fifth impact.
    [DisallowMultipleComponent]
    public sealed class CourtyardDebris : MonoBehaviour
    {
        const int Pieces = 12;
        readonly ParticleSystem[] pool = new ParticleSystem[4];
        int next;
        Mesh chip;

        internal void Fragment(Vector3 point, Vector3 direction, Material material, FractureKind kind, bool opened)
        {
            if (!isActiveAndEnabled || !material) return;
            var burst = Rent(point, direction, material);
            bool grain = kind == FractureKind.Wood || kind == FractureKind.Crate;
            bool thin = kind == FractureKind.Glass || grain;
            var main = burst.main;
            main.startSizeX = grain ? new ParticleSystem.MinMaxCurve(.012f, .026f)
                                     : new ParticleSystem.MinMaxCurve(.035f, .08f);
            main.startSizeY = grain ? new ParticleSystem.MinMaxCurve(.11f, .21f)
                                     : new ParticleSystem.MinMaxCurve(.05f, .105f);
            main.startSizeZ = thin ? new ParticleSystem.MinMaxCurve(.005f, .013f)
                                   : new ParticleSystem.MinMaxCurve(.032f, .07f);
            burst.Play(false);
            burst.Emit(opened ? Pieces : 4);
        }

        public void Burst(Vector3 point, Vector3 direction, Material material, bool glass)
        {
            if (!isActiveAndEnabled || !material) return;
            var burst = Rent(point, direction, material);
            var main = burst.main;
            main.startSizeX = new ParticleSystem.MinMaxCurve(.04f, .12f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(.07f, .18f);
            main.startSizeZ = glass ? new ParticleSystem.MinMaxCurve(.006f, .012f)
                                    : new ParticleSystem.MinMaxCurve(.04f, .09f);
            burst.Play(false);
            burst.Emit(glass ? Pieces : 8);
        }

        // Preserve the orientation and motion of a crate pushed away from its spawn.
        // Explicit world-space particles reuse the chip pool and never block a ray.
        public void Splinter(BoxCollider crate, Vector3 velocity, Vector3 push, Material material)
        {
            if (!isActiveAndEnabled || !material || !crate) return;
            var frame = crate.transform;
            var center = frame.TransformPoint(crate.center);
            var burst = Rent(center, push, material);
            var size = Vector3.Scale(crate.size, frame.lossyScale);
            var carry = Vector3.ClampMagnitude(velocity, 4) + push.normalized * 1.5f + Vector3.up;
            burst.Play(false);
            for (int i = 0; i < 6; i++)
            {
                var offset = new Vector3(i % 2 == 0 ? -.23f : .23f, (i / 2 - 1) * .28f, (i % 3 - 1) * .25f);
                var point = frame.TransformPoint(crate.center + Vector3.Scale(crate.size, offset));
                var piece = new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = carry + (point - center) * 4,
                    rotation3D = frame.eulerAngles,
                    startSize3D = new Vector3(size.x * .46f, size.y * .10f, size.z * .075f),
                    applyShapeToPosition = false
                };
                burst.Emit(piece, 1);
            }
        }

        ParticleSystem Rent(Vector3 point, Vector3 direction, Material material)
        {
            if (!chip) chip = MakeChip();
            if (!pool[next]) pool[next] = CreateBurst();
            var burst = pool[next];
            next = (next + 1) % pool.Length;
            burst.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var axis = direction.normalized + Vector3.up * .45f;
            var up = Mathf.Abs(axis.normalized.y) > .99f ? Vector3.forward : Vector3.up;
            burst.transform.SetPositionAndRotation(point, Quaternion.LookRotation(axis, up));
            burst.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return burst;
        }

        ParticleSystem CreateBurst()
        {
            var node = new GameObject("Impact chips") { layer = CollisionLayers.ToUnityLayer(CollisionLayers.Debris) };
            node.transform.SetParent(transform, false);
            var burst = node.AddComponent<ParticleSystem>();
            burst.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = burst.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = .1f;
            main.useUnscaledTime = false;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Pieces;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.65f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
            main.gravityModifier = 1;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(.04f, .12f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(.07f, .18f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 2 * Mathf.PI);
            var emission = burst.emission;
            emission.enabled = false;
            var shape = burst.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 52;
            shape.radius = .08f;
            var spin = burst.rotationOverLifetime;
            spin.separateAxes = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-12, 12);
            spin.enabled = true;
            var size = burst.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(.72f, 1, 1, 0));
            size.enabled = true;
            var collision = burst.collision;
            collision.type = ParticleSystemCollisionType.World;
            collision.collidesWith = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
            collision.colliderForce = 0;
            collision.bounce = .24f;
            collision.dampen = .4f;
            collision.enabled = true;
            var surface = node.GetComponent<ParticleSystemRenderer>();
            surface.renderMode = ParticleSystemRenderMode.Mesh;
            surface.mesh = chip;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            return burst;
        }

        public void Clear()
        {
            next = 0;
            foreach (var burst in pool)
                if (burst) burst.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnDisable() => Clear();

        void OnDestroy()
        {
            foreach (var burst in pool)
                if (burst) Release(burst.gameObject);
            if (chip) Release(chip);
        }

        static void Release(Object item)
        {
            if (Application.isPlaying) Destroy(item);
            else DestroyImmediate(item);
        }

        // Flat faces catch light as the shard turns. Use the same wedge at two thicknesses.
        static Mesh MakeChip()
        {
            var a = new Vector3(-.5f, -.5f, -.5f);
            var b = new Vector3(.5f, -.25f, -.5f);
            var c = new Vector3(.16f, .5f, -.5f);
            var d = a + Vector3.forward;
            var e = b + Vector3.forward;
            var f = c + Vector3.forward;
            var vertices = new[] { a,c,b, d,e,f, a,b,e,d, b,c,f,e, c,a,d,f };
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < 6; i++)
                uv[i] = new Vector2(vertices[i].x + .5f, vertices[i].y + .5f);
            for (int i = 6; i < uv.Length; i += 4)
            {
                uv[i + 1] = Vector2.right;
                uv[i + 2] = Vector2.one;
                uv[i + 3] = Vector2.up;
            }
            var mesh = new Mesh
            {
                name = "Courtyard chip",
                vertices = vertices,
                uv = uv,
                triangles = new[] { 0,1,2, 3,4,5, 6,7,8, 6,8,9, 10,11,12, 10,12,13, 14,15,16, 14,16,17 }
            };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
