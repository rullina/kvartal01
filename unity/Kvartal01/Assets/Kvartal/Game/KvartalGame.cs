using ReplayWindow = Kvartal.Contracts.ReplayWindow;
using Kvartal.DemoRange;
using Kvartal.Game.FirstAid;
using Kvartal.Game.Injuries;
using Kvartal.Game.WoundVisuals;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game
{
    /// <summary>The scene owns one player, combat simulation and set of game services.</summary>
    [DefaultExecutionOrder(100)]
    public sealed partial class KvartalGame : MonoBehaviour
    {
        [SerializeField] string revision = "local";
        [SerializeField] CourtyardRange range;
        WoundSystem wounds;
        WoundStains stains;
        PlayerFirstAid aid;
        CourtyardMission mission;
        CourtyardMenuActions menu;
        bool suspended;
        bool Transition => !range || !range.isActiveAndEnabled || range.RestartPending || (mission && mission.Loading);
        bool CanPlay => !suspended && isActiveAndEnabled && !Transition && ReplayWindow.Focused &&
            Time.timeScale > 0f && !CourtyardMenuActions.HideHud(range.Pilot);
        public WoundSystem Wounds => wounds;

        public string Revision => revision;
        public CourtyardRange Range => range;
        public CourtyardFire Fire { get; private set; }
        public CourtyardDestruction Destruction { get; private set; }

        public void Configure(string sourceRevision, CourtyardRange sceneRange)
        {
            revision = sourceRevision;
            range = sceneRange;
        }

        void ApplyStainIntensity(float level)
        {
            stains.Intensity = level;
            wounds.LegacyBloodIntensity = level;
        }

        void OnApplicationPause(bool paused) => suspended = paused;

        void Update()
        {
            if (wounds == null || !stains) return;
            stains.HideFeedback = !CanPlay;
            if (!stains.HideFeedback && !range.Health.IsDowned) wounds.Tick(Time.deltaTime);
        }

        void OnDestroy()
        {
#if KVARTAL_ONE_MAP
            lightRig?.Dispose();
#endif
            if (aid) aid.enabled = false;
            if (menu != null)
            {
                menu.StainIntensity = null;
                menu.SetStainIntensity = null;
            }
            if (stains) stains.Unbind();
            wounds?.Dispose();
        }

        // CourtyardRange runs at -100 and binds the shared simulation in Start.
        void Start()
        {
            if (range && range.Pilot && range.Pilot.TryGetComponent<TavdaEntry>(out _) && !range.Pilot.District) { enabled=false; return; }
            if (!range || range.gameObject.scene != gameObject.scene || !range.Ready)
                throw new System.InvalidOperationException("Game startup requires a bound session in the same scene.");
#if KVARTAL_ONE_MAP
            StartTavda();
#else
#if KVARTAL_SCHOOL
            if (range.Pilot.TryGetComponent<SchoolSite>(out var site))
            {
                if (!site.Ready) throw new System.InvalidOperationException("School parcel unavailable");
                menu = CourtyardMenuActions.For(range.Pilot);
                menu.Archery = true;
                wounds = new WoundSystem(range.Health, range.Feet);
                gameObject.AddComponent<SchoolFixtures>().Install(this, site);
                gameObject.AddComponent<ArrowContacts>().Bind(range.Session, wounds);
                Debug.Log($"KV-GAME START sha={revision} scene=School");
                return;
            }
#endif
            if (range.Pilot.InTavda)
            {
                Debug.Log("KV-GAME DISTRICT courtyard_destruction=false");
                menu = CourtyardMenuActions.For(range.Pilot);
                menu.Archery = true;
                Debug.Log($"KV-GAME START sha={revision} scene={gameObject.scene.name}");
                return;
            }
            Destruction = CourtyardDestruction.Install(range.Yard, range.Feet);
            var pilot = range.Pilot;
            var health = range.Health;
            Fire = CourtyardFire.Install(Destruction, pilot, health, () => this && CanPlay);
            menu = CourtyardMenuActions.For(pilot);
            menu.Downed = () => health.IsDowned;
            menu.Archery = true;
            var niva = Kvartal.Vehicles.Pilot.VehicleContactSource.ConfiguredCar(pilot);
            var patrol = Kvartal.Vehicles.Pilot.PatrolVehicle.Install(pilot);
            range.BindDriverCars(niva, patrol);
            bool CanImpact() => CanPlay && !health.IsDowned;
            VehiclePersonContacts.Install(niva, pilot, health, CanImpact);
            VehiclePersonContacts.Install(patrol, pilot, health, CanImpact);
            mission = CourtyardMission.Install(pilot, range.Yard, range.Session, range.Encounter, health, range.View, range.Simulation);
            range.ContinueFromCheckpoint = mission.Restart;
            menu.Save = mission.Save;
            menu.Load = () => range.RequestMenuReload(mission.Load);
            menu.CanLoad = mission.CanLoad;
            menu.Restart = () => range.RequestMenuReload(mission.Restart);
            // The prompt owns time scale and cursor until selection. Recheck the scene on submit.
            menu.AllowRestartPrompt = () => this && isActiveAndEnabled && !suspended && !Transition &&
                mission && mission.isActiveAndEnabled && pilot && pilot.isActiveAndEnabled &&
                !pilot.ComparisonOpen && !pilot.InCutscene && Application.isFocused;
            menu.ReplayFromStart = () => mission.Checkpoint == Kvartal.Core.State.MissionRun.Complete;
            menu.SaveSlot = mission.SaveSlot;
            menu.LoadSlot = i => range.RequestMenuReload(() => mission.LoadSlot(i));
            menu.CanLoadSlot = mission.CanLoadSlot;
            menu.SlotLabel = mission.SlotLabel;
            menu.Continue = () => range.RequestMenuReload(mission.Continue);
            menu.CanContinue = mission.CanContinue;
            menu.Objective = () => mission.Objective;
            var intro = Kvartal.Story.Cutscenes.UnityAdapters.ObjectiveCutscene.Install(
                range.View, range.Yard.Find("FiringLine"), () => mission.Objective,
                () => !pilot || !pilot.isActiveAndEnabled || pilot.MenuPaused || health.IsDowned,
                locked => { if (pilot) pilot.InCutscene = locked; });
            mission.EncounterReached += intro.Play;
            pilot.ViewReady += intro.AfterView;
            health.Downed += intro.Cancel;
            menu.CutscenesEnabled = () => intro.CutscenesEnabled;
            menu.SetCutscenesEnabled = intro.SetCutscenesEnabled;
            menu.InCutscene = () => intro.Active;
            intro.Detach = () =>
            {
                mission.EncounterReached -= intro.Play;
                pilot.ViewReady -= intro.AfterView;
                health.Downed -= intro.Cancel;
                menu.CutscenesEnabled = null;
                menu.SetCutscenesEnabled = null;
                menu.InCutscene = null;
            };
            var look = gameObject.AddComponent<GameLook>();
            look.Install(range.View, range.Yard);
            menu.IsEvening = look.IsEvening;
            menu.SetEvening = look.SetEvening;
            wounds = new WoundSystem(health, range.Feet);
            wounds.BindAdults(range.Yard);
            stains = gameObject.AddComponent<WoundStains>();
            stains.Bind(wounds);
            gameObject.AddComponent<ArrowContacts>().Bind(range.Session, wounds);
            var predators = Predators.PredatorEncounter.Install(range.Yard, pilot,
                range.Feet, health, range.Simulation, () => range && range.isActiveAndEnabled,
                () => suspended || pilot.InCutscene || Transition);
            predators.Dog.BindWounds(wounds);
            predators.Wolf.BindWounds(wounds);
            menu.StainIntensity = () => stains.Intensity;
            var preference = new StainPreference(
                System.Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR"), Application.persistentDataPath,
                () => PlayerPrefs.GetFloat("Kvartal.Courtyard.StainIntensity", 1f),
                ApplyStainIntensity, Debug.LogWarning);
            menu.SetStainIntensity = preference.Change;
            aid = gameObject.AddComponent<PlayerFirstAid>();
            aid.Install(wounds, pilot, () => CanPlay && !health.IsDowned,
                () => range.Session.IsReloading || range.Session.IsAiming, () => stains.Intensity);
            menu.TreatmentHint = PlayerFirstAid.Controls;
            Debug.Log($"KV-GAME START sha={revision} scene={gameObject.scene.name}");
            Checks.GameReplay.Install(Revision, pilot, range.View, range.Yard, range.Session,
                range.Encounter.Window, health, range.Encounter.Officers,
                () => mission.Checkpoint, mission.Save, menu.Load, mission.CanLoad);
            Checks.CombatProof.Install(this, mission, niva);
            Checks.WildlifeProof.Install(this, predators, stains, aid);
            Checks.VehicleProof.Install(this, niva, patrol);
            Checks.RestartProof.Install(this);
            Checks.ReactionProof.Install(this);
#endif
        }
    }
}
