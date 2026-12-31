using System.Collections.Generic;
using Kvartal.Actors.Bodies;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.DemoReactions
{
    internal sealed class SkinContacts
    {
        const int Capacity = 20; // one actor, independent rings for body and world
        readonly SkinPatch.Source[] sources;
        readonly SkinPatch[] decals = new SkinPatch[Capacity];
        readonly Transform[] stains = new Transform[Capacity];
        readonly ParticleSystem[] bursts = new ParticleSystem[2];
        readonly Mesh temp = new Mesh { name = "D2 skin sample" };
        readonly Mesh splash = new Mesh { name = "D2 surface mark" };
        readonly List<Vector3> samples = new List<Vector3>();
        readonly Material cloth, gear, skin, chips, blood;
        readonly int world;
        int next, nextGround;
        public bool BloodVisible { get; set; } = true;
        public float BloodIntensity
        {
            get => blood.GetColor("_Tint").a;
            set
            {
                // Actor-local materials are shared by existing marks and future contacts.
                void Scale(Material material)
                {
                    var tint = material.GetColor("_Tint");
                    tint.a = value;
                    material.SetColor("_Tint", tint);
                }
                Scale(cloth);
                Scale(skin);
                Scale(blood);
            }
        }
        public int Count { get; private set; }
        public int GroundCount { get; private set; }
        public Vector3 LastMark => Count == 0 || Surface == "none" ? Vector3.zero : Point(Count - 1);
        public float Error { get; private set; }
        public string Surface { get; private set; } = "none";

        public SkinContacts(SkinnedMeshRenderer[] skins, SwatProfile profile, int worldMask)
        {
            world = worldMask;
            sources = System.Array.ConvertAll(skins, s => new SkinPatch.Source(s, profile));
            var shader = Resources.Load<Shader>("D2Impact");
            Material Paint(Color color, float mode)
            {
                var m = new Material(shader);
                m.SetColor("_Tint", color);
                m.SetFloat("_Mode", mode);
                return m;
            }
            cloth = Paint(new Color(.41f, .039f, .036f), 0);
            skin = Paint(new Color(.54f, .033f, .028f), 0);
            gear = Paint(new Color(.59f, .57f, .49f), 1);
            chips = Paint(new Color(1f, .74f, .33f), 2);
            blood = Paint(new Color(.47f, .016f, .026f), 2);
            splash.vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1) };
            splash.SetUVs(0, new List<Vector3>(splash.vertices));
            splash.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        }

        public void Apply(Vector3 at, Vector3 dir, Vector3 normal)
        {
            var hit = new SkinPatch.Contact { Score = float.MaxValue };
            foreach (var src in sources) src.Search(temp, at, dir, ref hit);
            Surface = hit.Source == null ? "none" : hit.Source.SurfaceAt(hit);
            Error = hit.Source == null ? float.PositiveInfinity : Vector3.Distance(at, hit.Point);
            if (hit.Source == null) return;
            bool plate = Surface == "gear";
            if (!plate && !BloodVisible) return;
            var material = plate ? gear : Surface == "skin" ? skin : cloth;
            var patch = decals[next] ??= new SkinPatch();
            patch.Set(hit, material, (float)Gore.WoundSize * (plate ? .31f : .52f));
            Count = Mathf.Min(Capacity, Count + 1);
            next = (next + 1) % Capacity;

            var point = hit.Point;
            Emit(point, hit.Normal, plate);
            // #133: use the real receiver transform, never the character's moving root.
            if (!Physics.Raycast(point, Vector3.down + .23f * normal, out var surface, 6, world,
                QueryTriggerInteraction.Ignore)) return;
            var stain = stains[nextGround];
            if (!stain)
            {
                var go = new GameObject("D2 floor mark");
                go.AddComponent<MeshFilter>().sharedMesh = splash;
                go.AddComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                stain = stains[nextGround] = go.transform;
            }
            stain.gameObject.layer = surface.collider.gameObject.layer;
            stain.GetComponent<MeshRenderer>().sharedMaterial = material;
            stain.SetParent(null, false);
            stain.SetPositionAndRotation(surface.point + surface.normal * .002f,
                Quaternion.FromToRotation(Vector3.forward, surface.normal) * Quaternion.Euler(0, 0, nextGround * 73));
            stain.localScale = new Vector3(1, .7f, 1) * (plate ? .024f : .115f);
            stain.SetParent(surface.collider.transform, true);
            stain.gameObject.SetActive(true);
            GroundCount = Mathf.Min(Capacity, GroundCount + 1);
            nextGround = (nextGround + 1) % Capacity;
        }

        void Emit(Vector3 at, Vector3 n, bool plate)
        {
            int i = plate ? 1 : 0;
            var ps = bursts[i];
            if (!ps)
            {
                var go = new GameObject(plate ? "D2 fragments" : "D2 drops");
                ps = bursts[i] = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.startLifetime = plate ? .16f : (float)Gore.SprayLifetime;
                main.startSize = new ParticleSystem.MinMaxCurve(.006f, plate ? .014f : .026f);
                main.startSpeed = new ParticleSystem.MinMaxCurve((float)Gore.SpraySpeedMin, (float)Gore.SpraySpeedMax);
                main.gravityModifier = 1;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 4 * Gore.SprayAmount;
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.radius = .008f;
                shape.angle = (float)Gore.SpraySpread;
                var render = go.GetComponent<ParticleSystemRenderer>();
                render.sharedMaterial = plate ? chips : blood;
                render.renderMode = plate ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            }
            ps.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.forward, n));
            if (!ps.isPlaying) ps.Play();
            ps.Emit(plate ? 9 : Gore.SprayAmount);
        }

        SkinPatch Patch(int i) => decals[(next - Count + i + Capacity) % Capacity];
        public Vector3 Point(int i) => Patch(i).Sample(temp, samples, false);
        public float Drift(int i) => Vector3.Distance(Point(i), Patch(i).Sample(temp, samples, true));
        public Vector3 GroundPoint(int i) => stains[(nextGround - GroundCount + i + Capacity) % Capacity].position;

        public void Reset()
        {
            foreach (var patch in decals) patch?.Hide();
            foreach (var t in stains) if (t) t.gameObject.SetActive(false);
            foreach (var ps in bursts) if (ps) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Count = GroundCount = next = nextGround = 0;
            Surface = "none";
            Error = 0;
        }

        public void Dispose()
        {
            foreach (var patch in decals) patch?.Dispose();
            foreach (var t in stains) if (t) Release(t.gameObject);
            foreach (var ps in bursts) if (ps) Release(ps.gameObject);
            Release(temp); Release(splash);
            Release(cloth); Release(skin); Release(gear); Release(chips); Release(blood);
        }

        internal static void Release(Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
