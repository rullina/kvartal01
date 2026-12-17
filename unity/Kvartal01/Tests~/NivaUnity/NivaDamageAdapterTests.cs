using System;
using System.Collections.Generic;
using Kvartal.Vehicles.Niva.UnityAdapters;
using UnityEngine;
using Xunit;
using NumVec3 = System.Numerics.Vector3;

namespace Kvartal.Vehicles.Niva.Tests
{
    /// <summary>Тесты Unity-адаптера повреждений Нивы (U-52) против минимальных заглушек UnityEngine.</summary>
    public class NivaDamageAdapterTests
    {
        sealed class RecordingEffects : INivaEffectsSink
        {
            public readonly List<Vector3> Shards = new List<Vector3>();
            public readonly List<(Vector3 Pos, Vector3 Normal, float Intensity)> Sparks = new List<(Vector3, Vector3, float)>();
            public bool SmokeEmitting;
            public int SmokeAmount;
            public Color SmokeColor;
            public Vector3 SmokeDir;

            public void SpawnGlassShards(Vector3 unityWorldPosition) => Shards.Add(unityWorldPosition);
            public void SpawnSparks(Vector3 unityWorldPosition, Vector3 unityWorldNormal, float intensity) =>
                Sparks.Add((unityWorldPosition, unityWorldNormal, intensity));
            public void UpdateHoodSmoke(bool emitting, int amount, Color color, Vector3 unityDirection)
            {
                SmokeEmitting = emitting;
                SmokeAmount = amount;
                SmokeColor = color;
                SmokeDir = unityDirection;
            }
        }

        static (UnityNivaDamageBehaviour Host, UnityNivaPanelPart ShellPart, Mesh ShellMesh, UnityNivaPanelPart BumperPart,
            UnityNivaGlassPart FrontGlass, UnityNivaGlassPart SideGlass, UnityNivaMountPart PlateMount, RecordingEffects Fx)
            CreateFixture()
        {
            var shellGo = new GameObject("Shell");
            var body = shellGo.AddComponent<Rigidbody>();
            body.mass = 1210f;

            var fx = new RecordingEffects();
            var host = new UnityNivaDamageBehaviour
            {
                shellTransform = shellGo.transform,
                chassisBody = body,
            };

            // Панель кузова с передними вершинами (Godot z = -1.7 -> Unity z = +1.7)
            var shellPart = new UnityNivaPanelPart(new GameObject("ShellFrame").transform);
            var shellMesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-0.4f, 0.7f, 1.7f),
                    new Vector3( 0.0f, 0.7f, 1.7f),
                    new Vector3( 0.4f, 0.7f, 1.7f),
                    new Vector3( 0.0f, 0.9f, 1.6f),
                },
            };
            PanelSetup shellSetup = UnityNivaRigHelper.BuildPanelSetup(
                "ShellFrame", shellPart, host.ShellGlobal, (0, "niva_bodyshell", shellMesh));

            // Передний бампер: один и тот же объект в Panels и Movables!
            var bumperGo = new GameObject("FrontBumper");
            bumperGo.transform.position = new Vector3(0f, 0.45f, 1.85f); // Godot z = -1.85
            bumperGo.transform.localPosition = new Vector3(0f, 0.45f, 1.85f);
            var bumperPart = new UnityNivaPanelPart(bumperGo.transform);
            var bumperMesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-0.6f, 0f, 0f),
                    new Vector3( 0.0f, 0f, 0f),
                    new Vector3( 0.6f, 0f, 0f),
                },
            };
            PanelSetup bumperSetup = UnityNivaRigHelper.BuildPanelSetup(
                "FrontBumper", bumperPart, host.ShellGlobal, (0, "bumper", bumperMesh));

            var matOrig = new Material("GlassOrig");
            var matCrack = new Material("GlassCracked");
            var matLam = new Material("GlassLaminated");

            var frontGlassGo = new GameObject("WindowFront");
            var frontRen = frontGlassGo.AddComponent<Renderer>();
            frontRen.sharedMaterial = matOrig;
            frontRen.bounds = new Bounds(new Vector3(0f, 1.25f, 0.7f), new Vector3(1.2f, 0.5f, 0.1f));
            var frontGlass = new UnityNivaGlassPart(frontGlassGo.transform, frontRen, matOrig, matCrack, matLam);

            var sideGlassGo = new GameObject("WindowDoorL");
            var sideRen = sideGlassGo.AddComponent<Renderer>();
            sideRen.sharedMaterial = matOrig;
            sideRen.bounds = new Bounds(new Vector3(-0.75f, 1.2f, 0f), new Vector3(0.05f, 0.45f, 0.7f));
            var sideGlass = new UnityNivaGlassPart(sideGlassGo.transform, sideRen, matOrig, matCrack, matLam);

            var rig = new NivaRig();
            rig.Panels.Add(shellSetup);
            rig.Panels.Add(bumperSetup);
            rig.Movables["FrontBumper"] = bumperPart;
            rig.Glass["WindowFront"] = frontGlass;
            rig.Glass["WindowDoorL"] = sideGlass;

            // Крепление номерного знака к носу ShellFrame
            var plateGo = new GameObject("PlateFront");
            plateGo.transform.localPosition = new Vector3(0f, 0.7f, 1.7f);
            var platePart = new UnityNivaMountPart("PlateFront", plateGo.transform);
            var mounts = new MountSet();
            var bindSurf = new DamageMount.BindSurface
            {
                Index = 0,
                Material = "niva_bodyshell",
                Vertices = (NumVec3[])shellSetup.Surfaces[0].Rest.Clone(),
            };
            mounts.Add(DamageMount.Bind("ShellFrame", new NumVec3(0f, 0.7f, -1.7f), new[] { bindSurf }, new IMountPart[] { platePart }, Basis.Identity));

            host.Bind(rig, mounts, fx);
            return (host, shellPart, shellMesh, bumperPart, frontGlass, sideGlass, platePart, fx);
        }

        [Fact]
        public void Frontal_impact_dents_mesh_scuffs_vertex_colors_and_moves_mounted_plate()
        {
            var (host, shellPart, shellMesh, _, _, _, plate, fx) = CreateFixture();
            Vector3 plateBefore = plate.Transform.localPosition;

            // Сильный фронтальный удар (dv = 10000 / 1210 ≈ 8.26 м/с) в точку носа Unity (0, 0.7, 1.7)
            var (dmg, fxInfo) = host.ApplyImpactUnity(new Vector3(0f, 0.7f, 1.7f), new Vector3(0f, 0f, -1f), impulse: 10000.0, sliding: 2.0);

            Assert.True(dmg.DeformedMeshes >= 1);
            Assert.True(dmg.MaxDent > 0.05);
            Assert.True(shellPart.UploadCount >= 1);
            Assert.True(shellMesh.RecalculateNormalsCount >= 1);
            // Краска потёрлась (RGB ушёл от 255 к серому грунту)
            Assert.True(shellMesh.colors32[1].r < 255);
            // Крепление номера сдвинулось вместе с вмятиной
            Assert.NotEqual(plateBefore.z, plate.Transform.localPosition.z);
            // Мотор получил урон и искры сработали
            Assert.True(fxInfo.EngineDamage > 0.0);
            Assert.True(fxInfo.Sparks);
            Assert.NotEmpty(fx.Sparks);
        }

        [Fact]
        public void Windshield_switches_to_cracked_and_laminated_while_side_glass_shatters()
        {
            var (host, _, _, _, frontGlass, sideGlass, _, fx) = CreateFixture();

            // Два удара по зоне лобового стекла -> трещины, потом триплекс (не исчезает!)
            host.ApplyImpactUnity(new Vector3(0f, 1.25f, 0.7f), new Vector3(0f, 0f, -1f), impulse: 9000.0);
            Assert.Equal(GlassLook.Cracked, frontGlass.CurrentLook);
            Assert.Equal("GlassCracked", frontGlass.Renderer.sharedMaterial.name);
            Assert.True(frontGlass.Visible);

            host.ApplyImpactUnity(new Vector3(0f, 1.25f, 0.7f), new Vector3(0f, 0f, -1f), impulse: 12000.0);
            Assert.Equal(GlassLook.Laminated, frontGlass.CurrentLook);
            Assert.Equal("GlassLaminated", frontGlass.Renderer.sharedMaterial.name);
            Assert.True(frontGlass.Visible);

            // Сильный удар по боковому стеклу -> выбито, скрыто, осколки заспавнены
            host.ApplyImpactUnity(new Vector3(-0.75f, 1.2f, 0f), new Vector3(1f, 0f, 0f), impulse: 16000.0);
            Assert.False(sideGlass.Visible);
            Assert.Single(fx.Shards);
        }

        [Fact]
        public void Bumper_detaches_into_debris_and_expires_after_6_seconds()
        {
            var (host, _, _, bumper, _, _, _, _) = CreateFixture();

            // Двумя сильными ударами отрываем передний бампер
            host.ApplyImpactUnity(new Vector3(0f, 0.45f, 1.85f), new Vector3(0f, 0f, -1f), impulse: 14000.0);
            host.ApplyImpactUnity(new Vector3(0f, 0.45f, 1.85f), new Vector3(0f, 0f, -1f), impulse: 14000.0);

            Assert.True(host.Damage.IsDetached("FrontBumper"));
            Assert.False(bumper.Visible);
            Assert.Equal(1, host.ActiveDebrisCount);
            Assert.Equal(1, host.SpawnedDebrisTotal);

            // Через 6 секунд обломок освобождается
            host.StepPhysics(NivaDamage.DebrisTtl + 0.1, speed: 5.0);
            Assert.Equal(0, host.ActiveDebrisCount);
            Assert.Equal(1, host.FreedDebrisTotal);
        }

        [Fact]
        public void Hood_smoke_activates_on_engine_damage_and_bottomed_emits_sparks()
        {
            var (host, _, _, _, _, _, _, fx) = CreateFixture();

            // Два фронтальных удара -> перегрев двигателя >= 0.28 -> дым включён
            host.ApplyImpactUnity(new Vector3(0f, 0.7f, 1.7f), new Vector3(0f, 0f, -1f), impulse: 14000.0);
            host.ApplyImpactUnity(new Vector3(0f, 0.7f, 1.7f), new Vector3(0f, 0f, -1f), impulse: 14000.0);
            Assert.True(fx.SmokeEmitting);

            // Разгон сносит струю дыма назад (в Unity назад = -Z)
            host.StepPhysics(0.1, speed: 16.0);
            Assert.True(fx.SmokeDir.z < -0.5f);

            int sparksBefore = fx.Sparks.Count;
            host.OnBottomedUnity(new Vector3(0f, 0.2f, 0f), speed: 2.5);
            Assert.Equal(sparksBefore + 1, fx.Sparks.Count);
        }

        [Fact]
        public void ResetAll_restores_mesh_glass_bumper_and_smoke()
        {
            var (host, _, shellMesh, bumper, frontGlass, sideGlass, plate, fx) = CreateFixture();
            Vector3 restVertex = shellMesh.vertices[1];
            Vector3 restPlate = plate.Transform.localPosition;

            host.ApplyImpactUnity(new Vector3(0f, 0.7f, 1.7f), new Vector3(0f, 0f, -1f), impulse: 16000.0);
            host.ApplyImpactUnity(new Vector3(-0.75f, 1.2f, 0f), new Vector3(1f, 0f, 0f), impulse: 16000.0);
            host.ApplyImpactUnity(new Vector3(0f, 0.45f, 1.85f), new Vector3(0f, 0f, -1f), impulse: 16000.0);

            host.ResetAll();

            Assert.Equal(0.0, host.Damage.TotalDamage);
            Assert.Equal(0, host.ActiveDebrisCount);
            Assert.True(bumper.Visible);
            Assert.True(sideGlass.Visible);
            Assert.Equal(GlassLook.Original, frontGlass.CurrentLook);
            Assert.False(fx.SmokeEmitting);
            Assert.Equal(restVertex.z, shellMesh.vertices[1].z);
            Assert.Equal(restPlate.z, plate.Transform.localPosition.z);
        }

        [Fact]
        public void Rebind_clears_old_debris_and_restores_the_previous_vehicle()
        {
            var (host, _, _, bumper, _, _, _, _) = CreateFixture();
            GameObject debris = null;
            host.OnDebrisSpawned += (_, go) => debris = go;
            host.ApplyImpactUnity(new Vector3(0f, 0.45f, 1.85f), new Vector3(0f, 0f, -1f), impulse: 16000.0);
            Assert.NotNull(debris);
            Assert.False(bumper.Visible);

            host.Bind(new NivaRig());

            Assert.True(debris.IsDestroyed);
            Assert.True(bumper.Visible);
            Assert.Equal(0, host.ActiveDebrisCount);
            Assert.Equal(1, host.FreedDebrisTotal);
        }

        [Fact]
        public void AutoBind_hinge_rattle_open_tailgate_and_debris_hook_work()
        {
            var shellGo = new GameObject("Shell");
            var body = shellGo.AddComponent<Rigidbody>();
            body.mass = 1210f;
            var host = new UnityNivaDamageBehaviour { shellTransform = shellGo.transform, chassisBody = body };

            var doorLGo = new GameObject("DoorL");
            doorLGo.transform.position = new Vector3(-0.8f, 0.9f, 0.1f);
            var tailGo = new GameObject("Tailgate");
            tailGo.transform.position = new Vector3(0f, 1.0f, -1.7f);
            var bumperGo = new GameObject("FrontBumper");
            bumperGo.transform.position = new Vector3(0f, 0.45f, 1.85f);
            var bumperRen = bumperGo.AddComponent<Renderer>();
            bumperRen.bounds = new Bounds(bumperGo.transform.position, new Vector3(1.52f, 0.22f, 0.28f));

            var lensGo = new GameObject("HeadlampLensL");
            lensGo.transform.position = new Vector3(-0.55f, 0.78f, 1.82f);

            var frameGo = new GameObject("ShellFrame");
            var map = new Dictionary<string, Transform>
            {
                ["ShellFrame"] = frameGo.transform,
                ["DoorL"] = doorLGo.transform,
                ["Tailgate"] = tailGo.transform,
                ["FrontBumper"] = bumperGo.transform,
                ["HeadlampLensL"] = lensGo.transform,
            };
            var dummyMesh = new Mesh
            {
                vertices = new[] { new Vector3(-0.3f, 0.7f, 1.5f), new Vector3(0.3f, 0.7f, 1.5f) },
            };

            NivaRig rig = UnityNivaRigHelper.AutoBindFromMap(
                map,
                host.ShellGlobal,
                surfaceProvider: (name, _) => name == "FrontBumper" || name == "ShellFrame"
                    ? new[] { (0, "niva_bodyshell", dummyMesh) }
                    : null);
            Assert.Same(rig.Panels.Find(x => x.Name == "FrontBumper").Part, rig.Movables["FrontBumper"]);
            Assert.True(rig.Hinges.ContainsKey("DoorL"));
            Assert.True(rig.Hinges.ContainsKey("Tailgate"));
            Assert.True(rig.Movables.ContainsKey("FrontBumper"));
            Assert.True(rig.Lenses.ContainsKey("HeadlampLensL"));

            string hookedPart = null;
            GameObject hookedGo = null;
            host.OnDebrisSpawned += (part, go) => { hookedPart = part; hookedGo = go; };
            host.Bind(rig);

            // Повреждаем петли DoorL и Tailgate
            host.ApplyImpactUnity(new Vector3(-0.8f, 0.9f, 0.1f), new Vector3(1f, 0f, 0f), impulse: 16000.0);
            host.ApplyImpactUnity(new Vector3(0f, 1.0f, -1.7f), new Vector3(0f, 0f, 1f), impulse: 16000.0);
            Assert.True(host.Damage.HingeDamage("DoorL") > 0.15);
            Assert.True(host.Damage.HingeDamage("Tailgate") > 0.15);

            // Открываем багажник (> 0.25 рад ≈ 30°): адаптер не должен затирать открытую дверь дребезгом
            tailGo.transform.localEulerAngles = new Vector3(30f, 0f, 0f);
            Quaternion tailRotBefore = tailGo.transform.localRotation;

            host.StepPhysics(0.2, speed: 12.0);
            Assert.NotEqual(Quaternion.identity, doorLGo.transform.localRotation);
            Assert.Equal(tailRotBefore, tailGo.transform.localRotation);

            // Отрываем бампер и проверяем хук OnDebrisSpawned + габарит коллайдера по Renderer.bounds.size
            host.ApplyImpactUnity(new Vector3(0f, 0.45f, 1.85f), new Vector3(0f, 0f, -1f), impulse: 16000.0);
            host.ApplyImpactUnity(new Vector3(0f, 0.45f, 1.85f), new Vector3(0f, 0f, -1f), impulse: 16000.0);
            Assert.Equal("FrontBumper", hookedPart);
            Assert.NotNull(hookedGo);
            var debrisCol = hookedGo.GetComponent<BoxCollider>();
            Assert.NotNull(debrisCol);
            Assert.InRange(debrisCol.size.x, 1.50f, 1.54f);
        }
    }
}
