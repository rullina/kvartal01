using Kvartal.Contracts;
using Kvartal.Core.State;

namespace Kvartal.Core.Controls
{
    /// <summary>Курсор мыши: захвачен (спрятан и заперт в окне) в игре, свободен в меню.</summary>
    public interface ICursor
    {
        bool Captured { get; set; }
    }

    /// <summary>Что меню спрашивает у остальной игры и что рисует (в Unity: uGUI и игровые системы).</summary>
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
    /// <see cref="IMenuHost"/> для Unity: пауза = Time.timeScale 0 (через <see cref="TimeScaleGate"/>), курсор свободен,
    /// все удержанные действия отпущены. Всё остальное делегирует <see cref="IMenuUi"/>.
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

        /// <summary>Нужно ли показывать панель цели после снятия паузы (menu.gd: Objectives.visible = not Objectives.goal.is_empty()).</summary>
        public static bool ShouldShowObjectives(IObjectivesService objectives)
            => objectives != null && objectives.Current != null && !objectives.Current.IsEmpty;

        /// <summary>То же через установленный <see cref="Services.Objectives"/>.</summary>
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
