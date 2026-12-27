using System;
using Kvartal.Actors.Civilian;
using Kvartal.Contracts;
#if !KVARTAL_GAME
using Kvartal.I13;
#endif
using Kvartal.Core.Ballistics;
using Kvartal.DemoAudio;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.SceneManagement;
using Rig = Kvartal.FpsViewmodelLab.FpsViewmodelLab;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    // Synchronize the player receiver before the session advances the shared simulation.
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(D1Session), typeof(D1View))]
    public sealed class CourtyardRange : MonoBehaviour
    {
        [SerializeField] NivaPilot pilot;
        [SerializeField] Transform yard;
        [SerializeField] Transform feet;
        [SerializeField] Camera view;
        [SerializeField] CapsuleCollider playerHitbox;
        [SerializeField] D2HealthReceiver receiver;
        [SerializeField] D1Target target;
        [SerializeField] CivilianVisual civilianPrefab;
        [SerializeField] Material yarikMaterial;
        [SerializeField] GameObject yarikPistolArt;
        [SerializeField] Rig weaponPrefab;
        CourtyardWeapons weapons;

        public void ConfigureWeapons(Rig prefab) => weaponPrefab = prefab;

        public NivaPilot Pilot => pilot;
        public bool InTavda => pilot && pilot.InTavda;
        public Transform Yard => yard;
        public Transform Feet => feet;
        public Camera View => view;
        public D1Session Session => session;
        public D2Encounter Encounter => encounter;
        public BulletSimulator Simulation { get; private set; }
        public bool Ready => isActiveAndEnabled && session && Simulation != null;

        readonly PlayerHealth health = new PlayerHealth();
        D1Session session;
#if !KVARTAL_GAME
        DuoSession duo;
#endif
        GUIStyle ammo;
        D1View weaponView;
        D2Encounter encounter;
        CombatAudio audio;
        SchoolParticipants participants;
        Rigidbody roomBox;
        CourtyardBoxPush boxPush;
        string traceRun;
        readonly RunRestart restart = new RunRestart();
        bool resetting => restart.Pending;
        bool trace;
        CombatHud combatHud;
        static bool rejoinFight;

        public PlayerHealth Health => health;
        public Func<bool> ContinueFromCheckpoint { get; set; }
        float nextTrace;
        static int generation;

        public void Configure(NivaPilot driver, Transform range, Transform playerFeet, Camera camera,
            CapsuleCollider hitbox, D2HealthReceiver healthReceiver, D1Target practiceTarget,
            CivilianVisual civilian)
        {
            pilot = driver;
            yard = range;
            feet = playerFeet;
            view = camera;
            playerHitbox = hitbox;
            receiver = healthReceiver;
            target = practiceTarget;
            civilianPrefab = civilian;
        }

        /// <summary>Material template for Yarik's body and the view art holding the Makarov model.</summary>
        public void ConfigureYarik(Material material, GameObject viewArt)
        {
            yarikMaterial = material;
            yarikPistolArt = viewArt;
        }

        void Start()
        {
            // CourtyardNivaAudio attaches the existing five-source rig on sceneLoaded, before Start.
            var rig = pilot.GetComponent<DemoAudioRig>();
            if (!rig) throw new InvalidOperationException("CourtyardNiva is missing its DemoAudioRig.");
            audio = CombatAudio.Install(rig);
            audio.BindSwat<SwatSound>(sound => sound.Cue.ToString(), sound => sound.Position);

            weaponView = GetComponent<D1View>();
#if !KVARTAL_GAME
            bool useDuo = DuoSession.Requested;
#else
            const bool useDuo = false;
#endif
            if (!useDuo) weapons = new CourtyardWeapons(weaponPrefab, view);
            var simulation = Simulation = BindBallistics();
            if (pilot.InTavda)
            {
                // Keep the player's inventory and sight. Courtyard actors use yard-local anchors.
                rejoinFight = false;
                pilot.ViewReady += AfterView;
                session.CameraKick += ApplyRecoil;
                return;
            }
            encounter = D2Encounter.Install(yard, view.transform, simulation, health);
            encounter.Officer.AlertOnSight = false;
            trace = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") == "1";
            traceRun = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_RUN") ?? "-";
            Transform school = yard.Find("School");
            if (school) participants = SchoolParticipants.Install(school, feet, civilianPrefab);
            if (participants) participants.Listen(simulation);
            roomBox = school ? school.Find("Movable crate")?.GetComponent<Rigidbody>() : null;
            if (roomBox)
            {
                boxPush = feet.gameObject.AddComponent<CourtyardBoxPush>();
                boxPush.Box = roomBox;
            }
#if !KVARTAL_GAME
            if (useDuo)
            {
                encounter.Officer.gameObject.SetActive(false);
                duo = gameObject.AddComponent<DuoSession>();
                duo.Install(yard.parent, view, session, pilot);
            }
            else
#endif
            {
                pilot.Exited += encounter.AfterExit;
                if (yarikMaterial)
                    YarikCompanion.Install(yard, yarikMaterial, yarikPistolArt, feet, pilot, encounter.Officer, simulation);
            }
            pilot.ViewReady += AfterView;
            session.CameraKick += ApplyRecoil;
            if (!useDuo)
            {
                combatHud = gameObject.AddComponent<CombatHud>();
                combatHud.Bind(health, pilot, view, RestartAfterDeath,
                    () => pilot.InCutscene, CourtyardHudLayout.Scale);
                health.Downed += OnDowned;
                if (rejoinFight) encounter.AfterExit();
            }
            rejoinFight = false;
        }

        void OnDowned()
        {
            pilot.SetDowned(true);
            // Cancel a pending strike before another physics step in this frame.
            session.TickAfterView(false, pilot.BaseFieldOfView);
            playerHitbox.enabled = false;
        }

        internal bool RestartAfterDeath() => health.IsDowned && ResetRun();

        BulletSimulator BindBallistics()
        {
            session = GetComponent<D1Session>();
            receiver.Health = health;
            FixedUpdate();
            return session.BindGameplay(view, feet, D2Encounter.BulletMask, health, weapons,
                ignoredCollider: pilot.WalkingController);
        }

        void FixedUpdate()
        {
            var position = UnityAxes.ToCore(feet.position);
            bool moved = position != health.Position;
            health.Position = position;
            (health.Crouch, health.Prone) = pilot.WalkingStance;

            if (pilot.IsDriving || health.IsDowned || resetting)
            {
                playerHitbox.enabled = false;
                return;
            }

            var controller = pilot.WalkingController;
            bool resized = playerHitbox.center != controller.center || playerHitbox.height != controller.height ||
                playerHitbox.radius != controller.radius;
            if (resized)
            {
                playerHitbox.center = controller.center;
                playerHitbox.height = controller.height;
                playerHitbox.radius = controller.radius;
            }

            bool reenabled = !playerHitbox.enabled;
            if (reenabled) playerHitbox.enabled = true;
            // The next physics query is the session raycast, before Unity simulates the step.
            if (moved || resized || reenabled) Physics.SyncTransforms();
        }

        void AfterView(bool ready)
        {
            if (resetting) return;
            if (!health.IsDowned && Application.isFocused && Time.timeScale > 0f &&
                !pilot.MenuPaused && !pilot.ComparisonOpen && !pilot.InCutscene && ResetPressed())
            {
                ResetRun();
                return;
            }
#if !KVARTAL_GAME
            if (duo) duo.AfterView(ready && !health.IsDowned);
            else
#endif
                session.TickAfterView(ready && !health.IsDowned, pilot.BaseFieldOfView);
            if (trace && Time.unscaledTime >= nextTrace) WriteTrace();
        }

        void ApplyRecoil(Vector2 kick) => pilot.AddLookOffset(new Vector2(kick.y, -kick.x));

        static bool ResetPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.bKey.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.B);
#endif
        }

        bool ResetRun() => TryReload(ContinueFromCheckpoint, ReloadRun);

        // Menu Load must never turn a rejected save into a fresh run.
        public bool RequestMenuReload(Func<bool> load) => TryReload(null, load);

        bool TryReload(Func<bool> checkpoint, Func<bool> load)
        {
            if (resetting) return false;
            try
            {
                if (!restart.Request(checkpoint, load))
                {
                    Debug.LogWarning("KV-RANGE reload rejected. Retry or resume.");
                    return false;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("KV-RANGE reload failed. " + error.Message);
                return false;
            }

            // The new scene owns fresh state. Freeze the old one only after acceptance.
            pilot.SetDowned(true);
            playerHitbox.enabled = false;
            session.enabled = false;
#if !KVARTAL_GAME
            if (duo) duo.enabled = false;
#endif
            if (audio && ReferenceEquals(Services.Sfx, audio)) audio.ResetScene();
            generation++;
            Debug.Log($"KV-RANGE RESET run={traceRun} scene={gameObject.scene.handle} gen={generation}");
            return true;
        }

        bool ReloadRun()
        {
            var scene = gameObject.scene;
            if (pilot.InTavda) return TavdaWorld.Restart(scene);
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path)) return false;
            bool rejoin = health.IsDowned && encounter.Officer.gameObject.activeSelf;
#if UNITY_EDITOR
            var operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            if (scene.buildIndex < 0 || !Application.CanStreamedLevelBeLoaded(scene.buildIndex)) return false;
            var operation = SceneManager.LoadSceneAsync(scene.buildIndex, LoadSceneMode.Single);
#endif
            if (operation == null) return false;
            rejoinFight = rejoin;
            return true;
        }

        void OnDisable()
        {
            ContinueFromCheckpoint = null;
            health.Downed -= OnDowned;
            if (combatHud) combatHud.Unbind();
#if !KVARTAL_GAME
            if (duo) duo.enabled = false;
#endif
            if (pilot)
            {
                pilot.ViewReady -= AfterView;
                if (encounter) pilot.Exited -= encounter.AfterExit;
            }
            if (session) session.CameraKick -= ApplyRecoil;
            if (audio) audio.Uninstall();
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !session ||
                !pilot.CanUseWeapon || health.IsDowned || resetting) return;
            // The default hand pose is off-axis, so the reticle shows the shot direction.
            GUI.DrawTexture(new Rect(Screen.width / 2f - 1.5f, Screen.height / 2f - 1.5f, 3f, 3f),
                Texture2D.whiteTexture);
            if (ammo == null)
            {
                ammo = new GUIStyle(GUI.skin.label);
#if !KVARTAL_GAME
                if (duo) ammo.font = Resources.Load<Font>("KvartalPauseFont");
#endif
            }
            if (weapons == null)
            {
                DrawAmmo(new Rect(Screen.width - 94f, Screen.height - 42f, 86f, 30f),
                    $"{session.Magazine} / {session.Reserve}");
                return;
            }
            string rounds = session.Selected == WeaponSlot.Knife ? "" :
                session.IsReloading ? "   Reloading" : $"   {session.Magazine} / {session.Reserve}   R reload";
            DrawAmmo(new Rect(Screen.width - 270f, Screen.height - 60f, 260f, 50f),
                $"{session.Selected}{rounds}\n1 M1911    2 AKX200    3 Knife");
        }

        void DrawAmmo(Rect rect, string text)
        {
            if (!InTavda)
            {
                GUI.Label(rect, text, ammo);
                return;
            }

            var content = new GUIContent(text);
            Vector2 size = ammo.CalcSize(content);
            rect.size = new Vector2(Mathf.Ceil(size.x), Mathf.Ceil(size.y));
            var backing = new Rect(rect.x - 4f, rect.y - 3f, rect.width + 8f, rect.height + 6f);
            GUI.DrawTexture(backing, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0f, 0f, 0f, 0.94f), 0f, 3f);
            GUI.Label(rect, content, ammo);
        }

        void WriteTrace()
        {
            nextTrace = Time.unscaledTime + .15f;
            Vector3 eye = view.transform.position;
            Vector3 angles = view.transform.eulerAngles;
            float pitch = Mathf.DeltaAngle(0f, angles.x);
            SwatActor officer = encounter.Officer;
            Vector3 swat = officer.transform.position;
            string sandbox = "";
            if (roomBox)
            {
                Vector3 box = roomBox.position;
                Quaternion rotation = roomBox.rotation;
                string actors = participants ? participants.Trace(feet.position) : " adults=0 npc_gap=99";
                sandbox = FormattableString.Invariant(
                    $"{actors} boxx={box.x:F3} boxy={box.y:F3} boxz={box.z:F3} boxqx={rotation.x:F4} boxqy={rotation.y:F4} boxqz={rotation.z:F4} boxqw={rotation.w:F4} boxspeed={roomBox.linearVelocity.magnitude:F3} boxspin={roomBox.angularVelocity.magnitude:F3} boxpushes={boxPush.Pushes}");
            }
            Debug.Log(FormattableString.Invariant(
                $"KV-RANGE STATE run={traceRun} scene={gameObject.scene.handle} frame={Time.frameCount} gen={generation} yaw={angles.y:F3} pitch={pitch:F3} ex={eye.x:F3} ey={eye.y:F3} ez={eye.z:F3} shots={session.Shots} mag={session.Magazine} reserve={session.Reserve} target={target.Hits} targethp={target.Health} pane={(encounter.Window.Broken ? 1 : 0)} officer={(officer.gameObject.activeSelf ? 1 : 0)} alert={(officer.Alert ? 1 : 0)} reply={officer.Replies} body={officer.Body.HitCount} hp={health.Hp:F2} bullets={session.ActiveBullets} shards={encounter.Window.ActiveShards} ready={(pilot.CanUseWeapon && !health.IsDowned ? 1 : 0)} fx={((weapons?.Visible ?? weaponView.HasVisibleArt) ? 1 : 0)} swx={swat.x:F3} swy={swat.y:F3} swz={swat.z:F3}{sandbox}"));
        }
    }
}
