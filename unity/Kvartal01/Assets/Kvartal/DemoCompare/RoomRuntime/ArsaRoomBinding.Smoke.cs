using System;
using System.Collections;
using System.IO;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.Host;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // -kvRoomShots <folder> [-kvRoomOpen]: unattended player check. It aims the camera and pulls
    // the trigger through the room's own weapon, bullet and hit path, then saves frames and a verdict.
    public sealed partial class ArsaRoomBinding
    {
        const int Armored = 0, Civilian = 1;
        string shotsFolder;
        int smokeFailures;

        bool StartSmoke()
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-kvRoomShots");
            if (flag < 0 || flag + 1 >= args.Length) return false;
            shotsFolder = args[flag + 1];
            Directory.CreateDirectory(shotsFolder);
            Application.runInBackground = true;
            // Game time advances by a fixed step, however slowly the frames render.
            Time.captureFramerate = 30;
            StartCoroutine(Array.IndexOf(args, "-kvBlood") >= 0 ? BloodSmoke()
                : Array.IndexOf(args, "-kvRoomArena") >= 0
                ? ArenaSmoke() : Smoke(Array.IndexOf(args, "-kvRoomOpen") >= 0));
            return true;
        }

        IEnumerator Smoke(bool useOpen)
        {
            yield return null;
            if (useOpen) room.Selection.Select(BackendChoice.Open);
            yield return null;
            var s = active;
            if (s == null)
            {
                Debug.LogError("KV-ROOM FAIL room did not open: " + room.Selection.Reason);
                Application.Quit(1);
                yield break;
            }
            var name = useOpen ? "open" : "arsa";
            s.Automate();
            var wide = new Vector3(0f, 1.38f, 3.2f);
            s.Look(wide, new Vector3(0f, 1.05f, 0f));
            yield return Ticks(s, 90);
            yield return Save(name + "-01-stand");
            float standing = s.Height(Armored);

            s.Look(Near(s, Armored, 1.9f), s.Chest(Armored));
            s.Fire();
            yield return Ticks(s, 14);
            yield return Save(name + "-02-plate-hit");
            yield return Ticks(s, 150);
            Verdict("one plate hit leaves the fighter standing", s.Height(Armored) > standing - .35f,
                $"head {s.Height(Armored):F2} m, {s.LastContact}");

            bool requireVbf = Array.IndexOf(Environment.GetCommandLineArgs(), "-kvRequireVbf") >= 0;
            if (requireVbf)
                Verdict("plate produces no volumetric effect", !GameObject.Find("DemoCompareVBF"), s.LastContact);
            bool sawVolume = false;
            int[] targets = useOpen ? new[] { 10, 15, 1, 12 } : new[] { 2, 6, 11, 4 };
            foreach (var part in targets)
            {
                // Aim at the part's visible skin, as a player does; its physics anchor can lie beside it.
                var eye = Near(s, Civilian, 1.7f);
                s.Look(eye, s.FacingPoint(Civilian, part, eye, out var aim) ? aim : s.Part(Civilian, part));
                yield return Ticks(s, 6);
                // Whether the crosshair is on visible skin at the moment of the trigger pull.
                Debug.Log($"KV-ROOM sight part {part}: {s.Sight()}");
                s.Fire();
                yield return Ticks(s, 7);
                if (requireVbf && !sawVolume)
                {
                    var volume = GameObject.Find("DemoCompareVBF");
                    var mesh = volume ? volume.GetComponentInChildren<MeshRenderer>() : null;
                    sawVolume = mesh && mesh.enabled && mesh.sharedMaterial && mesh.sharedMaterial.shader &&
                        mesh.sharedMaterial.shader.isSupported && mesh.sharedMaterial.shader.name == "KriptoFX/BFX/BFX_Blood";
                }
                if (part == targets[0]) yield return Save(name + "-02b-blood");
                yield return Ticks(s, 23);
                Debug.Log("KV-ROOM civilian " + s.LastContact);
            }
            if (requireVbf) Verdict("KriptoFX mesh and shader active", sawVolume, name);
            Verdict("unprotected hits leave wounds", s.Wounds(Civilian) >= 3, s.Wounds(Civilian) + " wounds");
            yield return Ticks(s, 90);
            s.Look(Near(s, Civilian, 1.3f), s.Chest(Civilian));
            yield return Ticks(s, 2);
            yield return Save(name + "-03-wounds");

            s.ResetActor(Armored);
            s.Select(RoomWeapon.Rifle);
            yield return Ticks(s, 45);
            s.Look(Near(s, Armored, 2.2f), s.Chest(Armored));
            s.Fire();
            s.Hold(true);
            float lowest = float.MaxValue;
            for (int i = 0; i < 9; i++)
            {
                yield return Ticks(s, 6);
                s.Look(Near(s, Armored, 2.2f), s.Chest(Armored));
                lowest = Mathf.Min(lowest, s.Height(Armored));
                if (i == 3) yield return Save(name + "-04-burst");
            }
            s.Hold(false);
            for (int i = 0; i < 20; i++)
            {
                yield return Ticks(s, 6);
                lowest = Mathf.Min(lowest, s.Height(Armored));
            }
            Verdict("a long burst on the plate knocks the fighter down", lowest < 1f, $"lowest head {lowest:F2} m");
            s.Look(wide, new Vector3(0f, .8f, 0f));
            yield return Ticks(s, 2);
            yield return Save(name + "-05-after-burst");
            yield return Edges(s, name, Armored, "fallen");

            s.ResetActor(Civilian);
            s.Select(RoomWeapon.Knife);
            yield return Ticks(s, 45);
            var chest = s.Chest(Civilian);
            s.Look(chest + new Vector3(0f, .08f, .85f), chest);
            yield return Ticks(s, 6);
            yield return Save(name + "-06-knife-ready");
            var rest = s.RightHand;
            s.Fire();
            yield return Ticks(s, 12);
            yield return Save(name + "-07-knife-swing");
            float moved = 0f;
            for (int i = 0; i < 4; i++)
            {
                moved = Mathf.Max(moved, Vector3.Distance(rest, s.RightHand));
                yield return Ticks(s, 5);
            }
            Verdict("the knife hand swings", moved > .03f, $"moved {moved:F3} m");
            yield return Ticks(s, 60);
            Verdict("the knife wounds at close range", s.Wounds(Civilian) >= 1, s.Wounds(Civilian) + " wounds, " + s.LastContact);
            yield return Save(name + "-08-after-knife");

            s.Select(RoomWeapon.Pistol);
            yield return Ticks(s, 30);
            s.Fire();
            yield return Ticks(s, 30);
            s.Reload();
            yield return Ticks(s, 45);
            yield return Save(name + "-09-reload");

            yield return Sweep(s, name, useOpen);
            yield return Restarts(name, useOpen);

            Debug.Log(smokeFailures == 0 ? "KV-ROOM PASS " + name : $"KV-ROOM FAIL {smokeFailures} {name}");
            Application.Quit(smokeFailures == 0 ? 0 : 1);
        }

        static Vector3 Near(Session s, int actor, float distance)
        {
            var chest = s.Chest(actor);
            return new Vector3(chest.x, 1.38f, chest.z + distance);
        }

        static IEnumerator Ticks(Session s, int count)
        {
            long until = s.Ticks + count;
            while (s.Ticks < until) yield return null;
        }

        IEnumerator Save(string file)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(shotsFolder, file + ".png"));
            yield return null;
            yield return null;
        }

        void Verdict(string what, bool ok, string detail)
        {
            if (!ok) smokeFailures++;
            Debug.Log($"KV-ROOM {(ok ? "ok  " : "FAIL")} {what} ({detail})");
        }

        sealed partial class Session
        {
            bool automated, autoHold, frozen;
            public long Ticks { get; private set; }

            public void Automate()
            {
                SetMenu(false);
                input.enabled = false;
                automated = true;
            }

            public void Look(Vector3 from, Vector3 at)
            {
                room.Camera.transform.position = from;
                room.Camera.transform.LookAt(at);
            }

            public string Sight()
            {
                var eye = room.Camera.transform;
                var actor = FindShot(eye.position, eye.forward, 10f, out var skin);
                return actor == null ? "beside every body" : $"{actor.Name}, part {skin.Part}, {skin.Distance:F2} m";
            }

            public void Fire() => fireQueued = true;
            public void Reload() => firstPerson.Reload();
            public Vector3 RightHand => firstPerson.RightHand;
            public void Hold(bool held) => autoHold = held;
            public void Select(RoomWeapon weapon) => firstPerson.Select(weapon);
            public Vector3 Part(int actor, int part) => actors[actor].Anchor(part).position;
            public Vector3 Chest(int actor) => Part(actor, actors[actor].PlatePart);
            public float Height(int actor) => Part(actor, actors[actor].Arsa ? 4 : 12).y;
            public int Wounds(int actor) => actors[actor].WoundCount;
        }
    }
}
