using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // One arena-wide ring. A hit snapshots the sliders so edits never move an existing spray.
    internal sealed class HivemindPool : IDisposable
    {
        const string Path = "DemoCompareHivemind/";
        const int Capacity = 16;
        readonly Burst[] slots = new Burst[Capacity];
        readonly Transform viewer;
        readonly ArenaSettings settings;
        readonly Material drops, mist;
        readonly Material[] splashes = new Material[4];
        readonly System.Random random = new System.Random(334130);
        int cursor, variant;
        public int Hits { get; private set; }

        public static HivemindPool Create(Transform parent, Transform viewer, ArenaSettings settings)
        {
            var first = Resources.Load<GameObject>(Path + "PS_SplatterDirectional_01");
            if (!first) return null; // Source checkouts can omit the licensed package.
            var second = Resources.Load<GameObject>(Path + "PS_SplatterDirectional_02");
            var shader = Resources.Load<Shader>("HivemindBlood");
            if (!second || !shader || !shader.isSupported)
                throw new InvalidOperationException("DemoCompare: incomplete Hivemind URP resources.");
            return new HivemindPool(parent, viewer, settings, shader, first, second);
        }

        HivemindPool(Transform parent, Transform viewer, ArenaSettings settings, Shader shader,
            GameObject first, GameObject second)
        {
            this.viewer = viewer;
            this.settings = settings;
            Material Mask(string name)
            {
                var texture = Resources.Load<Texture2D>(Path + name);
                if (!texture) throw new InvalidOperationException("Missing Hivemind texture " + name);
                return new Material(shader) { mainTexture = texture };
            }
            drops = Mask("T_CellSpot_01");
            mist = Mask("T_SmokeBurst_01");
            mist.EnableKeyword("HIVE_MIST");
            splashes[0] = Mask("T_BloodSplatter_Directional_04");
            splashes[1] = Mask("T_BloodSplatter_Directional_05");
            splashes[2] = Mask("T_BloodSplatter_Directional_S_01");
            splashes[3] = Mask("T_BloodSplatter_Smooth_02");
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = new Burst(parent, i % 2 == 0 ? first : second, drops, mist);
                slots[i] = slot;
                // Submit both vertex formats and every mask during load at subpixel size.
                slot.Start(viewer.position + viewer.forward * .5f, viewer.forward, viewer, splashes[i % 4],
                    settings, 0f, true);
            }
        }

        public void Play(Vector3 point, Vector3 direction)
        {
            long began = HitProfile.Start();
            variant = (variant + random.Next(1, splashes.Length)) % splashes.Length;
            slots[cursor].Start(point, direction, viewer, splashes[variant], settings,
                (float)random.NextDouble() * 360f, false);
            cursor = (cursor + 1) % slots.Length;
            Hits++;
            HitProfile.Max("Hivemind spawn", began);
        }

        public void Draw()
        {
            foreach (var slot in slots) slot.Draw(viewer);
        }

        public void Clear()
        {
            foreach (var slot in slots) slot.Stop();
        }

        public void Dispose()
        {
            // Scene roots own the emitters and meshes.
            Object.Destroy(drops);
            Object.Destroy(mist);
            foreach (var material in splashes) Object.Destroy(material);
        }

        sealed class Burst
        {
            static readonly int Frame = Shader.PropertyToID("_Frame");
            static readonly int Opacity = Shader.PropertyToID("_Opacity");
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly ParticleSystem particles;
            readonly MeshRenderer spray, haze;
            Vector3 origin, direction;
            float born, duration, scale, speed, amount, roll;
            Quaternion fan;
            bool active;

            public Burst(Transform parent, GameObject prefab, Material drops, Material mist)
            {
                var root = Object.Instantiate(prefab, parent, false);
                particles = root.GetComponent<ParticleSystem>();
                var dropRenderer = particles.GetComponent<ParticleSystemRenderer>();
                dropRenderer.sharedMaterial = drops;
                Unlit(dropRenderer);
                var main = particles.main;
                main.maxParticles = 128;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                var limit = particles.limitVelocityOverLifetime;
                limit.enabled = false;
                var size = particles.sizeBySpeed;
                size.enabled = false;
                spray = Quad("Hivemind liquid");
                haze = Quad("Hivemind mist");
                haze.sharedMaterial = mist;

                MeshRenderer Quad(string name)
                {
                    var node = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    node.name = name;
                    node.transform.SetParent(parent, false);
                    var collider = node.GetComponent<Collider>();
                    collider.enabled = false;
                    Object.Destroy(collider);
                    var renderer = node.GetComponent<MeshRenderer>();
                    Unlit(renderer);
                    return renderer;
                }
            }

            static void Unlit(Renderer renderer)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }

            public void Start(Vector3 point, Vector3 along, Transform viewer, Material liquid,
                ArenaSettings s, float angle, bool prewarm)
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                active = true;
                origin = point;
                direction = along;
                born = Time.time;
                roll = angle;
                duration = prewarm ? .15f : .5f * s.hiveLifetime;
                scale = prewarm ? .0005f : s.hiveSize;
                speed = s.hiveSpeed;
                amount = s.hiveAmount;
                spray.sharedMaterial = liquid;
                // Vendor directional velocity is local +X. Scale distances by size and time by speed.
                var rotation = Quaternion.AngleAxis(roll, along) * Quaternion.FromToRotation(Vector3.right, along);
                particles.transform.SetPositionAndRotation(point, rotation);
                // Open a fan around the trajectory. A coplanar quad is invisible from the gun.
                fan = rotation * Quaternion.Euler(0f, 125f, 0f);
                var main = particles.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.6f * duration, duration);
                main.startSize = new ParticleSystem.MinMaxCurve(.018f * scale, .035f * scale);
                main.startSpeed = new ParticleSystem.MinMaxCurve(scale * speed, 3f * scale * speed);
                main.gravityModifier = scale * speed * speed;
                var velocity = particles.velocityOverLifetime;
                velocity.x = 5f * scale * speed;
                var shape = particles.shape;
                shape.radius = .025f * scale;
                var emission = particles.emission;
                int count = prewarm ? 128 : Mathf.Clamp(Mathf.RoundToInt(28f * scale * amount), 1, 128);
                emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)count));
                particles.Play(false);
                Draw(viewer);
            }

            public void Draw(Transform viewer)
            {
                if (!active) return;
                float age = Time.time - born, t = age / duration;
                if (t >= 1f) { Stop(); return; }
                // Expand from the entry point along the shot. A small near-side mist stays visible head-on.
                float extent = scale * (.09f + .68f * (1f - Mathf.Exp(-age * speed * 17f)));
                var center = origin + fan * Vector3.left * (extent * .36f) -
                    direction * (.11f * scale) +
                    Physics.gravity * (.5f * scale * speed * speed * age * age);
                float fade = Mathf.Clamp01(1.1f - t * 2.2f);
                Show(spray, center, fan, extent, fade * amount, -1f);
                Show(haze, origin - direction * (.06f * scale), viewer.rotation * Quaternion.Euler(0, 0, roll),
                    scale * (.32f + .62f * t * speed), .78f * amount * (1f - t), t * 63f);
            }

            void Show(MeshRenderer renderer, Vector3 position, Quaternion rotation, float size, float opacity, float frame)
            {
                if (opacity <= 0f)
                {
                    if (renderer.enabled) renderer.enabled = false;
                    return;
                }
                if (!renderer.enabled) renderer.enabled = true;
                renderer.transform.SetPositionAndRotation(position, rotation);
                renderer.transform.localScale = Vector3.one * size;
                block.SetFloat(Frame, frame);
                block.SetFloat(Opacity, Mathf.Clamp01(opacity));
                renderer.SetPropertyBlock(block);
            }

            public void Stop()
            {
                if (!active) return;
                active = spray.enabled = haze.enabled = false;
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
