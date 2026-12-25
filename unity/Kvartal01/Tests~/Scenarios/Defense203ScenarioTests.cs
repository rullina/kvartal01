using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kvartal.Actors.Bodies;
using Kvartal.Cloth;
using Kvartal.Contracts;
using Kvartal.Doors;
using Kvartal.Fx;
using Kvartal.School.Destruction;
using Kvartal.School.Fire;
using Kvartal.School.Fracture;
using Kvartal.Story.Yarik;
using ContractVec3 = Kvartal.Contracts.Vec3;
using DestructionBasis3 = Kvartal.School.Destruction.Basis3;
using DestructionRandom = Kvartal.School.Destruction.IRandom;
using DoorsBasis3 = Kvartal.Doors.Basis3;
using DoorsHost = Kvartal.Doors.IDoorHost;
using DoorsRandom = Kvartal.Doors.IRandom;
using YarikLidShield = Kvartal.Story.Yarik.LidShield;

namespace Kvartal.Scenarios.Tests
{
    /// <summary>
    /// Scenario #2. Defend room 203 / School (build-32, scripts/school/defense.gd, barricade_desk.gd, door_leaf.gd, glass.gd, fire/*).
    /// Test School/Destruction + School/Fracture + School/Fire + Cloth + Doors + Fx + Actors/Bodies + Yarik/LidShield end to end
    /// through shared Kvartal.Contracts interfaces.
    /// </summary>
    internal static class Defense203ScenarioTests
    {
        internal static void RunAll()
        {
            BarricadeDesk_Glass_Door_And_LidShield_Contracts();
            FractureCatalog_And_Provider_With_SfxDispatch();
            Room203_Explosion_FireSim_Curtain_And_BodyManager();
            SchoolGdScript_Constants_AutoParity();
        }

        private static BulletHitInfo MakeHit(ContractVec3 pos, ContractVec3 normal, ContractVec3 vel, double dmg, string source)
            => new BulletHitInfo
            {
                Position = pos,
                Normal = normal,
                Velocity = vel,
                Damage = dmg,
                Source = source
            };

        private static void BarricadeDesk_Glass_Door_And_LidShield_Contracts()
        {
            Services.Reset();
            var sfx = new DefenseSfxRecorder();
            Services.Install((ISfxService)sfx);

            try
            {
                // 1. BarricadeDesk constants from scripts/school/barricade_desk.gd (build-32)
                Program.Near(BarricadeDesk.MaxHp, 330.0, 1e-5, "BarricadeDesk.MaxHp == 330");
                Program.Near(BarricadeDesk.Mass, 16.0, 1e-5, "BarricadeDesk.Mass == 16");
                Program.Near(BarricadeDesk.CoverRadius, 0.65, 1e-5, "BarricadeDesk.CoverRadius == 0.65");

                var desk = new BarricadeDesk(new ContractVec3(1.5f, 3.6f, 6.2f), new FixedDestructionRandom());
                ISurface deskSurface = desk;
                ICover deskCover = desk;
                IBulletTarget deskTarget = desk;
                Program.Check(deskSurface.SurfaceMeta == SurfaceKinds.Wood, "BarricadeDesk surface is Wood");
                Program.Check(!deskSurface.IsVehicle, "BarricadeDesk is not a vehicle");
                Program.Check(deskCover.IsValid && desk.IsCover, "Intact BarricadeDesk provides valid ICover");
                Program.Near(deskCover.Radius, 0.65, 1e-5, "ICover.Radius == 0.65");

                // After 10 hits at 30 damage, the desk stands at 30 HP. Hit 11 breaks it.
                var rifleHit = MakeHit(
                    new ContractVec3(1.5f, 4.1f, 6.2f),
                    new ContractVec3(0f, 0f, 1f),
                    new ContractVec3(0f, 0f, -450f),
                    30.0, "police");
                for (int i = 0; i < 10; i++)
                    Program.Check(deskTarget.BulletHit(rifleHit), $"BarricadeDesk hit #{i + 1} accepted");
                Program.Check(!desk.Broken && deskCover.IsValid, "BarricadeDesk still intact at 30 HP");
                Program.Check(deskTarget.BulletHit(rifleHit), "11th hit accepted");
                Program.Check(desk.Broken && !deskCover.IsValid, "BarricadeDesk broken at 0 HP and ICover.IsValid == false");

                // 2. GlassPane in room 203 breaks on first hit.
                var pane = new GlassPane
                {
                    Position = new ContractVec3(-1.4f, 4.8f, 11.4f),
                    FloorY = 3.6f,
                    Inward = new ContractVec3(0f, 0f, -1f),
                    Basis = DestructionBasis3.Identity
                };
                int shatteredCount = 0;
                pane.Shattered += _ => shatteredCount++;
                Program.Check(((ISurface)pane).SurfaceMeta == SurfaceKinds.Glass, "GlassPane surface is Glass");
                Program.Check(((IBulletTarget)pane).BulletHit(rifleHit), "GlassPane accepts first bullet");
                Program.Check(pane.Broken && shatteredCount == 1, "GlassPane shatters on first hit");
                Program.Check(pane.Shatter(rifleHit.Velocity) == null && shatteredCount == 1, "Broken GlassPane does not shatter twice");

                // 3. DoorLeaf constants from scripts/school/door_leaf.gd (build-32)
                Program.Near(DoorLeaf.OpenAngle, 105.0 * Math.PI / 180.0, 1e-6, "DoorLeaf.OpenAngle == 105 deg");
                Program.Check(DoorLeaf.SolidLayer == CollisionLayers.Bit(CollisionLayers.World), "DoorLeaf.SolidLayer == World");
                Program.Check(DoorLeaf.GhostLayer == CollisionLayers.Bit(CollisionLayers.DoorGhost), "DoorLeaf.GhostLayer == DoorGhost");

                var door = DoorLeaf.Make(new ContractVec3(1.5f, 3.6f, 5.0f), DoorsBasis3.Identity, 1.0, 2.15);
                var doorHost = new FakeDoorHost();
                Program.Check(((ISurface)door).SurfaceMeta == SurfaceKinds.Wood, "DoorLeaf surface is Wood");
                Program.Check(!door.IsOpen && door.CollisionLayer == DoorLeaf.SolidLayer, "Door starts closed on SolidLayer");

                Program.Check(door.OpenFor(new ContractVec3(1.5f, 3.6f, 6.2f), doorHost), "Door opens for defender");
                for (int i = 0; i < 20; i++)
                    door.PhysicsStep(0.05, Array.Empty<ContractVec3>(), doorHost);
                Program.Check(door.IsOpen && door.CollisionLayer == DoorLeaf.GhostLayer, "Opened door switches to GhostLayer");
                Program.Near(SmokeOpening.LeafAperture(door.Angle, door.Knocked), 1.0, 1e-5, "Wide-open door gives aperture 1.0 for SmokeFlow");

                // Shoot the door off with a burst (160 HP, 6 hits at 30).
                KnockResult knock = default;
                for (int i = 0; i < 6; i++)
                    door.BulletHit(rifleHit, doorHost, new FixedDoorsRandom(), out knock);
                Program.Check(door.Knocked, "DoorLeaf knocked out after >= 160 damage");
                Program.Check(knock.LinearVelocity.LengthSquared > 0f, "Knocked door receives non-zero fly velocity");
                Program.Near(SmokeOpening.LeafAperture(0.0, door.Knocked), 1.0, 1e-5, "Knocked door gives full smoke aperture");

                // 4. LidShield protects Yarik with a metal lid (IBulletTarget + ISurface + ISfxService).
                var pivot = new FakeLidPivot();
                var shield = new YarikLidShield(pivot, Services.Sfx, new ContractVec3(0.24f, 4.4f, 8.1f));
                Program.Check(((ISurface)shield).SurfaceMeta == SurfaceKinds.Metal, "LidShield surface is Metal");
                Program.Check(!((IBulletTarget)shield).BulletHit(rifleHit), "LidShield returns false so Ballistics draws sparks/decals");
                Program.Check(shield.Hits == 1 && shield.Kick > 0f, "LidShield increments Hits and applies Kick");
                shield.Tick(0.05f, 50.0);
                Program.Check(sfx.PlayedAt.Contains(SurfaceKinds.Metal), "LidShield dispatches PlayAt(Metal, -8 dB) to ISfxService");
            }
            finally
            {
                Services.Reset();
            }
        }

        private static void FractureCatalog_And_Provider_With_SfxDispatch()
        {
            Services.Reset();
            var sfx = new DefenseSfxRecorder();
            Services.Install((ISfxService)sfx);

            try
            {
                string dataDir = FindRepoDir("unity/Kvartal01/Assets/Kvartal/School/Fracture/Data");
                Program.Check(Directory.Exists(dataDir), "Found School/Fracture/Data directory");

                var jsonOpts = new JsonSerializerOptions { IncludeFields = true };
                var materials = JsonSerializer.Deserialize<MaterialsFile>(File.ReadAllText(Path.Combine(dataDir, "materials.json")), jsonOpts);
                var glass = JsonSerializer.Deserialize<GlassFile>(File.ReadAllText(Path.Combine(dataDir, "glass.json")), jsonOpts);
                var furniture = JsonSerializer.Deserialize<FurnitureFile>(File.ReadAllText(Path.Combine(dataDir, "furniture.json")), jsonOpts);
                var catalog = new FractureCatalog(materials, glass, furniture);
                var errors = catalog.Validate();
                Program.Check(errors.Count == 0, $"FractureCatalog.Validate() clean (errors={errors.Count})");

                // Check destruction layers via Kvartal.Contracts.
                Program.Check(FractureLayers.WallCollisionLayer == CollisionLayers.Bit(CollisionLayers.World), "Wall layer == World");
                Program.Check(FractureLayers.CellDebrisCollisionLayer == CollisionLayers.Bit(CollisionLayers.Debris), "Cell debris layer == Debris");
                Program.Check(FractureLayers.BarricadeCollisionMask == LayerMasks.WorldAndVehicle, "Barricade mask == WorldAndVehicle");

                var provider = new DataFractureProvider(catalog);

                // Bullet hits the brick wall of room 203.
                var hit = MakeHit(
                    new ContractVec3(-1.4f, 4.8f, 9.8f),
                    new ContractVec3(0f, 0f, -1f),
                    new ContractVec3(0f, 0f, 450f),
                    25.0, "rifle");
                var bulletReq = FractureRequest.FromBulletHit(
                    "brick_exterior",
                    hit,
                    hp: 1.0,
                    targetPosition: new ContractVec3(-1.4f, 4.8f, 9.8f),
                    targetSize: new ContractVec3(0.6f, 0.6f, 0.3f));
                var bulletRes = provider.Apply(bulletReq);
                Program.Check(bulletRes != null, "DataFractureProvider.Apply returned result for brick bullet hit");
                bulletRes.DispatchSounds(Services.Sfx);

                // Grenade/RPG blast near a wooden target in 203.
                var blastReq = FractureRequest.FromBlast(
                    "wood_furniture",
                    blastPosition: new ContractVec3(1.5f, 3.8f, 5.5f),
                    power: 2.0,
                    radius: 4.5,
                    hp: 1.0,
                    targetPosition: new ContractVec3(1.5f, 3.8f, 6.2f),
                    targetSize: new ContractVec3(1.22f, 0.74f, 0.52f));
                var blastRes = provider.Apply(blastReq);
                Program.Check(blastRes != null && blastRes.Destroyed, "Blast breaks wood target in room 203");
                blastRes.DispatchSounds(Services.Sfx);
                Program.Check(sfx.PlayedAt.Count > 0 || sfx.Impacts.Count > 0, "FractureResult.DispatchSounds routed sounds to ISfxService");
            }
            finally
            {
                Services.Reset();
            }
        }

        private static void Room203_Explosion_FireSim_Curtain_And_BodyManager()
        {
            Services.Reset();
            var sfx = new DefenseSfxRecorder();
            Services.Install((ISfxService)sfx);

            try
            {
                // 1. Load room 203 curtain profile (Cloth/Data/curtain-203.json).
                string curtainPath = Path.Combine(FindRepoDir("unity/Kvartal01/Assets/Kvartal/Cloth/Data"), "curtain-203.json");
                Program.Check(File.Exists(curtainPath), "Found curtain-203.json");
                var curtain = JsonSerializer.Deserialize<CurtainProfile>(
                    File.ReadAllText(curtainPath),
                    new JsonSerializerOptions { IncludeFields = true });
                Program.Check(curtain != null && curtain.Validate().Count == 0, "curtain-203.json valid");
                IPositionSource curtainPos = curtain;
                Program.Near(curtainPos.Position.X, curtain.PanelCenterContract.X, 1e-5, "CurtainProfile implements IPositionSource");

                var emitOrigin = CurtainTearSpec.EmitOrigin(curtain.WindowCenterContract, new ContractVec3(0f, 0f, 1f));
                Program.Check(float.IsFinite(emitOrigin.X) && float.IsFinite(emitOrigin.Z),
                    "CurtainTearSpec.EmitOrigin produces finite coordinates");
                Program.Near(CurtainTearSpec.TearTweenSeconds, 0.45, 1e-5, "CurtainTearSpec.TearTweenSeconds == 0.45");

                // 2. Blast (Fx), fire and smoke in room 203 (School/Fire IBlastable + DoorLeaf aperture)
                Program.Near(ExplosionSpec.BlastRadiusBase, 14.5, 1e-6, "ExplosionSpec.BlastRadiusBase == 14.5");
                var door = DoorLeaf.Make(new ContractVec3(1.5f, 3.6f, 5.0f), DoorsBasis3.Identity, 1.0, 2.15);
                var rooms = new[]
                {
                    new FireRoom { Name = "203", Rect = new Rect2(-4f, 4f, 6f, 6f), Y0 = 3.6, Y1 = 6.2, Floor = 2 },
                    new FireRoom { Name = "corridor", Rect = new Rect2(-4f, 1f, 6f, 3f), Y0 = 3.6, Y1 = 6.2, Floor = 2 }
                };
                var openings = new[]
                {
                    new SmokeOpening
                    {
                        A = "203",
                        B = "corridor",
                        Top = 5.85,
                        Height = 2.15,
                        Width = 1.0,
                        Aperture = () => SmokeOpening.LeafAperture(door.Angle, door.Knocked)
                    }
                };
                var fireSim = new FireSim(rooms, openings);
                var deskCell = fireSim.AddCell(new Vector3(1.5f, 3.8f, 6.2f), FireKind.Wood, "203");
                for (int k = 1; k <= 6; k++)
                    fireSim.AddCell(new Vector3(1.5f + (k % 3) * 0.4f, 3.8f, 6.0f + (k / 3) * 0.4f), FireKind.Wood, "203");
                fireSim.BreakWindow("203", new Vector3(0f, 0f, 1f));
                Program.Check(fireSim.Drafts.ContainsKey("203"), "Breaking window registers draft in room 203");

                IBlastable blastableFire = fireSim;
                var blastPos = new ContractVec3(1.5f, 3.8f, 6.0f);
                blastableFire.ApplyBlast(blastPos, 1.5);
                Services.Sfx.Explosion(blastPos, 1.5f);
                Program.Check(sfx.Explosions == 1, "Explosion routed through ISfxService");
                // Knock the door off to set SmokeOpening aperture to 1.0 and simulate smoke flowing into the corridor for several seconds.
                door.Knocked = true;
                for (int i = 0; i < 80; i++) fireSim.Advance(0.2);
                Program.Check(deskCell.Heat > 0.0 || fireSim.Grid.Burning.Contains(deskCell), "IBlastable.ApplyBlast + FireSim.Advance heated or ignited wood cell in room 203");
                Program.Check(fireSim.Smoke.Density("203") > 0.0, "Smoke builds up in burning room 203");
                Program.Check(fireSim.Smoke.Density("corridor") > 0.0, "Smoke flows into corridor through knocked DoorLeaf aperture");

                // 3. BodyManager (IBodyBone bones and wake on Blast) and Gore
                Program.Check(BodyManager.Layer == CollisionLayers.Bit(CollisionLayers.Debris), "BodyManager layer == Debris");
                Program.Check(BodyManager.WorldMask == LayerMasks.WorldAndVehicle, "BodyManager mask == WorldAndVehicle");
                Program.Check(Gore.SurfaceKind == SurfaceKinds.Flesh && Gore.WoundMax == 160 && Gore.PoolMax == 40,
                    "Gore contract constants match build-32");

                var bodies = new BodyManager(new FakeBodyWorld(), new BodySettings());
                var soldier = new FakeRagdollActor(new Vector3(1.5f, 3.6f, 5.2f));
                bodies.Track(soldier);
                Program.Check(bodies.Stats().active == 1, "BodyManager tracks fallen assault unit with bones");

                // Freeze after the bones settle, then wake the body with another blast.
                for (int i = 0; i < 15; i++) { bodies.Tick(0.2); bodies.OnSkeletonUpdated(soldier, new object()); }
                Program.Check(bodies.IsFrozen(soldier), "Calm ragdoll freezes after MinAge + CalmTime");
                bodies.Blast(new ContractVec3(1.5f, 3.6f, 5.5f), radius: 6.0, strength: 25.0);
                Program.Check(!bodies.IsFrozen(soldier) && bodies.Stats().woke >= 1, "BodyManager.Blast wakes frozen ragdoll");
            }
            finally
            {
                Services.Reset();
            }
        }


        private static void SchoolGdScript_Constants_AutoParity()
        {
            // Address Step 21 review by automatically parsing constants from build-32 reference .gd files.
            string schoolDir = FindRepoDir("tests/reference/scripts/school");
            string deskSrc = File.ReadAllText(Path.Combine(schoolDir, "barricade_desk.gd.txt"));
            string doorSrc = File.ReadAllText(Path.Combine(schoolDir, "door_leaf.gd.txt"));

            double ParseNum(string src, string pattern, string label)
            {
                var m = Regex.Match(src, pattern);
                Program.Check(m.Success, $"Parsed {label} from GDScript");
                return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            }

            Program.Near(BarricadeDesk.MaxHp, ParseNum(deskSrc, @"const\s+MAX_HP\s*:=\s*([0-9.]+)", "barricade_desk.MAX_HP"), 1e-5, "MAX_HP parity");
            Program.Near(BarricadeDesk.Mass, ParseNum(deskSrc, @"d\.mass\s*=\s*([0-9.]+)", "barricade_desk.mass"), 1e-5, "mass parity");
            Program.Near(BarricadeDesk.CoverRadius, ParseNum(deskSrc, @"cover_radius"",\s*([0-9.]+)", "barricade_desk.cover_radius"), 1e-5, "cover_radius parity");

            double openDeg = ParseNum(doorSrc, @"deg_to_rad\(\s*([0-9.]+)\s*\)", "door_leaf.OPEN_ANGLE");
            Program.Near(DoorLeaf.OpenAngle, openDeg * Math.PI / 180.0, 1e-6, "DoorLeaf.OpenAngle parity");
            Program.Near(DoorLeaf.SwingTimeOpen, ParseNum(doorSrc, @"const\s+SWING_TIME_OPEN\s*:=\s*([0-9.]+)", "door_leaf.SWING_TIME_OPEN"), 1e-6, "SwingTimeOpen parity");
            Program.Near(DoorLeaf.SwingTimeClose, ParseNum(doorSrc, @"const\s+SWING_TIME_CLOSE\s*:=\s*([0-9.]+)", "door_leaf.SWING_TIME_CLOSE"), 1e-6, "SwingTimeClose parity");
            Program.Near(new DoorLeaf().Hp, ParseNum(doorSrc, @"var\s+hp\s*:=\s*([0-9.]+)", "door_leaf.hp"), 1e-6, "DoorLeaf.Hp parity");
        }

        private static string FindRepoDir(string relativePath)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 10 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, relativePath);
                if (Directory.Exists(candidate)) return candidate;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return relativePath;
        }

        private sealed class FixedDestructionRandom : DestructionRandom
        {
            public float Next() => 0.5f;
        }

        private sealed class FixedDoorsRandom : DoorsRandom
        {
            public double RandfRange(double from, double to) => (from + to) * 0.5;
        }

        private sealed class FakeDoorHost : DoorsHost
        {
            public int ChipsCount;
            public void Play(string sound, ContractVec3 at, double db) { }
            public void Chips(ContractVec3 at, int count) => ChipsCount += count;
            public void Shake(double amount) { }
        }

        private sealed class FakeLidPivot : ILidPivot
        {
            public float RotationZ { get; set; }
        }

        private sealed class FakeBodyWorld : IBodyWorld
        {
            public double? CorpseTopBelow(Vector3 point, IRagdollActor self) => null;
            public bool HasSupportBelow(Vector3 pelvis, IRagdollActor self) => true;
            public ICameraView Camera => null;
        }

        private sealed class FakeBodyBone : IBodyBone
        {
            public Vector3 Position { get; set; }
            public Vector3 LinearVelocity { get; set; }
            public Vector3 AngularVelocity { get; set; }
            public double Mass => 12.0;
            public double LinearDamp { set { } }
            public double AngularDamp { set { } }
            public bool Sleeping => LinearVelocity.LengthSquared() < 1e-4f;
            public int Layer, Mask;
            public void SetCollision(int layer, int mask) { Layer = layer; Mask = mask; }
            public void IgnoreCollisionWith(IBodyBone other) { }
            public void ApplyImpulse(Vector3 impulse, Vector3 offset) => LinearVelocity += impulse / (float)Mass;
            public void ApplyCentralImpulse(Vector3 impulse) => LinearVelocity += impulse / (float)Mass;
        }

        private sealed class FakeRagdollActor : IRagdollActor
        {
            public bool Valid { get; set; } = true;
            public IReadOnlyList<IBodyBone> Bones { get; }
            public bool Frozen { get; set; }
            public Vector3 Position { get; set; }
            public FakeRagdollActor(Vector3 pos)
            {
                Position = pos;
                Bones = new IBodyBone[]
                {
                    new FakeBodyBone { Position = pos },
                    new FakeBodyBone { Position = pos + new Vector3(0f, 0.5f, 0f) }
                };
            }
            public void StopSimulation() { }
            public void StartSimulation() { }
            public void ApplyPose(object pose) { }
            public void SetPoseEffects(bool active) { }
            public void FreezeSkeleton() { }
            public void ThawSkeleton() { }
            public void Remove() => Valid = false;
        }

        private sealed class DefenseSfxRecorder : ISfxService
        {
            public readonly List<string> Impacts = new List<string>();
            public readonly List<string> PlayedAt = new List<string>();
            public int Explosions;
            public bool HasClip(string clip) => false;
            public int VoiceCount => 0;
            public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false) => null;
            public ISoundHandle PlayAt(string clip, ContractVec3 position, float volumeDb = 0f) { PlayedAt.Add(clip); return null; }
            public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => null;
            public ISoundHandle Voice(string clip) => null;
            public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, ContractVec3 offset = default) => null;
            public void HitConfirm(string kind = "hit") { }
            public void Hurt(float amount = 10f) { }
            public void Shot(ContractVec3 position, string kind = "rifle", float volumeDb = 0f) { }
            public void Explosion(ContractVec3 position, float power = 1f) => Explosions++;
            public void Concussion(float strength) { }
            public void Impact(ContractVec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f) => Impacts.Add(surface);
            public void Whiz(ContractVec3 position) { }
            public void EchoTail(ContractVec3 source, float volumeDb, float pitch, string tailName = "far") { }
            public ISoundHandle ScreamAt(ContractVec3 position, float volumeDb = 0f) => null;
            public void CrowdPanic(ContractVec3 center, float radius = 12f, float seconds = 20f) { }
            public object Vehicle(IPositionSource body, string kind = "car") => null;
            public object Heli(IPositionSource body, string kind = "police") => null;
            public void SetRain(float k) { }
            public void SetWind(float k) { }
            public void ResetScene() { }
            public void Calm() { }
        }
    }
}
