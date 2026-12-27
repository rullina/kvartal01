using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    public sealed partial class NivaPilotCar
    {
        /// <summary>Park the car at a saved pose with no momentum or pedals. Damage is not saved.</summary>
        public void Place(Vector3 position, Quaternion rotation)
        {
            body.position = position;
            body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            damagedContacts.Clear();
            pedals = Vector2.zero;
            brake = false;
            chassis.Reset();
        }
    }
}
