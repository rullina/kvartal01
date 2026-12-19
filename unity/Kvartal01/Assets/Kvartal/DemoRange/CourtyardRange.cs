using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoAudio;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    // Update the standing player's bullet receiver before the session advances the shared simulation.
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

        readonly PlayerHealth health = new PlayerHealth();
        D1Session session;
        D1View weaponView;
        D2Encounter encounter;
        CombatAudio audio;
        readonly List<SwatActor> participants = new List<SwatActor>(3);
        Rigidbody roomBox;
        CourtyardBoxPush boxPush;
        string traceRun;
        bool resetting, trace;
        float nextTrace;
        static int generation;

        public void Configure(NivaPilot driver, Transform range, Transform playerFeet, Camera camera,
            CapsuleCollider hitbox, D2HealthReceiver healthReceiver, D1Target practiceTarget)
        {
            pilot = driver;
            yard = range;
            feet = playerFeet;
            view = camera;
            playerHitbox = hitbox;
            receiver = healthReceiver;
            target = practiceTarget;
        }

        void Start()
        {
            // CourtyardNivaAudio attaches the existing five-source rig on sceneLoaded, before Start.
            var rig = pilot.GetComponent<DemoAudioRig>();
            if (!rig) throw new InvalidOperationException("CourtyardNiva is missing its DemoAudioRig.");
            audio = CombatAudio.Install(rig);
            audio.BindSwat<SwatSound>(sound => sound.Cue.ToString(), sound => sound.Position);

            session = GetComponent<D1Session>();
            weaponView = GetComponent<D1View>();
            receiver.Health = health;
            FixedUpdate();
            var simulation = session.BindGameplay(view, feet, D2Encounter.BulletMask, health);
            encounter = D2Encounter.Install(yard, view.transform, simulation, health);
            encounter.Officer.AlertOnSight = false;
            SpawnPhysicsParticipants();

            trace = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") == "1";
            traceRun = Environment.GetEnvironmentVariable("KVARTAL_ROUTE_RUN") ?? "-";
            roomBox = yard.Find("Школа/Подвижный ящик")?.GetComponent<Rigidbody>();
            if (roomBox)
            {
                boxPush = feet.gameObject.AddComponent<CourtyardBoxPush>();
                boxPush.Box = roomBox;
            }
            pilot.Exited += encounter.AfterExit;
            pilot.ViewReady += AfterView;
            session.CameraKick += ApplyRecoil;
        }

        void SpawnPhysicsParticipants()
        {
            Transform markers = yard.Find("Школа/Тестовые персонажи");
            if (!markers) return;
            var template = Resources.Load<GameObject>("D2Officer");
            if (!template) throw new InvalidOperationException("Missing the physics participant rig.");
            foreach (Transform marker in markers)
            {
                var participant = Instantiate(template, marker.position, marker.rotation, markers.parent).GetComponent<SwatActor>();
                participant.name = marker.name;
                participant.Initialize();
                participant.AlertOnSight = false;
                participant.Rig.Rifle.gameObject.SetActive(false);
                participants.Add(participant);
            }
        }

        void FixedUpdate()
        {
            health.Position = UnityAxes.ToCore(feet.position);
            // The pilot walks upright and the receiver is inactive while seated.
            playerHitbox.enabled = !pilot.IsDriving;
        }

        void AfterView(bool ready)
        {
            if (resetting) return;
            if (Application.isFocused && ResetPressed())
            {
                ResetRun();
                return;
            }
            session.TickAfterView(ready);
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

        void ResetRun()
        {
            resetting = true;
            session.ResetSession();
            target.ClearMarks();
            health.Revive();
            encounter.ResetEncounter();
            if (audio && ReferenceEquals(Services.Sfx, audio)) audio.ResetScene();
            generation++;
            Debug.Log($"KV-RANGE RESET run={traceRun} scene={gameObject.scene.handle} gen={generation}");
            SceneManager.LoadSceneAsync(gameObject.scene.buildIndex, LoadSceneMode.Single);
        }

        void OnDisable()
        {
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
            GUI.Label(new Rect(Screen.width - 94f, Screen.height - 42f, 86f, 30f),
                $"{session.Magazine} / {session.Reserve}");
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
                int adults = 0;
                float nearest = 99f;
                foreach (SwatActor participant in participants)
                {
                    if (!participant || !participant.isActiveAndEnabled) continue;
                    adults++;
                    nearest = Mathf.Min(nearest,
                        Vector3.ProjectOnPlane(feet.position - participant.transform.position, Vector3.up).magnitude);
                }
                sandbox = FormattableString.Invariant(
                    $" adults={adults} npc_gap={nearest:F3} boxx={box.x:F3} boxy={box.y:F3} boxz={box.z:F3} boxqx={rotation.x:F4} boxqy={rotation.y:F4} boxqz={rotation.z:F4} boxqw={rotation.w:F4} boxspeed={roomBox.linearVelocity.magnitude:F3} boxspin={roomBox.angularVelocity.magnitude:F3} boxpushes={boxPush.Pushes}");
            }
            Debug.Log(FormattableString.Invariant(
                $"KV-RANGE STATE run={traceRun} scene={gameObject.scene.handle} frame={Time.frameCount} gen={generation} yaw={angles.y:F3} pitch={pitch:F3} ex={eye.x:F3} ey={eye.y:F3} ez={eye.z:F3} shots={session.Shots} mag={session.Magazine} reserve={session.Reserve} target={target.Hits} targethp={target.Health} pane={(encounter.Window.Broken ? 1 : 0)} officer={(officer.gameObject.activeSelf ? 1 : 0)} alert={(officer.Alert ? 1 : 0)} reply={officer.Replies} body={officer.Body.HitCount} hp={health.Hp:F2} bullets={session.ActiveBullets} shards={encounter.Window.ActiveShards} ready={(pilot.CanUseWeapon && !health.IsDowned ? 1 : 0)} fx={(weaponView.HasVisibleArt ? 1 : 0)} swx={swat.x:F3} swy={swat.y:F3} swz={swat.z:F3}{sandbox}"));
        }
    }
}
