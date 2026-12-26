using System;
using Kvartal.DemoCompare.Contracts;
using Kvartal.Vehicles.Niva.UnityAdapters;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // The courtyard's Niva in the arena. The fighters live in their engines, not in PhysX, so the car
    // passes its box to them and takes the knock back here: a slowdown and a dent.
    internal sealed class ArenaCar
    {
        const string PrefabPath = "DemoCompareArena/Niva";
        const float Near = 5.5f, Margin = .12f, Restitution = .1f;
        // What the fighters' engines meet: a low nose that takes the legs, and the cabin behind the hood.
        // One tall box would push a body down under the car instead of onto it.
        static readonly (Vector3 centre, Vector3 half)[] Shape =
        {
            (new Vector3(0f, .625f, 0f), new Vector3(.79f, .355f, 1.765f)),
            (new Vector3(0f, 1.215f, -.425f), new Vector3(.74f, .235f, 1.075f))
        };
        readonly CarBox[] boxes = new CarBox[2];
        // The collider of the prefab.
        static readonly Vector3 BoxCentre = new Vector3(0f, .86f, 0f), BoxHalf = new Vector3(.79f, .59f, 1.765f);
        public static readonly Vector3 ParkAt = new Vector3(0f, .02f, -13f);

        readonly NivaPilotCar car;
        readonly Rigidbody body;
        readonly UnityNivaDamageBehaviour damage;
        readonly BoxCollider shell;
        float throttleLeft;
        public bool Driving { get; private set; }
        public string LastHit { get; private set; } = "";

        public int Dents => damage && damage.Damage != null ? damage.Damage.ImpactCount : 0;
        public float SpeedKmh => car.Speed * 3.6f;
        public Vector3 Position => body.position;

        public static ArenaCar Create(Transform parent)
        {
            var prefab = Resources.Load<GameObject>(PrefabPath);
            if (!prefab) return null;
            var instance = UnityEngine.Object.Instantiate(prefab, ParkAt, Quaternion.identity, parent);
            return new ArenaCar(instance);
        }

        ArenaCar(GameObject instance)
        {
            car = instance.GetComponent<NivaPilotCar>();
            body = instance.GetComponent<Rigidbody>();
            damage = instance.GetComponent<UnityNivaDamageBehaviour>();
            shell = instance.GetComponent<BoxCollider>();
            car.SetDriver(false);
        }

        public void SetMass(float kg) => body.mass = kg;

        // Bullets and knife stop at the car.
        public bool Raycast(Ray ray, float limit, out RaycastHit hit)
        {
            hit = default;
            return shell && shell.Raycast(ray, out hit, limit);
        }

        public void SetDriving(bool on)
        {
            Driving = on;
            throttleLeft = 0f;
            car.SetDriver(on);
        }

        void Place(Vector3 at, Vector3 velocity)
        {
            body.position = at;
            body.rotation = Quaternion.identity;
            car.transform.SetPositionAndRotation(at, Quaternion.identity);
            // A parked car is kinematic and takes no velocity.
            if (body.isKinematic) return;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.zero;
        }

        // Down the lane at x, from behind the fighters, at the set speed.
        public void Ram(float x, float kmh)
        {
            Driving = false;
            // Unpark first: a kinematic body drops the velocity.
            car.SetDriver(true);
            Place(new Vector3(x, ParkAt.y, -17f), Vector3.forward * (kmh / 3.6f));
            // Left in reverse, the throttle pedal would brake: coast instead.
            car.SetControls(new Vector2(0f, car.Gear < 0 ? 0f : 1f), false);
            throttleLeft = 2f;
        }

        public void Repair()
        {
            Driving = false;
            throttleLeft = 0f;
            car.SetDriver(false);
            Place(ParkAt, Vector3.zero);
            if (damage) damage.ResetAll();
            LastHit = "";
        }

        public void Drive(Keyboard keyboard)
        {
            if (!Driving || keyboard == null) return;
            float forward = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            float side = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            car.SetControls(new Vector2(side, forward), keyboard.spaceKey.isPressed);
        }

        // The ghost driver of a ram lifts off and brakes.
        public void Tick(float seconds)
        {
            if (throttleLeft <= 0f) return;
            throttleLeft -= seconds;
            if (throttleLeft <= 0f) car.SetControls(Vector2.zero, true);
        }

        Vector3 ChaseEye => car.transform.position
            - Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized * 7f + Vector3.up * 3f;

        public float ChaseGap(Transform camera) => Vector3.Distance(camera.position, ChaseEye);

        public void Follow(Transform camera, float seconds)
        {
            var eye = ChaseEye;
            camera.position = Vector3.Lerp(camera.position, eye, 1f - Mathf.Exp(-8f * seconds));
            camera.LookAt(car.transform.position + Vector3.up);
        }

        // Before the fighter's step: its engine gets the car as moving boxes while it is close.
        public CarBox[] BoxesFor(RoomActor actor)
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

        // Before the step: one impact when the car runs into a fighter. The engine pushes the body out of
        // its box during the step, so contact is looked for a little ahead of the car.
        public void Collide(RoomActor actor, ArenaSettings settings, float seconds)
        {
            var pelvis = actor.PartPosition(0);
            var moved = actor.CarTracked ? (pelvis - actor.LastPelvis) / seconds : Vector3.zero;
            actor.LastPelvis = pelvis;
            actor.CarTracked = true;
            actor.CarCooldown = Mathf.Max(0f, actor.CarCooldown - seconds);

            var centre = body.position + body.rotation * BoxCentre;
            if ((pelvis - centre).sqrMagnitude > Near * Near)
            {
                actor.CarHand = -1;
                return;
            }
            var inverse = Quaternion.Inverse(body.rotation);
            UpdateGrip(actor, centre, seconds);
            BraceHands(actor, centre, inverse, seconds);
            var reach = inverse * (body.linearVelocity - moved) * (2f * seconds);
            float reachX = BoxHalf.x + Margin + Mathf.Abs(reach.x), reachZ = BoxHalf.z + Margin + Mathf.Abs(reach.z);
            bool Touch(int part, out Vector3 at)
            {
                at = inverse * (actor.PartPosition(part) - centre);
                // Feet and shins hang below the box.
                return Mathf.Abs(at.x) < reachX && Mathf.Abs(at.z) < reachZ
                    && at.y < BoxHalf.y + Margin && at.y > -BoxCentre.y;
            }
            int contactPart = -1;
            Vector3 touch = default;
            if (actor.OnFeet && !actor.Down)
            {
                if (Touch(actor.LeftHand, out touch)) contactPart = actor.LeftHand;
                else if (Touch(actor.RightHand, out touch)) contactPart = actor.RightHand;
            }
            for (int i = 0; i < actor.PartCount && contactPart < 0; i++)
                if (Touch(i, out touch)) contactPart = i;
            if (contactPart < 0) return;
            // While contact lasts the fighter counts as already hit.
            if (actor.CarCooldown > 0f)
            {
                actor.CarCooldown = 1f;
                return;
            }

            // The face of the box that the fighter meets.
            bool side = Mathf.Abs(touch.x) / BoxHalf.x > Mathf.Abs(touch.z) / BoxHalf.z;
            var face = side ? new Vector3(Mathf.Sign(touch.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(touch.z));
            var outward = body.rotation * face;
            float closing = Vector3.Dot(body.linearVelocity - moved, outward);
            if (closing < SandboxRules.HarmlessCarSpeed || Vector3.Dot(body.linearVelocity, outward) <= .5f) return;
            actor.CarCooldown = 1f;

            var at = new Vector3(Mathf.Clamp(touch.x, -BoxHalf.x, BoxHalf.x), Mathf.Clamp(touch.y, -.4f, .3f),
                Mathf.Clamp(touch.z, -BoxHalf.z, BoxHalf.z));
            if (side) at.x = face.x * BoxHalf.x;
            else at.z = face.z * BoxHalf.z;
            var point = centre + body.rotation * at;

            float mass = actor.Mass;
            float impulse = body.mass * mass / (body.mass + mass) * closing * (1f + Restitution);
            body.AddForceAtPosition(-outward * impulse, point, ForceMode.Impulse);
            if (damage) damage.ApplyImpactUnity(point, -outward, impulse * settings.carDent, 0, chassisContact: true);

            float hurt = SandboxRules.CarDamage(closing, body.mass, settings.carDamage);
            bool palm = contactPart == actor.LeftHand || contactPart == actor.RightHand;
            if (hurt > 0f && !actor.Down)
                actor.Damage(palm ? contactPart : actor.PlatePart, hurt, false);
            actor.Knock(body.linearVelocity);
            actor.CarAirTime = .58f;
            if (!actor.Down && closing >= 3.5f && closing < 16f && actor.Reactions.NextDouble() < .34)
                StartGrip(actor, centre, inverse, at, face);
            else if (actor.Arsa && closing >= 6.5f && actor.Reactions.NextDouble() < .32)
            {
                // Transfer part of the collision into rotation. Off-axis contact rolls to that side.
                var spin = Vector3.ClampMagnitude(outward * (closing * 1.9f), 24f);
                actor.Assist(0, spin + Vector3.up * 10f);
                actor.Assist(actor.PlatePart, -spin + Vector3.up * 12f);
            }
            LastHit = $"{actor.Name}: {closing * 3.6f:F0} km/h, damage {hurt:F0}";
        }

        void BraceHands(RoomActor actor, Vector3 centre, Quaternion inverse, float seconds)
        {
            if (!actor.OnFeet || actor.Down || actor.CarCooldown > 0f || actor.CarHand >= 0) return;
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
                var pad = Edge(edge + side * (i == 0 ? .20f : -.20f), face) + face * .105f;
                var target = centre + body.rotation * pad;
                GuideHand(actor, hand, target, seconds, .7f, outward);
                if (Vector3.Distance(actor.PartPosition(hand), target) < .14f)
                    actor.Assist(actor.PlatePart, outward * Mathf.Min(4f, closing * 1.1f));
            }
        }

        void StartGrip(RoomActor actor, Vector3 centre, Quaternion inverse, Vector3 contact, Vector3 face)
        {
            var edge = Edge(contact, face);
            edge.y = .13f;
            var left = inverse * (actor.PartPosition(actor.LeftHand) - centre);
            var right = inverse * (actor.PartPosition(actor.RightHand) - centre);
            actor.CarHand = (left - edge).sqrMagnitude < (right - edge).sqrMagnitude ? actor.LeftHand : actor.RightHand;
            actor.CarGrip = edge + face * .10f;
            actor.CarGripTime = .20f + .47f * (float)actor.Reactions.NextDouble();
            actor.CarGripStrength = .65f + .65f * (float)actor.Reactions.NextDouble();
        }

        void UpdateGrip(RoomActor actor, Vector3 centre, float seconds)
        {
            if (actor.CarAirTime > 0f)
            {
                actor.CarAirTime -= seconds;
                if (actor.Arsa && !actor.OnFeet && actor.CarHand < 0)
                {
                    var chest = actor.PartVelocity(actor.PlatePart);
                    actor.Assist(actor.LeftHand, Vector3.ClampMagnitude(chest - actor.PartVelocity(actor.LeftHand), 5f) * .32f);
                    actor.Assist(actor.RightHand, Vector3.ClampMagnitude(chest - actor.PartVelocity(actor.RightHand), 5f) * .32f);
                }
            }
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

        void GuideHand(RoomActor actor, int hand, Vector3 goal, float seconds, float strength, Vector3 normal)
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
            actor.Assist(hand, impulse);
            if (error.sqrMagnitude < .13f * .13f)
                body.AddForceAtPosition(-impulse, goal, ForceMode.Impulse);
        }

        static Vector3 Face(Vector3 local) =>
            Mathf.Abs(local.x) / BoxHalf.x > Mathf.Abs(local.z) / BoxHalf.z
                ? new Vector3(Mathf.Sign(local.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(local.z));

        static Vector3 Edge(Vector3 local, Vector3 face) =>
            new Vector3(face.x == 0f ? Mathf.Clamp(local.x, -.73f, .73f) : face.x * BoxHalf.x,
                .105f,
                face.z == 0f ? Mathf.Clamp(local.z, -1.70f, 1.70f) : face.z * BoxHalf.z);
    }
}
