using System;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // Brief fictional test-contact effects, emitted only after a confirmed native strike.
    internal sealed class RoomHitFeedback : IDisposable
    {
        const float Duration = .23f;
        readonly LineRenderer[] strokes = new LineRenderer[4];
        readonly AudioSource source;
        readonly Material material;
        readonly AudioClip plateClip;
        readonly AudioClip exposedClip;
        Material woundMaterial;
        Vector3 point, surfaceNormal, tangent, bitangent;
        float started = float.NegativeInfinity;
        bool plate;

        public RoomHitFeedback(Transform parent)
        {
            var shader = Resources.Load<Shader>("DemoCompareActor319/C2Surface");
            if (!shader) throw new InvalidOperationException("DemoCompare: отсутствует шейдер контакта.");
            material = new Material(shader);
            var node = new GameObject("Контакт");
            node.transform.SetParent(parent, false);
            source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = .55f;
            source.minDistance = 1f;
            source.maxDistance = 9f;
            plateClip = MakeClip(true);
            exposedClip = MakeClip(false);
            for (int i = 0; i < strokes.Length; i++)
            {
                var stroke = new GameObject("След").AddComponent<LineRenderer>();
                stroke.transform.SetParent(node.transform, false);
                stroke.sharedMaterial = material;
                stroke.positionCount = 2;
                stroke.useWorldSpace = true;
                stroke.generateLightingData = true;
                stroke.enabled = false;
                strokes[i] = stroke;
            }
        }

        // A wound stays on the struck part and follows it until the actor is reset.
        public void Mark(Transform part, Vector3 point, Vector3 normal)
        {
            if (!woundMaterial)
            {
                woundMaterial = new Material(material);
                woundMaterial.SetColor("_BaseColor", new Color(.30f, .015f, .01f));
            }
            var mark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mark.name = "Рана";
            var collider = mark.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
            mark.GetComponent<MeshRenderer>().sharedMaterial = woundMaterial;
            mark.transform.SetPositionAndRotation(point + normal * .002f, Quaternion.LookRotation(normal));
            mark.transform.localScale = new Vector3(.028f, .028f, .008f);
            mark.transform.SetParent(part, true);
        }

        public void Play(Vector3 hitPoint, Vector3 normal, bool armored)
        {
            point = hitPoint;
            surfaceNormal = normal;
            var axis = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) < .9f ? Vector3.up : Vector3.right;
            tangent = Vector3.Cross(normal, axis).normalized;
            bitangent = Vector3.Cross(normal, tangent);
            plate = armored;
            started = Time.unscaledTime;
            material.SetColor("_BaseColor", plate ? new Color(1f, .66f, .20f) : new Color(.82f, .79f, .68f));
            source.transform.position = point;
            source.PlayOneShot(plate ? plateClip : exposedClip, .67f);
            Draw();
        }

        public void Draw()
        {
            float progress = (Time.unscaledTime - started) / Duration;
            for (int i = 0; i < strokes.Length; i++)
            {
                var stroke = strokes[i];
                stroke.enabled = progress < 1f && (plate || i < 3);
                if (!stroke.enabled) continue;
                float angle = i * 1.71f + .3f;
                var outwards = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
                var travel = outwards * (plate ? .12f : .059f) + surfaceNormal * .055f;
                var start = point + surfaceNormal * .02f + travel * progress;
                stroke.widthMultiplier = (plate ? .014f : .019f) * (1f - progress);
                stroke.SetPosition(0, start);
                stroke.SetPosition(1, start + travel * (plate ? .58f : .36f));
            }
        }

        static AudioClip MakeClip(bool plate)
        {
            const int rate = 22050;
            var samples = new float[plate ? 4000 : 2800];
            var noise = new System.Random(plate ? 101 : 202);
            float smoothed = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float attack = Mathf.Min(1f, i / 12f);
                float r = (float)(noise.NextDouble() * 2 - 1);
                smoothed += .27f * (r - smoothed);
                float signal = plate
                    ? .42f * r * Mathf.Exp(-t * 118f)
                        + .22f * Mathf.Sin(t * 2f * Mathf.PI * 1060f) * Mathf.Exp(-t * 29f)
                        + .20f * Mathf.Sin(t * 2f * Mathf.PI * 440f) * Mathf.Exp(-t * 46f)
                    : .29f * smoothed * Mathf.Exp(-t * 79f)
                        + .56f * Mathf.Sin(t * 2f * Mathf.PI * 125f) * Mathf.Exp(-t * 47f);
                samples[i] = attack * signal * Mathf.Min(1f, (samples.Length - i - 1) / 100f);
            }
            var clip = AudioClip.Create(plate ? "Удар в плиту" : "Удар в открытую часть",
                samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(plateClip);
            UnityEngine.Object.Destroy(exposedClip);
            if (woundMaterial) UnityEngine.Object.Destroy(woundMaterial);
        }
    }
}
