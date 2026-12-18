using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Kvartal.CharacterReactionDemo
{
    // Runs inside a rendered player. Never synthesize frames or substitute the editor's scene view.
    public sealed partial class ReactionDemo
    {
        static readonly float[] Times = { .48f, 1.32f, 2.12f, 2.96f, 4.68f, 5.80f, 6.48f, 7.72f };
        static readonly string[] Names = { "idle", "impact", "turn", "repeat", "fall", "ground", "rise", "standing", "reset" };
        bool checking;
        string folder;
        int failures, visibleFloor, visibleSkin;
        float maxError, maxDrift, lowestHead = float.MaxValue;
        Vector3 firstFloor, firstPoint;
        float travel;
        readonly StringBuilder samples = new StringBuilder(
            "frame,time,phase,angle,marks,head_m,skin_error_mm,floor_drift_mm,skin_visible,floor_visible\n");

        void Start()
        {
            if (!checking) return;
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kvReactionOut");
            folder = i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1])
                : Path.Combine(Application.persistentDataPath, "Reaction");
            Directory.CreateDirectory(Path.Combine(folder, "motion"));
            Application.runInBackground = true;
            Time.captureFramerate = 25;
            Debug.Log($"REACTION {Application.unityVersion} {SystemInfo.operatingSystem} " +
                $"{SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} {folder}");
            StartCoroutine(Record());
        }

        IEnumerator Record()
        {
            var end = new WaitForEndOfFrame();
            var screen = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            int next = 0, frame = 0;
            while (next < Times.Length)
            {
                yield return end;
                Read(screen);
                File.WriteAllBytes(Path.Combine(folder, "motion", $"{frame++:D4}.jpg"), screen.EncodeToJPG(90));
                if (frame > 260) { Check(false, "FixedUpdate timeout"); break; }
                if (time < Times[next]) continue;
                Time.timeScale = 0;
                for (view = 0; view < 3; view++)
                {
                    if (view != 0) { yield return end; Read(screen); }
                    Sample(screen, next);
                }
                next++;
                view = 0;
                Time.timeScale = 1;
            }
            Check(hits == 3 && marks.Count == 3, "three impulses and floor hits");
            Check(lowestHead < .90f && rig.State == ReactionRig.Phase.Idle
                && rig.Body[ReactionRig.Head].position.y > 1.35f, "fall and return to stance");
            Check(travel > .15f && maxError < .002f && maxDrift < .001f, "skin travel / skin and surface attachment");
            Check(visibleFloor == 7 && visibleSkin == 7, "pigment pixels in all three views across the sequence");
            var previous = marks.Count > 0 ? marks.First : null;
            Replay(false);
            Check(previous == null || !previous.gameObject.activeSelf, "remove old mark immediately");
            yield return end;
            Time.timeScale = 0;
            Check(Vector3.Distance(rig.Body[ReactionRig.Pelvis].position, ReactionRig.Rest[ReactionRig.Pelvis]) < .02f,
                "return to origin");
            for (view = 0; view < 3; view++)
            {
                yield return end;
                Read(screen);
                Sample(screen, Names.Length - 1);
            }
            Time.timeScale = 1;
            Destroy(screen);
            File.WriteAllText(Path.Combine(folder, "samples.csv"), samples.ToString());
            string result = FormattableString.Invariant(
                $"frames={frame} stills={next * 3 + 3} minHead={lowestHead:F4}m travel={travel:F4}m skinError={1000 * maxError:F4}mm drift={1000 * maxDrift:F4}mm skinViews={visibleSkin} floorViews={visibleFloor} failures={failures}");
            File.WriteAllText(Path.Combine(folder, "result.txt"), result);
            Debug.Log("REACTION " + result);
            Application.Quit(failures == 0 ? 0 : 1);
        }

        static void Read(Texture2D target)
        {
            target.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
            target.Apply(false);
        }

        void Sample(Texture2D image, int index)
        {
            string name = $"{index:D2}-{Names[index]}-{view + 1}";
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            bool marked = index > 0 && index < Names.Length - 1;
            Check(marks.Painted(1) == marked && marks.Painted(-1) == (marked && index >= 3), name + " UV");
            Check(marks.Painted(0) == (marked && index >= 4), name + " third contact");
            Check(marks.Count == hits && (hits > 0) == marked, name + " surface count");
            float head = rig.Body[ReactionRig.Head].position.y;
            lowestHead = Mathf.Min(lowestHead, head);
            float error = 0, drift = 0;
            bool skin = false, floor = false;
            if (!marked)
                Check(!HasPigment(image, marks.SkinPoint(1)) && !HasPigment(image, marks.SkinPoint(-1)), name + " clean skin");
            if (marked && marks.Count > 0)
            {
                var point = marks.SkinPoint(1);
                var receiver = marks.First;
                if (index == 1 && view == 0) { firstFloor = receiver.position; firstPoint = point; }
                // Compare Unity's baked vertex to independent two-bone skinning in world space.
                int n = Mannequin.ContactVertex(1);
                var mesh = mannequin.Skin.sharedMesh;
                var w = mesh.boneWeights[n];
                Vector3 v = mesh.vertices[n];
                Vector3 World(int b) => rig.Body[b].transform.TransformPoint(v - ReactionRig.Rest[b]);
                Check(w.weight0 > .3f && w.weight1 > .3f, "sample crosses joint");
                error = Vector3.Distance(point, w.weight0 * World(w.boneIndex0) + w.weight1 * World(w.boneIndex1));
                drift = Vector3.Distance(firstFloor, receiver.position);
                maxError = Mathf.Max(maxError, error);
                maxDrift = Mathf.Max(maxDrift, drift);
                travel = Mathf.Max(travel, Vector3.Distance(firstPoint, point));
                Check(receiver.parent == stage.Floor.transform && receiver.gameObject.activeInHierarchy, name + " receiver");
                foreach (var stain in marks.Stains)
                {
                    foreach (var vertex in stain.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        var vtx = stage.Camera.WorldToViewportPoint(stain.TransformPoint(vertex));
                        if (vtx.z > 0 && vtx.x > .01f && vtx.x < .99f && vtx.y > .01f && vtx.y < .99f) continue;
                        Check(false, name + " clipped floor mark");
                        break;
                    }
                }
                skin = HasPigment(image, point);
                floor = HasPigment(image, receiver.position);
                if (skin) visibleSkin |= 1 << view;
                if (floor) visibleFloor |= 1 << view;
            }
            samples.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1:F3},{2},{3},{4},{5:F4},{6:F4},{7:F4},{8},{9}", name, time, rig.State,
                view + 1, marks.Count, head, error * 1000, drift * 1000, skin, floor));
        }

        bool HasPigment(Texture2D image, Vector3 at)
        {
            var p = stage.Camera.WorldToScreenPoint(at);
            if (p.z <= 0) return false;
            int count = 0;
            for (int y = (int)p.y - 10; y <= p.y + 10; ++y)
            for (int x = (int)p.x - 10; x <= p.x + 10; ++x)
            {
                if (x < 0 || y < 0 || x >= image.width || y >= image.height) continue;
                var c = image.GetPixel(x, y);
                if (c.r > .25f && c.r > 1.65f * c.g && c.r > 1.65f * c.b && ++count >= 8) return true;
            }
            return false;
        }

        void Check(bool ok, string detail)
        {
            if (ok) return;
            failures++;
            Debug.LogError("REACTION failed: " + detail);
        }
    }
}
