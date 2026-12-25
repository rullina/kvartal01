using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Niva.Tests
{
    public static class ContractTests
    {
        public static void Run(TestContext t)
        {
            // 1. Round-trip conversion between System.Numerics.Vector3 and Kvartal.Contracts.Vec3.
            var orig = new Vector3(-1.25f, 0.78f, -1.9f);
            Vec3 c = G.ToContract(orig);
            Vector3 back = G.FromContract(c);
            t.Check(orig == back, "G.ToContract/FromContract round-trip");

            // 2. NivaDamage implements ISurface and uses Kvartal.Contracts layer and surface constants.
            t.Check(typeof(ISurface).IsAssignableFrom(typeof(NivaDamage)), "NivaDamage implements ISurface");
            t.Check(NivaDamage.BodyCollisionLayer == CollisionLayers.Vehicle, "NivaDamage.BodyCollisionLayer == CollisionLayers.Vehicle");
            t.Check(NivaDamage.DebrisCollisionMask == LayerMasks.WorldOnly, "NivaDamage.DebrisCollisionMask == LayerMasks.WorldOnly");
            t.Check(NivaDamage.SurfaceForPart("WindowFront") == SurfaceKinds.Glass, "SurfaceForPart(WindowFront) == glass");
            t.Check(NivaDamage.SurfaceForPart("HeadlampLensL") == SurfaceKinds.Glass, "SurfaceForPart(HeadlampLensL) == glass");
            t.Check(NivaDamage.SurfaceForPart("ShellFrame") == SurfaceKinds.Car, "SurfaceForPart(ShellFrame) == car");
            t.Check(NivaDamage.SurfaceForPart("FrontBumper") == SurfaceKinds.Car, "SurfaceForPart(FrontBumper) == car");

            // 3. ApplyImpact(Vec3, Vec3, ...) matches ApplyImpact(Vector3, Vector3, ...).
            var hostA = new FakeHost();
            var hostB = new FakeHost();
            var dmgA = BuildDamage(hostA);
            var dmgB = BuildDamage(hostB);
            ISurface surf = dmgA;
            t.Check(surf.IsVehicle, "NivaDamage.IsVehicle == true");
            t.Check(surf.SurfaceMeta == SurfaceKinds.Car, "NivaDamage.SurfaceMeta == car");
            t.Check(SurfaceKinds.ForImpact(surf) == SurfaceKinds.Car, "SurfaceKinds.ForImpact(NivaDamage) == car");

            var hitPt = new Vector3(0f, 0.6f, -1.7f);
            var hitN = new Vector3(0f, 0f, 1f);
            ImpactResult resA = dmgA.ApplyImpact(hitPt, hitN, 11000.0, 2.0);
            ImpactResult resB = dmgB.ApplyImpact(G.ToContract(hitPt), G.ToContract(hitN), 11000.0, 2.0);

            t.Near(resB.TotalDamage, resA.TotalDamage, 1e-12, "ApplyImpact(Vec3) TotalDamage parity");
            t.Near(resB.MaxDent, resA.MaxDent, 1e-12, "ApplyImpact(Vec3) MaxDent parity");
            t.Check(resB.DeformedMeshes == resA.DeformedMeshes && resB.DeformedMeshes == 1, "ApplyImpact(Vec3) DeformedMeshes parity");
            t.Check(resB.GlassChanges == resA.GlassChanges, "ApplyImpact(Vec3) GlassChanges parity");
            t.Check(resB.Detached.Count == resA.Detached.Count, "ApplyImpact(Vec3) Detached count parity");
            t.Check(dmgB.ImpactCount == dmgA.ImpactCount && dmgB.ImpactCount == 1, "ApplyImpact(Vec3) ImpactCount parity");

            // 4. Check NivaEffects.OnImpact(Vec3, Vec3, ...), OnBottomed(Vec3, ...) and SmokeDirectionContract parity.
            var sparksA = new FakeSparks();
            var sparksB = new FakeSparks();
            var fxA = new NivaEffects(hostA, sparksA);
            var fxB = new NivaEffects(hostB, sparksB);
            fxA.Setup();
            fxB.Setup();

            NivaEffects.ImpactInfo fxResA = fxA.OnImpact(hitPt, hitN, 12000.0, 1.8);
            NivaEffects.ImpactInfo fxResB = fxB.OnImpact(G.ToContract(hitPt), G.ToContract(hitN), 12000.0, 1.8);
            t.Near(fxResB.EngineDamage, fxResA.EngineDamage, 1e-12, "NivaEffects.OnImpact(Vec3) EngineDamage parity");
            t.Check(fxResB.Sparks == fxResA.Sparks && fxResB.Sparks, "NivaEffects.OnImpact(Vec3) Sparks parity");
            t.Check(sparksB.Calls == sparksA.Calls && sparksB.Calls == 1, "NivaEffects.OnImpact(Vec3) SparkSink calls");

            fxA.OnBottomed(new Vector3(0f, 0.2f, 0f), 2.5);
            fxB.OnBottomed(new Vec3(0f, 0.2f, 0f), 2.5);
            t.Check(fxB.SparkBursts == fxA.SparkBursts && fxB.SparkBursts == 2, "NivaEffects.OnBottomed(Vec3) SparkBursts parity");

            fxA.Update(0.1, 10.0);
            fxB.Update(0.1, 10.0);
            t.Check(G.FromContract(fxB.SmokeDirectionContract) == fxA.SmokeDirection, "NivaEffects.SmokeDirectionContract parity");

            // 5. GlassStateChanged passes the local point as Kvartal.Contracts.Vec3.
            var glassHost = new FakeHost();
            var glassRig = new NivaRig();
            glassRig.Panels.Add(BuildPanel());
            glassRig.Glass["WindowFront"] = new FakeGlass(new Vector3(0f, 1.25f, -0.7f));
            var glassDmg = new NivaDamage(glassHost);
            glassDmg.Setup(glassRig);
            Vec3? glassEventPos = null;
            glassDmg.GlassStateChanged += (name, prev, next, pos) => glassEventPos = pos;
            glassDmg.ApplyImpact(new Vec3(0f, 1.25f, -0.7f), new Vec3(0f, 0f, 1f), 14000.0, 0.0);
            t.Check(glassEventPos.HasValue && glassEventPos.Value.Equals(new Vec3(0f, 1.25f, -0.7f)), "GlassStateChanged emits Contracts.Vec3");
        }

        static PanelSetup BuildPanel()
        {
            var panel = new FakePanel();
            var rest = new[]
            {
                new Vector3(-0.3f, 0.6f, -1.6f),
                new Vector3(0.0f, 0.6f, -1.65f),
                new Vector3(0.3f, 0.6f, -1.6f),
            };
            var attrs = new byte[rest.Length * 4];
            for (int i = 0; i < attrs.Length; i++) attrs[i] = 255;
            var surface = PanelSurface.Build("ShellFrame", 0, "niva_bodyshell", rest, attrs, 4, 0, Xf.Identity);
            return new PanelSetup
            {
                Name = "ShellFrame",
                Part = panel,
                Bounds = new Aabb(new Vector3(-0.8f, 0.0f, -2.0f), new Vector3(1.6f, 1.5f, 4.0f)),
                Surfaces = new List<PanelSurface> { surface },
            };
        }

        sealed class FakeGlass : IGlassPart
        {
            public FakeGlass(Vector3 center) { GlobalCenter = center; }
            public Xf GlobalTransform => Xf.Identity;
            public bool Visible { get; set; } = true;
            public Vector3 GlobalCenter { get; }
            public void SetLook(GlassLook look) { }
        }

        static NivaDamage BuildDamage(FakeHost host)
        {
            var panel = new FakePanel();
            var rest = new[]
            {
                new Vector3(-0.3f, 0.6f, -1.6f),
                new Vector3(0.0f, 0.6f, -1.65f),
                new Vector3(0.3f, 0.6f, -1.6f),
            };
            var attrs = new byte[rest.Length * 4];
            for (int i = 0; i < attrs.Length; i++) attrs[i] = 255;
            var surface = PanelSurface.Build("ShellFrame", 0, "niva_bodyshell", rest, attrs, 4, 0, Xf.Identity);
            var rig = new NivaRig();
            rig.Panels.Add(new PanelSetup
            {
                Name = "ShellFrame",
                Part = panel,
                Bounds = new Aabb(new Vector3(-0.8f, 0.0f, -2.0f), new Vector3(1.6f, 1.5f, 4.0f)),
                Surfaces = new List<PanelSurface> { surface },
            });
            var dmg = new NivaDamage(host);
            dmg.Setup(rig);
            return dmg;
        }

        sealed class FakeHost : INivaHost
        {
            public double Mass => 1285.0;
            public Xf ShellGlobal => Xf.Identity;
            public object SpawnDebris(string part, Xf world, Vector3 normal, double severity, double mass) => new object();
            public void FreeDebris(object handle) { }
            public void SpawnGlassShards(Vector3 world) { }
        }

        sealed class FakePanel : IPanelPart
        {
            public Xf GlobalTransform => Xf.Identity;
            public bool Visible { get; set; } = true;
            public void Upload(PanelSurface surface) { }
        }

        sealed class FakeSparks : ISparkSink
        {
            public int Calls;
            public void SpawnSparks(Vector3 world, Vector3 normal, double intensity) => Calls++;
        }
    }
}
