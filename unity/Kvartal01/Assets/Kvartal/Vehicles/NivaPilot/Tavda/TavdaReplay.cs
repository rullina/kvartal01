using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using InputFrame = Kvartal.Vehicles.Pilot.NivaPilot.PilotInput;

namespace Kvartal.Vehicles.Pilot
{
    // Opt-in desktop QA. Drive Update and FixedUpdate, never assign actor or camera poses.
    [DisallowMultipleComponent]
    public sealed class TavdaReplay : MonoBehaviour
    {
        static readonly WaitForEndOfFrame End = new WaitForEndOfFrame();
        static int lap;
        static bool Flag(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;
        internal static bool Requested => Flag("-kvTavdaReplay");
        static readonly bool Sweep = Flag("-kvTavdaSweep");
        static readonly bool Realtime = Flag("-kvTavdaRealtime");
        static readonly bool Pair = Flag("-kvTavdaPair");
        static bool Extended => !Pair && !Flag("-kvTavdaShort");
        static bool Single => Flag("-kvTavdaOnce");

        NivaPilot pilot;
        TavdaWorld world;
        string output, stage;
        readonly List<double> intervals = new List<double>(6000);
        readonly List<string> samples = new List<string>(6000);
        double clock;
        bool ignore, measuring, finished;
        long peakBytes;
        int airborne, grounded, wheelSamples, lowWheels;
        float walkDistance, driveDistance;
        Vector3 last;
        bool wasSeated;
        int errors;
        int cameraProbes;

        internal void Bind(TavdaWorld district, NivaPilot player)
        {
            world = district;
            pilot = player;
            Application.runInBackground = true;
            if (!Realtime) Time.captureFramerate = 30;
            if (lap == 0) lap = 1;
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-kvTavdaReplay");
            if (index < 0 || index + 1 == args.Length || !Path.IsPathRooted(args[index + 1]))
                throw new ArgumentException("Expected absolute Tavda QA directory");
            output = Path.Combine(args[index + 1], "lap-" + lap);
            if (Directory.Exists(output)) throw new IOException("Keep previous evidence. Choose a new QA directory.");
            Directory.CreateDirectory(output);
            Application.logMessageReceived += Observe;
        }

        void OnDestroy() => Application.logMessageReceived -= Observe;

        void Observe(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert ||
                message.StartsWith("Non-Legacy animations cannot be sampled", StringComparison.Ordinal)) ++errors;
        }

        // Run nested enumerators here so every failed assertion exits the process with a code.
        IEnumerator Start()
        {
            yield return null;
            pilot.DrivingCheck = true;
            var pending = new Stack<IEnumerator>();
            pending.Push(Route());
            while (pending.Count != 0)
            {
                object step;
                try
                {
                    IEnumerator task = pending.Peek();
                    if (!task.MoveNext()) { pending.Pop(); continue; }
                    step = task.Current;
                    if (step is IEnumerator child) { pending.Push(child); continue; }
                    if (measuring) Sample();
                    Require(errors == 0, "runtime error");
                    Require(world.Recoveries == 0, "unexpected recovery");
                }
                catch (Exception error)
                {
                    pilot.CheckInput = InputFrame.Paused;
                    Debug.LogError(FormattableString.Invariant($"KV-TAVDA FAIL lap={lap} stage={stage} foot={pilot.WalkerFeet:F4} car={pilot.Car.transform.position:F4} speed={pilot.Car.Speed:F2} wheels={pilot.Car.Contacts} ground={pilot.OnGround} error={error}"));
                    if (measuring) Summary();
                    Application.Quit(5);
                    yield break;
                }
                yield return step;
            }
            if (!finished) { Debug.LogError("KV-TAVDA FAIL no exit"); Application.Quit(6); }
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        void Mark(string name)
        {
            stage = name;
            Vector3 p = pilot.PlayerPosition;
            Debug.Log(FormattableString.Invariant($"KV-TAVDA STAGE lap={lap} name={name} cell={world.At(p)} at={p:F3} wheels={pilot.Car.Contacts} loaded={world.Count} t={Time.time:F2}"));
        }

        void Sample()
        {
            Vector3 point = pilot.Seated ? pilot.Car.transform.position : pilot.WalkerFeet;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!Realtime || Time.frameCount % 6 == 0)
            {
                var eye = pilot.View.transform.position;
                Require(!Physics.CheckSphere(eye, .08f, NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore),
                    "camera contact at " + eye);
                ++cameraProbes;
            }
            if (clock > 0 && !ignore)
            {
                double ms = (now - clock) * 1000;
                intervals.Add(ms);
                if (intervals.Count % 10 == 1) peakBytes = Math.Max(peakBytes, Profiler.GetTotalAllocatedMemoryLong());
                samples.Add(FormattableString.Invariant($"{Time.frameCount},{Time.time:F4},{ms:F3},{stage},{world.At(point)},{point.x:F4},{point.y:F4},{point.z:F4},{(pilot.Seated ? 1 : 0)},{(pilot.OnGround ? 1 : 0)},{pilot.Car.Contacts},{pilot.Car.Speed:F3},{world.Count},{world.Loads},{world.Unloads},{world.Recoveries}"));
            }
            if (clock > 0 && wasSeated == pilot.Seated)
            {
                float distance = Vector3.ProjectOnPlane(point - last, Vector3.up).magnitude;
                Require(distance <= Mathf.Max(1.4f, 14f * Time.deltaTime), "large unscripted displacement");
                if (pilot.Seated)
                {
                    driveDistance += distance;
                    ++wheelSamples;
                    if (pilot.Car.Contacts < 3) ++lowWheels;
                }
                else
                {
                    walkDistance += distance;
                    if (pilot.OnGround) ++grounded;
                    else ++airborne;
                }
            }
            last = point;
            clock = now;
            wasSeated = pilot.Seated;
            ignore = false;
        }

        void Summary()
        {
            measuring = false;
            if (intervals.Count == 0) return;
            samples.Insert(0, "frame,sim_s,wall_ms,stage,cell,x,y,z,seated,grounded,wheels,speed_mps,resident,loads,unloads,recoveries");
            File.WriteAllLines(Path.Combine(output, "frames.csv"), samples);
            Debug.Log($"KV-TAVDA CAMERA probes={cameraProbes} radius_m=0.08");
            intervals.Sort();
            double Quantile(float p) => intervals[Mathf.FloorToInt((intervals.Count - 1) * p)];
            Debug.Log(FormattableString.Invariant($"KV-TAVDA SUMMARY lap={lap} timing={(Realtime ? "live" : "fixed30")} frames={intervals.Count} wall_p50={Quantile(.5f):F2} wall_p95={Quantile(.95f):F2} wall_p99={Quantile(.99f):F2} wall_max={Quantile(1):F2} peak_unity_bytes={peakBytes} walk_m={walkDistance:F1} drive_m={driveDistance:F1} grounded={grounded} air={airborne} wheels_low={lowWheels}/{wheelSamples} loads={world.Loads} unloads={world.Unloads} recoveries={world.Recoveries}"));
        }

        void Capture(string label)
        {
            if (Realtime) return;
            if (lap > 1 && label != "school" && label != "cabin" && label != "exit") return;
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            Require(frame && frame.width >= 640 && frame.height >= 360, "capture unavailable");
            try
            {
                var pixels = frame.GetPixels32();
                int pink = 0, sampled = 0;
                var colors = new HashSet<int>();
                for (int i = 0; i < pixels.Length; i += 17)
                {
                    var c = pixels[i];
                    colors.Add(((c.r >> 4) << 8) | ((c.g >> 4) << 4) | (c.b >> 4));
                    if (c.r > 205 && c.b > 205 && c.g < 50) ++pink;
                    ++sampled;
                }
                File.WriteAllBytes(Path.Combine(output, label + ".png"), frame.EncodeToPNG());
                Debug.Log($"KV-TAVDA FRAME lap={lap} name={label} palette={colors.Count} pink={pink}/{sampled}");
                Require(colors.Count >= 30 && pink < .01f * sampled, "blank or invalid shader frame " + label);
            }
            finally { Destroy(frame); ignore = true; }
        }

        void Controls(float forward = 0, bool brake = false, bool use = false, bool camera = false,
            float yaw = 0, float pitch = 0, bool run = false, float steer = 0)
        {
            pilot.CheckInput = new InputFrame(new Vector2(steer, forward), new Vector2(yaw, pitch),
                brake, use, camera, run, false, false, false);
        }

        IEnumerator Rest(int frames, bool brake = false)
        {
            Controls(brake: brake);
            if (Realtime)
            {
                double until = Time.realtimeSinceStartupAsDouble + frames / 30.0;
                do { yield return End; } while (Time.realtimeSinceStartupAsDouble < until);
                yield break;
            }
            while (frames-- > 0) yield return End;
        }

        static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        static float Heading(Vector2 delta) => Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;

        IEnumerator Face(Vector2 target, float pitch = 6)
        {
            float aim = Heading(target - Flat(pilot.WalkerFeet));
            for (int i = 0; i < 60; ++i)
            {
                var angles = pilot.View.transform.eulerAngles;
                float dx = Mathf.DeltaAngle(angles.y, aim), dy = Mathf.DeltaAngle(pitch, angles.x);
                if (Mathf.Abs(dx) + Mathf.Abs(dy) < .35f) break;
                Controls(yaw: Mathf.Clamp(dx,-12,12), pitch: Mathf.Clamp(dy,-8,8));
                yield return End;
            }
            yield return Rest(3);
        }

        IEnumerator Walk(Vector2 target, string section, float tolerance = .28f, bool run = false)
        {
            Mark(section);
            yield return Face(target);
            float best = float.MaxValue;
            float improvement = Time.time;
            float deadline = Time.time + 10 + Vector2.Distance(Flat(pilot.WalkerFeet), target);
            while (true)
            {
                Vector2 delta = target - Flat(pilot.WalkerFeet);
                if (delta.magnitude <= tolerance) break;
                if (delta.magnitude < best - .035f) { best = delta.magnitude; improvement = Time.time; }
                Require(Time.time < deadline && Time.time - improvement < 2.2f, "walker blocked, remaining " + delta.magnitude);
                float dx = Mathf.DeltaAngle(pilot.View.transform.eulerAngles.y, Heading(delta));
                Controls(Mathf.Abs(dx) < 28 ? 1 : 0, yaw: Mathf.Clamp(dx,-12,12), run: run && delta.magnitude > 3);
                yield return End;
            }
            yield return Rest(6);
            Require(!pilot.Seated && pilot.Walking, "lost walker");
            Require(world.Loaded(world.At(pilot.WalkerFeet)), "walking outside loaded district");
        }

        IEnumerator Stroll()
        {
            var path = TavdaGuide.Path;
            Capture("school");
            if (!Realtime && lap == 1)
            {
                var guide = world.GetComponent<TavdaGuide>();
                guide.ToggleCredits();
                yield return Rest(2);
                Capture("credits");
                guide.ToggleCredits();
                yield return Rest(2);
            }
            measuring = true;
            Controls(use:true);
            yield return End;
            Require(!pilot.Seated && !pilot.AtDriverDoor(), "remote driver access");
            float ground = pilot.WalkerFeet.y;
            yield return Walk(path[0], "stairs");
            // The street-facing plaque is on the left of the door. Its text
            // advances to the right. Keep this independent of path progression.
            var camera = pilot.View;
            var sign = camera.WorldToViewportPoint(new Vector3(1227.304f, 37.971f, -331.015f));
            var door = camera.WorldToViewportPoint(new Vector3(1225.434f, 37.971f, -330.50f));
            Require(sign.z > 0 && sign.x > 0 && sign.x < door.x && door.x < 1, "school orientation");
            Debug.Log($"KV-TAVDA ORIENTATION plaque={sign.x:F3} door={door.x:F3} east=-X north=-Z");
            Capture("steps");
            yield return Walk(path[1], "landing", .16f);
            Require(pilot.OnGround && pilot.WalkerFeet.y > ground + .46f, "stair rise");
            Capture("entrance");
            Mark("door-stop");
            yield return Face(TavdaSpace.XZ(-1225.38f,-330.69f));
            Controls(1);
            float until = Time.time + .65f;
            while (Time.time < until) yield return End;
            yield return Rest(6);
            Require(pilot.WalkerFeet.z > -330.70f && pilot.OnGround && pilot.WalkerFeet.y > ground + .46f, "exterior door breached");
            yield return Walk(path[0], "descend");
            Require(Mathf.Abs(pilot.WalkerFeet.y - ground) < .14f, "did not descend to yard");
            Capture("gate");
            yield return Walk(path[2], "gate");
            yield return Walk(path[3], "footpath");
            yield return Walk(path[4], "fence", .35f, true);
            yield return Walk(path[5], "junction", .35f, true);
            Capture("avenue");
            yield return Walk(path[6], "bend", .35f, true);
            yield return Walk(path[7], "grade", .35f, true);
            Require(pilot.WalkerFeet.y < ground - .79f && pilot.OnGround, "grade did not reach lower surface");
            yield return Walk(path[8], "east-side");
            Require(world.At(pilot.WalkerFeet) == "Q01", "Q01 approach");
            yield return Walk(path[9], "seam-east", .22f);
            yield return Walk(path[10], "walk-south");
            Require(world.At(pilot.WalkerFeet) == "Q02" && pilot.OnGround, "Q02 arrival");
            yield return Face(TavdaSpace.XZ(-1224.9f, -169.2f), 2);
            Capture("kirova");
            yield return Walk(path[11], "crosswalk");
            yield return Walk(path[12], "walk-north");
            Require(world.At(pilot.WalkerFeet) == "Q01" && pilot.OnGround, "return to Q01");
            var car = pilot.Car.transform;
            yield return Walk(Flat(car.TransformPoint(TavdaGuide.DoorApproach)), "driver-approach", .28f, true);
            yield return Walk(Flat(car.TransformPoint(TavdaGuide.DriverStand)), "driver-door");
            yield return Face(Flat(pilot.Car.DriverDoor), 13);
            Require(pilot.AtDriverDoor() && pilot.OnGround, "driver side unreachable");
            Capture("driver");
        }

        IEnumerator Drive()
        {
            var car = pilot.Car;
            Mark("board");
            Controls(use:true);
            yield return End;
            yield return Rest(13);
            Require(pilot.Seated && !pilot.Walking && !pilot.CabinView && car.Contacts == 4, "seat and wheel contact");
            Capture("exterior");
            Mark("drive-south");
            Vector3 start = car.transform.position;
            Vector3 roadRight = Quaternion.Euler(0, TavdaWorld.CarYaw, 0) * Vector3.right;
            float until = Time.time + 22;
            bool motionCheck = false;
            while (car.transform.position.z < -202.8f)
            {
                Require(Time.time < until && car.transform.position.z >= start.z - .75f, "Niva stalled or reversed");
                bool check = !motionCheck && car.Speed > 2.0f;
                float yaw = Mathf.DeltaAngle(car.transform.eulerAngles.y, TavdaWorld.CarYaw);
                float lateral = Vector3.Dot(start - car.transform.position, roadRight);
                float axis = Mathf.Clamp(.045f * yaw + .11f * lateral, -.28f, .28f);
                Controls(Mathf.Clamp01((4f-car.Speed)*.72f), use:check, camera:check, steer:axis);
                yield return End;
                if (check)
                {
                    Require(pilot.Seated && pilot.CabinView, "exit at speed was accepted or no cabin view");
                    motionCheck = true;
                    Capture("cabin");
                }
            }
            Require(motionCheck && car.Contacts == 4 && world.At(car.transform.position) == "Q02", "four-wheel crossing");
            Require(Mathf.Abs(car.transform.position.x - 1222.9f) < 2.2f, "off road after seam");
            Mark("brake");
            Controls(brake:true);
            while (car.Speed > .10f && Time.time < until) yield return End;
            yield return Rest(12, true);
            Require(car.Speed <= .15f && car.Contacts == 4 && car.transform.position.z < -189f, "braking runout");
            Controls(brake:true, camera:true);
            yield return End;
            yield return Rest(10, true);
            Capture("south");
            Mark("exit");
            Controls(brake:true, use:true);
            yield return End;
            yield return Rest(32);
            Require(!pilot.Seated && pilot.Walking && pilot.OnGround && pilot.AtDriverDoor(), "safe driver exit");
            Require(world.At(pilot.WalkerFeet) == "Q02", "safe exit in Q02");
            Require(world.GetComponent<TavdaGuide>().CompletedDrive, "exit guide did not advance");
            Capture("exit");
            var feet = pilot.WalkerFeet;
            yield return Walk(Flat(feet + car.transform.forward * 3f), "after-exit");
            Require(pilot.OnGround && Vector3.Distance(feet,pilot.WalkerFeet) > 2f, "exit movement");
            yield return Face(TavdaSpace.XZ(-1227.9f,-172.5f), 1);
            Capture("frontage");
        }

        IEnumerator LookAtLot(long feature, float yaw, float pitch, string label)
        {
            yield return Settle();
            float radians = -yaw * Mathf.Deg2Rad;
            yield return Face(Flat(pilot.WalkerFeet) + 12 * new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)), pitch);
            yield return Rest(6);
            Require(world.Loaded("K" + feature), "missing lot " + feature);
            Require(pilot.OnGround, "walker lost ground at lot " + feature + " feet=" + pilot.WalkerFeet);
            var camera = pilot.View.transform;
            long first = 0;
            if (Physics.Raycast(camera.position, camera.forward, out var hit, 28f,
                NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) &&
                hit.collider.TryGetComponent<TavdaAddress>(out var address)) first = address.Feature;
            Debug.Log(FormattableString.Invariant($"KV-TAVDA LOT expected={feature} contact={first} at={camera.position:F3} view={camera.eulerAngles:F1}"));
            Require(first == feature, "Kirova frontage contact " + feature);
            var expected = Array.Find(world.Release.lots, entry => entry.feature == feature);
            var shown = world.GetComponent<TavdaGuide>().ViewedAddress;
            Require(expected != null && shown == "Kirova " + expected.label, "Stale address " + shown + " for " + feature);
            Debug.Log($"KV-TAVDA ADDRESS hit={feature} displayed={shown}");
            Capture(label);
        }

        IEnumerator Kirova()
        {
            var street = TavdaGuide.Frontage;
            yield return Walk(street[0], "kirova-junction", .26f, true);
            yield return Walk(street[1], "kirova-east", .16f, true);
            yield return LookAtLot(274846201, 162f, -4f, "kirova-east");
            yield return Walk(street[2], "birch");
            yield return Walk(street[3], "kirova-59", .16f);
            yield return LookAtLot(274846205, 161f, 4f, "kirova-59");
            yield return Walk(street[4], "kirova-59-gate", .16f);
            yield return LookAtLot(274846205, 200f, 4f, "kirova-59-gate");
            yield return Walk(street[5], "kirova-59a", .16f);
            yield return LookAtLot(274846208, 162f, -3f, "kirova-59a");
            yield return Walk(TavdaGuide.East, "east-q03", .28f, true);
            yield return Settle();
            Require(world.At(pilot.WalkerFeet) == "Q03" && pilot.OnGround, "Q03 arrival");
            Capture("east-q03");
            yield return Walk(street[5], "west-q02", .26f, true);
            Require(world.At(pilot.WalkerFeet) == "Q02" && pilot.OnGround, "return from Q03");
            Require(!world.Loaded("Q06") && world.Unloads > 0, "north neighbor never left the live window");
            int writes = world.Loads;
            for (int i = street.Length - 2; i >= 0; --i) yield return Walk(street[i], "west-" + i, .26f, true);
            // Return along the east side of the road, clear of the parked Niva.
            for (int i = 10; i >= 2; --i) yield return Walk(TavdaGuide.Path[i], "school-" + i, .26f, true);
            yield return Walk(TavdaWorld.Gate, "return");
            yield return Face(TavdaGuide.Path[0]);
            yield return Settle();
            Require(world.Loaded("Q06") && world.Loads > writes && world.At(pilot.WalkerFeet) == "Q01",
                "live north neighbor failed to return");
            TavdaLandmarks.Check(world);
            Require(world.GetComponent<TavdaGuide>().BackAtSchool, "return guide incomplete");
            Capture("return");
            Debug.Log($"KV-TAVDA RETURN live=true neighbor=Q06 loaded={world.Loads} unloaded={world.Unloads}");
        }

        static int Active<T>() where T : Behaviour
        {
            int n = 0;
            foreach (T v in UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None))
                if (v.isActiveAndEnabled) ++n;
            return n;
        }

        void Audit()
        {
            int cameras = Active<Camera>(), listeners = Active<AudioListener>(),
                pilots = Active<NivaPilot>(), cars = Active<NivaPilotCar>(),
                districts = Active<TavdaWorld>(), events = Active<UnityEngine.EventSystems.EventSystem>();
            Debug.Log($"KV-TAVDA AUDIT lap={lap} cameras={cameras} listeners={listeners} pilots={pilots} cars={cars} worlds={districts} events={events} profile={pilot.PauseMenu != null}");
            Require(listeners == 1 && pilots == 1 && cars == 1 && districts == 1 && events <= 1, "duplicate or missing game components");
            Require(cameras == 1 && pilot.View.isActiveAndEnabled, "unexpected camera");
            Require(pilot.InTavda && pilot.Courtyard && pilot.PauseMenu != null && pilot.gameObject.scene.name == "CourtyardNiva", "wrong scene");
            Require(!GameObject.Find("Daytime courtyard"), "old geometry remained active");
            foreach (var batch in world.GetComponentsInChildren<MeshRenderer>())
            {
                if (batch.gameObject.layer != TavdaPayload.Layer) continue;
                foreach (var m in batch.sharedMaterials)
                    Require(m && m.shader && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader", "unavailable material");
            }
        }

        IEnumerator Settle()
        {
            double until = Time.realtimeSinceStartupAsDouble + 70;
            while (!world.Stable)
            {
                Require(Time.realtimeSinceStartupAsDouble < until, "window failed to settle");
                yield return End;
            }
        }

        IEnumerator Windows()
        {
            // Independent load/unload test. No virtual viewpoint is counted as traversal.
            Mark("residency-only");
            bool evicted = false;
            var visit = new HashSet<string>();
            var sites = new HashSet<long>();
            int writes = world.Unloads;
            foreach (var c in world.Release.cells)
            {
                float[] b = c.bounds;
                var flat = TavdaSpace.XZ(.5f*(b[0]+b[2]), .5f*(b[1]+b[3]));
                Require(world.Ground(flat, out var center), "floor at " + c.id);
                world.TestWindow(center);
                yield return Settle();
                Require(world.Loaded(c.id) && world.At(center) == c.id && visit.Add(c.id), "cell selection " + c.id);
                evicted |= !world.Loaded("Q01");
                foreach (var lot in world.Release.lots) if (world.Loaded("K" + lot.feature)) sites.Add(lot.feature);
                Audit();
                Debug.Log($"KV-TAVDA WINDOW test=synthetic focus={c.id} resident={world.Count} loads={world.Loads} unloads={world.Unloads}");
            }
            world.TestWindow(null);
            yield return Settle();
            Require(evicted && world.Unloads > writes && world.Loaded("Q01") && world.Loaded("Q02"), "district return");
            Require(visit.Count == 24 && sites.Count == 18, "full district activation");
            TavdaLandmarks.Check(world);
            Debug.Log($"KV-TAVDA WINDOWS test=synthetic cells={visit.Count} lots={sites.Count} returned=true");
        }

        IEnumerator Route()
        {
            Mark("start");
            yield return Rest(24);
            yield return Settle();
            Require(!pilot.Seated && pilot.OnGround && pilot.Car.Contacts == 4, "spawn");
            Require(world.At(pilot.WalkerFeet) == "Q01" && world.Loaded("Q01") && world.Loaded("Q02"), "pair missing");
            if (Extended) Require(world.Loaded("Q06"), "missing initial neighbor");
            float height = pilot.View.transform.position.y - pilot.WalkerFeet.y;
            Require(Mathf.Abs(height - 1.59f) < .035f && Mathf.Abs(pilot.WalkingController.height - 1.74f) < .02f,
                "standing scale changed");
            Debug.Log(FormattableString.Invariant($"KV-TAVDA SCALE standing={pilot.WalkingController.height:F3} eye={height:F3}"));
            Audit();
            TavdaLandmarks.Check(world);
            yield return Stroll();
            yield return Drive();
            if (Extended) yield return Kirova();
            yield return Settle();
            Require(walkDistance > 155 && driveDistance > 22 && lowWheels == 0, "traversal extent or contact");
            Summary();
            Audit();
            if (!Single && lap == 1)
            {
                Mark("pause");
                pilot.PauseMenu.Escape();
                yield return Rest(6);
                Require(Time.timeScale == 0 && pilot.MenuPaused && AudioListener.pause, "pause state");
                Capture("pause");
                pilot.PauseMenu.Escape();
                yield return Rest(5);
                Require(Time.timeScale > 0 && !pilot.MenuPaused && !AudioListener.pause, "resume state");
                pilot.PauseMenu.Escape();
                yield return Rest(4);
                Require(pilot.MenuPaused, "second pause");
                Mark("restart");
                ++lap;
                pilot.PauseMenu.Restart();
                double limit = Time.realtimeSinceStartupAsDouble + 50;
                while (Time.realtimeSinceStartupAsDouble < limit) yield return End;
                throw new TimeoutException("restart never replaced the scene");
            }
            if (Sweep && !Pair) yield return Windows();
            Require(errors == 0 && world.Recoveries == 0, "error or recovery");
            finished = true;
            Debug.Log($"KV-TAVDA PASS game={pilot.SourceRevision} map={TavdaPayload.MapPin} sha={TavdaPayload.IndexSha} laps={lap} pair={Pair} sweep={Sweep && !Pair} simulated_input=true");
            Application.Quit(0);
        }
    }
}
