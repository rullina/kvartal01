using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Core.State;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Command = Kvartal.Game.Checks.ReplayRoute.Command;
using Stage = Kvartal.Game.Checks.ReplayRoute.Stage;

namespace Kvartal.Game.Checks
{
    // Runs after pilot.LateUpdate and its ViewReady listeners. Input is consumed next frame.
    [DefaultExecutionOrder(12000)]
    public sealed partial class GameReplay : MonoBehaviour
    {
        static GameReplay run;
        ReplayRoute route;
        NivaPilot pilot;
        Camera view;
        D1Session session;
        D1Target plate;
        DemoPane pane;
        PlayerHealth health;
        IReadOnlyList<SwatActor> squad;
        Func<int> checkpoint;
        Func<bool> save, load, canLoad;
        InputSettings previousSettings, replaySettings;
        bool previousBackground;
        Keyboard keyboard;
        Mouse mouse;
        Vector3 spawn, seat, line, stop;
        Vector2 look;
        bool damaged, policeHit, paneHit, finished;
        int clock, bindings, contacts;
        string mode, revision, captureProfile;
        int captures;
        ReplayTiming timing;
        double nextTrigger;
        IDisposable skipWatch;
        int objectiveEnds;
        bool skipped, skipReady;
        float skipElapsed = -1f;

        public static void Install(string revision, NivaPilot pilot, Camera view, Transform yard,
            D1Session session, DemoPane pane, PlayerHealth health, IReadOnlyList<SwatActor> squad,
            Func<int> checkpoint, Func<bool> save, Func<bool> load, Func<bool> canLoad)
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-kvGameReplay");
            if (index < 0 || Application.isEditor) return;
            try
            {
                if (!run)
                {
                    var host = new GameObject("Win64 game replay");
                    DontDestroyOnLoad(host);
                    run = host.AddComponent<GameReplay>();
                    run.Begin(args, index, revision);
                }
#if KVARTAL_ONE_MAP
                if (run.mapTest==null && run.arrowRun==null)
                    throw new InvalidOperationException("Tavda needs -kvOneRoute or -kvLodgedArrow");
                const string expected="Tavda";
#else
                const string expected="CourtyardNiva";
                if (!pane && run.arrowRun==null) throw new InvalidOperationException("Missing pane");
#endif
                if (!pilot || !view || !yard || !session || health == null || squad == null ||
                    pilot.gameObject.scene.name != expected || revision != run.revision ||
                    (run.bindings > 0 && !run.route.Loading) || ++run.bindings > 2)
                    throw new InvalidOperationException("wrong scene, duplicate or missing binding");
                run.pilot = pilot;
                run.view = view;
                if (run.session) run.session.HitLanded -= run.OnHit;
                run.session = session;
                session.HitLanded += run.OnHit;
                run.pane = pane;
                run.squad = squad;
                if (run.arrowRun == null && pane)
                {
                    run.plate = yard.Find("Target/Target").GetComponent<D1Target>();
                    run.line = yard.Find("FiringLine").position;
                    run.stop = yard.Find("Stop").position;
                }
                run.checkpoint = checkpoint;
                run.save = save;
                run.load = load;
                run.canLoad = canLoad;
                if (run.health != null) run.health.Damaged -= run.OnDamage;
                run.health = health;
                run.damaged = run.policeHit = run.paneHit = false;
                health.Damaged += run.OnDamage;
                if (run.bindings == 1) run.spawn = pilot.PlayerPosition;
            }
            catch (Exception error) { run.Fail(error); }
        }

        void Begin(string[] args, int index, string sha)
        {
            clock = Time.captureFramerate;
            string profile = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            mode = index + 1 < args.Length ? args[index + 1] : "";
            if (!ReplayWindow.Virtual || !ReplayWindow.ValidRequest(args, profile))
                throw new InvalidOperationException("use the replay launcher and an isolated profile");
#if !ENABLE_INPUT_SYSTEM
            throw new InvalidOperationException("game input requires Unity Input System");
#else
#if KVARTAL_ONE_MAP
            args=SuiteArgs(args,profile);
#endif
            if (Array.IndexOf(args, "-kvReplayScreenshots") >= 0) captureProfile = profile;
            if (Array.IndexOf(args, "-kvContinueProof") >= 0)
            {
                if (captureProfile != null || Array.IndexOf(args, "-kvContinueProof") != Array.LastIndexOf(args, "-kvContinueProof"))
                    throw new InvalidOperationException("invalid Continue proof flags");
                proof = new MissionSlots(profile);
                secondSlot = Path.Combine(profile, "courtyard-2.mission");
                if (File.Exists(secondSlot) != (mode == "resume") || File.Exists(secondSlot + ".bak"))
                    throw new InvalidOperationException("unexpected Continue proof profile");
            }
            int skip = Array.IndexOf(args, "-kvReplaySkip");
            if (skip >= 0)
            {
                if (mode != "play" || proof != null || captureProfile != null || skip != Array.LastIndexOf(args, "-kvReplaySkip"))
                    throw new InvalidOperationException("skip requires a separate play run");
                skipWatch = GameEvents.Subscribe<TimelineFinished>(e =>
                {
                    if (e.Id != "mission-objective") return;
                    objectiveEnds++;
                    skipped = e.Skipped;
                });
            }
            revision = sha;
            route = new ReplayRoute(mode == "resume");
#if KVARTAL_ONE_MAP
            int request = Array.IndexOf(args, "-kvOneRoute");
            if (request >= 0)
            {
                if (request + 1 >= args.Length || request != Array.LastIndexOf(args, "-kvOneRoute") || mode != "play" ||
                    Array.IndexOf(args, "-kvLodgedArrow") >= 0 || proof != null || skipWatch != null)
                    throw new InvalidOperationException("isolated one-map test required");
                mapTest = CheckOneMap(args[request+1]);
            }
#endif
            if (Array.IndexOf(args, "-kvLodgedArrow") >= 0)
            {
                if (mode != "play" || proof != null || skipWatch != null || captureProfile != null ||
                    Array.IndexOf(args, "-kvReplayTiming") >= 0)
                    throw new InvalidOperationException("lodged arrow requires a separate play run");
                arrowRun = CheckArrow();
                if (Array.IndexOf(args, "-kvPinLimb") >= 0) arrowFrameLimit = 1200;
            }
            if (Array.IndexOf(args, "-kvReplayTiming") < 0) Time.captureFramerate = 60;
            else
            {
                if (mode != "play" || captureProfile != null || proof != null || clock != 0 ||
                    Array.IndexOf(args, "-kvReplayTiming") != Array.LastIndexOf(args, "-kvReplayTiming"))
                    throw new InvalidOperationException("timing requires a separate real-time play run");
                timing = new ReplayTiming(profile, sha);
            }

            // A new device can be disabled immediately when added to an unfocused Player.
            // Preserve normal input update timing. Only this replay owns the temporary settings.
            previousBackground = Application.runInBackground;
            previousSettings = InputSystem.settings;
            replaySettings = Instantiate(previousSettings);
            replaySettings.hideFlags = HideFlags.HideAndDontSave;
            replaySettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            InputSystem.settings = replaySettings;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            SelectDevices();
            InputSystem.onEvent += IgnoreOtherControls;
            InputSystem.onAfterUpdate += SelectDevices;
            Debug.Log($"KV-REPLAY START mode={mode} sha={revision}");
#endif
        }

        // Ignore real keyboard and mouse activity inside this Player only. Keep device lifecycle events.
        void IgnoreOtherControls(InputEventPtr input, InputDevice device)
        {
            if (device == keyboard || device == mouse || !(device is Keyboard || device is Mouse)) return;
            if (input.IsA<StateEvent>() || input.IsA<DeltaStateEvent>() || input.IsA<TextEvent>())
                input.handled = true;
        }

        void SelectDevices()
        {
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
        }

        void OnDamage(double amount) => damaged |= amount > 0;

        void OnHit(BulletHitInfo hit)
        {
            var target = hit.Collider?.Target;
            if (contacts++ < 12)
            {
                var collider = (hit.Collider as UnityBulletCollider)?.Collider;
                Debug.Log(FormattableString.Invariant(
                    $"KV-REPLAY HIT frame={Time.frameCount} stage={route.Current} source={hit.Source} target={target?.GetType().Name ?? "-"} collider={(collider ? collider.name : "-")} damage={hit.Damage:F1} speed={hit.Velocity.Length:F2}"));
            }
            if (hit.Source == "police" && target is D2HealthReceiver player && player.Health == health)
                policeHit = true;
            if (route.Current == Stage.Shatter && hit.Source == "rifle" && target is Component glass &&
                glass.transform.IsChildOf(pane.transform)) paneHit = true;
        }

        static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        ReplayRoute.Sample Observe()
        {
            Vector3 position = pilot.PlayerPosition;
            if (route.Current == Stage.Enter && pilot.IsDriving) seat = position;
            Vector3 aim = route.Current == Stage.Approach ? line - position :
                (route.Current == Stage.AimPane ? pane.Center : plate.transform.position) - view.transform.position;
            if (route.Current == Stage.Approach) aim.y = 0;
            var angle = aim.sqrMagnitude > .0001f ? Quaternion.LookRotation(aim).eulerAngles : Vector3.zero;
            var actual = view.transform.eulerAngles;
            look = new Vector2(Mathf.DeltaAngle(actual.y, angle.y), Mathf.DeltaAngle(angle.x, actual.x));
            var sample = new ReplayRoute.Sample
            {
                Scene = pilot.gameObject.scene.handle, Ready = pilot.CanUseWeapon && view.isActiveAndEnabled,
                Drawn = session.BenchDrawn, Driving = pilot.IsDriving,
                Walking = pilot.WalkingController.enabled && pilot.WalkingController.gameObject.activeInHierarchy,
                Walked = Horizontal(position - spawn), Driven = Horizontal(position - seat),
                Remaining = stop.z - position.z, Speed = pilot.VehicleSpeed, ToLine = Horizontal(position - line),
                AimError = look.magnitude, Shots = session.Shots, Magazine = session.Magazine,
                Bullets = session.ActiveBullets, Hits = plate.Hits, TargetHp = plate.Health,
                Broken = pane.Broken, Shards = pane.ActiveShards, Damaged = damaged, Hp = health.Hp,
                Checkpoint = checkpoint(), PoliceHit = policeHit, PaneHit = paneHit,
                WaitingForTrigger = timing != null && Time.timeAsDouble < nextTrigger
            };
            foreach (var officer in squad)
            {
                if (!officer.isActiveAndEnabled) continue;
                sample.Officers++;
                sample.Alert |= officer.Alert;
                sample.Replies += officer.Replies;
            }
            return sample;
        }

        void LateUpdate()
        {
#if KVARTAL_ONE_MAP
            if (queueIdle)
            {
                try { PollQueue(); } catch(Exception error) { queueIdle=false; Debug.LogException(error); Application.Quit(2); }
                return;
            }
#endif
            if (finished) return;
            try
            {
                timing?.Sample(route.Current);
                if (proof != null && ui == Ui.Restoring)
                {
                    VerifyContinue();
                    return;
                }
                if (!pilot && route.Loading)
                {
                    route.Step(default);
                    return;
                }
                var before = route.Current;
                if (!keyboard.added || !mouse.added || !keyboard.enabled || !mouse.enabled ||
                    Keyboard.current != keyboard || Mouse.current != mouse)
                    throw new InvalidOperationException($"virtual input unavailable at frame {Time.frameCount}");
                if (health.IsDowned) throw new InvalidOperationException("downed before manual restart");
#if KVARTAL_ONE_MAP
                if (mapTest != null)
                {
                    if (++testFrame > 41000) throw new InvalidOperationException("journey timeout");
                    if (!mapTest.MoveNext())
                    {
                        Debug.Log($"KV-ONE VERIFIED frames={testFrame}");
                        finished = true;
                        timing?.Save();
                        if(!EndCase()) Application.Quit(0);
                    }
                    return;
                }
#endif
                if (arrowRun != null)
                {
                    if (++arrowFrames > arrowFrameLimit) throw new InvalidOperationException("arrow replay timeout");
                    if (!arrowRun.MoveNext())
                    {
                        finished = true;
#if KVARTAL_SCHOOL
                        if (observedNative) Debug.Log($"KV-ARROW MEASURED sha={revision} frames={arrowFrames}");
                        else
#endif
                        Debug.Log($"KV-ARROW PASS sha={revision} frames={arrowFrames}");
#if KVARTAL_ONE_MAP
                        if(EndCase()) return;
#endif
                        Application.Quit(0);
                    }
                    return;
                }
                if (proof != null && ui != Ui.Idle)
                {
                    StepMenu();
                    return;
                }
                var s = Observe();
                Command command;
                try { command = route.Step(s); }
                catch (InvalidOperationException)
                {
                    Trace(before, s);
                    throw;
                }
                if (skipWatch != null) command = CheckSkip(before, s, command);
                if (before != route.Current) Trace(before, s);
                else if (route.Frames == 1 || route.Frames == 60 || route.Frames == 300 ||
                         route.Frames == 600 || route.Frames == 900 ||
                         before == Stage.Exit && (route.Frames == 210 || route.Frames == 230))
                    Gates(before, s);
                if (proof != null && (command == Command.Save || command == Command.Reset || command == Command.Load))
                {
                    ui = command == Command.Save ? Ui.Older : command == Command.Reset ? Ui.Select : Ui.Latest;
                    originalScene = s.Scene;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                    InputSystem.QueueStateEvent(mouse, default(MouseState));
                    return;
                }
                if (command == Command.Save && (canLoad() || !save() || !canLoad()))
                    throw new InvalidOperationException("checkpoint save failed");
                if (command == Command.Load && (!canLoad() || !load()))
                    throw new InvalidOperationException("checkpoint load failed");
                Queue(command);
                var stage = route.Current;
                bool terminal = stage == Stage.Restarted || stage == Stage.Resumed;
                if (terminal && (bindings != 2 || !canLoad()))
                    throw new InvalidOperationException("lost scene or save");
                if (terminal) finished = true;
                if (captureProfile != null && CaptureFrame(before, stage))
                    StartCoroutine(Capture(stage, Time.frameCount, terminal));
                else if (terminal) Complete();
            }
            catch (Exception error) { Fail(error); }
        }

        // Additional opt-in path inside the validated virtual replay Player only.
        enum Ui { Idle, Older, Resume, Select, Ask, Confirm, Quitting, Latest, Restoring }
        Ui ui;
        MissionSlots proof;
        string secondSlot;
        int originalScene, waiting;

        static Button Control(string name)
        {
            var go = GameObject.Find("/Courtyard pause/Panel/" + name);
            var button = go ? go.GetComponent<Button>() : null;
            if (!EventSystem.current || !button || !button.isActiveAndEnabled || !button.IsInteractable())
                throw new InvalidOperationException("missing active pause control " + name);
            return button;
        }

        static void Submit(string name)
        {
            var button = Control(name);
            var events = EventSystem.current;
            events.SetSelectedGameObject(button.gameObject);
            Debug.Log($"KV-CONTINUE SUBMIT {name} frame={Time.frameCount}");
            if (events.currentSelectedGameObject != button.gameObject ||
                !ExecuteEvents.Execute(button.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler))
                throw new InvalidOperationException("submit failed " + name);
        }

        MissionSnapshot Live()
        {
            var w = session.CaptureMissionWeapons();
            return new MissionSnapshot(checkpoint(), w.selected, w.pistol, w.pistolReserve, w.rifle,
                w.rifleReserve, w.arrows, w.bolts, w.loaded, health.Hp);
        }

        MissionSnapshot Saved(int slot)
        {
            if (!proof.Read(slot, out var value, out bool recovered) || recovered)
                throw new InvalidOperationException("missing primary save " + slot);
            return value;
        }

        void StepMenu()
        {
            Queue(Command.None);
            if (ui == Ui.Quitting)
            {
                if (++waiting > 120) throw new InvalidOperationException("menu did not quit");
                return;
            }
            if (!pilot.MenuPaused || Time.timeScale != 0 || !AudioListener.pause || bindings != 1)
                throw new InvalidOperationException("pause failed at " + ui);
            switch (ui)
            {
                case Ui.Older:
                    Submit("Save game");
                    if (checkpoint() != 2 || !Saved(1).Equals(Live()))
                        throw new InvalidOperationException("older slot mismatch");
                    ui = Ui.Resume;
                    break;
                case Ui.Resume:
                    Submit("Resume");
                    if (pilot.MenuPaused) throw new InvalidOperationException("still paused");
                    ui = Ui.Idle;
                    break;
                case Ui.Select:
                    Submit("Change slot");
                    ui = Ui.Ask;
                    break;
                case Ui.Ask:
                    Submit("Save and quit");
                    ui = Ui.Confirm;
                    break;
                case Ui.Confirm:
                    if (File.Exists(secondSlot) || File.Exists(secondSlot + ".bak") ||
                        Control("Save and quit").GetComponentInChildren<Text>().text != OneMapText.Ui("Confirm save and quit"))
                        throw new InvalidOperationException("missing confirmation or premature save");
                    var live = Live();
                    if (live.Checkpoint != 3 || live.Pistol != 6 || !(live.Hp > 0 && live.Hp < 100))
                        throw new InvalidOperationException("expected damage and spent ammunition");
                    Debug.Log("KV-CONTINUE CONFIRMED-PROMPT slot=2");
                    Submit("Save and quit");
                    if (!Saved(2).Equals(live)) throw new InvalidOperationException("saved state mismatch");
                    Debug.Log("KV-CONTINUE SAVED " + State(live));
                    ui = Ui.Quitting; // Only the real menu may request a successful exit here.
                    break;
                case Ui.Latest:
                    if (checkpoint() != 0 || health.Hp != 100 || Saved(1).Checkpoint != 2 ||
                        Saved(2).Checkpoint != 3 || Saved(0).Pistol == Saved(2).Pistol)
                        throw new InvalidOperationException("expected cold start with distinct saves");
                    ui = Ui.Restoring;
                    Submit("Continue latest");
                    break;
            }
        }

        static string State(MissionSnapshot s) => FormattableString.Invariant(
            $"checkpoint={s.Checkpoint} hp={s.Hp:R} selected={s.Selected} ammo={s.Pistol},{s.PistolReserve},{s.Rifle},{s.RifleReserve},{s.Arrows},{s.Bolts},{s.Loaded}");

        void VerifyContinue()
        {
            if (++waiting > 900) throw new InvalidOperationException("Continue timeout");
            if (bindings != 2 || !pilot || !pilot.CanUseWeapon) return;
            var s = Observe();
            var live = Live();
            if (s.Scene == originalScene || !s.Ready || !s.Walking || s.Driving || s.ToLine >= .5f ||
                pilot.MenuPaused || s.Shots != 0 || s.Officers != 4 || !live.Equals(Saved(2)))
                throw new InvalidOperationException("Continue state mismatch " + State(live));
            if (CourtyardMenuActions.For(pilot).SelectedSlot != 2 || Saved(1).Checkpoint != 2)
                throw new InvalidOperationException("Continue did not preserve the selected manual slot");
            Debug.Log("KV-CHECKPOINT SELECTED slot=2 older=2");
            Debug.Log("KV-CONTINUE RESTORED " + State(live));
            finished = true;
            Application.Quit(0);
        }

        bool CaptureFrame(Stage before, Stage stage)
        {
            // Include one in-progress exit even if control never returns.
            if (stage == Stage.Exit) return route.Frames == 60;
            return before != stage && (stage == Stage.Walk || stage == Stage.Drive || stage == Stage.Brake ||
                stage == Stage.Approach || stage == Stage.AimPane || stage == Stage.ReturnFire ||
                stage == Stage.ReloadScene || stage == Stage.Restarted || stage == Stage.Resumed);
        }

        IEnumerator Capture(Stage stage, int frame, bool terminal)
        {
            yield return new WaitForEndOfFrame();
            Texture2D texture = null;
            try
            {
                if (++captures > (mode == "play" ? 9 : 1) || Time.frameCount != frame ||
                    Screen.width < 1 || Screen.height < 1 || Screen.width > 1280 || Screen.height > 720)
                    throw new InvalidOperationException("invalid replay capture frame, count or dimensions");
                texture = ScreenCapture.CaptureScreenshotAsTexture();
                if (!texture || texture.width != Screen.width || texture.height != Screen.height)
                    throw new InvalidOperationException("invalid replay framebuffer");
                var png = texture.EncodeToPNG();
                if (png == null || png.Length == 0 || png.Length > 4 * 1024 * 1024)
                    throw new InvalidOperationException("invalid replay PNG size");
                string file = Path.Combine(captureProfile, $"{mode}-{stage}.png");
                using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    stream.Write(png, 0, png.Length);
                Debug.Log($"KV-REPLAY CAPTURE mode={mode} stage={stage} frame={frame} width={texture.width} height={texture.height} bytes={png.Length}");
                if (terminal) Complete();
            }
            catch (Exception error) { Fail(error); }
            finally { if (texture) Destroy(texture); }
        }

        void Complete()
        {
            if (skipWatch != null && (!skipReady || objectiveEnds != 1 || !skipped))
                throw new InvalidOperationException("incomplete skip verification");
            timing?.Save();
            Debug.Log($"KV-REPLAY END mode={mode} state={route.Current} sha={revision}");
            Application.Quit(0);
        }

        // Observe the active game gates. Never recapture the cursor or release a cinematic here.
        void Gates(Stage stage, ReplayRoute.Sample s)
        {
            var eye = view.transform;
            string gates = FormattableString.Invariant(
                $"KV-REPLAY GATES stage={stage} tick={route.Frames} frame={Time.frameCount} focused={Application.isFocused} cursor={Cursor.lockState} visible={Cursor.visible} menu={pilot.MenuPaused} comparison={pilot.ComparisonOpen} cutscene={pilot.InCutscene} downed={health.IsDowned} pilot={pilot.isActiveAndEnabled} walking={s.Walking} seated={s.Driving} ready={s.Ready} weapon={pilot.CanUseWeapon} drawn={s.Drawn} keyboard={Keyboard.current == keyboard} mouse={Mouse.current == mouse} background={Application.runInBackground} policy={InputSystem.settings.backgroundBehavior}");
            string timing = FormattableString.Invariant(
                $" scale={Time.timeScale:F3} dt={Time.deltaTime:F6} unscaled={Time.unscaledDeltaTime:F6} capture={Time.captureDeltaTime:F6} audioPaused={AudioListener.pause}");
            string camera = FormattableString.Invariant(
                $" camera={view.isActiveAndEnabled} fov={view.fieldOfView:F2} eye={eye.position:F3} angles={eye.eulerAngles:F2} player={pilot.PlayerPosition:F3} aim={s.AimError:F3} shots={s.Shots} bullets={s.Bullets} checkpoint={s.Checkpoint}");
            Debug.Log(gates + timing + camera);
        }

        void Trace(Stage before, ReplayRoute.Sample s)
        {
            Gates(before, s);
            Debug.Log(FormattableString.Invariant(
                $"KV-REPLAY STEP {before}->{route.Current} scene={s.Scene} frame={Time.frameCount} checkpoint={s.Checkpoint} ready={s.Ready} seated={s.Driving} walk={s.Walked:F2} drive={s.Driven:F2} speed={s.Speed:F2} remaining={s.Remaining:F2} line={s.ToLine:F2} aim={s.AimError:F2} shots={s.Shots} mag={s.Magazine} hits={s.Hits} target={s.TargetHp} pane={s.Broken} shards={s.Shards} officers={s.Officers} alert={s.Alert} replies={s.Replies} hp={s.Hp:F1} damage={s.Damaged} policeHit={s.PoliceHit} paneHit={s.PaneHit}"));
        }

        // Observe the real timeline and the normal exit blend. Queue only keyboard input.
        Command CheckSkip(Stage before, ReplayRoute.Sample s, Command command)
        {
            bool space = keyboard.spaceKey.isPressed;
            if (objectiveEnds > 1 || (objectiveEnds == 1 && !skipped))
                throw new InvalidOperationException("expected one skipped objective");
            if (before != Stage.Exit)
            {
                if (pilot.InCutscene || (!skipReady && objectiveEnds != 0) ||
                    (before == Stage.Brake && command == Command.Interact && !space))
                    throw new InvalidOperationException("unexpected preview or missing brake");
                return command;
            }

            bool first = skipElapsed < 0;
            if (first) skipElapsed = 0;
            else skipElapsed += Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            if (s.Checkpoint != 2 || s.Driving || !s.Walking || (!skipReady && skipElapsed >= 3.5f))
                throw new InvalidOperationException("late or invalid return from preview");
            if (pilot.InCutscene)
            {
                if ((first ? space : !space) || objectiveEnds != 0 || s.Ready || Time.timeScale != 0f || !AudioListener.pause)
                    throw new InvalidOperationException("expected brake release then continuous Space during preview");
                return Command.Brake; // Virtual Space on the next frame, now on foot.
            }
            if (!skipped || skipElapsed < .85f || Time.timeScale != 1f || AudioListener.pause || pilot.MenuPaused)
                throw new InvalidOperationException("preview did not skip and restore gameplay");
            if (skipReady && !s.Ready) throw new InvalidOperationException("lost control after skip");
            if (!skipReady && s.Ready)
            {
                if (space) throw new InvalidOperationException("Space still held on control return");
                skipReady = true;
                Debug.Log(FormattableString.Invariant($"KV-REPLAY SKIP ready={skipElapsed:F3} frame={Time.frameCount}"));
            }
            return command;
        }

        void Queue(Command command)
        {
            KeyboardState keys = default;
            MouseState pointer = default;
            switch (command)
            {
                case Command.Forward: keys = new KeyboardState(Key.W); break;
                case Command.Interact: keys = new KeyboardState(Key.E); break;
                case Command.Brake: keys = new KeyboardState(Key.Space); break;
                case Command.Reset: keys = new KeyboardState(Key.B); break;
                case Command.Look: pointer.delta = look / .18f; break;
                case Command.Fire:
                    pointer = pointer.WithButton(MouseButton.Left);
                    nextTrigger = Time.timeAsDouble + .23;
                    break;
            }
            InputSystem.QueueStateEvent(keyboard, keys);
            InputSystem.QueueStateEvent(mouse, pointer);
        }

        void Fail(Exception error)
        {
            finished = true;
            Debug.LogError($"KV-REPLAY FAIL mode={mode} stage={route?.Current} {error}");
#if KVARTAL_ONE_MAP
            if (keyboard!=null && mouse!=null && !queueIdle && caseName!=null && pilot && EndCase(error.Message)) return;
#endif
            Application.Quit(2);
        }

        void OnDestroy()
        {
#if KVARTAL_ONE_MAP
            Application.logMessageReceived-=RecordError;
#endif
            skipWatch?.Dispose();
            timing?.Dispose();
            if (session) session.HitLanded -= OnHit;
            if (health != null) health.Damaged -= OnDamage;
            InputSystem.onAfterUpdate -= SelectDevices;
            InputSystem.onEvent -= IgnoreOtherControls;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (replaySettings)
            {
                if (InputSystem.settings == replaySettings) InputSystem.settings = previousSettings;
                Application.runInBackground = previousBackground;
                Destroy(replaySettings);
            }
            Time.captureFramerate = clock;
            run = null;
        }
    }
}
