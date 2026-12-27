using System;
using System.Collections.Generic;
using System.Linq;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoReactions;
using UnityEngine;

namespace Kvartal.OfficerImpactLab
{
    public interface IOfficerLabMotion
    {
        int PassiveSteps { get; }
        float GripBeforeIkCm { get; }
        float GripAfterIkCm { get; }
        void RestoreClipPose();
        void BeforePhysics();
        void AfterPhysics();
    }

    public sealed class OfficerLabStage : IDisposable
    {
        const float GoalHeight = 1.62f;
        const float Friction = .65f;
        const float SoleTolerance = .018f;
        const float BulletSpeed = 84;
        const float ShotDistance = .7f;

        readonly GameObject room;
        readonly BoxCollider floor, block, leftFoot, rightFoot, chest, pelvisBody;
        readonly Transform start, cover, observer, pelvis, wrist, rightWrist;
        readonly Rigidbody[] parts;
        readonly OfficerFootContact leftContact, rightContact;
        readonly BulletSimulator bullets = new BulletSimulator();
        readonly UnityBulletWorld world = new UnityBulletWorld();
        readonly PhysicsMaterial surface;
        PhysicsMaterial rifleMaterial;
        public PhysicsMaterial RifleMaterial => rifleMaterial ??= new PhysicsMaterial("I-13 rifle")
        {
            dynamicFriction = .16f, staticFriction = .21f, bounciness = 0,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };
        readonly IDisposable actorHit;
        int riseHitTick, roundIndex;
        bool observe;
        OfficerBalance balance;
        readonly OfficerRiseGrip riseGrip;
        float rawRiseGap;
        public bool Active { get; private set; }

        internal void Contact(string part, ContactPoint contact, bool onBlock)
        {
            if (balance != null) balance.Contact(part, contact, onBlock);
            else if (onBlock && observe) Add("contact", "block", part, point: contact.point, vector: contact.normal);
        }
        string lastMode;
        IOfficerLabMotion motion;

        public SwatActor Actor { get; }
        public OfficerTrial Trial { get; private set; }
        public int Tick { get; private set; }
        public float ActualPhase { get; private set; }
        public Frame Last { get; private set; }
        public bool Complete => Tick > Trial.EndTick;
        public float Mass { get; }
        public Rigidbody ChestBody => chest.attachedRigidbody;
        public Vector3 AimPoint => observer.position - Vector3.up * .22f;
        public Vector3 Grip => Actor.Rig.Rifle.TransformPoint(Actor.Rig.Profile.leftWrist);
        public readonly List<Entry> Events = new List<Entry>();

        public struct Frame
        {
            public int Tick, Dynamic, Hits, Marks, Rounds;
            public double Hp;
            public float RawLeftGap, Aim, Crouch, Speed, LeftGap, RightGap, LeftDepth, RightDepth;
            public float GripBeforeIkCm, GripAfterIkCm;
            public string Mode;
            public bool RiseIK, GripRequired, LeftGround, RightGround, LeftBlock, RightBlock;
            public Vector3 Root, Pelvis, PhysicalPelvis, LeftFoot, RightFoot, Wrist, Grip, RightWrist, RightGrip, Muzzle, Axis;
        }

        public struct Entry
        {
            public int Tick;
            public string Kind, Detail, Part;
            public double Damage, Hp;
            public Vector3 Point, Vector;
            public float Angle;
            public bool Flag;
        }

        public OfficerLabStage(Transform host, GameObject prefab = null)
        {
            room = new GameObject("I-13 · stage");
            room.transform.SetParent(host, false);
            surface = new PhysicsMaterial("I-13 0.65")
            {
                dynamicFriction = Friction, staticFriction = Friction, bounciness = 0,
                frictionCombine = PhysicsMaterialCombine.Average
            };

            floor = Box("Floor", new Vector3(0, -.10f, 0), new Vector3(12, .2f, 12));
            block = Box("Low block", default, OfficerTrial.BlockSize);
            block.gameObject.SetActive(false);

            start = Marker("Start", Vector3.zero);
            cover = Marker("Aiming position", Vector3.zero);
            observer = Marker("AI target", new Vector3(0, GoalHeight, 5));
            world.mask = 1 | (1 << 9);
            prefab = prefab != null ? prefab : Resources.Load<GameObject>("D2Officer");
            if (prefab == null) throw new InvalidOperationException("Failed to import D2Officer.");
            Actor = UnityEngine.Object.Instantiate(prefab, room.transform).GetComponent<SwatActor>();
            Actor.Bind(start, cover, observer, bullets);
            parts = Actor.GetComponentsInChildren<SwatSegment>().Select(segment => segment.GetComponent<Rigidbody>()).ToArray();
            Mass = parts.Sum(rb => rb.mass);
            pelvisBody = BodyBox("Bip01 Pelvis");
            chest = BodyBox("Bip01 Spine2");
            leftFoot = BodyBox("Bip01 L Foot");
            rightFoot = BodyBox("Bip01 R Foot");
            foreach (var part in parts)
                if (part != leftFoot.attachedRigidbody && part != rightFoot.attachedRigidbody)
                    Listen(part.GetComponent<Collider>());
            leftContact = Listen(leftFoot);
            rightContact = Listen(rightFoot);
            pelvis = Actor.Rig.Bone("Bip01 Pelvis");
            wrist = Actor.Rig.Bone("Bip01 L Hand");
            rightWrist = Actor.Rig.Bone("Bip01 R Hand");
            riseGrip = new OfficerRiseGrip(Actor.Rig);
            actorHit = GameEvents.Subscribe<ActorHit>(hit =>
            {
                if (observe && ReferenceEquals(hit.Actor, Actor)) Hit(hit.Info);
            });
            bullets.Discharged += Discharged;
        }

        public BoxCollider Floor => floor;
        public BoxCollider Block => block;

        public void UseMotion(IOfficerLabMotion candidate)
        {
            motion = candidate ?? throw new ArgumentNullException(nameof(candidate));
            Actor.Body.ExternalMotion = true;
            Last = Read();
        }

        BoxCollider BodyBox(string name) =>
            parts.Single(rb => rb.name == "D2 " + name).GetComponent<BoxCollider>();

        Transform Marker(string name, Vector3 position)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(room.transform, false);
            marker.position = position;
            return marker;
        }

        BoxCollider Box(string name, Vector3 position, Vector3 size)
        {
            var shape = Marker(name, position).gameObject.AddComponent<BoxCollider>();
            shape.size = size;
            shape.sharedMaterial = surface;
            return shape;
        }

        internal OfficerFootContact Listen(Collider foot)
        {
            var receiver = foot.gameObject.AddComponent<OfficerFootContact>();
            receiver.Stage = this;
            receiver.Floor = floor;
            receiver.Block = block;
            return receiver;
        }

        public void Reset(OfficerTrial trial, bool active = false, float lateral = 0)
        {
            Trial = trial ?? throw new ArgumentNullException(nameof(trial));
            balance?.Dispose();
            balance = null;
            Active = active && trial.Id.StartsWith("B50", StringComparison.Ordinal);
            observe = false;
            bullets.Clear();
            Actor.ResetActor();
            riseHitTick = -1;
            roundIndex = 0;
            block.gameObject.SetActive(trial.Blocked);
            block.transform.position = trial.BlockCenter + Vector3.right * lateral;
            block.size = trial.Size;
            leftContact.Clear();
            rightContact.Clear();
            ActualPhase = -1;
            if (trial.Gameplay)
            {
                // Reach an authored peek through the real AI before the recorded pre-roll.
                for (int i = 0; i < 180 && Actor.Aim < .99f; ++i) GameStep();
                if (Actor.Aim < .99f) throw new InvalidOperationException("D2 did not enter the aiming stance.");
            }
            else
            {
                int priming = 60;
                if (trial.Walk)
                {
                    float cyclesPerTick = OfficerTrial.WalkSpeed * OfficerTrial.Step / Actor.Rig.Profile.walkStride;
                    priming = Mathf.RoundToInt((1 + trial.Phase) / cyclesPerTick);
                    ActualPhase = Mathf.Repeat(priming * cyclesPerTick, 1);
                    Actor.transform.position = Vector3.back * (priming * OfficerTrial.WalkSpeed * OfficerTrial.Step);
                }
                for (int i = OfficerTrial.PreRoll; i < priming; ++i) PoseStep();
                Physics.SyncTransforms();
            }
            Events.Clear();
            observe = true;
            Tick = -OfficerTrial.PreRoll;
            Last = Read();
            lastMode = Last.Mode;
        }

        void PoseStep()
        {
            float speed = Trial.Walk ? OfficerTrial.WalkSpeed : 0;
            Actor.transform.position += Vector3.forward * (speed * OfficerTrial.Step);
            Actor.Rig.Pose(OfficerTrial.Step, speed, 0, 0, 1, 0);
            Actor.Body.Tick(OfficerTrial.Step);
        }

        void GameStep()
        {
            Actor.Tick(OfficerTrial.Step);
            Physics.SyncTransforms();
            bullets.Step(OfficerTrial.Step, world);
            Physics.Simulate(OfficerTrial.Step);
        }

        public Frame Advance()
        {
            if (Complete) throw new InvalidOperationException("Take complete.");
            motion?.RestoreClipPose();
            leftContact.Clear();
            rightContact.Clear();
            Physics.SyncTransforms();
            if (Trial.Gameplay) RunGameInput();
            else
            {
                if (Tick == 0) RunBalanceInput();
                PoseStep();
                Physics.SyncTransforms();
                Simulate();
            }

            Last = Read();
            if (Last.Mode != lastMode)
            {
                Add("mode", lastMode + ">" + Last.Mode, point: Last.Pelvis, vector: Last.Root);
                lastMode = Last.Mode;
            }
            Tick++;
            return Last;
        }

        void RunBalanceInput()
        {
            var rb = ChestBody;
            var point = rb.transform.TransformPoint(OfficerTrial.LocalPoint);
            bool clear = !Trial.Blocked || !parts.Any(rbPart =>
                Depth(rbPart.GetComponent<Collider>(), block) > 0);
            if (Trial.Impulse == 0) Add("input", "control", point: point, flag: clear);
            else
            {
                // Unity ignores forces on kinematic bodies. Leave D2 in its authored mode.
                if (!rb.isKinematic)
                {
                    Vector3 before = rb.GetAccumulatedForce(OfficerTrial.Step);
                    rb.AddForceAtPosition(Trial.ImpulseVector, point, ForceMode.Impulse);
                    Vector3 applied = (rb.GetAccumulatedForce(OfficerTrial.Step) - before) * OfficerTrial.Step;
                    Add("impulse", "balance", "chest", point: point, vector: applied);
                }
                Add("input", rb.isKinematic ? "ignored_kinematic" : "applied", "chest",
                    point: point, vector: Trial.ImpulseVector, flag: clear);
            }
        }

        void RunGameInput()
        {
            if (Tick == 0 && Trial.HitTicks.Length == 0) Add("input", "control_game");
            if (Trial.RepeatOnRise && riseHitTick < 0 && Actor.Body.Rising) riseHitTick = Tick + 18;
            bool scheduled = roundIndex < Trial.HitTicks.Length && Tick == Trial.HitTicks[roundIndex];
            if (scheduled || Tick == riseHitTick && Trial.RepeatOnRise && Tick >= 0)
            {
                if (scheduled) roundIndex++;
                var target = chest.transform.TransformPoint(chest.center);
                var direction = Actor.transform.forward;
                var origin = target - direction * ShotDistance;
                Add("input", Actor.Body.Rising ? "rifle_during_rise" : "rifle", damage: Trial.Damage,
                    point: origin, vector: direction * BulletSpeed);
                bullets.Fire(UnityAxes.ToCore(origin), UnityAxes.ToCore(direction * BulletSpeed),
                    1, 0, Trial.Damage, "rifle", true);
            }
            balance?.BeforeActor();
            Actor.Tick(OfficerTrial.Step);
            if (balance != null && !Actor.Body.Down)
            {
                balance.Dispose();
                balance = null;
                if (Actor.Body.Rising && Trial.Blocked) PlaceRiseBeforeBlock();
            }
            if (Active && Actor.Body.Rising)
            {
                rawRiseGap = Vector3.Distance(wrist.position, Grip);
                riseGrip.Apply();
            }
            Physics.SyncTransforms();
            int hitsBefore = Actor.Body.HitCount;
            bool downBefore = Actor.Body.Down;
            bullets.Step(OfficerTrial.Step, world);
            if (hitsBefore != Actor.Body.HitCount)
            {
                Add("decision", downBefore ? "already_down" : Actor.Body.Down ? "fall" :
                    Actor.Body.Staggered ? "stagger" : "flinch");
                // PhysX exposes force converted to this step's acceleration input. Multiplying
                // by dt recovers the accumulated net impulse, including the stock fall forces.
                foreach (var rb in parts)
                {
                    if (rb.isKinematic) continue;
                    var impulse = rb.GetAccumulatedForce(OfficerTrial.Step) * OfficerTrial.Step;
                    if (impulse.sqrMagnitude > .000001f) Add("impulse", "net", rb.name,
                        point: rb.worldCenterOfMass, vector: impulse);
                }
            }
            if (Active && Actor.IsAlive && Actor.Body.Down && balance == null)
                balance = new OfficerBalance(this, parts);
            balance?.PoseWeapon();
            balance?.Drive();
            Simulate();
        }

        void Simulate()
        {
            motion?.BeforePhysics();
            int count = motion?.PassiveSteps ?? 1;
            for (int i = 0; i < count; ++i) Physics.Simulate(OfficerTrial.Step / count);
            motion?.AfterPhysics();
        }

        void PlaceRiseBeforeBlock()
        {
            // The B50 lane runs along +Z. D2 normally stands over the fallen pelvis,
            // which can be directly above the block. Reserve a quarter gait cycle
            // for the forward boot in the crouch plus its radius at any angle.
            var bounds = block.bounds;
            var target = Actor.transform.position;
            float reach = Actor.Rig.Profile.walkStride * .25f
                        + .5f * Mathf.Max(leftFoot.size.magnitude, rightFoot.size.magnitude);
            if (target.x < bounds.min.x - reach || target.x > bounds.max.x + reach ||
                target.z <= bounds.min.z - reach || target.z > bounds.max.z + reach) return;

            // BeginRise already saved the world pose. Change only the blend goal,
            // preserving the skeleton and the separate kinematic bodies this tick.
            var shift = Vector3.back * (target.z - (bounds.min.z - reach));
            var rest = pelvis.position;
            Actor.transform.position += shift;
            pelvis.position = rest;
            foreach (var part in parts) part.transform.position -= shift;
            Add("rise", "block_clearance", point: target, vector: shift);
        }

        void Hit(BulletHitInfo hit) => Add("hit", hit.Zone,
            (hit.Collider as UnityBulletCollider)?.Collider.name ?? "",
            damage: hit.Damage, point: UnityAxes.ToUnity(hit.Position),
            vector: UnityAxes.ToUnity(hit.Velocity), flag: hit.Killed);

        void Discharged(Vec3 origin, string source)
        {
            if (!observe || source != "police") return;
            var round = bullets.Shots[bullets.Shots.Count - 1];
            var vector = UnityAxes.ToUnity(round.Vel);
            bool allowed = Actor.IsAlive && !Actor.Body.Down && !Actor.Body.Rising &&
                !Actor.Body.Staggered && Actor.Peeking && Actor.Aim >= .95f && Actor.Crouch <= .1f;
            Add("shot", source, point: UnityAxes.ToUnity(origin), vector: vector,
                angle: Vector3.Angle(Actor.Rig.Muzzle.forward, vector), flag: allowed);
        }

        public void Add(string kind, string detail, string part = "", double damage = 0,
            Vector3 point = default, Vector3 vector = default, float angle = 0, bool flag = false) =>
            Events.Add(new Entry
            {
                Tick = Tick, Kind = kind, Detail = detail, Part = part, Damage = damage, Hp = Actor.Hp,
                Point = point, Vector = vector, Angle = angle, Flag = flag
            });

        Frame Read()
        {
            var b = Actor.Body;
            return new Frame
            {
                Tick = Tick, Hp = Actor.Hp, Hits = b.HitCount, Marks = b.MarkCount, Dynamic = b.DynamicCount,
                Rounds = Actor.Replies, Aim = Trial.Gameplay ? Actor.Aim : 1, Crouch = Actor.Crouch,
                Speed = Trial.Walk ? OfficerTrial.WalkSpeed : Actor.Speed,
                Mode = !Actor.IsAlive ? "dead" : b.Down ? "down" : b.Rising ? "rising" : b.Staggered ? "stagger" : "animated",
                RiseIK = Active && b.Rising,
                RawLeftGap = Active && b.Rising ? rawRiseGap : Vector3.Distance(wrist.position, Grip),
                GripRequired = balance != null || Active && b.Rising || Actor.IsAlive && !b.Down && !b.Rising,
                Root = Actor.transform.position, Pelvis = pelvis.position,
                PhysicalPelvis = pelvisBody.transform.position,
                LeftFoot = leftFoot.transform.TransformPoint(leftFoot.center), RightFoot = rightFoot.transform.TransformPoint(rightFoot.center),
                LeftGap = leftFoot.bounds.min.y, RightGap = rightFoot.bounds.min.y,
                LeftDepth = Depth(leftFoot, block), RightDepth = Depth(rightFoot, block),
                LeftGround = leftContact.FloorContact, RightGround = rightContact.FloorContact,
                LeftBlock = leftContact.BlockContact, RightBlock = rightContact.BlockContact,
                Wrist = wrist.position, Grip = Grip, RightWrist = rightWrist.position,
                RightGrip = Actor.Rig.Rifle.TransformPoint(Actor.Rig.Profile.rightWrist),
                Muzzle = Actor.Rig.Muzzle.position, Axis = Actor.Rig.Muzzle.forward,
                GripBeforeIkCm = motion?.GripBeforeIkCm ?? Vector3.Distance(wrist.position, Grip) * 100,
                GripAfterIkCm = motion?.GripAfterIkCm ?? Vector3.Distance(wrist.position, Grip) * 100
            };
        }

        public static bool Planted(float gap, bool groundContact, bool blockContact) =>
            groundContact || blockContact || gap <= SoleTolerance;

        static float Depth(Collider shape, Collider obstacle)
        {
            if (!obstacle.gameObject.activeSelf || !shape.bounds.Intersects(obstacle.bounds)) return 0;
            return Physics.ComputePenetration(shape, shape.transform.position, shape.transform.rotation,
                obstacle, obstacle.transform.position, obstacle.transform.rotation, out _, out float distance)
                ? distance : 0;
        }

        public void Dispose()
        {
            balance?.Dispose();
            actorHit.Dispose();
            bullets.Discharged -= Discharged;
            if (Actor != null) Actor.Body.Dispose();
            if (room != null)
            {
                room.SetActive(false);
                Release(room);
            }
            Release(surface);
            if (rifleMaterial != null) Release(rifleMaterial);
        }

        internal static void Release(UnityEngine.Object item)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }
    }
}
