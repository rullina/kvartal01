using Kvartal.Contracts;
using Kvartal.Core.State;

namespace Kvartal.Core.Controls
{
    /// <summary>Hide and lock the cursor in the game window during play. Free it in menus.</summary>
    public interface ICursor
    {
        bool Captured { get; set; }
    }

    /// <summary>Menu queries and rendering (Unity uGUI and game systems).</summary>
    public interface IMenuUi
    {
        bool InGame { get; }
        bool Loading { get; }
        bool DemoPanelOpen { get; }
        bool CanRetry { get; }
        void BuildScreen(MenuScreen screen);
        void HideObjectives();
        void ShowObjectives();
        void Retry();
    }

    /// <summary>
    /// Unity <see cref="IMenuHost"/> pauses by setting Time.timeScale to 0 via <see cref="TimeScaleGate"/>,
    /// freeing the cursor and releasing held actions. Delegate the rest to <see cref="IMenuUi"/>.
    /// </summary>
    public sealed class PauseHost : IMenuHost
    {
        readonly IMenuUi _ui;
        readonly TimeScaleGate _gate;
        readonly ICursor _cursor;
        readonly ActionState _actions;

        public PauseHost(IMenuUi ui, TimeScaleGate gate, ICursor cursor, ActionState actions)
        {
            _ui = ui ?? throw new System.ArgumentNullException(nameof(ui));
            _gate = gate ?? throw new System.ArgumentNullException(nameof(gate));
            _cursor = cursor ?? throw new System.ArgumentNullException(nameof(cursor));
            _actions = actions ?? throw new System.ArgumentNullException(nameof(actions));
        }

        public bool InGame => _ui.InGame;
        public bool Loading => _ui.Loading;
        public bool DemoPanelOpen => _ui.DemoPanelOpen;
        public bool CanRetry => _ui.CanRetry;

        /// <summary>Whether to show the objective panel on resume (menu.gd: Objectives.visible = not Objectives.goal.is_empty()).</summary>
        public static bool ShouldShowObjectives(IObjectivesService objectives)
            => objectives != null && objectives.Current != null && !objectives.Current.IsEmpty;

        /// <summary>Same check via the installed <see cref="Services.Objectives"/>.</summary>
        public static bool ShouldShowObjectives() => ShouldShowObjectives(Services.Objectives);

        public void FreezeWorld()
        {
            _actions.ReleaseAll();
            _gate.Freeze();
            _cursor.Captured = false;
        }

        public void ResumeWorld()
        {
            _gate.Resume();
            _cursor.Captured = true;
        }

        public void HideObjectives() => _ui.HideObjectives();
        public void ShowObjectives() => _ui.ShowObjectives();
        public void BuildScreen(MenuScreen screen) => _ui.BuildScreen(screen);
        public void Retry() => _ui.Retry();
    }
}
