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
        readonly CourtyardBreakable[] walls = new CourtyardBreakable[2];
        readonly CourtyardBreakable[] props = new CourtyardBreakable[3];
        readonly CourtyardBoxPush[] pushes = new CourtyardBoxPush[2];
        CourtyardSchoolShell shell;
        Transform additions;
        Material trim;
        static readonly Color Ochre = new Color(1f, .57f, .09f);
        static readonly Color Charcoal = new Color(.10f, .08f, .065f);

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
            shell.Replace();
            Physics.SyncTransforms();
            return result;
        }

        internal void NotifyProp(CourtyardBreakable prop, DamageInfo hit) => PropHit?.Invoke(prop, hit);

        public void ResetDamage()
        {
            foreach (var window in windows) window.ResetPane();
            foreach (var wall in walls) wall.Restore();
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

        CourtyardBreakable Pier(int sign)
        {
            var root = Node(additions, "Entrance bay " + sign, new Vector3(3.4f, 0, sign * 1.9f));
            foreach (float z in new[] { -.875f, .875f })
                Masonry(root, new Vector3(0, 1.5f, z), new Vector3(.2f, 3, .25f));
            Masonry(root, new Vector3(0, 2.65f, 0), new Vector3(.2f, .7f, 1.5f));
            Box(root, "Porch end", new Vector3(.75f, .55f, sign * 1.045f),
                new Vector3(1.30f, 1.10f, .09f), trim, SurfaceKinds.Concrete);

            var panel = Node(root, "Marked brick infill", Vector3.zero);
            var lower = Masonry(panel, new Vector3(0, .51f, 0), new Vector3(.2f, 1.02f, 1.5f));
            var upper = Masonry(panel, new Vector3(0, 1.66f, 0), new Vector3(.2f, 1.28f, 1.5f));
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
            target.Bind(this, lower, upper, cracks.gameObject, shell.Brick);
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
            Box(parent, "Brickwork", center, size, shell.Brick, SurfaceKinds.Brick);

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
            foreach (var push in pushes)
                if (push)
                {
                    if (Application.isPlaying) Destroy(push);
                    else DestroyImmediate(push);
                }
        }
    }
}
