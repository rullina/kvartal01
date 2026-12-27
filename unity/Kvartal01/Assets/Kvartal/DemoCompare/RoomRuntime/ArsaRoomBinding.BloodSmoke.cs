using System.Collections;
using System.IO;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.Host;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // -kvRoomShots <folder> -kvBlood: separate player so it cannot change the arena regression run.
    public sealed partial class ArsaRoomBinding
    {
        IEnumerator BloodSmoke()
        {
            yield return null;
            room.Selection.Select(BackendChoice.Arena);
            yield return null;
            var s = active;
            if (s == null || !s.Arena || !s.HasHivemind)
            {
                Debug.LogError("KV-ROOM FAIL blood arena or Hivemind resources missing");
                Application.Quit(1);
                yield break;
            }
            s.Automate();
            s.HideWeapon(true);
            var cfg = s.Settings;
            cfg.fpsMode = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kvFpsMode") >= 0;
            Debug.Log($"KV-PERF FPS mode {cfg.fpsMode}");
            cfg.arsaArmored = cfg.openArmored = 0;
            cfg.arsaCivilians = cfg.openCivilians = 1;
            var options = new[] { "pack", "own", "hive" };
            var samples = new double[36];
            for (int option = 0; option < options.Length; option++)
            {
                cfg.BloodOption = option;
                for (int target = 0; target < 2; target++)
                {
                    string tag = options[option] + (target == 0 ? "-arsa" : "-open");
                    // First measure without screenshots, then replay from the same fresh pose.
                    for (int take = 0; take < 2; take++)
                    {
                        s.Respawn();
                        yield return Ticks(s, 60);
                        var chest = s.Chest(target);
                        var eye = chest + new Vector3(.55f, .13f, 1.18f);
                        s.Look(eye, chest);
                        yield return Ticks(s, 6);
                        int before = s.HiveHits;
                        HitProfile.Take();
                        double last = Time.realtimeSinceStartupAsDouble;
                        string result = s.Shoot(target, eye, chest);
                        double strike = (Time.realtimeSinceStartupAsDouble - last) * 1000;
                        int frames = take == 0 ? 15 : 10;
                        for (int frame = 0; frame < frames; frame++)
                        {
                            if (take == 1 && (frame == 1 || frame == 3 || frame == 7))
                            {
                                yield return new WaitForEndOfFrame();
                                ScreenCapture.CaptureScreenshot(Path.Combine(shotsFolder,
                                    $"blood-{tag}-{Mathf.RoundToInt(frame * 1000f / 30):D3}ms.png"));
                            }
                            yield return null;
                            double now = Time.realtimeSinceStartupAsDouble;
                            samples[frame] = (now - last) * 1000;
                            last = now;
                        }
                        Verdict("single " + tag, s.Wounds(target) == 1 && result != null && !result.StartsWith("error")
                            && s.HiveHits - before == (cfg.hivemind ? 1 : 0), result);
                        Debug.Log($"KV-HIT {tag} replay {take}: {HitProfile.Take()}");
                        if (take == 0) Report(tag, frames, strike, 1);
                    }
                }
            }

            cfg.arsaCivilians = cfg.openCivilians = 20;
            s.HideWeapon(false);
            s.Select(RoomWeapon.Rifle);
            for (int option = 0; option < options.Length; option++)
            {
                cfg.BloodOption = option;
                s.Respawn();
                yield return Ticks(s, 60);
                var lamp = room.GetComponentInChildren<Light>();
                Verdict("arena shadow setting", lamp && (lamp.shadows == LightShadows.None) == cfg.fpsMode,
                    $"FPS mode {cfg.fpsMode}");
                int before = s.HiveHits;
                HitProfile.Take();
                s.Fire();
                s.Hold(true);
                double last = Time.realtimeSinceStartupAsDouble;
                for (int frame = 0; frame < samples.Length; frame++)
                {
                    int lane = frame / 3;
                    var chest = s.Chest(lane / 2 + (lane % 2) * 20);
                    s.Look(chest + new Vector3(0f, .1f, 1.65f), chest);
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble;
                    samples[frame] = (now - last) * 1000;
                    last = now;
                }
                s.Hold(false);
                int left = 0, right = 0;
                for (int i = 0; i < 20; i++)
                {
                    left += s.Wounds(i);
                    right += s.Wounds(20 + i);
                }
                Verdict("automatic " + options[option], s.Actors.Count == 40 && left > 0 && right > 0 &&
                    s.HiveHits - before == (cfg.hivemind ? left + right : 0), $"ARSA {left}, Open {right}");
                Debug.Log("KV-HIT automatic " + options[option] + ": " + HitProfile.Take());
                Report(options[option] + "-40", samples.Length, 0, left + right);
                // All rentals must return before a fighter is rebuilt or the next spray starts.
                yield return Ticks(s, 48);
                Verdict("drop pool drained", s.OutstandingDrops == 0, $"{s.OutstandingDrops} in use");
                if (option < 2)
                {
                    yield return Ticks(s, 6);
                    s.Reload();
                    yield return Ticks(s, 210);
                }
            }
            Debug.Log(smokeFailures == 0 ? "KV-ROOM PASS blood" : $"KV-ROOM FAIL {smokeFailures} blood");
            Application.Quit(smokeFailures == 0 ? 0 : 1);

            void Report(string name, int count, double strike, int hits)
            {
                double total = 0;
                for (int i = 0; i < count; i++) total += samples[i];
                Debug.Log($"KV-PERF blood {name} contacts={hits} meanMs={total / count:F2} " +
                    $"strikeMs={strike:F3} framesMs=" + string.Join(",", System.Array.ConvertAll(
                        new System.ArraySegment<double>(samples, 0, count).ToArray(), x => x.ToString("F2"))));
            }
        }

        sealed partial class Session
        {
            public int OutstandingDrops => effects.Outstanding;
            public int HiveHits => hive?.Hits ?? 0;
        }
    }
}
