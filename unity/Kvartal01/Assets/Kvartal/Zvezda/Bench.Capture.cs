using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.I13
{
    public partial class Bench
    {
        const int FilmStride = 5;
        const int FilmWidth = 480;
        const int FilmHeight = 270;
        Camera filmCamera;
        string filmTake;
        string filmRevision;
        bool filmWarning;

        bool RecordTrial => !study && Arg("-film") && pair == 1 &&
            (trial == 0 || trial == 3 || trial == 7 || trial == 8 || trial >= 10);

        bool CapturePair()
        {
            if (!capture) return false;

            // Batch checks its stop condition after this hook. Never yield on
            // that step, or the next Update would advance the simulation again.
            bool last = scene != 2 ? frame >= 270 :
                contact >= 0 ? frame - contact >= 240 :
                car.transform.position.z > 15 || frame >= 1500;
            if (frame != 1 && frame % FilmStride != 0 &&
                frame != action + 1 && frame != contact + 1 && !last) return false;

            CaptureFrame(Cases[trial], last);
            return !last;
        }

        // FreeFight calls this synchronously before saving or replacing the rig.
        void CaptureFrame(string name) => CaptureFrame(name, frame == 240);

        void CaptureFrame(string name, bool last)
        {
            string directory = Path.Combine(Folder, "film", exchange ? "exchange" : "pairs",
                name, $"p{pair}-s{seed}", sdk ? "B" : "A");
            string samplesPath = Path.Combine(directory, "capture.csv");
            try
            {
                if (filmTake != directory)
                {
                    Directory.CreateDirectory(directory);
                    File.WriteAllText(samplesPath, "revision,frame,step,last,side,oblique\n");
                    filmTake = directory;
                    filmWarning = false;
                    if (filmRevision == null)
                    {
                        const string flag = "-filmRevision=";
                        string arg = Array.Find(Environment.GetCommandLineArgs(),
                            item => item.StartsWith(flag, StringComparison.Ordinal));
                        filmRevision = arg?.Substring(flag.Length) ?? "";
                        if (filmRevision.Length != 40 || !Array.TrueForAll(filmRevision.ToCharArray(), Uri.IsHexDigit))
                            filmRevision = "";
                    }
                }

                if (!filmCamera)
                {
                    var cameraObject = new GameObject("I-13 Capture Camera");
                    cameraObject.transform.SetParent(transform, false);
                    filmCamera = cameraObject.AddComponent<Camera>();
                    filmCamera.enabled = false;
                }

                // Two world-space poses from the same step, with the same
                // framing rule for both engines. The gameplay camera stays put.
                Vector3 focus = scene == 2
                    ? new Vector3(0, 1f, Mathf.Clamp(car.transform.position.z * .4f, -4f, 4f))
                    : new Vector3(0, 1f, scene == 1 ? -1.45f : -.65f);
                // BuildStreet window faces begin at abs(x) = 7.92 m. Keep both cameras
                // inside the street (side 7.25 m, oblique 5.125 m) at every focus.z.
                float width = scene == 2 ? 1.25f : 1f;
                string sideResult = FilmStill(directory, "side", focus, width * new Vector3(-5.8f, 1f, 0));
                string obliqueResult = FilmStill(directory, "oblique", focus, width * new Vector3(-4.1f, 2.65f, -4.5f));
                File.AppendAllText(samplesPath,
                    $"{filmRevision},{frame},{frame - 1},{(last ? 1 : 0)},{sideResult},{obliqueResult}\n");
            }
            catch (Exception e)
            {
                FilmWarning(e);
            }
        }

        string FilmStill(string directory, string angle, Vector3 focus, Vector3 offset)
        {
            RenderTexture target = null;
            Texture2D pixels = null;
            RenderTexture before = RenderTexture.active;
            try
            {
                target = RenderTexture.GetTemporary(FilmWidth, FilmHeight, 24, RenderTextureFormat.ARGB32);
                filmCamera.CopyFrom(view);
                filmCamera.enabled = false;
                filmCamera.aspect = (float)FilmWidth / FilmHeight;
                filmCamera.transform.position = focus + offset;
                filmCamera.transform.LookAt(focus);
                filmCamera.targetTexture = target;

                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    var request = new RenderPipeline.StandardRequest { destination = target };
                    if (!RenderPipeline.SupportsRenderRequest(filmCamera, request))
                        throw new InvalidOperationException("The render pipeline does not support capture requests.");
                    RenderPipeline.SubmitRenderRequest(filmCamera, request);
                }
                else filmCamera.Render();

                RenderTexture.active = target;
                pixels = new Texture2D(FilmWidth, FilmHeight, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, FilmWidth, FilmHeight), 0, 0, false);
                string file = $"{angle}-{frame:D4}.jpg";
                File.WriteAllBytes(Path.Combine(directory, file), pixels.EncodeToJPG(78));
                return file;
            }
            catch (Exception e)
            {
                FilmWarning(e);
                return "";
            }
            finally
            {
                filmCamera.targetTexture = null;
                RenderTexture.active = before;
                if (target) RenderTexture.ReleaseTemporary(target);
                if (pixels) Destroy(pixels);
            }
        }

        void FilmWarning(Exception error)
        {
            if (filmWarning) return;
            filmWarning = true;
            Debug.LogWarning($"I13 FILM {exchange} {trial}/{pair} sdk={sdk} frame={frame}: {error.Message}");
        }
    }
}
