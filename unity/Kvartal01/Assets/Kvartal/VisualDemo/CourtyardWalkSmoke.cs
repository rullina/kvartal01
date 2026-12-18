using System.Collections;
using UnityEngine;

namespace Kvartal.VisualDemo
{
    // Opt-in neutral scene acceptance. The screenshot A/B coroutine remains separate.
    static class CourtyardWalkSmoke
    {
        const float StepSeconds = 1f / 30f;

        internal static IEnumerator Run(CourtyardView view, bool footsteps = false)
        {
            if (!Check(view.gameObject.scene.name == "Courtyard", "courtyard-scene-loaded", logOk: false))
                yield break;
            Debug.Log($"KV-COURTYARD-WALK START {Application.unityVersion} {Application.platform}");
            var camera = view.GetComponent<Camera>();
            if (!Check(camera, "camera-component", logOk: false)) yield break;
            Vector3 savedPosition = view.transform.position;
            Quaternion savedRotation = view.transform.rotation;
            float savedFov = camera.fieldOfView;
            var audio = footsteps ? new FootstepEvidence(view) : null;
            view.SetWalking(true);

            for (int i = 0; i < 12; i++)
            {
                view.StepWalk(Vector2.zero, Vector2.zero, StepSeconds);
                yield return null;
            }
            yield return new WaitForEndOfFrame();
            Vector3 start = view.WalkFeet;
            if (!Check(view.Walking && camera && camera.isActiveAndEnabled &&
                    Mathf.Abs(start.y) < .2f, "startup")) yield break;
            if (audio != null && !CheckAudio(view.WalkFootstepsReady && audio.Quiet && !view.WalkFootstepsPlaying,
                    "bank-and-idle")) yield break;

            Quaternion initialHeading = camera.transform.rotation;
            view.StepWalk(Vector2.zero, new Vector2(24f, -8f), StepSeconds);
            yield return null;
            bool turned = Quaternion.Angle(camera.transform.rotation, initialHeading) > 15f;
            view.StepWalk(Vector2.zero, new Vector2(-24f, 8f), StepSeconds);
            if (!Check(turned && Quaternion.Angle(camera.transform.rotation, initialHeading) < .3f &&
                    Vector3.Distance(view.WalkFeet, start) < .1f, "look-and-return")) yield break;
            if (audio != null)
            {
                // Many frames of look input, with no translation requested in either direction.
                for (int i = 0; i < 60; i++)
                {
                    view.StepWalk(Vector2.zero, new Vector2(i < 30 ? .8f : -.8f, 0f), StepSeconds);
                    yield return null;
                }
                if (!CheckAudio(audio.Quiet && !view.WalkFootstepsPlaying &&
                        Vector3.Distance(view.WalkFeet, start) < .1f, "look-only-silent")) yield break;
            }

            for (int i = 0; i < 15; i++)
            {
                Vector3 before = view.WalkFeet;
                view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                if (audio != null && !audio.Observe(before)) yield break;
                yield return null;
            }
            if (audio != null && !CheckAudio(audio.Emitted > 0, "first-grounded-step", logOk: false)) yield break;
            Vector3 moved = view.WalkFeet;
            if (!Check(moved.z - start.z > .7f && Mathf.Abs(moved.x - start.x) < .2f &&
                    Mathf.Abs(moved.y - start.y) < .12f, "forward")) yield break;

            // Continue toward the existing courtyard facade. A stopped player must then be able to retreat.
            for (int i = 0; i < 90; i++)
            {
                Vector3 before = view.WalkFeet;
                view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                if (audio != null && !audio.Observe(before)) yield break;
                yield return null;
            }
            if (audio != null && !CheckAudio(audio.Emitted >= 2, "grounded-walk-variants")) yield break;
            Vector3 atWall = view.WalkFeet;
            for (int i = 0; i < 8; i++)
            {
                Vector3 before = view.WalkFeet;
                view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                if (audio != null && !audio.Observe(before)) yield break;
                yield return null;
            }
            if (!Check(atWall.z - moved.z > .6f && atWall.z > .25f && atWall.z < .70f &&
                    Mathf.Abs(atWall.x - start.x) < .2f && Mathf.Abs(atWall.y - start.y) < .12f &&
                    Mathf.Abs(view.WalkFeet.z - atWall.z) < .05f, "facade-stops-walking")) yield break;
            if (audio != null)
            {
                // Set the evidence baseline after the original eight settling frames.
                audio.MarkQuiet();
                for (int i = 0; i < 30; i++)
                {
                    view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                    yield return null;
                }
                if (!CheckAudio(audio.Quiet && view.WalkGrounded &&
                        Mathf.Abs(view.WalkFeet.z - atWall.z) < .05f, "settled-wall-silent")) yield break;
            }
            for (int i = 0; i < 15; i++)
            {
                Vector3 before = view.WalkFeet;
                view.StepWalk(Vector2.down, Vector2.zero, StepSeconds);
                if (audio != null && !audio.Observe(before)) yield break;
                yield return null;
            }
            if (!Check(atWall.z - view.WalkFeet.z > .7f && Mathf.Abs(view.WalkFeet.y - start.y) < .12f,
                    "retreat-from-facade")) yield break;

            if (audio != null)
            {
                audio.MarkQuiet();
                for (int i = 0; i < 30; i++)
                {
                    view.StepWalk(Vector2.zero, Vector2.zero, StepSeconds);
                    yield return null;
                }
                if (!CheckAudio(audio.Quiet, "rest-silent", logOk: false)) yield break;
                view.ResetWalk();
                if (!CheckAudio(audio.Quiet && !view.WalkFootstepsPlaying &&
                        Vector3.Distance(view.WalkFeet, start) < .1f, "reset-stops-audio", logOk: false)) yield break;
                audio.BeginNewSequence();

                // Re-establish normal playback after R, then leave immediately after a new step.
                for (int i = 0; i < 30 && audio.Quiet; i++)
                {
                    Vector3 before = view.WalkFeet;
                    view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                    if (!audio.Observe(before)) yield break;
                    if (audio.Quiet) yield return null;
                }
                if (!CheckAudio(!audio.Quiet, "reset-allows-next-step", logOk: false)) yield break;
                audio.MarkQuiet();
            }

            view.SetWalking(false);
            if (audio != null)
            {
                bool stopped = !view.WalkFootstepsPlaying;
                for (int i = 0; i < 15; i++)
                {
                    view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                    yield return null;
                }
                if (!CheckAudio(stopped && !view.WalkFootstepsPlaying && audio.Quiet, "rest-reset-exit")) yield break;
            }
            if (!Check(!view.Walking && Vector3.Distance(view.transform.position, savedPosition) < .01f &&
                    Quaternion.Angle(view.transform.rotation, savedRotation) < .2f &&
                    Mathf.Abs(camera.fieldOfView - savedFov) < .01f, "restore-ab-camera")) yield break;
            if (audio != null) Debug.Log("KV-COURTYARD-FOOTSTEPS PASS 5/5");
            Debug.Log("KV-COURTYARD-WALK PASS 6/6");
            Application.Quit(0);
        }

        sealed class FootstepEvidence
        {
            readonly CourtyardView view;
            int previousCount, quietBaseline;
            string previousClip;

            internal FootstepEvidence(CourtyardView view)
            {
                this.view = view;
                MarkQuiet();
            }

            internal int Emitted { get; private set; }
            internal bool Quiet => view.WalkFootstepCount == quietBaseline;

            internal void MarkQuiet() => quietBaseline = previousCount = view.WalkFootstepCount;

            internal void BeginNewSequence()
            {
                MarkQuiet();
                previousClip = null;
            }

            internal bool Observe(Vector3 before)
            {
                int now = view.WalkFootstepCount;
                if (now == previousCount) return true;
                Vector3 delta = view.WalkFeet - before;
                string clip = view.WalkFootstepClip;
                bool inBank = clip == "step_gravel0" || clip == "step_gravel1" ||
                    clip == "step_gravel2" || clip == "step_gravel3";
                if (!CheckAudio(now == previousCount + 1 && view.WalkGrounded &&
                        delta.x * delta.x + delta.z * delta.z > .000001f && inBank && clip != previousClip,
                        "sample-after-grounded-displacement", logOk: false)) return false;
                previousCount = now;
                previousClip = clip;
                Emitted++;
                return true;
            }
        }

        static bool CheckAudio(bool ok, string stage, bool logOk = true)
        {
            if (ok)
            {
                if (logOk) Debug.Log($"KV-COURTYARD-FOOTSTEPS OK {stage}");
                return true;
            }
            Debug.LogError($"KV-COURTYARD-FOOTSTEPS FAIL {stage}");
            Application.Quit(1);
            return false;
        }

        static bool Check(bool ok, string stage, bool logOk = true)
        {
            if (ok)
            {
                if (logOk) Debug.Log($"KV-COURTYARD-WALK OK {stage}");
                return true;
            }
            Debug.LogError($"KV-COURTYARD-WALK FAIL {stage}");
            Application.Quit(1);
            return false;
        }
    }
}
