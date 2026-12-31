using System;
using System.Collections.Generic;
using System.Linq;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Vehicles.Drive;
using Kvartal.Vehicles.Niva;
using Kvartal.Vehicles.Niva.UnityAdapters;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mathf = UnityEngine.Mathf;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector = System.Numerics.Vector3;

namespace Kvartal.Vehicles.Pilot
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NivaPilotCar : MonoBehaviour, IBulletTarget
    {
        public static readonly int RoadMask = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);

        /// <summary>The body box of the car. It clears the road; the wheels are rays.</summary>
        public static readonly Vector3 ColliderCenter = new Vector3(0f, .86f, 0f);
        public static readonly Vector3 ColliderSize = new Vector3(1.58f, 1.18f, 3.53f);

        // Chassis hub order is front left, rear left, front right, rear right.
        static readonly string[] WheelNames = { "WheelFL", "WheelRL", "WheelFR", "WheelRR" };

        [SerializeField] Transform model;
        [SerializeField] UnityNivaDamageBehaviour damage;
        [SerializeField] Material glassOriginal, glassCracked, glassLaminated;

        readonly Transform[] wheels = new Transform[4];
        readonly Vector3[] wheelScale = new Vector3[4];
        readonly Vector3[] hubs = new Vector3[4];
        readonly Quaternion[] wheelRest = new Quaternion[4];
        readonly List<(Mesh Current, Mesh Original)> damagedMeshes = new List<(Mesh, Mesh)>();
        readonly HashSet<Collider> damagedContacts = new HashSet<Collider>();
        readonly Renderer[] lamps = new Renderer[4];
        readonly Light[] beams = new Light[4];
        NivaCarEffects effects;
        int litMask;
        public bool LightsOn { get; private set; } = true;
        public bool EngineFailed => EngineLoss >= 1;
        public bool Smoking => effects && effects.Smoking;
        public string Faults { get; private set; } = "";
        NivaMechanics mechanics;
        int proceduralShots;
        Chassis chassis;
        Rigidbody body;
        Renderer windshield;
        Pivot steering, tachometer, speedometer;
        Vector2 pedals;
        bool brake, bothPedals;
        string traceRun;

        public float Speed => body != null ? body.linearVelocity.magnitude : 0f;
        public int Gear => chassis?.Gear ?? 0;
        public double BrakePressure => chassis?.Brake ?? 0;
        public double EngineRpm => chassis?.Rpm ?? 0;
        public double SteeringRadians => chassis?.Steer ?? 0;
        public bool OpenAxles => chassis?.Spec.OpenAxleDifferentials == true;
        public int ContactSurface(int wheel) => chassis.Wheels[wheel].Surface;
        public double WheelLoadN(int wheel) => chassis.Wheels[wheel].LoadN;
        public double WheelSlipRatio(int wheel) => chassis.Wheels[wheel].SlipRatio;
        public float YawRateDeg => body.angularVelocity.y * Mathf.Rad2Deg;
        public bool HasCenterLock => chassis?.HasCenterLock == true;
        public bool CenterLocked => chassis?.CenterLocked == true;
        internal bool ShiftInProgress => chassis != null && chassis.Shift > 0;
        internal bool TryToggleCenterLock() => chassis != null && chassis.TryToggleCenterLock();
        public bool HasLowRange => chassis?.HasLowRange == true;
        public bool LowRange => chassis?.LowRange == true;
        internal bool TryToggleRange() => chassis != null && chassis.TryToggleRange();
        public double EngineLoss => mechanics?.EngineLoss ?? 0;
        public double Pull => mechanics?.Pull ?? 0;
        public int FlatMask => mechanics?.FlatMask ?? 0;
        public int BrokenLampMask => mechanics?.BrokenLampMask ?? 0;
        public int ShotCount => DamageReady ? damage.Damage.ShotCount : proceduralShots;
        public int Contacts => chassis.Contacts;
        public Vector3 DriverDoor => DoorPosition(-1f);
        public void NativeImpact(Vector3 point,Vector3 normal,float impulse)
        {
            if (DamageReady) damage.ApplyImpactUnity(point,normal,impulse,0,chassisContact:true);
        }
        internal bool DamageReady => damage && damage.Damage?.Enabled == true;
        public int DamageImpacts => damage ? damage.Damage?.ImpactCount ?? 0 : 0;
        public double DamageScore => damage ? damage.Damage?.TotalDamage ?? 0 : 0;
        internal float MeshDent { get; private set; }
        internal float PedalInput => pedals.y;
        internal bool HandbrakeInput => brake;
        internal Vector3 TachometerPosition => tachometer.Position;
        internal Vector3 SpeedometerPosition => speedometer.Position;
        internal Vector3 DoorPosition(float side) => transform.TransformPoint(new Vector3(.95f * side, .85f, .05f));

        public void SetModel(Transform importedModel) => model = importedModel;
        public void EnableDamage(Material original = null, Material cracked = null, Material laminated = null)
        {
            damage = gameObject.AddComponent<UnityNivaDamageBehaviour>();
            glassOriginal = original;
            glassCracked = cracked;
            glassLaminated = laminated;
        }

        // Procedural vehicles set this before activation. Scene cars keep the Niva spec.
        internal DriveSpec DriveSettings { get; set; }

        // TavdaEntry runs before this car's Awake. The patrol joins after its own Awake.
        internal TavdaWorld TerrainWorld { get; set; }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            var spec = DriveSettings ?? DriveSpec.Niva();
            // Leave procedural vehicles and the shared factory defaults unchanged.
            if (DriveSettings == null)
            {
                spec.OpenAxleDifferentials = true;
                spec.SelectableCenterLock = true;
            }
            body.mass = (float)spec.Kg;
            body.centerOfMass = NivaAxes.ToUnity(spec.Com);
            chassis = new Chassis(spec, new PhysXBody(body), new RoadProbe(gameObject.scene.GetPhysicsScene(), this));

            // A clone of an initialized car already has its wheel pivots under the chassis.
            var nodes = (ExternalClock ? transform : model).GetComponentsInChildren<Transform>(true);
            Transform Part(string name) => Array.Find(nodes, node => node.name == name)
                ?? throw new InvalidOperationException($"Niva GLB: missing node {name}.");

            for (int index = 0; index < wheels.Length; index++)
            {
                Transform wheel = Part(WheelNames[index]);
                wheel.SetParent(transform, true);
                wheels[index] = wheel;
                hubs[index] = wheel.localPosition;
                wheelRest[index] = wheel.localRotation;
                wheelScale[index] = wheel.localScale;
            }

            // Convert rotation axes from cabin.gd as pseudovectors under Z reflection.
            steering = new Pivot(Part("SteeringWheel"), transform, new Vector3(0f, -.573f, .819f));
            tachometer = new Pivot(Part("GaugeNeedle1"), transform, new Vector3(0f, -.342f, .940f));
            speedometer = new Pivot(Part("GaugeNeedle2"), transform, new Vector3(0f, -.342f, .940f));
            var surface = GetComponent<BulletSurface>() ?? gameObject.AddComponent<BulletSurface>();
            surface.vehicle = true;
            surface.surface = SurfaceKinds.Metal;
            if (damage)
            {
                BindDamage(nodes);
                mechanics = damage.Damage.Mechanics;
                damage.Damage.MechanicsChanged += ApplyMechanics;
                BindLights(nodes);
            }
            else mechanics = new NivaMechanics();
        }

        void BindLights(Transform[] nodes)
        {
            string[] names = { "HeadlampL", "TailLampL", "HeadlampR", "TailLampR" };
            for (int i = 0; i < names.Length; i++)
            {
                Transform part = Array.Find(nodes, node => node.name == names[i]);
                if (!part) continue;
                lamps[i] = part.GetComponent<Renderer>();
                bool front = (i & 1) == 0;
                string label = front ? "Dipped beam" : "Brake lamp";
                Transform existing = part.Find(label);
                var beam = existing ? existing.GetComponent<Light>() : new GameObject(label).AddComponent<Light>();
                beam.transform.SetParent(part, false);
                beam.transform.SetPositionAndRotation(part.position + transform.forward * (front ? .10f : -.10f),
                    transform.rotation * Quaternion.Euler(5f, 0f, 0f));
                beam.type = front ? LightType.Spot : LightType.Point;
                beam.shadows = LightShadows.None;
                beam.range = front ? 19f : 2.6f;
                if (front) beam.spotAngle = 48f;
                beam.intensity = front ? 5f : 1.4f;
                beam.color = front ? new Color(1f, .91f, .72f) : new Color(1f, .06f, .03f);
                beam.enabled = false;
                beams[i] = beam;
            }
        }

        public void ToggleLights()
        {
            if (!DamageReady || chassis.Mode != DriveMode.Driver) return;
            LightsOn = !LightsOn;
            UpdateBeams();
        }

        void UpdateBeams()
        {
            if (!DamageReady) return;
            int mask = chassis.Mode == DriveMode.Driver ?
                ((LightsOn ? 5 : 0) | (chassis.Brake > .05 || chassis.Hand ? 10 : 0)) & ~BrokenLampMask : 0;
            if (litMask == mask) return;
            for (int i = 0; i < beams.Length; i++)
                if (beams[i]) beams[i].enabled = (mask & (1 << i)) != 0;
            litMask = mask;
        }

        string DescribeFaults()
        {
            var issues = new List<string>(4);
            if (EngineFailed) issues.Add("Engine stalled");
            else if (EngineLoss > 0) issues.Add("Power loss");
            if (FlatMask != 0) issues.Add("Flat tyre");
            if (Math.Abs(Pull) > .01) issues.Add(Pull < 0 ? "Pulls left" : "Pulls right");
            if (BrokenLampMask != 0) issues.Add("Lamp out");
            return string.Join("   ", issues);
        }

        int displayedLampMask, displayedFlatMask;
        void ApplyMechanics()
        {
            chassis.SetDamage(EngineLoss, Pull, FlatMask);
            Faults = DescribeFaults();
            if (DamageReady)
            {
                damage.Effects.SetEngineLoss(EngineLoss);
                if (DamageImpacts == 0 && ShotCount == 0) effects.Clear();
            }
            for (int i = 0; i < wheels.Length; i++)
            {
                if (((displayedFlatMask ^ FlatMask) & (1 << i)) == 0) continue;
                wheels[i].localScale = (FlatMask & (1 << i)) == 0 ? wheelScale[i] :
                    Vector3.Scale(wheelScale[i], new Vector3(1, Chassis.FlatRadiusRatio, Chassis.FlatRadiusRatio));
            }
            displayedFlatMask = FlatMask;
            if (displayedLampMask == BrokenLampMask) return;
            for (int i = 0; i < lamps.Length; i++)
            {
                if (!lamps[i] || ((displayedLampMask ^ BrokenLampMask) & (1 << i)) == 0) continue;
                // Darken the individual GLB housing without changing its shared paint or mount.
                MaterialPropertyBlock block = null;
                if ((BrokenLampMask & (1 << i)) != 0)
                {
                    block = new MaterialPropertyBlock();
                    block.SetColor("baseColorFactor", new Color(.08f, .08f, .08f));
                    block.SetColor("emissiveFactor", Color.black);
                }
                lamps[i].SetPropertyBlock(block);
            }
            displayedLampMask = BrokenLampMask;
            UpdateBeams();
        }

        // The patrol has a wider, longer box. Map its hits into the same mechanical zones.
        NumVector ProceduralPoint(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            if (DriveSettings != null)
            {
                p.x *= 1.58f / DriveSettings.Size.X;
                p.y *= (float)(.346 / DriveSettings.Radius);
                p.z *= 3.53f / DriveSettings.Size.Z;
            }
            return NivaAxes.ToGodot(p);
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (!isActiveAndEnabled || info == null || info.Source == "knife" || !info.Position.IsFinite ||
                !(info.Damage > 0) || double.IsInfinity(info.Damage)) return false;
            if (DamageReady) damage.Damage.ApplyShot(info.Position, info.Damage);
            else
            {
                proceduralShots++;
                mechanics.Shot(ProceduralPoint(UnityAxes.ToUnity(info.Position)), info.Damage);
                ApplyMechanics();
            }
            // BulletSimulator consumes the round. Preserve metal marks and sound, with no living-target marker.
            return false;
        }

        void BindDamage(Transform[] nodes)
        {
            var parts = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (Transform node in nodes) parts.TryAdd(node.name, node);
            damage.shellTransform = transform;
            damage.chassisBody = body;

            var rig = UnityNivaRigHelper.AutoBindFromMap(parts, damage.ShellGlobal, WritableSurface,
                glassOriginal: glassOriginal, glassCracked: glassCracked, glassLaminated: glassLaminated);
            if (rig.Glass.ContainsKey("WindowFront")) windshield = parts["WindowFront"].GetComponent<Renderer>();
            var mounts = new MountSet();
            foreach (PanelSetup panel in rig.Panels)
            {
                if (panel.Name.EndsWith("Bumper", StringComparison.Ordinal)) continue;
                var part = parts[panel.Name];
                Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
                Material[] materials = part.GetComponent<MeshRenderer>().sharedMaterials;
                PanelSurface surface = panel.Surfaces[0];
                // glTFast keeps all material slots in one mesh. The interior and glass stay rigid.
                bool frame = panel.Name == "ShellFrame";
                var mountVertices = frame ? new List<int>() : null;
                var weights = new float[mesh.vertexCount];
                Xf toShell = damage.ShellGlobal.AffineInverse() * panel.Part.GlobalTransform;
                for (int submesh = 0; submesh < mesh.subMeshCount; ++submesh)
                {
                    Material material = materials[submesh];
                    if (!material) continue;
                    bool metal = material.name == "niva_bodyshell";
                    bool outerTrim = material.name == "niva_accessories";
                    bool frameEnds = frame && (outerTrim || material.name == "niva_chassis");
                    if (!metal && !frameEnds && !(panel.Name == "Tailgate" && outerTrim)) continue;
                    int[] indices = mesh.GetIndices(submesh);
                    foreach (int vertex in indices)
                    {
                        float z = toShell.Xform(surface.Rest[vertex]).Z;
                        float weight = metal || !frame ? 1f : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(
                            -(float)NivaDamage.FrontDentFullZ, -(float)NivaDamage.FrontDentEndZ, Mathf.Abs(z)));
                        weights[vertex] = Mathf.Max(weights[vertex], weight);
                    }

                    if (metal) mountVertices?.AddRange(indices);
                }
                surface.FrontWeights = weights;
                if (frame) BindLampMounts(parts, part, surface, mountVertices, mounts);
            }
            if (rig.Panels.Count != NivaDamage.DeformableNames.Length)
                throw new InvalidOperationException("Niva GLB: no deformable panels available.");

            effects = GetComponent<NivaCarEffects>() ?? gameObject.AddComponent<NivaCarEffects>();
            damage.Bind(rig, mounts, effects);
            damage.OnDebrisSpawned += (partName, debris) =>
            {
                if (!parts.TryGetValue(partName, out Transform part) ||
                    !part.TryGetComponent(out MeshFilter filter) ||
                    !part.TryGetComponent(out MeshRenderer renderer)) return;
                debris.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                debris.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            };
        }

        static void BindLampMounts(Dictionary<string, Transform> parts, Transform frame, PanelSurface surface,
            List<int> metalIndices, MountSet mounts)
        {
            // Find the anchors on metal, then index the full vertex buffer used by the deformation.
            int[] vertices = metalIndices.Distinct().ToArray();
            var bindSurfaces = new[] { new DamageMount.BindSurface
            {
                Index = surface.Index,
                Material = "niva_bodyshell",
                Vertices = Array.ConvertAll(vertices, index => surface.Rest[index])
            } };
            Xf frameGlobal = NivaAxes.GlobalXf(frame);
            Xf frameInverse = frameGlobal.AffineInverse();
            foreach (string name in new[] { "HeadlampL", "HeadlampR", "TailLampL", "TailLampR" })
            {
                if (!parts.TryGetValue(name, out Transform lamp)) continue;
                var anchor = frameInverse.Xform(NivaAxes.ToGodot(lamp.position));
                var parent = NivaAxes.GlobalXf(lamp.parent);
                var mount = DamageMount.Bind(frame.name, anchor, bindSurfaces,
                    new IMountPart[] { new UnityNivaMountPart(name, lamp) }, (parent.AffineInverse() * frameGlobal).Basis);
                if (mount == null) continue;
                for (int i = 0; i < mount.Indices.Length; i++)
                    mount.Indices[i] = vertices[mount.Indices[i]];
                mounts.Add(mount);
            }
        }

        (int Index, string MaterialName, Mesh Mesh)[] WritableSurface(string name, Transform part)
        {
            if (!part.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh || !filter.sharedMesh.isReadable)
                throw new InvalidOperationException($"Niva GLB: no readable mesh for panel {name}.");
            Mesh rest = filter.sharedMesh;
            Mesh mesh = filter.mesh;
            mesh.MarkDynamic();
            damagedMeshes.Add((mesh, rest));
            return new[] { (0, "niva_bodyshell", mesh) };
        }

        void OnCollisionEnter(Collision collision) => ObserveCollision(collision, true);

        // The first contact can precede the solver's first substantial impulse.
        // Apply damage at most once until the colliders separate.
        void OnCollisionStay(Collision collision) => ObserveCollision(collision, false);
        void OnCollisionExit(Collision collision) => damagedContacts.Remove(collision.collider);

        static readonly int ActorMask = CollisionLayers.ToUnityMask(CollisionLayers.Bit(CollisionLayers.Hitbox) |
            CollisionLayers.Bit(CollisionLayers.Player) | CollisionLayers.Bit(CollisionLayers.MovementCapsule));

        // PhysX contact order can put either corner first during a square wall strike.
        // Keep the actual contact for dents and glass, but test both sides for the steering load.
        bool SpansBumper(Collision collision)
        {
            bool left = false, right = false;
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 point = transform.InverseTransformPoint(collision.GetContact(i).point);
                if (Mathf.Abs(point.z) < 1.4f) continue;
                left |= point.x < -.3f;
                right |= point.x > .3f;
            }
            if (left && right) return true;

            // Continuous detection can report just one point on a flat wall. Check both
            // rails at the contact depth. A post or an oblique barrier loads only one.
            if (!(collision.collider is BoxCollider wall)) return false;
            ContactPoint first = collision.GetContact(0);
            Vector3 local = transform.InverseTransformPoint(first.point);
            if (Mathf.Abs(local.z) < 1.4f || Mathf.Abs(Vector3.Dot(first.normal, transform.forward)) < .999f)
                return false;
            Vector3 centre = first.point - transform.right * local.x;
            Vector3 half = transform.right * .6f;
            return (wall.ClosestPoint(centre - half) - (centre - half)).sqrMagnitude < .0016f &&
                (wall.ClosestPoint(centre + half) - (centre + half)).sqrMagnitude < .0016f;
        }

        void ObserveCollision(Collision collision, bool entering)
        {
            if ((!DamageReady && DriveSettings == null) || collision.contactCount == 0 || damagedContacts.Contains(collision.collider)) return;
            // Kinematic limbs can transfer an entire wall impulse. S16 handles person contacts.
            if ((ActorMask & (1 << collision.collider.gameObject.layer)) != 0) return;
            Vector3 impulse = collision.impulse;
            string target = collision.gameObject.name == "Turning area curb" ? "turnaround" : "other";
            if (traceRun != null && entering)
                Debug.Log(FormattableString.Invariant(
                    $"KV-ROUTE TOUCH run={traceRun} scene={gameObject.scene.handle} frame={Time.frameCount} target={target} impulse={impulse.magnitude:F3} relative={collision.relativeVelocity.magnitude:F3}"));
            if (impulse.magnitude < body.mass * NivaDamage.DentStart) return;
            bool spansBumper = SpansBumper(collision);
            Vector3 direction = impulse.normalized;
            ContactPoint impact = collision.GetContact(0);
            for (int i = 1; i < collision.contactCount; ++i)
            {
                ContactPoint contact = collision.GetContact(i);
                float alignment = Vector3.Dot(contact.normal, direction) - Vector3.Dot(impact.normal, direction);
                // Equal normals on a tall obstacle can put the roof first. Prefer the bumper.
                if (alignment > 0 || (alignment == 0 && !spansBumper &&
                    Vector3.Dot(contact.point - impact.point, transform.up) < 0))
                    impact = contact;
            }
            if (!UnityNivaDamageBehaviour.TryGetDamageImpulse(impulse, impact.normal, body.mass, out float normalImpulse))
                return;
            damagedContacts.Add(collision.collider);
            var before = (EngineLoss, Pull, FlatMask, BrokenLampMask);
            void SoundIfChanged(bool bodyDamage)
            {
                if (bodyDamage || before != (EngineLoss, Pull, FlatMask, BrokenLampMask))
                    Services.Sfx.PlayAt("vehicle_damage", UnityAxes.ToCore(impact.point),
                        Mathf.Lerp(-12f, 0f, normalImpulse / body.mass / 10f));
            }
            if (!DamageReady)
            {
                mechanics.Impact(ProceduralPoint(impact.point), Vector3.ProjectOnPlane(impact.normal * normalImpulse, transform.up).magnitude / body.mass, spansBumper);
                ApplyMechanics();
                SoundIfChanged(false);
                return;
            }
            float sliding = Vector3.ProjectOnPlane(collision.relativeVelocity, impact.normal).magnitude;
            var result = damage.ApplyImpactUnity(impact.point, impact.normal, normalImpulse,
                sliding, chassisContact: true, spansBumper: spansBumper).DamageResult;
            SoundIfChanged(result.DeformedMeshes > 0 || result.GlassChanges > 0 || result.Detached.Count > 0);
            if (traceRun == null) return;

            MeshDent = MeasureMeshDent();
            Vector3 point = impact.point;
            float approach = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, impact.normal));
            Debug.Log(FormattableString.Invariant(
                $"KV-ROUTE CONTACT run={traceRun} scene={gameObject.scene.handle} frame={Time.frameCount} target={target} count={DamageImpacts} impulse={normalImpulse:F3} dv={normalImpulse / body.mass:F4} approach={approach:F3} x={point.x:F3} y={point.y:F3} z={point.z:F3} damage={DamageScore:F6} mesh={MeshDent:F6} panels={result.DeformedMeshes} glass={result.GlassChanges}"));
        }

        internal string TraceWindshield()
        {
            if (!windshield || !DamageReady || !glassOriginal) return "";
            GlassState state = damage.Damage.GlassStateOf("WindowFront");
            Material expected = state == GlassState.Good ? glassOriginal :
                state == GlassState.Cracked ? glassCracked : glassLaminated;
            bool displayed = windshield.enabled && expected && windshield.sharedMaterial == expected;
            return $" windshield={(int)state} windshield_displayed={(displayed ? 1 : 0)}";
        }

        internal void BeginRouteTrace(string run)
        {
            traceRun = run;
            MeshDent = MeasureMeshDent();
        }

        float MeasureMeshDent()
        {
            float maxSquared = 0f;
            foreach (var pair in damagedMeshes)
            {
                Vector3[] current = pair.Current.vertices;
                Vector3[] rest = pair.Original.vertices;
                for (int i = 0; i < current.Length; i++)
                    maxSquared = Mathf.Max(maxSquared, (current[i] - rest[i]).sqrMagnitude);
            }
            return Mathf.Sqrt(maxSquared);
        }

        void OnDestroy()
        {
            if (DamageReady) damage.Damage.MechanicsChanged -= ApplyMechanics;
            foreach (var pair in damagedMeshes) Destroy(pair.Current);
        }

        public void SetDriver(bool seated)
        {
            SetControls(Vector2.zero, false);
            if (seated) body.isKinematic = false; // A host may have pinned the parked car.
            chassis.ChangeMode(seated ? DriveMode.Driver : DriveMode.Park);
            UpdateBeams();
        }

        /// <summary>Puts the car back on its wheels where it is, repaired and stopped.</summary>
        public void Recover() => ResetOnRoad(true);

        internal void ReturnToRoad() => ResetOnRoad(false);

        void ResetOnRoad(bool repair)
        {
            Vector3 forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up);
            // Standing on its nose or tail, the roof or floor gives the heading.
            if (forward.sqrMagnitude < .04f) forward = Vector3.ProjectOnPlane(body.rotation * Vector3.up, Vector3.up);
            Quaternion rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            Vector3 position = body.position;
            if (gameObject.scene.GetPhysicsScene().Raycast(position + Vector3.up, Vector3.down, out RaycastHit ground,
                10f, RoadMask, QueryTriggerInteraction.Ignore)) position.y = ground.point.y + .05f;
            body.position = position;
            body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            damagedContacts.Clear();
            if (repair)
            {
                if (DamageReady) damage.ResetAll();
                else
                {
                    proceduralShots = 0;
                    mechanics.Reset();
                    ApplyMechanics();
                }
                LightsOn = true;
                MeshDent = 0;
            }
            pedals = Vector2.zero;
            brake = bothPedals = false;
            chassis.Reset();
            if (!repair) ApplyMechanics();
            UpdateBeams();
        }

        public void SetControls(Vector2 movement, bool handbrake) => SetControls(movement, handbrake, false);

        internal void SetControls(Vector2 movement, bool handbrake, bool opposingPedals)
        {
            bothPedals = opposingPedals && !handbrake;
            pedals = movement;
            brake = handbrake;
        }

        // Only the school road supplies dynamic support. Other pilot scenes use ground alone.
        public WheelSupportSet WheelSupports { get; set; }
        public Func<NumVector,double> MudAt { get; set; }
        public Func<NumVector,double> RutAt { get; set; }
        public double MudDepthScale { get; set; } = 1;
        public void ClearMud() => chassis?.ClearMud();
        public void RecheckMud() => chassis?.RecheckMud();
        public Action<NivaPilotCar,Wheel[]> OnMudStep { get; set; }
        public bool ExternalClock { get; set; }
        void FixedUpdate()
        {
            if (!ExternalClock) StepChassis();
        }

        public void StepChassis()
        {
            Vector2 input = brake ? new Vector2(pedals.x, 0f) : pedals;
            // The signed axis alone cannot distinguish W+S (brake) from coasting.
            chassis.Command(bothPedals ? 1 : Mathf.Max(input.y, 0f),
                bothPedals ? 1 : Mathf.Max(-input.y, 0f), input.x, brake);

            chassis.Supports = WheelSupports;
            chassis.MudAt = MudAt;
            chassis.RutAt = RutAt;
            chassis.MudDepthScale = MudDepthScale;
            chassis.Step(Time.fixedDeltaTime);
            OnMudStep?.Invoke(this,chassis.Wheels);
            UpdateBeams();
        }

        // Sample the same chassis state for rendering and fixed-step replay. There can
        // be several steps before LateUpdate writes the visible pivots.
        public Pose WheelLocalPose(int index)
        {
            Wheel state = chassis.Wheels[index];
            Vector3 position = hubs[index] + Vector3.up * (float)state.Travel;
            Quaternion turn = Quaternion.AngleAxis(-(float)state.Angle * Mathf.Rad2Deg, Vector3.up);
            Quaternion roll = Quaternion.AngleAxis(-(float)state.Spin * Mathf.Rad2Deg, Vector3.right);
            return new Pose(position, turn * roll * wheelRest[index]);
        }

        public Transform WheelPivot(int index) => wheels[index];

        void LateUpdate()
        {
            for (int index = 0; index < wheels.Length; index++)
            {
                Pose pose = WheelLocalPose(index);
                wheels[index].SetLocalPositionAndRotation(pose.position, pose.rotation);
            }

            steering.Turn((float)chassis.Steer * 9.2f);
            tachometer.Turn(GaugeAngle((float)chassis.Rpm / 6000f));
            speedometer.Turn(GaugeAngle(Speed * 3.6f / 180f));
        }

        // Audiovisual telemetry after the physics step; never reads controls a second time.
        internal bool AudioDriveReady => isActiveAndEnabled && chassis != null;
        internal float AudioRpm => AudioDriveReady && chassis.Mode == DriveMode.Driver ? (float)chassis.Rpm : 0f;
        internal float AudioBrake
        {
            get
            {
                if (!AudioDriveReady || chassis.Mode != DriveMode.Driver) return 0f;
                if (chassis.Hand)
                    foreach (Wheel wheel in chassis.Wheels)
                        if (wheel.Touching && wheel.Hub.Z >= 0f) return 1f;
                return (float)chassis.Brake;
            }
        }

        static float GaugeAngle(float ratio) => Mathf.Lerp(2.18f, -2.18f, Mathf.Clamp01(ratio));

        readonly struct Pivot
        {
            readonly Transform part;
            readonly Vector3 axis;
            readonly Quaternion rest;

            public Vector3 Position => part.position;

            public Pivot(Transform part, Transform car, Vector3 carAxis)
            {
                this.part = part;
                axis = part.InverseTransformDirection(car.TransformDirection(carAxis)).normalized;
                rest = part.localRotation;
            }

            public void Turn(float radians) => part.localRotation = rest * Quaternion.AngleAxis(radians * Mathf.Rad2Deg, axis);
        }

        sealed class PhysXBody : IChassisBody
        {
            readonly Rigidbody body;

            public PhysXBody(Rigidbody body) => this.body = body;

            public double Mass => body.mass;
            public NumVector Position => NivaAxes.ToGodot(body.position);
            public NumQuaternion Rotation
            {
                get
                {
                    Quaternion q = body.rotation;
                    return new NumQuaternion(-q.x, -q.y, q.z, q.w);
                }
            }

            public NumVector LinearVelocity
            {
                get => NivaAxes.ToGodot(body.linearVelocity);
                set => body.linearVelocity = NivaAxes.ToUnity(value);
            }

            public NumVector AngularVelocity
            {
                get => new NumVector(-body.angularVelocity.x, -body.angularVelocity.y, body.angularVelocity.z);
                set => body.angularVelocity = new Vector3(-value.X, -value.Y, value.Z);
            }

            public bool Sleeping
            {
                get => body.IsSleeping();
                set
                {
                    if (value) body.Sleep();
                    else body.WakeUp();
                }
            }

            public void ApplyForce(NumVector force, NumVector offset) =>
                body.AddForceAtPosition(NivaAxes.ToUnity(force), body.position + NivaAxes.ToUnity(offset));

            public void ApplyCentralForce(NumVector force) => body.AddForce(NivaAxes.ToUnity(force));
        }

        sealed class RoadProbe : IGroundProbe
        {
            readonly PhysicsScene scene;

            readonly NivaPilotCar car;

            // Keep component references, never the material value or the triangle under a wheel.
            // Bound retention when the district unloads colliders.
            readonly (Collider source, BulletSurface tag, ISurface imported)[] tags =
                new (Collider, BulletSurface, ISurface)[8];
            int next;

            public RoadProbe(PhysicsScene scene, NivaPilotCar car)
            {
                this.scene = scene;
                this.car = car;
            }

            string Tag(Collider source)
            {
                int i = 0;
                while (i < tags.Length && !ReferenceEquals(tags[i].source, source)) ++i;
                if (i == tags.Length)
                {
                    i = next;
                    tags[i] = (source, source.GetComponentInParent<BulletSurface>(), source.GetComponentInParent<ISurface>());
                    next = (next + 1) % tags.Length;
                }
                var entry = tags[i];
                if (entry.tag && !string.IsNullOrEmpty(entry.tag.surface)) return entry.tag.surface;
                return entry.imported is Component component && component ? entry.imported.SurfaceMeta : null;
            }

            public bool Raycast(NumVector from, NumVector to, out GroundRayHit hit)
            {
                Vector3 start = NivaAxes.ToUnity(from);
                Vector3 segment = NivaAxes.ToUnity(to) - start;
                if (scene.Raycast(start, segment.normalized, out RaycastHit result, segment.magnitude,
                    RoadMask, QueryTriggerInteraction.Ignore))
                {
                    hit = new GroundRayHit { Position = NivaAxes.ToGodot(result.point), Normal = NivaAxes.ToGodot(result.normal) };
                    return true;
                }
                hit = default;
                return false;
            }

            // A hard tag is authoritative even though its grip is also the fallback.
            public int Surface(NumVector point)
            {
                Vector3 above = NivaAxes.ToUnity(point) + Vector3.up * .05f;
                if (!scene.Raycast(above, Vector3.down, out RaycastHit result, .15f, RoadMask,
                    QueryTriggerInteraction.Ignore)) return (int)DriveSurface.Dry;
                var source = result.collider;
                string kind = Tag(source);
                if (!string.IsNullOrEmpty(kind)) return (int)DriveSurfaces.From(kind);
                var world = car.TerrainWorld;
                if (world && source == world.Floor &&
                    world.TryGetTerrainSurface(result.point, out var key, out _, out _))
                    return (int)DriveSurfaces.FromTavda(key);
                return (int)DriveSurface.Dry;
            }
        }
    }
}
