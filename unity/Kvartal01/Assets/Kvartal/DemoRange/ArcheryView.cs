using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kvartal.DemoRange
{
    // CourtyardWeapons owns visibility, near plane, FOV and slot selection.
    public sealed class ArcheryView : IDisposable
    {
        readonly Camera camera;
        readonly ArcheryMotion motion = new();
        readonly List<Mesh> meshes = new();
        Material surface;
        static readonly int BowFinish = Shader.PropertyToID("_BowFinish");
        bool hasFinish, finishedBow;
        Transform frame, mount, bow, stock, arrow, bolt, left, right, fingers, leftSleeve, rightSleeve;
        Transform cordA, cordB, leafA, leafB, latch;
        FlexibleLimb longLeaf, shortLeaf;
        readonly Func<LocalCrossbowArt> resolve;
        readonly Func<LocalBowArt> resolveBow;
        LocalBowView survival;
        bool checkedBow;
        LocalCrossbowView local;
        bool checkedArt, disposed;

        public ArcheryView(Camera camera) : this(camera,
            () => Resources.Load<LocalCrossbowArt>(LocalCrossbowArt.Key),
            () => Resources.Load<LocalBowArt>(LocalBowArt.Key)) { }

        internal ArcheryView(Camera camera, Func<LocalCrossbowArt> resolve, Func<LocalBowArt> resolveBow = null)
        {
            this.resolve = resolve;
            this.resolveBow = resolveBow;
            this.camera = camera ? camera : throw new ArgumentNullException(nameof(camera));
        }

        public bool Visible => local?.Visible == true || frame && frame.gameObject.activeInHierarchy;

        public void Present(bool bolt, bool aiming, float draw01, bool loaded, float reload01, bool fired) =>
            Present(bolt, aiming, draw01, loaded, reload01, fired, Time.deltaTime);

        internal void Present(bool bolt, bool aiming, float draw01, bool loaded, float reload01, bool fired, float dt)
        {
            if (disposed || !camera) return;
            if (bolt) survival?.Hide();
            if (bolt && !checkedArt)
            {
                checkedArt = true;
                var art = resolve();
                if (art && art.Valid()) local = new LocalCrossbowView(camera, art);
                else if (art) Debug.LogWarning("Invalid local crossbow art. Using the built-in rig.");
            }
            if (bolt && local != null)
            {
                if (frame && frame.gameObject.activeSelf)
                {
                    Active(frame, false);
                    motion.Reset();
                }
                local.Present(camera.fieldOfView, aiming, loaded, reload01, fired, dt);
                return;
            }
            local?.Hide();
            if (!frame)
            {
                frame = Child("Archery", camera.transform);
                Active(frame, false);
            }
            if (!bolt && !checkedBow)
            {
                checkedBow = true;
                var art = resolveBow?.Invoke();
                if (art && art.Valid()) survival = new LocalBowView(frame, art);
                else if (art) Debug.LogWarning("Invalid local bow art. Using the built-in rig.");
            }
            if (!bolt && survival != null)
            {
                if (mount && mount.gameObject.activeSelf)
                {
                    Active(mount, false);
                    motion.Reset();
                }
                survival.Present(camera.fieldOfView, aiming, draw01, loaded, fired, dt);
                Active(frame, true);
                return;
            }
            if (!mount) Build();
            Active(mount, true);
            motion.Step(bolt, aiming, draw01, loaded, reload01, fired, dt);
            Pose();
            Active(frame, true);
        }

        public void Hide()
        {
            local?.Hide();
            survival?.Hide();
            if (frame) Active(frame, false);
            motion.Reset();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Hide();
            if (local != null && local.Root) Destroy(local.Root.gameObject);
            if (frame) Destroy(frame.gameObject);
            foreach (var mesh in meshes) Destroy(mesh);
            meshes.Clear();
            if (surface) Destroy(surface);
        }

        static void Destroy(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        static void Active(Transform part, bool visible)
        {
            if (part.gameObject.activeSelf != visible) part.gameObject.SetActive(visible);
        }

        static Transform Child(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        Mesh Shape(string name, Action<ArcheryMesh> sculpt)
        {
            var builder = new ArcheryMesh();
            sculpt(builder);
            var mesh = builder.Build(name);
            meshes.Add(mesh);
            return mesh;
        }

        Transform Part(string name, Mesh shape)
        {
            var t = Child(name, mount);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = shape;
            var renderer = t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return t;
        }

        void Build()
        {
            var shader = Resources.Load<Shader>("ArcherySurface");
            if (!shader || (Application.isPlaying && !shader.isSupported)) throw new InvalidOperationException("ArcherySurface requires URP.");
            var finishes = Resources.Load<Material>("ArcheryFinish");
            hasFinish = finishes && finishes.shader == shader && finishes.GetTexture("_Birch") &&
                finishes.GetTexture("_Roughness");
            surface = hasFinish ? new Material(finishes) : new Material(shader);
            surface.name = "Archery finishes";
            mount = Child("Grip", frame);
            bow = Part("Recurve", Shape("Riser", b => b.Riser()));
            stock = Part("Crossbow", Shape("Stock", b => b.Stock()));
            latch = Part("Latch", Shape("Latch", b => b.Latch()));
            arrow = Part("Arrow", Shape("Arrow", b => b.Shaft(false)));
            bolt = Part("Bolt", Shape("Bolt", b => b.Shaft(true)));
            left = Part("Support", Shape("Support", b => b.Glove(-1, false)));
            right = Part("Trigger", Shape("Trigger", b => b.Glove(1, false)));
            fingers = Part("Draw", Shape("Draw", b => b.Glove(1, true)));
            var sleeve = Shape("Sleeve", b => b.Sleeve());
            leftSleeve = Part("Left sleeve", sleeve);
            rightSleeve = Part("Right sleeve", sleeve);
            var cord = Shape("String", b => b.Cord());
            cordA = Part("String A", cord);
            cordB = Part("String B", cord);
            longLeaf = new FlexibleLimb(Shape("Recurve limb", b => b.Leaf(false)), false);
            shortLeaf = new FlexibleLimb(Shape("Crossbow limb", b => b.Leaf(true)), true);
            leafA = Part("Limb A", longLeaf.Mesh);
            leafB = Part("Limb B", longLeaf.Mesh);
        }

        void Pose()
        {
            ArcheryMotion m = motion;
            bool cross = m.Bolt;
            // The procedural fallback shares meshes and material across slots.
            bool apply = hasFinish && !cross;
            if (finishedBow != apply)
            {
                finishedBow = apply;
                surface.SetFloat(BowFinish, finishedBow ? 1 : 0);
            }
            float a = m.Aim, dip = m.Dip;
            // Keep perspective but compress depth inside the player capsule.
            const float metresPerUnit = .00024f;
            float xy = metresPerUnit * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) /
                       Mathf.Tan(35 * Mathf.Deg2Rad);
            frame.localScale = new Vector3(xy, xy, metresPerUnit);
            // The support arm stays out during follow-through as the string snaps back.
            float extension = Math.Max(m.Pull, m.Pluck);
            Vector3 centre = cross ? new Vector3(143 - 143*a, -144 + 87*a - 30*dip, 820)
                                   : new Vector3(-45 + 24*a, -114 + 60*a, 673 + 152*extension);
            // Keep the nock right of the reticle even at brace height.
            float yaw = Mathf.Lerp(-31 + 13*a, -12 + 2*a, m.Pull);
            Quaternion rotation = cross ? Quaternion.Euler(-2 - 4*m.Kick, -9 + 9*a, -14*dip)
                                        : Quaternion.Euler(-2 - 4*m.Kick, yaw, 12 - 3*a + 4*m.Kick);
            mount.SetLocalPositionAndRotation(centre - Vector3.forward * (18*m.Kick), rotation);
            Active(stock, cross);
            Active(latch, cross);
            latch.SetLocalPositionAndRotation(new Vector3(0,-10,-409),
                Quaternion.Euler(77 * (1 - m.Pull), 0, 0));
            Active(bow, !cross);
            Active(arrow, !cross && m.Shaft);
            Active(bolt, cross && m.Shaft);
            var nock = new Vector3(0, 0, m.Nock);
            var lifted = new Vector3(cross ? 151 : 202, cross ? 112 : -180, cross ? 60 : -104) * (1 - m.Feed);
            var ammo = cross ? bolt : arrow;
            ammo.SetLocalPositionAndRotation(nock + lifted, Quaternion.Euler(0, -12 * (1 - m.Feed), 0));

            var leaf = cross ? shortLeaf : longLeaf;
            leaf.Bend(m.Pull);
            SetLimb(leafA, cordA, leaf.Mesh, cross ? -90 : 0, nock);
            SetLimb(leafB, cordB, leaf.Mesh, cross ? 90 : 180, nock);

            left.localPosition = cross ? new Vector3(0,-109,-156) : new Vector3(-22,-80,0);
            left.localRotation = Quaternion.identity;
            var trigger = new Vector3(0,-106,-466);
            Vector3 grip;
            if (cross)
            {
                grip = Vector3.Lerp(trigger, nock + new Vector3(12, 18, 0), m.Reach);
                grip = Vector3.Lerp(grip, nock + lifted, m.Seat);
                grip.x += Mathf.Sin(Mathf.PI * (m.Reach + m.Seat)) * 105;
            }
            else
            {
                var away = new Vector3(207,-248,-338);
                grip = m.Shaft ? nock + lifted : Vector3.Lerp(away, new Vector3(35,-18,-641), m.Pluck);
            }
            bool pinch = !cross || m.Reach + m.Seat > .25f;
            Active(fingers, pinch);
            Active(right, !pinch);
            var hand = pinch ? fingers : right;
            hand.SetLocalPositionAndRotation(grip, Quaternion.Euler(0,0,-60*m.Seat));
            Sleeve(leftSleeve, left, -1);
            Sleeve(rightSleeve, hand, 1);
        }

        static void Sleeve(Transform sleeve, Transform hand, int side)
        {
            Vector3 wrist = hand.localPosition + hand.localRotation * new Vector3(49*side,-30,-66);
            var elbow = new Vector3(338*side,-545,-392);
            Vector3 delta = elbow - wrist;
            sleeve.SetLocalPositionAndRotation(wrist, Quaternion.FromToRotation(Vector3.forward, delta));
            sleeve.localScale = new Vector3(1, 1, delta.magnitude / 330);
        }

        void SetLimb(Transform limb, Transform cord, Mesh mesh, float roll, Vector3 nock)
        {
            var filter = limb.GetComponent<MeshFilter>();
            if (filter.sharedMesh != mesh) filter.sharedMesh = mesh;
            limb.localRotation = Quaternion.AngleAxis(roll, Vector3.forward);
            Vector3 delta = limb.localRotation * new Vector3(0, motion.Span, motion.Tip) - nock;
            cord.SetLocalPositionAndRotation(nock, Quaternion.FromToRotation(Vector3.forward, delta));
            cord.localScale = new Vector3(1, 1, delta.magnitude);
        }

        // One deforming mesh serves both limbs. Keep the pocket fixed and weight the tip fully.
        sealed class FlexibleLimb
        {
            public readonly Mesh Mesh;
            readonly Vector3[] rest, offset, bent;
            float last;

            public FlexibleLimb(Mesh mesh, bool cross)
            {
                Mesh = mesh;
                mesh.MarkDynamic();
                rest = mesh.vertices;
                offset = new Vector3[rest.Length];
                bent = new Vector3[rest.Length];
                for (int i = 0; i < rest.Length; i++)
                {
                    float t = cross ? Mathf.InverseLerp(70, 370, rest[i].y)
                                    : Mathf.InverseLerp(235, 665, rest[i].y);
                    offset[i] = new Vector3(0, cross ? -65 : -75, cross ? -120 : -145) * (t*t);
                }
            }

            public void Bend(float tension)
            {
                if (tension == last) return;
                last = tension;
                for (int i = 0; i < rest.Length; i++) bent[i] = rest[i] + offset[i] * tension;
                Mesh.vertices = bent;
                Mesh.RecalculateNormals();
                Mesh.RecalculateBounds();
            }
        }
    }
}
