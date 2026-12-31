using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoReactions;
using UnityEngine;

namespace Kvartal.DemoRange
{
    [DisallowMultipleComponent]
    public sealed class CourtyardDestruction : MonoBehaviour
    {
        readonly DemoPane[] windows = new DemoPane[2];
        readonly GameObject[] rims = new GameObject[2];
        Mesh rimMesh;
        readonly CourtyardBreakable[] walls = new CourtyardBreakable[2];
        readonly CourtyardBreakable[] props = new CourtyardBreakable[3];
        readonly CourtyardBreakable[] sheets = new CourtyardBreakable[2];
        readonly CourtyardBoxPush[] pushes = new CourtyardBoxPush[2];
        CourtyardSchoolShell shell;
        Transform additions;
        Material trim, outdoorWood, outdoorBrick, joint;
        Material Brick => shell != null ? shell.Brick : outdoorBrick;
        static readonly Color Ochre = new Color(1f, .57f, .09f);
        static readonly Color Charcoal = new Color(.10f, .08f, .065f);

        public CourtyardBreakable Divider { get; private set; }
        public CourtyardBreakable Wood { get; private set; }
        public IReadOnlyList<DemoPane> Windows => windows;
        public IReadOnlyList<CourtyardBreakable> Walls => walls;
        public IReadOnlyList<CourtyardBreakable> Props => props;
        public event Action<CourtyardBreakable, DamageInfo> PropHit;
        internal CourtyardDebris Chips { get; private set; }

        public static CourtyardDestruction Install(Transform yard, Transform feet)
        {
            if (!yard || !feet) throw new ArgumentNullException(!yard ? nameof(yard) : nameof(feet));
            if (yard.TryGetComponent<CourtyardDestruction>(out var installed)) return installed;
            var school = yard.Find("School");
            var crate = school ? school.Find("Movable crate") : null;
            var prefab = Resources.Load<GameObject>("D2Window");
            if (!crate || !crate.GetComponent<Rigidbody>() || !crate.GetComponent<BoxCollider>() ||
                !crate.GetComponent<Renderer>() || !prefab || !prefab.GetComponent<DemoPane>())
                throw new InvalidOperationException("D08 requires the school crate and D2Window prefab.");

            var shell = new CourtyardSchoolShell(school);
            var result = yard.gameObject.AddComponent<CourtyardDestruction>();
            result.shell = shell;
            result.additions = Node(school, "Marked sections", Vector3.zero);
            result.Chips = result.additions.gameObject.AddComponent<CourtyardDebris>();
            result.trim = crate.GetComponent<Renderer>().sharedMaterial;
            for (int i = 0; i < 2; i++)
            {
                int sign = 2 * i - 1;
                result.windows[i] = result.Bay(prefab, sign);
                result.rims[i] = result.GlassEdge(result.windows[i]);
                result.walls[i] = result.Pier(sign);
                var copy = Instantiate(crate, result.additions, false);
                copy.name = "Supply crate " + (i + 1);
                copy.localPosition = new Vector3(1f + .8f * i, .30f, -2.26f);
                result.props[i + 1] = result.Crate(copy);
                var push = result.pushes[i] = feet.gameObject.AddComponent<CourtyardBoxPush>();
                push.Box = copy.GetComponent<Rigidbody>();
            }
            // Clone before adding runtime marks and hit receivers to the original.
            result.props[0] = result.Crate(crate);
            // East of the driving line and camera sweep, away from the squad and school routes.
            var divider = Node(result.additions, "Parking divider", Vector3.zero);
            divider.SetPositionAndRotation(yard.TransformPoint(new Vector3(3.45f, 0, -3.5f)), yard.rotation);
            result.Divider = result.Panel(divider, 2.8f);
            shell.Replace();
            Physics.SyncTransforms();
            return result;
        }

        // Portable fixtures. They never replace an actual Tavda window, building or collision surface.
        public static CourtyardDestruction InstallStand(Transform site, Transform feet)
        {
            if (!site || !feet) throw new ArgumentNullException(!site ? nameof(site) : nameof(feet));
            if (site.TryGetComponent<CourtyardDestruction>(out var installed)) return installed;
            var prefab = Resources.Load<GameObject>("D2Window");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader || !prefab || !prefab.GetComponent<DemoPane>())
                throw new InvalidOperationException("The materials stand requires URP/Lit and D2Window.");
            var result = site.gameObject.AddComponent<CourtyardDestruction>();
            result.additions = site;
            result.Chips = site.gameObject.AddComponent<CourtyardDebris>();
            result.joint = new Material(shader);
            result.joint.SetColor("_BaseColor", Charcoal);
            result.trim = result.outdoorWood = new Material(shader);
            result.trim.SetColor("_BaseColor",new Color(.54f,.31f,.13f));
            result.outdoorBrick = new Material(shader);
            result.outdoorBrick.SetColor("_BaseColor",new Color(.52f,.25f,.15f));
            for (int i=0;i<2;i++)
            {
                var frame = Node(site, "Window sample", new Vector3((i==0?-1f:1f),0,-3));
                var pane = Instantiate(prefab,frame.TransformPoint(Vector3.up*.62f),frame.rotation,frame).GetComponent<DemoPane>();
                pane.Initialize();
                result.windows[i]=pane;
                result.rims[i]=result.GlassEdge(pane);
                var sheet = result.rims[i].transform.parent.GetComponent<BoxCollider>();
                var receiver = Node(sheet.transform, "Glass sample", Vector3.zero);
                result.sheets[i] = result.Sample(receiver, FractureKind.Glass, sheet.center, sheet.size,
                    result.rims[i].GetComponent<MeshRenderer>().sharedMaterial, sheet);
                result.Masonry(frame, new Vector3(0,.29f,0), new Vector3(1.65f,.58f,.24f));
                var end = Node(site, "Wall sample",new Vector3(i==0?-3.1f:3.1f,0,-3));
                end.localRotation = Quaternion.Euler(0,90,0);
                result.walls[i] = result.StandPanel(end, 1.8f);
            }
            result.Divider = result.StandPanel(Node(site, "Partition", new Vector3(4.5f, 0, 0)), 2.8f);
            result.Wood = result.Sample(Node(site, "Planks", new Vector3(-4.5f, 0, 0)),
                FractureKind.Wood, Vector3.up * .9f, new Vector3(.08f, 1.8f, 1.44f), result.trim);
            for (int i=0;i<3;i++)
            {
                var crate=Node(site,"Crate "+(i+1),new Vector3(.82f*(i-1),.28f,.75f));
                var size=new Vector3(.54f,.52f,.42f);
                var body=crate.gameObject.AddComponent<Rigidbody>();
                body.mass=26;
                result.props[i] = result.Sample(crate, FractureKind.Crate, Vector3.zero, size, result.trim);
                if(i<2)
                {
                    var push=result.pushes[i]=feet.gameObject.AddComponent<CourtyardBoxPush>();
                    push.Box=body;
                }
            }
            Physics.SyncTransforms();
            return result;
        }

        CourtyardBreakable StandPanel(Transform root, float width) =>
            Sample(Node(root, "Marked brick infill", Vector3.zero), FractureKind.Brick,
                Vector3.up * 1.15f, new Vector3(.2f, 2.3f, width), Brick);

        CourtyardBreakable Sample(Transform root, FractureKind kind, Vector3 center, Vector3 size,
            Material material, BoxCollider paneBox = null)
        {
            var target = root.gameObject.AddComponent<CourtyardBreakable>();
            target.BindStand(this, kind, center, size, material, joint, paneBox);
            return target;
        }

        internal void NotifyProp(CourtyardBreakable prop, DamageInfo hit) => PropHit?.Invoke(prop, hit);

        public void ResetDamage()
        {
            foreach (var rim in rims) rim.SetActive(false);
            foreach (var window in windows) window.ResetPane();
            foreach (var sheet in sheets) if (sheet) sheet.Restore();
            if (Wood) Wood.Restore();
            foreach (var wall in walls) wall.Restore();
            Divider.Restore();
            foreach (var prop in props) prop.Restore();
            Chips.Clear();
            Physics.SyncTransforms();
        }

        DemoPane Bay(GameObject prefab, int sign)
        {
            // D2Window's sill anchor is the bottom of the glass. Its jambs extend 60 mm.
            var root = Node(additions, "Side bay " + sign, new Vector3(-1.35f, 0, sign * 2.8f));
            Masonry(root, new Vector3(-1.38f, 1.5f, 0), new Vector3(1.14f, 3, .2f));
            Masonry(root, new Vector3(2.73f, 1.5f, 0), new Vector3(3.84f, 3, .2f));
            Masonry(root, new Vector3(0, .42f, 0), new Vector3(1.62f, .84f, .2f));
            Masonry(root, new Vector3(0, 2.88f, 0), new Vector3(1.62f, .24f, .2f));
            var window = Instantiate(prefab, root.TransformPoint(Vector3.up * .90f),
                root.rotation * Quaternion.Euler(0, sign > 0 ? 0 : 180, 0), root).GetComponent<DemoPane>();
            window.Initialize();
            // No walkable surface beyond the sill. Leave three eye-level firing slots.
            foreach (float x in new[] { -.25f, .25f })
                Box(root, "Window guard", new Vector3(x, 1.8f, sign * .065f), new Vector3(.042f, 1.8f, .045f),
                    trim, SurfaceKinds.Metal, Charcoal);
            return window;
        }

        GameObject GlassEdge(DemoPane pane)
        {
            // Reuse the live D2 glass finish. The rim has no collider or hit receiver.
            foreach (var surface in pane.GetComponentsInChildren<BulletSurface>(true))
            {
                if (surface.surface != SurfaceKinds.Glass) continue;
                var sheet = surface.GetComponentInChildren<MeshRenderer>(true);
                var edge = Node(surface.transform, "Broken glass edge", Vector3.zero).gameObject;
                if (!rimMesh) rimMesh = MakeRim(surface.GetComponent<BoxCollider>().size);
                edge.AddComponent<MeshFilter>().sharedMesh = rimMesh;
                var renderer = edge.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = sheet.sharedMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                edge.SetActive(false);
                pane.Shattered += _ => edge.SetActive(true);
                return edge;
            }
            throw new InvalidOperationException("D2Window is missing its glass surface.");
        }

        static Mesh MakeRim(Vector3 size)
        {
            const int perSide = 8;
            var vertices = new Vector3[4 * perSide * 6];
            var indices = new int[vertices.Length];
            var corners = new[] { new Vector3(-size.x, -size.y), new Vector3(size.x, -size.y),
                new Vector3(size.x, size.y), new Vector3(-size.x, size.y) };
            var random = new System.Random(459);
            int k = 0;
            for (int side = 0; side < 4; side++)
            {
                var a = corners[side] * .5f;
                var b = corners[(side + 1) % 4] * .5f;
                for (int i = 0; i < perSide; i++)
                {
                    var p = Vector3.Lerp(a, b, i / (float)perSide);
                    var q = Vector3.Lerp(a, b, (i + 1f) / perSide);
                    var tip = Vector3.Lerp(p, q, (float)random.NextDouble());
                    tip = Vector3.MoveTowards(tip, Vector3.zero, .025f + .115f * (float)random.NextDouble());
                    tip.z = .025f * ((float)random.NextDouble() - .5f);
                    // Separate vertices preserve opposite normals on the two faces.
                    vertices[k++] = p; vertices[k++] = q; vertices[k++] = tip;
                    vertices[k++] = p; vertices[k++] = tip; vertices[k++] = q;
                }
            }
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = new Mesh { name = "D08 retained glass", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        CourtyardBreakable Pier(int sign)
        {
            var root = Node(additions, "Entrance bay " + sign, new Vector3(3.4f, 0, sign * 1.9f));
            foreach (float z in new[] { -.875f, .875f })
                Masonry(root, new Vector3(0, 1.5f, z), new Vector3(.2f, 3, .25f));
            Masonry(root, new Vector3(0, 2.65f, 0), new Vector3(.2f, .7f, 1.5f));
            Box(root, "Porch end", new Vector3(.75f, .55f, sign * 1.045f),
                new Vector3(1.30f, 1.10f, .09f), trim, SurfaceKinds.Concrete);

            return Panel(root, 1.5f);
        }

        CourtyardBreakable Panel(Transform root, float width)
        {
            var panel = Node(root, "Marked brick infill", Vector3.zero);
            var lower = Masonry(panel, new Vector3(0, .51f, 0), new Vector3(.2f, 1.02f, width));
            var upper = Masonry(panel, new Vector3(0, 1.66f, 0), new Vector3(.2f, 1.28f, width));
            var cracks = Node(panel, "Fractures", Vector3.zero);
            foreach (int face in new[] { -1, 1 })
            {
                // Paint chevrons on both courses. Each disappears with its own collider.
                foreach (var course in new[] { lower, upper })
                    foreach (int side in new[] { -1, 1 })
                        Stripe(course.transform, new Vector3(face * .506f, .04f, side * .075f),
                            new Vector3(.01f, .24f, .033f), side * 42, Ochre);
                Stripe(cracks, new Vector3(face * .105f, .78f, -.25f), new Vector3(.005f, .47f, .033f), 28, Charcoal);
                Stripe(cracks, new Vector3(face * .105f, .41f, -.23f), new Vector3(.005f, .45f, .029f), -40, Charcoal);
                Stripe(cracks, new Vector3(face * .105f, .19f, -.40f), new Vector3(.005f, .15f, .02f), 23, Charcoal);
            }
            var target = panel.gameObject.AddComponent<CourtyardBreakable>();
            target.Bind(this, lower, upper, cracks.gameObject, Brick);
            lower.AddComponent<CourtyardWallImpact>().Wall = target;
            upper.AddComponent<CourtyardWallImpact>().Wall = target;
            return target;
        }

        CourtyardBreakable Crate(Transform crate)
        {
            if (!crate.TryGetComponent<BulletSurface>(out var wood)) wood = crate.gameObject.AddComponent<BulletSurface>();
            wood.surface = SurfaceKinds.Wood;
            var cracks = Node(crate, "Split wood", Vector3.zero);
            foreach (int sign in new[] { -1, 1 })
            {
                Box(crate, "Packing strap", new Vector3(sign * .16f, 0, 0), new Vector3(.046f, .528f, .428f),
                    trim, null, Ochre);
                Stripe(crate, new Vector3(sign * .272f, 0, 0), new Vector3(.005f, .53f, .04f), 33, Ochre);
                Box(cracks, "Split", new Vector3(0, -.075f, sign * .213f), new Vector3(.52f, .022f, .004f),
                    trim, null, Charcoal).transform.localRotation = Quaternion.Euler(0, 0, -16);
                Stripe(cracks, new Vector3(sign * .275f, -.06f, .04f), new Vector3(.004f, .35f, .025f), -38, Charcoal);
            }
            var target = crate.gameObject.AddComponent<CourtyardBreakable>();
            target.Bind(this, crate.gameObject, null, cracks.gameObject, trim);
            return target;
        }

        GameObject Masonry(Transform parent, Vector3 center, Vector3 size) =>
            Box(parent, "Brickwork", center, size, Brick, SurfaceKinds.Brick);

        void Stripe(Transform parent, Vector3 center, Vector3 size, float angle, Color color) =>
            Box(parent, "Mark", center, size, trim, null, color).transform.localRotation = Quaternion.Euler(angle, 0, 0);

        static Transform Node(Transform parent, string label, Vector3 center)
        {
            var node = new GameObject(label).transform;
            node.SetParent(parent, false);
            node.localPosition = center;
            return node;
        }

        static GameObject Box(Transform parent, string label, Vector3 center, Vector3 size,
            Material material, string surface, Color? tint = null)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            if (surface != null) box.AddComponent<BulletSurface>().surface = surface;
            else box.GetComponent<Collider>().enabled = false;
            var renderer = box.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            if (tint.HasValue)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", tint.Value);
                renderer.SetPropertyBlock(properties);
            }
            return box;
        }

        void OnDestroy()
        {
            PropHit = null;
            shell?.Restore();
            ReleaseFinish(outdoorWood);
            ReleaseFinish(outdoorBrick);
            ReleaseFinish(joint);
            if (rimMesh)
            {
                if (Application.isPlaying) Destroy(rimMesh);
                else DestroyImmediate(rimMesh);
            }
            foreach (var push in pushes)
                if (push)
                {
                    if (Application.isPlaying) Destroy(push);
                    else DestroyImmediate(push);
                }
        }

        static void ReleaseFinish(Material material)
        {
            if (!material) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
    }
}
