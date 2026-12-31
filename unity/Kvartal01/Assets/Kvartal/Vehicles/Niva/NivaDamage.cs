using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Niva
{
    /// <summary>
    /// Cumulative VAZ-21214 damage, ported from scripts/vehicles/niva/damage.gd without engine dependencies.
    /// Models panel dents, paint wear, cracked and shattered glass, lens damage, sagging or detached mirrors
    /// and bumpers, and loose doors and tailgate. Uses GDScript operation order, float32 vectors and double scalars.
    /// The host handles meshes, materials and debris via the Parts.cs interfaces.
    /// </summary>
    public sealed class NivaDamage : ISurface
    {
        public const int DebrisLimit = 8;
        public const double DebrisTtl = 6.0;
        public const double DentStart = 0.85;
        public const double FrontDentFullZ = -1.20;
        public const double FrontDentEndZ = -0.75;

        /// <summary>Vehicle body layer and debris mask (scripts/vehicles/niva/damage.gd, collision_mask = 1).</summary>
        public const int BodyCollisionLayer = CollisionLayers.Vehicle;
        public static readonly int DebrisCollisionMask = LayerMasks.WorldOnly;

        public string SurfaceMeta => SurfaceKinds.Car;
        public bool IsVehicle => true;

        /// <summary>Maps a Niva part's node name to its SurfaceKinds surface.</summary>
        public static string SurfaceForPart(string partName)
        {
            if (Array.IndexOf(GlassNames, partName) >= 0 || Array.IndexOf(LensNames, partName) >= 0)
                return SurfaceKinds.Glass;
            return SurfaceKinds.Car;
        }

        public static readonly string[] DeformableNames = { "ShellFrame", "FrontBumper", "RearBumper", "DoorL", "DoorR", "Tailgate" };
        public static readonly string[] GlassNames = { "WindowFront", "WindowRear", "WindowDoorL", "WindowDoorR", "WindowQuarterL", "WindowQuarterR" };
        public static readonly string[] DetachableNames = { "MirrorL", "MirrorR", "FrontBumper", "RearBumper" };
        public static readonly string[] HingeNames = { "DoorL", "DoorR", "Tailgate" };
        public static readonly string[] LensNames = { "HeadlampLensL", "HeadlampLensR" };

        sealed class DetachConfig
        {
            public double MaxHp; public Vector3 HingeAxis; public double SagSign; public double Mass;
            public DetachConfig(double hp, Vector3 axis, double sag, double mass) { MaxHp = hp; HingeAxis = axis; SagSign = sag; Mass = mass; }
        }

        sealed class HingeConfig
        {
            public Vector3 Axis; public double Sign; public double MaxAjar;
            public HingeConfig(Vector3 axis, double sign, double ajar) { Axis = axis; Sign = sign; MaxAjar = ajar; }
        }

        static readonly Dictionary<string, DetachConfig> DetachConfigs = new Dictionary<string, DetachConfig>
        {
            { "MirrorL", new DetachConfig(0.45, new Vector3(0, 1, 0), 1.0, 1.8) },
            { "MirrorR", new DetachConfig(0.45, new Vector3(0, 1, 0), -1.0, 1.8) },
            { "FrontBumper", new DetachConfig(0.95, new Vector3(1, 0, 0), 1.0, 9.5) },
            { "RearBumper", new DetachConfig(0.95, new Vector3(1, 0, 0), -1.0, 9.0) },
        };

        static readonly Dictionary<string, HingeConfig> HingeConfigs = new Dictionary<string, HingeConfig>
        {
            { "DoorL", new HingeConfig(new Vector3(0, 1, 0), -1.0, 0.24) },
            { "DoorR", new HingeConfig(new Vector3(0, 1, 0), 1.0, 0.24) },
            { "Tailgate", new HingeConfig(new Vector3(1, 0, 0), -1.0, 0.16) },
        };

        // Protect the first-person camera zone in Shell coordinates to keep the cabin visible.
        static readonly Vector3 CabinSafeMin = new Vector3(-0.62f, 1.02f, -0.48f);
        static readonly Vector3 CabinSafeMax = new Vector3(0.62f, 1.38f, 0.25f);

        sealed class PanelState { public string Name; public PanelSetup Setup; public double MaxDisp; }
        sealed class GlassSt { public IGlassPart Node; public double Hp = 1.0; public GlassState State = GlassState.Good; }
        sealed class DetachSt { public IMovablePart Node; public Xf Orig; public double Hp; public double MaxHp; public bool Detached; public DetachConfig Cfg; }
        sealed class RattleSt { public IHingePart Node; public Basis Orig; public double Damage; public HingeConfig Cfg; }
        sealed class LensSt { public INivaPart Node; public double Hp = 1.0; public bool Broken; }
        sealed class Debris { public object Handle; public double Age; }

        public event Action<string, GlassState, GlassState, Vec3> GlassStateChanged;
        public event Action<string, bool> PartVisualChanged;

        readonly INivaHost _host;
        readonly IMountSink _mounts;
        readonly List<PanelState> _panels = new List<PanelState>();
        readonly List<KeyValuePair<string, GlassSt>> _glass = new List<KeyValuePair<string, GlassSt>>();
        readonly List<KeyValuePair<string, DetachSt>> _detach = new List<KeyValuePair<string, DetachSt>>();
        readonly List<KeyValuePair<string, RattleSt>> _rattle = new List<KeyValuePair<string, RattleSt>>();
        readonly List<KeyValuePair<string, LensSt>> _lens = new List<KeyValuePair<string, LensSt>>();
        readonly List<Debris> _debris = new List<Debris>();
        double _time;

        public bool Enabled { get; private set; }
        public double TotalDamage { get; private set; }
        public int ImpactCount { get; private set; }
        public int ShotCount { get; private set; }
        public NivaMechanics Mechanics { get; } = new NivaMechanics();
        public event Action MechanicsChanged;

        public NivaDamage(INivaHost host, IMountSink mounts = null)
        {
            _host = host;
            _mounts = mounts;
        }

        /// <summary>
        /// Index panels, glass, attachments, hinges and lenses only for the GLB model.
        /// The host disables damage for the procedural fallback by skipping NivaDamage creation.
        /// </summary>
        public void Setup(NivaRig rig)
        {
            Mechanics.Reset();
            ShotCount = 0;
            _panels.Clear(); _glass.Clear(); _detach.Clear(); _rattle.Clear(); _lens.Clear();
            foreach (string name in DeformableNames)
            {
                PanelSetup p = rig.Panels.Find(x => x.Name == name);
                if (p == null || p.Surfaces.Count == 0) continue;
                _panels.Add(new PanelState
                {
                    Name = name,
                    Setup = p,
                    MaxDisp = (name == "ShellFrame" || name.EndsWith("Bumper", StringComparison.Ordinal)) ? 0.43 : 0.29,
                });
            }
            foreach (string name in GlassNames)
                if (rig.Glass.TryGetValue(name, out IGlassPart g)) _glass.Add(new KeyValuePair<string, GlassSt>(name, new GlassSt { Node = g }));
            foreach (string name in DetachableNames)
                if (rig.Movables.TryGetValue(name, out IMovablePart m))
                {
                    DetachConfig c = DetachConfigs[name];
                    _detach.Add(new KeyValuePair<string, DetachSt>(name, new DetachSt { Node = m, Orig = m.LocalTransform, Hp = c.MaxHp, MaxHp = c.MaxHp, Cfg = c }));
                }
            foreach (string name in HingeNames)
                if (rig.Hinges.TryGetValue(name, out IHingePart h))
                    _rattle.Add(new KeyValuePair<string, RattleSt>(name, new RattleSt { Node = h, Orig = h.LocalBasis, Cfg = HingeConfigs[name] }));
            foreach (string name in LensNames)
                if (rig.Lenses.TryGetValue(name, out INivaPart l)) _lens.Add(new KeyValuePair<string, LensSt>(name, new LensSt { Node = l }));
            Enabled = _panels.Count > 0;
        }

        // ------------------------------------------------------------------------------------------ Impact

        /// <summary>Normal delta-V in m/s. At the onset both dent depth and cumulative damage are zero.</summary>
        public static double DamageDeltaV(double normalImpulse, double mass)
        {
            double dv = normalImpulse / Math.Max(300.0, mass);
            return dv > DentStart && !double.IsInfinity(dv) ? dv : 0.0;
        }

        /// <summary>World point and normal, normal impulse in N·s and slip in m/s.</summary>
        public ImpactResult ApplyImpact(Vec3 worldPoint, Vec3 worldNormal, double impulse, double sliding = 0.0) =>
            ApplyImpact(G.FromContract(worldPoint), G.FromContract(worldNormal), impulse, sliding);

        public ImpactResult ApplyImpact(Vector3 worldPoint, Vector3 worldNormal, double impulse,
            double sliding = 0.0, bool chassisContact = false, bool spansBumper = false)
        {
            var result = new ImpactResult { TotalDamage = TotalDamage };
            if (!Enabled) return result;

            double dv = DamageDeltaV(impulse, _host.Mass);
            if (dv == 0.0) return result;

            ImpactCount++;
            double severity = G.Clamp((dv - 1.15) / 13.5, 0.0, 1.0);
            double radius = G.Lerp(0.32, 0.90, severity);
            double metal = G.Clamp((dv - DentStart) / 9.0, 0.0, 1.0);
            double metalRadius = G.Lerp(0.46, 1.08, metal);
            double depth = G.Lerp(0.035, 0.34, metal) * G.Smoothstep(DentStart, 1.8, dv);
            double scrape = G.Clamp(sliding * 0.15 + metal * 0.55, 0.0, 1.0);
            TotalDamage = G.Clamp(TotalDamage + metal * 0.16, 0.0, 1.0);

            Xf shell = _host.ShellGlobal;
            Vector3 shellCenter = shell.Xform(new Vector3(0f, 0.78f, 0f));
            // Physics contacts lie on the chassis shell. The metal sits deeper at the nose.
            Vector3 dentCenter = worldPoint + G.Mul(G.Normalized(shellCenter - worldPoint), 0.15);
            Xf shellInverse = shell.AffineInverse();
            foreach (PanelState panel in _panels)
            {
                if (!panel.Setup.Part.Visible) continue;
                Xf panelTransform = panel.Setup.Part.GlobalTransform;
                Xf inverse = panelTransform.AffineInverse();
                Vector3 hit = inverse.Xform(dentCenter);
                if (!panel.Setup.Bounds.Grow(metalRadius + 0.15).HasPoint(hit)) continue;
                Vector3 towardCenter = G.Normalized(inverse.Xform(shellCenter) - hit);
                Vector3 push = G.Normalized(G.Mul(G.Normalized(inverse.Basis.Xform(worldNormal)), 0.65) + G.Mul(towardCenter, 0.35));
                bool updated = false;
                Xf toShell = shellInverse * panelTransform;
                foreach (PanelSurface surface in panel.Setup.Surfaces)
                {
                    double dent = DentSurface(surface, hit, push, metalRadius, depth, scrape, panel.MaxDisp, toShell);
                    if (dent > 0.0)
                    {
                        panel.Setup.Part.Upload(surface);
                        _mounts?.UpdateMounts(panel.Name, surface.Index, surface.Vertices);
                        result.MaxDent = Math.Max(result.MaxDent, dent);
                        updated = true;
                    }
                }
                if (updated) result.DeformedMeshes++;
            }

            // The low front collider can miss the glass's local falloff even in a
            // substantial frontal crash. Transmit that load through the front frame.
            bool loadsFrontFrame = chassisContact && shellInverse.Xform(worldPoint).Z <= FrontDentFullZ
                && shellInverse.Basis.Xform(worldNormal).Z > .5f;
            double windshieldLoad = loadsFrontFrame ? .62 * G.Smoothstep(.32, .78, severity) : 0.0;
            result.GlassChanges = DamageGlass(worldPoint, severity, radius, windshieldLoad);
            DamageLamps(worldPoint, severity);
            DamageDetachables(worldPoint, worldNormal, severity, radius, result.Detached);
            DamageHinges(worldPoint, severity, radius);
            // A vertical landing must not bend the steering like a frontal crash.
            Vector3 normal = shellInverse.Basis.Xform(G.Normalized(worldNormal));
            double horizontal = Math.Sqrt(normal.X * normal.X + normal.Z * normal.Z);
            Mechanics.Impact(shellInverse.Xform(worldPoint), dv * horizontal, spansBumper);
            MechanicsChanged?.Invoke();
            result.TotalDamage = TotalDamage;
            return result;
        }

        // Shots use the same solid body as driving. Resolve the first face locally,
        // without turning weapon damage into a chassis impulse or detaching a bumper.
        public void ApplyShot(Vec3 worldPoint, double amount)
        {
            if (!Enabled || !worldPoint.IsFinite || !(amount > 0) || double.IsInfinity(amount)) return;
            Vector3 point = G.FromContract(worldPoint);
            Vector3 local = _host.ShellGlobal.AffineInverse().Xform(point);
            ShotCount++;
            string pane = WindowAt(local);
            if (pane != null) DamageGlass(point, Math.Min(1, amount / 50), 0, 0, pane);
            else Mechanics.Shot(local, amount);
            foreach (var lens in _lens)
            {
                int bit = lens.Key == "HeadlampLensL" ? 1 : 4;
                if ((Mechanics.BrokenLampMask & bit) == 0 || lens.Value.Broken) continue;
                lens.Value.Hp = 0;
                lens.Value.Broken = true;
                lens.Value.Node.Visible = false;
            }
            MechanicsChanged?.Invoke();
        }

        // Project the six GLB panes onto the chassis box, leaving pillars and roof solid.
        static string WindowAt(Vector3 p)
        {
            if (p.Y < 1.06f || p.Y > 1.41f) return null;
            if (p.Z < -1.7f && Math.Abs(p.X) <= .66f && p.Y <= 1.31f) return "WindowFront";
            if (p.Z > 1.7f && Math.Abs(p.X) <= .54f) return "WindowRear";
            if (Math.Abs(p.X) < .75f) return null;
            if (p.Z >= -.36f && p.Z <= .46f) return p.X < 0 ? "WindowDoorL" : "WindowDoorR";
            if (p.Z >= .53f && p.Z <= 1.36f) return p.X < 0 ? "WindowQuarterL" : "WindowQuarterR";
            return null;
        }

        static bool InCabinSafeZone(Vector3 p) =>
            p.X >= CabinSafeMin.X && p.X <= CabinSafeMax.X
            && p.Y >= CabinSafeMin.Y && p.Y <= CabinSafeMax.Y
            && p.Z >= CabinSafeMin.Z && p.Z <= CabinSafeMax.Z;

        static double DentSurface(PanelSurface surface, Vector3 hit, Vector3 push, double radius, double depth,
            double scrape, double maxDisp, Xf toShell)
        {
            Vector3[] vertices = surface.Vertices;
            Vector3[] rest = surface.Rest;
            float[] frontWeights = surface.FrontWeights;
            byte[] attributes = surface.Attributes;
            int stride = surface.Stride;
            int colorOffset = surface.ColorOffset;
            double radiusSq = radius * radius;
            double maxDentSq = 0.0;
            for (int i = 0; i < vertices.Length; i++)
            {
                double weight = frontWeights == null ? 1.0 : frontWeights[i];
                if (weight == 0.0) continue;
                Vector3 vertex = vertices[i];
                double distanceSq = G.DistanceSquared(vertex, hit);
                if (distanceSq >= radiusSq) continue;
                Vector3 shellPoint = toShell.Xform(rest[i]);
                if (InCabinSafeZone(shellPoint)) continue;
                double t = 1.0 - Math.Sqrt(distanceSq) / radius;
                double falloff = t * t * (3.0 - 2.0 * t);
                double crease = Math.Sin((double)rest[i].X * 23.0 + (double)rest[i].Z * 19.0) * Math.Cos((double)rest[i].Y * 29.0);
                var wrinkle = new Vector3((float)(crease * 0.18), (float)(Math.Abs(crease) * 0.14), (float)(-crease * 0.16));
                Vector3 offset = G.LimitLength((vertex - rest[i]) + G.Mul(push + wrinkle, depth * falloff * weight), maxDisp);
                Vector3 dented = rest[i] + offset;
                if ((double)G.DistanceSquared(vertex, dented) < 0.00000025) continue;
                vertices[i] = dented;
                maxDentSq = Math.Max(maxDentSq, G.LengthSquared(offset));
                double scuff = Math.Min(0.85, falloff * (0.45 + 0.55 * scrape)) * 0.65;
                // Color is RGBA8 interleaved with UV. Change only RGB.
                int color = i * stride + colorOffset;
                attributes[color] = (byte)G.RoundI(G.Lerp(attributes[color], 97.0, scuff));
                attributes[color + 1] = (byte)G.RoundI(G.Lerp(attributes[color + 1], 92.0, scuff));
                attributes[color + 2] = (byte)G.RoundI(G.Lerp(attributes[color + 2], 87.0, scuff));
            }
            return Math.Sqrt(maxDentSq);
        }

        int DamageGlass(Vector3 worldPoint, double severity, double radius, double windshieldLoad, string struckPane = null)
        {
            int changes = 0;
            foreach (var kv in _glass)
            {
                string name = kv.Key;
                if (struckPane != null && name != struckPane) continue;
                GlassSt st = kv.Value;
                GlassState old = st.State;
                if (old >= GlassState.HeavilyCracked) continue;
                Vector3 center = st.Node.GlobalCenter;
                double dist = G.Distance(center, worldPoint);
                double reach = radius + 0.65;
                double dmg = dist < reach ? severity * (1.0 - dist / reach) * 1.35 : 0.0;
                if (name == "WindowFront") dmg = Math.Max(dmg, windshieldLoad);
                if (struckPane != null) dmg = severity;
                if (dmg <= 0.08) continue;
                st.Hp = Math.Max(0.0, st.Hp - dmg);
                if (name == "WindowFront" && old == GlassState.Cracked && st.Hp <= 0.22)
                {
                    st.State = GlassState.HeavilyCracked;
                    st.Node.SetLook(GlassLook.Laminated);
                }
                else if (name != "WindowFront" && st.Hp <= 0.22)
                {
                    st.State = GlassState.Broken;
                    st.Node.Visible = false;
                    _host.SpawnGlassShards(center);
                }
                else if (st.Hp <= 0.65 && old == GlassState.Good)
                {
                    st.State = GlassState.Cracked;
                    st.Node.SetLook(GlassLook.Cracked);
                }
                if (st.State != old)
                {
                    changes++;
                    GlassStateChanged?.Invoke(name, old, st.State, G.ToContract(_host.ShellGlobal.AffineInverse().Xform(center)));
                }
            }
            return changes;
        }

        void DamageLamps(Vector3 worldPoint, double severity)
        {
            foreach (var kv in _lens)
            {
                LensSt st = kv.Value;
                if (st.Broken) continue;
                if (G.Distance(st.Node.GlobalTransform.Origin, worldPoint) <= 0.65 && severity >= 0.25)
                {
                    st.Hp -= severity * 1.4;
                    if (st.Hp <= 0.25)
                    {
                        st.Broken = true;
                        Mechanics.BreakHeadlamp(kv.Key == "HeadlampLensL");
                        st.Node.Visible = false;
                    }
                }
            }
        }

        void DamageDetachables(Vector3 worldPoint, Vector3 worldNormal, double severity, double radius, List<string> detachedNow)
        {
            foreach (var kv in _detach)
            {
                string name = kv.Key;
                DetachSt st = kv.Value;
                if (st.Detached) continue;
                double dist = G.Distance(st.Node.GlobalTransform.Origin, worldPoint);
                double reach = radius + 0.55;
                if (dist > reach) continue;
                double dmg = severity * (1.0 - dist / reach) * 1.25;
                st.Hp = Math.Max(0.0, st.Hp - dmg);
                double ratio = 1.0 - st.Hp / st.MaxHp;
                if (st.Hp <= 0.05)
                {
                    st.Detached = true;
                    detachedNow.Add(name);
                    Xf world = st.Node.GlobalTransform;
                    st.Node.Visible = false;
                    SpawnDebris(name, world, worldNormal, severity, st.Cfg.Mass);
                    PartVisualChanged?.Invoke(name, true);
                }
                else if (ratio > 0.25)
                {
                    double sagAng = ratio * 0.24 * st.Cfg.SagSign;
                    st.Node.LocalTransform = new Xf(
                        st.Orig.Basis * Basis.Axis(G.Normalized(st.Cfg.HingeAxis), sagAng),
                        st.Orig.Origin + new Vector3(0f, (float)(-ratio * 0.04), 0f));
                }
            }
        }

        void DamageHinges(Vector3 worldPoint, double severity, double radius)
        {
            foreach (var kv in _rattle)
            {
                RattleSt st = kv.Value;
                double dist = G.Distance(st.Node.GlobalTransform.Origin, worldPoint);
                if (dist > radius + 0.75) continue;
                double dmg = severity * (1.0 - dist / (radius + 0.75));
                st.Damage = G.Clamp(st.Damage + dmg * 0.75, 0.0, 1.0);
            }
        }

        void SpawnDebris(string part, Xf world, Vector3 normal, double severity, double mass)
        {
            object handle = _host.SpawnDebris(part, world, normal, severity, mass);
            if (handle == null) return;
            _debris.Add(new Debris { Handle = handle });
            if (_debris.Count > DebrisLimit)
            {
                _host.FreeDebris(_debris[0].Handle);
                _debris.RemoveAt(0);
            }
        }

        /// <summary>Live debris count for testing and debugging.</summary>
        public int DebrisCount => _debris.Count;

        // ------------------------------------------------------------------------------------------ Frame and reset

        /// <summary>update rattles loose doors and tailgate in motion and ages debris (6 s).</summary>
        public void Update(double dt, double speed)
        {
            if (!Enabled) return;
            _time += dt;
            for (int i = _debris.Count - 1; i >= 0; i--)
            {
                _debris[i].Age += dt;
                if (_debris[i].Age >= DebrisTtl)
                {
                    _host.FreeDebris(_debris[i].Handle);
                    _debris.RemoveAt(i);
                }
            }
            double vib = G.Clamp(speed / 18.0, 0.0, 1.0);
            foreach (var kv in _rattle)
            {
                RattleSt st = kv.Value;
                double dmg = st.Damage;
                if (dmg < 0.28) continue;
                // Leave the open tailgate alone while open_boot() controls it.
                if (kv.Key == "Tailgate" && Math.Abs(st.Node.RotationX) > 0.25) continue;
                double ajar = (dmg - 0.25) * st.Cfg.MaxAjar;
                double flutter = Math.Sin(_time * (14.0 + dmg * 10.0)) * 0.025 * dmg * vib;
                double ang = (ajar + flutter) * st.Cfg.Sign;
                st.Node.LocalBasis = st.Orig * Basis.Axis(G.Normalized(st.Cfg.Axis), ang);
            }
        }

        public void ResetDamage()
        {
            TotalDamage = 0.0;
            ImpactCount = 0;
            _time = 0.0;
            foreach (PanelState panel in _panels)
                foreach (PanelSurface s in panel.Setup.Surfaces)
                {
                    Array.Copy(s.Rest, s.Vertices, s.Rest.Length);
                    Array.Copy(s.OriginalAttributes, s.Attributes, s.OriginalAttributes.Length);
                    panel.Setup.Part.Upload(s);
                }
            _mounts?.ResetMounts();
            foreach (var kv in _glass)
            {
                kv.Value.Hp = 1.0;
                kv.Value.State = GlassState.Good;
                kv.Value.Node.Visible = true;
                kv.Value.Node.SetLook(GlassLook.Original);
            }
            foreach (var kv in _detach)
            {
                kv.Value.Hp = kv.Value.MaxHp;
                kv.Value.Detached = false;
                kv.Value.Node.Visible = true;
                kv.Value.Node.LocalTransform = kv.Value.Orig;
            }
            foreach (var kv in _rattle)
            {
                kv.Value.Damage = 0.0;
                kv.Value.Node.LocalBasis = kv.Value.Orig;
            }
            foreach (var kv in _lens)
            {
                kv.Value.Hp = 1.0;
                kv.Value.Broken = false;
                kv.Value.Node.Visible = true;
            }
            foreach (Debris d in _debris) _host.FreeDebris(d.Handle);
            _debris.Clear();
            ShotCount = 0;
            Mechanics.Reset();
            MechanicsChanged?.Invoke();
        }

        // ------------------------------------------------------------------------------------------ State queries

        public sealed class State
        {
            public bool Enabled;
            public double TotalDamage;
            public int Impacts;
            public int GlassCracked;
            public int GlassShattered;
            public List<string> Detached = new List<string>();
        }

        public State GetState()
        {
            var s = new State { Enabled = Enabled, TotalDamage = TotalDamage, Impacts = ImpactCount };
            foreach (var kv in _glass)
            {
                GlassState g = kv.Value.State;
                if (g == GlassState.Cracked || g == GlassState.HeavilyCracked) s.GlassCracked++;
                else if (g == GlassState.Broken) s.GlassShattered++;
            }
            foreach (var kv in _detach)
                if (kv.Value.Detached) s.Detached.Add(kv.Key);
            return s;
        }

        // Individual part states for comparison with Godot.
        public GlassState GlassStateOf(string name) => _glass.Find(kv => kv.Key == name).Value.State;
        public double GlassHp(string name) => _glass.Find(kv => kv.Key == name).Value.Hp;
        public double DetachHp(string name) => _detach.Find(kv => kv.Key == name).Value.Hp;
        public bool IsDetached(string name) => _detach.Find(kv => kv.Key == name).Value.Detached;
        public double HingeDamage(string name) => _rattle.Find(kv => kv.Key == name).Value.Damage;
        public double LensHp(string name) => _lens.Find(kv => kv.Key == name).Value.Hp;
        public bool LensBroken(string name) => _lens.Find(kv => kv.Key == name).Value.Broken;
    }
}
