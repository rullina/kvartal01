using Kvartal.Vehicles.Niva.UnityAdapters;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    /// <summary>Particles for the damage model: hood steam or smoke, crash sparks and glass bits.</summary>
    internal sealed class NivaCarEffects : MonoBehaviour, INivaEffectsSink
    {
        ParticleSystem smoke, sparks, glass;
        readonly System.Random scatter = new System.Random(21214);
        Material material;
        Texture2D dot;

        public bool Smoking { get; private set; }

        public void UpdateHoodSmoke(bool emitting, int amount, Color color, Vector3 localDirection)
        {
            Smoking = emitting;
            if (!emitting)
            {
                if (smoke && smoke.isPlaying) smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            if (!smoke)
            {
                smoke = Make("Hood smoke", 80, 1.7f, .34f, 0f, -.04f);
                var smokeMain = smoke.main;
                smokeMain.loop = true;
                smoke.transform.localPosition = new Vector3(0f, 1.06f, 1.2f);
                var grow = smoke.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 2.4f));
                var fade = smoke.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
                var shape = smoke.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .18f;
            }
            var main = smoke.main;
            main.startColor = color;
            var emission = smoke.emission;
            emission.rateOverTime = amount;
            Vector3 drift = transform.TransformDirection(localDirection) * .9f;
            var velocity = smoke.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = drift.x;
            velocity.y = drift.y;
            velocity.z = drift.z;
            if (!smoke.isPlaying) smoke.Play();
        }

        public void SpawnSparks(Vector3 position, Vector3 normal, float intensity)
        {
            if (!sparks)
            {
                sparks = Make("Sparks", 120, .35f, .03f, 0f, 1f);
                var renderer = sparks.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .04f;
            }
            Burst(sparks, position, normal, Mathf.RoundToInt(8f + 30f * intensity), 4f, new Color(1f, .72f, .25f));
        }

        public void SpawnGlassShards(Vector3 position)
        {
            if (!glass) glass = Make("Glass bits", 90, .9f, .035f, 0f, 1f);
            Burst(glass, position, Vector3.up, 28, 2f, new Color(.78f, .9f, .95f, .85f));
        }

        ParticleSystem Make(string name, int most, float life, float size, float speed, float gravity)
        {
            var item = new GameObject(name);
            item.transform.SetParent(transform, false);
            var system = item.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.useUnscaledTime = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.startLifetime = life;
            main.startSize = size;
            main.startSpeed = speed;
            main.gravityModifier = gravity;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            var shape = system.shape;
            shape.enabled = false;
            item.GetComponent<ParticleSystemRenderer>().sharedMaterial = DotMaterial();
            return system;
        }

        public void Clear()
        {
            Smoking = false;
            if (smoke) smoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (glass) glass.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (sparks) sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnDisable() => Clear();

        float Jitter() => (float)scatter.NextDouble() * 2f - 1f;

        void Burst(ParticleSystem system, Vector3 position, Vector3 normal, int count, float speed, Color color)
        {
            if (!system.isPlaying) system.Play(false);
            for (int i = 0; i < count; i++)
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = (normal + new Vector3(Jitter(), Jitter(), Jitter()) * .7f) * (speed * (.7f + .3f * Jitter())),
                    startColor = color,
                    applyShapeToPosition = false
                }, 1);
        }

        // Use the project sprite shader for per-particle tint and alpha.
        Material DotMaterial()
        {
            if (material) return material;
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            if (!shader) throw new System.InvalidOperationException("Niva effects require a sprite or UI shader.");
            const int size = 32;
            dot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude / (size / 2f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01((1f - radius) * 2f)));
            }
            dot.SetPixels32(pixels);
            dot.Apply(false, true);
            material = new Material(shader) { mainTexture = dot };
            return material;
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
            if (dot) Destroy(dot);
        }
    }
}
