using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.DemoPistol;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Kvartal.Game.Checks
{
    [DefaultExecutionOrder(12000)]
    public sealed class RestartProof : MonoBehaviour
    {
        const string Flag = "-kvRestartProof";
        static bool started;
        KvartalGame game;
        D1Session session;
        Keyboard keyboard;
        Mouse mouse;
        IEnumerator<Key> route;
        bool hold, finished;
        int clock, scene, deadline;
        double end;
        string stage = "install";

        public static void Install(KvartalGame game)
        {
            if (Application.isEditor) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, Flag);
            if (index < 0) return;
            var run = game.gameObject.AddComponent<RestartProof>();
            run.clock = Time.captureFramerate;
            try
            {
                string profile = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
                Require(!started && Application.platform == RuntimePlatform.WindowsPlayer &&
                    game.gameObject.scene.name == "CourtyardNiva" && game.Range.Ready && !game.Range.Pilot.InTavda &&
                    Array.LastIndexOf(args, Flag) == index &&
                    !Array.Exists(args, a => a == "-kvGameReplay" || a == "-kvBench" || a == "-kvTavda" ||
                        a == "-nivaCheck" || a == "-kvYarikCheck" || a == "-batchmode" || a == "-nographics" ||
                        (a != Flag && a.StartsWith("-kv", StringComparison.Ordinal) && a.EndsWith("Proof", StringComparison.Ordinal))) &&
                    Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") != "1" &&
                    Directory.Exists(profile) && Path.IsPathRooted(profile) &&
                    Guid.TryParseExact(Path.GetFileName(profile), "N", out _) &&
                    !File.Exists(Path.Combine(profile, "courtyard.mission")), "expected one isolated Win64 courtyard");
                started = true;
                run.game = game;
                run.session = game.Range.Session;
                run.scene = game.gameObject.scene.handle;
                run.keyboard = InputSystem.AddDevice<Keyboard>();
                run.mouse = InputSystem.AddDevice<Mouse>();
                InputSystem.onAfterUpdate += run.SelectDevices;
                Time.captureFramerate = 60;
                run.deadline = Time.frameCount + 600;
                run.end = Time.realtimeSinceStartupAsDouble + 90;
                run.route = run.Run();
                Debug.Log($"KV-RESTART START sha={game.Revision} scene={run.scene}");
            }
            catch (Exception error) { run.Fail(error); }
        }

        static void Require(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }

        void SelectDevices()
        {
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
        }

        void LateUpdate()
        {
            if (finished) return;
            try
            {
                Require(Time.frameCount < deadline && Time.realtimeSinceStartupAsDouble < end, "timeout");
                Require(SceneManager.GetActiveScene().handle == scene && game.Range.Ready &&
                    game.Range.Session == session && !game.Range.RestartPending && !game.Range.Health.IsDowned,
                    "scene or session interrupted");
                if (stage != "install" && stage != "startup") Require(Application.isFocused, "lost focus");
                if (route.MoveNext())
                {
                    var key = route.Current;
                    InputSystem.QueueStateEvent(keyboard, key == Key.None ? default(KeyboardState) : new KeyboardState(key));
                    InputSystem.QueueStateEvent(mouse, hold ? new MouseState().WithButton(MouseButton.Left) : default);
                    return;
                }
                finished = true;
                Debug.Log($"KV-RESTART PASS sha={game.Revision} scene={scene} shots={session.Shots}");
                Application.Quit(0);
            }
            catch (Exception error) { Fail(error); }
        }

        IEnumerator<Key> Run()
        {
            stage = "startup";
            var pilot = game.Range.Pilot;
            while (!Application.isFocused || !pilot.CanUseWeapon) yield return Key.None;
            stage = "hints";
            yield return Key.None;
            Require(pilot.ShowControlHints, "missing default commands");
            yield return Key.F1;
            Require(!pilot.ShowControlHints && pilot.CanUseWeapon, "F1 did not hide commands");
            yield return Key.F1;
            Require(!pilot.ShowControlHints && pilot.CanUseWeapon, "held F1 toggled twice");
            yield return Key.None;
            yield return Key.F1;
            Require(pilot.ShowControlHints && pilot.CanUseWeapon, "F1 did not restore commands");
            yield return Key.None;
            Debug.Log("KV-RESTART HINTS hide=1 held=1 restore=1");
            stage = "rifle";
            yield return Key.Digit2;
            for (int i = 0; i < 30; i++) yield return Key.None;
            Require(session.Selected == WeaponSlot.AKX200 && session.Shots == 0 &&
                session.Magazine == 30 && session.Reserve == 240, "expected fresh automatic rifle");
            hold = true;
            yield return Key.None;
            hold = false;
            yield return Key.None;
            CheckAmmo(29, 240, 1);

            stage = "reload";
            yield return Key.R;
            while (session.Reload01 < .3f)
            {
                Require(session.IsReloading, "reload did not start or was interrupted");
                yield return Key.None;
            }
            float frozen = session.Reload01;
            bool audio = AudioListener.pause;
            float scale = Time.timeScale;
            stage = "prompt";
            hold = true;
            yield return Key.B;
            var cancel = GameObject.Find("/Courtyard pause/Restart prompt/Cancel");
            Require(cancel && cancel.TryGetComponent<Button>(out var button) && button.IsInteractable() &&
                EventSystem.current && EventSystem.current.currentSelectedGameObject == cancel, "B did not focus Cancel");
            for (int i = 0; i < 12; i++)
            {
                Require(pilot.MenuPaused && AudioListener.pause && Time.timeScale == 0 &&
                    session.IsReloading && session.Reload01 == frozen && mouse.leftButton.isPressed,
                    "prompt changed reload or failed to pause");
                CheckAmmo(29, 240, 1);
                yield return Key.None;
            }
            Debug.Log($"KV-RESTART PROMPT scene={scene} frozen={frozen:F4}");
            stage = "cancel";
            Require(EventSystem.current.currentSelectedGameObject == cancel, "Cancel lost focus");
            yield return Key.Enter;
            Require(!pilot.MenuPaused && !cancel.activeInHierarchy && Time.timeScale == scale &&
                AudioListener.pause == audio && session.IsReloading && session.Reload01 == frozen,
                "Cancel failed to resume the same reload");

            stage = "resume";
            float previous = frozen;
            while (session.IsReloading)
            {
                CheckAmmo(29, 240, 1);
                yield return Key.None;
                Require(mouse.leftButton.isPressed && pilot.CanUseWeapon, "held trigger or weapon unavailable");
                if (!session.IsReloading) break;
                Require(session.Reload01 > previous, "reload regressed or stalled");
                previous = session.Reload01;
            }
            Require(previous > .95f, "reload completed prematurely");
            for (int i = 0; i < 18; i++)
            {
                yield return Key.None;
                Require(mouse.leftButton.isPressed && !session.IsReloading && pilot.CanUseWeapon, "input lost");
                CheckAmmo(30, 239, 1);
            }
            Debug.Log($"KV-RESTART RESUME scene={scene} progress={previous:F4} heldShots=0");
            stage = "rearm";
            hold = false;
            yield return Key.None;
            CheckAmmo(30, 239, 1);
            hold = true;
            yield return Key.None;
            CheckAmmo(29, 239, 2);
        }

        void CheckAmmo(int magazine, int reserve, int shots) =>
            Require(session.Selected == WeaponSlot.AKX200 && session.Magazine == magazine &&
                session.Reserve == reserve && session.Shots == shots, "unexpected ammunition or shot count");

        void Fail(Exception error)
        {
            finished = true;
            Debug.LogError($"KV-RESTART FAIL stage={stage} scene={scene} progress={session?.Reload01} shots={session?.Shots} {error}");
            Application.Quit(2);
        }

        void OnDestroy()
        {
            route?.Dispose();
            InputSystem.onAfterUpdate -= SelectDevices;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            Time.captureFramerate = clock;
        }
    }
}
