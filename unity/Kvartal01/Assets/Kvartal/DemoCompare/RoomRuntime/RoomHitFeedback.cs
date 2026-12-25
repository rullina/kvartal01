using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.ActorView;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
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
            }
            else
            {
                instance.SetActive(false);
                instance.transform.SetPositionAndRotation(point, rotation);
                instance.SetActive(true);
            }
            expiry[slot] = Time.time + 18f;
            return true;
        }

        const float Duration = .23f;
        const float PuffTime = .3f;
        readonly LineRenderer[] strokes = new LineRenderer[12];
        // Blood thrown by a hit: flying drops under gravity and a short-lived red mist.
        readonly LineRenderer[] drops = new LineRenderer[96];
        readonly (Vector3 from, Vector3 velocity, float born, float life, float width)[] flights =
            new (Vector3, Vector3, float, float, float)[96];
        readonly (Transform node, Material material, float born, float size)[] puffs =
            new (Transform, Material, float, float)[6];
        readonly System.Random spread = new System.Random(11);
        readonly Material bloodMaterial;
        readonly Texture2D mistTexture;
        int nextDrop, nextPuff;
        readonly AudioSource source;
        readonly Material material;
        readonly AudioClip plateClip;
        readonly AudioClip exposedClip;
        const int MaxMarks = 90;
        readonly List<(GameObject node, Material material, Mesh mesh)> marks = new List<(GameObject, Material, Mesh)>();
        readonly Transform root;
        readonly Texture2D woundTexture;
        Vector3 point, surfaceNormal, tangent, bitangent;
        float started = float.NegativeInfinity;
        bool plate;

        public RoomHitFeedback(Transform parent)
        {
            var shader = Resources.Load<Shader>("DemoCompareActor319/C2Surface");
            if (!shader) throw new InvalidOperationException("DemoCompare: Missing contact shader.");
            material = new Material(shader);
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
            plateClip = MakeClip(true);
            exposedClip = MakeClip(false);
            for (int i = 0; i < strokes.Length; i++)
            {
                var stroke = new GameObject("Impact Streak").AddComponent<LineRenderer>();
                stroke.transform.SetParent(node.transform, false);
                stroke.sharedMaterial = material;
                stroke.positionCount = 2;
                stroke.useWorldSpace = true;
                stroke.generateLightingData = true;
                stroke.enabled = false;
                strokes[i] = stroke;
            }
            if (volumePrefab) return;
            bloodMaterial = new Material(shader);
            bloodMaterial.SetColor("_BaseColor", new Color(.36f, .008f, .006f));
            for (int i = 0; i < drops.Length; i++)
            {
                var drop = new GameObject("Blood Spray").AddComponent<LineRenderer>();
                drop.transform.SetParent(node.transform, false);
                drop.sharedMaterial = bloodMaterial;
                drop.positionCount = 2;
                drop.useWorldSpace = true;
                drop.generateLightingData = true;
                drop.numCapVertices = 2;
                drop.enabled = false;
                drops[i] = drop;
            }
        }

        // Round wounds that follow the skin, drops on the floor, and a spray of blood.
        public void Bleed(ArsaModelView model, SkinHit hit, Vector3 direction, bool through)
        {
            Stick(model, hit, hit.Normal, .085f);
            bool volumetric = SpawnVolume(hit.Point, hit.Normal);
            if (!volumetric)
            {
                Spray(hit.Point, hit.Normal, through ? 16 : 28, .5f, 2.2f);
                Puff(hit.Point + hit.Normal * .03f, direction, .26f);
            }
            // A bullet leaves a wider wound on the far side of a limb or the trunk.
            if (through && model.TrySkin(hit.Point + direction * .025f, direction, .34f, out var exit))
            {
                Stick(model, exit, -exit.Normal, .11f);
                if (!volumetric)
                {
                    Spray(exit.Point, direction, 30, 1.2f, 4.2f);
                    Puff(exit.Point + direction * .05f, direction, .36f);
                }
            }
            if (!volumetric) Drop(hit.Point + direction * .12f);
        }

        void Spray(Vector3 point, Vector3 outward, int count, float slowest, float fastest)
        {
            float Next(float from, float to) => from + (to - from) * (float)spread.NextDouble();
            for (int i = 0; i < count; i++)
            {
                var jitter = new Vector3(Next(-.6f, .6f), Next(-.4f, .8f), Next(-.6f, .6f));
                flights[nextDrop] = (point, (outward + jitter).normalized * Next(slowest, fastest),
                    Time.time, Next(.3f, .75f), Next(.006f, .017f));
                nextDrop = (nextDrop + 1) % flights.Length;
            }
        }

        void Puff(Vector3 at, Vector3 direction, float size)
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
            puff.node.SetPositionAndRotation(at, Quaternion.LookRotation(direction));
            puff.node.gameObject.SetActive(true);
            puffs[nextPuff] = puff;
            nextPuff = (nextPuff + 1) % puffs.Length;
        }

        void DrawBlood()
        {
            for (int i = 0; i < drops.Length; i++)
            {
                var flight = flights[i];
                float age = Time.time - flight.born;
                var drop = drops[i];
                drop.enabled = flight.life > 0f && age < flight.life;
                if (!drop.enabled) continue;
                var fall = Vector3.down * 9.81f;
                var at = flight.from + flight.velocity * age + .5f * age * age * fall;
                at.y = Mathf.Max(at.y, .006f);
                var velocity = flight.velocity + fall * age;
                drop.widthMultiplier = flight.width * (1f - .6f * age / flight.life);
                drop.SetPosition(0, at);
                drop.SetPosition(1, at - velocity * .014f);
            }
            foreach (var puff in puffs)
            {
                if (!puff.node || !puff.node.gameObject.activeSelf) continue;
                float progress = (Time.time - puff.born) / PuffTime;
                if (progress >= 1f)
                {
                    puff.node.gameObject.SetActive(false);
                    continue;
                }
                puff.node.localScale = Vector3.one * puff.size * (.35f + .65f * Mathf.Sqrt(progress));
                puff.material.SetFloat("_Fade", 1f - progress * progress);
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
            started = Time.time;
            material.SetColor("_BaseColor", plate ? new Color(1f, .66f, .20f) : new Color(.45f, .02f, .012f));
            source.transform.position = point;
            source.PlayOneShot(plate ? plateClip : exposedClip, .67f);
            Draw();
        }

        public void Draw()
        {
            if (volumePrefab)
            {
                for (int i = 0; i < volumes.Length; i++)
                    if (volumes[i] && volumes[i].activeSelf && Time.time >= expiry[i])
                        volumes[i].SetActive(false);
            }
            else DrawBlood();
            float progress = (Time.time - started) / Duration;
            for (int i = 0; i < strokes.Length; i++)
            {
                var stroke = strokes[i];
                // Blood sprays in more drops than plate dust and starts to fall.
                stroke.enabled = progress < 1f && (plate ? i < 4 : !volumePrefab);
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
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(plateClip);
            UnityEngine.Object.Destroy(exposedClip);
            foreach (var mark in marks) Release(mark);
            marks.Clear();
            // The actor root destroys all pooled instances on reset or backend switch.
            if (bloodMaterial) UnityEngine.Object.Destroy(bloodMaterial);
            foreach (var puff in puffs)
            {
                if (puff.node) UnityEngine.Object.Destroy(puff.node.gameObject);
                if (puff.material) UnityEngine.Object.Destroy(puff.material);
            }
        }
    }
}
