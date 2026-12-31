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
        public Transform Yard => yard;
        public Transform Feet => feet;
        public Camera View => view;
        public D1Session Session => session;
        public D2Encounter Encounter => encounter;
        public BulletSimulator Simulation { get; private set; }
        bool startupComplete;
        public bool Ready => startupComplete && isActiveAndEnabled && session && Simulation != null;

        readonly PlayerHealth health = new PlayerHealth();
        D1Session session;
        NivaPilotCar niva, patrol;

        public void BindDriverCars(NivaPilotCar original, NivaPilotCar second)
        {
            if (!Ready || !original || !second || original == second)
                throw new InvalidOperationException("Driver damage needs the live range and two distinct cars.");
            niva = original;
            patrol = second;
            Simulation.HitLanded -= OnDriverHit;
            Simulation.HitLanded += OnDriverHit;
        }

        void OnDriverHit(BulletHitInfo hit)
        {
            if (resetting || health.IsDowned || pilot.MenuPaused || pilot.InCutscene ||
                pilot.ComparisonOpen || Time.timeScale <= 0f) return;
            var car = pilot.ActiveCar;
            if (!car || !car.isActiveAndEnabled || (car != niva && car != patrol)) return;
            DriverReceiver.Receive(health, car.transform, pilot.PlayerPosition, car == patrol, hit);
        }
#if !KVARTAL_GAME
        DuoSession duo;
#endif
        GUIStyle ammo;
        readonly CourtyardHudLabel weaponLabel = new CourtyardHudLabel();
        D1View weaponView;
        D2Encounter encounter;
        CombatAudio audio;
        SchoolParticipants participants;
        Rigidbody roomBox;
        CourtyardBoxPush boxPush;
        string traceRun;
        readonly RunRestart restart = new RunRestart();
        bool resetting => restart.Pending;
        public bool RestartPending => resetting;
        public Material CompanionMaterial => yarikMaterial;
        public GameObject CompanionGear => yarikPistolArt;
        public SchoolParticipants InstallStreetAdults(Transform street, MeshCollider floor)
        {
            var pedestrians = SchoolParticipants.Install(street,feet,civilianPrefab,floor);
            pedestrians.Listen(Simulation);
            return pedestrians;
        }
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
            if (pilot.TryGetComponent<TavdaEntry>(out _) && !pilot.District) { enabled=false; return; }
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
                if (pilot.District)
                {
                    combatHud = gameObject.AddComponent<CombatHud>();
                    combatHud.Bind(health, pilot, view, RestartAfterDeath, () => pilot.InCutscene, CourtyardHudLayout.Scale);
                    health.Downed += OnDowned;
                    health.Hurt += PlayPlayerHit;
                }
                pilot.ViewReady += AfterView;
                session.CameraKick += ApplyRecoil;
                rejoinFight = false;
                startupComplete = true;
                return;
            }
#if KVARTAL_GAME
            encounter = D2Encounter.InstallCourtyard(yard, view.transform, simulation, health,
                () => !pilot.IsDriving && !pilot.MenuPaused && !pilot.InCutscene && !resetting && !health.IsDowned,
                (actor, canFire, canMove) => { actor.CanFire = canFire; actor.CanMove = canMove; });
#else
            encounter = D2Encounter.Install(yard, view.transform, simulation, health);
            encounter.Officer.AlertOnSight = false;
#endif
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
                pilot.Exited += OnCourtyardExit;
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
                health.Hurt += PlayPlayerHit;
                if (!pilot.InTavda && rejoinFight && encounter) encounter.AfterExit();
            }
            rejoinFight = false;
            startupComplete = true;
        }

        void OnCourtyardExit()
        {
            encounter.AfterExit();
        }

        void PlayPlayerHit(double lostHp)
        {
            if (audio && view) audio.PlayerHit(lostHp, health.HitDirection, view.transform.right, health.Hp <= 0);
        }

        void OnDowned()
        {
            pilot.SetDowned(true);
            receiver.enabled = false;
            // Cancel a pending strike before another physics step in this frame.
            session.TickAfterView(false, pilot.BaseFieldOfView);
            playerHitbox.enabled = false;
        }

        internal bool RestartAfterDeath() => health.IsDowned && ResetRun();

        BulletSimulator BindBallistics()
        {
            session = GetComponent<D1Session>();
            receiver.Health = health;
            pilot.Exited += SyncReceiver;
            SyncReceiver();
            return session.BindGameplay(view, feet, D2Encounter.BulletMask, health, weapons,
                ignoredCollider: pilot.WalkingController);
        }

        void FixedUpdate() => SyncReceiver();

        void SyncReceiver()
        {
            var car = pilot.ActiveCar;
            if (car)
            {
                health.Position = DriverReceiver.Feet(car.transform, pilot.PlayerPosition);
                health.Crouch = health.Prone = 0;
            }
            if (pilot.IsDriving || health.IsDowned || resetting)
            {
                receiver.enabled = false;
                playerHitbox.enabled = false;
                return;
            }

            receiver.enabled = true;
            var position = UnityAxes.ToCore(feet.position);
            bool moved = position != health.Position;
            health.Position = position;
            (health.Crouch, health.Prone) = pilot.WalkingStance;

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
            if (pilot.IsDriving) SyncReceiver();
            if (!health.IsDowned && ReplayWindow.Focused && Time.timeScale > 0f &&
                !pilot.MenuPaused && !pilot.ComparisonOpen && !pilot.InCutscene && ResetPressed())
            {
                if (CourtyardMenuActions.ScriptedRestart(trace, Application.isEditor, Environment.GetCommandLineArgs()))
                {
                    if (trace && Environment.GetEnvironmentVariable("KVARTAL_ROUTE_FRESH_B") == "1" &&
                        Array.IndexOf(Environment.GetCommandLineArgs(), "-kvGameReplay") < 0)
                        TryReload(null, ReloadRun);
                    else
                        ResetRun();
                    return;
                }
                // A restart prompt pauses input like Escape. Holstering here would cancel a running reload.
                if (CourtyardMenuActions.RequestRestart(pilot)) return;
            }
#if !KVARTAL_GAME
            if (duo) duo.AfterView(ready && !health.IsDowned);
            else
#endif
                session.TickAfterView(ready && !health.IsDowned, pilot.BaseFieldOfView);
            if (!pilot.InTavda && trace && Time.unscaledTime >= nextTrace) WriteTrace();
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
            receiver.enabled = false;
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
            bool rejoin = health.IsDowned && encounter && encounter.Officer.gameObject.activeSelf;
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
            if (Simulation != null) Simulation.HitLanded -= OnDriverHit;
            health.Hurt -= PlayPlayerHit;
            health.Downed -= OnDowned;
            if (combatHud) combatHud.Unbind();
#if !KVARTAL_GAME
            if (duo) duo.enabled = false;
#endif
            if (pilot)
            {
                pilot.ViewReady -= AfterView;
                pilot.Exited -= SyncReceiver;
                if (encounter) pilot.Exited -= OnCourtyardExit;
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
                GUI.Label(new Rect(Screen.width - 94f, Screen.height - 42f, 86f, 30f),
                    $"{session.Magazine} / {session.Reserve}", ammo);
                return;
            }
            string rounds = session.Selected switch
            {
                WeaponSlot.Knife => "",
                WeaponSlot.Bow when session.Magazine == 0 => "Out of arrows",
                WeaponSlot.Bow when session.Draw01 > 0 =>
                    $"{session.Magazine} arrows   Draw {Mathf.RoundToInt(session.Draw01 * 100f)}%   Release",
                WeaponSlot.Bow => $"{session.Magazine} arrows   Hold to draw",
                WeaponSlot.Crossbow when session.IsReloading =>
                    $"Loading {Mathf.RoundToInt(session.Reload01 * 100f)}%   {session.Reserve} bolts",
                WeaponSlot.Crossbow when session.Magazine > 0 => $"1 / {session.Reserve}   Fire",
                WeaponSlot.Crossbow => session.Reserve == 0 ? "Out of bolts" : $"0 / {session.Reserve}   R load",
                _ => session.IsReloading ? "Reloading" : $"{session.Magazine} / {session.Reserve}   R reload"
            };
            var layout = CourtyardHudLayout.Current;
            string status = $"{session.Selected}   {rounds}";
            if (pilot.District)
            {
                status = session.Selected switch
                {
                    WeaponSlot.Knife => "Нож",
                    WeaponSlot.Bow when session.Magazine==0 => "Лук   ·   Стрелы кончились",
                    WeaponSlot.Bow when session.Draw01>0 => $"Лук    {session.Magazine}   ·   Натяжение {Mathf.RoundToInt(session.Draw01 * 100f)}%",
                    WeaponSlot.Bow => $"Лук    {session.Magazine}   ·   Удерживайте ЛКМ",
                    WeaponSlot.Crossbow when session.IsReloading => $"Арбалет   ·   Зарядка {Mathf.RoundToInt(session.Reload01 * 100f)}%",
                    WeaponSlot.Crossbow when session.Magazine>0 => $"Арбалет   1 / {session.Reserve}   ·   ЛКМ   Выстрел",
                    WeaponSlot.Crossbow => session.Reserve==0 ? "Болты кончились" : $"Арбалет   0 / {session.Reserve}   ·   R   Зарядить",
                    _ => session.IsReloading ? "Перезарядка" : $"{session.Selected}    {session.Magazine} / {session.Reserve}    R   Перезарядка"
                };
                if (pilot.ShowControlHints)
                {
                    weaponLabel.Draw(layout.Weapon,status+"\n1 M1911  2 АК  3 Нож  4 Лук  5 Арбалет",13);
                    return;
                }
            }
            if (pilot.ShowControlHints)
                weaponLabel.Draw(layout.Weapon, status + "\n1 Pistol   2 AK   3 Knife   4 Bow   5 Crossbow", 13);
            else
            {
                var box = layout.Weapon;
                box.yMin += 22;
                weaponLabel.Draw(box, status, 15, TextAnchor.MiddleCenter, true);
            }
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
