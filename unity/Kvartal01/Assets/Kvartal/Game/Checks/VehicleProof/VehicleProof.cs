using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoRange;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Kvartal.Game.Checks
{
    // Advance once per rendered frame, after the production camera and weapon input.
    [DefaultExecutionOrder(12000)]
    public sealed partial class VehicleProof : MonoBehaviour
    {
        const string Flag = "-kvVehicleProof";
        KvartalGame game;
        NivaPilotCar niva, patrol;
        NivaPilot Pilot => game.Range.Pilot;
        Keyboard keyboard;
        Mouse mouse;
        MouseState pointer;
        IEnumerator<KeyboardState> route;
        int clock, stageFrame, hits, throttleSteps;
        double deadline;
        string stage = "startup";
        bool running, finished;

        public static void Install(KvartalGame game, NivaPilotCar niva, NivaPilotCar patrol)
        {
            if (Application.isEditor) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, Flag);
            if (index < 0)
            {
                if (Array.IndexOf(args, ContactFlag) >= 0)
                {
                    Debug.LogError("KV-VEHICLE FAIL contact requires -kvVehicleProof");
                    Application.Quit(2);
                }
                return;
            }
            var proof = game.gameObject.AddComponent<VehicleProof>();
            proof.clock = Time.captureFramerate;
            try
            {
                Require(Array.LastIndexOf(args, Flag) == index &&
                    !Array.Exists(args, a => a == "-kvGameReplay" || a == "-kvWildlifeProof" ||
                        a == "-kvCombatProof" || a == "-kvBench" || a == "-nivaCheck" || a == "-kvYarikCheck"),
                    "run this check alone");
                Require(game.gameObject.scene.name == "CourtyardNiva" && game.Range.Ready &&
                    game.Destruction && game.Fire && niva && patrol && niva != patrol &&
                    niva.gameObject.scene == game.gameObject.scene && patrol.GetComponent<PatrolVehicle>() &&
                    patrol.gameObject.scene == game.gameObject.scene, "missing live courtyard bindings");
                proof.checkContact = ContactRequested(args);
                proof.game = game;
                proof.niva = niva;
                proof.patrol = patrol;
                proof.keyboard = InputSystem.AddDevice<Keyboard>();
                proof.mouse = InputSystem.AddDevice<Mouse>();
                InputSystem.onAfterUpdate += proof.SelectDevices;
                game.Range.Simulation.HitLanded += proof.OnHit;
                game.Destruction.PropHit += proof.OnProp;
                NivaPilot.DriveTraced += proof.OnDrive;
                Time.captureFramerate = 60;
                proof.deadline = Time.realtimeSinceStartupAsDouble + 90;
                proof.stageFrame = Time.frameCount;
                proof.route = proof.Run().GetEnumerator();
                Debug.Log($"KV-VEHICLE START sha={game.Revision}");
            }
            catch (Exception e) { proof.Fail(e); }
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

        void Step(string name)
        {
            stage = name;
            stageFrame = Time.frameCount;
            Debug.Log($"KV-VEHICLE STEP {stage} frame={stageFrame} feet={Pilot.PlayerPosition:F2} hits={hits}");
        }

        void LateUpdate()
        {
            if (finished) return;
            try
            {
                Require(Time.frameCount - stageFrame < 420 && Time.realtimeSinceStartupAsDouble < deadline,
                    $"timeout pos={Pilot.PlayerPosition:F2} speed={patrol.Speed:F2} seated={Pilot.IsDriving} ready={Pilot.CanUseWeapon}");
                Require(game.Range.Ready && !game.Range.RestartPending && !game.Range.Health.IsDowned, "range interrupted");
                if (running) Require(Application.isFocused && !Pilot.MenuPaused && !Pilot.InCutscene &&
                    Time.timeScale > 0, "lost focus or gameplay suspended");
                pointer = default;
                if (route.MoveNext())
                {
                    InputSystem.QueueStateEvent(keyboard, route.Current);
                    InputSystem.QueueStateEvent(mouse, pointer);
                    return;
                }
                finished = true;
                Debug.Log($"KV-VEHICLE PASS sha={game.Revision} hits={hits} fireTicks={fireTicks} frame={Time.frameCount}");
                Application.Quit(0);
            }
            catch (Exception e) { Fail(e); }
        }

        void Fail(Exception e)
        {
            finished = true;
            Debug.LogError($"KV-VEHICLE FAIL stage={stage} frame={Time.frameCount} hits={hits} {e}");
            Application.Quit(2);
        }

        void OnDestroy()
        {
            if (game && game.Range && game.Range.Simulation != null) game.Range.Simulation.HitLanded -= OnHit;
            if (game && game.Destruction) game.Destruction.PropHit -= OnProp;
            NivaPilot.DriveTraced -= OnDrive;
            route?.Dispose();
            InputSystem.onAfterUpdate -= SelectDevices;
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            Time.captureFramerate = clock;
        }

        void OnDrive(NivaPilot pilot, string phase, int frame, Vector2 input, bool brake, bool valid)
        {
            if (pilot == Pilot && pilot.ActiveCar == patrol && phase == "apply" && valid && !brake && input.y > .9f)
                throttleSteps++;
        }

        IEnumerable<KeyboardState> Walk(Vector3 destination)
        {
            while (true)
            {
                var offset = destination - Pilot.PlayerPosition;
                offset.y = 0;
                if (offset.magnitude < .20f) break;
                var camera = game.Range.View.transform;
                float turn = Mathf.DeltaAngle(camera.eulerAngles.y, Quaternion.LookRotation(offset).eulerAngles.y);
                pointer.delta = new Vector2(turn / .18f, 0);
                yield return Mathf.Abs(turn) > 4 ? default : new KeyboardState(Key.W);
            }
            yield return default;
        }

        IEnumerable<KeyboardState> Run()
        {
            var session = game.Range.Session;
            while (!Application.isFocused || !Pilot.CanUseWeapon || !session.BenchDrawn) yield return default;
            running = true;
            Require(!Pilot.IsDriving && Pilot.WalkingController.enabled && session.Shots == 0 &&
                niva.ShotCount == 0 && patrol.ShotCount == 0 && game.Fire.BurningCount == 0 &&
                game.Fire.ParticleCount == 0, "dirty startup");
            Step("pistol");
            // The default courtyard spawn looks across the left door at waist height.
            int magazine = session.Magazine;
            var view = game.Range.View.transform;
            Expect(niva.transform, view.position, view.forward, 8f);
            pointer = new MouseState().WithButton(MouseButton.Left);
            yield return default;
            while (!landed) yield return default;
            Require(session.Shots == 1 && session.Magazine == magazine - 1 && niva.ShotCount == 1,
                "player shot did not consume exactly one round and hit the Niva");
            foreach (var keys in DamageCar(niva, 1)) yield return keys;
            Require(patrol.ShotCount == 0 && patrol.FlatMask == 0 && patrol.EngineLoss == 0, "shared vehicle damage");
            foreach (var keys in School()) yield return keys;

            Step("approach");
            var car = patrol.transform;
            var start = car.position;
            // Clear both front bumpers, cross the lane and turn back toward the driver's door.
            var across = start + car.forward * 3f - car.right * 1.55f;
            foreach (var keys in Walk(new Vector3(Pilot.PlayerPosition.x, start.y, across.z))) yield return keys;
            foreach (var keys in Walk(across)) yield return keys;
            foreach (var keys in Walk(start - car.right * 1.55f)) yield return keys;
            Step("enter");
            while (patrol.Speed > .12f || !Pilot.CanUseWeapon) yield return default;
            yield return new KeyboardState(Key.E);
            while (!Pilot.IsDriving) yield return default;
            Require(Pilot.ActiveCar == patrol && !Pilot.WalkingController.enabled, "wrong seat");
            yield return default;
            yield return new KeyboardState(Key.C);
            yield return default;
            var eye = car.InverseTransformPoint(view.position);
            Require(Vector3.Distance(eye, new Vector3(-.415f, 1.525f, -.095f)) < .08f, $"wrong patrol eye {eye}");

            Step("drive");
            var forward = car.forward;
            while (Vector3.Dot(car.position - start, forward) < 1f || patrol.Speed < 2f)
                yield return new KeyboardState(Key.W);
            Require(throttleSteps > 0 && Pilot.ActiveCar == patrol, "no applied patrol throttle");
            Debug.Log($"KV-VEHICLE DRIVE delta={car.position-start:F2} speed={patrol.Speed:F2} applied={throttleSteps}");
            Step("brake");
            do { yield return new KeyboardState(Key.Space); } while (patrol.Speed > .09f);
            foreach (var keys in DamageCar(patrol, 0)) yield return new KeyboardState(Key.Space);

            Step("stalled");
            var stopped = car.position;
            throttleSteps = 0;
            for (int i = 0; i < 60; i++) yield return new KeyboardState(Key.W);
            Require(throttleSteps >= 10 && Pilot.ActiveCar == patrol && patrol.Speed < .15f &&
                Vector3.Distance(stopped, car.position) < .15f, "stalled patrol moved or controls missing");
            Debug.Log($"KV-VEHICLE STALL delta={car.position-stopped:F3} speed={patrol.Speed:F3} applied={throttleSteps}");
            Step("exit");
            yield return new KeyboardState(Key.Space);
            yield return new KeyboardState(Key.Space, Key.E);
            while (Pilot.IsDriving || !Pilot.CanUseWeapon) yield return default;
            Require(!Pilot.ActiveCar && Pilot.WalkingController.enabled && niva.ShotCount == 7 &&
                patrol.ShotCount == 6 && hits == 22, "exit or final round accounting");
            if (checkContact)
                foreach (var keys in PatrolContact()) yield return keys;
        }
    }
}
