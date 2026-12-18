using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.VisualDemo
{
    [RequireComponent(typeof(Camera))]
    public sealed class CourtyardView : MonoBehaviour
    {
        [Serializable]
        struct Surface
        {
            public MeshRenderer renderer;
            public Color referenceColor;
            [NonSerialized] public Material original;
        }

        [SerializeField] Transform closePose;
        [SerializeField] Light sun;
        [SerializeField] Material reference;
        [SerializeField] Surface[] surfaces;

        Pose medium;
        Quaternion rotation;
        Color sunlight, sky, horizon, ground;
        float intensity, reflection;
        bool before, capturing, walkWasBefore, footstepsSmoke;
        CourtyardWalk walk;
        Pose walkReturn;
        CursorLockMode walkReturnCursor;

        internal bool WalkSmoke { get; set; }
        internal bool Walking { get; private set; }
        internal Vector3 WalkFeet => Walking ? walk.Feet : default;
        internal bool WalkGrounded => Walking && walk.Grounded;
        internal bool WalkFootstepsReady => walk?.FootstepsReady ?? false;
        internal bool WalkFootstepsPlaying => walk?.FootstepsPlaying ?? false;
        internal int WalkFootstepCount => walk?.FootstepCount ?? 0;
        internal string WalkFootstepClip => walk?.FootstepClip;
        RenderPipelineAsset previousPipeline;
        UniversalRenderPipelineAsset localPipeline;

        void OnEnable()
        {
            // Сглаживаем тонкие решётки только здесь, не меняя ассет URP остальных сцен.
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            previousPipeline = QualitySettings.renderPipeline;
            localPipeline = Instantiate(urp);
            localPipeline.msaaSampleCount = 4;
            QualitySettings.renderPipeline = localPipeline;
        }

        void OnDisable()
        {
            try
            {
                SetWalking(false);
                walk?.Dispose();
                walk = null;
            }
            finally
            {
                if (localPipeline)
                {
                    if (QualitySettings.renderPipeline == localPipeline)
                        QualitySettings.renderPipeline = previousPipeline;
                    Destroy(localPipeline);
                }
            }
        }

        void Start()
        {
            medium = new Pose(transform.position, transform.rotation);
            rotation = sun.transform.rotation;
            intensity = sun.intensity;
            reflection = RenderSettings.reflectionIntensity;
            sunlight = sun.color;
            sky = RenderSettings.ambientSkyColor;
            horizon = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            for (int i = 0; i < surfaces.Length; ++i)
                surfaces[i].original = surfaces[i].renderer.sharedMaterial;

            string[] args = Environment.GetCommandLineArgs();
            capturing = Array.IndexOf(args, "-kvVisualCapture") >= 0;
            footstepsSmoke = Array.IndexOf(args, "-kvCourtyardFootstepSmoke") >= 0;
            if (capturing) StartCoroutine(Capture());
            else if (footstepsSmoke || Array.IndexOf(args, "-kvCourtyardSmoke") >= 0)
            {
                WalkSmoke = true;
                StartCoroutine(CourtyardWalkSmoke.Run(this, footstepsSmoke));
            }
            else if (Array.IndexOf(args, "-visualDemoWalk") >= 0) SetWalking(true);
        }

        void Update()
        {
            if (capturing || WalkSmoke) return;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            bool toggle = kb.tabKey.wasPressedThisFrame;
            if (Walking || toggle)
            {
                var mouse = Mouse.current;
                if (HandleWalkControls(toggle, kb.escapeKey.wasPressedThisFrame, kb.rKey.wasPressedThisFrame,
                        mouse?.leftButton.wasPressedThisFrame == true,
                        new Vector2(Axis(kb.dKey.isPressed, kb.aKey.isPressed), Axis(kb.wKey.isPressed, kb.sKey.isPressed)),
                        (mouse?.delta.ReadValue() ?? Vector2.zero) * .12f)) return;
            }
            if (kb.digit1Key.wasPressedThisFrame) SetClose(false);
            if (kb.digit2Key.wasPressedThisFrame) SetClose(true);
            if (kb.spaceKey.wasPressedThisFrame) SetBefore(!before);
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool toggle = Input.GetKeyDown(KeyCode.Tab);
            if ((Walking || toggle) && HandleWalkControls(toggle, Input.GetKeyDown(KeyCode.Escape),
                    Input.GetKeyDown(KeyCode.R), Input.GetMouseButtonDown(0),
                    new Vector2(Axis(Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A)),
                        Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S))),
                    new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.2f)) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetClose(false);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetClose(true);
            if (Input.GetKeyDown(KeyCode.Space)) SetBefore(!before);
#endif
        }

        static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        bool HandleWalkControls(bool toggle, bool release, bool reset, bool click, Vector2 move, Vector2 look)
        {
            if (!Application.isFocused) return Walking;
            if (toggle)
            {
                SetWalking(!Walking);
                return true;
            }
            if (!Walking) return false;

            if (release) Cursor.lockState = CursorLockMode.None;
            else if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (click) Cursor.lockState = CursorLockMode.Locked;
            }
            else if (reset) ResetWalk();
            else StepWalk(move, look, Time.deltaTime);
            return true;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && Walking && !WalkSmoke) Cursor.lockState = CursorLockMode.None;
        }

        void OnGUI()
        {
            if (!Walking || WalkSmoke) return;
            GUI.Label(new Rect(16, Screen.height - 38, 680, 25), Cursor.lockState == CursorLockMode.Locked
                ? "WASD · идти    Мышь · смотреть    R · в начало    Tab · сравнение    Esc · курсор"
                : "Щелчок · продолжить    Tab · сравнение");
        }

        internal void SetWalking(bool active)
        {
            if (capturing || Walking == active) return;
            Walking = active;
            if (active)
            {
                walkReturn = new Pose(transform.position, transform.rotation);
                walkReturnCursor = Cursor.lockState;
                walkWasBefore = before;
                if (before) SetBefore(false);
                if (walk == null)
                {
                    walk = new CourtyardWalk(transform, gameObject.scene, !WalkSmoke || footstepsSmoke);
                    foreach (var surface in surfaces)
                    {
                        var renderer = surface.renderer;
                        if (renderer && (renderer.name == "Soil" || renderer.name == "Bark"))
                            walk.AddProp(renderer.GetComponent<MeshFilter>());
                    }
                }
                walk.Begin();
                if (!WalkSmoke && Application.isFocused) Cursor.lockState = CursorLockMode.Locked;
            }
            else
            {
                walk.End();
                transform.SetPositionAndRotation(walkReturn.position, walkReturn.rotation);
                if (!WalkSmoke) Cursor.lockState = walkReturnCursor;
                if (walkWasBefore && HasComparisonSurfaces()) SetBefore(true);
            }
        }

        bool HasComparisonSurfaces()
        {
            if (!sun) return false;
            foreach (var surface in surfaces)
                if (!surface.renderer) return false;
            return true;
        }

        internal void ResetWalk()
        {
            if (Walking) walk.Reset();
        }

        internal void StepWalk(Vector2 move, Vector2 look, float dt)
        {
            if (Walking) walk.Step(move, look, dt);
        }

        void SetClose(bool close)
        {
            if (close) transform.SetPositionAndRotation(closePose.position, closePose.rotation);
            else transform.SetPositionAndRotation(medium.position, medium.rotation);
        }

        // Сравнение на той же геометрии. Альфа листьев нужна в обоих режимах для силуэта кроны.
        void SetBefore(bool value)
        {
            before = value;
            var block = new MaterialPropertyBlock();
            foreach (var surface in surfaces)
            {
                surface.renderer.sharedMaterial = before ? reference : surface.original;
                block.SetColor("_BaseColor", surface.referenceColor);
                surface.renderer.SetPropertyBlock(before ? block : null);
            }

            sun.transform.rotation = before ? Quaternion.Euler(50, -30, 0) : rotation;
            sun.intensity = before ? 1f : intensity;
            sun.color = before ? new Color(1f, .95f, .84f) : sunlight;
            RenderSettings.reflectionIntensity = before ? 0 : reflection;
            RenderSettings.ambientMode = before ? AmbientMode.Flat : AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = before ? new Color(.57f, .62f, .67f) : sky;
            RenderSettings.ambientEquatorColor = horizon;
            RenderSettings.ambientGroundColor = ground;
        }

        IEnumerator Capture()
        {
            Debug.Log($"KV-VISUAL Unity {Application.unityVersion} {Application.platform} " +
                      $"{SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} " +
                      $"{GraphicsSettings.currentRenderPipeline} {QualitySettings.activeColorSpace}");
            var camera = GetComponent<Camera>();
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Captures"));
            Directory.CreateDirectory(directory);
            // Размер снимка не зависит от рабочего стола раннера.
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            target.antiAliasing = 4;
            var resolved = new RenderTexture(target.width, target.height, 0, target.format);
            Debug.Log($"KV-VISUAL reflection={RenderSettings.customReflectionTexture}, MSAA request={target.antiAliasing}");
            var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            foreach (bool close in new[] { false, true })
            {
                SetClose(close);
                foreach (bool baseline in new[] { true, false })
                {
                    SetBefore(baseline);
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();

                    var previous = RenderTexture.active;
                    Graphics.Blit(target, resolved);
                    RenderTexture.active = resolved;
                    frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    RenderTexture.active = previous;
                    string name = (close ? "close" : "medium") + (baseline ? "-before" : "-after");
                    File.WriteAllBytes(Path.Combine(directory, name + ".png"), frame.EncodeToPNG());
                    Debug.Log($"KV-VISUAL {name} {transform.position} {transform.rotation} {camera.fieldOfView}°");
                    if (!CheckFrame(frame))
                    {
                        Debug.LogError("KV-VISUAL failed: " + name);
                        Application.Quit(1);
                        yield break;
                    }
                }
            }
            camera.targetTexture = null;
            resolved.Release();
            Destroy(resolved);
            target.Release();
            Destroy(target);
            Destroy(frame);
            Debug.Log("KV-VISUAL PASS 4/4");
            Application.Quit(0);
        }

        static bool CheckFrame(Texture2D frame)
        {
            var pixels = frame.GetPixels32();
            int pink = 0;
            double sum = 0, squared = 0;
            foreach (var p in pixels)
            {
                if (p.r > 200 && p.g < 45 && p.b > 200) pink++;
                double luma = .2126 * p.r + .7152 * p.g + .0722 * p.b;
                sum += luma;
                squared += luma * luma;
            }
            double mean = sum / pixels.Length;
            double sigma = Math.Sqrt(squared / pixels.Length - mean * mean);
            Debug.Log($"KV-VISUAL mean={mean:F1} sigma={sigma:F1} pink={pink}");
            return mean > 10 && mean < 245 && sigma > 8 && pink < pixels.Length / 1000;
        }
    }
}
