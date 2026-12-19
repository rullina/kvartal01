using System.Collections.Generic;
using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using Kvartal.School.Fracture;
using UnityEngine;
using DestructionVec2 = Kvartal.School.Destruction.Vec2;
using Mathf = UnityEngine.Mathf;

namespace Kvartal.SandboxPhysics
{
    // A standalone pane. Origin is the bottom of the frame; place at sill height.
    public sealed class SandboxWindow : MonoBehaviour, IDestructionEffectsSink
    {
        public TextAsset materials, glass, furniture;
        [Min(0.1f)] public float width = 1.5f, height = 1.8f;
        [Range(0, 32)] public int debrisLimit = 24;
        public float floorOffset = -0.9f;
        public Material frameMaterial, glassMaterial, shardMaterial;

        readonly List<GameObject> debris = new List<GameObject>();
        UnityGlassPaneBehaviour adapter;
        IFractureProvider provider;
        Transform paneRoot;
        int requestedShards;
        float cleanupSeconds;
        public UnityGlassPaneBehaviour Adapter => adapter;
        public int ActiveDebrisCount => debris.Count;

        void Awake()
        {
            if (!materials || !glass || !furniture)
                throw new System.InvalidOperationException("SandboxWindow: missing Fracture data");
            var glassData = JsonUtility.FromJson<GlassFile>(glass.text);
            var catalog = new FractureCatalog(JsonUtility.FromJson<MaterialsFile>(materials.text),
                glassData, JsonUtility.FromJson<FurnitureFile>(furniture.text));
            var stageSet = catalog.StageSet(catalog.Material(DestructionAxes.GlassWindowMaterialId).stage_set);
            foreach (var stage in stageSet.stages)
                if (stage.id == "shattered")
                    foreach (var effect in stage.effects)
                        if (effect.name == "glass_shards_large" || effect.name == "glass_shards_small")
                            requestedShards += effect.amount;
            cleanupSeconds = (float)glassData.particle_cleanup_s;
            provider = new DataFractureProvider(catalog);
            float edge = 0.06f;
            Box("Left jamb", new Vector3(-width/2-edge/2,height/2,0), new Vector3(edge,height+2*edge,.12f), frameMaterial);
            Box("Right jamb", new Vector3(width/2+edge/2,height/2,0), new Vector3(edge,height+2*edge,.12f), frameMaterial);
            Box("Sill", new Vector3(0,-edge/2,0), new Vector3(width,edge,.12f), frameMaterial);
            Box("Header", new Vector3(0,height+edge/2,0), new Vector3(width,edge,.12f), frameMaterial);
            paneRoot = new GameObject("Glass target").transform;
            paneRoot.SetParent(transform,false);
            paneRoot.localPosition = Vector3.up * (height/2);
            adapter = paneRoot.gameObject.AddComponent<UnityGlassPaneBehaviour>();
            var collider = paneRoot.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(width,height,.018f);
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Intact glass";
            visual.transform.SetParent(paneRoot,false);
            visual.transform.localScale = collider.size;
            visual.GetComponent<Collider>().enabled = false;
            visual.GetComponent<Renderer>().sharedMaterial = glassMaterial;
            adapter.paneVisual = visual;
            adapter.paneCollider = collider;
            ResetState();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(Vector3.up*(height/2),new Vector3(width+.12f,height+.12f,.12f));
        }

        void Box(string label, Vector3 center, Vector3 size, Material material)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = label;
            obj.layer = DestructionAxes.WorldLayer;
            obj.transform.SetParent(transform,false);
            obj.transform.localPosition = center;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = material;
        }

        public void ResetState()
        {
            ClearDebris();
            elapsed = 0;
            if (!adapter) return;
            var center = transform.TransformPoint(Vector3.up * (height/2));
            var basis = new Basis3(DestructionAxes.ToGodot(transform.right),
                DestructionAxes.ToGodot(transform.up), DestructionAxes.ToGodot(transform.forward));
            adapter.Bind(new GlassPane
            {
                Position = DestructionAxes.ToGodot(center), Basis = basis,
                Size = new DestructionVec2(width,height),
                Inward = DestructionAxes.ToGodot(transform.forward),
                FloorY = transform.position.y + floorOffset
            }, provider, this);
        }

        void ClearDebris()
        {
            foreach (var piece in debris)
                if (piece) { piece.SetActive(false); Destroy(piece); }
            debris.Clear();
        }

        void OnDestroy() => ClearDebris();

        public void SpawnGlassShatter(Vector3 position, GlassShatter shatter, Vector3[] floorTriangles)
        {
            // Use the adapter's existing shatter direction and particle sizes. Only a
            // small bounded sample gets physical bodies; no permanent floor decal.
            elapsed = 0;
            var random = new System.Random(4099);
            float Range(float a, float b) => a + (b-a)*(float)random.NextDouble();
            var direction = DestructionAxes.ToUnity(shatter.Direction);
            int count = Mathf.Min(requestedShards, Mathf.Clamp(debrisLimit, 0, 32));
            for (int i = 0; i < count; i++)
            {
                var spec = shatter.Particles[i % shatter.Particles.Length];
                var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name = "Sandbox glass shard";
                piece.layer = DestructionAxes.DebrisLayer;
                piece.transform.SetParent(transform,true);
                piece.transform.position = position + transform.right*Range(-width*.45f,width*.45f)
                    + transform.up*Range(-height*.45f,height*.45f);
                piece.transform.rotation = Quaternion.Euler(Range(0,180),Range(0,180),Range(0,180));
                piece.transform.localScale = new Vector3(spec.QuadW,spec.QuadH,.012f);
                piece.GetComponent<Renderer>().sharedMaterial = shardMaterial;
                var body = piece.AddComponent<Rigidbody>();
                body.mass = .07f;
                body.linearDamping = .25f;
                body.angularDamping = .5f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.linearVelocity = direction*Range(spec.VelMin, Mathf.Min(spec.VelMax,3f))
                    + transform.right*Range(-1f,1f) + Vector3.up*Range(.2f,1.2f);
                body.angularVelocity = new Vector3(Range(-5,5),Range(-5,5),Range(-5,5));
                debris.Add(piece);
            }
        }

        void Update()
        {
            // Reclaim expired bodies even if no reset occurs.
            if (debris.Count == 0) return;
            if (adapter && adapter.Broken) elapsed += Time.deltaTime;
            if (elapsed >= cleanupSeconds) { ClearDebris(); elapsed = 0; }
        }
        float elapsed;

        public void SpawnDust(Vector3 position, float radius) { }
        public void SpawnSplinters(Vector3 position, int count) { }
        public void PlaySound(string name, float db, Vector3 position) { }
        public void EmitFractureEvent(FractureEvent ev, Vector3 position) { }
    }
}
