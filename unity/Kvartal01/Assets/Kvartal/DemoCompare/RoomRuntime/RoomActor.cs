using System;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.BackendArsa;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.DemoCompare.Contracts;
using UnityEngine;
using DisplayPose = Kvartal.DemoCompare.ActorView.PartPose;

namespace Kvartal.DemoCompare.RoomRuntime
{
    internal sealed class RoomActor : IDisposable
    {
        readonly IRoomBackend backend;
        readonly ArsaBackend arsa;
        readonly OpenBackend delirium;
        readonly PoseSource source;
        readonly DemoSession simulation;
        readonly DisplayPose[] parts;
        readonly Vector3[] velocity;
        readonly Transform root;
        readonly Vector3 offset;
        readonly ArsaModelView model;
        readonly RoomHitFeedback feedback;
        readonly int[] wounds;
        readonly ISandboxBody sandbox;
        Quaternion heading = Quaternion.identity, inverseHeading = Quaternion.identity;
        Vector3 braceAgainst;
        float braceTime;
        int reachPart = -1, freeHand;
        float reachTime;
        public readonly System.Random Reactions;

        public string Revision { get; private set; }
        public string Name => root.name;
        public string HudName { get; }
        public int PlatePart => model.PlatePart;
        public bool Armored { get; }
        public bool Arsa => arsa != null;
        public float Mass { get; }
        public float Health => sandbox.Health;
        public bool Down => sandbox.Down;
        // The arena car's memory of this fighter.
        public Vector3 LastPelvis;
        public float CarCooldown;
        public bool CarTracked;
        public int CarHand = -1;
        public Vector3 CarGrip;
        public float CarGripTime, CarGripStrength, CarAirTime;
        // Set when the engine could not go on with these settings; the fighter stays where it was.
        public bool Broken;

        // tuning null: the engine's own fighter, as in the two-fighter room.
        public RoomActor(Transform parent, string label, GameObject skin, Vector3 place, bool armored, int tickRate,
            OpenSdk open, RoomHitFeedback.Shared effects, BodyTuning tuning = null, int reactionSeed = 0,
            float yaw = 0f, int uniform = 0)
        {
            if (open == null) backend = arsa = new ArsaBackend();
            else backend = delirium = new OpenBackend(open);
            source = arsa != null ? PoseSource.Arsa : PoseSource.Open;
            parts = new DisplayPose[NativePoseMap.Count(source)];
            velocity = new Vector3[parts.Length];
            wounds = new int[parts.Length];
            sandbox = (ISandboxBody)backend;
            Armored = armored;
            HudName = label.Replace(" armored ", " A").Replace(" civilian ", " C");
            Mass = tuning?.mass ?? 75f;
            offset = place;
            Reactions = new System.Random(reactionSeed);
            root = new GameObject(label).transform;
            root.SetParent(parent, false);
            simulation = new DemoSession(backend);
            try
            {
                var scenario = arsa != null ? ArsaBackend.Flat : OpenBackend.Flat;
                var profile = arsa != null ? ArsaBackend.Standard : OpenBackend.Lead;
                Require(simulation.Init(new SessionConfig(tickRate, 0, scenario, profile, label)));
                ReadPose();
                model = new ArsaModelView(skin, root, source, parts, offset, armored, protectPose: true);
                if (uniform != 0) model.TintUniform(uniform);
                feedback = new RoomHitFeedback(root, effects);
                if (arsa != null)
                {
                    // Verify the ARSA bridge has the read-only query required for two actors.
                    Require(Probe(offset + new Vector3(0, 1.39f, 3), offset + new Vector3(0, 1.39f, 0)));
                }
                // Last: the model and the check above need the engine's own rest pose.
                if (tuning != null)
                {
                    heading = Quaternion.Euler(0f, yaw, 0f);
                    inverseHeading = Quaternion.Inverse(heading);
                    Require(sandbox.Tune(tuning));
                    ReadPose();
                    model.Present(parts);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        Reply stepped;

        // The engine's step alone: safe on any thread, one thread per fighter.
        public void Simulate() => stepped = simulation.Step(simulation.Tick + 1);

        // The rest of the step, on the main thread.
        public void Settle(bool car)
        {
            Require(stepped);
            Require(sandbox.AfterStep());
            if (car) Require(sandbox.CarHit());
        }

        public void Present()
        {
            ReadPose();
            model.Present(parts);
        }

        public Reply Probe(Vector3 from, Vector3 to) => backend.Probe(Local(from), Local(to));

        public Vector3 PartPosition(int id) => parts[id].Position;
        public Vector3 PartVelocity(int id) => velocity[id];
        public int LeftHand => Arsa ? 7 : 16;
        public int RightHand => Arsa ? 10 : 20;
        public int LeftFoot => Arsa ? 13 : 3;
        public int RightFoot => Arsa ? 16 : 6;
        public bool OnFeet => parts[0].Position.y > .69f &&
            Mathf.Min(parts[LeftFoot].Position.y, parts[RightFoot].Position.y) < .22f;
        public Vector3 Forward => model.Forward;

        public VisualSlot Slot(int id) =>
            NativePoseMap.TrySlot(source, id, out var slot) ? slot : VisualSlot.AnchorOnly;

        public void Damage(int part, float amount, bool wound) => Require(sandbox.Damage(part, amount, wound));

        public void Car(CarBox[] boxes) => Require(sandbox.Car(boxes));

        public void Knock(Vector3 motion) => Require(sandbox.Knock(LocalDirection(motion)));

        public void React(int part, float damage, Vector3 direction)
        {
            Require(sandbox.React(part, damage, LocalDirection(direction)));
            reachPart = -1;
            bool lowerLeg = part == 2 || part == 3 || part == 5 || part == 6;
            if (!Arsa && !Down && OnFeet && (part >= 13 || lowerLeg))
            {
                reachPart = part;
                freeHand = lowerLeg ? (part < 4 ? LeftHand : RightHand)
                    : (part <= LeftHand ? RightHand : LeftHand);
                reachTime = .38f + .20f * (float)Reactions.NextDouble();
            }
        }

        public void WoundReachStep(float seconds)
        {
            if (reachPart < 0) return;
            reachTime -= seconds;
            if (reachTime <= 0f || Down || !OnFeet || CarCooldown > 0f)
            {
                reachPart = -1;
                return;
            }
            var shoulder = parts[freeHand - 2].Position;
            var elbow = parts[freeHand - 1].Position;
            var hand = parts[freeHand].Position;
            var target = parts[reachPart].Position + Forward * .10f;
            float reach = Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, hand);
            if (Vector3.Distance(shoulder, target) > reach + .045f)
            {
                reachPart = -1;
                return;
            }
            var error = target - hand;
            var relative = velocity[reachPart] - velocity[freeHand];
            var force = Vector3.ClampMagnitude(error * 36f + relative * 4f, 53f);
            Assist(freeHand, force * (seconds * Mathf.Clamp01(reachTime * 5f)));
        }

        public void Assist(int part, Vector3 impulse)
        {
            if (impulse.sqrMagnitude < .0001f) return;
            Require(sandbox.Assist(part, Local(parts[part].Position), LocalDirection(Vector3.ClampMagnitude(impulse, 30f))));
        }

        public void Brace(Vector3 towardHit)
        {
            if (!Armored || !OnFeet || Down) return;
            braceAgainst = Vector3.ProjectOnPlane(towardHit, Vector3.up).normalized;
            braceTime = .45f + .18f * (float)Reactions.NextDouble();
        }

        public void BraceStep(float seconds)
        {
            if (braceTime <= 0f) return;
            braceTime -= seconds;
            if (!OnFeet || Down || CarCooldown > 0f)
            {
                braceTime = 0f;
                return;
            }
            var feet = (parts[LeftFoot].Position + parts[RightFoot].Position) * .5f;
            var pelvis = parts[0].Position;
            var chest = parts[PlatePart].Position;
            float weight = Mathf.Clamp01(braceTime * 8f);
            var support = Vector3.ProjectOnPlane(feet + braceAgainst * .07f - pelvis, Vector3.up);
            var sway = Vector3.ProjectOnPlane(velocity[0], Vector3.up);
            Assist(0, (support * 19f - sway * 3.1f) * (Mass * seconds * weight));
            var stance = Vector3.ProjectOnPlane(parts[RightFoot].Position - parts[LeftFoot].Position, Vector3.up);
            var spread = stance.normalized * Mathf.Clamp((.32f - stance.magnitude) * 5f, 0f, 1f) * weight;
            Assist(LeftFoot, -spread);
            Assist(RightFoot, spread);
            // Lower the hips slightly, and let the chest lean into the load.
            float crouch = Mathf.Clamp((pelvis.y - feet.y - .73f) * 12f, 0f, 1.5f);
            var lean = Vector3.ProjectOnPlane(pelvis + braceAgainst * .12f - chest, Vector3.up);
            Assist(PlatePart, (lean * 12f - Vector3.up * crouch) * (Mass * seconds * weight));
        }

        public CarBox LocalBox(Vector3 center, Quaternion rotation, Vector3 half, Vector3 motion, float mass)
        {
            var q = inverseHeading * rotation;
            return new CarBox(Local(center), new Rotation(q.x, q.y, q.z, q.w),
                new Vec3(half.x, half.y, half.z), LocalDirection(motion), mass);
        }

        public Reply Shove(long serial, Vector3 from, Vector3 to, float strength) =>
            simulation.Contact(Command(serial, from, to, strength));

        public Reply Strike(long serial, Vector3 from, Vector3 to, float strength, int part, Vector3? platePoint)
        {
            var command = Command(serial, from, to, strength);
            Vec3? localPlate = platePoint.HasValue ? Local(platePoint.Value) : (Vec3?)null;
            return arsa != null ? arsa.Strike(command, part, localPlate) : delirium.Strike(command, part, localPlate);
        }

        public Reply BeginGrab(Vector3 from, Vector3 to) => backend.BeginGrab(Local(from), Local(to));

        public void MoveGrab(Vector3 target) => Require(backend.MoveGrab(Local(target)));

        public void EndGrab() => Require(backend.EndGrab());

        public Transform Anchor(int id) => model.Anchor(id);

        public int PartCount => parts.Length;
        public Renderer[] Renderers => model.Renderers;
        public bool TryFacingPoint(int part, Vector3 eye, out Vector3 point) => model.TryFacingPoint(part, eye, out point);

        public Vector3 World(Vec3 p) => heading * new Vector3(p.X, p.Y, p.Z) + offset;

        public bool TrySkin(Vector3 from, Vector3 direction, float max, out SkinHit hit)
        {
            long began = HitProfile.Start();
            bool found = model.TrySkin(from, direction, max, out hit);
            HitProfile.Add("skin rays", began);
            return found;
        }

        // The torso impulse (plate and vest) is refused far from the chest or behind another native part.
        public bool TorsoReachable(Vector3 from, Vector3 point)
        {
            if ((point - parts[PlatePart].Position).sqrMagnitude > .36f * .36f) return false;
            var reply = Probe(from, point - (point - from).normalized * .004f);
            if (reply.Status == Status.Miss) return true;
            Require(reply);
            return reply.Event.Value.PartId == PlatePart;
        }

        // Native hit volumes are thinner than the visible body. Keep the shot direction and move the
        // segment only as far towards the struck part as the engine needs to register that part.
        // If another part covers it, use the part nearest to the visible point.
        public bool TryAim(Vector3 from, Vector3 to, Vector3 visible, int wanted,
            out Vector3 aimFrom, out Vector3 aimTo, out int part)
        {
            var direction = (to - from).normalized;
            var order = new int[parts.Length];
            var distance = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                order[i] = i;
                distance[i] = i == wanted ? -1f : (parts[i].Position - visible).sqrMagnitude;
            }
            Array.Sort(distance, order);
            foreach (int id in order)
            {
                var shift = parts[id].Position - from;
                shift -= direction * Vector3.Dot(shift, direction);
                for (int step = 0; step <= 4; step++)
                {
                    aimFrom = from + shift * (step * .25f);
                    aimTo = to + shift * (step * .25f);
                    var reply = Probe(aimFrom, aimTo);
                    if (reply.Status == Status.Miss) continue;
                    Require(reply);
                    if (reply.Event.Value.PartId != id) continue;
                    part = id;
                    return true;
                }
            }
            aimFrom = from;
            aimTo = to;
            part = -1;
            return false;
        }

        public void ShowHit(Vector3 point, Vector3 normal, bool plate) => feedback.Play(point, normal, plate);

        // Returns the number of wounds this part now carries.
        public int Wound(SkinHit hit, Vector3 direction, bool through, HivemindPool hive = null)
        {
            feedback.Bleed(model, hit, direction, through, hive);
            return ++wounds[hit.Part];
        }

        public int WoundCount
        {
            get
            {
                int total = 0;
                foreach (var count in wounds) total += count;
                return total;
            }
        }

        public void UpdateFeedback() => feedback?.Draw();

        ContactCommand Command(long serial, Vector3 from, Vector3 to, float strength) =>
            new ContactCommand(simulation.Epoch, simulation.Tick, serial, Local(from), Local(to), strength);

        Vec3 Local(Vector3 p) => LocalDirection(p - offset);

        Vec3 LocalDirection(Vector3 p)
        {
            p = inverseHeading * p;
            return new Vec3(p.x, p.y, p.z);
        }

        void ReadPose()
        {
            Require(simulation.Snapshot(out var snapshot));
            if (snapshot.Parts.Count != parts.Length)
                throw new InvalidOperationException("DemoCompare: Incomplete dummy snapshot.");
            for (int i = 0; i < parts.Length; i++)
            {
                var part = snapshot.Parts[i];
                var p = part.Position;
                if (part.PartId != i || !part.Orientation.HasValue)
                    throw new InvalidOperationException("DemoCompare: Missing pose for a dummy body part.");
                var r = part.Orientation.Value;
                var next = World(p);
                velocity[i] = (next - parts[i].Position) * 60f;
                parts[i] = new DisplayPose(part.PartId, next, heading * new Quaternion(r.X, r.Y, r.Z, r.W));
            }
            Revision = snapshot.Revision;
        }

        public void Dispose()
        {
            if (root)
            {
                root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(root.gameObject);
            }
            try { feedback?.Dispose(); }
            finally
            {
                var reply = simulation.Dispose();
                if (reply.Status == Status.Failed || reply.Status == Status.Unavailable) Require(reply);
            }
        }

        internal static void Require(Reply reply)
        {
            if (!reply.Ok) throw new InvalidOperationException(reply.Reason);
        }
    }
}
