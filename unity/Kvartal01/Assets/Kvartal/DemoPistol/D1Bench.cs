using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Kvartal.DemoPistol
{
    // Standalone neutral range. Not attached to the shared courtyard.
    public sealed class D1Bench : MonoBehaviour
    {
        public Camera rangeCamera;
        public Transform observer;
        public D1Session session;
        public D1Target target;
        public GameObject blocker;
        public GameObject closeWall;
        public bool runAcceptance;
        public bool cameraKick = true;
        public bool captureEvidence;

        InputSettings previousSettings, probeSettings;
        bool wasRunningInBackground;
        bool framesPassed = true;
        int capturedFrames, sequencesInProgress;
        string evidenceDirectory;
        Mouse probeMouse;
        Keyboard probeKeyboard;
        Vector2 kick;
        int receivedKickFrame = -1;
        int visibleKickFrame = -1;
        bool canUse = true;
        bool miss;
        bool resetAfterShot;
        int resetThreshold;
        int flightBeforeReset = -1;
        public static string LastEvidenceDirectory { get; private set; }
        public static int AcceptanceResult { get; private set; }

        float deadline;
        float? nextOwnerFov;
        bool standaloneCheck;

        void Start()
        {
            AcceptanceResult = 0;
            LastEvidenceDirectory = null;
            standaloneCheck = !Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-d1Check") >= 0;
            runAcceptance |= standaloneCheck;
            captureEvidence |= standaloneCheck && Array.IndexOf(Environment.GetCommandLineArgs(), "-d1Capture") >= 0;
            deadline = Time.realtimeSinceStartup + 90f;
            session.Bind(rangeCamera, observer, 1 << target.gameObject.layer);
            session.DiagnosticTrace = runAcceptance;
            session.CameraKick += OnKick;
            if (runAcceptance)
            {
                // Batch EditMode has no focused Game View. Use temporary settings and
                // exactly one input update in the acceptance fixture, never in the game.
                previousSettings = InputSystem.settings;
                probeSettings = Instantiate(previousSettings);
                probeSettings.hideFlags = HideFlags.HideAndDontSave;
                probeSettings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
                probeSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
                probeSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
                InputSystem.settings = probeSettings;
                wasRunningInBackground = Application.runInBackground;
                Application.runInBackground = true;
                probeMouse = InputSystem.AddDevice<Mouse>();
                probeKeyboard = InputSystem.AddDevice<Keyboard>();
                session.SelectFixtureDevices(probeMouse, probeKeyboard);
                evidenceDirectory = Application.isBatchMode
                    ? Path.Combine(Application.temporaryCachePath, "D1Evidence-" + Guid.NewGuid().ToString("N"))
                    : Path.GetFullPath(Path.Combine(Application.dataPath, Application.isEditor ? "../BenchOut/D1Evidence" : "../D1Evidence"));
                if (!Application.isBatchMode) evidenceDirectory = Path.Combine(evidenceDirectory, Guid.NewGuid().ToString("N"));
                LastEvidenceDirectory = evidenceDirectory;
                Debug.Log("KV-D1 LOCAL EVIDENCE " + evidenceDirectory);
                StartCoroutine(Run());
            }
        }

        void OnKick(Vector2 value)
        {
            if (!cameraKick) return;
            kick += value;
            receivedKickFrame = Time.frameCount;
        }

        void Update()
        {
            if (runAcceptance && probeSettings != null) InputSystem.Update();
        }

        void LateUpdate()
        {
            if (standaloneCheck && (AcceptanceResult != 0 || Time.realtimeSinceStartup > deadline))
            {
                if (AcceptanceResult != 1) Debug.LogError("KV-D1 player acceptance failed/timed out");
                ReleaseFixture();
                Application.Quit(AcceptanceResult == 1 ? 0 : 1);
                return;
            }
            if (runAcceptance && AcceptanceResult != 0) return;
            var k = Keyboard.current;
            if (!runAcceptance && k != null)
            {
                if (k.aKey.wasPressedThisFrame) miss = true;
                if (k.dKey.wasPressedThisFrame) miss = false;
                if (k.tabKey.wasPressedThisFrame) canUse = !canUse;
                if (k.f5Key.wasPressedThisFrame) ResetRange();
            }
            rangeCamera.transform.localRotation = Quaternion.Euler(kick.x, (miss ? -36f : 0f) + kick.y, 0f);
            if (receivedKickFrame >= 0 && Time.frameCount > receivedKickFrame &&
                Vector2.SqrMagnitude(kick) > 0.00001f)
                visibleKickFrame = Time.frameCount;
            kick = Vector2.Lerp(kick, Vector2.zero, 1f - Mathf.Exp(-8f * Time.deltaTime));
            if (nextOwnerFov.HasValue)
            {
                rangeCamera.fieldOfView = nextOwnerFov.Value;
                nextOwnerFov = null;
            }
            int priorShots = session.Shots;
            session.TickAfterView(canUse);
            if (runAcceptance && priorShots == 1 && session.Shots == 2) Capture("02b-discharge");
            if (resetAfterShot && session.Shots == resetThreshold)
            {
                resetAfterShot = false;
                flightBeforeReset = session.ActiveBullets;
                ResetRange();
            }
        }

        void OnDisable()
        {
            if (probeSettings == null) return;
            if (AcceptanceResult == 0) AcceptanceResult = -1;
            ReleaseFixture();
        }

        void OnDestroy()
        {
            if (session != null) session.CameraKick -= OnKick;
            ReleaseFixture();
        }

        void ReleaseFixture(bool abort = true)
        {
            if (abort) StopAllCoroutines();
            if (session != null) session.SelectFixtureDevices(null, null);
            if (probeMouse != null && probeMouse.added) InputSystem.RemoveDevice(probeMouse);
            if (probeKeyboard != null && probeKeyboard.added) InputSystem.RemoveDevice(probeKeyboard);
            if (probeSettings == null) return;
            if (InputSystem.settings == probeSettings) InputSystem.settings = previousSettings;
            Application.runInBackground = wasRunningInBackground;
            Destroy(probeSettings);
            probeSettings = null;
        }

        void ResetRange()
        {
            session.ResetSession();
            target.ClearMarks();
            blocker.SetActive(false);
            closeWall.SetActive(false);
            kick = Vector2.zero;
            canUse = true;
            miss = false;
        }

        void Check(string label, bool pass)
        {
            string snapshot = $"mag={session.Magazine} reserve={session.Reserve} shots={session.Shots} target={target.Hits} hp={target.Health} events={session.HitLandedCount} inFlight={session.ActiveBullets}";
            if (!pass)
            {
                AcceptanceResult = -1;
                ReleaseFixture();
                throw new InvalidOperationException($"KV-D1 FAIL {label} {snapshot}");
            }
            Debug.Log($"KV-D1 OK {label} {snapshot}");
        }

        void MouseState(MouseButton? button = null)
        {
            var state = new MouseState();
            if (button.HasValue) state = state.WithButton(button.Value);
            InputSystem.QueueStateEvent(probeMouse, state);
        }

        void KeyboardState(params Key[] keys) => InputSystem.QueueStateEvent(probeKeyboard, new KeyboardState(keys));

        IEnumerator Tap()
        {
            MouseState(MouseButton.Left);
            yield return null;
            yield return null;
            MouseState();
            yield return new WaitForSeconds(0.65f);
        }

        bool HasViewArt()
        {
            var view = session.GetComponent<D1View>();
            return view != null && view.HasVisibleArt;
        }

        void Capture(string name, bool measureParts = true)
        {
            if (!captureEvidence && !Application.isBatchMode) return;
            try
            {
                Directory.CreateDirectory(evidenceDirectory);
                var view = session.GetComponent<D1View>();
                var result = D1FrameProbe.Capture(rangeCamera, view, Path.Combine(evidenceDirectory, name), measureParts);
                if (measureParts)
                    framesPassed &= result.ControlPixels == 0 && result.HandsPixels > 0 && result.PistolPixels > 0;
                if (name == "02b-discharge") framesPassed &= view.FlashVisible && view.FleckVisible && view.SlideTravel > 0f;
                if (name == "04-reload") framesPassed &= view.MagazineTravel > 0f;
                capturedFrames++;
                // Log only scalar evidence; the actual PNG stays on this computer.
                Debug.Log($"KV-D1 FRAME {name} {result.Width}x{result.Height} hands={result.HandsPixels} pistol={result.PistolPixels} control={result.ControlPixels} pipeline={result.Pipeline} via={result.RequestType} shot={session.Shots} flash={view.FlashVisible} fleck={view.FleckVisible} slide={view.SlideTravel:F5} magazine={view.MagazineTravel:F5} sha256={result.Sha256}");
            }
            catch (Exception ex)
            {
                framesPassed = false;
                Debug.LogWarning("KV-D1 frame unavailable " + name + ": " + ex.Message);
            }
        }

        IEnumerator CaptureSequence(string prefix)
        {
            sequencesInProgress++;
            float start = Time.realtimeSinceStartup;
            var manifest = new System.Text.StringBuilder("file,time_seconds\n");
            var concat = new System.Text.StringBuilder("ffconcat version 1.0\n");
            float last = start;
            for (int i = 0; i < 16; i++)
            {
                string name = $"{prefix}-{i:000}";
                if (i > 0) concat.Append("duration " + (Time.realtimeSinceStartup - last).ToString("F4", System.Globalization.CultureInfo.InvariantCulture) + "\n");
                last = Time.realtimeSinceStartup;
                concat.Append("file " + name + ".png\n");
                manifest.Append(name + ".png," + (Time.realtimeSinceStartup - start).ToString("F4", System.Globalization.CultureInfo.InvariantCulture) + "\n");
                Capture(name, false);
                yield return new WaitForSecondsRealtime(.08f);
            }
            concat.Append("duration 0.0800\nfile " + prefix + "-015.png\n");
            if (Directory.Exists(evidenceDirectory)) {
                File.WriteAllText(Path.Combine(evidenceDirectory, prefix + ".csv"), manifest.ToString());
                File.WriteAllText(Path.Combine(evidenceDirectory, prefix + ".ffconcat"), concat.ToString());
            }
            sequencesInProgress--;
        }

        IEnumerator Run()
        {
            cameraKick = true; // Exercise camera kick on the deliberate miss before the deterministic hit.
            MouseState();
            KeyboardState();
            yield return new WaitForSeconds(0.65f);
            Check("initial", session.Magazine == 8 && session.Reserve == 40 && D1Target.MaxHealth == 100 && target.Health == D1Target.MaxHealth);
            Check("view art renders", HasViewArt());
            Capture("01-hands");
            float normalFov = rangeCamera.fieldOfView;
            MouseState(MouseButton.Right);
            yield return new WaitForSeconds(0.65f);
            Debug.Log($"KV-D1 ADS inputRight={probeMouse.rightButton.isPressed} gameAim={session.IsAiming} fov={rangeCamera.fieldOfView} baseline={normalFov}");
            Check("aim reduces FOV", session.IsAiming && rangeCamera.fieldOfView < normalFov - 0.1f);
            Capture("02-aim");
            canUse = false;
            yield return new WaitForSeconds(0.25f);
            Check("blocked mode restores FOV and hides model", !session.IsAiming && !HasViewArt() && Mathf.Abs(rangeCamera.fieldOfView - normalFov) < 0.1f);
            canUse = true;
            yield return new WaitForSeconds(0.25f);
            Check("held aim across mode switch", Mathf.Abs(rangeCamera.fieldOfView - normalFov) < 0.1f);
            MouseState();
            yield return null;
            yield return null;

            miss = true;
            yield return null;
            yield return Tap();
            Check("miss", target.Hits == 0 && target.Health == D1Target.MaxHealth && session.Shots == 1 && session.Magazine == 7);
            Check("camera kick survives next frame", receivedKickFrame >= 0 && visibleKickFrame > receivedKickFrame);
            cameraKick = false;
            kick = Vector2.zero;

            miss = false;
            yield return null;
            int segmentsBefore = session.SegmentCount;
            int contactsBeforeHit = session.HitLandedCount;
            if (captureEvidence || Application.isBatchMode) StartCoroutine(CaptureSequence("shot"));
            yield return Tap();
            int hpAfterHit = D1Target.MaxHealth - D1Loop.TargetDamage;
            Check("one hit via collider through excluded observer collider", target.Hits == 1 &&
                  session.HitLandedCount == contactsBeforeHit + 1 && session.Magazine == 6 && hpAfterHit == 75 && target.Health == hpAfterHit);
            Check("shot crossed multiple physics segments", session.SegmentCount - segmentsBefore > 1);
            Debug.Log("KV-D1 CONTACT PASS: miss=0; target=1; segmented; own collider excluded");
            Capture("03-hit");

            for (int step = 0; step < 3; step++) yield return new WaitForFixedUpdate();
            Check("health stable after hit", target.Health == hpAfterHit && target.Hits == 1 &&
                  session.HitLandedCount == contactsBeforeHit + 1);

            int visualMag = session.Magazine, visualReserve = session.Reserve, visualShots = session.Shots;
            int visualHits = target.Hits, visualContacts = session.HitLandedCount;
            session.QueueFixtureVisualToken();
            float visualLimit = Time.realtimeSinceStartup + 2f;
            while (target.Hits == visualHits && Time.realtimeSinceStartup < visualLimit) yield return null;
            for (int step = 0; step < 3; step++) yield return new WaitForFixedUpdate();
            Check("visual contact leaves health unchanged", target.Hits == visualHits + 1 && target.Health == hpAfterHit &&
                  session.HitLandedCount == visualContacts + 1 && session.Magazine == visualMag &&
                  session.Reserve == visualReserve && session.Shots == visualShots);
            Debug.Log($"KV-D1 HEALTH PASS initial={D1Target.MaxHealth} afterHit={hpAfterHit} afterVisual={target.Health}");
            int targetHitsAfterVisual = target.Hits;

            var audioProbe = GetComponent<D1BenchAudio>();
            int received = audioProbe.Impacts;
            int priorContacts = session.HitLandedCount;
            var otherHandler = blocker.AddComponent<D1OtherTargetProbe>();
            blocker.SetActive(true);
            yield return new WaitForFixedUpdate();
            yield return Tap();
            Check("nearest obstruction", target.Hits == targetHitsAfterVisual && target.Health == hpAfterHit && session.Shots == 3 && session.Magazine == 5 && session.HitLandedCount == priorContacts + 1);
            Check("unrelated target callback is suppressed", otherHandler.Calls == 0);
            if (ReferenceEquals(Kvartal.Contracts.Services.Sfx, audioProbe))
                Check("one wood sound", audioProbe.Impacts == received + 1 && audioProbe.LastSurface == "wood");
            blocker.SetActive(false);

            priorContacts = session.HitLandedCount;
            closeWall.SetActive(true);
            yield return new WaitForFixedUpdate();
            yield return Tap();
            Check("close wall", target.Hits == targetHitsAfterVisual && target.Health == hpAfterHit && session.HitLandedCount == priorContacts + 1);
            closeWall.SetActive(false);

            canUse = false;
            MouseState(MouseButton.Left);
            KeyboardState(Key.R);
            yield return new WaitForSeconds(0.25f);
            int before = session.Magazine;
            canUse = true;
            yield return new WaitForSeconds(0.25f);
            Check("held inputs across mode switch", session.Magazine == before && !session.IsReloading);
            MouseState();
            KeyboardState();
            yield return null;
            yield return null;

            miss = true;
            yield return null;
            for (int i = 0; i < before; ++i) yield return Tap();
            Check("empty", session.Magazine == 0 && target.Hits == targetHitsAfterVisual && target.Health == hpAfterHit);
            int shots = session.Shots;
            yield return Tap();
            Check("empty does not fire", session.Magazine == 0 && session.Shots == shots);

            if (captureEvidence || Application.isBatchMode) StartCoroutine(CaptureSequence("reload"));
            KeyboardState(Key.R);
            yield return null;
            yield return null;
            Check("starts reload via R", session.IsReloading);
            yield return new WaitForSeconds(0.35f);
            Capture("04-reload");
            KeyboardState();
            yield return new WaitForSeconds(2.5f);
            Check("reload completes", !session.IsReloading && session.Magazine == 8 && session.Reserve == 32);

            // Queue a projectile and reset before its next physics step.
            resetThreshold = session.Shots + 1;
            resetAfterShot = true;
            MouseState(MouseButton.Left);
            for (int i = 0; i < 10 && resetAfterShot; i++) yield return null;
            MouseState();
            Check("active projectile before reset", !resetAfterShot && flightBeforeReset > 0);
            Check("full reset", session.Magazine == 8 && session.Reserve == 40 && session.Shots == 0 &&
                  session.ActiveBullets == 0 && target.Hits == 0 && target.Health == D1Target.MaxHealth);
            if (ReferenceEquals(Kvartal.Contracts.Services.Sfx, audioProbe))
                Check("one cue per discharge/reload", audioProbe.Shots == shots + 1 && audioProbe.Reloads == 1);
            // The camera owner runs before the adapter. A transition may already set a
            // different view FOV before passing false; D1 must not overwrite it.
            MouseState(MouseButton.Right);
            yield return new WaitForSeconds(.65f);
            Check("transition starts with ADS", rangeCamera.fieldOfView < normalFov - .1f);
            canUse = false;
            nextOwnerFov = normalFov + 15f;
            yield return null;
            yield return null;
            Check("transition preserves owner FOV", Mathf.Abs(rangeCamera.fieldOfView - (normalFov + 15f)) < .1f && !HasViewArt());
            MouseState();

            if (captureEvidence || Application.isBatchMode)
            {
                float evidenceLimit = Time.realtimeSinceStartup + 15f;
                while (sequencesInProgress > 0 && Time.realtimeSinceStartup < evidenceLimit) yield return null;
                Check("frame evidence", framesPassed && capturedFrames >= 37 && sequencesInProgress == 0);
            }
            AcceptanceResult = 1;
            ReleaseFixture(abort: false);
            Debug.Log("KV-D1 PASS");
        }
    }
}
