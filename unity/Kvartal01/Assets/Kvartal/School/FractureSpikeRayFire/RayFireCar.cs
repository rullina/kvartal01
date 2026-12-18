using System;
using System.IO;
using Kvartal.School.Fracture.Spike;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.School.Fracture.SpikeRayFire
{
    public sealed class RayFireCar : MonoBehaviour
    {
        static int attempt;
        static string revision, log;
        readonly CarRun run = new CarRun();
        readonly RayFireScenarioSource.Scenario wall = new RayFireScenarioSource.Scenario(RayFireScenarioSource.Kind.WallBlast);
        readonly string version = new RayFireScenarioSource().Version;
        Rigidbody car;
        BoxCollider barrier;
        Camera cam;
        CarCourse course;
        int pedal, steering;
        bool braking, crawl, restarting, reported;
        float readyAt, impactAt;
        Vector3 contact, direction;
        string status = "Разгон до стены";
        GUIStyle label;

        // Маркер лежит рядом только с RayFireCar.exe. Boot и автоматическая проба не меняются.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            if (Application.isEditor) return;
            string folder = Path.GetDirectoryName(Application.dataPath);
            string marker = Path.Combine(folder, "rayfire-car.txt");
            if (!File.Exists(marker)) return;
            revision = File.ReadAllText(marker).Trim();
            log = Path.Combine(folder, "runs.log");
            SceneManager.sceneLoaded += StartCourse;
        }

        static void StartCourse(Scene scene, LoadSceneMode mode)
        {
            if (scene.buildIndex != 0 || mode != LoadSceneMode.Single) return;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.GetComponent<Camera>() || root.GetComponent<Light>()) root.SetActive(false);
            new GameObject("Car").AddComponent<RayFireCar>();
        }

        void Start()
        {
            attempt++;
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
            course = new CarCourse(world.Root.transform, transform);
            wall.Build(world.Root.transform, null);
            course.PaintWall(wall.Target.gameObject);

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
            Record($"start sha={revision} unity={Application.unityVersion} package={version}");
        }

        void Update()
        {
            if (restarting) return;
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
            Observe();
            if (quit) Application.Quit();
            if (!reset) return;
            restarting = true;
            Record("reset");
            // Полная перезагрузка Boot убирает также объекты из очереди менеджера и старую камеру.
            SceneManager.LoadScene(0, LoadSceneMode.Single);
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
            if (restarting || Time.time < readyAt) return;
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
            if (hit.collider != barrier || restarting || run.ImpactFrame >= 0 || hit.contactCount == 0) return;
            ContactPoint point = hit.GetContact(0);
            float speed = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, point.normal));
            if (!run.Hit(Time.frameCount, speed))
            {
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
            Vector3 focus = transform.position + transform.forward * 3.6f + Vector3.up * 1.05f;
            cam.transform.position = transform.position - transform.forward * 6.4f + Vector3.up * 3.55f;
            cam.transform.LookAt(focus);
        }

        void OnGUI()
        {
            if (car == null) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { fontSize = 17 };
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
