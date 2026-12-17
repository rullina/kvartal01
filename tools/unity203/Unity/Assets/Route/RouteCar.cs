using UnityEngine;
using System;

namespace Kvartal.Route
{
    [Serializable]
    public sealed class RouteCar
    {
        public Transform root, shell, lid;
        public Transform[] wheels;
        public Light boot, brakeLeft, brakeRight;
        public AudioSource motor, effects;
        public AudioClip stop, latch;
        Phase last;

        static float Ease(float a, float b, float t)
        {
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,t));
        }

        public void Present(RouteRun run, Camera camera)
        {
            if (last == Phase.Walking && run.Stage == last) return;
            float u = run.DriveTime;
            float distance = run.Distance;
            float braking = Ease(.62f,.87f,u)*(1-Ease(.89f,1,u));
            float reveal = Ease(0,1.05f,run.BootTime);
            var park = RouteRun.Park;
            root.position = new Vector3(park.X, park.Y, -park.Z - (17-distance));
            shell.localPosition = Vector3.up * (.008f*Mathf.Sin(distance*3.3f)*(1-u*u));
            shell.localRotation = Quaternion.Euler(.031f*Mathf.Rad2Deg*braking,0,0);
            foreach (var wheel in wheels)
                wheel.localRotation = Quaternion.Euler(distance/.349f*Mathf.Rad2Deg,0,0);
            lid.localRotation = Quaternion.Euler(1.755f*Mathf.Rad2Deg*reveal,0,0);
            boot.intensity = 1.45f*reveal;
            brakeLeft.intensity = brakeRight.intensity = .08f+1.9f*braking;

            if (run.Stage != last)
            {
                if (run.Stage == Phase.Driving) motor.Play();
                if (run.Stage == Phase.Parked)
                {
                    motor.Stop();
                    effects.PlayOneShot(stop,.44f);
                    effects.PlayOneShot(latch,.68f);
                }
                last = run.Stage;
            }
            if (run.Stage == Phase.Walking) return;
            motor.pitch = 1.18f - .4f*u*u;
            camera.nearClipPlane = .035f;
            // scripts/arrival/free_roam.gd::_drive, reflected Z. Keep the cut at u = .4.
            if (run.Stage == Phase.Parked)
                Aim(camera, Vector3.Lerp(new Vector3(1.62f,1.61f,-5.3f),new Vector3(.12f,1.48f,-3.12f),reveal),
                    Vector3.Lerp(new Vector3(-.28f,1.58f,1.37f),new Vector3(0,.97f,-1.25f),reveal),47-4*reveal);
            else if (u < .4f)
                Aim(camera, new Vector3(-3.12f-u,.82f+u,4.18f-u), new Vector3(0,.8f,0), 35);
            else
            {
                float k = Ease(.4f,1,u);
                Aim(camera, new Vector3(2.75f-1.13f*k,1.93f-.32f*k,-6.15f+.85f*k),new Vector3(-.28f,1.58f,1.37f),47);
            }
        }

        void Aim(Camera camera, Vector3 offset, Vector3 target, float fov)
        {
            camera.transform.position = root.position + offset;
            camera.transform.LookAt(root.position + target);
            camera.fieldOfView = fov;
        }
    }
}
