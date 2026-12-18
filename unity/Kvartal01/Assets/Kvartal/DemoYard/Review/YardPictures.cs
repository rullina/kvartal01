using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoYard.Review
{
    // Only for the paired -nivaCheck runs. Never starts in normal play.
    public sealed class YardPictures : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (SceneManager.GetActiveScene().name == "CourtyardNiva" &&
                Array.IndexOf(Environment.GetCommandLineArgs(), "-nivaCheck") >= 0)
                Camera.main.gameObject.AddComponent<YardPictures>();
        }

        IEnumerator Start()
        {
            var cam = GetComponent<Camera>();
            var walker = GameObject.Find("Игрок").GetComponent<CharacterController>();
            Transform car = GameObject.Find("Нива").transform;
            bool approach = false, outside = false, cabin = false, left = false;
            int walkFrames = 0;
            var end = new WaitForEndOfFrame();
            yield return end;
            Capture("start", cam);
            while (true)
            {
                yield return end;
                if (!approach && walker.enabled && walker.transform.position.x > -3.4f)
                {
                    approach = true;
                    Capture("door", cam);
                }
                if (!outside && !walker.enabled && car.position.z > -6.8f)
                {
                    outside = true;
                    Capture("drive", cam);
                }
                if (!cabin && !walker.enabled && Vector3.Distance(car.position, transform.position) < 1.5f)
                {
                    cabin = true;
                    Capture("cabin", cam);
                }
                if (!cabin || !walker.enabled) continue;
                if (!left)
                {
                    left = true;
                    Debug.Log($"KV-YARD stop={car.position:F3} angles={car.eulerAngles:F2} feet={walker.transform.position:F3}");
                    Capture("exit", cam);
                }
                walkFrames++;
                if (walkFrames == 35)
                {
                    Capture("back", cam);
                    View("overview", cam, new Vector3(-8, 10, -12), new Vector3(.2f, .25f, 2.2f));
                    View("line", cam, new Vector3(-2, 1.62f, 8.3f), new Vector3(3.4f, 1.32f, 10.6f));
                    View("detail", cam, new Vector3(2.1f, 1.62f, 9.1f), new Vector3(3.4f, 1.5f, 11.2f));
                    yield break;
                }
            }
        }

        static void Capture(string id, Camera cam)
        {
            Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
            try { Save(id, frame, cam); }
            finally { Destroy(frame); }
        }

        // Reuse the same camera and exposure. Restore it before the next Update.
        static void View(string id, Camera cam, Vector3 origin, Vector3 subject)
        {
            RenderTexture rt = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            var frame = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            cam.transform.GetPositionAndRotation(out var position, out var rotation);
            try
            {
                cam.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(subject - origin));
                RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                frame.Apply();
                Save(id, frame, cam);
            }
            finally
            {
                cam.transform.SetPositionAndRotation(position, rotation);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(frame);
            }
        }

        // The route workflow keeps the player on the runner. Emit only the requested screenshots.
        static void Save(string id, Texture2D image, Camera cam)
        {
            string jpeg = Convert.ToBase64String(image.EncodeToJPG(88));
            Debug.Log($"KV-YARD photo={id} eye={cam.transform.position:F3} angles={cam.transform.eulerAngles:F2} fov={cam.fieldOfView} size={jpeg.Length}");
            const int line = 3000;
            for (int i = 0; i < jpeg.Length; i += line)
                Debug.Log($"KV-YARD-JPG {id} {i} {jpeg.Substring(i, Math.Min(line, jpeg.Length - i))}");
        }
    }
}
