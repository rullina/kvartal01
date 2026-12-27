using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Vehicles.Drive;
using Kvartal.Vehicles.Niva.UnityAdapters;
using UnityEngine;
using Mathf = UnityEngine.Mathf;

namespace Kvartal.Vehicles.Pilot
{
    // What impacts and bullets break: tie rods, tyres, engine, lamps and glass.
    public sealed partial class NivaPilotCar : IDurableTarget
    {
        /// <summary>Engine damage per point of bullet damage in the engine bay.</summary>
        const float EnginePerDamage = .0028f;
        static readonly string[] TyreNames = { "Front left", "Rear left", "Front right", "Rear right" };

        NivaLamps lamps;

        /// <summary>Crashes bend, puncture and wear parts. <see cref="EnableDamage"/> sets it.</summary>
        public bool MechanicalDamage { get; set; }
        public bool LightsOn { get; private set; }
        public bool EngineFailed => chassis != null && chassis.EngineFailed;
        public bool TyreFlat(int wheel) => chassis.Wheels[wheel].Flat;
        public double TyreToe(int wheel) => chassis.Wheels[wheel].Toe;
        public double EngineDamage => chassis?.EngineDamage ?? 0;
        internal NivaLamps Lamps => lamps;

        public void ToggleLights() => LightsOn = !LightsOn;

        /// <summary>One line for the driver, empty while everything works.</summary>
        public string Faults
        {
            get
            {
                if (chassis == null) return "";
                var faults = new List<string>();
                if (chassis.EngineFailed) faults.Add("Engine dead");
                else if (chassis.EngineDamage >= chassis.Spec.EngineHurt) faults.Add("Engine damaged");
                for (int i = 0; i < 4; i++)
                    if (chassis.Wheels[i].Flat) faults.Add(TyreNames[i] + " tyre flat");
                if (chassis.Wheels[0].Toe != 0 || chassis.Wheels[2].Toe != 0) faults.Add("Steering bent");
                if (lamps != null && lamps.AnyBroken) faults.Add("Light broken");
                return string.Join("    ", faults);
            }
        }

        void SetUpDamage(Transform[] nodes)
        {
            if (!TryGetComponent(out BulletSurface surface))
            {
                surface = gameObject.AddComponent<BulletSurface>();
                surface.surface = SurfaceKinds.Metal;
            }
            surface.vehicle = true;
            if (damage) lamps = NivaLamps.Attach(transform, nodes, damage);
        }

        void Crash(Collision collision)
        {
            if (!MechanicalDamage) return;
            var contacts = new BodyContact[collision.contactCount];
            var share = NivaAxes.ToGodot(collision.impulse / contacts.Length);
            for (int i = 0; i < contacts.Length; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                contacts[i] = new BodyContact
                {
                    Point = NivaAxes.ToGodot(contact.point),
                    Normal = NivaAxes.ToGodot(contact.normal),
                    Impulse = share,
                    RelativeVelocity = NivaAxes.ToGodot(collision.relativeVelocity),
                };
                if (collision.impulse.magnitude >= body.mass * LampBreakDv) lamps?.Strike(contact.point, .55f);
            }
            chassis.OnBodyContacts(contacts);
        }

        const float LampBreakDv = 3.5f;

        /// <summary>The bullet stops at the body; the returned false keeps the hole, sparks and sound.</summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (!MechanicalDamage || chassis == null) return false;
            Vector3 point = UnityAxes.ToUnity(info.Position);
            Vector3 local = transform.InverseTransformPoint(point);

            int wheel = WheelAt(local);
            if (wheel >= 0) chassis.Puncture(wheel);
            else if (lamps == null || !lamps.Strike(point, .2f))
            {
                if (local.y >= 1.04f && damage) damage.Damage?.ShootGlass(NivaAxes.ToGodot(point));
                else if (local.z > .85f && local.y > .45f && damage)
                    damage.DamageEngine(info.Damage * EnginePerDamage);
            }
            // The collider is a box around the body; move the mark onto the panel behind it.
            info.Position = UnityAxes.ToCore(transform.TransformPoint(
                OnBodySkin(local, transform.InverseTransformDirection(UnityAxes.ToUnity(info.Normal)))));
            return false;
        }

        int WheelAt(Vector3 local)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 hub = NivaAxes.ToUnity(chassis.Wheels[i].Hub);
                if (local.x * hub.x > 0f && Mathf.Abs(local.x) > .55f && local.y < .62f &&
                    Mathf.Abs(local.z - hub.z) < (float)chassis.Spec.Radius) return i;
            }
            return -1;
        }

        static Vector3 OnBodySkin(Vector3 local, Vector3 normal)
        {
            if (Mathf.Abs(normal.x) > .9f) local.x = Mathf.Sign(normal.x) * (local.y > 1.05f ? .74f : .83f);
            else if (normal.z > .9f) local.z = 1.71f;
            else if (normal.z < -.9f) local.z = -1.85f;
            else if (normal.y > .9f && local.z > .75f) local.y = 1.04f;
            return local;
        }
    }
}
