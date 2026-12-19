using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using Kvartal.School.Fracture;
using UnityEngine;
using UnityEngine.Rendering;
using Mathf = UnityEngine.Mathf;

namespace Kvartal.DemoReactions
{
    // Adapted from SandboxWindow (#115/#132). The anchor is at the bottom of the glass.
    // The jambs are siblings of the target so a hit on metal cannot break the pane.
    [DisallowMultipleComponent]
    public sealed class DemoPane : MonoBehaviour, IDestructionEffectsSink
    {
        [SerializeField] TextAsset materials, glass, furniture;
        [SerializeField] Material frameMaterial, glassMaterial, shardMaterial;
        [SerializeField, Range(0, GlassFragments.Limit)] int debrisLimit = 24;
        const float Edge = .06f;

        public UnityGlassPaneBehaviour Glass { get; private set; }
        public bool Broken => Glass && Glass.Broken;
        public int ActiveShards => fragments?.Count ?? 0;
        public Vector3 Center => transform.TransformPoint(Vector3.up * (height / 2));
        public event Action<Vector3> Shattered;

        IFractureProvider provider;
        GlassFragments fragments;
        float width, height, lifetime, elapsed;
        bool sounded;

        void Awake() => Initialize();

        public void Initialize()
        {
            if (Glass) return;
            if (!materials || !glass || !furniture || !glassMaterial || !shardMaterial || !frameMaterial)
                throw new InvalidOperationException("D2Window requires fracture data and all three materials.");

            var data = JsonUtility.FromJson<GlassFile>(glass.text);
            var catalog = new FractureCatalog(JsonUtility.FromJson<MaterialsFile>(materials.text),
                data, JsonUtility.FromJson<FurnitureFile>(furniture.text));
            provider = new DataFractureProvider(catalog);
            width = (float)data.default_width;
            height = (float)data.default_height;
            lifetime = (float)data.particle_cleanup_s;
            fragments = new GlassFragments(transform, shardMaterial);
            foreach (int side in new[] { -1, 1 })
            {
                Frame(new Vector3(side * (width + Edge) / 2, height / 2, 0), new Vector3(Edge, height + 2 * Edge, .12f));
                Frame(new Vector3(0, height / 2 + side * (height + Edge) / 2, 0), new Vector3(width, Edge, .12f));
            }

            var target = new GameObject("Glass target");
            target.transform.SetParent(transform, false);
            target.AddComponent<BulletSurface>().surface = SurfaceKinds.Glass;
            Glass = target.AddComponent<UnityGlassPaneBehaviour>();
            var box = target.AddComponent<BoxCollider>();
            box.size = new Vector3(width, height, .018f);
            Glass.paneCollider = box;
            var sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheet.name = "Intact glass";
            sheet.layer = DestructionAxes.WorldLayer;
            sheet.transform.SetParent(target.transform, false);
            sheet.transform.localScale = box.size;
            sheet.GetComponent<Collider>().enabled = false;
            sheet.GetComponent<Renderer>().sharedMaterial = glassMaterial;
            sheet.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Glass.paneVisual = sheet;
            ResetPane();
        }

        void Frame(Vector3 center, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = "Window frame";
            part.layer = DestructionAxes.WorldLayer;
            part.transform.SetParent(transform, false);
            part.transform.localPosition = center;
            part.transform.localScale = size;
            part.AddComponent<BulletSurface>().surface = SurfaceKinds.Metal;
            part.GetComponent<Renderer>().sharedMaterial = frameMaterial;
        }

        public void ResetPane()
        {
            if (!Glass) { Initialize(); return; }
            fragments.Clear();
            elapsed = 0;
            sounded = false;
            Glass.Bind(new GlassPane
            {
                Position = DestructionAxes.ToGodot(Center),
                Basis = new Basis3(DestructionAxes.ToGodot(transform.right),
                    DestructionAxes.ToGodot(transform.up), DestructionAxes.ToGodot(transform.forward)),
                Size = new Kvartal.School.Destruction.Vec2(width, height),
                Inward = DestructionAxes.ToGodot(-transform.forward),
                FloorY = transform.position.y - .9f
            }, provider, this);
        }

        void Update() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            if (!Broken || elapsed >= lifetime) return;
            elapsed += Mathf.Max(0, dt);
            if (elapsed >= lifetime) fragments.Clear();
        }

        void OnDisable() => fragments?.Clear();
        void OnDestroy() => fragments?.Dispose();

        void IDestructionEffectsSink.SpawnGlassShatter(Vector3 position, GlassShatter shatter, Vector3[] floorTriangles)
        {
            // The bay has a sill and a recess. Let actual colliders determine resting height.
            fragments.Spawn(position, width, height, shatter, debrisLimit);
        }

        void IDestructionEffectsSink.PlaySound(string name, float db, Vector3 at)
        {
            // Both the fracture catalog and the adapter's fallback use the old "glass" key.
            // Catalog events use the contact point. 05 requires the window center in Contracts axes.
            if (sounded || !Broken || name != "glass") return;
            sounded = true;
            var center = Center;
            Services.Sfx.PlayAt("glass_break", UnityAxes.ToCore(center), db);
            GameEvents.Publish(new GlassShattered(UnityAxes.ToCore(center)));
            Shattered?.Invoke(center);
        }

        void IDestructionEffectsSink.EmitFractureEvent(FractureEvent ev, Vector3 at)
        {
            if (ev.Name == "glass_shards_small" && Application.isPlaying)
                fragments.Spray(at, ev.Amount, (float)ev.Lifetime);
        }

        void IDestructionEffectsSink.SpawnDust(Vector3 position, float radius) { }
        void IDestructionEffectsSink.SpawnSplinters(Vector3 position, int count) { }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(Vector3.up * .9f, new Vector3(1.62f, 1.92f, .12f));
        }
    }
}
