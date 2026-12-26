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
        public CarBox[] BoxesFor(Vector3 fighter, Vector3 offset)
        {
            var centre = body.position + body.rotation * BoxCentre;
            if (Vector3.ProjectOnPlane(fighter - centre, Vector3.up).sqrMagnitude > Near * Near) return null;
            var turn = body.rotation;
            var speed = body.linearVelocity;
            for (int i = 0; i < boxes.Length; i++)
            {
                var local = body.position + turn * Shape[i].centre - offset;
                var half = Shape[i].half;
                boxes[i] = new CarBox(new Vec3(local.x, local.y, local.z), new Rotation(turn.x, turn.y, turn.z, turn.w),
                    new Vec3(half.x, half.y, half.z), new Vec3(speed.x, speed.y, speed.z), body.mass);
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
            if ((pelvis - centre).sqrMagnitude > Near * Near) return;
            var inverse = Quaternion.Inverse(body.rotation);
            var reach = inverse * (body.linearVelocity - moved) * (2f * seconds);
            float reachX = BoxHalf.x + Margin + Mathf.Abs(reach.x), reachZ = BoxHalf.z + Margin + Mathf.Abs(reach.z);
            var touch = Vector3.zero;
            bool touching = false;
            for (int i = 0; i < actor.PartCount && !touching; i++)
            {
                touch = inverse * (actor.PartPosition(i) - centre);
                // Feet and shins hang below the box.
                touching = Mathf.Abs(touch.x) < reachX && Mathf.Abs(touch.z) < reachZ
                    && touch.y < BoxHalf.y + Margin && touch.y > -BoxCentre.y;
            }
            if (!touching) return;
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
            if (hurt > 0f && !actor.Down) actor.Damage(actor.PlatePart, hurt, true);
            actor.Knock(body.linearVelocity);
            LastHit = $"{actor.Name}: {closing * 3.6f:F0} km/h, damage {hurt:F0}";
        }
    }
}
