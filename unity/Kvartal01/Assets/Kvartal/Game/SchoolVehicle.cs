#if KVARTAL_ONE_MAP
using Kvartal.DemoCompare.Contracts;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures
    {
        // Keep the two independent native solvers on the same school coordinate frame.
        RoadContact vehicle;
        int LeftHand => mode==1 ? 7 : 16;
        int RightHand => Hand;
        bool Arsa => mode==1;
        bool OnFeet => Pose.OnFeet;
        bool Down => Body.Down;
        int PlatePart => AimPart(false,true);
        internal int PartCount => markers.Length;
        float Mass => ConfiguredMass;
        Vector3 Forward => fitted.Forward;
        Vector3 PartPosition(int id) => Part(id).position;
        Vector3 PartVelocity(int id) => vehicle.velocity[id];
        Vector3 CarGrip;
        float CarCooldown,CarAirTime,CarGripTime,CarGripStrength;
        int CarHand;
        System.Random Reactions;
        static Vec3 Native(Vector3 v) => new Vec3(v.x,v.y,v.z);
        void CarAssist(int id,Vector3 value)
        {
            if (AllowAssist(id)) Require(Body.Assist(id,Local(PartPosition(id)),Native(Vector3.ClampMagnitude(value,30))));
        }
        void Damage(int id,float hurt,bool wound) => Require(Body.Damage(id,hurt,wound));
        void Knock(Vector3 velocity) => Require(Body.Knock(Native(velocity)));
        CarBox LocalBox(Vector3 centre,Quaternion q,Vector3 half,Vector3 speed,float mass) =>
            new CarBox(Local(centre),new Rotation(q.x,q.y,q.z,q.w),Native(half),Native(speed),mass);

        bool BeforeVehicleStep()
        {
            if (!injury.Adult) return false;
            var selected=owner.NearbyCar(PartPosition(0));
            TraceSelection(selected);
            if (!selected)
            {
                if (vehicle!=null) { Require(Body.Car(null)); vehicle=null; }
                return false;
            }
            if (vehicle==null || selected!=vehicle.body)
            {
                if (vehicle!=null) Require(Body.Car(null));
                vehicle=new RoadContact(this,selected);
                CarCooldown=CarAirTime=0;
                CarHand=-1;
                Reactions=new System.Random(347+roadId);
            }
            vehicle.ReadMotion();
            vehicle.Collide(this,1f/60);
            var boxes=vehicle.BoxesFor(this);
            Require(Body.Car(boxes));
            if(boxes!=null) VehicleSteps++;
            return boxes!=null;
        }

        internal int VehicleSteps {get;private set;}
        internal int SurfaceTicks {get;private set;}
        internal float Deepest {get;private set;}
        internal float PeakHeight {get;private set;}

        // Port of ArenaCar (PRs 391 and 402). The school pilot owns the car, cameras and controls.
        sealed class RoadContact
        {
            internal readonly Rigidbody body;
            readonly SchoolFixtures rig;
            readonly RoadImpactGate gate = new RoadImpactGate();

            void Trace(RoadContactOutcome outcome, int part = -1, Vector3 at = default,
                float closing = 0, float outward = 0, bool damage = false)
            {
                if (rig.roadTrace != null && rig.traceCar == body)
                    rig.RecordHull(outcome, part, at, closing, outward, damage);
            }
            long sampleTick;
            readonly Vector3[] last;
            internal readonly Vector3[] velocity;
            internal RoadContact(SchoolFixtures actor,Rigidbody car)
            {
                body=car;
                // PatrolVehicle.Build creates a taller hood and cabin than the arena Niva.
                if (car==actor.owner.PatrolBody)
                {
                    var shapes=car.GetComponents<BoxCollider>();
                    if (shapes.Length!=2) throw new System.InvalidOperationException("Patrol hull changed");
                    for(int i=0;i<2;i++) Shape[i]=(shapes[i].center,shapes[i].size*.5f);
                    var cap=Shape[1].centre.y+Shape[1].half.y;
                    var floor=Shape[0].centre.y-Shape[0].half.y;
                    BoxCentre=Vector3.up*((floor+cap)*.5f);
                    BoxHalf=new Vector3(Shape[0].half.x,(cap-floor)*.5f,Shape[0].half.z);
                }
                rig=actor;
                last=new Vector3[rig.PartCount];
                velocity=new Vector3[rig.PartCount];
                sampleTick=rig.Pose.Tick;
                for(int i=0;i<last.Length;i++) last[i]=rig.PartPosition(i);
            }
            internal void ReadMotion()
            {
                // Show publishes once per FixedUpdate, including frames with two native steps.
                long ticks=rig.Pose.Tick-sampleTick;
                if (ticks<=0) return;
                sampleTick=rig.Pose.Tick;
                for(int i=0;i<last.Length;i++)
                {
                    var p=rig.PartPosition(i);
                    velocity[i]=(p-last[i])*(60f/ticks);
                    last[i]=p;
                }
            }

            // Measure head, chest and pelvis centres against the oriented moving solids.
            internal void CheckPose()
            {
                if(!body || rig.CarHits==0) return;
                var inv=Quaternion.Inverse(body.rotation);
                rig.BodyTravel=Mathf.Max(rig.BodyTravel,(rig.PartPosition(rig.PlatePart)-rig.firstChest).magnitude);
                bool close=false;
                for(int i=0;i<3;i++)
                {
                    int id=i==0 ? 0 : i==1 ? rig.PlatePart : rig.AimPart(false,false);
                    var p=inv*(rig.PartPosition(id)-body.position);
                    foreach(var box in Shape)
                    {
                        var q=p-box.centre;
                        float depth=Mathf.Min(box.half.x-Mathf.Abs(q.x),
                            Mathf.Min(box.half.y-Mathf.Abs(q.y),box.half.z-Mathf.Abs(q.z)));
                        if(depth<-.23f) continue;
                        close=true;
                        rig.Deepest=Mathf.Max(rig.Deepest,depth);
                        rig.PeakHeight=Mathf.Max(rig.PeakHeight,p.y);
                    }
                }
                if(close) rig.SurfaceTicks++;
            }

            const float Near = 5.5f, Margin = .12f, Restitution = .1f;
            // What the fighters' engines meet: a low nose that takes the legs, and the cabin behind the hood.
            // One tall box would push a body down under the car instead of onto it.
            readonly (Vector3 centre, Vector3 half)[] Shape =
            {
                (new Vector3(0f, .625f, 0f), new Vector3(.79f, .355f, 1.765f)),
                (new Vector3(0f, 1.215f, -.425f), new Vector3(.74f, .235f, 1.075f))
            };
            readonly CarBox[] boxes = new CarBox[2];
            // The collider of the prefab.
            readonly Vector3 BoxCentre = new Vector3(0f, .86f, 0f), BoxHalf = new Vector3(.79f, .59f, 1.765f);
            // Before the fighter's step: its engine gets the car as moving boxes while it is close.
            public CarBox[] BoxesFor(SchoolFixtures actor)
            {
                var centre = body.position + body.rotation * BoxCentre;
                if (Vector3.ProjectOnPlane(actor.PartPosition(0) - centre, Vector3.up).sqrMagnitude > Near * Near) return null;
                var turn = body.rotation;
                var speed = body.linearVelocity;
                var from = Vector3.ProjectOnPlane(centre - actor.PartPosition(0), Vector3.up);
                // ARSA treats every moving box as a visible threat. Behind a standing actor,
                // supply the moving geometry without an incoming-velocity cue until contact.
                if (actor.Arsa && actor.OnFeet && actor.CarCooldown <= 0f &&
                    Vector3.Dot(actor.Forward, from.normalized) < -.25f)
                    speed = Vector3.zero;
                for (int i = 0; i < boxes.Length; i++)
                {
                    var center = body.position + turn * Shape[i].centre;
                    boxes[i] = actor.LocalBox(center, turn, Shape[i].half, speed, body.mass);
                }
                return boxes;
            }

            // Horizontal segment against a box expanded by the existing body margin.
            // Use the last entry plane, or the nearest face when already touching.
            static bool Sweep(Vector3 p, Vector3 half, Vector3 relative, float step, out float time,
                out Vector3 normal, out Vector3 contact)
            {
                normal = contact = default;
                time = 0;
                if (Mathf.Abs(p.y) > half.y + Margin) return false;
                float x = Mathf.Abs(p.x) - half.x - Margin, z = Mathf.Abs(p.z) - half.z - Margin;
                float vx = relative.x * Mathf.Sign(p.x), vz = relative.z * Mathf.Sign(p.z);
                if (x > 0 && vx <= 0 || z > 0 && vz <= 0) return false;
                float tx = x > 0 ? x / vx : 0, tz = z > 0 ? z / vz : 0;
                time = Mathf.Max(tx, tz);
                if (time > step) return false;
                bool side = tx == tz ? x > z : tx > tz;
                var q = p - relative * time;
                if (side ? Mathf.Abs(q.z) > half.z + Margin : Mathf.Abs(q.x) > half.x + Margin) return false;
                normal = side ? new Vector3(Mathf.Sign(p.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(p.z));
                contact = new Vector3(side ? normal.x * half.x : Mathf.Clamp(q.x, -half.x, half.x),
                    Mathf.Clamp(q.y, -half.y, half.y),
                    side ? Mathf.Clamp(q.z, -half.z, half.z) : normal.z * half.z);
                return true;
            }

            public void Collide(SchoolFixtures actor, float seconds)
            {
                var pelvis = actor.PartPosition(0);
                actor.CarCooldown = Mathf.Max(0f, actor.CarCooldown - seconds);

                var centre = body.position + body.rotation * BoxCentre;
                if ((pelvis - centre).sqrMagnitude > Near * Near)
                {
                    actor.CarHand = -1;
                    gate.Separate();
                    Trace(RoadContactOutcome.OutOfRange);
                    return;
                }
                var inverse = Quaternion.Inverse(body.rotation);
                UpdateGrip(actor, centre, seconds);
                BraceHands(actor, centre, inverse, seconds);
                // Sweep the two actual solids over the next chassis step. A hand sliding
                // along a door must not hide a closing bumper at another attached part.
                var turn = body.rotation;
                var linear = inverse * body.GetPointVelocity(centre);
                var angular = inverse * body.angularVelocity;
                var moved = inverse * velocity[0];
                float step = Time.fixedDeltaTime;
                int contactPart = -1;
                float first = float.PositiveInfinity, closing = 0, approach = 0;
                Vector3 touch = default, face = default, at = default;
                bool incoming = false, nearHull = false;
                // At equal arrival times retain the arena's palm priority.
                bool hands = actor.OnFeet && !actor.Down;
                for (int i = hands ? -2 : 0; i < last.Length; i++)
                {
                    if (hands && (i == actor.LeftHand || i == actor.RightHand)) continue;
                    int part = i == -2 ? actor.LeftHand : i == -1 ? actor.RightHand : i;
                    if (actor.PartDetached(part)) continue;
                    var local = inverse * (last[part] - centre);
                    if (Mathf.Abs(local.x) <= BoxHalf.x + Margin && Mathf.Abs(local.z) <= BoxHalf.z + Margin)
                        nearHull = true;
                    var speed = linear + Vector3.Cross(angular, local);
                    foreach (var box in Shape)
                    {
                        var offset = box.centre - BoxCentre;
                        if (!Sweep(local - offset, box.half, speed - moved, step, out var time, out var normal, out var surface))
                            continue;
                        surface += offset;
                        float outwardSpeed = Vector3.Dot(linear + Vector3.Cross(angular, surface), normal);
                        float relative = outwardSpeed - Vector3.Dot(moved, normal);
                        bool valid = RoadImpactGate.Approaching(relative, outwardSpeed);
                        if (incoming && !valid) continue;
                        if (incoming == valid && time >= first) continue;
                        first = time;
                        incoming = valid;
                        contactPart = part;
                        touch = local;
                        at = surface;
                        face = normal;
                        closing = relative;
                        approach = outwardSpeed;
                    }
                }
                if (contactPart < 0)
                {
                    // Keep the latch as long as the actor rides above or lies under the hull.
                    if (!nearHull) gate.Separate();
                    else if (actor.Pose.Grounded) gate.UnderCar();
                    Trace(RoadContactOutcome.NoOverlap);
                    return;
                }
                var outward = turn * face;
                var decision = gate.Decide(actor.Pose.Grounded, actor.CarCooldown > 0f, closing, approach);
                if (decision != RoadContactOutcome.Accepted)
                {
                    Trace(decision, contactPart, touch, closing, approach);
                    if (decision == RoadContactOutcome.AlreadyHit || decision == RoadContactOutcome.Cooldown)
                        actor.CarCooldown = 1f;
                    return;
                }
                actor.CarCooldown = 1f;

                var point = centre + turn * at;
                float mass = actor.Mass;
                float impulse = body.mass * mass / (body.mass + mass) * closing * (1f + Restitution);
                body.AddForceAtPosition(-outward * impulse, point, ForceMode.Impulse);
                body.GetComponent<NivaPilotCar>()?.NativeImpact(point,-outward,impulse*actor.owner.Arena.carDent);

                float hurt = SandboxRules.CarDamage(closing, body.mass, actor.owner.Arena.carDamage);
                bool applyDamage = hurt > 0f && !actor.Down;
                if (applyDamage) actor.Damage(contactPart, hurt, false);
                Trace(RoadContactOutcome.Accepted, contactPart, touch, closing, approach, applyDamage);
                // Knock takes a velocity, not the chassis impulse. Leave tangential
                // sliding and continued support to the native moving boxes.
                actor.Knock(outward * closing);
                actor.CarAirTime = .58f;
                if (!actor.Down && closing >= 3.5f && closing < 16f && actor.Reactions.NextDouble() < .34)
                    StartGrip(actor, centre, inverse, at, face);
                else if (actor.Arsa && closing >= 6.5f && actor.Reactions.NextDouble() < .32)
                {
                    // Transfer part of the collision into rotation. Off-axis contact rolls to that side.
                    var spin = Vector3.ClampMagnitude(outward * (closing * 1.9f), 24f);
                    actor.CarAssist(0, spin + Vector3.up * 10f);
                    actor.CarAssist(actor.PlatePart, -spin + Vector3.up * 12f);
                }
                actor.Impact(contactPart,hurt,outward,impulse);
                if (actor.CarHits++==0) actor.firstChest=actor.PartPosition(actor.PlatePart);
                if (actor.RoadUnit) actor.owner.RecordImpact(actor.Engine,closing);
                Debug.Log(System.FormattableString.Invariant($"KV-ROAD HIT id={actor.roadId} engine={actor.backend.BackendId} car={body.name} speed={closing:F2} impulse={impulse:F1} part={contactPart} hp={actor.Life:F1}"));
            }

            void BraceHands(SchoolFixtures actor, Vector3 centre, Quaternion inverse, float seconds)
            {
                if (!actor.CanWalk || actor.CarCooldown > 0f || actor.CarHand >= 0) return;
                var chest = inverse * (actor.PartPosition(actor.PlatePart) - centre);
                var face = Face(chest);
                var outward = body.rotation * face;
                float closing = Vector3.Dot(body.linearVelocity - actor.PartVelocity(0), outward);
                if (closing < .5f || closing > 12f || Vector3.Dot(actor.Forward, -outward) < .25f) return;
                var edge = Edge(chest, face);
                float distance = Vector3.Dot(chest - edge, face);
                if (distance < 0f || distance > .78f) return;
                var side = inverse * Vector3.Cross(Vector3.up, outward);
                for (int i = 0; i < 2; i++)
                {
                    int hand = i == 0 ? actor.LeftHand : actor.RightHand;
                    if (!actor.UsableHand(hand)) continue;
                    var pad = Edge(edge + side * (i == 0 ? .20f : -.20f), face) + face * .105f;
                    var target = centre + body.rotation * pad;
                    GuideHand(actor, hand, target, seconds, .7f, outward);
                    if (Vector3.Distance(actor.PartPosition(hand), target) < .14f)
                        actor.CarAssist(actor.PlatePart, outward * Mathf.Min(4f, closing * 1.1f));
                }
            }

            void StartGrip(SchoolFixtures actor, Vector3 centre, Quaternion inverse, Vector3 contact, Vector3 face)
            {
                var edge = Edge(contact, face);
                edge.y = .13f;
                var left = inverse * (actor.PartPosition(actor.LeftHand) - centre);
                var right = inverse * (actor.PartPosition(actor.RightHand) - centre);
                actor.CarHand = (left - edge).sqrMagnitude < (right - edge).sqrMagnitude ? actor.LeftHand : actor.RightHand;
                if (!actor.UsableHand(actor.CarHand))
                    actor.CarHand = actor.CarHand == actor.LeftHand ? actor.RightHand : actor.LeftHand;
                if (!actor.UsableHand(actor.CarHand)) { actor.CarHand = -1; return; }
                actor.CarGrip = edge + face * .10f;
                actor.CarGripTime = .20f + .47f * (float)actor.Reactions.NextDouble();
                actor.CarGripStrength = .65f + .65f * (float)actor.Reactions.NextDouble();
            }

            void UpdateGrip(SchoolFixtures actor, Vector3 centre, float seconds)
            {
                if (actor.CarAirTime > 0f)
                {
                    actor.CarAirTime -= seconds;
                    if (actor.Arsa && !actor.OnFeet && actor.CarHand < 0)
                    {
                        var chest = actor.PartVelocity(actor.PlatePart);
                        actor.CarAssist(actor.LeftHand, Vector3.ClampMagnitude(chest - actor.PartVelocity(actor.LeftHand), 5f) * .32f);
                        actor.CarAssist(actor.RightHand, Vector3.ClampMagnitude(chest - actor.PartVelocity(actor.RightHand), 5f) * .32f);
                    }
                }
                if (actor.CarHand >= 0 && !actor.UsableHand(actor.CarHand)) actor.CarHand = -1;
                if (actor.CarHand < 0) return;
                actor.CarGripTime -= seconds;
                var target = centre + body.rotation * actor.CarGrip;
                var hand = actor.PartPosition(actor.CarHand);
                var speed = body.GetPointVelocity(target) - actor.PartVelocity(actor.CarHand);
                if (actor.CarGripTime <= 0f || actor.Down || Vector3.Distance(target, hand) > .58f * actor.CarGripStrength ||
                    speed.sqrMagnitude > 105f * actor.CarGripStrength)
                {
                    actor.CarHand = -1;
                    return;
                }
                GuideHand(actor, actor.CarHand, target, seconds, actor.CarGripStrength, Vector3.zero);
            }

            void GuideHand(SchoolFixtures actor, int hand, Vector3 goal, float seconds, float strength, Vector3 normal)
            {
                var error = goal - actor.PartPosition(hand);
                if (error.sqrMagnitude > .85f * .85f) return;
                var relative = body.GetPointVelocity(goal) - actor.PartVelocity(hand);
                // Chase the contact point with a bounded spring. Once the palm is at the
                // surface, only an attached grip can pull it inward.
                var force = 66f * error + 9f * relative;
                if (normal != Vector3.zero && Vector3.Dot(error, normal) > 0f)
                    force += normal * Mathf.Max(0f, -Vector3.Dot(force, normal));
                var impulse = Vector3.ClampMagnitude(force * (strength * seconds), 5.5f);
                actor.CarAssist(hand, impulse);
                if (error.sqrMagnitude < .13f * .13f)
                    body.AddForceAtPosition(-impulse, goal, ForceMode.Impulse);
            }

            Vector3 Face(Vector3 local) =>
                Mathf.Abs(local.x) / BoxHalf.x > Mathf.Abs(local.z) / BoxHalf.z
                    ? new Vector3(Mathf.Sign(local.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(local.z));

            Vector3 Edge(Vector3 local, Vector3 face) =>
                new Vector3(face.x == 0f ? Mathf.Clamp(local.x, .06f-BoxHalf.x, BoxHalf.x-.06f) : face.x * BoxHalf.x,
                    .105f,
                    face.z == 0f ? Mathf.Clamp(local.z, .065f-BoxHalf.z, BoxHalf.z-.065f) : face.z * BoxHalf.z);
        }
    }
}
#endif
