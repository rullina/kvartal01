using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Vehicles.Pilot
{
    [RequireComponent(typeof(NivaPilot))]
    public sealed class NivaPilotSmoke : MonoBehaviour
    {
        // Metres in the standalone course's car frame.
        const float DoorX = .95f;
        const float LandingX = 1.48f;
        const float FrontDoorZ = .05f;
        const float EntryApproachX = 1.15f;
        const float ShoulderX = (DoorX + LandingX) / 2f;
        const float ShoulderZ = .285f;

        NivaPilot pilot;
        string report;
        string revision;

        void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-nivaCheck");
            if (index < 0)
            {
                enabled = false;
                return;
            }
            if (index + 1 >= args.Length)
            {
                Debug.LogError("KV-NIVA FAIL: -nivaCheck requires an output directory");
                Application.Quit(2);
                enabled = false;
                return;
            }

            report = args[index + 1];
            int rev = Array.IndexOf(args, "-nivaRevision");
            revision = rev >= 0 && rev + 1 < args.Length ? args[rev + 1] : "local";
            pilot = GetComponent<NivaPilot>();
            pilot.DrivingCheck = true;
            Application.runInBackground = true;
            Time.captureFramerate = 30;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(report);
            Debug.Log($"KV-NIVA START sha={revision} Unity={Application.unityVersion} OS={SystemInfo.operatingSystem} " +
                $"renderer={SystemInfo.graphicsDeviceName} API={SystemInfo.graphicsDeviceVersion}");
            yield return null;
            if (!Check(pilot.Walking && !pilot.Seated && pilot.View.isActiveAndEnabled, "start beside driver door")) yield break;

            Input(Vector2.zero, enterOrExit: true);
            yield return new WaitForSeconds(.32f);
            if (!Check(pilot.Seated && !pilot.Walking && !pilot.CabinView && pilot.Car.Contacts == 4,
                    "seat, exterior camera and four wheel contacts")) yield break;

            Vector3 start = pilot.Car.transform.position;
            Vector3 heading = pilot.Car.transform.forward;
            Input(Vector2.up);
            yield return new WaitForSeconds(2f);
            if (!Check(pilot.Car.Speed > 2f && Vector3.Dot(pilot.Car.transform.position - start, heading) > 2f,
                    "forward acceleration and displacement")) yield break;
            yield return new WaitForEndOfFrame();
            if (!Capture("exterior.png")) yield break;

            Input(Vector2.up, enterOrExit: true, switchView: true);
            yield return new WaitForSeconds(.18f);
            if (!Check(pilot.Seated && pilot.CabinView && pilot.Car.Speed > 2f &&
                    Vector3.Distance(pilot.View.transform.position, pilot.Car.transform.position) < 1.5f,
                    "cabin view and exit blocked while driving")) yield break;
            yield return new WaitForEndOfFrame();
            if (!Capture("cabin.png")) yield break;

            Input(new Vector2(.75f, 1f));
            yield return new WaitForSeconds(.65f);
            float turn = Vector3.Angle(heading, pilot.Car.transform.forward);
            if (!Check(turn > 8f, "steering changes chassis heading")) yield break;

            float speed = pilot.Car.Speed;
            Input(Vector2.zero, brake: true, switchView: true);
            float deadline = Time.time + 5f;
            while (pilot.Car.Speed > .12f && Time.time < deadline) yield return null;
            if (!Check(pilot.Car.Speed <= .12f && !pilot.CabinView && pilot.Seated,
                    "brake to a stop and return to exterior")) yield break;

            Vector3 stopped = pilot.Car.transform.position;
            // Only in -nivaCheck: the driver-side wall catches the capsule's shoulder in transit;
            // the passenger-side wall overlaps the door capsule. Neither occupies the landing point.
            BoxCollider driverWall = ExitWall("QA: driver-side sweep", -ShoulderX, ShoulderZ, .075f);
            BoxCollider passengerWall = ExitWall("QA: passenger-side start", 1.10f, 0f, 1.2f);
            try
            {
                Physics.SyncTransforms();
                if (!Check(!CapsuleColumnTouches(driverWall, -DoorX) &&
                        CapsuleColumnTouches(driverWall, -ShoulderX) &&
                        !CapsuleColumnTouches(driverWall, -LandingX),
                        "driver fixture intersects the swept shoulder only; start and landing clear")) yield break;
                if (!Check(CapsuleColumnTouches(passengerWall, DoorX) &&
                        !CapsuleColumnTouches(passengerWall, LandingX),
                        "passenger fixture blocks the start only; landing clear")) yield break;

                Input(Vector2.zero, brake: true, enterOrExit: true);
                yield return new WaitForSeconds(.2f);
                if (!Check(pilot.Seated && !pilot.Walking, "both doors blocked: remain seated")) yield break;

                driverWall.enabled = passengerWall.enabled = false;
                Physics.SyncTransforms();
                Input(Vector2.zero, enterOrExit: true);
                yield return new WaitForSeconds(.8f);
                if (!Check(!pilot.Seated && pilot.Walking && ExitSide() < -1f &&
                        Vector3.Distance(stopped, pilot.Car.transform.position) < .12f,
                        "exit on foot and vehicle remains parked (clear driver side)")) yield break;

                Input(Vector2.zero, enterOrExit: true);
                yield return null;
                yield return null;
                if (!Check(pilot.Seated && !pilot.Walking && !pilot.CabinView,
                        "can re-enter the parked vehicle")) yield break;

                PlaceExitWall(driverWall.transform, -ShoulderX, ShoulderZ);
                driverWall.enabled = true;
                Physics.SyncTransforms();
                Input(Vector2.zero, enterOrExit: true);
                yield return new WaitForSeconds(.2f);
                if (!Check(!pilot.Seated && pilot.Walking && ExitSide() > 1f,
                        "driver-side sweep blocked: exit on the clear passenger side")) yield break;
            }
            finally
            {
                Destroy(driverWall.gameObject);
                Destroy(passengerWall.gameObject);
            }

            // Move a short step away from the passenger door. The wall can now sit between,
            // rather than overlap, the two controller capsules while E is still within reach.
            Input(Vector2.down);
            float walkDeadline = Time.time + .8f;
            while (ExitSide() < 1.96f && Time.time < walkDeadline) yield return null;
            Input(Vector2.zero);
            yield return null;
            yield return null;

            Transform vehicle = pilot.Car.transform;
            Vector3 passengerDoor = vehicle.TransformPoint(new Vector3(DoorX, 0f, FrontDoorZ));
            Vector3 doorApproach = vehicle.TransformPoint(new Vector3(EntryApproachX, 0f, FrontDoorZ));
            Vector3 approach = pilot.View.transform.position;
            Vector3 doorReach = Vector3.ProjectOnPlane(approach - passengerDoor, Vector3.up);
            Vector3 horizontalPath = Vector3.ProjectOnPlane(approach - doorApproach, Vector3.up);
            if (!Check(pilot.Walking && !pilot.Seated && ExitSide() >= 1.9f &&
                    horizontalPath.magnitude >= .75f && doorReach.magnitude < 1.5f,
                    "on foot beside the passenger door and in reach")) yield break;

            Vector3 wallMiddle = doorApproach + .5f * horizontalPath;
            Vector3 localWall = vehicle.InverseTransformPoint(wallMiddle);
            BoxCollider entryWall = ExitWall("QA: passenger-side entry obstruction", localWall.x, localWall.z, 1.2f);
            try
            {
                Physics.SyncTransforms();
                if (!Check(!CapsuleColumnTouches(entryWall, approach) &&
                        CapsuleColumnTouches(entryWall, wallMiddle) &&
                        !CapsuleColumnTouches(entryWall, doorApproach),
                        "passenger entry wall blocks the approach, not either endpoint")) yield break;

                Input(Vector2.zero, enterOrExit: true);
                yield return new WaitForSeconds(.2f);
                Vector3 walkingDelta = Vector3.ProjectOnPlane(pilot.View.transform.position - approach, Vector3.up);
                if (!Check(!pilot.Seated && pilot.Walking && walkingDelta.magnitude < .05f,
                        "wall blocks passenger entry without moving the player")) yield break;

                entryWall.enabled = false;
                Physics.SyncTransforms();
                Input(Vector2.zero, enterOrExit: true);
                yield return new WaitForSeconds(.2f);
                if (!Check(pilot.Seated && !pilot.Walking && !pilot.CabinView,
                        "clear passenger door allows entry from the same position")) yield break;
            }
            finally
            {
                Destroy(entryWall.gameObject);
            }

            float displacement = Vector3.Distance(start, stopped);
            Debug.Log(FormattableString.Invariant($"KV-NIVA PASS sha={revision} travel_m={displacement:F2} pre_brake_mps={speed:F2} heading_deg={turn:F1}"));
            Application.Quit(0);
        }

        BoxCollider ExitWall(string name, float x, float z, float depth)
        {
            var wall = new GameObject(name) { layer = CollisionLayers.ToUnityLayer(CollisionLayers.World) };
            if (wall.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(wall, gameObject.scene);
            PlaceExitWall(wall.transform, x, z);
            var collider = wall.AddComponent<BoxCollider>();
            collider.size = new Vector3(.04f, 1.5f, depth);
            return collider;
        }

        void PlaceExitWall(Transform wall, float x, float z)
        {
            Transform car = pilot.Car.transform;
            wall.SetPositionAndRotation(car.TransformPoint(new Vector3(x, .9f, z)),
                Quaternion.Euler(0f, car.eulerAngles.y, 0f));
        }

        bool CapsuleColumnTouches(BoxCollider wall, float lateral) =>
            CapsuleColumnTouches(wall, pilot.Car.transform.TransformPoint(new Vector3(lateral, 0f, 0f)));

        static bool CapsuleColumnTouches(BoxCollider wall, Vector3 point)
        {
            // The course's controller has radius .30 m and a vertical shaft at this height.
            point.y = wall.bounds.center.y;
            return (wall.ClosestPoint(point) - point).sqrMagnitude < .30f * .30f;
        }

        float ExitSide() => pilot.Car.transform.InverseTransformPoint(pilot.View.transform.position).x;

        void Input(Vector2 move, bool brake = false, bool enterOrExit = false, bool switchView = false) =>
            pilot.CheckInput = new NivaPilot.PilotInput(move, Vector2.zero, brake, enterOrExit, switchView);

        static bool Check(bool ok, string step)
        {
            if (ok)
            {
                Debug.Log($"KV-NIVA OK {step}");
                return true;
            }
            Debug.LogError($"KV-NIVA FAIL {step}");
            Application.Quit(1);
            return false;
        }

        bool Capture(string name)
        {
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            if (!Check(frame != null, $"rendered frame {name}")) return false;
            try
            {
                Color32[] pixels = frame.GetPixels32();
                var colors = new HashSet<int>();
                int pink = 0, sampled = 0;
                for (int index = 0; index < pixels.Length; index += 17)
                {
                    Color32 pixel = pixels[index];
                    colors.Add((pixel.r >> 4) << 8 | (pixel.g >> 4) << 4 | pixel.b >> 4);
                    if (pixel.r > 205 && pixel.b > 205 && pixel.g < 50) pink++;
                    sampled++;
                }
                File.WriteAllBytes(Path.Combine(report, name), frame.EncodeToPNG());
                Debug.Log($"KV-NIVA FRAME {name} {frame.width}x{frame.height} color_buckets={colors.Count} magenta={pink}/{sampled}");
                if (!Check(frame.width >= 640 && frame.height >= 360 && colors.Count >= 30 && pink < sampled * .01f,
                        $"nonblank frame without widespread missing shaders {name}")) return false;
                if (!pilot.CabinView) return true;
                int rpmTicks = CountDialPixels(pixels, frame.width, frame.height, pilot.Car.TachometerPosition);
                int speedTicks = CountDialPixels(pixels, frame.width, frame.height, pilot.Car.SpeedometerPosition);
                return Check(rpmTicks >= 8 && speedTicks >= 8, $"visible scale markings tachometer={rpmTicks} speedometer={speedTicks}");
            }
            finally
            {
                Destroy(frame);
            }
        }

        int CountDialPixels(Color32[] pixels, int width, int height, Vector3 worldPosition)
        {
            Vector3 center = pilot.View.WorldToViewportPoint(worldPosition);
            Vector3 edge = pilot.View.WorldToViewportPoint(worldPosition + .033f * pilot.Car.transform.right);
            int cx = Mathf.RoundToInt(center.x * width);
            int cy = Mathf.RoundToInt(center.y * height);
            int radius = Mathf.CeilToInt(Mathf.Abs(edge.x - center.x) * width);
            int bright = 0;
            for (int y = Mathf.Max(cy - radius, 0); y <= Mathf.Min(cy + radius, height - 1); y++)
            for (int x = Mathf.Max(cx - radius, 0); x <= Mathf.Min(cx + radius, width - 1); x++)
            {
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > radius * radius) continue;
                Color32 color = pixels[y * width + x];
                // На обеих шкалах метки светло-жёлтые. Нейтральные блики и красный указатель сюда не входят.
                if (color.r >= 146 && color.g >= 153 && color.r > color.b + 14) bright++;
            }
            return bright;
        }
    }
}
