using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    [RequireComponent(typeof(NivaPilot))]
    public sealed class NivaPilotSmoke : MonoBehaviour
    {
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

            var walker = FindFirstObjectByType<CharacterController>();
            if (!Check(walker != null && walker.gameObject.scene == gameObject.scene,
                    "standalone pilot walker found")) yield break;
            Vector3 driverStart = walker.transform.position;
            Vector3 passengerStart = pilot.Car.DriverDoor + pilot.Car.transform.right * 2.07f;
            passengerStart.y = driverStart.y;
            PlaceWalker(walker, passengerStart);
            Input(Vector2.zero, enterOrExit: true);
            yield return null;
            yield return null;
            if (!Check(pilot.Walking && !pilot.Seated && !pilot.CheckInput.Interact, "cannot enter through passenger side")) yield break;

            PlaceWalker(walker, driverStart);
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

            Vector3 beforeRight = pilot.Car.transform.forward;
            Input(new Vector2(.75f, 1f));
            yield return new WaitForSeconds(.65f);
            float turn = SignedYaw(beforeRight, pilot.Car.transform.forward);
            if (!Check(turn > 8f, "right input turns chassis right")) yield break;

            float speed = pilot.Car.Speed;
            Input(Vector2.zero, brake: true, switchView: true);
            float deadline = Time.time + 5f;
            while (pilot.Car.Speed > .12f && Time.time < deadline) yield return null;
            if (!Check(pilot.Car.Speed <= .12f && !pilot.CabinView && pilot.Seated,
                    "brake to a stop and return to exterior")) yield break;

            Vector3 stopped = pilot.Car.transform.position;
            Input(Vector2.zero, enterOrExit: true);
            yield return new WaitForSeconds(.8f);
            if (!Check(!pilot.Seated && pilot.Walking && Vector3.Distance(stopped, pilot.Car.transform.position) < .12f,
                    "exit on foot and vehicle remains parked")) yield break;

            Input(Vector2.zero, enterOrExit: true);
            yield return null;
            yield return null;
            if (!Check(pilot.Seated && !pilot.Walking && !pilot.CabinView, "can re-enter the parked vehicle")) yield break;

            // Start the opposite turn from rest, not during the first turn's yaw transient.
            Input(Vector2.up);
            deadline = Time.time + 2f;
            while (pilot.Car.Speed < 3.5f && Time.time < deadline) yield return null;
            if (!Check(pilot.Car.Speed >= 3.5f, "forward speed for left-turn test")) yield break;
            Vector3 beforeLeft = pilot.Car.transform.forward;
            Input(new Vector2(-.75f, 1f));
            deadline = Time.time + 1.2f;
            float left;
            do
            {
                yield return null;
                left = SignedYaw(beforeLeft, pilot.Car.transform.forward);
            } while (Mathf.Abs(left) < 6f && Time.time < deadline);
            if (!Check(left <= -6f, "left input turns chassis left")) yield break;
            Input(Vector2.zero, brake: true);

            float displacement = Vector3.Distance(start, stopped);
            Debug.Log(FormattableString.Invariant($"KV-NIVA PASS sha={revision} travel_m={displacement:F2} pre_brake_mps={speed:F2} heading_deg={turn:F1}"));
            Application.Quit(0);
        }

        static float SignedYaw(Vector3 from, Vector3 to) =>
            Vector3.SignedAngle(Vector3.ProjectOnPlane(from, Vector3.up),
                Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);

        static void PlaceWalker(CharacterController walker, Vector3 position)
        {
            walker.enabled = false;
            walker.transform.position = position;
            walker.enabled = true;
            Physics.SyncTransforms();
        }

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
