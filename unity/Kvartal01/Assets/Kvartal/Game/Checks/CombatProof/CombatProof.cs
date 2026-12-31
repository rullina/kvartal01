using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoRange;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Mission = Kvartal.Core.State.MissionRun;

namespace Kvartal.Game.Checks
{
    // Lives through two real reloads. Each LateUpdate observes the last input and queues the next.
    [DefaultExecutionOrder(12000)]
    public sealed class CombatProof : MonoBehaviour
    {
        const string Flag = "-kvCombatProof";
        static CombatProof run;
        Keyboard keyboard;
        Mouse mouse;
        int clock, bindings, scene, deadline;
        bool loading, finished;
        string revision, stage;
        IEnumerator<Input> route;

        CourtyardRange range;
        CourtyardMission mission;
        CourtyardDestruction school;
        NivaPilotCar niva;
        CombatHud hud;
        D2HealthReceiver receiver;
        CapsuleCollider capsule;
        PlayerHealth health;
        BulletSimulator simulation;
        BulletHitInfo hit;
        int impacts, losses, deaths;
        double loss;
        NivaPilot Pilot => range.Pilot;

        readonly struct Input
        {
            public readonly KeyboardState Keys;
            public readonly MouseState Pointer;
            public Input(Key key = Key.None, bool fire = false)
            {
                Keys = key == Key.None ? default : new KeyboardState(key);
                Pointer = fire ? new MouseState().WithButton(MouseButton.Left) : default;
            }
        }

        public static void Install(KvartalGame game, CourtyardMission mission, NivaPilotCar niva)
        {
            var args = Environment.GetCommandLineArgs();
            if (Application.isEditor || Array.IndexOf(args, Flag) < 0) return;
            try
            {
                if (!run)
                {
                    var host = new GameObject("Combat proof");
                    DontDestroyOnLoad(host);
                    run = host.AddComponent<CombatProof>();
                    run.Begin(args, game.Revision);
                }
                run.Bind(game, mission, niva);
            }
            catch (Exception error) { Fail(error); }
        }

        void Begin(string[] args, string sha)
        {
            clock = Time.captureFramerate;
#if !ENABLE_INPUT_SYSTEM
            Require(false, "combat proof requires Unity Input System");
#endif
            string profile = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            Require(Array.IndexOf(args, Flag) == Array.LastIndexOf(args, Flag) &&
                !Array.Exists(args, a => a == "-kvGameReplay" || a == "-nivaCheck" ||
                    a == "-kvYarikCheck" || a == "-kvBench") &&
                Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") != "1" &&
                Directory.Exists(profile) && Path.IsPathRooted(profile) &&
                Guid.TryParseExact(Path.GetFileName(profile), "N", out _) &&
                !File.Exists(Path.Combine(profile, "courtyard.mission")),
                "use the isolated combat proof launcher");
            revision = sha;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.onAfterUpdate += SelectDevices;
            Time.captureFramerate = 60;
            route = Run().GetEnumerator();
            Debug.Log($"KV-COMBAT START sha={revision}");
        }

        void Bind(KvartalGame game, CourtyardMission current, NivaPilotCar car)
        {
            var active = game.gameObject.scene;
            Require(game.Revision == revision && active.name == "CourtyardNiva" && active.buildIndex >= 0 &&
                game.Range.Ready && current && car && (bindings == 0 || (loading && scene != active.handle)) &&
                bindings < 3, "unexpected courtyard binding");
            Unbind();
            bindings++;
            loading = false;
            scene = active.handle;
            range = game.Range;
            mission = current;
            niva = car;
            school = game.Destruction;
            health = range.Health;
            hud = range.GetComponent<CombatHud>();
            receiver = range.Feet.GetComponentInChildren<D2HealthReceiver>(true);
            capsule = receiver.GetComponent<CapsuleCollider>();
            Require(ReferenceEquals(receiver.Health, health) && capsule && hud, "wrong receiver or HUD");
            simulation = range.Simulation;
            simulation.HitLanded += OnImpact;
            health.Damaged += OnDamage;
            health.Downed += OnDeath;
            impacts = losses = deaths = 0;
            hit = null;
        }

        void SelectDevices()
        {
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
        }

        void OnImpact(BulletHitInfo info) { impacts++; hit = info; }
        void OnDamage(double amount) { losses++; loss = amount; }
        void OnDeath() => deaths++;

        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        void Watch(string action)
        {
            stage = action;
            deadline = Time.frameCount + 900;
        }

        void LateUpdate()
        {
            if (finished) return;
            try
            {
                if (deadline != 0) Require(Time.frameCount < deadline, "stage timeout");
                if (stage != null && stage != "startup" && !loading)
                    Require(Application.isFocused && Time.timeScale > 0 && !Pilot.MenuPaused, "input suspended");
                if (route.MoveNext())
                {
                    InputSystem.QueueStateEvent(keyboard, route.Current.Keys);
                    InputSystem.QueueStateEvent(mouse, route.Current.Pointer);
                    return;
                }
                finished = true;
                Debug.Log($"KV-COMBAT PASS sha={revision} bindings={bindings}");
                Application.Quit(0);
            }
            catch (Exception error) { Fail(error); }
        }

        IEnumerable<Input> Run()
        {
            Watch("startup");
            while (!Pilot.CanUseWeapon) yield return default;
            Vector3 spawn = Pilot.PlayerPosition;
            Fresh(Mission.Start, spawn);
            foreach (var input in Breach()) yield return input;
            foreach (var input in Incoming(false, 10)) yield return input;
            foreach (var input in Incoming(false, 120)) yield return input;
            foreach (var input in Restart(false)) yield return input;
            Fresh(Mission.Start, spawn);
            foreach (var input in Drive()) yield return input;
            foreach (var input in Incoming(true, 10, true)) yield return input;
            foreach (var input in Incoming(true, 10)) yield return input;
            foreach (var input in Incoming(true, 120)) yield return input;
            foreach (var input in Restart(true)) yield return input;
            Vector3 door = niva.transform.TransformPoint(new Vector3(-1.48f, .025f, 0));
            Fresh(Mission.Door, door);
            for (int i = 0; i < 30; i++) yield return default;
            Fresh(Mission.Door, door);
            Require(bindings == 3, "unexpected reload count");
        }

        void Fresh(int checkpoint, Vector3 expected)
        {
            Require(Pilot.CanUseWeapon && !Pilot.IsDriving && Pilot.WalkingController.enabled &&
                receiver.isActiveAndEnabled && capsule.enabled && hud.isActiveAndEnabled &&
                !hud.LatestVisibleHit.HasValue && !health.IsDowned && health.Hp == PlayerHealth.MaxHp &&
                health.HitDirection == Vec3.Zero && !range.RestartPending && !mission.Loading &&
                mission.Checkpoint == checkpoint && Vector3.Distance(Pilot.PlayerPosition, expected) < .5f &&
                range.Session.Shots == 0 && range.Session.Magazine == 8 && range.Session.ActiveBullets == 0 &&
                school.Walls[0].IsAlive && school.Props[0].IsAlive && deaths == 0 && losses == 0,
                "unclean restart or wrong checkpoint");
        }

        IEnumerable<Input> Breach()
        {
            Watch("wall");
            var wall = school.Walls[0];
            var crate = school.Props[0];
            var session = range.Session;
            var view = range.View.transform;
            double intact = crate.Health;
            int fired = 0;
            // The line from spawn to the original crate crosses the lower marked brick course.
            while (true)
            {
                for (int i = 0; i < 15 || !session.BenchDrawn; i++) yield return default;
                Vector3 aim = crate.transform.position - view.position;
                while (Vector3.Angle(view.forward, aim) > .1f)
                {
                    var wanted = Quaternion.LookRotation(aim).eulerAngles;
                    var actual = view.eulerAngles;
                    Pilot.AddLookOffset(new Vector2(Mathf.DeltaAngle(actual.y, wanted.y),
                        Mathf.DeltaAngle(wanted.x, actual.x)));
                    yield return default;
                    aim = crate.transform.position - view.position;
                }
                bool blocked = wall.IsAlive;
                double before = wall.Health;
                Require(crate.Health == intact && session.Shots == fired && impacts == fired &&
                    session.Magazine > 0 && Pilot.CanUseWeapon, "unexpected shot or premature crate damage");
                fired++;
                yield return new Input(fire: true);
                while (impacts < fired) yield return default;
                Require(impacts == fired && session.Shots == fired && session.Magazine == 8 - fired &&
                    session.ActiveBullets == 0 && hit.Source == "rifle" && hit.Damage > 0 &&
                    hit.Collider is UnityBulletCollider contact &&
                    contact.Collider.transform.IsChildOf((blocked ? wall : crate).transform) &&
                    losses == 0 && !hud.LatestVisibleHit.HasValue, "wrong player shot or impact");
                if (!blocked)
                {
                    Require(fired > 1 && crate.Health < intact, "clear shot failed");
                    Debug.Log(FormattableString.Invariant($"KV-COMBAT CLEAR shots={fired} crate={crate.Health} scene={scene}"));
                    yield break;
                }
                Require(wall.Health < before && crate.Health == intact, "wall failed to protect crate");
                Debug.Log(FormattableString.Invariant($"KV-COMBAT BLOCK shots={fired} wall={wall.Health} crate={crate.Health} scene={scene}"));
            }
        }

        IEnumerable<Input> Drive()
        {
            Watch("drive");
            Vector3 spawn = Pilot.PlayerPosition;
            while (Vector3.Distance(spawn, Pilot.PlayerPosition) < 3.35f) yield return new Input(Key.W);
            yield return new Input(Key.E);
            while (!Pilot.IsDriving) yield return default;
            Vector3 start = niva.transform.position;
            int samples = 0;
            while (Vector3.Distance(niva.transform.position, start) < 4)
            {
                CheckSeat();
                if (Pilot.VehicleSpeed > 1) samples++;
                yield return new Input(Key.W);
            }
            while (Pilot.VehicleSpeed > .08f)
            {
                CheckSeat();
                yield return new Input(Key.Space);
            }
            CheckSeat();
            Require(samples >= 5 && mission.Checkpoint == Mission.Door &&
                Vector3.Distance(UnityAxes.ToUnity(health.Position), range.Feet.position) > 3,
                "driver did not travel independently of the walker");
            Debug.Log(FormattableString.Invariant(
                $"KV-COMBAT SEAT metres={Vector3.Distance(start, niva.transform.position):F2} samples={samples} checkpoint={mission.Checkpoint} scene={scene}"));
        }

        void CheckSeat()
        {
            Vector3 seat = niva.transform.TransformPoint(new Vector3(-.411f, 0, -.065f));
            Require(Pilot.ActiveCar == niva && !Pilot.WalkingController.enabled &&
                !receiver.enabled && !capsule.enabled && !Pilot.CanUseWeapon &&
                health.Crouch == 0 && health.Prone == 0 &&
                Vector3.Distance(UnityAxes.ToUnity(health.Position), seat) < .04f,
                "driver position or on-foot hitbox out of sync");
        }

        // Launch just outside the receiver. The live D1Session owns all stepping and collision dispatch.
        IEnumerable<Input> Incoming(bool driving, int damage, bool panel = false)
        {
            Watch(panel ? "panel" : driving ? "window" : "foot");
            if (driving) CheckSeat();
            Vector3 from = driving ? -niva.transform.right : range.View.transform.right;
            Vector3 target = driving ? Pilot.PlayerPosition : capsule.bounds.center;
            if (panel) target = niva.transform.TransformPoint(new Vector3(-.411f, .95f, -.065f));
            double before = health.Hp;
            int previous = impacts, events = losses;
            Require(before > 0 && !health.IsDowned && deaths == 0, "damage setup");
            simulation.Fire(UnityAxes.ToCore(target + from * (driving ? 2f : 1.2f)),
                UnityAxes.ToCore(-from * 150f), 0, 0, damage, "police");
            do { yield return driving ? new Input(Key.Space) : default; } while (impacts == previous);
            Require(impacts == previous + 1 && hit.Source == "police" && hit.Damage == damage &&
                hit.Collider is UnityBulletCollider contact &&
                (driving ? contact.Collider.transform == niva.transform && ReferenceEquals(hit.Collider.Target, niva)
                    : contact.Collider == capsule && ReferenceEquals(hit.Collider.Target, receiver)),
                "wrong incoming contact");
            if (panel)
            {
                Require(losses == events && health.Hp == before && !hud.LatestVisibleHit.HasValue,
                    "solid door leaked damage");
                Debug.Log($"KV-COMBAT PANEL hp={health.Hp} scene={scene}");
                yield break;
            }
            bool lethal = damage >= before;
            float alignment = health.HitDirection.Dot(UnityAxes.ToCore(from));
            Require(losses == events + 1 && loss == Math.Min(before, damage) && health.Hp == before - loss &&
                health.IsDowned == lethal && deaths == (lethal ? 1 : 0) &&
                alignment > .999f, "wrong health, direction or death");
            if (!lethal)
            {
                var impact = hud.LatestVisibleHit;
                Require(impact.HasValue && impact.Value.Direction == health.HitDirection, "missing HUD hit");
                if (!driving)
                {
                    double yaw = UnityAxes.YawToCore(range.View.transform.eulerAngles.y);
                    Require(DamageOverlay.TryArrow(impact.Value, yaw, Screen.width, Screen.height, out var arrow)
                        && arrow.Direction.X > .99f && arrow.InnerAlpha > 0, "expected right HUD arrow");
                }
            }
            Debug.Log(FormattableString.Invariant(
                $"KV-COMBAT HIT receiver={stage} hp={health.Hp} lost={loss} deaths={deaths} dot={alignment:F4} scene={scene}"));
        }

        IEnumerable<Input> Restart(bool manual)
        {
            Watch(manual ? "manual" : "automatic");
            float down = Time.time;
            Vector3 stopped = Pilot.PlayerPosition;
            int fired = range.Session.Shots;
            bool requested = false;
            for (int i = 0; !range.RestartPending; i++)
            {
                Require(health.IsDowned && deaths == 1 && !Pilot.CanUseWeapon && !capsule.enabled &&
                    !receiver.enabled && range.Session.Shots == fired && !mission.Loading &&
                    Vector3.Distance(stopped, Pilot.PlayerPosition) < .2f, "downed controls or receiver active");
                if (i == 5) yield return new Input(Key.R);
                else if (manual && !requested && Time.time - down > DownedRestart.ManualDelay + .1)
                {
                    requested = true;
                    yield return new Input(Key.R);
                }
                else if (i >= 10 && i < 25) yield return new Input(Key.W, true);
                else yield return default;
            }
            float elapsed = Time.time - down;
            Require(mission.Loading && !range.Session.enabled && deaths == 1 &&
                (manual ? requested && elapsed < DownedRestart.ManualDelay + .3 :
                    Math.Abs(elapsed - DownedRestart.AutoDelay) < .08), "wrong restart trigger or timing");
            Debug.Log(FormattableString.Invariant(
                $"KV-COMBAT RESTART mode={stage} elapsed={elapsed:F3} checkpoint={mission.Checkpoint} scene={scene}"));
            loading = true;
            while (loading || !Pilot.CanUseWeapon) yield return default;
        }

        static void Fail(Exception error)
        {
            if (run) run.finished = true;
            Debug.LogError($"KV-COMBAT FAIL stage={run?.stage} {error}");
            Application.Quit(2);
        }

        void Unbind()
        {
            if (simulation != null) simulation.HitLanded -= OnImpact;
            if (health == null) return;
            health.Damaged -= OnDamage;
            health.Downed -= OnDeath;
        }

        void OnDestroy()
        {
            Unbind();
            route?.Dispose();
            InputSystem.onAfterUpdate -= SelectDevices;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            Time.captureFramerate = clock;
            run = null;
        }
    }
}
