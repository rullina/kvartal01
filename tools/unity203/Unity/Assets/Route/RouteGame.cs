using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Route
{
    // Lives in the title scene. Only the playable world is loaded and unloaded.
    public sealed class RouteGame : MonoBehaviour
    {
        public const string Level = "RoutePlay";
        public Camera titleCamera;
        public GameObject backdrop;
        internal RouteRun Run { get; private set; }
        internal RouteScene World { get; private set; }
        internal RouteUI Menu { get; private set; }
        internal string FileName { get; private set; }
        internal bool Busy { get; private set; }
        internal bool English { get; private set; }
        internal bool Verifying { get; private set; }
        internal float Progress { get; private set; }
        internal string Error { get; private set; }
        internal RouteDoor Focus { get; private set; }
        int lockedAt;
        float turn;

        internal string Label(string english, string original) => English ? english : original;

        void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();
            English = Array.IndexOf(args,"--route-english")>=0;
            Verifying = Array.IndexOf(args,"--verify-route")>=0;
            string directory = Verifying ? Environment.GetEnvironmentVariable("KV_ROUTE_RUN") :
                Application.persistentDataPath;
            if (Verifying && (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)))
            {
                Debug.LogError("Use RunRoute.ps1 to create an isolated test directory");
                Application.Quit(2);
                enabled = false;
                return;
            }
            FileName = Path.Combine(directory,Verifying ? "verify-route.slot" : "kvartal-01-route.slot");
            Time.fixedDeltaTime = RouteRun.Dt;
            QualitySettings.shadowDistance = 64;
            Run = new RouteRun(FileName);
            Menu = new RouteUI(this);
            ResetInput();
            if (Verifying)
            {
                Application.runInBackground = true;
                StartCoroutine(new RouteAcceptance(this,directory).Execute());
            }
        }

        void ResetInput()
        {
            bool pause = Run.Paused && !Busy;
            AudioListener.pause = pause;
            Time.timeScale = pause ? 0 : 1;
            bool capture = !Busy && !pause && Run.Stage!=Phase.Title && !Verifying;
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
            lockedAt = Time.frameCount;
            Focus = null;
            Menu.Reset();
        }

        internal bool Begin(bool resume)
        {
            if (Busy || Run.Stage!=Phase.Title) return false;
            if (!Run.Begin(resume))
            {
                Error = Label("Couldn’t read the save file", "Не удалось прочитать сохранение");
                Menu.Reset();
                return false;
            }
            Busy = true;
            Progress = 0;
            Error = null;
            ResetInput();
            StartCoroutine(LoadWorld());
            return true;
        }

        IEnumerator LoadWorld()
        {
            // Draw the loading screen before starting disk work.
            yield return null;
            if (!Application.CanStreamedLevelBeLoaded(Level))
            {
                Error = Label("Missing RoutePlay scene. Import the route.", "Нет сцены RoutePlay. Выполните импорт маршрута.");
                FinishTitle();
                yield break;
            }
            var operation = SceneManager.LoadSceneAsync(Level,LoadSceneMode.Additive);
            operation.allowSceneActivation = false;
            float start = Time.unscaledTime;
            while (operation.progress<.9f || Time.unscaledTime-start<.65f)
            {
                Progress = Mathf.Min(operation.progress/.9f,(Time.unscaledTime-start)/.65f);
                yield return null;
            }
            Progress = 1;
            operation.allowSceneActivation = true;
            yield return operation;
            var level = SceneManager.GetSceneByName(Level);
            foreach (var root in level.GetRootGameObjects())
                if (root.TryGetComponent<RouteScene>(out var scene)) World = scene;
            if (!World || !SceneManager.SetActiveScene(level))
            {
                Error = Label("Couldn’t start the route", "Не удалось запустить маршрут");
                yield return SceneManager.UnloadSceneAsync(level);
                FinishTitle();
                yield break;
            }
            backdrop.SetActive(false);
            World.eye.gameObject.SetActive(true);
            Run.Loaded(World);
            Busy = false;
            ResetInput();
            World.Present(Run,Menu.Fov,1);
            if (!Application.isFocused && !Verifying) Pause(true);
        }

        internal void BackToTitle()
        {
            if (!World || Busy) return;
            Busy = true;
            Progress = 0;
            ResetInput();
            StartCoroutine(UnloadWorld());
        }

        IEnumerator UnloadWorld()
        {
            var level = World.gameObject.scene;
            World.gameObject.SetActive(false);
            World = null;
            SceneManager.SetActiveScene(gameObject.scene);
            backdrop.SetActive(true);
            var unload = SceneManager.UnloadSceneAsync(level);
            while (!unload.isDone)
            {
                Progress = unload.progress;
                yield return null;
            }
            FinishTitle();
        }

        void FinishTitle()
        {
            World = null;
            Run = new RouteRun(FileName);
            Busy = false;
            Progress = 0;
            ResetInput();
        }

        internal void Pause(bool value)
        {
            if (Busy || !World || value==Run.Paused) return;
            Run.Pause(value);
            ResetInput();
        }

        internal void Retry()
        {
            if (Busy || !Run.CanRetry) return;
            Run.Retry();
            ResetInput();
            World.Present(Run,Menu.Fov,1);
        }

        internal void Skip()
        {
            if (Busy || !World || Run.Paused || Run.Controlling) return;
            Run.Skip();
            World.Present(Run,Menu.Fov,1);
        }

        internal void Step(float right, float forward, bool sprint=false)
        {
            if (Busy || !World) return;
            var previous = Run.Stage;
            Run.Tick(right,forward,sprint);
            if (Verifying || previous!=Run.Stage) World.Present(Run,Menu.Fov,1);
        }

        internal void UseDoor()
        {
            if (!Busy && Run.Controlling) World.TargetDoor()?.Toggle(World.capsule.transform.position);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !Verifying && World && !Busy) Pause(true);
        }

        void Update()
        {
            if (Busy || Verifying) return;
            if (Run.Stage==Phase.Title || Run.Paused)
            {
                Menu.Keys();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) { Pause(true); return; }
            if (!Run.Controlling)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E) ||
                    Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Skip();
                return;
            }
            if (Input.GetKeyDown(KeyCode.B)) { Retry(); return; }
            if (Cursor.lockState!=CursorLockMode.Locked)
            {
                Pause(true);
                return;
            }
            if (Time.frameCount>lockedAt+1)
            {
                float yaw = Input.GetAxisRaw("Mouse X")*Menu.Sensitivity;
                float pitch = Input.GetAxisRaw("Mouse Y")*Menu.Sensitivity*(Menu.Invert ? 1 : -1);
                Run.Look(yaw,pitch);
            }
            if (Input.GetKeyDown(KeyCode.E)) UseDoor();
        }

        void FixedUpdate()
        {
            if (Busy || Verifying || !World || Run.Paused) return;
            float right = (Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0);
            float forward = (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0);
            Step(right,forward,Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }

        void LateUpdate()
        {
            if (backdrop.activeSelf)
            {
                turn += Time.unscaledDeltaTime*.065f;
                titleCamera.transform.position = new Vector3(19+.45f*Mathf.Sin(turn),2.1f,-28);
                titleCamera.transform.LookAt(new Vector3(9,3.3f,-17));
            }
            if (Busy || !World || Run.Paused) return;
            float blend = (Time.time-Time.fixedTime)/Time.fixedDeltaTime;
            World.Present(Run,Menu.Fov,Verifying ? 1 : Mathf.Clamp01(blend));
            Focus = Run.Controlling ? World.TargetDoor() : null;
        }

        void OnGUI()
        {
            if (Menu!=null) Menu.Draw();
        }

        void OnDestroy()
        {
            Menu?.Dispose();
            Time.timeScale = 1;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
