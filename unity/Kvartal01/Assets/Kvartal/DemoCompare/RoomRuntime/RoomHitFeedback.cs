using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.ActorView;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // Which blood a hit shows and how big; the arena's settings set it, the small room keeps the defaults.
    internal static class BloodStyle
    {
        // Of the pack's own size, which fills the screen; the room's effect scales by the same slider.
        public const float DefaultSize = .35f;
        public static bool Own;
        public static float Size = DefaultSize, Speed = 1.6f;
        public static Transform Viewer;

        public static void Use(ArenaSettings settings)
        {
            Own = settings.ownBlood;
            Size = settings.bloodSize;
            Speed = settings.bloodSpeed;
        }
    }

    // Brief fictional test-contact effects, emitted only after a confirmed native strike.
    internal sealed class RoomHitFeedback : IDisposable
    {
        // Each actor owns a bounded pool. World-space effects stay put as the skin moves.
        internal const string VolumePath = "DemoCompareVBF/Blood1";
        const int MaxVolumes = 16;
        readonly GameObject volumePrefab = Resources.Load<GameObject>(VolumePath);
        readonly GameObject[] volumes = new GameObject[MaxVolumes];
        readonly float[] expiry = new float[MaxVolumes];
        int nextVolume;
        float nextExpiry = float.PositiveInfinity;

        bool SpawnVolume(Vector3 point, Vector3 outward)
        {
            if (!volumePrefab) return false;
            int slot = nextVolume;
            nextVolume = (slot + 1) % MaxVolumes;
            // The baked simulation needs a vertical gravity axis. Change yaw only.
            float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg + 270f;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var instance = volumes[slot];
            if (!instance)
            {
                instance = UnityEngine.Object.Instantiate(volumePrefab, point, rotation, root);
                instance.name = "DemoCompareVBF";
                volumes[slot] = instance;
                Restyle(instance);
                // Its parts read the size and speed as they wake.
                instance.SetActive(false);
            }
            instance.SetActive(false);
            instance.transform.SetPositionAndRotation(point, rotation);
            instance.transform.localScale = Vector3.one * BloodStyle.Size;
            Pace(instance);
            instance.SetActive(true);
            expiry[slot] = Time.time + 18f;
            nextExpiry = Mathf.Min(nextExpiry, expiry[slot]);
            return true;
        }

        // The pack's bright, glossy red reads as paint: darker, with little glare.
        static void Restyle(GameObject instance)
        {
            var block = new MaterialPropertyBlock();
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.GetPropertyBlock(block);
                block.SetColor("_Color", new Color(.42f, .004f, .002f));
                block.SetColor("_SpecColor", new Color(1f, 1f, 1f, .2f));
                renderer.SetPropertyBlock(block);
            }
        }

        // The pack's scripts live outside this assembly. Its 80 frames cannot be blended into one
        // another, so a smoother splash is one that plays them faster.
        static void Pace(GameObject instance)
        {
            var settings = instance.GetComponent("BFX_BloodSettings");
            if (!settings) return;
            var type = settings.GetType();
            type.GetField("AnimationSpeed")?.SetValue(settings, BloodStyle.Speed);
            type.GetField("LightIntensityMultiplier")?.SetValue(settings, .6f);
        }

        const float Duration = .23f;
        const float PuffTime = .26f;
        readonly LineRenderer[] strokes = new LineRenderer[4];
        // Blood thrown by a hit: flying drops under gravity and a short-lived red mist.
        readonly LineRenderer[] drops = new LineRenderer[96];
        readonly (Vector3 from, Vector3 velocity, float born, float life, float width)[] flights =
            new (Vector3, Vector3, float, float, float)[96];
        readonly (Transform node, Material material, float born, float size)[] puffs =
            new (Transform, Material, float, float)[6];
        readonly System.Random spread = new System.Random(11);
        readonly Shared shared;
        bool drawingSpray, drawingSparks;
        readonly Texture2D mistTexture;
        int nextDrop, nextPuff;
        readonly AudioSource source;

        const int MaxMarks = 90;
        readonly List<(GameObject node, Material material, Mesh mesh)> marks = new List<(GameObject, Material, Mesh)>();
        readonly Transform root;
        readonly Texture2D woundTexture;
        Vector3 point, surfaceNormal, tangent, bitangent;
        float started = float.NegativeInfinity;

        // One shooter per room. Rent lines only for live drops, keeping each fighter's
        // original 96-flight limit and distribution. The room owns their GameObjects.
        internal sealed class Shared : IDisposable
        {
            readonly Stack<LineRenderer> free = new Stack<LineRenderer>();
            readonly Transform parent;
            readonly Material blood;
            readonly AnimationCurve taper = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, .2f));
            public readonly Material Sparks;
            public readonly AudioClip Plate = MakeClip(true), Exposed = MakeClip(false);

            public Shared(Transform parent, bool arena)
            {
                this.parent = parent;
                var shader = Resources.Load<Shader>("DemoCompareActor319/C2Surface");
                if (!shader) throw new InvalidOperationException("DemoCompare: Missing contact shader.");
                Sparks = new Material(shader);
                Sparks.SetColor("_BaseColor", new Color(1f, .66f, .20f));
                blood = new Material(shader);
                blood.SetColor("_BaseColor", new Color(.23f, .004f, .003f));
                // Enough for a sustained rifle burst. Grow only for overlapping longer flights.
                for (int i = 0; i < (arena ? 288 : 192); i++) free.Push(Create());
            }

            LineRenderer Create()
            {
                var drop = new GameObject("Blood Spray").AddComponent<LineRenderer>();
                drop.transform.SetParent(parent, false);
                drop.sharedMaterial = blood;
                drop.positionCount = 2;
                drop.useWorldSpace = true;
                drop.generateLightingData = true;
                drop.numCapVertices = 2;
                drop.widthCurve = taper;
                drop.enabled = false;
                return drop;
            }

            public int Outstanding { get; private set; }

            public LineRenderer Rent()
            {
                Outstanding++;
                return free.Count > 0 ? free.Pop() : Create();
            }

            public void Return(LineRenderer line)
            {
                if (!line) return;
                Outstanding--;
                line.enabled = false;
                free.Push(line);
            }

            public void Dispose()
            {
                UnityEngine.Object.Destroy(Sparks);
                UnityEngine.Object.Destroy(blood);
                UnityEngine.Object.Destroy(Plate);
                UnityEngine.Object.Destroy(Exposed);
            }
        }

        public RoomHitFeedback(Transform parent, Shared shared)
        {
            this.shared = shared;
            var node = new GameObject("Contact");
            node.transform.SetParent(parent, false);
            root = parent;
            source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = .55f;
            source.minDistance = 1f;
            source.maxDistance = 9f;
            // Painted now, not at the first hit.
            woundTexture = WoundArt.Texture();
            mistTexture = WoundArt.Mist();
            for (int i = 0; i < strokes.Length; i++)
            {
                var stroke = new GameObject("Impact Streak").AddComponent<LineRenderer>();
                stroke.transform.SetParent(node.transform, false);
                stroke.sharedMaterial = shared.Sparks;
                stroke.positionCount = 2;
                stroke.useWorldSpace = true;
                stroke.generateLightingData = true;
                stroke.enabled = false;
                strokes[i] = stroke;
            }
        }

        // Round wounds that follow the skin, and blood: the pack's splash, or fine drops and a haze.
        public void Bleed(ArsaModelView model, SkinHit hit, Vector3 direction, bool through, HivemindPool hive)
        {
            Stick(model, hit, hit.Normal, .085f);
            if (hive != null) hive.Play(hit.Point, direction);
            bool volumetric = hive != null || (!BloodStyle.Own && SpawnVolume(hit.Point, hit.Normal));
            float scale = BloodStyle.Size / BloodStyle.DefaultSize;
            if (!volumetric)
            {
                // Little comes back out of the way in.
                Spray(hit.Point, hit.Normal, through ? 10 : 18, .6f, 2.2f, scale);
                Puff(hit.Point + hit.Normal * .02f, .11f * scale);
            }
            // A bullet leaves a wider wound on the far side of a limb or the trunk.
            if (through && model.TrySkin(hit.Point + direction * .025f, direction, .34f, out var exit))
            {
                Stick(model, exit, -exit.Normal, .11f);
                if (!volumetric)
                {
                    Spray(exit.Point, direction, 30, 1.6f, 4.8f, scale);
                    Puff(exit.Point + direction * .06f, .2f * scale);
                }
            }
            if (!volumetric) Drop(hit.Point + direction * .12f);
        }

        void Spray(Vector3 point, Vector3 outward, int count, float slowest, float fastest, float scale)
        {
            drawingSpray = true;
            float Next(float from, float to) => from + (to - from) * (float)spread.NextDouble();
            for (int i = 0; i < count; i++)
            {
                var jitter = new Vector3(Next(-.45f, .45f), Next(-.3f, .55f), Next(-.45f, .45f));
                drops[nextDrop] ??= shared.Rent();
                flights[nextDrop] = (point, (outward + jitter).normalized * Next(slowest, fastest),
                    Time.time, Next(.22f, .55f), Next(.0025f, .0065f) * scale);
                nextDrop = (nextDrop + 1) % flights.Length;
            }
        }

        void Puff(Vector3 at, float size)
        {
            var puff = puffs[nextPuff];
            if (!puff.node)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Blood Mist";
                var collider = quad.GetComponent<Collider>();
                collider.enabled = false;
                UnityEngine.Object.Destroy(collider);
                quad.transform.SetParent(root, false);
                puff.node = quad.transform;
                puff.material = WoundArt.Material(mistTexture);
                quad.GetComponent<MeshRenderer>().sharedMaterial = puff.material;
            }
            puff.born = Time.time;
            puff.size = size;
            // The haze always faces the player: seen edge on it would be a line.
            puff.node.position = at;
            puff.node.gameObject.SetActive(true);
            puffs[nextPuff] = puff;
            nextPuff = (nextPuff + 1) % puffs.Length;
        }

        void DrawBlood(float now)
        {
            drawingSpray = false;
            for (int i = 0; i < drops.Length; i++)
            {
                var drop = drops[i];
                if (ReferenceEquals(drop, null)) continue;
                var flight = flights[i];
                float age = now - flight.born;
                if (age >= flight.life)
                {
                    shared.Return(drop);
                    drops[i] = null;
                    continue;
                }
                drawingSpray = true;
                if (!drop.enabled) drop.enabled = true;
                var fall = Vector3.down * 9.81f;
                var at = flight.from + flight.velocity * age + .5f * age * age * fall;
                at.y = Mathf.Max(at.y, .006f);
                var velocity = flight.velocity + fall * age;
                drop.widthMultiplier = flight.width * (1f - .5f * age / flight.life);
                drop.SetPosition(0, at);
                drop.SetPosition(1, at - velocity * .012f);
            }
            foreach (var puff in puffs)
            {
                if (!puff.node || !puff.node.gameObject.activeSelf) continue;
                float progress = (now - puff.born) / PuffTime;
                if (progress >= 1f)
                {
                    puff.node.gameObject.SetActive(false);
                    continue;
                }
                drawingSpray = true;
                puff.node.localScale = Vector3.one * puff.size * (.35f + .65f * Mathf.Sqrt(progress));
                if (BloodStyle.Viewer)
                    puff.node.rotation = Quaternion.LookRotation(puff.node.position - BloodStyle.Viewer.position);
                puff.material.SetFloat("_Fade", (1f - progress) * (1f - progress));
            }
        }

        void Stick(ArsaModelView model, SkinHit hit, Vector3 outward, float radius)
        {
            var material = WoundArt.Material(woundTexture);
            material.SetFloat("_Born", Time.timeSinceLevelLoad);
            long began = HitProfile.Start();
            var patch = model.Patch(hit, outward, radius, material);
            HitProfile.Add("wound mesh", began);
            if (patch) Keep(patch.gameObject, material, patch.sharedMesh);
            else UnityEngine.Object.Destroy(material);
        }

        void Drop(Vector3 above)
        {
            var drop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            drop.name = "Blood Drops";
            var collider = drop.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
            var material = WoundArt.Material(woundTexture);
            material.SetFloat("_Born", Time.timeSinceLevelLoad + .35f);
            drop.GetComponent<MeshRenderer>().sharedMaterial = material;
            float turn = (marks.Count * 137.5f) % 360f;
            drop.transform.SetPositionAndRotation(new Vector3(above.x, .003f + .00002f * marks.Count, above.z),
                Quaternion.Euler(90f, turn, 0f));
            drop.transform.localScale = Vector3.one * (.07f + .014f * (marks.Count % 5));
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
            started = armored ? Time.time : float.NegativeInfinity;
            drawingSparks |= armored;
            source.transform.position = point;
            source.PlayOneShot(armored ? shared.Plate : shared.Exposed, .67f);
            Draw();
        }

        public void Draw()
        {
            if (!drawingSpray && !drawingSparks && float.IsPositiveInfinity(nextExpiry)) return;
            float now = Time.time;
            if (now >= nextExpiry)
            {
                nextExpiry = float.PositiveInfinity;
                for (int i = 0; i < volumes.Length; i++)
                {
                    if (expiry[i] <= 0f) continue;
                    if (now < expiry[i]) nextExpiry = Mathf.Min(nextExpiry, expiry[i]);
                    else
                    {
                        if (volumes[i]) volumes[i].SetActive(false);
                        expiry[i] = 0f;
                    }
                }
            }
            if (drawingSpray) DrawBlood(now);
            if (!drawingSparks) return;
            float progress = (now - started) / Duration;
            drawingSparks = progress < 1f;
            for (int i = 0; i < strokes.Length; i++)
            {
                var stroke = strokes[i];
                stroke.enabled = drawingSparks;
                if (!drawingSparks) continue;
                float angle = i * 1.71f + .3f;
                var outwards = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
                var travel = outwards * .12f + surfaceNormal * .055f;
                var start = point + surfaceNormal * .02f + travel * progress;
                stroke.widthMultiplier = .014f * (1f - progress);
                stroke.SetPosition(0, start);
                stroke.SetPosition(1, start + travel * .58f);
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
            var clip = AudioClip.Create(plate ? "Plate Impact" : "Exposed Hit",
                samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // Draws the wound shader once, out of sight in effect, so the first hit does not wait for it.
        public static void Prewarm(Camera camera)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(quad.GetComponent<Collider>());
            var material = WoundArt.Material(WoundArt.Texture());
            quad.GetComponent<MeshRenderer>().sharedMaterial = material;
            var view = camera.transform;
            quad.transform.SetPositionAndRotation(view.position + view.forward * .5f, view.rotation);
            quad.transform.localScale = Vector3.one * .0005f;
            UnityEngine.Object.Destroy(quad, .2f);
            UnityEngine.Object.Destroy(material, .3f);
        }

        public void Dispose()
        {
            foreach (var drop in drops)
                if (!ReferenceEquals(drop, null)) shared.Return(drop);
            foreach (var mark in marks) Release(mark);
            marks.Clear();
            foreach (var puff in puffs)
            {
                if (puff.node) UnityEngine.Object.Destroy(puff.node.gameObject);
                if (puff.material) UnityEngine.Object.Destroy(puff.material);
            }
        }
    }
}
