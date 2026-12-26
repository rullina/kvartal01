using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Kvartal.Vehicles.Niva;
using Kvartal.Vehicles.Niva.UnityAdapters;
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
            pilot = GetComponent<NivaPilot>();
            int rev = Array.IndexOf(args, "-nivaRevision");
            string expected = rev >= 0 && rev + 1 < args.Length ? args[rev + 1] : null;
            revision = pilot.Courtyard ? pilot.SourceRevision : expected ?? "local";
            if (pilot.Courtyard && rev >= 0 && expected != revision)
            {
                Debug.LogError($"KV-NIVA FAIL: source SHA mismatch, expected={expected}, player={revision}");
                Application.Quit(2);
                enabled = false;
                return;
            }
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
            if (!Check(pilot.Walking && !pilot.Seated && pilot.View.isActiveAndEnabled, "start on foot")) yield break;

            int routeScene = pilot.gameObject.scene.handle;
            Vector3 routeStart = pilot.WalkerFeet;
            if (pilot.Courtyard)
            {
                if (!Check(pilot.gameObject.scene.name == "CourtyardNiva" && !pilot.AtDriverDoor(),
                        "courtyard default scene, outside door reach")) yield break;
                Vector3 passengerSide = pilot.Car.DriverDoor + pilot.Car.transform.right * 2.05f;
                passengerSide.y = routeStart.y;
                if (!Check(!pilot.AtDriverDoor(passengerSide), "passenger side is outside driver access")) yield break;
                yield return new WaitForEndOfFrame();
                if (!Capture("courtyard.png")) yield break;
                Input(Vector2.zero, enterOrExit: true);
                yield return null;
                yield return null;
                if (!Check(!pilot.Seated && pilot.Walking, "far-away entry rejected")) yield break;
                Input(Vector2.up);
                float walkDeadline = Time.time + 1.7f;
                while (!pilot.AtDriverDoor() && Time.time < walkDeadline) yield return null;
                if (!Check(pilot.AtDriverDoor() && Vector3.Distance(routeStart, pilot.WalkerFeet) > 2f,
                        "walked to the actual driver door")) yield break;
            }

            Input(Vector2.zero, enterOrExit: true);
            yield return new WaitForSeconds(.32f);
            if (!Check(pilot.Seated && !pilot.Walking && !pilot.CabinView && pilot.Car.Contacts == 4,
                    "seat, exterior camera and four wheel contacts")) yield break;

            Vector3 orbitStart = OrbitDirection();
            for (int quarter = 1; quarter <= 4; quarter++)
            {
                Input(Vector2.zero, look: Vector2.right * 90f);
                yield return null;
                yield return new WaitForEndOfFrame();
                Vector3 expected = Quaternion.AngleAxis(quarter * 90f, Vector3.up) * orbitStart;
                if (!Check(Vector3.Angle(OrbitDirection(), expected) < 5f, $"exterior orbit at {quarter * 90} degrees"))
                    yield break;
            }

            Vector3 start = pilot.Car.transform.position;
            Vector3 heading = pilot.Car.transform.forward;
            Input(Vector2.up);
            yield return new WaitForSeconds(pilot.Courtyard ? 1.55f : 2f);
            if (!Check(pilot.Car.Speed > 2f && Vector3.Dot(pilot.Car.transform.position - start, heading) > (pilot.Courtyard ? 1.2f : 2f),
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
            float eyeHeight = pilot.Car.transform.InverseTransformPoint(pilot.View.transform.position).y;
            if (!Check(Mathf.Abs(eyeHeight - 1.28f) < .005f, $"cabin eye height {eyeHeight:F3} m")) yield break;
            Input(Vector2.up, look: Vector2.right * 150f);
            yield return null;
            yield return new WaitForEndOfFrame();
            Vector3 cabinForward = pilot.Car.transform.InverseTransformDirection(pilot.View.transform.forward);
            if (!Check(Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(cabinForward, Vector3.up),
                    Vector3.up) > 120f, "cabin view turns past the side window")) yield break;

            Input(new Vector2(pilot.Courtyard ? .35f : .75f, 1f));
            yield return new WaitForSeconds(pilot.Courtyard ? .4f : .65f);
            float turn = Vector3.Angle(heading, pilot.Car.transform.forward);
            if (!Check(turn > (pilot.Courtyard ? 2f : 8f), "steering changes chassis heading")) yield break;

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

            if (pilot.Courtyard)
            {
                Vector3 exit = pilot.WalkerFeet;
                if (!Check(pilot.gameObject.scene.handle == routeScene && Vector3.Distance(exit, stopped) < 2.2f &&
                        Vector3.Distance(exit, routeStart) > 2f, "exit beside parked car without reloading or resetting position")) yield break;
                Input(Vector2.down);
                yield return new WaitForSeconds(.45f);
                Input(Vector2.zero);
                if (!Check(pilot.gameObject.scene.handle == routeScene && pilot.Walking && !pilot.Seated &&
                        Vector3.Distance(exit, pilot.WalkerFeet) > .9f && Vector3.Distance(stopped, pilot.Car.transform.position) < .12f,
                        "continued on foot in the same courtyard")) yield break;
                yield return new WaitForEndOfFrame();
                if (!Capture("after-exit.png")) yield break;
                if (!CheckCourtyardDamage() || !CheckLampMounts() || !CheckCourtyardGlazing()) yield break;
            }
            else
            {
                Input(Vector2.zero, enterOrExit: true);
                yield return null;
                yield return null;
                if (!Check(pilot.Seated && !pilot.Walking && !pilot.CabinView, "can re-enter the parked vehicle")) yield break;
            }

            yield return CheckOverturnedWheels();
            if (!overturnedWheelsPassed) yield break;

            if (pilot.Courtyard) Debug.Log($"KV-PLAYABLE PASS sha={revision} scene={pilot.gameObject.scene.name}");
            float displacement = Vector3.Distance(start, stopped);
            Debug.Log(FormattableString.Invariant($"KV-NIVA PASS sha={revision} travel_m={displacement:F2} pre_brake_mps={speed:F2} heading_deg={turn:F1}"));
            Application.Quit(0);
        }

        Vector3 OrbitDirection() =>
            Vector3.ProjectOnPlane(pilot.View.transform.position - pilot.Car.transform.position, Vector3.up);

        bool overturnedWheelsPassed;

        IEnumerator CheckOverturnedWheels()
        {
            NivaPilotCar car = pilot.Car;
            var body = car.GetComponent<Rigidbody>();
            Transform wheel = car.transform.Find("WheelFL");
            if (!Check(wheel, "rollover check has a front wheel")) yield break;
            car.SetDriver(true);
            Quaternion rest = wheel.localRotation;
            body.linearVelocity = car.transform.forward * 5f;
            yield return new WaitForSeconds(.15f);
            yield return new WaitForEndOfFrame();
            if (!Check(car.Contacts > 0 && Quaternion.Angle(rest, wheel.localRotation) > 5f,
                    "wheel rolls before the rollover")) yield break;

            body.position += Vector3.up * 3f;
            body.rotation *= Quaternion.AngleAxis(180f, Vector3.forward);
            body.angularVelocity = body.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(.1f);
            yield return new WaitForEndOfFrame();
            Quaternion overturned = wheel.localRotation;
            yield return new WaitForSeconds(.25f);
            yield return new WaitForEndOfFrame();
            if (!Check(car.Contacts == 0 && Quaternion.Angle(overturned, wheel.localRotation) < .5f,
                    "wheel stops spinning when the car is overturned")) yield break;

            car.Recover();
            yield return new WaitForSeconds(1.5f);
            overturnedWheelsPassed = Check(car.transform.up.y > .98f && car.Contacts == 4 && car.Speed < .5f,
                "reset puts the car back on four wheels");
        }

        bool CheckCourtyardDamage()
        {
            NivaPilotCar car = pilot.Car;
            var damage = car.GetComponent<UnityNivaDamageBehaviour>();
            var bumper = Array.Find(car.GetComponentsInChildren<MeshFilter>(), mesh => mesh.name == "FrontBumper");
            if (!Check(damage && damage.Damage?.Enabled == true && bumper,
                "courtyard vehicle has a live deformation rig and a readable bumper")) return false;

            Mesh mesh = bumper.sharedMesh;
            Vector3[] original = mesh.vertices;
            Vector3 center = mesh.bounds.center;
            Vector3 contact = original[0];
            foreach (Vector3 vertex in original)
                if ((vertex - center).sqrMagnitude < (contact - center).sqrMagnitude) contact = vertex;
            Vector3 hit = bumper.transform.TransformPoint(contact);
            var first = damage.ApplyImpactUnity(hit, -car.transform.forward, damage.Mass * 4).DamageResult;
            var second = damage.ApplyImpactUnity(hit, -car.transform.forward, damage.Mass * 6).DamageResult;
            Vector3[] bent = mesh.vertices;
            float deformation = 0;
            for (int i = 0; i < original.Length; ++i)
                deformation = Mathf.Max(deformation, Vector3.Distance(original[i], bent[i]));
            if (!Check(first.MaxDent > 0 && second.TotalDamage > first.TotalDamage && deformation > .01f,
                $"body mesh accumulates dents ({deformation:F3} m)")) return false;

            damage.ResetAll();
            Vector3[] restored = mesh.vertices;
            for (int i = 0; i < original.Length; ++i)
                if (Vector3.Distance(original[i], restored[i]) > .001f)
                    return Check(false, "vehicle mesh must reset after repeated impacts");
            return Check(damage.Damage.TotalDamage == 0, "vehicle damage resets");
        }

        bool CheckLampMounts()
        {
            NivaPilotCar car = pilot.Car;
            var damage = car.GetComponent<UnityNivaDamageBehaviour>();
            Transform[] nodes = car.GetComponentsInChildren<Transform>();
            foreach (string name in new[] { "HeadlampL", "HeadlampR", "TailLampL", "TailLampR" })
            {
                Transform lamp = Array.Find(nodes, node => node.name == name);
                if (!Check(lamp, $"found {name}")) return false;
                Vector3 rest = lamp.localPosition;
                Vector3 normal = name.StartsWith("Headlamp", StringComparison.Ordinal)
                    ? -car.transform.forward : car.transform.forward;
                damage.ApplyImpactUnity(lamp.position, normal, damage.Mass * 9);
                float shift = Vector3.Distance(rest, lamp.localPosition);
                damage.ResetAll();
                if (!Check(shift > .01f && Vector3.Distance(rest, lamp.localPosition) < .001f,
                        $"{name} follows the shell by {shift:F3} m and resets")) return false;
            }
            return true;
        }

        bool CheckCourtyardGlazing()
        {
            NivaPilotCar car = pilot.Car;
            var damage = car.GetComponent<UnityNivaDamageBehaviour>();
            var renderers = car.GetComponentsInChildren<MeshRenderer>();
            var front = Array.Find(renderers, mesh => mesh.name == "WindowFront");
            var side = Array.Find(renderers, mesh => mesh.name == "WindowDoorL");
            if (!Check(front && side && front.sharedMaterial && side.sharedMaterial,
                "windshield and driver window use imported renderers")) return false;

            Material frontRest = front.sharedMaterial;
            Material sideRest = side.sharedMaterial;
            Vector3 frontCenter = front.bounds.center;
            damage.ApplyImpactUnity(frontCenter, -car.transform.forward, damage.Mass * 5);
            Material cracked = front.sharedMaterial;
            Texture crackPattern = cracked ? cracked.GetTexture("baseColorTexture") : null;
            if (!Check(damage.Damage.GlassStateOf(front.name) == GlassState.Cracked && front.enabled &&
                crackPattern && crackPattern != frontRest.GetTexture("baseColorTexture"),
                "windshield switches to the crack texture after the first contact")) return false;

            damage.ApplyImpactUnity(frontCenter, -car.transform.forward, damage.Mass * 8);
            Material laminated = front.sharedMaterial;
            Texture laminatePattern = laminated ? laminated.GetTexture("baseColorTexture") : null;
            if (!Check(damage.Damage.GlassStateOf(front.name) == GlassState.HeavilyCracked && front.enabled &&
                laminatePattern && laminatePattern != crackPattern,
                "repeat contact leaves the windshield in place with the laminated crack texture")) return false;

            damage.ResetAll();
            Vector3 sideCenter = side.bounds.center;
            damage.ApplyImpactUnity(sideCenter, car.transform.right, damage.Mass * 5);
            if (!Check(damage.Damage.GlassStateOf(side.name) == GlassState.Cracked && side.enabled && side.sharedMaterial == cracked,
                "driver window cracks before it breaks")) return false;
            damage.ApplyImpactUnity(sideCenter, car.transform.right, damage.Mass * 8);
            if (!Check(damage.Damage.GlassStateOf(side.name) == GlassState.Broken && !side.enabled,
                "repeat contact breaks the driver window")) return false;

            damage.ResetAll();
            return Check(front.enabled && side.enabled && front.sharedMaterial == frontRest && side.sharedMaterial == sideRest &&
                damage.Damage.GlassStateOf(front.name) == GlassState.Good && damage.Damage.GlassStateOf(side.name) == GlassState.Good,
                "reset restores both windows and their original materials");
        }

        void Input(Vector2 move, bool brake = false, bool enterOrExit = false, bool switchView = false, Vector2 look = default) =>
            pilot.CheckInput = new NivaPilot.PilotInput(move, look, brake, enterOrExit, switchView);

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
                // Both dials have pale yellow marks. Exclude neutral highlights and the red pointer.
                if (color.r >= 146 && color.g >= 153 && color.r > color.b + 14) bright++;
            }
            return bright;
        }
    }
}
