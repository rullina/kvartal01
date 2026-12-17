// Сценарии пробы на RayFire 2 (U-23c): те же стена, окно, взрыв и выстрелы, что у «own» (School/FractureSpike).
// Объект целиком режется RayFire во время игры (Mesh, Demolition Runtime, Voronoi по числу кусков из SpikeGeometry).
using System;
using System.Collections.Generic;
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

        enum Kind { WallBlast, WallShots, WindowShot }

        sealed class Scenario : ISpikeScenario
        {
            readonly Kind kind;
            RayfireRigid rigid;
            Transform root;
            int shotsFired;

            public Scenario(Kind kind) { this.kind = kind; }

            public void Build(Transform root, string dataDir)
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

                rigid = cube.AddComponent<RayfireRigid>();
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

            // RayFire хранит куски в rigid.fragments; пока демолиция стоит в очереди менеджера, их ноль
            public int CountBodies()
            {
                if (rigid == null || rigid.fragments == null) return 0;
                int n = 0;
                for (int i = 0; i < rigid.fragments.Count; i++)
                    if (rigid.fragments[i] != null && rigid.fragments[i].physics != null && rigid.fragments[i].physics.rb != null && !rigid.fragments[i].physics.rb.isKinematic) n++;
                return n;
            }

            public int CountFragments() { return rigid == null || rigid.fragments == null ? 0 : rigid.fragments.Count; }
            public void Cleanup() { }
        }
    }
}
