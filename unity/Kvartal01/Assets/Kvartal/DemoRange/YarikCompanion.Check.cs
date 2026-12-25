using System;
using System.Collections;
using System.IO;
using Kvartal.Contracts;
using Kvartal.Story.Yarik;
using UnityEngine;

namespace Kvartal.DemoRange
{
    // Unattended player check for CI: "-kvYarikCheck <folder>". A stand-in follows Yarik into room 203 and back,
    // Yarik then follows it in, the officer is alerted and Yarik covers. Frames and result.txt go to the folder; the player quits.
    public sealed partial class YarikCompanion
    {
        const string CheckFlag = "-kvYarikCheck";
        Camera shotCamera;
        string folder;

        void StartCheck()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, CheckFlag);
            if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1];
            StartCoroutine(Check());
        }

        IEnumerator Check()
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(3f);
            var main = Camera.main;
            shotCamera = new GameObject("Камера проверки Ярика").AddComponent<Camera>();
            if (main) shotCamera.CopyFrom(main);
            shotCamera.depth = 20f;
            shotCamera.fieldOfView = 55f;
            var stand = new GameObject("Условный игрок").transform;
            stand.position = feet.position;
            player = stand;
            NewLeader();
            toSchool = true;

            yield return Frame("01-front", 2.1f, 1.1f, 25f);
            ToggleLead();
            // Software rendering runs game time far behind real time: wait for the state, not for seconds.
            float patience = Time.realtimeSinceStartup + 60f;
            while (leader.State == LeaderState.Run && Time.realtimeSinceStartup < patience) yield return null;
            bool called = leader.State == LeaderState.Wait;
            yield return Frame("02-waiting", 2.4f, 1.3f, 40f);

            bool school = false, back = false;
            for (int leg = 0; leg < 2; leg++)
            {
                if (leg == 1) ToggleLead();
                float until = Time.realtimeSinceStartup + 90f, shot = Time.realtimeSinceStartup + .6f;
                bool inside = false;
                while (leader.State != LeaderState.Done && Time.realtimeSinceStartup < until)
                {
                    Vector3 gap = bird.transform.position - stand.position;
                    gap.y = 0f;
                    if (gap.magnitude > 3.5f) stand.position += gap.normalized * Mathf.Min(gap.magnitude - 3.5f, 3.5f * Time.deltaTime);
                    Place(3f, 1.5f, 150f);
                    if (leg == 0 && shot > 0f && Time.realtimeSinceStartup > shot)
                    {
                        shot = 0f;
                        yield return Frame("03-running", 3f, 1.4f, 120f);
                    }
                    if (leg == 0 && !inside && yard.InverseTransformPoint(bird.transform.position).x < -10.4f)
                    {
                        inside = true;
                        yield return Frame("04-corridor", 1.6f, 1.3f, 180f);
                    }
                    yield return null;
                }
                Vector3 end = yard.TransformPoint(Route[leg == 0 ? Route.Length - 1 : 0]);
                bool arrived = leader.State == LeaderState.Done &&
                    Vector3.ProjectOnPlane(bird.transform.position - end, Vector3.up).magnitude < .9f;
                if (leg == 0) school = arrived;
                else back = arrived;
                stand.position = bird.transform.position + (leg == 0 ? Vector3.right : Vector3.left) * 1.6f;
                yield return new WaitForSecondsRealtime(1f);
                yield return Frame(leg == 0 ? "05-room-203" : "06-back-at-car", 1.7f, 1.2f, 20f);
            }

            // The stand-in walks the route and Yarik follows.
            stand.position = yard.TransformPoint(Route[0]) + Vector3.right * 1.6f;
            ToggleFollow();
            bool pictured = false;
            for (int i = 1; i < Route.Length; i++)
            {
                Vector3 goal = yard.TransformPoint(Route[i]);
                float limit = Time.realtimeSinceStartup + 30f;
                while ((goal - stand.position).magnitude > .1f && Time.realtimeSinceStartup < limit)
                {
                    stand.position = Vector3.MoveTowards(stand.position, goal, 3.5f * Time.deltaTime);
                    if (!pictured && i >= 2)
                    {
                        pictured = true;
                        yield return Frame("07-following", 3f, 1.5f, 60f);
                    }
                    yield return null;
                }
            }
            yield return new WaitForSecondsRealtime(3f);
            float apart = Vector3.ProjectOnPlane(bird.transform.position - stand.position, Vector3.up).magnitude;
            bool followed = apart < 3f && yard.InverseTransformPoint(bird.transform.position).x < -10f;
            yield return Frame("08-followed-inside", 1.7f, 1.2f, 20f);
            ToggleFollow();

            // The courtyard officer joins only after the first drive (D2Encounter.AfterExit): bring him in here.
            officer.gameObject.SetActive(true);
            officer.ResetActor();
            bird.transform.position = yard.TransformPoint(new Vector3(2.2f, 0f, -1f));
            player = feet;
            officer.HearShot(UnityAxes.ToCore(officer.transform.position - officer.transform.forward), "player");
            ToggleCover();
            float fire = Time.realtimeSinceStartup + 90f;
            while (Shots == 0 && Time.realtimeSinceStartup < fire)
            {
                StandInSight();
                yield return null;
            }
            yield return Frame("09-cover", 2.2f, 1.3f, 110f);
            yield return new WaitForSecondsRealtime(3f);

            bool passed = bird.HasPistol && called && school && back && followed && Shots > 0;
            string result = $"KV-YARIK {(passed ? "PASS" : "FAIL")} pistol={bird.HasPistol} waited={called} " +
                $"school={school} back={back} followed={followed} apart={apart:F2} shots={Shots} " +
                $"officerAlert={officer.Alert} officerHp={officer.Hp}";
            Debug.Log(result);
            File.WriteAllText(Path.Combine(folder, "result.txt"), result + "\n");
            Application.Quit(passed ? 0 : 1);
        }

        /// <summary>The officer runs to cover: step to a spot that still sees him.</summary>
        void StandInSight()
        {
            int walls = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
            Vector3 chest = officer.transform.position + Vector3.up * 1.1f;
            if (!Physics.Linecast(bird.Muzzle, chest, walls, QueryTriggerInteraction.Ignore)) return;
            for (int i = 0; i < 8; i++)
            {
                Vector3 spot = officer.transform.position + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 4f;
                if (Physics.Linecast(spot + Vector3.up * .8f, chest, walls, QueryTriggerInteraction.Ignore) ||
                    Physics.CheckCapsule(spot + Vector3.up * .5f, spot + Vector3.up * .85f, .28f, walls,
                        QueryTriggerInteraction.Ignore)) continue;
                bird.transform.position = spot;
                return;
            }
        }

        /// <summary>Camera at <paramref name="distance"/> from Yarik; angle 0 looks at his face.</summary>
        void Place(float distance, float height, float angle)
        {
            Vector3 face = -bird.transform.forward;
            Vector3 centre = bird.transform.position + Vector3.up * .7f;
            Vector3 eye = bird.transform.position + Quaternion.Euler(0f, angle, 0f) * face * distance +
                Vector3.up * height;
            // Stay on the near side of walls.
            if (Physics.Linecast(centre, eye, out RaycastHit wall,
                    CollisionLayers.ToUnityMask(LayerMasks.WorldOnly), QueryTriggerInteraction.Ignore))
                eye = wall.point + (centre - wall.point).normalized * .15f;
            shotCamera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(centre - eye));
        }

        IEnumerator Frame(string name, float distance, float height, float angle)
        {
            Place(distance, height, angle);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            Debug.Log($"KV-YARIK FRAME {name} at={bird.transform.position} state={leader.StateName}");
            yield return null;
            yield return null;
        }
    }
}
