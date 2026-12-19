using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kvartal.School.FirePreview
{
    static class FireRoomPlayerCheck
    {
        const string Marker = "KV-FIRE-WIN64";

        public static void TryStart(FireRoomPreview room, Vector3 spawn)
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-kvFireRoomCheck") < 0) return;

            int revision = Array.IndexOf(args, "-kvFireRevision");
            string scene = SceneManager.GetActiveScene().name;
            if (!Check(scene == "FireRoom", $"Unexpected scene {scene}")) return;
            if (!Check(revision < 0 || (revision + 1 < args.Length && args[revision + 1] == room.buildRevision),
                    $"Unexpected build revision {room.buildRevision}")) return;

            Debug.Log($"{Marker} READY sha={room.buildRevision} scene={scene} graphics={SystemInfo.graphicsDeviceType}");
            room.StartCoroutine(Run(room, spawn));
        }

        // The runner sends regular OS key events. The check observes the actual player and scene state.
        static IEnumerator Run(FireRoomPreview room, Vector3 spawn)
        {
            for (int pass = 1; pass <= 2; ++pass)
            {
                Phase(pass, "walk-in");
                yield return WaitFor(() => room.player.transform.position.z >= .9f, 15f);
                if (!Check(room.player.transform.position.z >= .9f && room.pane.activeInHierarchy,
                        $"pass={pass} entry while the window is intact, feet={room.player.transform.position}, pane={room.pane.activeInHierarchy}"))
                    yield break;
                Phase(pass, "inside");

                yield return WaitFor(() => !room.pane.activeInHierarchy, 20f);
                if (!Check(!room.pane.activeInHierarchy && room.fragments.particleCount > 0,
                        $"pass={pass} window breaks and emits fragments")) yield break;
                yield return WaitFor(() => FlamesAndSmokeVisible(room), 20f);
                if (!Check(FlamesAndSmokeVisible(room), $"pass={pass} ceiling, window and smoke emit")) yield break;
                Debug.Log($"{Marker} pass={pass} effects window={room.window.particleCount} " +
                    $"ceiling={room.ceiling.particleCount} smoke={room.smoke.particleCount}");

                if (pass == 1) yield return VerifyRenderedWindow(room);

                Phase(pass, "walk-out");
                yield return WaitFor(() => room.player.transform.position.z <= -.9f, 15f);
                if (!Check(room.player.transform.position.z <= -.9f && !room.pane.activeInHierarchy,
                        $"pass={pass} exit after the window breaks")) yield break;

                Phase(pass, "reset");
                yield return WaitFor(() => room.pane.activeInHierarchy, 10f);
                if (!Check(room.pane.activeInHierarchy && Vector3.Distance(room.player.transform.position, spawn) < .16f &&
                        room.fragments.particleCount == 0 && room.window.particleCount == 0 &&
                        room.smoke.particleCount == 0 && room.fireLight.intensity < .20f,
                        $"pass={pass} reset restores window, spawn and effects")) yield break;
                Phase(pass, "restored");
            }

            Debug.Log($"{Marker} PASS sha={room.buildRevision} scene=FireRoom passes=2");
            Application.Quit(0);
        }

        static bool FlamesAndSmokeVisible(FireRoomPreview room) => room.window.emission.rateOverTime.constant >= 25f &&
            room.window.particleCount >= 5 && room.smoke.particleCount > 0 && room.ceiling.particleCount > 0 &&
            room.ceiling.emission.rateOverTime.constant > room.floor.emission.rateOverTime.constant;

        static WaitUntil WaitFor(Func<bool> ready, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            return new WaitUntil(() => ready() || Time.realtimeSinceStartup >= deadline);
        }

        static void Phase(int pass, string phase) => Debug.Log($"{Marker} pass={pass} {phase}");

        static bool Check(bool ok, string description)
        {
            if (ok) return true;
            Debug.LogError($"{Marker} FAIL {description}");
            Application.Quit(1);
            return false;
        }

        static IEnumerator VerifyRenderedWindow(FireRoomPreview room)
        {
            Transform view = room.player.cam.transform;
            Vector3 previousPosition = view.localPosition;
            Quaternion previousRotation = view.localRotation;
            float previousSpeed = Time.timeScale;
            Renderer flames = room.window.GetComponent<Renderer>();
            Renderer smoke = room.smoke.GetComponent<Renderer>();
            Vector3 eye = new Vector3(-1.55f, 1.61f, -3.3f);
            Vector3 focus = new Vector3(-1.54f, 1.98f, .10f);
            room.player.enabled = false;
            Time.timeScale = 0f;
            view.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
            try
            {
                yield return new WaitForEndOfFrame();
                Color32[] rendered = Capture();
                flames.enabled = false;
                yield return null;
                yield return new WaitForEndOfFrame();
                Color32[] withoutFlames = Capture();
                flames.enabled = true;
                smoke.enabled = false;
                yield return null;
                yield return new WaitForEndOfFrame();
                Color32[] withoutSmoke = Capture();
                if (!Check(rendered.Length > 0 && rendered.Length == withoutFlames.Length && rendered.Length == withoutSmoke.Length,
                        "capturing the exterior window in the player")) yield break;

                int warm = 0, haze = 0;
                for (int i = 0; i < rendered.Length; ++i)
                {
                    Color32 pixel = rendered[i];
                    if (pixel.r > withoutFlames[i].r + 22 && pixel.r > pixel.b + 30 && pixel.g > pixel.b + 8)
                        ++warm;
                    if (withoutSmoke[i].r > pixel.r + 10 && withoutSmoke[i].g > pixel.g + 10 && withoutSmoke[i].b > pixel.b + 10)
                        ++haze;
                }
                Debug.Log($"{Marker} RENDER exteriorWarmPixels={warm} smokePixels={haze} samples={rendered.Length}");
                Check(warm > 95 && haze > 30, "rendered flames and smoke outside the window");
            }
            finally
            {
                flames.enabled = true;
                smoke.enabled = true;
                view.localPosition = previousPosition;
                view.localRotation = previousRotation;
                Time.timeScale = previousSpeed;
                room.player.enabled = true;
            }
        }

        static Color32[] Capture()
        {
            Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
            if (!image) return Array.Empty<Color32>();
            var pixels = image.GetPixels32();
            Object.Destroy(image);
            return pixels;
        }
    }
}
