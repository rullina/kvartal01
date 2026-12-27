using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    /// <summary>What saves and missions need from the player controller.</summary>
    public sealed partial class NivaPilot
    {
        public NivaPilotCar Vehicle => car;
        /// <summary>Pause menu canvas. Null in scripted checks, which run without a menu.</summary>
        public GameObject PauseRoot => pauseMenu?.Root;
        public (float Yaw, float Pitch) LookAngles => (yaw, pitch);
        public bool NearDriverDoor => !Seated && AtDriverDoor();

        /// <summary>Put the standing walker at a saved pose. Does nothing while seated.</summary>
        public bool PlaceWalker(Vector3 feet, float yawDegrees, float pitchDegrees)
        {
            if (Seated || !walker) return false;
            walker.enabled = false;
            walker.transform.position = feet;
            walker.enabled = true;
            OnFoot.Stand(false);
            yaw = Mathf.Repeat(yawDegrees, 360f);
            pitch = Mathf.Clamp(pitchDegrees, -80f, 80f);
            Physics.SyncTransforms();
            return true;
        }

        public void OpenPause()
        {
            if (pauseMenu != null && !pauseMenu.Paused) pauseMenu.Escape();
        }

        public bool ReloadCourtyard() => pauseMenu != null && pauseMenu.Reload();
    }
}
