using System;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    // Bound once per pilot by the game. Domain systems own the live values and persistence.
    public sealed class CourtyardMenuActions
    {
        public Func<bool> Save, CanLoad, Load, Restart;
        public Func<int, bool> SaveSlot, LoadSlot, CanLoadSlot;
        public Func<int, string> SlotLabel;
        public int SelectedSlot { get; set; } = 1;
        public Func<bool> Continue, CanContinue;

        internal bool HasSlots => SlotLabel != null && CanLoadSlot != null && LoadSlot != null &&
            SaveSlot != null && Continue != null && CanContinue != null;
        internal bool SaveManual(int index) => HasSlots && !HideGameplay &&
            index >= 1 && index <= 3 && SaveSlot(index);
        internal bool LoadSelected(int index) => HasSlots && index >= 0 && index <= 3 &&
            CanLoadSlot(index) && LoadSlot(index);
        internal bool ContinueLatest() => HasSlots && CanContinue() && Continue();
        public Func<string> Objective;
#if KVARTAL_ONE_MAP
        public Action<RectTransform> ConfigurePhysics;
        public Func<bool> SavePhysics;
#endif
        public Func<bool> AllowRestartPrompt, ReplayFromStart;
        public Func<bool> IsEvening, CutscenesEnabled, InCutscene, Downed;
        public Action<bool> SetEvening, SetCutscenesEnabled;
        public Func<float> StainIntensity;
        public Action<float> SetStainIntensity;
        public bool Archery;
        public string TreatmentHint;

        // Called from ViewReady, after the pilot has handled Esc and focus changes.
        public static bool RequestRestart(NivaPilot pilot) =>
            pilot && pilot.isActiveAndEnabled && !pilot.ComparisonOpen && Application.isFocused &&
            Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f &&
            pilot.PauseMenu?.RequestRestart(Time.frameCount) == true;

        public static bool ScriptedRestart(bool routeTrace, bool editor, string[] args)
        {
            if (routeTrace) return true;
            if (editor || args == null) return false;
            const string flag = "-kvGameReplay";
            int index = Array.IndexOf(args, flag);
            return index >= 0 && index + 1 < args.Length && index == Array.LastIndexOf(args, flag) &&
                (args[index + 1] == "play" || args[index + 1] == "resume");
        }

        internal bool CanPromptRestart => Restart != null && AllowRestartPrompt?.Invoke() == true && !HideGameplay;
        internal bool TryConfirmedRestart() => CanPromptRestart && Restart();

        public static CourtyardMenuActions For(NivaPilot pilot)
        {
            if (!pilot) throw new ArgumentNullException(nameof(pilot));
            if (!pilot.TryGetComponent(out CourtyardMenuHost host))
                host = pilot.gameObject.AddComponent<CourtyardMenuHost>();
            return host.Actions;
        }

        public static bool HideHud(NivaPilot pilot) => pilot &&
            (pilot.MenuPaused || pilot.ComparisonOpen ||
             pilot.TryGetComponent(out CourtyardMenuHost host) && host.Actions.HideGameplay);

        internal bool HideGameplay => Downed?.Invoke() == true || InCutscene?.Invoke() == true;
        internal bool MaySave => Save != null && !HideGameplay;
        internal bool MayLoad => Load != null && CanLoad?.Invoke() == true;
        internal bool TrySave() => MaySave && Save();
        internal bool TryLoad() => MayLoad && Load();

        // True means the old scene must stay frozen until OnDisable, including duplicate input.
        internal static bool BeginReload(ref bool pending, Func<bool> request)
        {
            if (pending || request == null) return false;
            bool accepted = false;
            pending = true;
            try { return accepted = request(); }
            finally { pending = accepted; }
        }

        internal static bool Toggle(Func<bool> read, Action<bool> write)
        {
            if (read == null || write == null) return false;
            bool target = !read();
            write(target);
            return read() == target;
        }

        internal bool CycleStains()
        {
            if (StainIntensity == null || SetStainIntensity == null) return false;
            float current = StainIntensity();
            float target = current <= 0 ? .5f : current < 1f ? 1f : 0f;
            SetStainIntensity(target);
            return Math.Abs(StainIntensity() - target) < .001f;
        }
    }

    // CourtyardRange.Start runs before NivaPilot.Start. Bind after both, without scene searches.
    [DefaultExecutionOrder(200), DisallowMultipleComponent, RequireComponent(typeof(NivaPilot))]
    public sealed class CourtyardMenuHost : MonoBehaviour
    {
        internal readonly CourtyardMenuActions Actions = new CourtyardMenuActions();
        readonly CourtyardHudLabel objective = new CourtyardHudLabel();
        NivaPilot pilot;
        string lastGoal, goalWithHelp;

        void Start()
        {
            useGUILayout = false;
            pilot = GetComponent<NivaPilot>();
            pilot.PauseMenu?.Bind(Actions);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !pilot || !pilot.isActiveAndEnabled ||
                pilot.MenuPaused || pilot.ComparisonOpen || Actions.HideGameplay) return;
            string goal = Actions.Objective?.Invoke();
            if (string.IsNullOrEmpty(goal)) return;
            if (goal != lastGoal)
            {
                lastGoal = goal;
                goalWithHelp = pilot.District ? goal : goal + "     B   Restart...";
            }
            objective.Draw(CourtyardHudLayout.Current.Objective, pilot.ShowControlHints && Actions.CanPromptRestart ? goalWithHelp : goal,
                17, TextAnchor.MiddleLeft, true);
        }

        void LateUpdate()
        {
            if (pilot && pilot.MenuPaused) pilot.PauseMenu?.KeepRestartSelection();
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused && pilot && pilot.MenuPaused) pilot.PauseMenu?.FocusCancel();
        }

        void OnDestroy()
        {
            if (pilot) pilot.PauseMenu?.Bind(null);
        }
    }
}
