using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoPistol
{
    // One instance owns each mark group and its generated materials.
    public sealed class D1Impact : MonoBehaviour
    {
        const int Limit = 24;
        readonly Queue<GameObject> marks = new Queue<GameObject>();
        readonly Material[] materials = new Material[3];

        // A marked crate handles its own hit. The same contact must never also play a generic impact.
        public static void PlayContact(BulletHitInfo info, string surface)
        {
            if (surface == SurfaceKinds.Wood && (info.Source == "arrow" || info.Source == "bolt"))
            {
                string key = info.Source == "arrow" ? "arrow_wood" : "bolt_wood";
                if (Services.Sfx.HasClip(key) && Services.Sfx.PlayAt(key, info.Position, -4f) != null) return;
            }
            Services.Sfx.Impact(info.Position, surface);
        }

        public void Show(BulletHitInfo info, string surface) => Show(info, surface, true);

        public void Show(BulletHitInfo info, string surface, bool withSound)
        {
            if (info == null || info.Source == "knife") return;
            if (withSound) PlayContact(info, surface);
            var position = UnityAxes.ToUnity(info.Position);
            var normal = UnityAxes.ToUnity(info.Normal).normalized;
            if (normal.sqrMagnitude < 0.1f) normal = Vector3.up;
            int style = surface == SurfaceKinds.Metal ? 2 : surface == SurfaceKinds.Wood ? 1 : 0;
            var material = GetMaterial(style);
            if (material == null) return;

            var host = ((info.Collider as D1Session.RangeCollider)?.Contact ?? info.Collider as UnityBulletCollider)?.Collider;
            var mark = new GameObject("D1 impact mark");
            mark.transform.SetPositionAndRotation(position + normal * 0.008f, Quaternion.LookRotation(normal));
            mark.transform.SetParent(host != null ? host.transform : transform, true);
            // The tiny flattened ellipsoid is visible from either side. No colliders enter the scene.
            var smudge = MeshObject(mark.transform, PrimitiveType.Sphere, material);
            smudge.transform.localScale = style == 1 ? new Vector3(0.055f, 0.025f, 0.009f)
                : style == 2 ? new Vector3(0.027f, 0.021f, 0.008f)
                : new Vector3(0.043f, 0.038f, 0.010f);
            marks.Enqueue(mark);
            while (marks.Count > Limit) Remove(marks.Dequeue());

            var debris = new GameObject("D1 impact particles");
            debris.transform.SetParent(mark.transform, false);
            var emitter = debris.AddComponent<ParticleSystem>();
            emitter.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = emitter.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = style == 2 ? 0.12f : 0.27f;
            main.startSpeed = style == 2 ? 1.8f : 0.65f;
            main.startSize = style == 2 ? 0.012f : 0.024f;
            main.gravityModifier = style == 0 ? 0.08f : 0.40f;
            main.maxParticles = 12;
            var emission = emitter.emission;
            emission.enabled = false;
            var shape = emitter.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = style == 0 ? 56f : 28f;
            shape.radius = 0.004f;
            var renderer = debris.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = style == 2 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            emitter.Play();
            emitter.Emit(style == 2 ? 9 : 6);
            Destroy(debris, 0.55f);
        }

        static GameObject MeshObject(Transform parent, PrimitiveType shape, Material material)
        {
            var obj = GameObject.CreatePrimitive(shape);
            var collider = obj.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            obj.transform.SetParent(parent, false);
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            return obj;
        }

        Material GetMaterial(int style)
        {
            if (materials[style] != null) return materials[style];
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader == null) return null;
            var material = new Material(shader);
            var color = style == 2 ? new Color(0.91f, 0.65f, 0.25f) : style == 1
                ? new Color(0.34f, 0.19f, 0.09f) : new Color(0.26f, 0.25f, 0.23f);
            material.color = color;
            return materials[style] = material;
        }

        static void Remove(GameObject obj)
        {
            if (obj == null) return;
            obj.SetActive(false);
            Destroy(obj);
        }

        public void ClearMarks()
        {
            while (marks.Count > 0) Remove(marks.Dequeue());
        }

        void OnDestroy()
        {
            ClearMarks();
            foreach (var material in materials)
                if (material != null) Destroy(material);
        }
    }
}
