using System;
using System.Collections.Generic;
using Kvartal.School.Fire;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kvartal.DemoRange
{
    // Two world-space batches for all crates. Explicit simulation leaves no independent clock on pause.
    internal sealed class CratePlumes : IDisposable
    {
        readonly ParticleSystem flame, smoke;
        readonly Material glow, soot;
        readonly float[] flames = new float[PropFire.MaxProps];
        readonly float[] puffs = new float[PropFire.MaxProps];
        System.Random random = new System.Random(1703);

        public int Count => flame.particleCount + smoke.particleCount;

        public CratePlumes(Transform yard)
        {
            var shader = Resources.Load<Shader>("CourtyardPlume");
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("Missing or unsupported CourtyardPlume shader.");
            glow = new Material(shader) { name = "Wood flame", renderQueue = 3001 };
            glow.SetFloat("_Flame", 1);
            soot = new Material(shader) { name = "Wood smoke" };
            flame = Batch(yard, glow, 72, false);
            smoke = Batch(yard, soot, 42, true);
        }

        static ParticleSystem Batch(Transform parent, Material material, int cap, bool dark)
        {
            var go = new GameObject(material.name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = cap;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, dark
                ? AnimationCurve.EaseInOut(0, .36f, 1, 1)
                : new AnimationCurve(new Keyframe(0, .62f), new Keyframe(.25f, 1), new Keyframe(1, .1f)));
            var gradient = new Gradient();
            gradient.SetKeys(dark ? new[]
            {
                new GradientColorKey(new Color(.16f, .13f, .12f), 0),
                new GradientColorKey(new Color(.57f, .55f, .52f), 1)
            } : new[]
            {
                new GradientColorKey(new Color(1, .94f, .49f), 0),
                new GradientColorKey(new Color(1, .51f, .055f), .42f),
                new GradientColorKey(new Color(.94f, .115f, .015f), 1)
            }, new[]
            {
                new GradientAlphaKey(0, 0), new GradientAlphaKey(dark ? .5f : 1, .13f),
                new GradientAlphaKey(dark ? .3f : .9f, .55f), new GradientAlphaKey(0, 1)
            });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(true);
            return ps;
        }

        public void Tick(float delta, PropFire fire, IReadOnlyList<CourtyardBreakable> props, FirePath path)
        {
            // Cap emission work even if a long frame spans the entire lifetime of a flame.
            delta = Mathf.Min(delta, .4f);
            float emissionTime = Mathf.Min(delta, .1f);
            for (int i = 0; i < props.Count; i++)
            {
                float strength = (float)fire.Intensity(i);
                if (strength <= 0) continue;
                var at = props[i].transform.position + Vector3.up * (props[i].IsAlive ? .2f : -.18f);
                flames[i] += emissionTime * 32 * strength;
                puffs[i] += emissionTime * 7 * strength;
                while (flames[i] >= 1)
                {
                    flames[i]--;
                    Emit(flame, at, false, Vector3.zero, path, props[i].transform);
                }
                while (puffs[i] >= 1)
                {
                    puffs[i]--;
                    var drift = UnityAxes.ToUnity(Geo.ToContract(fire.Draft(i)));
                    Emit(smoke, at + Vector3.up * .37f, true, drift, path, props[i].transform);
                }
            }
            flame.Simulate(delta, false, false, false);
            smoke.Simulate(delta, false, false, false);
        }

        float Between(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());

        void Emit(ParticleSystem batch, Vector3 at, bool dark, Vector3 drift,
            FirePath path, Transform source)
        {
            var puff = new ParticleSystem.EmitParams
            {
                position = at + new Vector3(Between(-.21f, .21f), 0, Between(-.17f, .17f)),
                velocity = new Vector3(Between(-.19f, .24f), dark ? Between(.75f, 1.04f) : Between(1, 1.8f),
                    Between(-.18f, .18f)),
                rotation = dark ? Between(0, 360) : Between(-17, 17),
                startLifetime = dark ? Between(1.28f, 1.76f) : Between(.34f, .63f),
                startSize = dark ? Between(.66f, 1.07f) : Between(.38f, .68f)
            };
            if (dark)
            {
                var position = puff.position;
                var velocity = Vector3.Scale(puff.velocity, new Vector3(.55f, 1, .55f)) + drift;
                if (!path.RouteSmoke(source, at, puff.startLifetime, ref position, ref velocity)) return;
                puff.position = position;
                puff.velocity = velocity;
            }
            batch.Emit(puff, 1);
        }

        public void Clear()
        {
            if (flame) flame.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (smoke) smoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            Array.Clear(flames, 0, flames.Length);
            Array.Clear(puffs, 0, puffs.Length);
            random = new System.Random(1703);
        }

        public void Dispose()
        {
            if (flame) Object.Destroy(flame.gameObject);
            if (smoke) Object.Destroy(smoke.gameObject);
            Object.Destroy(glow);
            Object.Destroy(soot);
        }
    }
}
