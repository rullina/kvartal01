using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.School.Site
{
    /// <summary>
    /// A marked window centred on the transform, +Z facing outside. A bullet or blast breaks it once.
    /// Facade windows have no own intact glass: the painted window shows until the pane breaks.
    /// </summary>
    public sealed class SiteWindow : MonoBehaviour
    {
        public Vector2 size = new Vector2(1.4f, 1.2f);
        public bool facade;
        public Material glass, hole;
        /// <summary>Fire room that gets a draft when this window breaks. Empty outdoors.</summary>
        public string fireRoom = "";

        public UnityGlassPaneBehaviour Glass { get; private set; }
        public bool Broken => Glass && Glass.Broken;

        public void Build(DestructionSite site)
        {
            if (Glass) return;
            var pane = new GameObject("Window pane");
            pane.transform.SetParent(transform, false);
            pane.AddComponent<BulletSurface>().surface = SurfaceKinds.Glass;
            var box = pane.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x, size.y, .02f);

            GameObject intact = null;
            if (!facade)
            {
                intact = GameObject.CreatePrimitive(PrimitiveType.Cube);
                intact.name = "Intact glass";
                intact.layer = DestructionAxes.WorldLayer;
                intact.transform.SetParent(pane.transform, false);
                intact.transform.localScale = box.size;
                Remove(intact.GetComponent<Collider>());
                Visual(intact.GetComponent<MeshRenderer>(), glass);
            }

            var broken = new GameObject("Broken glass");
            broken.transform.SetParent(pane.transform, false);
            if (facade) Mesh(broken.transform, "Dark room", DarkQuad(), hole, -.008f);
            Mesh(broken.transform, "Jagged rim", Rim(), glass, 0f);
            broken.SetActive(false);

            Glass = pane.AddComponent<UnityGlassPaneBehaviour>();
            Glass.paneCollider = box;
            Glass.paneVisual = intact;
            Glass.Bind(new GlassPane
            {
                Position = DestructionAxes.ToGodot(transform.position),
                Basis = new Basis3(DestructionAxes.ToGodot(transform.right),
                    DestructionAxes.ToGodot(transform.up), DestructionAxes.ToGodot(transform.forward)),
                Size = new Kvartal.School.Destruction.Vec2(size.x, size.y),
                Inward = DestructionAxes.ToGodot(-transform.forward),
                FloorY = 0f
            }, null, site.Effects);
            Glass.StageChanged += _ =>
            {
                broken.SetActive(true);
                if (fireRoom.Length > 0) site.Fire.Draft(fireRoom, transform.forward);
                GameEvents.Publish(new GlassShattered(UnityAxes.ToCore(transform.position)));
            };
        }

        void Mesh(Transform parent, string label, Mesh mesh, Material material, float depth)
        {
            var item = new GameObject(label);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = new Vector3(0f, 0f, depth);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            Visual(item.AddComponent<MeshRenderer>(), material);
        }

        static void Visual(MeshRenderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void Remove(Object item)
        {
            if (Application.isPlaying) Destroy(item); else DestroyImmediate(item);
        }

        Mesh DarkQuad()
        {
            float x = size.x * .47f, y = size.y * .46f;
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-x, -y), new Vector3(-x, y), new Vector3(x, y), new Vector3(x, -y) },
                // Seen from +Z (outside).
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>Shards left in the frame: irregular triangles along all four edges, visible from both sides.</summary>
        Mesh Rim()
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            var random = new System.Random(Mathf.RoundToInt(transform.position.x * 71f + transform.position.y * 13f));
            var corners = new[]
            {
                new Vector2(-size.x, -size.y) * .5f, new Vector2(size.x, -size.y) * .5f,
                new Vector2(size.x, size.y) * .5f, new Vector2(-size.x, size.y) * .5f
            };
            for (int side = 0; side < 4; side++)
            {
                Vector2 a = corners[side], b = corners[(side + 1) % 4];
                int count = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / .22f));
                for (int i = 0; i < count; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)count), q = Vector2.Lerp(a, b, (i + 1f) / count);
                    float reach = .03f + (float)random.NextDouble() * Mathf.Min(size.x, size.y) * .24f;
                    Vector2 tip = Vector2.Lerp(p, q, (float)random.NextDouble());
                    tip = Vector2.MoveTowards(tip, Vector2.zero, reach);
                    int k = points.Count;
                    points.Add(p); points.Add(q); points.Add(tip);
                    triangles.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 1 });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
