using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.ActorView;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // Brief fictional test-contact effects, emitted only after a confirmed native strike.
    internal sealed class RoomHitFeedback : IDisposable
    {
        const float Duration = .23f;
        readonly LineRenderer[] strokes = new LineRenderer[12];
        readonly AudioSource source;
        readonly Material material;
        readonly AudioClip plateClip;
        readonly AudioClip exposedClip;
        const int MaxMarks = 90;
        readonly List<(GameObject node, Material material, Mesh mesh)> marks = new List<(GameObject, Material, Mesh)>();
        readonly Transform root;
        Texture2D woundTexture;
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
            root = parent;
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

        // Round wounds that follow the skin, drops on the floor, and a spray of blood.
        public void Bleed(ArsaModelView model, SkinHit hit, Vector3 direction, bool through)
        {
            if (!woundTexture) woundTexture = WoundArt.Texture();
            Stick(model, hit, hit.Normal, .085f);
            // A bullet leaves a wider wound on the far side of a limb or the trunk.
            if (through && model.TrySkin(hit.Point + direction * .025f, direction, .34f, out var exit))
                Stick(model, exit, -exit.Normal, .11f);
            Drop(hit.Point + direction * .12f);
        }

        void Stick(ArsaModelView model, SkinHit hit, Vector3 outward, float radius)
        {
            var material = WoundArt.Material(woundTexture);
            material.SetFloat("_Born", Time.timeSinceLevelLoad);
            var patch = model.Patch(hit, outward, radius, material);
            if (patch) Keep(patch.gameObject, material, patch.sharedMesh);
            else UnityEngine.Object.Destroy(material);
        }

        void Drop(Vector3 above)
        {
            var drop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            drop.name = "Капли крови";
            var collider = drop.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
            var material = WoundArt.Material(woundTexture);
            material.SetFloat("_Born", Time.timeSinceLevelLoad + .35f);
            drop.GetComponent<MeshRenderer>().sharedMaterial = material;
            float turn = (marks.Count * 137.5f) % 360f;
            drop.transform.SetPositionAndRotation(new Vector3(above.x, .003f + .00002f * marks.Count, above.z),
                Quaternion.Euler(90f, turn, 0f));
            drop.transform.localScale = Vector3.one * (.14f + .02f * (marks.Count % 5));
            drop.transform.SetParent(root, true);
            Keep(drop, material, null);
        }

        void Keep(GameObject node, Material material, Mesh mesh)
        {
            marks.Add((node, material, mesh));
            if (marks.Count <= MaxMarks) return;
            Release(marks[0]);
            marks.RemoveAt(0);
        }

        static void Release((GameObject node, Material material, Mesh mesh) mark)
        {
            if (mark.node) UnityEngine.Object.Destroy(mark.node);
            if (mark.material) UnityEngine.Object.Destroy(mark.material);
            if (mark.mesh) UnityEngine.Object.Destroy(mark.mesh);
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
            material.SetColor("_BaseColor", plate ? new Color(1f, .66f, .20f) : new Color(.45f, .02f, .012f));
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
                // Blood sprays in more drops than plate dust and starts to fall.
                stroke.enabled = progress < 1f && (!plate || i < 4);
                if (!stroke.enabled) continue;
                float angle = i * 1.71f + .3f;
                var outwards = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
                float reach = plate ? 1f : .45f + .11f * (i % 6);
                var travel = (outwards * (plate ? .12f : .10f) + surfaceNormal * (plate ? .055f : .09f)) * reach;
                var fall = Vector3.down * (plate ? 0f : .09f * progress * progress);
                var start = point + surfaceNormal * .02f + travel * progress + fall;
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
            foreach (var mark in marks) Release(mark);
            marks.Clear();
            if (woundTexture) UnityEngine.Object.Destroy(woundTexture);
        }
    }
}
