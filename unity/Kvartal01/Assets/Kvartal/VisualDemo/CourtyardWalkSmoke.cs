using System.Collections;
using UnityEngine;

namespace Kvartal.VisualDemo
{
    // Opt-in neutral scene acceptance. The screenshot A/B coroutine remains separate.
    static class CourtyardWalkSmoke
    {
        const float StepSeconds = 1f / 30f;

        internal static IEnumerator Run(CourtyardView view)
        {
            if (!Check(view.gameObject.scene.name == "Courtyard", "courtyard-scene-loaded", logOk: false))
                yield break;
            Debug.Log($"KV-COURTYARD-WALK START {Application.unityVersion} {Application.platform}");
            var camera = view.GetComponent<Camera>();
            if (!Check(camera, "camera-component", logOk: false)) yield break;
            Vector3 savedPosition = view.transform.position;
            Quaternion savedRotation = view.transform.rotation;
            float savedFov = camera.fieldOfView;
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

            Quaternion initialHeading = camera.transform.rotation;
            view.StepWalk(Vector2.zero, new Vector2(24f, -8f), StepSeconds);
            yield return null;
            bool turned = Quaternion.Angle(camera.transform.rotation, initialHeading) > 15f;
            view.StepWalk(Vector2.zero, new Vector2(-24f, 8f), StepSeconds);
            if (!Check(turned && Quaternion.Angle(camera.transform.rotation, initialHeading) < .3f &&
                    Vector3.Distance(view.WalkFeet, start) < .1f, "look-and-return")) yield break;

            for (int i = 0; i < 15; i++)
            {
                view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                yield return null;
            }
            Vector3 moved = view.WalkFeet;
            if (!Check(moved.z - start.z > .7f && Mathf.Abs(moved.x - start.x) < .2f &&
                    Mathf.Abs(moved.y - start.y) < .12f, "forward")) yield break;

            // Continue toward the existing courtyard facade. A stopped player must then be able to retreat.
            for (int i = 0; i < 90; i++)
            {
                view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                yield return null;
            }
            Vector3 atWall = view.WalkFeet;
            for (int i = 0; i < 8; i++)
            {
                view.StepWalk(Vector2.up, Vector2.zero, StepSeconds);
                yield return null;
            }
            if (!Check(atWall.z - moved.z > .6f && atWall.z > .25f && atWall.z < .70f &&
                    Mathf.Abs(atWall.x - start.x) < .2f && Mathf.Abs(atWall.y - start.y) < .12f &&
                    Mathf.Abs(view.WalkFeet.z - atWall.z) < .05f, "facade-stops-walking")) yield break;
            for (int i = 0; i < 15; i++)
            {
                view.StepWalk(Vector2.down, Vector2.zero, StepSeconds);
                yield return null;
            }
            if (!Check(atWall.z - view.WalkFeet.z > .7f && Mathf.Abs(view.WalkFeet.y - start.y) < .12f,
                    "retreat-from-facade")) yield break;

            view.SetWalking(false);
            if (!Check(!view.Walking && Vector3.Distance(view.transform.position, savedPosition) < .01f &&
                    Quaternion.Angle(view.transform.rotation, savedRotation) < .2f &&
                    Mathf.Abs(camera.fieldOfView - savedFov) < .01f, "restore-ab-camera")) yield break;
            Debug.Log("KV-COURTYARD-WALK PASS 6/6");
            Application.Quit(0);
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
