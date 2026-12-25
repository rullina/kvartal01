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
        bool before, capturing;
        RenderPipelineAsset previousPipeline;
        UniversalRenderPipelineAsset localPipeline;

        void OnEnable()
        {
            // Smooth thin grilles only here. Leave the URP asset for other scenes unchanged.
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            previousPipeline = QualitySettings.renderPipeline;
            localPipeline = Instantiate(urp);
            localPipeline.msaaSampleCount = 4;
            QualitySettings.renderPipeline = localPipeline;
        }

        void OnDisable()
        {
            if (!localPipeline) return;
            if (QualitySettings.renderPipeline == localPipeline)
                QualitySettings.renderPipeline = previousPipeline;
            Destroy(localPipeline);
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

            capturing = Array.IndexOf(Environment.GetCommandLineArgs(), "-kvVisualCapture") >= 0;
            if (capturing) StartCoroutine(Capture());
        }

        void Update()
        {
            if (capturing) return;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) SetClose(false);
            if (kb.digit2Key.wasPressedThisFrame) SetClose(true);
            if (kb.spaceKey.wasPressedThisFrame) SetBefore(!before);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetClose(false);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetClose(true);
            if (Input.GetKeyDown(KeyCode.Space)) SetBefore(!before);
#endif
        }

        void SetClose(bool close)
        {
            if (close) transform.SetPositionAndRotation(closePose.position, closePose.rotation);
            else transform.SetPositionAndRotation(medium.position, medium.rotation);
        }

        // Compare the same geometry. Both modes need leaf alpha to preserve canopy silhouettes.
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
            // Capture size is independent of the runner's desktop.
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
