using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using Kvartal.Contracts;

namespace Kvartal.School.Fracture.Tests
{
    /// <summary>
    /// Check Kvartal.School.Fracture integration with Kvartal.Contracts, including ISurface / SurfaceKinds,
    /// CollisionLayers / LayerMasks (GDScript parity), factories from BulletHitInfo / Blast / Fire,
    /// Vec3 conversion and audio routing via ISfxService.
    /// </summary>
    public static class ContractTests
    {
        public static void Run(TestContext t, FractureCatalog c, string[] args)
        {
            Surfaces(t, c);
            Layers(t, args);
            Vectors(t);
            RequestFactories(t, c);
            SoundDispatch(t, c);
        }

        private static void Surfaces(TestContext t, FractureCatalog c)
        {
            var known = new HashSet<string>
            {
                SurfaceKinds.Stone, SurfaceKinds.Concrete, SurfaceKinds.Brick, SurfaceKinds.Wall,
                SurfaceKinds.Wood, SurfaceKinds.Fence, SurfaceKinds.Metal, SurfaceKinds.Car,
                SurfaceKinds.Glass, SurfaceKinds.Flesh, SurfaceKinds.Water,
                SurfaceKinds.Asphalt, SurfaceKinds.Grass, SurfaceKinds.Leaves, SurfaceKinds.Roof,
            };

            foreach (var m in c.Materials.materials)
            {
                ISurface surf = m;
                t.Check(!surf.IsVehicle, m.id + ": MaterialDef is not a vehicle");
                t.Check(surf.SurfaceMeta == m.impact_surface, m.id + ": ISurface.SurfaceMeta matches impact_surface");
                t.Check(known.Contains(m.impact_surface), m.id + ": impact_surface is a known SurfaceKinds constant (" + m.impact_surface + ")");
                t.Check(SurfaceKinds.ForImpact(m) == m.impact_surface, m.id + ": SurfaceKinds.ForImpact matches impact_surface");
            }

            t.Check(SurfaceKinds.ForImpact(c.Material("brick_exterior")) == SurfaceKinds.Stone, "contracts: brick_exterior -> SurfaceKinds.Stone");
            t.Check(SurfaceKinds.ForImpact(c.Material("glass_window")) == SurfaceKinds.Glass, "contracts: glass_window -> SurfaceKinds.Glass");
            t.Check(SurfaceKinds.ForImpact(c.Material("wood_furniture")) == SurfaceKinds.Wood, "contracts: wood_furniture -> SurfaceKinds.Wood");

            // FractureCatalog.Validate() rejects unknown impact_surface
            var probe = c.Material("brick_exterior");
            string saved = probe.impact_surface;
            try
            {
                probe.impact_surface = "unobtainium_surface";
                var errs = c.Validate();
                t.Check(errs.Exists(e => e.Contains("unknown impact_surface")), "contracts: Validate() rejects unknown impact_surface");
            }
            finally
            {
                probe.impact_surface = saved;
            }
        }

        private static void Layers(TestContext t, string[] args)
        {
            t.Check(FractureLayers.WallCollisionLayer == 1 && FractureLayers.WallCollisionMask == 0, "contracts: wall collision layer=1, mask=0");
            t.Check(FractureLayers.GlassCollisionLayer == 1 && FractureLayers.GlassCollisionMask == 0, "contracts: glass collision layer=1, mask=0");
            t.Check(FractureLayers.CellDebrisCollisionLayer == 16 && FractureLayers.CellDebrisCollisionMask == 17, "contracts: cell debris layer=16 (Debris), mask=17 (World|Debris)");
            t.Check(FractureLayers.BarricadeCollisionLayer == 1 && FractureLayers.BarricadeCollisionMask == 5, "contracts: barricade layer=1 (World), mask=5 (World|Vehicle)");
            t.Check(FractureLayers.BoardDebrisCollisionLayer == 1 && FractureLayers.BoardDebrisCollisionMask == 1, "contracts: board debris layer=1 (World), mask=1 (WorldOnly)");

            string root = Loader.RepoRoot(args);
            if (root != null)
            {
                string school = File.ReadAllText(Path.Combine(root, "tests", "reference", "scripts", "school", "school.gd.txt"));
                string dwall = File.ReadAllText(Path.Combine(root, "tests", "reference", "scripts", "school", "dwall.gd.txt"));
                string bd = File.ReadAllText(Path.Combine(root, "tests", "reference", "scripts", "school", "barricade_desk.gd.txt"));

                t.Check(Regex.IsMatch(dwall, @"body\.collision_layer = 1\s*\r?\n\s*body\.collision_mask = 0"), "gdscript parity: dwall.gd static layer=1 mask=0");
                t.Check(Regex.IsMatch(school, @"g\.collision_layer = 1; g\.collision_mask = 0"), "gdscript parity: school.gd glass layer=1 mask=0");
                t.Check(Regex.IsMatch(school, @"rb\.collision_layer = 1 << 4; rb\.collision_mask = 1 \| \(1 << 4\)"), "gdscript parity: school.gd debris layer=16 mask=17");
                t.Check(Regex.IsMatch(bd, @"d\.collision_layer = 1\s*\r?\n\s*d\.collision_mask = 1 \| 4"), "gdscript parity: barricade_desk.gd layer=1 mask=5");
                t.Check(Regex.IsMatch(bd, @"rb\.collision_layer = 1; rb\.collision_mask = 1"), "gdscript parity: barricade_desk.gd boards layer=1 mask=1");
            }
        }

        private static void Vectors(TestContext t)
        {
            var v = new Vector3(1.5f, -2.25f, 3.75f);
            Vec3 c = DataFractureProvider.ToContract(v);
            Vector3 back = DataFractureProvider.FromContract(c);
            t.Check(c.X == v.X && c.Y == v.Y && c.Z == v.Z, "contracts: ToContract preserves components");
            t.Check(back == v, "contracts: FromContract round-trips");
        }

        private static void RequestFactories(TestContext t, FractureCatalog c)
        {
            var prov = new DataFractureProvider(c, DataFractureProvider.ParityProfile);

            // 1. BulletHitInfo → FractureRequest (partition damage from rifle table = 0.12 × 2 = 0.24).
            var wallHit = new BulletHitInfo
            {
                Position = new Vec3(2f, 1.5f, 3.1f),
                Normal = new Vec3(0f, 0f, 1f),
                Velocity = new Vec3(0f, 0f, -400f),
                Damage = 35.0,
                Source = "rifle",
            };
            var wallReq = FractureRequest.FromBulletHit("partition", wallHit, 0.2, new Vec3(2f, 1.5f, 3f), new Vec3(0.5f, 0.5f, 0.3f), seed: 7);
            t.Check(wallReq.Cause == FractureCause.Bullet && double.IsNaN(wallReq.Damage), "factory: wall bullet uses table damage");
            t.Check(wallReq.HitPointContract.Equals(wallHit.Position), "factory: wall hit point preserved");
            t.Near(wallReq.DirectionContract.Z, -1.0, 1e-5, "factory: wall bullet direction normalized from velocity");

            var wallRes = prov.Apply(wallReq);
            t.Check(wallRes.Destroyed && wallRes.Pieces.Count == 1, "factory: wall cell destroyed on final hit");
            var cell = wallRes.Pieces[0];
            t.Check(cell.CollisionLayer == FractureLayers.CellDebrisCollisionLayer && cell.CollisionMask == FractureLayers.CellDebrisCollisionMask, "factory: cell debris carries contract layers");
            t.Check(cell.CenterContract.Equals(new Vec3(2f, 1.5f, 3f)), "factory: cell debris CenterContract matches");
            t.Check(cell.VelocityContract.Z < 0f, "factory: cell debris flies along bullet velocity");

            // 2. BulletHitInfo → FractureRequest (explicit barricade damage from info.Damage).
            var deskHit = new BulletHitInfo
            {
                Position = new Vec3(5f, 0.8f, 5f),
                Velocity = new Vec3(0f, 0f, 300f),
                Damage = 30.0,
                Source = "rifle",
            };
            var deskReq = FractureRequest.FromBulletHit("wood_furniture", deskHit, 0.05, new Vec3(5f, 0f, 5f), new Vec3(1.2f, 0.75f, 0.6f), itemId: "barricade_desk", useHitDamage: true, seed: 4);
            var deskRes = prov.Apply(deskReq);
            t.Check(deskRes.Destroyed && deskRes.Pieces.Count == 6, "factory: barricade breaks into 6 boards");
            t.Near(deskRes.ImpulseContract.Z, 30.0 * 0.12, 1e-5, "factory: barricade ImpulseContract matches");
            foreach (var b in deskRes.Pieces)
                t.Check(b.CollisionLayer == FractureLayers.BoardDebrisCollisionLayer && b.CollisionMask == FractureLayers.BoardDebrisCollisionMask, "factory: board debris carries contract layers");

            // 3. Blast -> FractureRequest
            var blastReq = FractureRequest.FromBlast("partition", new Vec3(0f, 0f, 0f), 4.0, 5.0, 1.0, new Vec3(3f, 0f, 0f), new Vec3(0.5f, 0.5f, 0.3f), seed: 11);
            t.Near(blastReq.Distance, 3.0, 1e-5, "factory: blast computes Euclidean distance");
            t.Near(blastReq.DirectionContract.X, 1.0, 1e-5, "factory: blast direction points away from blast center");
            var blastRes = prov.Apply(blastReq);
            t.Check(blastRes.Destroyed && blastRes.Pieces.Count == 1 && blastRes.Pieces[0].VelocityContract.X > 0f, "factory: blast destroys cell and throws away");

            // 4. Fire -> FractureRequest
            var fireReq = FractureRequest.FromFire("brick_exterior", 1.0, 1.0, new Vec3(1f, 1f, 1f), new Vec3(0.5f, 0.5f, 0.3f));
            var fireRes = prov.Apply(fireReq);
            t.Near(fireRes.Hp, 0.77, 1e-9, "factory: fire dose 1 on brick_exterior leaves 0.77 hp");
        }

        private static void SoundDispatch(TestContext t, FractureCatalog c)
        {
            var sfx = new RecordingSfx();
            var staged = new DataFractureProvider(c, DataFractureProvider.StagedProfile);
            var hitPos = new Vec3(4f, 2f, 1f);
            var req = FractureRequest.FromBlast("glass_window", new Vec3(4f, 2f, 0f), 3.0, 5.0, 1.0, hitPos, new Vec3(1.2f, 1.4f, 0.05f));
            var res = staged.Apply(req);

            int played = res.DispatchSounds(sfx);
            t.Check(played == 1 && sfx.Calls.Count == 1, "sfx: glass_parity blast dispatches 1 shatter sound (Boo decision)");
            t.Check(sfx.Calls[0].Clip == "glass", "sfx: glass shatter sound played");
            t.Check(sfx.Calls[0].Pos.Equals(hitPos) && Math.Abs(sfx.Calls[0].Db - (-4f)) < 1e-5f, "sfx: glass shatter played at HitPoint with -4 dB");

            // Services.Sfx fallback
            sfx.Calls.Clear();
            try
            {
                Services.Install((ISfxService)sfx);
                var parity = new DataFractureProvider(c);
                var deskReq = FractureRequest.FromBulletHit(
                    "wood_furniture",
                    new BulletHitInfo { Position = hitPos, Velocity = new Vec3(0f, 0f, 100f), Damage = 30.0, Source = "rifle" },
                    0.05, hitPos, new Vec3(1f, 1f, 1f), itemId: "barricade_desk", useHitDamage: true, seed: 2);
                var deskRes = parity.Apply(deskReq);
                int playedGlobal = deskRes.DispatchSounds();
                t.Check(playedGlobal == 2 && sfx.Calls.Count == 2, "sfx: Services.Sfx dispatches barricade break + hit sounds");
                t.Check(sfx.Calls[0].Clip == "stone" && Math.Abs(sfx.Calls[0].Db - (-2f)) < 1e-5f, "sfx: barricade break sound stone at -2 dB");
                t.Check(sfx.Calls[1].Clip == "fence" && Math.Abs(sfx.Calls[1].Db - (-10f)) < 1e-5f, "sfx: barricade hit sound fence at -10 dB");
            }
            finally
            {
                Services.Reset();
            }

            // Null safety
            t.Check(res.DispatchSounds(null) == 0, "sfx: null ISfxService safely returns 0");
        }

        private sealed class RecordingSfx : ISfxService
        {
            public readonly List<(string Clip, Vec3 Pos, float Db)> Calls = new List<(string, Vec3, float)>();
            public bool HasClip(string clip) => true;
            public int VoiceCount => 0;
            public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false) => null;
            public ISoundHandle PlayAt(string clip, Vec3 position, float volumeDb = 0f) { Calls.Add((clip, position, volumeDb)); return null; }
            public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => null;
            public ISoundHandle Voice(string clip) => null;
            public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, Vec3 offset = default) => null;
            public void HitConfirm(string kind = "hit") { }
            public void Hurt(float amount = 10f) { }
            public void Shot(Vec3 position, string kind = "rifle", float volumeDb = 0f) { }
            public void Explosion(Vec3 position, float power = 1f) { }
            public void Concussion(float strength) { }
            public void Impact(Vec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f) { }
            public void Whiz(Vec3 position) { }
            public void EchoTail(Vec3 source, float volumeDb, float pitch, string tailName = "far") { }
            public ISoundHandle ScreamAt(Vec3 position, float volumeDb = 0f) => null;
            public void CrowdPanic(Vec3 center, float radius = 12f, float seconds = 20f) { }
            public object Vehicle(IPositionSource body, string kind = "car") => null;
            public object Heli(IPositionSource body, string kind = "police") => null;
            public void SetRain(float k) { }
            public void SetWind(float k) { }
            public void ResetScene() { }
            public void Calm() { }
        }
    }
}
