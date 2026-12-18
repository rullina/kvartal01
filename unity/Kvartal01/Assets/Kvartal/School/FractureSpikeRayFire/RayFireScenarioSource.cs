// Сценарии пробы на RayFire 2 (U-23c): те же стена, окно, взрыв и выстрелы, что у «own» (School/FractureSpike).
// Объект целиком режется RayFire во время игры (Mesh, Demolition Runtime, Voronoi по числу кусков из SpikeGeometry).
using System;
using Kvartal.School.Fracture.Spike;
using RayFire;
using UnityEngine;

namespace Kvartal.School.Fracture.SpikeRayFire
{
    public sealed class RayFireScenarioSource : ISpikeScenarioSource
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), SpikeRunner.Flag) < 0) return;
            SpikeRegistry.Register(new RayFireScenarioSource());
        }

        public string ProviderId => "rayfire";
        public string Version => "RayFire 2 v" + RayfireMan.buildMajor + "." + RayfireMan.buildMinor;

        public ISpikeScenario Create(string scenarioId)
        {
            switch (scenarioId)
            {
                case SpikeScenarios.WallBlast: return new Scenario(Kind.WallBlast);
                case SpikeScenarios.WallShots: return new Scenario(Kind.WallShots);
                case SpikeScenarios.WindowShot: return new Scenario(Kind.WindowShot);
                default: return null;
            }
        }

        internal enum Kind { WallBlast, WallShots, WindowShot }

        internal sealed class Scenario : ISpikeScenario
        {
            readonly Kind kind;
            internal RayfireRigid Target { get; private set; }
            internal RayfireRigid[] Fragments => fragments;
            RFDemolitionEvent demolitionEvent;
            RayfireRigid[] fragments = Array.Empty<RayfireRigid>();
            Mesh readableMesh;
            Transform root;
            int shotsFired;

            public Scenario(Kind kind) { this.kind = kind; }

            public void Build(Transform root, string dataDir) => Build(root, dataDir, null);

            internal void Build(Transform root, string dataDir, Material surface)
            {
                this.root = root;
                if (RayfireMan.inst == null)
                {
                    var man = new GameObject("RayFireMan");
                    man.transform.SetParent(root);
                    man.AddComponent<RayfireMan>();
                }
                bool window = kind == Kind.WindowShot;
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = window ? "RayFireWindow" : "RayFireWall";
                cube.transform.SetParent(root);
                cube.transform.position = window ? SpikeGeometry.WindowCenter : SpikeGeometry.WallCenter;
                cube.transform.localScale = window
                    ? new Vector3(SpikeGeometry.WindowWidth, SpikeGeometry.WindowHeight, SpikeGeometry.WindowThickness)
                    : new Vector3(SpikeGeometry.WallLength, SpikeGeometry.WallHeight, SpikeGeometry.WallThickness);
                var filter = cube.GetComponent<MeshFilter>();
                if (filter.sharedMesh == null || !filter.sharedMesh.isReadable)
                {
                    readableMesh = CreateReadableCube();
                    filter.sharedMesh = readableMesh;
                }

                if (surface) cube.GetComponent<Renderer>().sharedMaterial = surface;
                var rigid = cube.AddComponent<RayfireRigid>();
                Target = rigid;
                rigid.init = RayfireRigid.InitType.ByMethod;
                rigid.simTp = SimType.Inactive;                  // стоит на месте, пока не разрушат или не активируют
                rigid.objTp = ObjectType.Mesh;
                rigid.dmlTp = DemolitionType.Runtime;
                rigid.physics.mt = window ? MaterialType.Glass : MaterialType.Brick;
                rigid.mshDemol.am = window ? SpikeGeometry.WindowPieces : SpikeGeometry.WallPieces;
                rigid.mshDemol.sd = 1;                           // seed: одна и та же нарезка от запуска к запуску
                rigid.mshDemol.sim = FragSimType.Dynamic;
                rigid.damage.en = true;
                rigid.damage.max = 100f;
                rigid.fading.dml = true;                         // куски исчезают сами, как у нашего бюджета обломков
                rigid.fading.ftp = FadeType.Destroy;
                rigid.fading.ltp = RFFadeLifeType.ByLifeTime;
                rigid.fading.ltm = window ? 8f : 10f;
                rigid.fading.lvr = 2f;
                rigid.Initialize();
                if (!rigid.initialized || rigid.dmlTp != DemolitionType.Runtime)
                    throw new InvalidOperationException("RayFire не включил разрушение для " + cube.name);
                demolitionEvent = rigid.demolitionEvent;
                demolitionEvent.LocalEvent += CaptureFragments;
            }

            static Mesh CreateReadableCube()
            {
                var normals = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                var vertices = new Vector3[24];
                var uv = new Vector2[vertices.Length];
                var indices = new int[36];
                for (int face = 0; face < normals.Length; face++)
                {
                    Vector3 normal = normals[face];
                    Vector3 axis = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
                    Vector3 side = Vector3.Cross(axis, normal) * 0.5f;
                    Vector3 height = Vector3.Cross(normal, side);
                    Vector3 center = normal * 0.5f;
                    int v = face * 4;
                    vertices[v] = center - side - height;
                    vertices[v + 1] = center + side - height;
                    vertices[v + 2] = center + side + height;
                    vertices[v + 3] = center - side + height;
                    uv[v] = Vector2.zero;
                    uv[v + 1] = Vector2.right;
                    uv[v + 2] = Vector2.one;
                    uv[v + 3] = Vector2.up;
                    int t = face * 6;
                    indices[t] = indices[t + 3] = v;
                    indices[t + 1] = v + 1;
                    indices[t + 2] = indices[t + 4] = v + 2;
                    indices[t + 5] = v + 3;
                }
                var mesh = new Mesh { name = "RayFire spike cube", vertices = vertices, uv = uv, triangles = indices };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            public bool Step(int frame)
            {
                switch (kind)
                {
                    case Kind.WallBlast:
                        if (frame != 0) return false;
                        Explode();
                        return true;
                    case Kind.WallShots:
                        if (frame % SpikeGeometry.ShotEveryFrames != 0 || shotsFired >= SpikeGeometry.ShotCount) return false;
                        shotsFired++;
                        Shoot(SpikeGeometry.WallCenter + new Vector3(0.25f, 0.25f, 0f), 12f);   // винтовка 0,12 от max 100: девять выстрелов до разрушения
                        return true;
                    default:
                        if (frame != 0) return false;
                        Shoot(SpikeGeometry.WindowCenter, 100f);                                  // стекло ломается с одного выстрела (решение Boo 17.12.2026)
                        return true;
                }
            }

            void Explode()
            {
                var go = new GameObject("RayFireBomb");
                go.transform.SetParent(root);
                go.transform.position = SpikeGeometry.WallCenter + new Vector3(0f, 0f, -0.5f);
                var bomb = go.AddComponent<RayfireBomb>();
                bomb.rangeType = RayfireBomb.RangeType.Spherical;
                bomb.range = SpikeGeometry.BlastRadius;
                bomb.strength = SpikeGeometry.BlastPower * 3f;   // у RayFire своя шкала силы: множитель подобран мной, не сверен с Godot
                bomb.affectInactive = true;
                bomb.applyDamage = true;
                bomb.damageValue = 1000f;                        // на краю радиуса остаётся ≥ max: взрыв разрушает стену целиком
                bomb.Explode(0f);
            }

            void Shoot(Vector3 target, float damage)
            {
                var go = new GameObject("RayFireGun");
                go.transform.SetParent(root);
                Vector3 from = target + new Vector3(0f, 0f, -5f);
                go.transform.position = from;
                var gun = go.AddComponent<RayfireGun>();
                gun.maxDistance = 20f;
                gun.damage = damage;
                gun.strength = 1f;
                gun.radius = 0.25f;
                gun.type = RayfireGun.ImpactType.AddForceAtPosition;
                gun.affectInactive = true;
                gun.Shoot(from, Vector3.forward);
                UnityEngine.Object.Destroy(go);
            }

            // RayFire вызывает событие до удаления исходного объекта.
            void CaptureFragments(RayfireRigid source)
            {
                fragments = source.fragments?.ToArray() ?? Array.Empty<RayfireRigid>();
            }

            public int CountBodies()
            {
                int n = 0;
                foreach (RayfireRigid fragment in fragments)
                {
                    if (fragment == null || !fragment.gameObject.activeInHierarchy) continue;
                    Rigidbody body = fragment.physics?.rb;
                    if (body != null && !body.isKinematic) n++;
                }
                return n;
            }

            public int CountFragments()
            {
                int count = 0;
                foreach (RayfireRigid fragment in fragments)
                    if (fragment != null && fragment.gameObject.activeInHierarchy) count++;
                return count;
            }

            public void Cleanup()
            {
                if (demolitionEvent != null) demolitionEvent.LocalEvent -= CaptureFragments;
                if (readableMesh != null) UnityEngine.Object.Destroy(readableMesh);
            }
        }
    }
}
