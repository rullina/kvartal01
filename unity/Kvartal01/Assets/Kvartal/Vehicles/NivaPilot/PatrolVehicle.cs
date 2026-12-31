using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Vehicles.Drive;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Vehicles.Pilot
{
    /// <summary>One additional parked car in the courtyard. The same pilot owns both seats.</summary>
    public sealed class PatrolVehicle : MonoBehaviour
    {
        static readonly Vector3 PatrolEye = new Vector3(-.415f, 1.525f, -.095f);
        static readonly Vector3 NivaEye = new Vector3(-.411f, 1.28f, -.065f);
        static readonly int Obstacles = CollisionLayers.ToUnityMask(LayerMasks.PlayerMoveWithCrowd);
        static readonly int ParkingMask = Obstacles | CollisionLayers.ToUnityMask(CollisionLayers.Bit(CollisionLayers.Player));
        readonly List<UnityEngine.Object> resources = new List<UnityEngine.Object>();
        readonly Renderer[] lenses = new Renderer[4];
        int displayedLampMask;
        NivaPilot pilot;
        NivaPilotCar niva, patrol;
        PilotDoor nivaDoor, patrolDoor;
        PhysicsScene physics;

        public static NivaPilotCar Install(NivaPilot pilot)
        {
            if (!pilot || !pilot.Car || !pilot.WalkingController || pilot.IsDriving)
                throw new InvalidOperationException("Install the patrol vehicle after configuring the pilot on foot.");
            if (pilot.SeatAt != null || pilot.SeatEye != null)
                throw new InvalidOperationException("The pilot already has a seat selector.");

            var scene = pilot.gameObject.scene;
            var physics = scene.GetPhysicsScene();
            var home = pilot.Car.transform;
            // East of both marked spaces. Leave the centre lane and both original exits open.
            Vector3 spawn = home.position + home.right * 5.25f;
            var rotation = Quaternion.Euler(0f, home.eulerAngles.y, 0f);
            if (!physics.Raycast(spawn + Vector3.up, Vector3.down, out var floor, 2f,
                    NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) || floor.normal.y < .95f)
                throw new InvalidOperationException("Patrol parking needs level ground.");
            var spec = DriveSpec.Uaz();
            // A low prop can look like a level floor under the centre while leaving all wheels in the air.
            for (int i = 0; i < 4; i++)
            {
                Vector3 probe = spawn + rotation * PatrolBody.Hub(spec, i);
                probe.y = spawn.y + 1f;
                if (!physics.Raycast(probe, Vector3.down, out var support, 2f, NivaPilotCar.RoadMask,
                        QueryTriggerInteraction.Ignore) || support.normal.y < .95f ||
                    Math.Abs(support.point.y - floor.point.y) > .05f)
                    throw new InvalidOperationException("Patrol parking needs level support under all four wheels.");
            }
            spawn.y = floor.point.y + .01f;
            if (physics.OverlapBox(spawn + Vector3.up * 1.17f, new Vector3(1.08f, 1.08f, 2.16f),
                    new Collider[1], rotation, ParkingMask, QueryTriggerInteraction.Ignore) != 0)
                throw new InvalidOperationException("Patrol parking is obstructed.");

            var root = new GameObject("Police 4x4");
            root.SetActive(false);
            if (root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.SetPositionAndRotation(spawn, rotation);
            root.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
            var owner = root.AddComponent<PatrolVehicle>();
            owner.pilot = pilot;
            owner.physics = physics;
            owner.niva = pilot.Car;
            owner.Build(spec);
            root.SetActive(true);

            owner.nivaDoor = new PilotDoor(owner.niva, pilot.WalkingController, physics);
            owner.patrolDoor = new PilotDoor(owner.patrol, pilot.WalkingController, physics);
            pilot.SeatAt = owner.Select;
            pilot.SeatEye = owner.Eye;
            pilot.ViewReady += owner.ShowLampDamage;
            return owner.patrol;
        }

        void Build(DriveSpec spec)
        {
            var body = gameObject.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // The low hood leaves sight lines above it. Keep door anchors outside both boxes.
            var lower = gameObject.AddComponent<BoxCollider>();
            lower.center = new Vector3(0, .71f, 0);
            lower.size = new Vector3(1.78f, .86f, spec.Size.Z);
            var cabin = gameObject.AddComponent<BoxCollider>();
            cabin.center = new Vector3(0, 1.54f, -.63f);
            cabin.size = new Vector3(1.65f, .8f, 2.52f);
            var surface = gameObject.AddComponent<BulletSurface>();
            surface.vehicle = true;
            surface.surface = SurfaceKinds.Car;
            patrol = gameObject.AddComponent<NivaPilotCar>();
            patrol.DriveSettings = spec;
            patrol.SetModel(PatrolBody.Create(transform, spec, resources, lenses));
        }

        // D06 owns damage and repair. Update only changed lenses before the shared camera renders.
        void ShowLampDamage(bool _)
        {
            int mask = patrol.BrokenLampMask;
            int changed = displayedLampMask ^ mask;
            if (changed == 0) return;
            for (int i = 0; i < lenses.Length; i++)
                if ((changed & (1 << i)) != 0) lenses[i].enabled = (mask & (1 << i)) == 0;
            displayedLampMask = mask;
        }

        Vector3 Eye(NivaPilotCar car) => car == patrol ? PatrolEye : NivaEye;

        NivaPilotCar Select(Vector3 feet)
        {
            float first = Cost(niva, nivaDoor, feet);
            float second = Cost(patrol, patrolDoor, feet);
            if (second < first) return patrol;
            return float.IsPositiveInfinity(first) ? null : niva;
        }

        float Cost(NivaPilotCar car, PilotDoor door, Vector3 feet)
        {
            if (!car || !car.isActiveAndEnabled || car.Speed > .15f || !door.Reaches(feet))
                return float.PositiveInfinity;
            // PilotDoor checks walls. A second vehicle or a crowd capsule can also separate us.
            Vector3 origin = feet + Vector3.up * (pilot.WalkingController.height * .5f);
            Vector3 delta = car.DriverDoor - origin;
            if (physics.Raycast(origin, delta.normalized, delta.magnitude, Obstacles, QueryTriggerInteraction.Ignore))
                return float.PositiveInfinity;
            return delta.sqrMagnitude;
        }

        void OnDestroy()
        {
            if (pilot) pilot.ViewReady -= ShowLampDamage;
            if (pilot && pilot.SeatAt == Select)
            {
                pilot.SeatAt = null;
                pilot.SeatEye = null;
            }
            foreach (var resource in resources)
            {
                if (Application.isPlaying) Destroy(resource);
                else DestroyImmediate(resource);
            }
        }
    }
}
