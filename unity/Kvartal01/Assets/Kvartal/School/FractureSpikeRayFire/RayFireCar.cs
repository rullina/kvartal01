using System;
using System.IO;
using System.Collections;
using Kvartal.School.Fracture.Spike;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.School.Fracture.SpikeRayFire
{
    public sealed class RayFireCar : MonoBehaviour
    {
        static int attempt;
        static string log;
        readonly CarRun run = new CarRun();
        readonly RayFireScenarioSource.Scenario wall = new RayFireScenarioSource.Scenario(RayFireScenarioSource.Kind.WallBlast);
        [SerializeField] Material litSurface;
        [SerializeField] Material unlitSurface;

        // Invoked by the editor scene generator; the assets persist in the scene.
        public void AssignSurfaceMaterials(Material lit, Material unlit)
        {
            litSurface = lit;
            unlitSurface = unlit;
        }

        string version, failure;
        bool ready;
        Rigidbody car;
        BoxCollider barrier;
        Camera cam;
        CarCourse course;
        int pedal, steering;
        bool checking, touched;
        string checkFolder;
        float checkStart;
        bool braking, crawl, restarting, reported;
        float readyAt, impactAt;
        Vector3 contact, direction;
        string status = "Разгон до стены";
        GUIStyle label;

        void Start()
        {
            attempt++;
            string stage = "путь к журналу";
            try
            {
                string folder = Path.GetDirectoryName(Application.dataPath);
                log = Path.Combine(folder, "runs.log");
                var args = Environment.GetCommandLineArgs();
                int key = Array.IndexOf(args, "-kvCarCheck");
                checking = key >= 0;
                if (checking)
                {
                    Application.runInBackground = true;
                    string id = Guid.ParseExact(args[key + 1], "N").ToString("N");
                    checkFolder = Directory.CreateDirectory(Path.Combine(folder, "check-" + id)).FullName;
                    log = Path.Combine(checkFolder, "runs.log");
                    checkStart = Time.realtimeSinceStartup;
                }
                Record($"scene={gameObject.scene.name} unity={Application.unityVersion} api={SystemInfo.graphicsDeviceType}");
                string revision = "unknown";
                try
                {
                    string marker = Path.Combine(folder, "rayfire-car.txt");
                    if (File.Exists(marker)) revision = File.ReadAllText(marker).Trim();
                }
                catch (Exception e) { Debug.LogWarning(e.Message); }
                Record($"render pipeline={GraphicsSettings.currentRenderPipeline?.GetType().Name ?? "BuiltIn"} " +
                       $"device={SystemInfo.graphicsDeviceType}");
                stage = "камера и машина";
                BuildCourse(ref stage);
                ready = true;
                Record($"start sha={revision} unity={Application.unityVersion} package={version}");
                StartCoroutine(FirstFrame());
                if (checking) StartCoroutine(CheckDrive());
            }
            catch (Exception e)
            {
                failure = $"Ошибка запуска ({stage})\n{e.GetType().Name}: {e.Message}";
                Record($"startup_failed stage={stage} {e}");
                Debug.LogException(e);
                if (checking) Application.Quit(2);
            }
        }

        IEnumerator FirstFrame()
        {
            yield return new WaitForEndOfFrame();
            Record($"frame_end={Time.frameCount} size={Screen.width}x{Screen.height} camera={cam.isActiveAndEnabled}");
            // Normal launch: keep a local screenshot, not only an active-camera flag.
            // Do not sample twice in automated runs (CheckDrive samples after warmup).
            if (!checking)
            {
                yield return new WaitForSecondsRealtime(.35f);
                yield return new WaitForEndOfFrame();
                try
                {
                    bool visible = SaveFrame("startup", Path.GetDirectoryName(log));
                    Record("startup_frame=" + (visible ? "visible" : "invalid"));
                }
                catch (Exception e)
                {
                    Record("startup_frame=capture_failed");
                    Debug.LogWarning(e);
                }
            }
        }

        void BuildCourse(ref string stage)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var world = SpikeWorld.Create();
            cam = world.Cam;
            cam.fieldOfView = 62; // вертикальный, около 94° по горизонтали при 16:9
            car = gameObject.AddComponent<Rigidbody>();
            car.mass = 1350;
            car.useGravity = false;
            car.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
            car.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            car.interpolation = RigidbodyInterpolation.Interpolate;
            car.position = new Vector3(SpikeGeometry.WallCenter.x, 0, -22);
            var hull = gameObject.AddComponent<BoxCollider>();
            hull.size = new Vector3(1.82f, 1.38f, 4.1f);
            hull.center = new Vector3(0, .86f, 0);
            Follow();
            stage = "площадка и материалы";
            course = new CarCourse(world.Root.transform, transform, litSurface, unlitSurface);
            Record("render surface=" + course.SurfaceShader);
            stage = "стена RayFire";
            version = new RayFireScenarioSource().Version;
            wall.Build(world.Root.transform, null, course.WallMaterial);

            // Отдельная контактная поверхность не даёт RayFire накапливать урон от слабых касаний.
            foreach (Collider c in wall.Target.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(hull, c);
            barrier = new GameObject("Wall contact").AddComponent<BoxCollider>();
            barrier.transform.position = SpikeGeometry.WallCenter;
            barrier.size = new Vector3(SpikeGeometry.WallLength, SpikeGeometry.WallHeight, SpikeGeometry.WallThickness);
            // Исключаем также контакт двух совпадающих коллайдеров.
            foreach (Collider c in wall.Target.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(barrier, c);
            readyAt = Time.time + .30f;
        }

        void Update()
        {
            if (restarting) return;
            if (checking)
            {
                if (ready) Observe();
                if (Time.realtimeSinceStartup - checkStart > 45) FailCheck("timeout");
                return;
            }
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            bool reset = k != null && k.rKey.wasPressedThisFrame;
            bool quit = k != null && k.escapeKey.wasPressedThisFrame;
            pedal = k == null ? 0 : Axis(k.wKey.isPressed, k.sKey.isPressed);
            steering = k == null ? 0 : Axis(k.dKey.isPressed, k.aKey.isPressed);
            braking = k != null && k.spaceKey.isPressed;
            crawl = k != null && k.leftShiftKey.isPressed;
#else
            bool reset = Input.GetKeyDown(KeyCode.R);
            bool quit = Input.GetKeyDown(KeyCode.Escape);
            pedal = Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S));
            steering = Axis(Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A));
            braking = Input.GetKey(KeyCode.Space);
            crawl = Input.GetKey(KeyCode.LeftShift);
#endif
            if (ready) Observe();
            if (quit) Application.Quit();
            if (reset) ResetDrive();
        }

        void ResetDrive()
        {
            restarting = true;
            Record("reset");
            // Полная перезагрузка сцены заезда убирает также объекты из очереди менеджера и старую камеру.
            SceneManager.LoadScene(0, LoadSceneMode.Single);
        }

        // Автопроверка подаёт те же команды, что клавиши. Удар остаётся физическим контактом.
        IEnumerator CheckDrive()
        {
            while (Time.time < readyAt) yield return null;
            yield return new WaitForEndOfFrame();
            if (!cam.isActiveAndEnabled || cam.transform.position.z >= car.position.z ||
                Mathf.Abs(car.position.z + 22f) > .05f || Velocity.sqrMagnitude > .01f ||
                !Intact() || !SaveFrame("start"))
            {
                FailCheck("start");
                yield break;
            }
            if (attempt == 1)
            {
                pedal = 1;
                crawl = true;
                while (!touched && run.ImpactFrame < 0) yield return null;
                pedal = 0;
                braking = true;
                yield return new WaitForSeconds(.5f);
                if (!touched || !Intact() || run.ImpactFrame >= 0)
                {
                    FailCheck("light contact");
                    yield break;
                }
                Record("check=light_ok");
                crawl = braking = false;
                pedal = -1;
                while (car.position.z > -14f) yield return null;
                pedal = 0;
                braking = true;
                while (Velocity.sqrMagnitude > .01f) yield return null;
                braking = false;
            }

            pedal = 1;
            while (run.ImpactFrame < 0) yield return null;
            pedal = 0;
            while (run.BreakFrame < 0 && !reported) yield return null;
            // Не читаем пиксели в замеряемых кадрах контакта и разрушения.
            yield return new WaitForSeconds(.3f);
            yield return new WaitForEndOfFrame();
            if (run.BreakFrame < 0 || barrier.enabled || !SaveFrame("impact"))
            {
                FailCheck("fragments");
                yield break;
            }
            while (!reported) yield return null;
            if (run.PeakBodies <= 0 || run.ContactMs <= 0 || run.BreakMs <= 0)
            {
                FailCheck("metrics");
                yield break;
            }
            if (attempt < 4) ResetDrive();
            else
            {
                Record("check=passed");
                Application.Quit(0);
            }
        }

        bool Intact() => barrier.enabled && wall.Target != null &&
            wall.Target.gameObject.activeInHierarchy && wall.CountFragments() == 0;

        bool SaveFrame(string phase, string folder = null)
        {
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            if (image == null) return false;
            try
            {
                File.WriteAllBytes(Path.Combine(folder ?? checkFolder, $"{attempt}-{phase}.png"), image.EncodeToPNG());
                // Центральное поле без HUD. Сплошная заливка и чёрное окно не проходят.
                int low = 765, high = 0, bright = 0, sampled = 0, errorPink = 0;
                var pixels = image.GetPixels32();
                for (int y = image.height / 4; y < 3 * image.height / 4; y += 8)
                    for (int x = image.width / 4; x < 3 * image.width / 4; x += 8)
                    {
                        var pixel = pixels[y * image.width + x];
                        int value = pixel.r + pixel.g + pixel.b;
                        sampled++;
                        if (value >= 60) bright++;
                        if (pixel.r >= 220 && pixel.b >= 220 && pixel.g <= 35) errorPink++;
                        low = Math.Min(low, value);
                        high = Math.Max(high, value);
                    }
                int brightPercent = sampled == 0 ? 0 : 100 * bright / sampled;
                int pinkPercent = sampled == 0 ? 100 : 100 * errorPink / sampled;
                Record($"capture={phase} range={high - low} bright_pct={brightPercent} error_pink_pct={pinkPercent}");
                return CarRun.FrameLooksVisible(high - low, brightPercent, pinkPercent);
            }
            finally { Destroy(image); }
        }

        static void FailCheck(string reason)
        {
            Record("check=failed reason=" + reason);
            Application.Quit(2);
        }

        static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        Vector3 Velocity
        {
#if UNITY_6000_0_OR_NEWER
            get => car.linearVelocity;
            set => car.linearVelocity = value;
#else
            get => car.velocity;
            set => car.velocity = value;
#endif
        }

        void FixedUpdate()
        {
            if (!ready || restarting || Time.time < readyAt) return;
            float dt = Time.fixedDeltaTime;
            Vector3 forward = car.rotation * Vector3.forward;
            Vector3 velocity = Velocity;
            float speed = Vector3.Dot(velocity, forward);
            float next = CarRun.NextSpeed(speed, pedal, braking, crawl, dt);
            Vector3 lateral = Vector3.MoveTowards(velocity - forward * speed, Vector3.zero, 16 * dt);
            Velocity = forward * next + lateral;
            float turn = steering * Mathf.Clamp(speed * 12, -68, 68);
            car.MoveRotation(Quaternion.AngleAxis(turn * dt, Vector3.up) * car.rotation);
            course.Roll(speed * dt);
        }

        void OnCollisionEnter(Collision hit)
        {
            if (!ready || hit.collider != barrier || restarting || run.ImpactFrame >= 0 || hit.contactCount == 0) return;
            ContactPoint point = hit.GetContact(0);
            float speed = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, point.normal));
            if (!run.Hit(Time.frameCount, speed))
            {
                touched = true;
                status = $"Касание {speed:F1} м/с  ·  стена цела";
                Record($"touch normal_mps={speed:F2}");
                return;
            }
            contact = point.point;
            direction = -point.normal;
            impactAt = Time.unscaledTime;
            status = $"Удар {speed:F1} м/с";
            wall.Target.ApplyDamage(wall.Target.damage.max * 2, contact, .75f);
        }

        void Observe()
        {
            if (run.ImpactFrame < 0 || reported) return;
            int bodies = wall.CountBodies();
            if (bodies > 0 && run.BreakFrame < 0)
            {
                barrier.enabled = false;
                foreach (var fragment in wall.Fragments)
                {
                    if (fragment != null) course.PaintFragment(fragment.gameObject);
                    Rigidbody body = fragment != null ? fragment.physics?.rb : null;
                    if (body == null || body.isKinematic) continue;
                    Vector3 delta = body.worldCenterOfMass - contact;
                    float gain = run.ImpactSpeed / (1 + delta.sqrMagnitude);
                    body.AddForce((direction * .52f + Vector3.up * .17f + delta.normalized * .23f) * gain,
                        ForceMode.VelocityChange);
                }
            }
            run.Sample(Time.frameCount, Time.unscaledDeltaTime * 1000, bodies);
            if (Time.unscaledTime - impactAt < 2f || Time.frameCount <= run.ImpactFrame ||
                run.BreakFrame == Time.frameCount) return;
            Report();
        }

        void Report()
        {
            reported = true;
            if (run.PeakBodies == 0)
            {
                status = "Нет физических осколков  ·  R для повтора";
            }
            Record($"impact normal_mps={run.ImpactSpeed:F2} contact_ms={run.ContactMs:F2} " +
                   $"fragment_frame_ms={run.BreakMs:F2} peak_dynamic_fragments={run.PeakBodies}");
        }

        void LateUpdate()
        {
            if (ready) Follow();
        }

        void Follow()
        {
            Vector3 focus = transform.position + transform.forward * 3.6f + Vector3.up * 1.05f;
            cam.transform.position = transform.position - transform.forward * 6.4f + Vector3.up * 3.55f;
            cam.transform.LookAt(focus);
        }

        void OnGUI()
        {
            if (label == null) label = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            if (!ready)
            {
                GUI.Box(new Rect(16, 16, Screen.width - 32, 220), "");
                GUI.Label(new Rect(32, 32, Screen.width - 64, 190),
                    (failure ?? "Загрузка заезда…") + "\nR — повтор, Esc — выход. Подробности в runs.log.", label);
                return;
            }
            GUI.Box(new Rect(16, 16, 460, 90), "");
            GUI.Label(new Rect(28, 23, 440, 26), $"ЗАЕЗД  {attempt:00}     {Velocity.magnitude * 3.6f:0} км/ч     {version}", label);
            GUI.Label(new Rect(28, 49, 440, 26), status, label);
            string result = run.PeakBodies == 0 ? "Порог удара  6 м/с  ·  21,6 км/ч по нормали"
                : $"Пик тел осколков  {run.PeakBodies}     Кадр удара  {run.ContactMs:F1} мс";
            GUI.Label(new Rect(28, 75, 440, 26), result, label);
            GUI.Box(new Rect(16, Screen.height - 51, 680, 36), "");
            GUI.Label(new Rect(28, Screen.height - 46, 660, 28),
                "WASD  движение     Shift  медленно     Пробел  тормоз     R  заново     Esc  выход", label);
        }

        static void Record(string text)
        {
            string line = $"{DateTime.UtcNow:O} run={attempt} {text}";
            Debug.Log(line);
            try { File.AppendAllText(log, line + Environment.NewLine); }
            catch (Exception e) { Debug.LogWarning(e.Message); }
        }

        void OnDestroy()
        {
            if (run.ImpactFrame >= 0 && !reported)
                Record($"partial normal_mps={run.ImpactSpeed:F2} contact_ms={run.ContactMs:F2} peak_dynamic_fragments={run.PeakBodies}");
            wall.Cleanup();
            course?.Dispose();
        }
    }
}
