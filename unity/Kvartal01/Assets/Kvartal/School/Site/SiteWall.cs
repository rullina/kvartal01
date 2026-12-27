using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using UnityEngine;
using Mathf = UnityEngine.Mathf;
using Cells = Kvartal.School.Destruction;

namespace Kvartal.School.Site
{
    /// <summary>
    /// A marked wall. The transform is at one bottom end, +X runs along the wall and +Z faces outside.
    /// Damage stages: intact, cracked, crumbling, hole. Fire leaves charred cells.
    /// </summary>
    public sealed class SiteWall : MonoBehaviour
    {
        public float length = 4f, height = 2.5f, thickness = .2f;
        /// <summary>x is metres along the wall, y is metres above its base.</summary>
        public UnityEngine.Rect[] openings = new UnityEngine.Rect[0];
        /// <summary>Intact, cracked, crumbling, charred.</summary>
        public Material[] finishes;

        public UnitySchoolWallBehaviour Body { get; private set; }
        public SchoolWall Model => Body ? Body.Wall : null;

        DestructionSite site;
        Mesh mesh;
        MeshRenderer view;
        bool dirty;
        const float BrickTile = 1.6f;

        public void Build(DestructionSite owner)
        {
            if (Body) return;
            site = owner;
            Vector3 a = transform.position, b = a + transform.right * length;
            var holes = new List<Cells.Rect>();
            foreach (var r in openings) holes.Add(new Cells.Rect(r.x, a.y + r.y, r.width, r.height));
            var model = SchoolWall.Make(new Cells.Vec2(a.x, -a.z), new Cells.Vec2(b.x, -b.z), a.y, a.y + height,
                thickness, holes, DestructionAxes.ToGodot(transform.forward), owner.Debris,
                new SeededRandom((ulong)(Mathf.Abs(a.x * 977f + a.z * 131f) + 1f)));

            var child = new GameObject("Breakable cells");
            child.transform.SetParent(transform, false);
            child.AddComponent<BulletSurface>().surface = SurfaceKinds.Brick;
            mesh = new Mesh { name = name + " cells" };
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = child.AddComponent<MeshRenderer>();
            child.AddComponent<SiteWallImpact>().wall = this;
            Body = child.AddComponent<UnitySchoolWallBehaviour>();
            Body.Bind(model, null, owner.Effects, owner.Debris);
            Body.Rebuilt += _ => dirty = true;
            Body.Struck += info =>
            {
                dirty = true;
                var at = UnityAxes.ToUnity(info.Position);
                owner.Effects.SpawnDust(at, .15f);
                Services.Sfx.Impact(info.Position, SurfaceKinds.Brick);
            };
            Redraw();
        }

        void LateUpdate()
        {
            if (dirty) Redraw();
        }

        /// <summary>A vehicle hit breaks cells around the contact point.</summary>
        public void Ram(Vector3 point, float speed)
        {
            if (Model == null) return;
            int removed = Model.Blast(DestructionAxes.ToGodot(point), Mathf.Clamp(speed * .1f, .5f, 1.4f), speed * .4f);
            if (removed > 0) site.Effects.SpawnDust(point, 1f);
        }

        internal void Scorch(Vector3 point, float loss)
        {
            if (Model == null) return;
            Vec3 local = Model.ToLocal(DestructionAxes.ToGodot(point));
            // SchoolWall.Scorch projects any point onto the wall plane, so filter far fires here.
            if (Mathf.Abs(local.Z) > .9f || local.X < -.6f || local.X > Model.Length + .6f ||
                local.Y < Model.Y0 - .6f || local.Y > Model.Y1 + .6f) return;
            if (Body.Scorch(point, loss)) return;
            dirty = true;
        }

        /// <summary>Stage of one cell: 0 intact, 1 cracked, 2 crumbling, 3 charred.</summary>
        public int Stage(int index) => Model.Soot[index] > .3f ? 3 : Model.Hp[index] > .67f ? 0 : Model.Hp[index] > .34f ? 1 : 2;

        public void Redraw()
        {
            dirty = false;
            var w = Model;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var parts = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            float half = w.Thick * .5f;

            void Quad(List<int> into, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int start = points.Count;
                foreach (var p in new[] { a, b, c, d })
                {
                    points.Add(p);
                    normals.Add(normal);
                    uv.Add((Mathf.Abs(normal.y) > .5f ? new Vector2(p.x, p.z)
                        : Mathf.Abs(normal.x) > .5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / BrickTile);
                }
                into.Add(start); into.Add(start + 1); into.Add(start + 2);
                into.Add(start); into.Add(start + 2); into.Add(start + 3);
            }

            bool Solid(int i, int j) => i >= 0 && j >= 0 && i < w.Nu && j < w.Nv && w.Alive[j * w.Nu + i] != 0;

            for (int j = 0; j < w.Nv; j++)
                for (int i = 0; i < w.Nu; i++)
                {
                    if (!Solid(i, j)) continue;
                    var into = parts[Stage(j * w.Nu + i)];
                    float x0 = w.Us[i], x1 = w.Us[i + 1], y0 = w.Vs[j], y1 = w.Vs[j + 1];
                    Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
                    Quad(into, P(x0, y0, -half), P(x0, y1, -half), P(x1, y1, -half), P(x1, y0, -half), Vector3.back);
                    Quad(into, P(x1, y0, half), P(x1, y1, half), P(x0, y1, half), P(x0, y0, half), Vector3.forward);
                    if (!Solid(i - 1, j)) Quad(into, P(x0, y0, half), P(x0, y1, half), P(x0, y1, -half), P(x0, y0, -half), Vector3.left);
                    if (!Solid(i + 1, j)) Quad(into, P(x1, y0, -half), P(x1, y1, -half), P(x1, y1, half), P(x1, y0, half), Vector3.right);
                    if (!Solid(i, j + 1)) Quad(into, P(x0, y1, -half), P(x0, y1, half), P(x1, y1, half), P(x1, y1, -half), Vector3.up);
                    if (!Solid(i, j - 1)) Quad(into, P(x0, y0, half), P(x0, y0, -half), P(x1, y0, -half), P(x1, y0, half), Vector3.down);
                }

            var used = new List<List<int>>();
            var materials = new List<Material>();
            for (int s = 0; s < parts.Length; s++)
                if (parts[s].Count > 0)
                {
                    used.Add(parts[s]);
                    materials.Add(finishes != null && finishes.Length > s ? finishes[s] : null);
                }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = used.Count;
            for (int s = 0; s < used.Count; s++) mesh.SetTriangles(used[s], s);
            mesh.RecalculateTangents();
            view.sharedMaterials = materials.ToArray();
        }
    }

    /// <summary>Receives the car collision on the wall colliders.</summary>
    public sealed class SiteWallImpact : MonoBehaviour
    {
        public SiteWall wall;

        void OnCollisionEnter(Collision collision)
        {
            var body = collision.rigidbody;
            float speed = collision.relativeVelocity.magnitude;
            if (body && body.mass > 300f && speed > 4f && collision.contactCount > 0)
                wall.Ram(collision.GetContact(0).point, speed);
        }
    }
}
