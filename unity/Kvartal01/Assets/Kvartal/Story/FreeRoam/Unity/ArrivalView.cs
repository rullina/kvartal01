using System;
using Kvartal.Core.State;
using UnityEngine;

namespace Kvartal.Story.FreeRoam
{
    /// <summary>Scene services owned by the bootstrap, player, car and HUD.</summary>
    public interface IArrivalHost
    {
        void BeginDrive(bool motorRunning);
        void SetLights(float stop, float boot);
        void Motor(float progress, float brake);
        void ParkAndInstallSeat(bool playSounds);
        void SpawnOnFoot(Vector3 feet, float yawDegrees, float pitchDegrees);
        void RequestSeat();
        void BuildingHint();
    }

    /// <summary>
    /// Bind once before Begin or Restore. The bootstrap forwards key events and calls Flow.Tick.
    /// No Update, input polling or second route clock. Pivots use the closed/rest pose as local zero.
    /// </summary>
    public sealed class ArrivalView : MonoBehaviour
    {
        [SerializeField] Camera shot = null, playerCamera = null;
        [SerializeField] Transform car = null, body = null, boot = null;
        [SerializeField] Transform[] wheels = Array.Empty<Transform>();

        public FreeRoamArrival Flow { get; private set; }
        IArrivalHost host;
        Vector3 bodyRest;
        bool motor, seatInstalled;

        public void Bind(Route route, RouteInput world, IArrivalHost services)
        {
            if (Flow != null) throw new InvalidOperationException("Arrival already bound.");
            if (!shot || !playerCamera || shot == playerCamera || !car || !body || !boot ||
                wheels.Length == 0 || Array.Exists(wheels, x => !x))
                throw new InvalidOperationException("Assign both cameras and the Niva pivots.");
            host = services ?? throw new ArgumentNullException(nameof(services));
            bodyRest = body.localPosition;
            Flow = new FreeRoamArrival(route, world);
            Flow.PoseChanged += Present;
            Flow.Parked += Park;
            Flow.OnFoot += Handover;
            Flow.SeatRequested += host.RequestSeat;
            Flow.EnteredBuilding += host.BuildingHint;
        }

        public void Begin(ArrivalStart mode = ArrivalStart.Drive)
        {
            if (Flow == null || !Flow.CanBegin) throw new InvalidOperationException("Bind a new session before Begin.");
            motor = mode == ArrivalStart.Drive;
            host.BeginDrive(motor);
            shot.nearClipPlane = 0.035f;
            shot.farClipPlane = 1200f;
            playerCamera.enabled = false;
            shot.enabled = true;
            Flow.Begin(mode);
        }

        // IChapterWorld restores player pose, car, inventory, HUD and control state separately.
        public void Restore(string pointId)
        {
            Flow.Restore(pointId);
            shot.enabled = false;
            playerCamera.enabled = true;
        }

        static Vector3 Position(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        static Quaternion Hinge(float radians) => Quaternion.AngleAxis(-radians * Mathf.Rad2Deg, Vector3.right);

        void Present(ArrivalFrame f)
        {
            if (!seatInstalled)
            {
                car.position = Position(f.Car);
                body.localPosition = bodyRest + Vector3.up * f.Bounce;
                body.localRotation = Hinge(f.Tilt);
                foreach (var wheel in wheels) wheel.localRotation = Hinge(f.Wheel);
                if (motor && Flow.Phase == ArrivalPhase.Driving) host.Motor(f.Progress, f.Brake);
            }
            boot.localRotation = Hinge(f.Lid);
            host.SetLights(f.StopLight, f.BootLight);
            var eye = Position(f.Camera);
            shot.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(Position(f.Target) - eye));
            shot.fieldOfView = f.Fov;
        }

        void Park()
        {
            seatInstalled = true;
            host.ParkAndInstallSeat(motor);
        }

        void Handover()
        {
            shot.enabled = false;
            playerCamera.enabled = true;
            host.SpawnOnFoot(Position(ArrivalFrame.Feet), -ArrivalFrame.Yaw * Mathf.Rad2Deg,
                -ArrivalFrame.Pitch * Mathf.Rad2Deg);
        }

        void OnDestroy()
        {
            if (Flow == null) return;
            Flow.PoseChanged -= Present;
            Flow.Parked -= Park;
            Flow.OnFoot -= Handover;
            Flow.SeatRequested -= host.RequestSeat;
            Flow.EnteredBuilding -= host.BuildingHint;
        }
    }
}
