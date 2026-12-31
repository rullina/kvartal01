using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Core.State;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.DemoYard;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game
{
    /// <summary>One route per courtyard. A fresh scene supplies clean damage, actors and weapons.</summary>
    [DisallowMultipleComponent]
    public sealed class CourtyardMission : MonoBehaviour
    {
        // Only an accepted same-scene reload carries progress. Cold launches require explicit Load.
        static (string path, MissionSnapshot snapshot, bool recovered, int slot)? pending;
        MissionSlots slots;
        MissionRun run;
        NivaPilot pilot;
        NivaPilotCar niva;
        D1Session session;
        BulletSimulator simulation;
        bool legacyTrace;
        D1Target plate;
        PlayerHealth health;
        Transform stop, line, eye;
        bool loading, autosaveFailed, offerContinue;
        public bool Loading => loading;
        float recoveryUntil;
        readonly Objectives objectives = new Objectives();
        string lastCaption, lastDirection;
        int lastDistance;

        public event Action EncounterReached;
        public int Checkpoint => run.Checkpoint;
        public string Objective => objectives.Caption;
        bool Available => isActiveAndEnabled && session.isActiveAndEnabled && !loading;
        bool Playing => Available && ReplayWindow.Focused && Time.timeScale > 0 && !pilot.MenuPaused &&
            !pilot.ComparisonOpen && !pilot.InCutscene && !health.IsDowned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearPending() => pending = null;

        public static CourtyardMission Install(NivaPilot pilot, Transform yard, D1Session session,
            D2Encounter encounter, PlayerHealth health, Camera view, BulletSimulator simulation)
        {
            if (!pilot || !yard || !session || !encounter || health == null || !view || simulation == null)
                throw new ArgumentException("Mission requires the active courtyard bindings.");
            if (pilot.TryGetComponent<CourtyardMission>(out var existing)) return existing;

            var stop = yard.Find("Stop");
            var line = yard.Find("FiringLine");
            var target = yard.Find("Target/Target");
            var shadow = yard.Find("Underbody shadow");
            if (!stop || !line || !target || !target.TryGetComponent<D1Target>(out var plate) ||
                !shadow || !shadow.TryGetComponent<YardContact>(out var contact) || !contact.vehicle ||
                !contact.vehicle.TryGetComponent<NivaPilotCar>(out var niva))
                throw new InvalidOperationException("Mission requires Stop, FiringLine, the practice plate and Niva.");

            var mission = pilot.gameObject.AddComponent<CourtyardMission>();
            mission.pilot = pilot;
            mission.session = session;
            mission.simulation = simulation;
            mission.legacyTrace = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") == "1" &&
                Array.IndexOf(Environment.GetCommandLineArgs(), "-kvGameReplay") < 0;
            mission.health = health;
            mission.niva = niva;
            mission.stop = stop;
            mission.line = line;
            mission.plate = plate;
            mission.eye = view.transform;
            string profile = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            // The legacy verifier must not replace the player's autosave.
            if (string.IsNullOrEmpty(profile) && !mission.legacyTrace)
            {
                profile = Application.persistentDataPath;
#if KVARTAL_ONE_MAP
                // This build has its own slot generations. Never replace the original courtyard autosave.
                profile = System.IO.Path.Combine(profile,"OneMap");
#endif
            }
            mission.slots = new MissionSlots(profile);
            var request = pending;
            pending = null;
            bool restore = request.HasValue && request.Value.path == pilot.gameObject.scene.path;
            mission.run = new MissionRun(restore ? request.Value.snapshot.Checkpoint : MissionRun.Start);
            if (restore)
            {
                CourtyardMenuActions.For(pilot).SelectedSlot = request.Value.slot;
                var data = request.Value.snapshot;
                session.RestoreMissionWeapons(data.Selected, data.Pistol, data.PistolReserve, data.Rifle,
                    data.RifleReserve, data.Arrows, data.Bolts, data.Loaded);
                health.Hp = data.Hp;
                if (request.Value.recovered) mission.recoveryUntil = Time.unscaledTime + 5f;
            }
            else mission.offerContinue = mission.slots.Latest(out _, out _);
            mission.Restore(encounter);
            mission.Refresh();
            mission.Bind();
            mission.Trace(restore ? "RESTORE" : "START");
            return mission;
        }

        void Restore(D2Encounter encounter)
        {
            if (Checkpoint == MissionRun.Start) return;
            bool atRange = Checkpoint >= MissionRun.Range;
            if (atRange)
            {
                var body = niva.GetComponent<Rigidbody>();
                body.position = stop.position + Vector3.up * .01f;
                body.rotation = stop.rotation;
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                niva.transform.SetPositionAndRotation(body.position, body.rotation);
                niva.SetDriver(false);
            }

            var walker = pilot.WalkingController;
            walker.enabled = false;
            walker.transform.position = atRange ? line.position + Vector3.up * .035f :
                niva.transform.TransformPoint(new Vector3(-1.48f, .025f, 0));
            walker.enabled = true;
            Physics.SyncTransforms();
            if (atRange)
            {
                encounter.AfterExit();
                run.Observe(false, true, 0, simulation.FiredCount);
            }
        }

        void OnEnable()
        {
            if (run != null) Bind();
        }

        void Bind()
        {
            pilot.ViewReady += AfterView;
            pilot.Exited += AfterExit;
            simulation.ProjectileHit += AfterHit;
        }

        void OnDisable()
        {
            if (pilot)
            {
                pilot.ViewReady -= AfterView;
                pilot.Exited -= AfterExit;
            }
            if (simulation != null) simulation.ProjectileHit -= AfterHit;
        }

        // NivaPilot moves at Update(-10). Sample before its LateUpdate dispatches weapon input.
        internal void Update()
        {
            if (!Playing || Checkpoint == MissionRun.Complete) return;
            int before = Checkpoint;
            bool atLine = run.AtLine;
            run.Observe(pilot.IsDriving && pilot.ActiveCar == niva, !pilot.IsDriving,
                Vector3.Distance(pilot.PlayerPosition, line.position), simulation.FiredCount);
            if (Checkpoint != before) Autosave();
            if (Checkpoint != before || run.AtLine != atLine) Trace("ADVANCE");
        }

        void AfterView(bool ready)
        {
            if (Playing && (Checkpoint != MissionRun.Complete || recoveryUntil > 0)) Refresh();
        }

        void AfterExit()
        {
            if (!Playing || !run.Exit(StopDistance())) return;
            Autosave();
            Refresh();
            Trace("PARKED");
            EncounterReached?.Invoke();
        }

        void AfterHit(long projectileId, BulletHitInfo hit)
        {
            if (!Playing || Checkpoint != MissionRun.Range || !run.AtLine || hit == null) return;
            if (!run.Hit(!pilot.IsDriving, projectileId,
                ReferenceEquals(hit.Collider?.Target, plate), hit.Source, hit.Damage)) return;
            Autosave();
            Refresh();
            Trace("COMPLETE");
        }

        float StopDistance()
        {
            Vector3 delta = niva.transform.position - stop.position;
            if (Mathf.Abs(delta.y) > 1f) return float.PositiveInfinity;
            delta.y = 0;
            return delta.magnitude;
        }

        void Refresh()
        {
            if (recoveryUntil > Time.unscaledTime)
            {
                if (autosaveFailed) Show("Autosave failed", "Use a manual save");
                else Show("Backup recovered", "Previous checkpoint loaded");
                return;
            }
            recoveryUntil = 0;
            if (Checkpoint == MissionRun.Complete)
                Show("3/3  Range complete", "Restart to play again");
            else if (pilot.IsDriving && (!run.DrivingNiva || Checkpoint == MissionRun.Range))
                Show(Checkpoint == MissionRun.Range ? "3/3  Return to the range" : "1/3  Find the Niva", "Stop and press E to exit");
            else if (Checkpoint == MissionRun.Range)
            {
                if (run.AtLine) Guide("3/3  Shoot the plate [1 or 2]", plate.transform.position);
                else Guide("3/3  Walk to the firing line", line.position);
            }
            else if (!pilot.IsDriving)
            {
                string start = offerContinue ? "1/3  Niva [E]   Continue [Esc]" : "1/3  Enter the Niva [E]";
                Guide(Checkpoint == MissionRun.Start ? start : "2/3  Re-enter the Niva [E]", niva.DriverDoor);
            }
            else if (StopDistance() <= MissionRun.StopRadius)
                Show("2/3  Park at the range", niva.Speed > .15f ? "Hold Space to brake" : "Press E to exit");
            else
                Guide("2/3  Drive to the range", stop.position);
        }

        void Guide(string caption, Vector3 target)
        {
            Vector3 delta = target - pilot.PlayerPosition;
            delta.y = 0;
            int distance = Mathf.CeilToInt(delta.magnitude);
            float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(eye.forward, Vector3.up), delta, Vector3.up);
            string direction = Mathf.Abs(angle) < 12 ? "Ahead" : Mathf.Abs(angle) > 150 ? "Behind" :
                angle > 0 ? "Right" : "Left";
            Show(caption, direction, distance);
        }

        void Show(string caption, string direction, int distance = -1)
        {
            if (caption == lastCaption && direction == lastDirection && distance == lastDistance) return;
            lastCaption = caption;
            lastDirection = direction;
            lastDistance = distance;
            direction = OneMapText.Ui(direction);
            caption = OneMapText.Ui(caption);
            var units = pilot && pilot.District ? "м" : "m";
            string detail = distance < 0 ? direction : $"{direction}  {distance} {units}";
            objectives.Set(new Goal(caption + "\n" + detail));
        }

        MissionSnapshot Capture()
        {
            var w = session.CaptureMissionWeapons();
            return new MissionSnapshot(Checkpoint, w.selected, w.pistol, w.pistolReserve, w.rifle,
                w.rifleReserve, w.arrows, w.bolts, w.loaded, health.Hp);
        }

        // Only a live transition writes. Loading, death, restart and quitting keep all generations.
        void Autosave()
        {
            if (!slots.Enabled) return;
            bool probe = ReplayWindow.Virtual;
            var phases = probe ? new MissionStore.SaveProbe() : null;
            double before = probe ? Time.realtimeSinceStartupAsDouble : 0;
            var snapshot = Capture();
            double captured = probe ? Time.realtimeSinceStartupAsDouble : 0;
            autosaveFailed = !slots.Autosave(snapshot, phases);
            if (probe)
            {
                double saved = Time.realtimeSinceStartupAsDouble;
                Debug.Log(FormattableString.Invariant(
                    $"KV-CHECKPOINT PERF index={Checkpoint} frame={Time.frameCount} capture_ms={(captured - before) * 1000:F3} save_ms={(saved - captured) * 1000:F3}"));
                if (!autosaveFailed)
                    Debug.Log(FormattableString.Invariant(
                        $"KV-SAVE-PHASES index={Checkpoint} frame={Time.frameCount} prepare_ms={phases.Prepare:F3} encode_ms={phases.Encode:F3} hash_ms={phases.Hash:F3} write_ms={phases.Write:F3} flush_close_ms={phases.Flush:F3} verify_ms={phases.Verify:F3} publish_ms={phases.Publish:F3} cleanup_ms={phases.Cleanup:F3}"));
            }
            if (autosaveFailed)
            {
                recoveryUntil = Time.unscaledTime + 5f;
                Debug.LogWarning("KV-CHECKPOINT autosave failed");
            }
            else
            {
                recoveryUntil = 0;
                Debug.Log($"KV-CHECKPOINT autosave checkpoint={Checkpoint}");
            }
        }

        // The existing replay verifies the explicit save independently of autosave.
        public bool Save() => SaveSlot(MissionSlots.FirstManual);
        public bool CanLoad() => CanLoadSlot(MissionSlots.FirstManual);
        public bool Load() => LoadSlot(MissionSlots.FirstManual);

        public bool SaveSlot(int index)
        {
            if (!Available || !slots.Enabled || pilot.InCutscene || health.IsDowned ||
                index < MissionSlots.FirstManual || index > MissionSlots.LastManual ||
                !slots.SaveManual(index, Capture())) return false;
            Trace("SAVE");
            return true;
        }

        public string SlotLabel(int index) => slots.Label(index);
        public bool CanLoadSlot(int index) => Available && slots.Read(index, out _, out _);
        public bool LoadSlot(int index) => Available &&
            slots.Read(index, out var snapshot, out bool recovered) && Reload(snapshot, recovered, index);
        public bool CanContinue() => Available && slots.Latest(out _, out _);
        public bool Continue() => Available &&
            slots.Latest(out var snapshot, out bool recovered, out int index) && Reload(snapshot, recovered, index);

        // A second request must suppress the caller's fallback while the first load owns the scene.
        public bool Restart()
        {
            if (loading) return true;
            if (!Available) return false;
            // Legacy F1/M4 B needs the range's pristine spawn and generation marker.
            // S19, the pause menu and death still use the current mission checkpoint.
            if (legacyTrace && !pilot.MenuPaused && !health.IsDowned) return false;
            return Reload(new MissionSnapshot(run.RestartPoint), false, CourtyardMenuActions.For(pilot).SelectedSlot);
        }

        bool Reload(MissionSnapshot snapshot, bool recovered, int slot)
        {
            Scene scene = gameObject.scene;
            if (!snapshot.Valid || !scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path) || pending.HasValue)
                return false;
            bool accepted = false;
            loading = true;
            pending = (scene.path, snapshot, recovered, slot);
            try
            {
#if UNITY_EDITOR
                var operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
                if (scene.buildIndex < 0 || !Application.CanStreamedLevelBeLoaded(scene.buildIndex)) return false;
                var operation = SceneManager.LoadSceneAsync(scene.buildIndex, LoadSceneMode.Single);
#endif
                accepted = operation != null;
            }
            catch (Exception error) { Debug.LogWarning("KV-MISSION reload failed " + error.Message); }
            finally
            {
                if (!accepted)
                {
                    pending = null;
                    loading = false;
                }
            }
            if (accepted) Debug.Log($"KV-MISSION RELOAD checkpoint={snapshot.Checkpoint} backup={recovered}");
            return accepted;
        }

        void Trace(string action) => Debug.Log(
            $"KV-MISSION {action} scene={gameObject.scene.handle} checkpoint={Checkpoint} line={run.AtLine}");
    }
}
