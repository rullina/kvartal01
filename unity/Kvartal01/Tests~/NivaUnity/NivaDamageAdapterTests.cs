using System;
using System.Collections.Generic;
using Kvartal.Vehicles.Niva.UnityAdapters;
using UnityEngine;
using Xunit;
using NumVec3 = System.Numerics.Vector3;

namespace Kvartal.Vehicles.Niva.Tests
{
    /// <summary>Test the U-52 Niva damage adapter against minimal UnityEngine stubs.</summary>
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

            // Body panel with front vertices (Godot z = -1.7 → Unity z = +1.7)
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

            // The front bumper is the same object in Panels and Movables.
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
            var lens = new GameObject("HeadlampLensR");
            lens.transform.position = new Vector3(.57f, .69f, 1.64f);
            rig.Lenses[lens.name] = new UnityNivaPart(lens.transform, lens.AddComponent<Renderer>());

            // License plate mounted on the ShellFrame nose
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
        public void Smoke_tracks_mechanical_loss_without_counting_a_crash_twice()
        {
            var rig = CreateFixture();
            var host = rig.Host;
            host.Damage.MechanicsChanged += () => host.Effects.SetEngineLoss(host.Damage.Mechanics.EngineLoss);
            void Shoot() => host.Damage.ApplyShot(new Kvartal.Contracts.Vec3(0, .7f, -1.765f), 25);
            Shoot();
            host.StepPhysics(.02, 0);
            Assert.False(rig.Fx.SmokeEmitting);
            Shoot();
            host.StepPhysics(.02, 0);
            Assert.True(rig.Fx.SmokeEmitting);
            Assert.Equal(18, rig.Fx.SmokeAmount);
            Shoot();
            host.StepPhysics(.02, 16);
            Assert.Equal(28, rig.Fx.SmokeAmount);
            Assert.True(rig.Fx.SmokeDir.z < 0);
            host.ApplyImpactUnity(new Vector3(0, .7f, 1.7f), new Vector3(0, 0, -1), host.Mass * 6);
            Assert.Equal(host.Damage.Mechanics.EngineLoss, host.Effects.EngineDamage);
            Assert.Single(rig.Fx.Sparks);
            host.ResetAll();
            Assert.False(rig.Fx.SmokeEmitting);
            Assert.Equal(0, host.Effects.EngineDamage);
        }

        [Fact]
        public void Shots_damage_one_zone_and_reset_with_the_mesh()
        {
            var fixture = CreateFixture();
            var damage = fixture.Host.Damage;
            int updates = 0;
            damage.MechanicsChanged += () => updates++;
            void Shoot(float x, float y, float z, double amount = 25) =>
                damage.ApplyShot(new Kvartal.Contracts.Vec3(x, y, z), amount);

            Shoot(0, .69f, -1.765f, double.NaN);
            Shoot(0, .69f, -1.765f, 0);
            Shoot(float.NaN, .69f, -1.765f);
            Assert.Equal(0, updates);
            Shoot(0, 1.2f, -1.765f);
            Assert.Equal(GlassLook.Cracked, fixture.FrontGlass.CurrentLook);
            Assert.Equal(GlassLook.Original, fixture.SideGlass.CurrentLook);
            Shoot(0, 1.2f, -1.765f);
            Assert.Equal(GlassLook.Laminated, fixture.FrontGlass.CurrentLook);
            Assert.True(fixture.FrontGlass.Visible);
            Shoot(-.79f, 1.2f, 0);
            Shoot(-.79f, 1.2f, 0);
            Assert.False(fixture.SideGlass.Visible);
            Shoot(-.79f, .35f, -1.10f);
            Shoot(.57f, .69f, -1.765f);
            Assert.Equal(1, damage.Mechanics.FlatMask);
            Assert.True(damage.Mechanics.Pull < 0);
            Assert.Equal(4, damage.Mechanics.BrokenLampMask);
            Assert.True(damage.LensBroken("HeadlampLensR"));
            Assert.Equal(0, damage.Mechanics.EngineLoss);
            for (int i = 0; i < 4; i++) Shoot(0, .69f, -1.765f);
            Assert.Equal(1, damage.Mechanics.EngineLoss);
            Assert.Equal(10, damage.ShotCount);
            Assert.Equal(10, updates);
            Assert.Equal(0, damage.ImpactCount);
            Assert.Equal(0, fixture.Host.ActiveDebrisCount);
            fixture.Host.ResetAll();
            Assert.Equal(11, updates);
            Assert.Equal(0, damage.ShotCount);
            Assert.Equal(0, damage.Mechanics.EngineLoss);
            Assert.Equal(0, damage.Mechanics.FlatMask);
            Assert.Equal(0, damage.Mechanics.BrokenLampMask);
            Assert.False(damage.LensBroken("HeadlampLensR"));
            Assert.Equal(0, damage.Mechanics.Pull);
            Assert.True(fixture.SideGlass.Visible);
            Assert.Equal(GlassLook.Original, fixture.FrontGlass.CurrentLook);
        }

        [Fact]
        public void Fast_scrape_below_the_normal_threshold_leaves_the_body_intact()
        {
            var rig = CreateFixture();
            var host = rig.Host;
            var normal = new Vector3(0, 0, -1);
            var scrape = new Vector3(726, 0, -968); // 1 m/s total, 0.8 m/s normal at 1210 kg.
            Assert.True(scrape.magnitude > host.Mass * NivaDamage.DentStart);
            Assert.False(UnityNivaDamageBehaviour.TryGetDamageImpulse(scrape, normal, host.Mass, out float load));
            Assert.Equal(968f, load);

            // Separate scrapes can throw sparks without damaging the car.
            for (int i = 0; i < 3; i++)
                host.ApplyImpactUnity(new Vector3(0, .7f, 1.7f), normal, load, sliding: 17, chassisContact: true);

            Assert.Equal(3, host.Effects.SparkBursts);
            Assert.Equal(0, host.Damage.ImpactCount);
            Assert.Equal(0, host.Damage.TotalDamage);
            Assert.Equal(0, rig.ShellPart.UploadCount);
            Assert.Equal(0, host.Damage.Mechanics.EngineLoss);
            Assert.Equal(0, host.Effects.EngineDamage);
        }

        [Fact]
        public void Separate_oblique_hits_accumulate_only_normal_load_and_repair_restores_the_next_hit()
        {
            var rig = CreateFixture();
            var host = rig.Host;
            var point = new Vector3(0, .7f, 1.7f);
            var normal = new Vector3(0, 0, -1);
            var impulse = new Vector3(7260, 0, -9680); // 10 m/s total, 8 m/s normal.
            Assert.True(UnityNivaDamageBehaviour.TryGetDamageImpulse(impulse, normal, host.Mass, out float load));
            Assert.Equal(9680f, load);
            ImpactResult Hit() => host.ApplyImpactUnity(point, normal, load, sliding: 17, chassisContact: true).DamageResult;

            var first = Hit();
            double loss = host.Damage.Mechanics.EngineLoss;
            Assert.True(first.MaxDent > 0);
            Assert.True(loss > 0);
            Assert.True(rig.BumperPart.Visible);

            var second = Hit();
            Assert.Equal(2, host.Damage.ImpactCount);
            Assert.True(second.TotalDamage > first.TotalDamage);
            Assert.True(host.Damage.Mechanics.EngineLoss > loss);
            Assert.False(rig.BumperPart.Visible);
            Assert.Equal(1, host.ActiveDebrisCount);

            host.ResetAll();
            Assert.Equal(0, host.Damage.ImpactCount);
            Assert.Equal(0, host.Damage.TotalDamage);
            Assert.Equal(0, host.Damage.Mechanics.EngineLoss);
            Assert.True(rig.BumperPart.Visible);
            Assert.Equal(0, host.ActiveDebrisCount);

            var direct = host.ApplyImpactUnity(point, normal, host.Mass * 8, chassisContact: true).DamageResult;
            Assert.Equal(1, host.Damage.ImpactCount);
            Assert.Equal(first.TotalDamage, direct.TotalDamage);
            Assert.Equal(first.MaxDent, direct.MaxDent);
            Assert.Equal(loss, host.Damage.Mechanics.EngineLoss);
        }

        [Fact]
        public void Normal_load_requires_more_than_the_dent_threshold()
        {
            var normal = new Vector3(0, 0, -1);
            Assert.False(UnityNivaDamageBehaviour.TryGetDamageImpulse(
                new Vector3(0, 0, -1028.5f), normal, 1210, out float load));
            Assert.Equal(1028.5f, load);
            Assert.True(UnityNivaDamageBehaviour.TryGetDamageImpulse(
                new Vector3(0, 0, 1029), normal * 2f, 1210, out load));
            Assert.Equal(1029f, load);
            Assert.False(UnityNivaDamageBehaviour.TryGetDamageImpulse(
                new Vector3(0, 0, -255), normal, 100, out _)); // 300 kg minimum effective mass.
        }

        [Fact]
        public void Lateral_corner_load_reaches_the_chassis_but_a_vertical_landing_does_not()
        {
            var host = CreateFixture().Host;
            var corner = new Vector3(.7f, .6f, 1.7f);
            host.ApplyImpactUnity(corner, new Vector3(0, 1, 0), host.Mass * 9, chassisContact: true);
            Assert.Equal(0, host.Damage.Mechanics.Pull);
            host.ApplyImpactUnity(corner, new Vector3(0, 0, -1), host.Mass * 9, chassisContact: true);
            Assert.True(host.Damage.Mechanics.Pull > 0);
            Assert.Equal(4, host.Damage.Mechanics.FlatMask);
            host.ResetAll();
            host.ApplyImpactUnity(corner, new Vector3(0, 0, -1), host.Mass * 15,
                chassisContact: true, spansBumper: true);
            Assert.InRange(host.Damage.Mechanics.EngineLoss, .01, .2);
            Assert.True(host.Damage.LensBroken("HeadlampLensR"));
            Assert.Equal(4, host.Damage.Mechanics.BrokenLampMask);
            Assert.Equal(0, host.Damage.Mechanics.FlatMask);
            Assert.Equal(0, host.Damage.Mechanics.Pull);
        }

        [Fact]
        public void Frontal_impact_dents_mesh_scuffs_vertex_colors_and_moves_mounted_plate()
        {
            var (host, shellPart, shellMesh, _, _, _, plate, fx) = CreateFixture();
            Vector3 plateBefore = plate.Transform.localPosition;

            // Hard frontal impact (dv = 10000 / 1210 ≈ 8.26 m/s) at the Unity nose point (0, 0.7, 1.7)
            var (dmg, fxInfo) = host.ApplyImpactUnity(new Vector3(0f, 0.7f, 1.7f), new Vector3(0f, 0f, -1f), impulse: 10000.0, sliding: 2.0);

            Assert.True(dmg.DeformedMeshes >= 1);
            Assert.True(dmg.MaxDent > 0.05);
            Assert.True(shellPart.UploadCount >= 1);
            Assert.True(shellMesh.RecalculateNormalsCount >= 1);
            // Paint scuffed (RGB shifts from 255 toward gray primer).
            Assert.True(shellMesh.colors32[1].r < 255);
            // Plate mount moved with the dent.
            Assert.NotEqual(plateBefore.z, plate.Transform.localPosition.z);
            // Engine damaged and sparks triggered.
            Assert.True(fxInfo.EngineDamage > 0.0);
            Assert.True(fxInfo.Sparks);
            Assert.NotEmpty(fx.Sparks);
        }

        [Fact]
        public void Windshield_switches_to_cracked_and_laminated_while_side_glass_shatters()
        {
            var (host, _, _, _, frontGlass, sideGlass, _, fx) = CreateFixture();

            // Two windshield hits cause cracks, then laminated glass. The pane stays visible.
            host.ApplyImpactUnity(new Vector3(0f, 1.25f, 0.7f), new Vector3(0f, 0f, -1f), impulse: 9000.0);
            Assert.Equal(GlassLook.Cracked, frontGlass.CurrentLook);
            Assert.Equal("GlassCracked", frontGlass.Renderer.sharedMaterial.name);
            Assert.True(frontGlass.Visible);

            host.ApplyImpactUnity(new Vector3(0f, 1.25f, 0.7f), new Vector3(0f, 0f, -1f), impulse: 12000.0);
            Assert.Equal(GlassLook.Laminated, frontGlass.CurrentLook);
            Assert.Equal("GlassLaminated", frontGlass.Renderer.sharedMaterial.name);
            Assert.True(frontGlass.Visible);

            // Hard side-window hit shatters and hides the pane and spawns shards.
            host.ApplyImpactUnity(new Vector3(-0.75f, 1.2f, 0f), new Vector3(1f, 0f, 0f), impulse: 16000.0);
            Assert.False(sideGlass.Visible);
            Assert.Single(fx.Shards);
        }

        [Fact]
        public void Bumper_detaches_into_debris_and_expires_after_6_seconds()
        {
            var (host, _, _, bumper, _, _, _, _) = CreateFixture();

            // Tear off the front bumper with two hard hits.
            host.ApplyImpactUnity(new Vector3(0f, 0.45f, 1.85f), new Vector3(0f, 0f, -1f), impulse: 14000.0);
            host.ApplyImpactUnity(new Vector3(0f, 0.45f, 1.85f), new Vector3(0f, 0f, -1f), impulse: 14000.0);

            Assert.True(host.Damage.IsDetached("FrontBumper"));
            Assert.False(bumper.Visible);
            Assert.Equal(1, host.ActiveDebrisCount);
            Assert.Equal(1, host.SpawnedDebrisTotal);

            // Free the fragment after 6 seconds.
            host.StepPhysics(NivaDamage.DebrisTtl + 0.1, speed: 5.0);
            Assert.Equal(0, host.ActiveDebrisCount);
            Assert.Equal(1, host.FreedDebrisTotal);
        }

        [Fact]
        public void Hood_smoke_activates_on_engine_damage_and_bottomed_emits_sparks()
        {
            var (host, _, _, _, _, _, _, fx) = CreateFixture();

            // Two frontal hits cause engine heat >= 0.28 and enable smoke.
            host.ApplyImpactUnity(new Vector3(0f, 0.7f, 1.7f), new Vector3(0f, 0f, -1f), impulse: 14000.0);
            host.ApplyImpactUnity(new Vector3(0f, 0.7f, 1.7f), new Vector3(0f, 0f, -1f), impulse: 14000.0);
            Assert.True(fx.SmokeEmitting);

            // Acceleration pushes smoke backward (Unity -Z).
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
            bumperRen.localBounds = new Bounds(Vector3.zero, bumperRen.bounds.size);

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

            // Damage the DoorL and Tailgate hinges.
            host.ApplyImpactUnity(new Vector3(-0.8f, 0.9f, 0.1f), new Vector3(1f, 0f, 0f), impulse: 16000.0);
            host.ApplyImpactUnity(new Vector3(0f, 1.0f, -1.7f), new Vector3(0f, 0f, 1f), impulse: 16000.0);
            Assert.True(host.Damage.HingeDamage("DoorL") > 0.15);
            Assert.True(host.Damage.HingeDamage("Tailgate") > 0.15);

            // Open the trunk about 30° (above 0.25 rad). The adapter must preserve the open position during rattle.
            tailGo.transform.localEulerAngles = new Vector3(30f, 0f, 0f);
            Quaternion tailRotBefore = tailGo.transform.localRotation;

            host.StepPhysics(0.2, speed: 12.0);
            Assert.NotEqual(Quaternion.identity, doorLGo.transform.localRotation);
            Assert.Equal(tailRotBefore, tailGo.transform.localRotation);

            // Detach the bumper and check OnDebrisSpawned and collider size against Renderer.localBounds.size.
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
